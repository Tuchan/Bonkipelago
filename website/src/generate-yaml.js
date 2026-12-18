import { randomGroup, roll, rolled } from "./random-ranges.js";
import { planSlot } from "./slot-plan.js";
import { currentSettings } from "./template-state.js";
import { mapGateValue } from "./map-settings.js";
import { readChestSilver } from "./components/chest-silver.js";
import { deathLinkDeaths } from "./death-link.js";
import { characterWeaponMode } from "./weapon-settings.js";
import { questLocationNames } from "./components/quest-objectives.js";
import worldManifest from "../../APWorld/megabonk/archipelago.json";
import gameData from "../../shared/game_data.json";

function currentQuests(planned) {
  const quests = [];
  for (const el of document.querySelectorAll("quest-objectives")) {
    const offset = quests.length;
    quests.push(...el.objectives((pair, key, index) =>
      key === "characterCount" ? planned[offset + index].characterCount : roll(pair)));
  }
  return quests;
}

function forcedYaml(items) {
  const names = Object.keys(items);
  if (!names.length) return "  forced_items: {}\n";
  const lines = ["  forced_items:"];
  for (const name of names) lines.push(`    ${yamlString(name)}: ${items[name]}`);
  return `${lines.join("\n")}\n`;
}

function questPool(quest) {
  if (Array.isArray(quest.characters)) return quest.characters;
  return gameData.characters;
}

function questYaml(quests) {
  if (quests.length === 0) return "  quests: []\n";
  const lines = ["  quests:"];
  const roster = gameData.characters.length;
  for (const quest of quests) {
    const pool = quest.scope === "character" ? questPool(quest) : null;
    const give =
      pool && Number.isFinite(quest.characterCount) ? quest.characterCount : pool?.length;
    if (pool && give !== pool.length) lines.push(`    # Rolls ${give} from ${pool.length} characters`);
    else for (const name of questLocationNames(quest)) lines.push(`    # ${name}`);
    lines.push(`    - scope: ${quest.scope}`, `      kind: ${quest.kind}`);
    lines.push(`      progression: ${quest.progression === "exclude" ? "exclude" : "allow"}`);
    if (quest.kind === "kill") lines.push(`      enemy: ${quest.enemy}`);
    const writeTiers = () => {
      lines.push("      tiers:");
      for (const tier of quest.tiers) lines.push(`        - ${tier}`);
    };
    if (quest.kind === "complete_tier") {
      lines.push(`      rule: ${quest.rule}`);
      writeTiers();
    } else if (quest.kind === "survive_swarm") {
      lines.push(`      seconds: ${quest.seconds}`);
      writeTiers();
    } else if (quest.kind === "greed_shrines") {
      if (quest.live) lines.push("      live: true");
      writeTiers();
    } else if (quest.kind === "weapon_kill" || quest.kind === "weapon_level") {
      lines.push(`      weapon: ${quest.weapon}`);
      if (quest.kind === "weapon_level") lines.push(`      level: ${quest.level}`);
      else lines.push(`      count: ${quest.count}`);
      writeTiers();
    } else if (quest.kind === "tome_level") {
      lines.push(`      tome: ${quest.tome}`, `      level: ${quest.level}`);
      writeTiers();
    } else if (quest.kind === "character_level") {
      lines.push(`      level: ${quest.level}`);
      if (quest.scope === "global") lines.push(`      amount: ${quest.amount}`);
    } else if (quest.kind === "run_level") {
      lines.push(`      level: ${quest.level}`);
      writeTiers();
    } else if (quest.kind === "blow_microwave") {
      lines.push(`      count: ${quest.count}`);
      if (Array.isArray(quest.rarities) && quest.rarities.length) {
        lines.push("      rarities:");
        for (const rarity of quest.rarities) lines.push(`        - ${rarity}`);
      }
      writeTiers();
    } else {
      lines.push(`      count: ${quest.count}`);
      writeTiers();
    }
    for (const field of ["enemies", "weapons", "tomes"]) {
      if (quest[field]?.length) lines.push(`      ${field}: [${quest[field].join(", ")}]`);
    }
    if (quest.kind === "weapon_kill" && quest.enemy && quest.enemy !== "any") lines.push(`      enemy: ${quest.enemy}`);
    if (quest.count_mode) lines.push(`      count_mode: ${quest.count_mode}`);
    if (pool && !(pool.length === roster && give === roster)) {
      lines.push(`      character_count: ${give}`);
      if (pool.length !== roster) {
        lines.push("      characters:");
        for (const name of pool) lines.push(`        - ${name}`);
      }
    }
  }
  return `${lines.join("\n")}\n`;
}

