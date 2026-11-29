import path from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";
import { localGeneratePlugin } from "./local-generate.mjs";
import { stageOverlay } from "./overlay/stage.mjs";

const websiteDir = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(websiteDir, "..");

function overlayPlugin() {
  return {
    name: "overlay-pages",
    async closeBundle() {
      await stageOverlay(path.resolve(websiteDir, "dist/overlay"));
    },
  };
}

function publicSitePlugin() {
  return {
    name: "public-site",
    transformIndexHtml: {
      order: "pre",
      handler(html, ctx) {
        if (ctx.server) return html;
        return html.replace(/<span class="local-only">[\s\S]*?<\/span>/g, "")
          .replace(/\s*<bonk-button\s+id="local-generate"[\s\S]*?<\/bonk-button>/, "");
      },
    },
  };
}

export default defineConfig({
  base: "./",
  publicDir: "public",
  server: {
    fs: {
      allow: [repoRoot],
    },
  },
  build: {
    rollupOptions: {
      input: {
        main: path.resolve(websiteDir, "index.html"),
        dev: path.resolve(websiteDir, "dev.html"),
        questTuning: path.resolve(websiteDir, "quest-tuning.html"),
      },
    },
  },
  plugins: [localGeneratePlugin(), publicSitePlugin(), overlayPlugin()],
});