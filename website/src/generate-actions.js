import { buildYaml } from "./generate-yaml.js";
import { playSound } from "./sounds.js";

function download(name, text) {
  const blob = new Blob([text], { type: "application/x-yaml" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}

function setStatus(text) {
  const el = document.querySelector("#generate-status");
  el.hidden = !text;
  el.textContent = text;
}

function blocked() {
  const box = document.querySelector("#generate-errors");
  const missingEnemy = [...document.querySelectorAll("quest-objectives")].some(el =>
    el.objectives().some(quest => ["kill", "weapon_kill"].includes(quest.kind) && quest.enemy === "none"));
  return missingEnemy || (box && !box.hidden);
}

function bind() {
  document.querySelector("#download-yaml").addEventListener("click", () => {
    if (blocked()) return;
    try {
      download("megabonk.yaml", buildYaml());
      playSound("assets/Enter5.ogg");
      setStatus("Downloaded megabonk.yaml.");
    } catch (error) {
      setStatus(error.message);
    }
  });

  if (!import.meta.env.DEV) return;

  document.querySelector("#local-generate").addEventListener("click", async () => {
    if (blocked()) return;
    const button = document.querySelector("#local-generate button");
    button.disabled = true;
    setStatus("Building the world and generating a seed...");
    try {
      const response = await fetch("/api/local-generate", {
        method: "POST",
        headers: { "content-type": "text/yaml" },
        body: buildYaml(),
      });
      const data = await response.json();
      if (!response.ok || !data.ok) {
        throw new Error(data.error || "Local generate failed.");
      }
      setStatus(`Player file: ${data.yamlPath}\nSeed: ${data.zipPath}`);
      playSound("assets/Enter5.ogg");
    } catch (error) {
      setStatus(error.message);
    } finally {
      button.disabled = blocked();
    }
  });
}

if (document.readyState === "loading") {
  document.addEventListener("DOMContentLoaded", bind);
} else {
  bind();
}