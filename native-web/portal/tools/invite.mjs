import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { hash, newToken, playerName } from "../src/identity.mjs";

const quote = (value) => "'" + value.replaceAll("'", "''") + "'";

async function main([name, duration = "30", ...rest]) {
  if (name === "--admin-token" && rest.length === 0 && process.argv.length === 3) {
    console.log(newToken());
    return;
  }
  const directory = ".wrangler";
  if (name === "--revoke" && rest.length === 0 && /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/.test(duration)) {
    await mkdir(directory, { recursive: true });
    const file = join(directory, `revoke-${duration}.sql`);
    await writeFile(file, `UPDATE invites SET revoked_at = unixepoch() WHERE id = ${quote(duration)};\n`, { flag: "wx" });
    console.log(`SQL de revogação: ${file}`);
    return;
  }
  const player = playerName(name);
  const days = Number(duration);
  if (!player || rest.length || !Number.isInteger(days) || days < 1 || days > 365)
    throw new Error('Uso: npm run invite -- "Nome" [dias de validade] | --admin-token | --revoke <id>');
  const token = newToken();
  const id = crypto.randomUUID();
  const columns = "id, name, name_key, token_hash, expires_at";
  const values = [id, player.display, player.key, await hash(token)].map(quote).join(", ");
  await mkdir(directory, { recursive: true });
  const file = join(directory, `invite-${id}.sql`);
  await writeFile(file, `INSERT INTO invites (${columns}) VALUES (${values}, unixepoch() + ${days * 86400});\n`, { flag: "wx" });
  console.log(`SQL: ${file}\nNome: ${player.display}\nConvite: ${token}`);
}

main(process.argv.slice(2)).catch((error) => { console.error(error.message); process.exitCode = 1; });
