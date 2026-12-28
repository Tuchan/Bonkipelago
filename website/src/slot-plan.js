import gameData from "../../shared/game_data.json" with { type: "json" };
import { disabledPoolItems, STARTING_ITEM_RARITIES, TOME_SLOT_ITEM, WEAPON_SLOT_ITEM } from "./item-names.js";
import { bounds, roll, slotPair } from "./random-ranges.js";
import { hasStartingQuest, questCheckParts, summarizeSlot } from "./slot-summary.js";
import { stageCountKey, stageLimitWarning, tierFilter, tierWinCounts, WIN_TIER_WARNINGS } from "./goal-options.js";
import { tiers } from "./tiers.js";
import { encounterWarning } from "./quest-encounters.js";

const TRAP_LABELS = {
  lose_money: "Lose Money",
  slow_player: "Slow Player",
  swarm_spawn: "Swarm Spawn",
  enemy_speedup: "Enemy Speedup",
  random_warp: "Random Warp",
  disable_jump: "Disable Jump",
  tornado_spawn: "Tornado Spawn",
  greed_shrine: "Greed Shrine",
  miniboss_spawn: "Miniboss Spawn",
  remove_item: "Remove Item",
  map_fog: "Map Fog",
  boss_curse: "Boss Curse",
  chest_price_increase: "Chest Price Increase",
};

const RARITIES = STARTING_ITEM_RARITIES.map(name => name.toLowerCase());
const REWARDS = ["chest", "moai", "shrine", "gold", "silver"];

function questPool(quest) {
  return quest.scope === "character" ? quest.characters : ["Global"];
}

function summarize(slot, parts) {
  return summarizeSlot({
    enabledCharacters: slot.enabled_characters,
    chestLocations: slot.chest_locations,
    shopLocations: slot.shop_locations,
    quests: parts.total,
    excludedQuests: parts.excluded,
    questList: slot.quests,
    goal: {
      stageMode: slot.goal_stage_mode,
      stageWins: slot.goal_stage_wins,
      tiers: slot.goal_stage_tier.map(tier => slot[stageCountKey(tier)]),
      winMode: slot.goal_win_mode,
      characterWins: slot.goal_character_wins,
      wins: slot.goal_wins,
      tierWins: slot.goal_tier_wins,
    },
    mapProgression: slot.map_progression,
    mapGate: slot.map_gate,
    shop: { refresh: slot.shop_refresh_max, skip: slot.shop_skip_max, banish: slot.shop_banish_max },
    weaponSlots: slot.max_weapon_slots - slot.starting_weapon_slots,
    tomeSlots: slot.max_tome_slots - slot.starting_tome_slots,
    chestUpgradeSteps: slot.chest_upgrade_steps,
    powerups: Object.keys(slot.powerups).filter(id => slot.powerups[id]),
    shrine: slot.shrine_randomization,
    interactables: {
      moai: slot.moai_unlock === "true",
      balance: slot.balance_shrine === "true",
      shady: slot.shady_guys,
      microwave: slot.microwave,
      pots: slot.pots,
      tumbleweeds: slot.tumbleweed_unlock === "true",
      chests: slot.chests,
      crypt: slot.crypt_unlock === "true",
      difficulty: slot.difficulty_shrines,
      succ: slot.succ_shrine === "true",
    },
    traps: slot.traps.map(trap => ({ name: TRAP_LABELS[trap.id], count: trap.count })),
    rewards: Object.fromEntries(REWARDS.map(id => [id, slot[`reward_${id}`]])),
    runStart: slot.run_start_items === "true"
      ? Object.fromEntries(STARTING_ITEM_RARITIES.map(name => [name, slot[`run_start_${name.toLowerCase()}`]]))
      : {},
    fog: { mode: slot.fogged_map, steps: slot.fog_steps },
    startingCharacters: slot.starting_character_count,
    startingCharacterNames: slot.starting_characters.map(id => `Character - ${gameData.names.characters[id]}`),
    startingItems: slot.starting_item_count,
    startingItemIds: slot.starting_items,
    startingRarities: slot.starting_item_mode === "rarity"
      ? Object.fromEntries(RARITIES.map(id => [id, slot[`starting_item_${id}`]]))
      : null,
    forced: slot.forced_items,
  });
}

function shuffled(list) {
  for (let i = list.length - 1; i > 0; i--) {
    const j = roll([0, i]);
    [list[i], list[j]] = [list[j], list[i]];
  }
  return list;
}

