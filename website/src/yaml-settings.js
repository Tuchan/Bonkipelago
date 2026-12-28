import { parse } from "yaml";

const DATA_MAPS = new Set(["goal_wins", "goal_tier_wins", "goal_levels", "forced_items", "powerups"]);

function unweight(value) {
  if (!value || typeof value !== "object" || Array.isArray(value)) return value;
  const entries = Object.entries(value);
  if (!entries.length || !entries.every(([, weight]) => typeof weight === "number")) return value;
  let best = entries[0][0];
  let bestWeight = entries[0][1];
  for (const [key, weight] of entries) {
    if (weight > bestWeight) {
      best = key;
      bestWeight = weight;
    }
  }
  return best;
}

function trapsFromBlock(block) {
  const raw = block.traps;
  if (Array.isArray(raw)) return raw;
  if (!raw || typeof raw !== "object") return [];
  const enabled = unweight(block.traps_enabled);
  const off = enabled === false || enabled === "false";
  const traps = [];
  for (const [id, value] of Object.entries(raw)) {
    if (!value || typeof value !== "object" || Array.isArray(value)) continue;
    const trap = { ...value, id };
    if (off) trap.enabled = false;
    traps.push(trap);
  }
  return traps;
}

export function settingsFromYaml(text) {
  const data = parse(text);
  if (!data || typeof data !== "object" || Array.isArray(data)) return null;
  const block = data.Megabonk;
  if (!block || typeof block !== "object" || Array.isArray(block)) return null;
  const settings = {};
  for (const [key, value] of Object.entries(block)) {
    if (key === "traps" || key === "traps_enabled") continue;
    settings[key] = DATA_MAPS.has(key) ? value : unweight(value);
  }
  if ("traps" in block || "traps_enabled" in block) settings.traps = trapsFromBlock(block);
  const title = typeof data.name === "string" ? data.name.trim() : "";
  const description = typeof data.description === "string" ? data.description.trim() : "";
  return {
    title: title || "Imported",
    credit: "",
    description,
    settings,
    slotName: title || "Bonker{number}",
    yamlDescription: description,
  };
}