const DEFAULT_DEATH_LINK_MESSAGE = "{player} is ded, maybe him skill issue?";

export function currentOptions() {
  const options = {};
  for (const el of document.querySelectorAll("setting-enum[option]")) {
    const values = (el.getAttribute("values") || "")
      .split("|")
      .map((value) => value.trim())
      .filter(Boolean);
    options[el.getAttribute("option")] = values[el._i] ?? values[0];
  }
  for (const el of document.querySelectorAll("setting-slider[option]")) {
    options[el.getAttribute("option")] = el._sliderValue;
  }
  options.map_gate = mapGateValue();
  options.death_link_deaths = deathLinkDeaths();
  for (const el of document.querySelectorAll("text-box[option]")) {
    options[el.getAttribute("option")] = el.value;
  }
  return options;
}

function fieldText(id) {
  const el = document.getElementById(id);
  return el && typeof el.value === "string" ? el.value.trim() : "";
}

function yamlString(value) {
  return `"${String(value).replace(/\\/g, "\\\\").replace(/"/g, '\\"')}"`;
}

function yamlList(name, values) {
  if (!values.length) return `  ${name}: []\n`;
  return `  ${name}:\n${values.map((value) => `    - ${value}`).join("\n")}\n`;
}

function powerupYaml(pick) {
  const ids = Object.keys(gameData.powerups);
  const lines = ["  powerups:"];
  for (const id of ids) lines.push(`    ${id}: ${pick[id] ? "true" : "false"}`);
  return `${lines.join("\n")}\n`;
}

function shrineYaml(options) {
  const mode = options.shrine_randomization;
  const value = mode === "charge" || mode === "charge_and_stats" ? mode : "off";
  return `  shrine_randomization: ${value}\n`;
}

function interactableYaml(options) {
  const moai = options.moai_unlock === true || options.moai_unlock === "true" ? "true" : "false";
  const balance = options.balance_shrine === true || options.balance_shrine === "true" ? "true" : "false";
  const shady = options.shady_guys === "unlock" || options.shady_guys === "rarities" ? options.shady_guys : "off";
  const microwave = options.microwave === "unlock" || options.microwave === "tiers" ? options.microwave : "off";
  const pots = options.pots === "unlock" || options.pots === "types" ? options.pots : "off";
  const tumbleweeds = options.tumbleweed_unlock === true || options.tumbleweed_unlock === "true" ? "true" : "false";
  const chests = options.chests === "unlock" || options.chests === "types" ? options.chests : "off";
  const crypt = options.crypt_unlock === true || options.crypt_unlock === "true" ? "true" : "false";
  const difficulty = options.difficulty_shrines === "unlock" || options.difficulty_shrines === "types" ? options.difficulty_shrines : "off";
  const succ = options.succ_shrine === true || options.succ_shrine === "true" ? "true" : "false";
  return `  moai_unlock: ${moai}
  balance_shrine: ${balance}
  shady_guys: ${shady}
  microwave: ${microwave}
  pots: ${pots}
  tumbleweed_unlock: ${tumbleweeds}
  chests: ${chests}
  crypt_unlock: ${crypt}
  difficulty_shrines: ${difficulty}
  succ_shrine: ${succ}
${chestSilverYaml(options)}${shopYaml(options)}`;
}

