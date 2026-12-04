import { createReadStream, createWriteStream } from "node:fs";
import { createHash } from "node:crypto";
import { copyFile, lstat, mkdir, mkdtemp, readdir, rename, rm, writeFile } from "node:fs/promises";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { pipeline } from "node:stream/promises";
import { MAX_PARTS, PART_BYTES, validGamePath } from "../src/game.mjs";

const MAX_ASSET = 25 * 1024 * 1024;
const GAME_FILE_BUDGET = 19980;
const paths = {
  loaderUrl: /\.loader\.js$/i,
  dataUrl: /\.data(?:\.(?:br|gz|unityweb))?$/i,
  frameworkUrl: /\.framework\.js(?:\.(?:br|gz|unityweb))?$/i,
  codeUrl: /\.wasm(?:\.(?:br|gz|unityweb))?$/i,
};

async function optionalEntries(path) {
  try {
    const state = await lstat(path);
    if (!state.isDirectory() || state.isSymbolicLink()) throw new Error(`Pasta inválida: ${path}`);
    return await readdir(path, { withFileTypes: true });
  } catch (error) {
    if (error.code === "ENOENT") return [];
    throw error;
  }
}

export async function stageUnity(source, destination, scratch, maxAsset = MAX_ASSET, partBytes = PART_BYTES, inspectOnly = false) {
  if (!inspectOnly) {
    try {
      await lstat(destination);
      throw new Error(`O destino já existe: ${destination}. Arquive a cópia de staging antes de preparar outra build.`);
    } catch (error) {
      if (error.code !== "ENOENT") throw error;
    }
  }

  const build = join(source, "Build");
  const entries = await optionalEntries(build);
  const manifest = {};
  const files = [];
  for (const [key, pattern] of Object.entries(paths)) {
    const matches = entries.filter((file) => file.isFile() && pattern.test(file.name));
    if (matches.length !== 1) throw new Error(`Esperado um arquivo ${key} em Build (encontrados: ${matches.length}).`);
    const name = matches[0].name;
    const relative = "Build/" + name;
    manifest[key] = relative;
    files.push([join(build, name), relative]);
  }
  async function addData(folder, relative) {
    for (const entry of await optionalEntries(folder)) {
      const input = join(folder, entry.name);
      const output = relative + "/" + entry.name;
      if (entry.isDirectory()) await addData(input, output);
      else if (!entry.isFile() || /\.(?:html?|svg|m?js|xhtml)$/i.test(entry.name))
        throw new Error(`Arquivo de dados inválido: ${output}`);
      else files.push([input, output]);
    }
  }
  await addData(join(source, "StreamingAssets"), "StreamingAssets");

  const resources = [];
  for (const [input, relative] of files) {
    const url = "/game/v/" + "0".repeat(64) + "/" + relative;
    if (!validGamePath(url)) throw new Error("Nome de recurso incompatível: " + relative);
    const state = await lstat(input);
    if (!state.isFile() || state.isSymbolicLink() || !state.size) throw new Error("Arquivo vazio ou inválido: " + relative);
    const parts = state.size <= maxAsset ? 1 : Math.ceil(state.size / partBytes);
    resources.push({ input, relative, bytes: state.size, parts });
  }
  const fileCount = resources.reduce((total, item) => total + item.parts, 2);
  const oversized = resources.filter(({ parts }) => parts > MAX_PARTS).map(({ relative }) => relative);
  if (inspectOnly) {
    return {
      bytes: resources.reduce((total, item) => total + item.bytes, 0),
      stagedFiles: fileCount,
      oversized,
      fitsPortalStaticAssets: oversized.length === 0 && fileCount <= GAME_FILE_BUDGET,
      resources: resources.map(({ relative, bytes, parts }) => ({ path: relative, bytes, parts })),
    };
  }
  if (oversized.length) throw new Error("Arquivo excede o limite do portal: " + oversized[0]);
  if (fileCount > GAME_FILE_BUDGET) throw new Error("A build excede o limite de arquivos do plano gratuito.");
  scratch = resolve(scratch);
  await mkdir(scratch, { recursive: true });
  const temporary = await mkdtemp(join(scratch, "unity-"));
  if (dirname(temporary) !== scratch) throw new Error("Diretório temporário fora do staging.");
  try {
    const media = {};
    const revision = createHash("sha256");
    let split = 0;
    for (const { input, relative, bytes, parts: count } of resources.sort((a, b) =>
      a.relative < b.relative ? -1 : a.relative === b.relative ? 0 : 1)) {
      // Hash the staged bytes so validators describe exactly what the Worker serves.
      const digest = createHash("sha256");
      let copied = 0;
      const parts = [];
      if (bytes <= maxAsset) {
        const output = join(temporary, relative);
        await mkdir(dirname(output), { recursive: true });
        await copyFile(input, output);
        for await (const chunk of createReadStream(output)) {
          copied += chunk.length;
          digest.update(chunk);
        }
      } else {
        split++;
        const key = createHash("sha256").update(relative).digest("hex");
        const folder = join(temporary, "_chunks");
        await mkdir(folder, { recursive: true });
        for (let i = 0; i < count; i++) {
          const part = `${key}-${i}.bin`;
          await pipeline(createReadStream(input, { start: i * partBytes, end: Math.min((i + 1) * partBytes, bytes) - 1 }),
            async function* (chunks) {
              for await (const chunk of chunks) {
                copied += chunk.length;
                digest.update(chunk);
                yield chunk;
              }
            }, createWriteStream(join(folder, part), { flags: "wx" }));
          parts.push("_chunks/" + part);
        }
      }
      if (copied !== bytes) throw new Error("O tamanho do recurso mudou durante o staging: " + relative);
      const sha256 = digest.digest("hex");
      revision.update(JSON.stringify([relative, sha256]) + "\n");
      media[relative] = { sha256, size: bytes, parts };
    }
    const version = revision.digest("hex");
    const prefix = "/game/v/" + version + "/";
    for (const key of Object.keys(manifest)) manifest[key] = prefix + manifest[key];
    manifest.streamingAssetsUrl = prefix + "StreamingAssets";
    const versionPath = join(temporary, "v", version);
    await mkdir(versionPath, { recursive: true });
    for (const name of ["Build", "StreamingAssets", "_chunks"]) {
      if ((await optionalEntries(join(temporary, name))).length)
        await rename(join(temporary, name), join(versionPath, name));
    }
    await writeFile(join(temporary, "build.json"), JSON.stringify(manifest));
    await writeFile(join(temporary, "_media-map.json"), JSON.stringify({ version, entries: media }));
    await rename(temporary, destination);
    return { files: fileCount, split, version };
  } finally {
    await rm(temporary, { recursive: true, force: true });
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  if (args.length === 2 && args[0] === "--inspect") {
    stageUnity(resolve(args[1]), null, null, MAX_ASSET, PART_BYTES, true).then(
      (report) => console.log(JSON.stringify(report, null, 2)),
      (error) => { console.error(error.message); process.exitCode = 1; },
    );
  } else if (args.length !== 1) {
    console.error('Uso: npm run unity:stage -- [--inspect] "<diretório da build WebGL>"');
    process.exitCode = 1;
  } else {
    const root = fileURLToPath(new URL("../", import.meta.url));
    stageUnity(resolve(args[0]), join(root, "public", "game"), join(root, ".wrangler")).then(
      ({ files, split }) => console.log(`Build local preparada: ${files} arquivos, ${split} recursos divididos.`),
      (error) => { console.error(error.message); process.exitCode = 1; },
    );
  }
}
