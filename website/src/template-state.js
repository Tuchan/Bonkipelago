import { loadRanges, ranges, validRanges } from "./random-ranges.js";
import { mapGateValue, setMapGate } from "./map-settings.js";
import { DEFAULT_FORMULA, MAX_PRICE } from "./chest-price.js";
import { loadChestSilver, readChestSilver } from "./components/chest-silver.js";
import { deathLinkDeaths } from "./death-link.js";
import { characterWeaponMode } from "./weapon-settings.js";
import { tierFilter } from "./goal-options.js";
import { syncCompletion, syncGoal, tierGrids } from "./goal-settings.js";
import { sanitizePowerups } from "./components/powerup-settings.js";
import { canonicalItemName, disabledPoolItems } from "./item-names.js";
import gameData from "../../shared/game_data.json";

const CHARACTER_IDS = new Set(gameData.characters);
const CHARACTER_TOTAL = gameData.characters.length;

const KEYS = [
  "progression_balancing",
  "accessibility",
  "progression_pace",
  "map_progression",
  "map_gate",
  "map_desert_characters",
  "map_graveyard_characters",
  "map_desert_progress",
  "map_graveyard_progress",
  "fogged_map",
  "fog_vision",
  "fog_steps",
  "enabled_characters",
  "character_completion",
  "character_completion_quests",
  "character_completion_chests",
  "starting_characters",
  "starting_character_count",
  "starting_items",
  "starting_item_mode",
  "starting_item_count",
  "starting_item_common",
  "starting_item_rare",
  "starting_item_epic",
  "starting_item_legendary",
  "item_stack_caps",
  "run_start_items",
  "run_start_item_timing",
  "run_start_common",
  "run_start_rare",
  "run_start_epic",
  "run_start_legendary",
  "skins_in_pool",
  "hats_in_pool",
  "reward_chest",
  "reward_moai",
  "reward_shrine",
  "reward_gold",
  "reward_silver",
  "reward_gold_amount",
  "reward_gold_variance",
  "reward_silver_amount",
  "reward_silver_variance",
  "reward_gold_mode",
  "reward_gold_percent",
  "reward_silver_mode",
  "reward_silver_percent",
  "randomize_character_weapons",
  "starting_weapon_slots",
  "max_weapon_slots",
  "starting_tome_slots",
  "max_tome_slots",
  "goal_characters",
  "goal_character_percent",
  "goal_character_amount",
  "goal_character_list",
  "goal_track",
  "goal_checks",
  "goal_items",
  "goal_progress",
  "goal_stage_mode",
  "goal_stage_tier",
  "goal_stage_unique",
  "goal_stage_wins",
  "goal_forest_tier_1",
  "goal_forest_tier_2",
  "goal_forest_tier_3",
  "goal_desert_tier_1",
  "goal_desert_tier_2",
  "goal_desert_tier_3",
  "goal_graveyard_wins",
  "goal_win_mode",
  "goal_win_tier",
  "goal_win_size",
  "goal_win_target",
  "goal_tier_mode",
  "goal_tier_wins",
  "goal_character_wins",
  "goal_wins",
  "goal_level_mode",
  "goal_level_size",
  "goal_level_target",
  "goal_character_levels",
  "goal_levels",
  "powerups",
  "shrine_randomization",
  "moai_unlock",
  "balance_shrine",
  "shady_guys",
  "microwave",
  "pots",
  "tumbleweed_unlock",
  "chests",
  "crypt_unlock",
  "chest_silver_prices",
  "chest_silver_formula",
  "archipelago_chests",
  "chest_locations",
  "shop_refresh_max",
  "shop_skip_max",
  "shop_banish_max",
  "shop_locations",
  "shop_character_requirements",
  "shop_price_progression",
  "shop_price_useful",
  "shop_price_filler",
  "shop_price_trap",
  "shop_price_variance",
  "shop_names",
  "chest_upgrade_steps",
  "chest_upgrade_chests",
  "chest_upgrade_discount",
  "difficulty_shrines",
  "succ_shrine",
  "traps",
  "reward_preference",
  "quests",
  "forced_items",
  "death_link_deaths",
  "death_link_message",
  "death_link_reset_on_receive",
  "death_link_forced_death",
];

const DEFAULT_DEATH_LINK_MESSAGE = "{player} is ded, maybe him skill issue?";

function choiceMode(value, splitName) {
  if (value === 1 || value === "1" || value === "unlock") return "unlock";
  if (value === 2 || value === "2" || value === splitName) return splitName;
  return "off";
}

function shrineMode(value) {
  if (value === 1 || value === "1" || value === "charge") return "charge";
  if (
    value === 2 ||
    value === "2" ||
    value === "charge_and_stats" ||
    value === "stats"
  )
    return "charge_and_stats";
  return "off";
}

function fogMode(value) {
  if (value === false || value === "false" || value === 0 || value === "0" || value === "off")
    return "off";
  if (value === "progressive" || value === 2 || value === "2") return "progressive";
  return "unlock";
}