function shopYaml(slot) {
  const filler = counter("shop_price_filler", 35, 0, 9999);
  return `  chest_locations: ${slot.chest_locations}
  shop_refresh_max: ${slot.shop_refresh_max}
  shop_skip_max: ${slot.shop_skip_max}
  shop_banish_max: ${slot.shop_banish_max}
  shop_locations: ${slot.shop_locations}
  shop_character_requirements: ${shopCharacterRequirements()}
  shop_price_progression: ${counter("shop_price_progression", 120, 0, 9999)}
  shop_price_useful: ${counter("shop_price_useful", 70, 0, 9999)}
  shop_price_filler: ${filler}
  shop_price_trap: ${filler}
  shop_price_variance: ${counter("shop_price_variance", 15, 0, 999)}
  shop_names: ${shopNames()}
  chest_upgrade_steps: ${slot.chest_upgrade_steps}
  chest_upgrade_chests: ${slot.chest_upgrade_chests}
  chest_upgrade_discount: ${counter("chest_upgrade_discount", 5, 0, 100)}
`;
}

function shopCharacterRequirements() {
  const el = document.querySelector('setting-enum[option="shop_character_requirements"]');
  return el && el._i === 0 ? "false" : "true";
}

function shopNames() {
  const el = document.querySelector('setting-enum[option="shop_names"]');
  const values = (el?.getAttribute("values") || "off|slot|both").split("|");
  const value = values[el?._i] || "off";
  if (value === "slot" || value === "both") return value;
  return "off";
}

function counter(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const n = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(n)) return fallback;
  return rolled(option, n, min, max);
}

function chestSilverYaml(slot) {
  const { prices, formula } = readChestSilver();
  const costs = prices.slice(0, slot.chest_locations);
  return `${yamlList("chest_silver_prices", costs)}  chest_silver_formula: ${yamlString(formula)}
  archipelago_chests: ${slot.archipelago_chests}
`;
}

function trapYaml(slot) {
  const el = document.querySelector("trap-settings");
  const counts = new Map(slot.traps.map(trap => [trap.id, trap.count]));
  const pick = el.selection(rolled);
  const lines = [`  traps_enabled: ${pick.enabled ? "true" : "false"}`, "  traps:"];
  for (const trap of pick.traps) {
    const fields = Object.entries(trap.fields);
    if (!trap.on && !fields.length) continue;
    lines.push(`    ${trap.id}:`);
    if (fields.length) lines.push(`      enabled: ${trap.on ? "true" : "false"}`);
    lines.push(`      count: ${counts.get(trap.id) ?? trap.count}`);
    for (const [key, value] of fields) {
      lines.push(`      ${key}: ${value}`);
    }
  }
  if (lines.length === 2) lines[1] = "  traps: {}";
  return `${lines.join("\n")}\n`;
}

function startingYaml(slot) {
  return `${yamlList("enabled_characters", slot.enabled_characters)}${yamlList("starting_characters", slot.starting_characters)}  starting_character_count: ${slot.starting_character_count}
${yamlList("starting_items", slot.starting_items)}  starting_item_mode: ${slot.starting_item_mode}
  starting_item_count: ${slot.starting_item_count}
  starting_item_common: ${slot.starting_item_common}
  starting_item_rare: ${slot.starting_item_rare}
  starting_item_epic: ${slot.starting_item_epic}
  starting_item_legendary: ${slot.starting_item_legendary}
`;
}

function runStartYaml(slot) {
  return `  item_stack_caps: ${onOff(slot.item_stack_caps, true)}
  run_start_items: ${onOff(slot.run_start_items, false)}
  run_start_item_timing: ${slot.run_start_item_timing}
  run_start_common: ${slot.run_start_common}
  run_start_rare: ${slot.run_start_rare}
  run_start_epic: ${slot.run_start_epic}
  run_start_legendary: ${slot.run_start_legendary}
`;
}

