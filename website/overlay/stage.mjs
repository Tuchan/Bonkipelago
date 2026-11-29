import { copyFile, cp, mkdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const website = path.resolve(here, "..");
const repo = path.resolve(website, "..");

export async function stageOverlay(dest) {
  await mkdir(path.join(dest, "characters"), { recursive: true });
  await mkdir(path.join(dest, "assets", "characters"), { recursive: true });
  for (const name of ["index.html", "tracker.js", "characters.js", "setup.js", "overlay.css"]) {
    await copyFile(path.join(here, name), path.join(dest, name));
  }
  await copyFile(path.join(here, "characters", "index.html"), path.join(dest, "characters", "index.html"));
  await cp(path.join(website, "public", "assets", "characters"), path.join(dest, "assets", "characters"), {
    recursive: true,
  });
  await copyFile(path.join(website, "public", "assets", "alagard.ttf"), path.join(dest, "assets", "alagard.ttf"));
  for (const name of ["BorderOnly.png", "MyButtonNew.png", "Bonkipelago.png"]) {
    await copyFile(path.join(website, "public", "assets", name), path.join(dest, "assets", name));
  }
  await copyFile(path.join(repo, "shared", "game_data.json"), path.join(dest, "game_data.json"));
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const dest = process.argv[2];
  if (!dest) {
    console.error("usage: node stage.mjs <dest>");
    process.exit(1);
  }
  await stageOverlay(path.resolve(dest));
}