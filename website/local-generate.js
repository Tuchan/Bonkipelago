import { spawn } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const support = path.join(os.homedir(), "Library/Application Support/Archipelago");
const playersDir = path.join(support, "Players");
const outputDir = path.join(support, "output");
const archipelago = "/Users/tuchan/Desktop/Dev/Archipelago";
const python = path.join(archipelago, "venv/bin/python");

function generationError(text) {
  const cut = text.indexOf("\nAll Placements:");
  const useful = cut === -1 ? text : text.slice(0, cut);
  const player = useful.indexOf("error(s) in player files");
  const focus = player === -1 ? useful : useful.slice(player);
  const lines = focus.split("\n").filter((line) => line.trim());
  return lines.slice(-12).join("\n").slice(0, 1200);
}

function run(command, args, options) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, {
      ...options,
      stdio: ["ignore", "pipe", "pipe"],
    });
    let stdout = "";
    let stderr = "";
    child.stdout.on("data", (chunk) => {
      stdout += chunk;
    });
    child.stderr.on("data", (chunk) => {
      stderr += chunk;
    });
    child.on("error", reject);
    child.on("close", (code) => {
      if (code === 0) resolve({ stdout, stderr });
      else {
        const text = (stderr || stdout).trim();
        reject(new Error(generationError(text) || `${command} exited ${code}`));
      }
    });
  });
}

export async function generateLocally(yaml) {
  if (!yaml.includes("game: Megabonk")) {
    throw new Error("Refusing to write a file that is not a Megabonk yaml.");
  }
  fs.mkdirSync(playersDir, { recursive: true });
  fs.mkdirSync(outputDir, { recursive: true });
  const yamlPath = path.join(playersDir, "megabonk.yaml");
  fs.writeFileSync(yamlPath, yaml.endsWith("\n") ? yaml : `${yaml}\n`);

  await run("bash", [path.join(repoRoot, "APWorld/build_apworld.sh")], {
    cwd: repoRoot,
  });

  const started = Date.now();
  await run(
    python,
    [path.join(repoRoot, "website/local_generate.py"), playersDir, outputDir],
    {
      cwd: archipelago,
      env: {
        ...process.env,
        ARCHIPELAGO_ROOT: archipelago,
        ARCHIPELAGO_SUPPORT: support,
      },
    }
  );

  const zip = fs
    .readdirSync(outputDir)
    .filter((name) => name.endsWith(".zip"))
    .map((name) => ({
      name,
      mtime: fs.statSync(path.join(outputDir, name)).mtimeMs,
    }))
    .filter((file) => file.mtime >= started - 1000)
    .sort((a, b) => b.mtime - a.mtime)[0];

  return {
    ok: true,
    yamlPath,
    zipPath: zip ? path.join(outputDir, zip.name) : outputDir,
  };
}

export function localGeneratePlugin() {
  return {
    name: "local-generate",
    configureServer(server) {
      server.middlewares.use("/api/local-generate", (req, res) => {
        if (req.method !== "POST") {
          res.statusCode = 405;
          res.end("POST only");
          return;
        }
        const chunks = [];
        let size = 0;
        req.on("data", (chunk) => {
          size += chunk.length;
          if (size > 200_000) {
            res.statusCode = 413;
            res.end("yaml too large");
            req.destroy();
            return;
          }
          chunks.push(chunk);
        });
        req.on("end", () => {
          generateLocally(Buffer.concat(chunks).toString("utf8"))
            .then((result) => {
              res.setHeader("content-type", "application/json");
              res.end(JSON.stringify(result));
            })
            .catch((error) => {
              res.statusCode = 500;
              res.setHeader("content-type", "application/json");
              res.end(
                JSON.stringify({
                  ok: false,
                  error: error.message || String(error),
                })
              );
            });
        });
      });
    },
  };
}