function rewardYaml(slot) {
  const fillers = document.querySelector("filler-settings").selection(rolled).traps;
  const lines = [`  skins_in_pool: ${slot.skins_in_pool}`, `  hats_in_pool: ${slot.hats_in_pool}`];
  for (const filler of fillers) {
    const key = `reward_${filler.id}`;
    lines.push(`  ${key}: ${slot[key]}`);
    for (const [field, value] of Object.entries(filler.fields))
      lines.push(`  reward_${filler.id}_${field}: ${value}`);
  }
  return lines.join("\n") + "\n";
}

function loadoutYaml(slot) {
  return `  starting_weapon_slots: ${slot.starting_weapon_slots}
  max_weapon_slots: ${slot.max_weapon_slots}
  starting_tome_slots: ${slot.starting_tome_slots}
  max_tome_slots: ${slot.max_tome_slots}
  randomize_character_weapons: ${characterWeaponMode(slot.randomize_character_weapons)}
`;
}

function goalEnum(option, fallback) {
  const el = document.querySelector(`setting-enum[option="${option}"]`);
  if (!el) return fallback;
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  return values[el._i] ?? values[0] ?? fallback;
}

function characterGoal(kind, roster) {
  const mode = goalEnum(`goal_${kind}_mode`, "each_character");
  const key = `goal_${kind}s`;
  const group = mode === "random_group";
  const pick = group
    ? randomGroup(roster, counter(`goal_${kind}_size`, 5, 1, roster.length),
        counter(`goal_${kind}_target`, 1, 1, 999))
    : document.getElementById(`goal-${kind}-characters`).selection();
  const lines = [];
  for (const [name, fixed] of Object.entries(pick)) {
    const count = group ? fixed : rolled(`${key}.${name}`, fixed, 0, 999);
    if (count > 0) lines.push(`    ${name}: ${count}`);
  }
  return `  goal_${kind}_mode: ${group ? "per_character" : mode}
  goal_character_${kind}s: ${counter(`goal_character_${kind}s`, 0, 0, 999)}
  ${key}:${lines.length ? "\n" + lines.join("\n") : " {}"}\n`;
}

function goalCharacterList() {
  const el = document.getElementById("goal-character-picks");
  return el ? el.selection() : [];
}

function goalYaml(options, roster) {
  const modes = ["off", "all", "percent", "amount", "specific"];
  const characters = modes.includes(options.goal_characters) ? options.goal_characters : "all";
  const characterPercent = Math.min(100, Math.max(1, Math.round(Number(options.goal_character_percent) || 50)));
  const characterAmount = Math.min(
    roster.length,
    Math.max(1, Math.round(Number(options.goal_character_amount) || 10)),
  );
  const track = goalEnum("goal_track", "off");
  const checks = Math.min(100, Math.max(1, Math.round(Number(options.goal_checks) || 50)));
  const items = Math.min(100, Math.max(1, Math.round(Number(options.goal_items) || 50)));
  const progress = Math.min(100, Math.max(1, Math.round(Number(options.goal_progress) || 50)));
  return `  goal_characters: ${characters}
  goal_character_percent: ${characterPercent}
  goal_character_amount: ${characterAmount}
${yamlList("goal_character_list", goalCharacterList())}  goal_track: ${track}
  goal_checks: ${checks}
  goal_items: ${items}
  goal_progress: ${progress}
  goal_stage_mode: ${goalEnum("goal_stage_mode", "overall")}
  goal_stage_wins: ${counter("goal_stage_wins", 0, 0, 999)}
  goal_forest_tier_1: ${counter("goal_forest_tier_1", 0, 0, 999)}
  goal_forest_tier_2: ${counter("goal_forest_tier_2", 0, 0, 999)}
  goal_forest_tier_3: ${counter("goal_forest_tier_3", 0, 0, 999)}
  goal_desert_tier_1: ${counter("goal_desert_tier_1", 0, 0, 999)}
  goal_desert_tier_2: ${counter("goal_desert_tier_2", 0, 0, 999)}
  goal_desert_tier_3: ${counter("goal_desert_tier_3", 0, 0, 999)}
  goal_graveyard_wins: ${counter("goal_graveyard_wins", 0, 0, 999)}
${characterGoal("win", roster)}${characterGoal("level", roster)}`;
}

