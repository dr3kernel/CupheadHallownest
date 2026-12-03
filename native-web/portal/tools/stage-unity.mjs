import { createReadStream, createWriteStream } from "node:fs";
import { copyFile, lstat, mkdir, mkdtemp, readdir, rename, rm, writeFile } from "node:fs/promises";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { pipeline } from "node:stream/promises";
import { hash } from "../src/identity.mjs";
import { MAX_PARTS, PART_BYTES, validGamePath } from "../src/game.mjs";

const MAX_ASSET = 25 * 1024 * 1024;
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

export async function stageUnity(source, destination, scratch, maxAsset = MAX_ASSET, partBytes = PART_BYTES) {
  scratch = resolve(scratch);
  try {
    await lstat(destination);
    throw new Error(`O destino já existe: ${destination}. Arquive a cópia de staging antes de preparar outra build.`);
  } catch (error) {
    if (error.code !== "ENOENT") throw error;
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
    manifest[key] = "/game/" + relative;
    files.push([join(build, name), relative]);
  }
  manifest.streamingAssetsUrl = "/game/StreamingAssets";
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

  await mkdir(scratch, { recursive: true });
  const temporary = await mkdtemp(join(scratch, "unity-"));
  if (dirname(temporary) !== scratch) throw new Error("Diretório temporário fora do staging.");
  try {
    const media = {};
    let fileCount = 2;
    for (const [input, relative] of files) {
      const url = "/game/" + relative;
      if (!validGamePath(url)) throw new Error(`Nome de recurso incompatível: ${relative}`);
      const state = await lstat(input);
      if (!state.isFile() || state.isSymbolicLink() || !state.size) throw new Error(`Arquivo vazio ou inválido: ${relative}`);
      if (state.size <= maxAsset) {
        const output = join(temporary, relative);
        await mkdir(dirname(output), { recursive: true });
        await copyFile(input, output);
        fileCount++;
        continue;
      }
      const count = Math.ceil(state.size / partBytes);
      if (count > MAX_PARTS) throw new Error(`Arquivo excede o limite do portal: ${relative}`);
      const parts = [];
      const key = await hash(url);
      const folder = join(temporary, "_chunks");
      await mkdir(folder, { recursive: true });
      for (let i = 0; i < count; i++) {
        const part = `${key}-${i}.bin`;
        await pipeline(createReadStream(input, { start: i * partBytes, end: Math.min((i + 1) * partBytes, state.size) - 1 }),
          createWriteStream(join(folder, part), { flags: "wx" }));
        parts.push("/game/_chunks/" + part);
      }
      media[url] = { size: state.size, parts };
      fileCount += count;
    }
    if (fileCount > 19980) throw new Error("A build excede o limite de arquivos do plano gratuito.");
    await writeFile(join(temporary, "build.json"), JSON.stringify(manifest));
    await writeFile(join(temporary, "_media-map.json"), JSON.stringify(media));
    await rename(temporary, destination);
    return { files: fileCount, split: Object.keys(media).length };
  } finally {
    await rm(temporary, { recursive: true, force: true });
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2);
  if (args.length !== 1) {
    console.error('Uso: npm run unity:stage -- "<diretório da build WebGL>"');
    process.exitCode = 1;
  } else {
    const root = fileURLToPath(new URL("../", import.meta.url));
    stageUnity(resolve(args[0]), join(root, "public", "game"), join(root, ".wrangler")).then(
      ({ files, split }) => console.log(`Build local preparada: ${files} arquivos, ${split} recursos divididos.`),
      (error) => { console.error(error.message); process.exitCode = 1; },
    );
  }
}
