import { createReadStream, createWriteStream } from "node:fs";
import { copyFile, mkdir } from "node:fs/promises";
import { dirname, resolve } from "node:path";
import { pipeline } from "node:stream/promises";
import { constants, createBrotliCompress } from "node:zlib";
import { stageUnity } from "./stage-unity.mjs";

const [sourcePath, outputPath] = process.argv.slice(2);
if (!sourcePath || !outputPath) throw new Error("Usage: node tools/encode-unity-local.mjs <player> <new-output>");
const source = resolve(sourcePath);
const output = resolve(outputPath);
const { resources } = await stageUnity(source, null, null, undefined, undefined, true);
await mkdir(output);
for (const { path } of resources) {
  const input = resolve(source, path);
  const destination = resolve(output, path);
  await mkdir(dirname(destination), { recursive: true });
  if (/\.(?:data|wasm)$/.test(path)) {
    const encoder = createBrotliCompress({ params: { [constants.BROTLI_PARAM_QUALITY]: 5 } });
    await pipeline(createReadStream(input), encoder, createWriteStream(destination + ".br", { flags: "wx" }));
  } else {
    await copyFile(input, destination);
  }
}
console.log(JSON.stringify(await stageUnity(output, null, null, undefined, undefined, true), null, 2));
