import { mapGateValue } from "./map-settings.js";
import { readChestSilver } from "./components/chest-silver.js";
import { deathLinkDeaths } from "./death-link.js";
import { characterWeaponMode } from "./weapon-settings.js";
import { questLocationNames } from "./components/quest-objectives.js";
import gameData from "../../shared/game_data.json";

function currentQuests() {
  const quests = [];
  for (const el of document.querySelectorAll("quest-objectives")) {
    quests.push(...el.objectives());
  }
  return quests;
}

function forcedYaml() {
  const el = document.querySelector("forced-items");
  const items = el ? el.items() : {};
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

function powerupYaml() {
  const el = document.querySelector("powerup-settings");
  const pick = el ? el.selection() : {};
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
${chestSilverYaml()}${shopYaml()}`;
}

function shopYaml() {
  const count = shopNumber("shop_locations", 0, 0, 100);
  const filler = shopNumber("shop_price_filler", 35, 0, 9999);
  return `  chest_locations: ${shopNumber("chest_locations", 12, 0, 100)}
  shop_refresh_max: ${shopNumber("shop_refresh_max", 6, 1, 20)}
  shop_skip_max: ${shopNumber("shop_skip_max", 6, 1, 20)}
  shop_banish_max: ${shopNumber("shop_banish_max", 6, 1, 20)}
  shop_locations: ${count}
  shop_character_requirements: ${shopCharacterRequirements()}
  shop_price_progression: ${shopNumber("shop_price_progression", 120, 0, 9999)}
  shop_price_useful: ${shopNumber("shop_price_useful", 70, 0, 9999)}
  shop_price_filler: ${filler}
  shop_price_trap: ${filler}
  shop_price_variance: ${shopNumber("shop_price_variance", 15, 0, 999)}
  shop_names: ${shopNames()}
  chest_upgrade_steps: ${shopNumber("chest_upgrade_steps", 0, 0, 20)}
  chest_upgrade_chests: ${shopNumber("chest_upgrade_chests", 1, 0, 20)}
  chest_upgrade_discount: ${shopNumber("chest_upgrade_discount", 5, 0, 100)}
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

function shopNumber(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const n = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(max, Math.max(min, n));
}

function chestSilverYaml() {
  const { prices, formula } = readChestSilver();
  return `${yamlList("chest_silver_prices", prices)}  chest_silver_formula: ${yamlString(formula)}
  archipelago_chests: ${shopNumber("archipelago_chests", 3, 0, 10)}
`;
}

function trapYaml() {
  const el = document.querySelector("trap-settings");
  const pick = el ? el.selection() : { enabled: false, traps: [] };
  const lines = [`  traps_enabled: ${pick.enabled ? "true" : "false"}`, "  traps:"];
  for (const trap of pick.traps) {
    const fields = Object.entries(trap.fields);
    if (!trap.on && !fields.length) continue;
    lines.push(`    ${trap.id}:`);
    if (fields.length) lines.push(`      enabled: ${trap.on ? "true" : "false"}`);
    lines.push(`      count: ${trap.count}`);
    for (const [key, value] of fields) {
      lines.push(`      ${key}: ${value}`);
    }
  }
  if (lines.length === 2) lines[1] = "  traps: {}";
  return `${lines.join("\n")}\n`;
}

function startingYaml() {
  const el = document.querySelector("starting-loadout");
  const pick = el
    ? el.selection()
    : {
        characters: [],
        characterCount: 1,
        items: [],
        itemCount: 1,
        itemMode: "all",
        rarityCounts: { common: 0, rare: 0, epic: 0, legendary: 0 },
      };
  const counts = pick.rarityCounts;
  return `${yamlList("starting_characters", pick.characters)}  starting_character_count: ${pick.characterCount}
${yamlList("starting_items", pick.items)}  starting_item_mode: ${pick.itemMode}
  starting_item_count: ${pick.itemCount}
  starting_item_common: ${counts.common}
  starting_item_rare: ${counts.rare}
  starting_item_epic: ${counts.epic}
  starting_item_legendary: ${counts.legendary}
`;
}

function slotCount(value) {
  const n = Math.round(Number(value));
  if (!Number.isFinite(n)) return 0;
  return Math.min(99, Math.max(0, n));
}

function runStartCount(option, options) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  if (el) return slotCount(el.value);
  return slotCount(options[option]);
}

function fogNumber(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const n = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(max, Math.max(min, n));
}

function runStartYaml(options) {
  const on = options.run_start_items === true || options.run_start_items === "true";
  return `  item_stack_caps: ${onOff(options.item_stack_caps, true)}
  run_start_items: ${on ? "true" : "false"}
  run_start_common: ${runStartCount("run_start_common", options)}
  run_start_rare: ${runStartCount("run_start_rare", options)}
  run_start_epic: ${runStartCount("run_start_epic", options)}
  run_start_legendary: ${runStartCount("run_start_legendary", options)}
`;
}

function rewardYaml() {
  const fillers = document.querySelector("filler-settings").selection().traps;
  const lines = [];
  for (const filler of fillers) {
    lines.push(`  reward_${filler.id}: ${filler.on ? filler.count : 0}`);
    for (const [field, value] of Object.entries(filler.fields))
      lines.push(`  reward_${filler.id}_${field}: ${value}`);
  }
  return lines.join("\n") + "\n";
}

function loadoutNumber(option, fallback) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const n = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(7, Math.max(1, n));
}