function fogVision(value) {
  const n = Math.round(numberOr(value, 60));
  if (!Number.isFinite(n)) return 60;
  return Math.min(200, Math.max(25, n));
}

function fogSteps(value) {
  const n = Math.round(numberOr(value, 5));
  if (!Number.isFinite(n)) return 5;
  return Math.min(5, Math.max(2, n));
}

const TRACKS = ["off", "separate", "progress"];
const STAGE_MODES = ["off", "total", "overall", "per_tier"];
const COUNT_MODES = ["off", "any_characters", "each_character", "per_character", "random_group"];

function stageMode(value) {
  return STAGE_MODES.includes(value) ? value : "overall";
}

function countMode(value) {
  if (value === "every_character") return "each_character";
  return COUNT_MODES.includes(value) ? value : "each_character";
}

function legacyGoal(raw) {
  if (!raw || typeof raw !== "object" || "goal_characters" in raw || "goal_track" in raw || !("goal" in raw))
    return raw;
  const goal = raw.goal;
  const next = { ...raw };
  next.goal_characters = goal == null || goal === "characters" ? "true" : "false";
  next.goal_track = goal === "progress" ? "progress" : goal === "checks" || goal === "items" ? "separate" : "off";
  if (goal !== "stage_wins") {
    next.goal_stage_wins = 0;
    next.goal_forest_tier_1 = 0;
    next.goal_forest_tier_2 = 0;
    next.goal_forest_tier_3 = 0;
    next.goal_desert_tier_1 = 0;
    next.goal_desert_tier_2 = 0;
    next.goal_desert_tier_3 = 0;
    next.goal_graveyard_wins = 0;
  } else if (next.goal_stage_mode !== "per_tier") {
    next.goal_stage_mode = "overall";
  }
  if (goal !== "character_wins") {
    next.goal_character_wins = 0;
    next.goal_wins = {};
  }
  if (goal !== "character_levels") {
    next.goal_character_levels = 0;
    next.goal_levels = {};
  }
  return next;
}

const CHARACTER_MODES = ["off", "all", "percent", "amount", "specific"];

function characterMode(value) {
  if (CHARACTER_MODES.includes(value)) return value;
  if (value === false || value === "false" || value === 0 || value === "0") return "off";
  return "all";
}

function characterList(raw) {
  if (!Array.isArray(raw)) return [];
  const next = [];
  for (const name of raw) {
    const id = String(name);
    if (!CHARACTER_IDS.has(id) || next.includes(id)) continue;
    next.push(id);
  }
  return next;
}

function balancing(value) {
  if (value === "disabled") return 0;
  if (value === "normal") return 50;
  if (value === "extreme") return 99;
  return countBetween(value, 50, 0, 99);
}

function accessibilityMode(value) {
  if (value === "minimal" || value === "none" || value === 2 || value === "2") return "minimal";
  return "full";
}

function percent(value) {
  const n = Math.round(numberOr(value, 50));
  if (!Number.isFinite(n)) return 50;
  return Math.min(100, Math.max(1, n));
}

function counterCount(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"], setting-slider[option="${option}"]`);
  return countBetween(el ? el.value : fallback, fallback, min, max);
}

