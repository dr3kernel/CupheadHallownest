CREATE TABLE invites (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    name_key TEXT NOT NULL,
    token_hash TEXT NOT NULL UNIQUE,
    expires_at INTEGER NOT NULL,
    revoked_at INTEGER,
    last_seen_at INTEGER
) STRICT;

CREATE TABLE sessions (
    token_hash TEXT PRIMARY KEY,
    invite_id TEXT UNIQUE REFERENCES invites(id) ON DELETE CASCADE,
    admin_key TEXT,
    expires_at INTEGER NOT NULL,
    CHECK ((invite_id IS NOT NULL) <> (admin_key IS NOT NULL))
) STRICT;

CREATE INDEX sessions_expiry ON sessions(expires_at);