function loadoutYaml(options) {
  let weaponStart = loadoutNumber("starting_weapon_slots", 2);
  let weaponMax = loadoutNumber("max_weapon_slots", 4);
  let tomeStart = loadoutNumber("starting_tome_slots", 2);
  let tomeMax = loadoutNumber("max_tome_slots", 4);
  if (weaponMax < weaponStart) weaponMax = weaponStart;
  if (tomeMax < tomeStart) tomeMax = tomeStart;
  return `  starting_weapon_slots: ${weaponStart}
  max_weapon_slots: ${weaponMax}
  starting_tome_slots: ${tomeStart}
  max_tome_slots: ${tomeMax}
  randomize_character_weapons: ${characterWeaponMode(options.randomize_character_weapons)}
`;
}

function goalCount(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const n = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(max, Math.max(min, n));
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

function goalCharacters(id) {
  const el = document.getElementById(id);
  const pick = el ? el.selection() : {};
  const lines = [];
  for (const [name, count] of Object.entries(pick)) {
    if (count > 0) lines.push(`    ${name}: ${count}`);
  }
  if (!lines.length) return "  {}\n";
  return `\n${lines.join("\n")}\n`;
}

function goalCharacterList() {
  const el = document.getElementById("goal-character-picks");
  return el ? el.selection() : [];
}

function goalYaml(options) {
  const modes = ["off", "all", "percent", "amount", "specific"];
  const characters = modes.includes(options.goal_characters) ? options.goal_characters : "all";
  const characterPercent = Math.min(100, Math.max(1, Math.round(Number(options.goal_character_percent) || 50)));
  const characterAmount = Math.min(
    gameData.characters.length,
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
  goal_stage_wins: ${goalCount("goal_stage_wins", 0, 0, 999)}
  goal_forest_tier_1: ${goalCount("goal_forest_tier_1", 0, 0, 999)}
  goal_forest_tier_2: ${goalCount("goal_forest_tier_2", 0, 0, 999)}
  goal_forest_tier_3: ${goalCount("goal_forest_tier_3", 0, 0, 999)}
  goal_desert_tier_1: ${goalCount("goal_desert_tier_1", 0, 0, 999)}
  goal_desert_tier_2: ${goalCount("goal_desert_tier_2", 0, 0, 999)}
  goal_desert_tier_3: ${goalCount("goal_desert_tier_3", 0, 0, 999)}
  goal_graveyard_wins: ${goalCount("goal_graveyard_wins", 0, 0, 999)}
  goal_win_mode: ${goalEnum("goal_win_mode", "each_character")}
  goal_character_wins: ${goalCount("goal_character_wins", 0, 0, 999)}
  goal_wins:${goalCharacters("goal-win-characters")}  goal_level_mode: ${goalEnum("goal_level_mode", "each_character")}
  goal_character_levels: ${goalCount("goal_character_levels", 0, 0, 999)}
  goal_levels:${goalCharacters("goal-level-characters")}`;
}

function onOff(value, fallback) {
  if (value === false || value === "false" || value === 0 || value === "0") return "false";
  if (value === true || value === "true" || value === 1 || value === "1") return "true";
  return fallback ? "true" : "false";
}

export function buildYaml(options = currentOptions()) {
  const mapProgression = options.map_progression || "progressive_tiers";
  const fogged = options.fogged_map || "unlock";
  const fogVision = fogNumber("fog_vision", 60, 25, 200);
  const fogSteps = fogNumber("fog_steps", 5, 2, 5);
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
    Megabonk: 1.0.1

Megabonk:
  progression_balancing: ${Number.isFinite(balancing) ? balancing : 50}
  accessibility: ${accessibility}
  reward_preference: ${options.reward_preference || "both"}
  map_progression: ${mapProgression}
  map_gate: ${options.map_gate || "items"}
  map_desert_progress: ${options.map_desert_progress ?? 20}
  map_graveyard_progress: ${options.map_graveyard_progress ?? 40}
  map_desert_characters: ${options.map_desert_characters ?? 3}
  map_graveyard_characters: ${options.map_graveyard_characters ?? 6}
  fogged_map: ${fogged}
  fog_vision: ${fogVision}
  fog_steps: ${fogSteps}
${goalYaml(options)}${startingYaml()}${runStartYaml(options)}${rewardYaml()}${loadoutYaml(options)}${powerupYaml()}${shrineYaml(options)}${interactableYaml(options)}${trapYaml()}${questYaml(currentQuests())}${forcedYaml()}  death_link_deaths: ${deaths}
  death_link_message: ${yamlString(message)}
  death_link_reset_on_receive: ${reset}
  death_link_forced_death: ${forced}
`;
}