function countBetween(value, fallback, min, max) {
  const n = Math.round(numberOr(value, fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(max, Math.max(min, n));
}

function characterCounts(raw) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return {};
  const next = {};
  for (const [name, value] of Object.entries(raw)) {
    next[name] = countBetween(value, 0, 0, 999);
  }
  return next;
}

function shopNamesMode(value) {
  if (value === "slot" || value === 2 || value === "2") return "slot";
  if (value === "both" || value === "on" || value === 1 || value === "1" || value === true || value === "true")
    return "both";
  return "off";
}

function flag(value, fallback) {
  const text = value == null ? "" : String(value).trim().toLowerCase();
  if (["off", "0", "false", "none", "null", "no", "disabled"].includes(text)) return "false";
  if (["on", "1", "true", "yes", "enabled"].includes(text)) return "true";
  return fallback ? "true" : "false";
}

function numberOr(value, fallback) {
  const n = Number(value);
  return Number.isFinite(n) ? n : fallback;
}

function slotCount(value) {
  return Math.min(99, Math.max(0, Math.round(numberOr(value, 0))));
}

function loadoutCount(value, fallback) {
  const n = Math.round(numberOr(value, fallback));
  if (!Number.isFinite(n)) return fallback;
  return Math.min(7, Math.max(1, n));
}

function loadoutPair(start, max, startFallback, maxFallback) {
  const nextStart = loadoutCount(start, startFallback);
  let nextMax = loadoutCount(max, maxFallback);
  if (nextMax < nextStart) nextMax = nextStart;
  return [nextStart, nextMax];
}

export function sanitizeSettings(raw) {
  raw = legacyGoal(raw);
  const characters = raw.starting_characters;
  const items = raw.starting_items;
  const [weaponStart, weaponMax] = loadoutPair(
    raw.starting_weapon_slots,
    raw.max_weapon_slots,
    2,
    4,
  );
  const [tomeStart, tomeMax] = loadoutPair(
    raw.starting_tome_slots,
    raw.max_tome_slots,
    2,
    4,
  );
  return {
    ranges: validRanges(raw.ranges),
    progression_balancing: balancing(raw.progression_balancing),
    accessibility: accessibilityMode(raw.accessibility),
    map_progression:
      raw.map_progression === "map_unlocks" ? "map_unlocks" : "progressive_tiers",
    map_gate: raw.map_gate === "both" ? "items_progress" : ["none", "items", "progress", "characters", "items_progress", "items_characters", "progress_characters", "all"].includes(raw.map_gate) ? raw.map_gate : "items",
    map_desert_characters: countBetween(raw.map_desert_characters, 3, 0, CHARACTER_TOTAL),
    map_graveyard_characters: countBetween(raw.map_graveyard_characters, 6, 0, CHARACTER_TOTAL),
    map_desert_progress: countBetween(raw.map_desert_progress, 20, 0, 100),
    map_graveyard_progress: countBetween(raw.map_graveyard_progress, 40, 0, 100),
    fogged_map: fogMode(raw.fogged_map),
    fog_vision: fogVision(raw.fog_vision),
    fog_steps: fogSteps(raw.fog_steps),
    enabled_characters: raw.enabled_characters == null ? gameData.characters : characterList(raw.enabled_characters),
    character_completion: ["quests", "chests", "both"].includes(raw.character_completion) ? raw.character_completion : "off",
    character_completion_quests: countBetween(raw.character_completion_quests, 80, 1, 100),
    character_completion_chests: countBetween(raw.character_completion_chests, 80, 1, 100),
    starting_characters:
      characters === "all" || Array.isArray(characters) ? characters : "all",
    starting_character_count: numberOr(raw.starting_character_count, 1),
    starting_items:
      items === "all" || items === "default" || Array.isArray(items)
        ? items
        : "default",
    starting_item_mode: raw.starting_item_mode === "rarity" ? "rarity" : "all",
    starting_item_count: numberOr(raw.starting_item_count, 1),
    starting_item_common: slotCount(raw.starting_item_common),
    starting_item_rare: slotCount(raw.starting_item_rare),
    starting_item_epic: slotCount(raw.starting_item_epic),
    starting_item_legendary: slotCount(raw.starting_item_legendary),
    item_stack_caps: flag(raw.item_stack_caps, true),
    run_start_items: raw.run_start_items === true || raw.run_start_items === "true" ? "true" : "false",
    run_start_item_timing: raw.run_start_item_timing === "once_per_run" || raw.run_start_item_timing === 1 ? "once_per_run" : "per_tier",
    run_start_common: slotCount(raw.run_start_common),
    run_start_rare: slotCount(raw.run_start_rare),
    run_start_epic: slotCount(raw.run_start_epic),
    run_start_legendary: slotCount(raw.run_start_legendary),
    skins_in_pool: flag(raw.skins_in_pool, true),
    hats_in_pool: flag(raw.hats_in_pool, true),
    reward_chest: countBetween(raw.reward_chest, 0, 0, 500),
    reward_moai: countBetween(raw.reward_moai, 0, 0, 500),
    reward_shrine: countBetween(raw.reward_shrine, 0, 0, 500),
    reward_gold: countBetween(raw.reward_gold, 0, 0, 500),
    reward_silver: countBetween(raw.reward_silver, 0, 0, 500),
    reward_gold_amount: countBetween(raw.reward_gold_amount, 200, 0, 99999),
    reward_gold_variance: countBetween(raw.reward_gold_variance, 0, 0, 99999),
    reward_silver_amount: countBetween(raw.reward_silver_amount, 20, 0, 99999),
    reward_silver_variance: countBetween(raw.reward_silver_variance, 0, 0, 99999),
    reward_gold_mode: raw.reward_gold_mode === "chest_price" || raw.reward_gold_mode === 1 || raw.reward_gold_mode === "1" ? "chest_price" : "fixed",
    reward_gold_percent: countBetween(raw.reward_gold_percent, 100, 0, 1000),
    reward_silver_mode: raw.reward_silver_mode === "chest_price" || raw.reward_silver_mode === 1 || raw.reward_silver_mode === "1" ? "chest_price" : "fixed",
    reward_silver_percent: countBetween(raw.reward_silver_percent, 100, 0, 1000),
    randomize_character_weapons: characterWeaponMode(raw.randomize_character_weapons),
    starting_weapon_slots: weaponStart,
    max_weapon_slots: weaponMax,
    starting_tome_slots: tomeStart,
    max_tome_slots: tomeMax,
    goal_characters: characterMode(raw.goal_characters),
    goal_character_percent: percent(raw.goal_character_percent),
    goal_character_amount: countBetween(raw.goal_character_amount, 10, 1, CHARACTER_TOTAL),
    goal_character_list: characterList(raw.goal_character_list),
    goal_track: TRACKS.includes(raw.goal_track) ? raw.goal_track : "off",
    goal_checks: percent(raw.goal_checks),
    goal_items: percent(raw.goal_items),
    goal_progress: percent(raw.goal_progress),
    goal_stage_mode: stageMode(raw.goal_stage_mode),
    goal_stage_tier: tierFilter(raw.goal_stage_tier),
    goal_stage_unique: flag(raw.goal_stage_unique, false),
    goal_stage_wins: countBetween(raw.goal_stage_wins, 0, 0, 999),
    goal_forest_tier_1: countBetween(raw.goal_forest_tier_1, 0, 0, 999),
    goal_forest_tier_2: countBetween(raw.goal_forest_tier_2, 0, 0, 999),
    goal_forest_tier_3: countBetween(raw.goal_forest_tier_3, 0, 0, 999),
    goal_desert_tier_1: countBetween(raw.goal_desert_tier_1, 0, 0, 999),
    goal_desert_tier_2: countBetween(raw.goal_desert_tier_2, 0, 0, 999),
    goal_desert_tier_3: countBetween(raw.goal_desert_tier_3, 0, 0, 999),
    goal_graveyard_wins: countBetween(raw.goal_graveyard_wins, 0, 0, 999),
    goal_win_size: countBetween(raw.goal_win_size, 5, 1, gameData.characters.length),
    goal_win_target: countBetween(raw.goal_win_target, 1, 1, 999),
    goal_win_tier: tierFilter(raw.goal_win_tier),
    goal_win_mode: countMode(raw.goal_win_mode),
    goal_tier_mode: raw.goal_tier_mode === "on" || (raw.goal_tier_mode == null && Object.keys(raw.goal_tier_wins ?? {}).length)
      ? "on" : "off",
    goal_tier_wins: Object.fromEntries(Object.entries(raw.goal_tier_wins ?? {})
      .map(([tier, counts]) => [tier, characterCounts(counts)])),
    goal_character_wins: countBetween(raw.goal_character_wins, 0, 0, 999),
    goal_wins: characterCounts(raw.goal_wins),
    goal_level_size: countBetween(raw.goal_level_size, 5, 1, gameData.characters.length),
    goal_level_target: countBetween(raw.goal_level_target, 20, 1, 999),
    goal_level_mode: countMode(raw.goal_level_mode),
    goal_character_levels: countBetween(raw.goal_character_levels, 0, 0, 999),
    goal_levels: characterCounts(raw.goal_levels),
    powerups: sanitizePowerups(raw.powerups),
    shrine_randomization: shrineMode(raw.shrine_randomization),
    moai_unlock: flag(raw.moai_unlock, false),
    balance_shrine: flag(raw.balance_shrine, false),
    shady_guys: choiceMode(raw.shady_guys, "rarities"),
    microwave: choiceMode(raw.microwave, "tiers"),
    pots: choiceMode(raw.pots, "types"),
    tumbleweed_unlock: flag(raw.tumbleweed_unlock, false),
    chests: choiceMode(raw.chests, "types"),
    crypt_unlock: flag(raw.crypt_unlock, false),
    chest_silver_prices: silverPrices(raw.chest_silver_prices),
    chest_silver_formula: silverFormula(raw.chest_silver_formula),
    archipelago_chests: countBetween(raw.archipelago_chests, 3, 0, 10),
    chest_locations: countBetween(raw.chest_locations, 12, 0, 100),
    shop_refresh_max: countBetween(raw.shop_refresh_max ?? raw.shop_charge_max, 6, 1, 20),
    shop_skip_max: countBetween(raw.shop_skip_max ?? raw.shop_charge_max, 6, 1, 20),
    shop_banish_max: countBetween(raw.shop_banish_max ?? raw.shop_charge_max, 6, 1, 20),
    shop_locations: countBetween(raw.shop_locations, 0, 0, 100),
    shop_character_requirements: flag(raw.shop_character_requirements, true),
    shop_price_progression: countBetween(raw.shop_price_progression, 120, 0, 9999),
    shop_price_useful: countBetween(raw.shop_price_useful, 70, 0, 9999),
    shop_price_filler: countBetween(raw.shop_price_filler, 35, 0, 9999),
    shop_price_trap: countBetween(raw.shop_price_filler, 35, 0, 9999),
    shop_price_variance: countBetween(raw.shop_price_variance, 15, 0, 999),
    shop_names: shopNamesMode(raw.shop_names),
    chest_upgrade_steps: countBetween(raw.chest_upgrade_steps, 0, 0, 20),
    chest_upgrade_chests: countBetween(raw.chest_upgrade_chests, 1, 0, 20),
    chest_upgrade_discount: countBetween(raw.chest_upgrade_discount, 5, 0, 100),
    difficulty_shrines: choiceMode(raw.difficulty_shrines, "types"),
    succ_shrine: flag(raw.succ_shrine, false),
    traps: Array.isArray(raw.traps) ? raw.traps : [],
    reward_preference: ["both", "quests", "chests"].includes(raw.reward_preference) ? raw.reward_preference : "both",
    quests: Array.isArray(raw.quests) ? raw.quests : [],
    forced_items: forcedItems(raw.forced_items),
    death_link_deaths: Math.max(0, Math.round(numberOr(raw.death_link_deaths, 0))),
    death_link_message:
      typeof raw.death_link_message === "string" && raw.death_link_message.trim()
        ? raw.death_link_message
        : DEFAULT_DEATH_LINK_MESSAGE,
    death_link_reset_on_receive: raw.death_link_reset_on_receive === false || raw.death_link_reset_on_receive === "false"
      ? "false"
      : "true",
    death_link_forced_death: raw.death_link_forced_death === true || raw.death_link_forced_death === "true"
      ? "true"
      : "false",
  };
}

export function normalizeTemplate(data) {
  if (!data || typeof data !== "object" || Array.isArray(data)) return null;
  const nested =
    data.settings &&
    typeof data.settings === "object" &&
    !Array.isArray(data.settings);
  const source = nested ? data.settings : data;
  if (!nested && !KEYS.some((key) => key in source) && !("shop_charge_max" in source)) return null;
  const title = typeof data.title === "string" ? data.title.trim() : "";
  const credit = typeof data.credit === "string" ? data.credit.trim() : "";
  const description = typeof data.description === "string" ? data.description.trim() : "";
  return {
    title: title || "Imported",
    credit,
    description,
    settings: sanitizeSettings(source),
  };
}

function tierWinSettings() {
  const wins = {};
  for (const grid of tierGrids) {
    for (const [name, count] of Object.entries(grid.selection())) {
      if (count || ranges[`${grid.rangeKey}.${name}`]) (wins[grid.dataset.tier] ??= {})[name] = count;
    }
  }
  return wins;
}

export function currentSettings() {
  const start = document.querySelector("starting-loadout").selection();
  const traps = document.querySelector("trap-settings").selection();
  const fillers = document.querySelector("filler-settings").selection().traps;
  const map = document.querySelector('setting-enum[option="map_progression"]');
  const values = (map.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  const [weaponStart, weaponMax] = loadoutPair(
    loadoutValue("starting_weapon_slots", 2),
    loadoutValue("max_weapon_slots", 4),
    2,
    4,
  );
  const [tomeStart, tomeMax] = loadoutPair(
    loadoutValue("starting_tome_slots", 2),
    loadoutValue("max_tome_slots", 4),
    2,
    4,
  );
  const quests = [];
  for (const el of document.querySelectorAll("quest-objectives")) {
    for (const quest of el.objectives()) {
      const entry = {
        scope: quest.scope,
        kind: quest.kind,
        ...(quest.ranges ? { ranges: quest.ranges } : {}),
        ...(quest.weapons?.length ? { weapons: quest.weapons } : {}),
        ...(quest.enemies?.length ? { enemies: quest.enemies } : {}),
        ...(quest.count_mode ? { count_mode: quest.count_mode } : {}),
        ...(quest.kind === "weapon_kill" ? { enemy: quest.enemy || "any" } : {}),
      };
      if (quest.kind === "complete_tier") {
        entry.rule = quest.rule;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "survive_swarm") {
        entry.seconds = quest.seconds;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "greed_shrines") {
        entry.live = !!quest.live;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "weapon_kill") {
        entry.weapon = quest.weapon;
        entry.count = quest.count;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "weapon_level") {
        entry.weapon = quest.weapon;
        entry.level = quest.level;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "tome_level") {
        entry.tome = quest.tome;
        if (quest.tomes?.length) entry.tomes = quest.tomes;
        entry.level = quest.level;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "character_level") {
        entry.level = quest.level;
        if (quest.scope === "global") entry.amount = quest.amount;
      } else if (quest.kind === "run_level") {
        entry.level = quest.level;
        entry.tiers = quest.tiers;
      } else if (quest.kind === "blow_microwave") {
        entry.count = quest.count;
        if (Array.isArray(quest.rarities) && quest.rarities.length) entry.rarities = quest.rarities;
        entry.tiers = quest.tiers;
      } else {
        entry.count = quest.count;
        entry.tiers = quest.tiers;
        if (quest.kind === "kill") entry.enemy = quest.enemy;
      }
      if (quest.scope === "character") {
        entry.characters = quest.characters;
        entry.character_count = quest.characterCount;
      }
      entry.combat_logic = quest.combat_logic === "expert" ? "expert" : "standard";
      entry.progression = quest.progression === "allow" || quest.progression === "exclude" ? quest.progression : "auto";
      quests.push(entry);
    }
  }
  const silver = readChestSilver();
  return {
    ...(Object.keys(ranges).length ? { ranges: { ...ranges } } : {}),
    progression_balancing: balancing(
      document.querySelector('setting-slider[option="progression_balancing"]')._sliderValue,
    ),
    accessibility: accessibilityMode(enumValue("accessibility")),
    map_progression: values[map._i] ?? values[0],
    map_gate: mapGateValue(),
    map_desert_progress: counterCount("map_desert_progress", 20, 0, 100),
    map_graveyard_progress: counterCount("map_graveyard_progress", 40, 0, 100),
    map_desert_characters: counterCount("map_desert_characters", 3, 0, CHARACTER_TOTAL),
    map_graveyard_characters: counterCount("map_graveyard_characters", 6, 0, CHARACTER_TOTAL),
    fogged_map: enumValue("fogged_map"),
    shrine_randomization: shrineMode(enumValue("shrine_randomization")),
    moai_unlock: flag(enumValue("moai_unlock"), false),
    balance_shrine: flag(enumValue("balance_shrine"), false),
    shady_guys: choiceMode(enumValue("shady_guys"), "rarities"),
    microwave: choiceMode(enumValue("microwave"), "tiers"),
    pots: choiceMode(enumValue("pots"), "types"),
    tumbleweed_unlock: flag(enumValue("tumbleweed_unlock"), false),
    chests: choiceMode(enumValue("chests"), "types"),
    crypt_unlock: flag(enumValue("crypt_unlock"), false),
    chest_silver_prices: silver.prices,
    chest_silver_formula: silver.formula,
    archipelago_chests: counterCount("archipelago_chests", 3, 0, 10),
    chest_locations: counterCount("chest_locations", 12, 0, 100),
    shop_refresh_max: counterCount("shop_refresh_max", 6, 1, 20),
    shop_skip_max: counterCount("shop_skip_max", 6, 1, 20),
    shop_banish_max: counterCount("shop_banish_max", 6, 1, 20),
    shop_locations: counterCount("shop_locations", 0, 0, 100),
    shop_character_requirements: flag(enumValue("shop_character_requirements"), true),
    shop_price_progression: counterCount("shop_price_progression", 120, 0, 9999),
    shop_price_useful: counterCount("shop_price_useful", 70, 0, 9999),
    shop_price_filler: counterCount("shop_price_filler", 35, 0, 9999),
    shop_price_trap: counterCount("shop_price_filler", 35, 0, 9999),
    shop_price_variance: counterCount("shop_price_variance", 15, 0, 999),
    shop_names: shopNamesMode(enumValue("shop_names")),
    chest_upgrade_steps: counterCount("chest_upgrade_steps", 0, 0, 20),
    chest_upgrade_chests: counterCount("chest_upgrade_chests", 1, 0, 20),
    chest_upgrade_discount: counterCount("chest_upgrade_discount", 5, 0, 100),
    difficulty_shrines: choiceMode(enumValue("difficulty_shrines"), "types"),
    succ_shrine: flag(enumValue("succ_shrine"), false),
    fog_vision: fogVision(document.querySelector('run-start-count[option="fog_vision"]').value),
    fog_steps: fogSteps(document.querySelector('run-start-count[option="fog_steps"]').value),
    enabled_characters: document.querySelector("character-pool").roster.map(({ id }) => id),
    character_completion: enumValue("character_completion"),
    character_completion_quests: percent(document.getElementById("completion-quests")._sliderValue),
    character_completion_chests: percent(document.getElementById("completion-chests")._sliderValue),
    starting_characters: start.characters,
    starting_character_count: start.characterCount,
    starting_items: start.items,
    starting_item_mode: start.itemMode,
    starting_item_count: start.itemCount,
    starting_item_common: start.rarityCounts.common,
    starting_item_rare: start.rarityCounts.rare,
    starting_item_epic: start.rarityCounts.epic,
    starting_item_legendary: start.rarityCounts.legendary,
    item_stack_caps: enumValue("item_stack_caps"),
    run_start_items: enumValue("run_start_items"),
    run_start_item_timing: enumValue("run_start_item_timing"),
    run_start_common: slotValue("run_start_common"),
    run_start_rare: slotValue("run_start_rare"),
    run_start_epic: slotValue("run_start_epic"),
    run_start_legendary: slotValue("run_start_legendary"),
    skins_in_pool: enumValue("skins_in_pool"),
    hats_in_pool: enumValue("hats_in_pool"),
    ...Object.fromEntries(fillers.flatMap((filler) => [
      [`reward_${filler.id}`, filler.on ? filler.count : 0],
      ...Object.entries(filler.fields).map(([field, value]) => [`reward_${filler.id}_${field}`, value]),
    ])),
    randomize_character_weapons: enumValue("randomize_character_weapons"),
    starting_weapon_slots: weaponStart,
    max_weapon_slots: weaponMax,
    starting_tome_slots: tomeStart,
    max_tome_slots: tomeMax,
    goal_characters: enumValue("goal_characters"),
    goal_character_percent: percent(
      document.querySelector('setting-slider[option="goal_character_percent"]')._sliderValue,
    ),
    goal_character_amount: countBetween(
      document.querySelector('setting-slider[option="goal_character_amount"]')._sliderValue,
      10,
      1,
      CHARACTER_TOTAL,
    ),
    goal_character_list: document.getElementById("goal-character-picks").selection(),
    goal_track: enumValue("goal_track"),
    goal_checks: percent(document.querySelector('setting-slider[option="goal_checks"]')._sliderValue),
    goal_items: percent(document.querySelector('setting-slider[option="goal_items"]')._sliderValue),
    goal_progress: percent(document.querySelector('setting-slider[option="goal_progress"]')._sliderValue),
    goal_stage_mode: enumValue("goal_stage_mode"),
    goal_stage_unique: enumValue("goal_stage_unique"),
    goal_stage_tier: document.getElementById("goal-stage-tier").selected,
    goal_stage_wins: countBetween(countValue("goal_stage_wins"), 0, 0, 999),
    goal_forest_tier_1: countBetween(countValue("goal_forest_tier_1"), 0, 0, 999),
    goal_forest_tier_2: countBetween(countValue("goal_forest_tier_2"), 0, 0, 999),
    goal_forest_tier_3: countBetween(countValue("goal_forest_tier_3"), 0, 0, 999),
    goal_desert_tier_1: countBetween(countValue("goal_desert_tier_1"), 0, 0, 999),
    goal_desert_tier_2: countBetween(countValue("goal_desert_tier_2"), 0, 0, 999),
    goal_desert_tier_3: countBetween(countValue("goal_desert_tier_3"), 0, 0, 999),
    goal_graveyard_wins: countBetween(countValue("goal_graveyard_wins"), 0, 0, 999),
    goal_win_size: countValue("goal_win_size"),
    goal_win_target: countValue("goal_win_target"),
    goal_win_mode: enumValue("goal_win_mode"),
    goal_win_tier: document.getElementById("goal-win-tier").selected,
    goal_tier_mode: enumValue("goal_tier_mode"),
    goal_tier_wins: tierWinSettings(),
    goal_character_wins: countBetween(countValue("goal_character_wins"), 0, 0, 999),
    goal_wins: document.getElementById("goal-win-characters").selection(),
    goal_level_size: countValue("goal_level_size"),
    goal_level_target: countValue("goal_level_target"),
    goal_level_mode: enumValue("goal_level_mode"),
    goal_character_levels: countBetween(countValue("goal_character_levels"), 0, 0, 999),
    goal_levels: document.getElementById("goal-level-characters").selection(),
    powerups: document.querySelector("powerup-settings").selection(),
    traps: traps.traps
      .filter((trap) => trap.on)
      .map((trap) => ({
        id: trap.id,
        count: trap.count,
        ...trap.fields,
      })),
    reward_preference: enumValue("reward_preference"),
    quests,
    forced_items: document.querySelector("forced-items").items(),
    death_link_deaths: deathLinkDeaths(),
    death_link_message: document.querySelector('text-box[option="death_link_message"]').value,
    death_link_reset_on_receive: enumValue("death_link_reset_on_receive"),
    death_link_forced_death: enumValue("death_link_forced_death"),
  };
}

function silverPrices(raw) {
  if (!Array.isArray(raw)) return [];
  const prices = [];
  for (const entry of raw) {
    if (prices.length >= 100) break;
    const n = Math.round(Number(entry));
    if (!Number.isFinite(n) || n < 0) continue;
    prices.push(Math.min(MAX_PRICE, n));
  }
  return prices;
}

function silverFormula(value) {
  if (typeof value !== "string") return DEFAULT_FORMULA;
  const text = value.trim();
  return text || DEFAULT_FORMULA;
}

function forcedItems(raw) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return {};
  const next = {};
  for (const [name, count] of Object.entries(raw)) {
    const item = canonicalItemName(String(name).trim());
    const copies = Math.round(Number(count));
    if (!item || !Number.isFinite(copies) || copies < 1) continue;
    next[item] = Math.min(999, (next[item] || 0) + copies);
  }
  return next;
}

function countValue(option) {
  return document.querySelector(`run-start-count[option="${option}"]`).value;
}

function slotValue(option) {
  return slotCount(document.querySelector(`run-start-count[option="${option}"]`).value);
}

function loadoutValue(option, fallback) {
  return loadoutCount(document.querySelector(`run-start-count[option="${option}"]`).value, fallback);
}

function enumValue(option) {
  const el = document.querySelector(`setting-enum[option="${option}"]`);
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  return values[el._i] ?? values[0];
}

let preferredCounts = new Map();

export function readRoster() {
  const pool = document.querySelector("character-pool");
  return { enabled: pool.roster.map(character => character.id), preferred: [...preferredCounts] };
}

export function restoreRoster({ enabled, preferred }) {
  const pool = document.querySelector("character-pool");
  pool.load(enabled);
  preferredCounts = new Map(preferred);
  applyRoster(pool.roster, false);
}

function syncPoolItems() {
  const roster = document.querySelector("character-pool").roster.map(({ id }) => id);
  const skins = enumValue("skins_in_pool") === "true";
  const hats = enumValue("hats_in_pool") === "true";
  document.getElementById("skins-in-pool-on").hidden = !skins;
  document.getElementById("cosmetic-replacements").hidden = skins && hats;
  document.querySelector("forced-items").disabledItems = disabledPoolItems(roster, skins, hats);
}

document.getElementById("skins-in-pool").addEventListener("bonk-change", syncPoolItems);
document.getElementById("hats-in-pool").addEventListener("bonk-change", syncPoolItems);

function applyRoster(roster, adjustCounts = true) {
  for (const host of document.querySelectorAll("starting-loadout, goal-character-picks, goal-character-counts, quest-objectives")) {
    host.roster = roster;
  }
  document.querySelector("chest-silver").characterCount = roster.length;
  syncPoolItems();
  for (const key of ["goal_character_amount", "goal_win_size", "goal_level_size", "map_desert_characters", "map_graveyard_characters"]) {
    const control = document.querySelector(`[option="${key}"]`);
    control.max = Math.max(1, roster.length);
    if (!adjustCounts) continue;
    const previous = preferredCounts.get(key);
    const preferred = previous && control.value === previous.capped ? previous.value : control.value;
    control.setValue(preferred);
    preferredCounts.set(key, { value: preferred, capped: control.value });
  }
}

document.addEventListener("roster-change", event => {
  applyRoster(event.detail);
  syncGoal();
});

export function applySettings(settings) {
  const next = sanitizeSettings(settings);
  loadRanges(next.ranges);
  for (const host of document.querySelectorAll("run-start-count, setting-slider")) host.requestUpdate();
  const pool = document.querySelector("character-pool");
  pool.load(next.enabled_characters);
  applyRoster(pool.roster);
  preferredCounts.clear();
  document.querySelector("starting-loadout").load(next);
  document.getElementById("goal-stage-tier").selected = next.goal_stage_tier;
  document.getElementById("goal-win-tier").selected = next.goal_win_tier;
  document.getElementById("goal-win-characters").load(next.goal_wins);
  for (const grid of tierGrids) grid.load(next.goal_tier_wins[grid.dataset.tier]);
  document.getElementById("goal-level-characters").load(next.goal_levels);
  document.getElementById("goal-character-picks").load(next.goal_character_list);
  document.querySelector("powerup-settings").load(next.powerups);
  document.querySelector("trap-settings").load(next.traps);
  document.querySelector("filler-settings").load(["chest", "moai", "shrine", "gold", "silver"].map((id) => ({
    id, count: next[`reward_${id}`], enabled: next[`reward_${id}`] > 0,
    amount: next[`reward_${id}_amount`], variance: next[`reward_${id}_variance`],
    mode: next[`reward_${id}_mode`], percent: next[`reward_${id}_percent`],
  })));
  for (const el of document.querySelectorAll("quest-objectives")) {
    el.load(next.quests);
  }
  document.querySelector("forced-items").load(next.forced_items);
  loadChestSilver(next);
  for (const el of document.querySelectorAll("setting-enum[option]")) {
    const key = el.getAttribute("option");
    if (next[key] == null) continue;
    el.setValue(String(next[key]));
  }
  setMapGate(next.map_gate);
  document.querySelector("#death-link-enabled").setValue(next.death_link_deaths > 0 ? "true" : "false");
  document.querySelector('setting-slider[option="death_link_deaths"]').setValue(
    next.death_link_deaths > 0 ? next.death_link_deaths : 1,
  );
  for (const key of [
    "character_completion_quests", "character_completion_chests",
    "goal_checks", "goal_items", "goal_progress", "goal_character_percent", "goal_character_amount",
    "progression_balancing", "map_desert_progress", "map_graveyard_progress",
    "map_desert_characters", "map_graveyard_characters",
  ]) {
    document.querySelector(`setting-slider[option="${key}"]`).setValue(next[key]);
  }
  for (const key of [
    "run_start_common",
    "run_start_rare",
    "run_start_epic",
    "run_start_legendary",
    "fog_vision",
    "fog_steps",
    "starting_weapon_slots",
    "max_weapon_slots",
    "starting_tome_slots",
    "max_tome_slots",
    "goal_win_size",
    "goal_win_target",
    "goal_level_size",
    "goal_level_target",
    "goal_stage_wins",
    "goal_forest_tier_1",
    "goal_forest_tier_2",
    "goal_forest_tier_3",
    "goal_desert_tier_1",
    "goal_desert_tier_2",
    "goal_desert_tier_3",
    "goal_graveyard_wins",
    "goal_character_wins",
    "goal_character_levels",
    "chest_locations",
    "shop_refresh_max",
    "shop_skip_max",
    "shop_banish_max",
    "shop_locations",
    "archipelago_chests",
    "chest_upgrade_steps",
    "chest_upgrade_chests",
    "chest_upgrade_discount",
    "shop_price_progression",
    "shop_price_useful",
    "shop_price_filler",
    "shop_price_variance",
  ]) {
    document.querySelector(`run-start-count[option="${key}"]`).setValue(next[key]);
  }
  document.querySelector('text-box[option="death_link_message"]').value = next.death_link_message;
  syncCompletion();
  syncGoal();
  document.dispatchEvent(new CustomEvent("settings-applied"));
}