export function planSlot(settings, randomize = false) {
  const ranges = settings.ranges ?? {};
  const roster = settings.enabled_characters ?? gameData.characters;
  const slot = {
    ...settings,
    enabled_characters: roster,
    goal_stage_tier: tierFilter(settings.goal_stage_tier),
    goal_win_tier: tierFilter(settings.goal_win_tier),
    goal_tier_wins: tierWinCounts(settings),
    starting_characters: settings.starting_characters.filter(id => roster.includes(id)),
    forced_items: { ...settings.forced_items },
    traps: settings.traps.map(trap => ({ ...trap })),
    quests: settings.quests.map(q => {
      if (q.scope !== "character") return { ...q };
      const characters = (q.characters ?? roster).filter(id => roster.includes(id));
      return { ...q, characters, characterCount: Math.min(q.character_count ?? characters.length, characters.length) };
    }),
  };
  const sources = [];
  const costs = [];
  const checks = [];
  const slots = [];
  const range = (key, min, max) => bounds(key, slot[key], min, max, ranges);

  function choose(list, target, key, [low, high]) {
    target[key] = list === costs ? low : high;
    if (low !== high) list.push({ target, key, low, high });
  }

  const chests = range("chest_locations", 0, 100);
  const shops = range("shop_locations", 0, 100);
  const spawns = range("archipelago_chests", 0, 10);
  const upgrades = range("chest_upgrade_steps", 0, 20);
  const perUpgrade = range("chest_upgrade_chests", 0, 20);
  const forcedUpgrade = slot.forced_items["Shop - Archipelago Chest"] > 0;
  const errors = [];
  const skinsInPool = slot.skins_in_pool !== "false" && slot.skins_in_pool !== false;
  const hatsInPool = slot.hats_in_pool !== "false" && slot.hats_in_pool !== false;
  const disabled = disabledPoolItems(roster, skinsInPool, hatsInPool);
  for (const name of Object.keys(slot.forced_items)) {
    if (!disabled.has(name)) continue;
    let setting = "its character";
    if (!skinsInPool && name.startsWith("Skin - ")) setting = "Skins in Item Pool";
    if (name.startsWith("Hat - ")) setting = "Hats in Item Pool";
    errors.push(`Remove ${name} from Forced Items or enable ${setting}.`);
  }
  if (slot.goal_characters === "specific" && !slot.goal_character_list.some(id => roster.includes(id))) {
    errors.push("Pick an enabled character for the specific character goal.");
  }
  for (const [kind, warning] of Object.entries(WIN_TIER_WARNINGS)) {
    const key = `goal_${kind}_tier`;
    if (slot[key].length) continue;
    if (slot[`goal_${kind}_mode`] === "off") slot[key] = tiers;
    else errors.push(warning);
  }
  const stageWarning = stageLimitWarning(slot.goal_stage_mode, slot.goal_stage_unique, roster.length,
    key => range(key, 0, 999)[1], slot.goal_stage_tier);
  if (stageWarning) errors.push(stageWarning);
  if (slot.goal_tier_mode === "on" && !Object.keys(slot.goal_tier_wins).length) {
    errors.push("Set at least one Character Wins by Tier target with a minimum of 1.");
  }
  for (const [index, q] of slot.quests.entries()) {
    const warning = encounterWarning(q, roster);
    if (warning) errors.push(`Quest ${index + 1}. ${warning}`);
    if (q.scope !== "character") continue;
    if (!q.characters.length) errors.push("Select at least one enabled character for each per-character quest.");
    else if (q.ranges?.characterCount) {
      choose(checks, q, "characterCount", bounds("characterCount", q.characterCount, 1, q.characters.length, q.ranges));
    }
  }
  choose(sources, slot, "starting_character_count", range("starting_character_count", 1, roster.length));
  if (slot.starting_character_count > slot.starting_characters.length) {
    errors.push("Select enough enabled starting characters for the starting count.");
  }
  if (chests[1] && !spawns[1]) {
    const openQuest = hasStartingQuest(slot);
    const addsChests = perUpgrade[1] && upgrades[1];
    if (!addsChests || !(forcedUpgrade || shops[1] || openQuest)) {
      if (!chests[0]) chests[1] = 0;
      else if (!addsChests) errors.push("Chest checks need a way to spawn chests. Set Spawns per map above zero or enable at least one upgrade step that adds a chest.");
      else errors.push("No starting character can get the chest upgrade. Add a shop check, a reachable starting quest or a starting chest.");
    } else {
      upgrades[0] = Math.max(1, upgrades[0]);
      if (!forcedUpgrade && !openQuest) shops[0] = Math.max(1, shops[0]);
    }
  }
  choose(checks, slot, "chest_locations", chests);
  choose(checks, slot, "shop_locations", shops);
  choose(sources, slot, "starting_item_count", range("starting_item_count", 1, Object.keys(gameData.items).length));
  for (const id of RARITIES) {
    const max = Object.values(gameData.items).filter(rarity => rarity === id).length;
    choose(sources, slot, `starting_item_${id}`, range(`starting_item_${id}`, 0, max));
    choose(costs, slot, `run_start_${id}`, range(`run_start_${id}`, 0, 99));
  }
  for (const [name, count] of Object.entries(slot.forced_items)) {
    choose(sources, slot.forced_items, name, bounds(`forced.${name}`, count, 1, 999, ranges));
  }
  for (const key of ["shop_refresh_max", "shop_skip_max", "shop_banish_max"]) {
    choose(costs, slot, key, range(key, 1, 20));
  }
  choose(costs, slot, "chest_upgrade_steps", upgrades);
  choose(costs, slot, "fog_steps", range("fog_steps", 2, 5));
  for (const id of REWARDS) {
    const key = `reward_${id}`;
    if (slot[key] > 0) choose(costs, slot, key, range(key, 1, 500));
  }
  for (const trap of slot.traps) {
    choose(costs, trap, "count", bounds(`trap.${trap.id}.count`, trap.count, 1, 999, ranges));
  }
  for (const [kind, name] of [["weapon", WEAPON_SLOT_ITEM], ["tome", TOME_SLOT_ITEM]]) {
    const startKey = `starting_${kind}_slots`;
    const capKey = `max_${kind}_slots`;
    const start = range(startKey, 1, 7);
    const cap = range(capKey, 1, 7);
    if (start[0] > cap[1]) errors.push(`Starting ${kind} slots exceed the maximum.`);
    slot[startKey] = Math.min(start[1], cap[1]);
    slot[capKey] = Math.max(slot[startKey], cap[0]);
    if (ranges[startKey] || ranges[capKey]) slots.push({ startKey, capKey, start, cap, name });
  }

  let questParts = questCheckParts(slot.quests, questPool);
  let summary = summarize(slot, questParts);
  if (!roster.length) summary.warnings = ["Enable at least one character in the character pool."];
  else summary.warnings.push(...new Set(errors));
  const hasRanges = Object.keys(ranges).length > 0 || slot.quests.some(q => q.ranges);
  if (!randomize || summary.warnings.length) return { settings: slot, summary, questParts, hasRanges };

  slot.goal_tier_wins = tierWinCounts(settings, true);
  let { free, open } = summary;
  const needsQuest = () => slot.chest_locations && !spawns[1] && !forcedUpgrade && !slot.shop_locations;
  for (const { target, key, low, high } of shuffled(checks)) {
    const excluded = target.progression === "exclude";
    const unit = key === "chest_locations" ? roster.length : 1;
    const available = excluded ? free : Math.min(free, open);
    target[key] = roll([Math.max(low, high - Math.floor(available / unit)), high]);
    if (needsQuest() && !hasStartingQuest(slot)) target[key] = high;
    const used = (high - target[key]) * unit;
    free -= used;
    if (!excluded) open -= used;
  }
  questParts = questCheckParts(slot.quests, questPool);

  for (const { target, key, low, high } of shuffled(sources)) {
    target[key] = low;
    let first = low;
    const fits = () => !summarize(slot, questParts).warnings.length && (!needsQuest() || hasStartingQuest(slot));
    let last = fits() ? low : high;
    while (first < last) {
      target[key] = Math.floor((first + last) / 2);
      if (!fits()) first = target[key] + 1;
      else last = target[key];
    }
    target[key] = roll([first, high]);
  }
  for (const { startKey, capKey, start, cap, name } of shuffled(slots)) {
    const room = summarize(slot, questParts);
    const gap = Math.max(slot[capKey] - slot[startKey], slot.forced_items[name] ?? 0) + Math.min(room.free, room.open);
    [slot[startKey], slot[capKey]] = slotPair(start, cap, gap);
  }
  for (const { target, key, low, high } of shuffled(costs)) {
    target[key] = high;
    const room = summarize(slot, questParts);
    target[key] = roll([low, high - Math.max(0, -room.free, -room.open)]);
  }
  const canStartWithUpgrade = slot.chest_upgrade_steps && (forcedUpgrade || slot.shop_locations || hasStartingQuest(slot));
  if (slot.chest_locations && !(canStartWithUpgrade && perUpgrade[1])) spawns[0] = Math.max(1, spawns[0]);
  slot.archipelago_chests = roll(spawns);
  if (slot.chest_locations && !slot.archipelago_chests) perUpgrade[0] = Math.max(1, perUpgrade[0]);
  slot.chest_upgrade_chests = roll(perUpgrade);
  summary = summarize(slot, questParts);
  return { settings: slot, summary, questParts, hasRanges };
}
