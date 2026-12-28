import gameData from "../../shared/game_data.json" with { type: "json" };
import { bounds, randomGroup, roll } from "./random-ranges.js";
import { tiers } from "./tiers.js";

export function tierWinCounts(settings, randomize = false) {
  const result = {};
  if (settings.goal_tier_mode === "off") return result;
  const roster = settings.enabled_characters ?? gameData.characters;
  for (const [tier, counts] of Object.entries(settings.goal_tier_wins ?? {})) {
    if (!tiers.includes(tier)) continue;
    for (const name of roster) {
      const pair = bounds(`goal_tier_wins.${tier}.${name}`, counts[name] ?? 0, 0, 999, settings.ranges ?? {});
      const count = randomize ? roll(pair) : pair[0];
      if (count > 0) (result[tier] ??= {})[name] = count;
    }
  }
  return result;
}

export function stageCountKey(tier) {
  return tier === "Graveyard" ? "goal_graveyard_wins" : "goal_" + tier.toLowerCase().replace(" ", "_tier_");
}

export const WIN_TIER_WARNINGS = {
  stage: "Select at least one tier for stage wins.",
  win: "Select at least one tier for character wins.",
};

export function tierFilter(value) {
  if (value == null || value === "any" || value === "") return tiers;
  const keys = (Array.isArray(value) ? value : [value]).map(tier => String(tier).trim().toLowerCase().replace("_", " "));
  const selected = tiers.filter(tier => keys.includes(tier.toLowerCase()));
  if (selected.length !== new Set(keys).size) throw new Error("Unknown win tier.");
  return selected;
}

export function stageLimitWarning(mode, unique, size, maximum, selected = tiers) {
  if (unique !== "true" && unique !== true) return "";
  const keys = mode === "per_tier" ? selected.map(stageCountKey) : ["overall", "total"].includes(mode) ? ["goal_stage_wins"] : [];
  if (keys.some(key => maximum(key) > size)) {
    return `One win per character allows up to ${size} wins per target. Lower the count or range, enable more characters, or turn the limit off.`;
  }
  return "";
}

export function characterGoalYaml(kind, slot) {
  const roster = slot.enabled_characters;
  const mode = slot[`goal_${kind}_mode`];
  const ranges = slot.ranges ?? {};
  const counter = (key, min, max) => roll(bounds(key, slot[key], min, max, ranges));
  const key = `goal_${kind}s`;
  const group = mode === "random_group";
  let pick;
  if (group || mode === "any_characters") {
    const size = counter(`goal_${kind}_size`, 1, roster.length);
    const target = counter(`goal_${kind}_target`, 1, 999);
    if (!group) {
      return `  goal_${kind}_mode: any_characters
  goal_${kind}_size: ${size}
  goal_${kind}_target: ${target}
`;
    }
    pick = randomGroup(roster, size, target);
  } else {
    pick = slot[key];
  }
  const lines = [];
  for (const [name, fixed] of Object.entries(pick)) {
    const count = group ? fixed : roll(bounds(`${key}.${name}`, fixed, 0, 999, ranges));
    if (count > 0) lines.push(`    ${name}: ${count}`);
  }
  return `  goal_${kind}_mode: ${group ? "per_character" : mode}
  goal_character_${kind}s: ${counter(`goal_character_${kind}s`, 0, 999)}
  ${key}:${lines.length ? "\n" + lines.join("\n") : " {}"}\n`;
}
