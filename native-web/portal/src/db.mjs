export const PLAYER_TTL = 8 * 3600;
export const ADMIN_TTL = 30 * 60;
export const HEARTBEAT_INTERVAL = 120;
export const ONLINE_WINDOW = 3 * HEARTBEAT_INTERVAL;
const HEARTBEAT_MIN = HEARTBEAT_INTERVAL - 5;

export function loginPlayer(db, { inviteHash, nameKey, tokenHash, now }) {
  return db.batch([
    db.prepare(`
      INSERT INTO sessions (token_hash, invite_id, expires_at)
      SELECT ?1, id, min(?2, expires_at) FROM invites
      WHERE token_hash = ?3 AND name_key = ?4 AND revoked_at IS NULL AND expires_at > ?5
      ON CONFLICT(invite_id) DO UPDATE SET token_hash = excluded.token_hash, expires_at = excluded.expires_at
      RETURNING expires_at
    `).bind(tokenHash, now + PLAYER_TTL, inviteHash, nameKey, now),
    db.prepare(`
      UPDATE invites SET last_seen_at = ?1
      WHERE id = (SELECT invite_id FROM sessions WHERE token_hash = ?2)
    `).bind(now, tokenHash),
  ]).then(([created]) => created.results[0]);
}

export function loginAdmin(db, tokenHash, key, now) {
  return db.batch([
    db.prepare("DELETE FROM sessions WHERE expires_at <= ?").bind(now),
    db.prepare("INSERT INTO sessions (token_hash, admin_key, expires_at) VALUES (?, ?, ?)")
      .bind(tokenHash, key, now + ADMIN_TTL),
  ]);
}

export function playerSession(db, tokenHash, now) {
  return db.prepare(`
    SELECT i.name, s.expires_at
    FROM sessions s JOIN invites i ON i.id = s.invite_id
    WHERE s.token_hash = ?1 AND s.expires_at > ?2 AND i.expires_at > ?2 AND i.revoked_at IS NULL
  `).bind(tokenHash, now).first();
}

export function adminSession(db, tokenHash, key, now) {
  return db.prepare("SELECT 1 FROM sessions WHERE token_hash = ? AND admin_key = ? AND expires_at > ?")
    .bind(tokenHash, key, now).first();
}

export function dropSession(db, tokenHash, admin) {
  const predicate = admin ? "invite_id IS NULL" : "invite_id IS NOT NULL";
  return db.prepare(`DELETE FROM sessions WHERE token_hash = ? AND ${predicate}`).bind(tokenHash).run();
}

export async function heartbeat(db, tokenHash, now) {
  const [updated, current] = await db.batch([
    db.prepare(`
      UPDATE invites SET last_seen_at = ?1
      WHERE id = (SELECT invite_id FROM sessions WHERE token_hash = ?2 AND expires_at > ?1)
        AND revoked_at IS NULL AND expires_at > ?1
        AND (last_seen_at IS NULL OR last_seen_at <= ?3)
      RETURNING id
    `).bind(now, tokenHash, now - HEARTBEAT_MIN),
    db.prepare(`
      SELECT i.name, s.expires_at FROM sessions s JOIN invites i ON i.id = s.invite_id
      WHERE s.token_hash = ?1 AND s.expires_at > ?2 AND i.expires_at > ?2 AND i.revoked_at IS NULL
    `).bind(tokenHash, now),
  ]);
  return Boolean(updated.results[0] || current.results[0]);
}

export function listPlayers(db, now) {
  return db.prepare(`
    SELECT i.id, i.name, i.last_seen_at,
      CASE WHEN i.revoked_at IS NULL AND i.expires_at > ?1 AND s.expires_at > ?1
        AND i.last_seen_at > ?2 THEN 1 ELSE 0 END AS online
    FROM invites i LEFT JOIN sessions s ON s.invite_id = i.id
    ORDER BY i.name_key, i.id
  `).bind(now, now - ONLINE_WINDOW).all();
}