function onOff(value, fallback) {
  if (value === false || value === "false" || value === 0 || value === "0") return "false";
  if (value === true || value === "true" || value === 1 || value === "1") return "true";
  return fallback ? "true" : "false";
}

export function buildYaml(options = currentOptions()) {
  const { settings: slot, summary } = planSlot(currentSettings(), true);
  if (summary.warnings.length) throw new Error(summary.warnings.join(" "));
  options = { ...options };
  for (const slider of document.querySelectorAll("setting-slider[option]")) {
    const key = slider.getAttribute("option");
    if (key === "death_link_deaths" && !options[key]) continue;
    options[key] = rolled(key, options[key] ?? slider._sliderValue, slider.min, slider.max);
  }
  const mapProgression = slot.map_progression || "progressive_tiers";
  const fogged = slot.fogged_map || "unlock";
  const fogVision = counter("fog_vision", 60, 25, 200);
  const fogSteps = slot.fog_steps;
  const balancing = Math.min(99, Math.max(0, Math.round(Number(options.progression_balancing ?? 50))));
  const accessibility = options.accessibility === "minimal" ? "minimal" : "full";
  const slotName = fieldText("slot-name") || "Bonker{number}";
  const description = fieldText("yaml-description");
  const deaths = Number.isFinite(Number(options.death_link_deaths))
    ? Math.max(0, Math.round(Number(options.death_link_deaths)))
    : 0;
  const message = String(options.death_link_message || "").trim() || DEFAULT_DEATH_LINK_MESSAGE;
  const reset = options.death_link_reset_on_receive === false || options.death_link_reset_on_receive === "false"
    ? "false"
    : "true";
  const forced = options.death_link_forced_death === true || options.death_link_forced_death === "true"
    ? "true"
    : "false";
  return `name: ${yamlString(slotName)}
description: ${yamlString(description)}
game: Megabonk
requires:
  version: 0.6.6
  game:
    Megabonk: ${worldManifest.world_version}

Megabonk:
  progression_balancing: ${Number.isFinite(balancing) ? balancing : 50}
  accessibility: ${accessibility}
  character_completion: ${slot.character_completion}
  character_completion_quests: ${options.character_completion_quests}
  character_completion_chests: ${options.character_completion_chests}
  reward_preference: ${options.reward_preference || "both"}
  map_progression: ${mapProgression}
  map_gate: ${slot.map_gate || "items"}
  map_desert_progress: ${options.map_desert_progress ?? 20}
  map_graveyard_progress: ${options.map_graveyard_progress ?? 40}
  map_desert_characters: ${options.map_desert_characters ?? 3}
  map_graveyard_characters: ${options.map_graveyard_characters ?? 6}
  fogged_map: ${fogged}
  fog_vision: ${fogVision}
  fog_steps: ${fogSteps}
${goalYaml(options, slot.enabled_characters)}${startingYaml(slot)}${runStartYaml(slot)}${rewardYaml(slot)}${loadoutYaml(slot)}${powerupYaml(slot.powerups)}${shrineYaml(slot)}${interactableYaml(slot)}${trapYaml(slot)}${questYaml(currentQuests(slot.quests))}${forcedYaml(slot.forced_items)}  death_link_deaths: ${deaths}
  death_link_message: ${yamlString(message)}
  death_link_reset_on_receive: ${reset}
  death_link_forced_death: ${forced}
`;
}
