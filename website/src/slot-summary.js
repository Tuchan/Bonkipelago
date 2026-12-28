import gameData from "../../shared/game_data.json" with { type: "json" };
import { STARTING_ITEM_RARITIES, TOME_SLOT_ITEM, WEAPON_SLOT_ITEM } from "./item-names.js";
import { desertGrave, enemiesOnTier } from "./quest-encounters.js";

const STARTING_MAP = "Forest";
const ITEM_GATES = new Set(["items", "items_progress", "items_characters", "all"]);
const BOSSES = new Set(gameData.bosses);
const COMBAT_KINDS = new Set(["kill", "weapon_kill", "survive_swarm", "greed_shrines", "complete_tier"]);
const TIER_RANK = {};
const TIER_MAP = {};
const MAP_TIERS = {};
let hardestTier = 0;
for (const [map, count] of Object.entries(gameData.progressive_tiers)) {
  const names = count <= 1 ? [map] : Array.from({ length: count }, (_, index) => `${map} ${index + 1}`);
  MAP_TIERS[map] = names;
  if (names.length > hardestTier) hardestTier = names.length;
  for (const name of names) TIER_MAP[name] = map;
}
for (const names of Object.values(MAP_TIERS)) {
  if (names.length <= 1) TIER_RANK[names[0]] = hardestTier;
  else names.forEach((name, index) => { TIER_RANK[name] = index + 1; });
}

function named(prefix, name) {
  return `${prefix} - ${name}`;
}

export function hasStartingQuest(slot) {
  const starters = slot.starting_characters;
  const forced = new Set(slot.enabled_characters.filter(id =>
    slot.forced_items[named("Character", gameData.names.characters[id])] > 0));
  const covered = new Set();
  const tierOpen = tier => {
    const map = TIER_MAP[tier];
    if (map !== STARTING_MAP && !ITEM_GATES.has(slot.map_gate)) return true;
    if (slot.map_progression === "map_unlocks") return map === STARTING_MAP || slot.forced_items[named("Map", map)] > 0;
    const steps = slot.forced_items[named("Progressive Tier", map)] || (map === STARTING_MAP ? 1 : 0);
    return MAP_TIERS[map]?.indexOf(tier) < steps;
  };
  for (const quest of slot.quests) {
    if (quest.progression === "exclude") continue;
    const tiers = quest.tiers?.length ? quest.tiers : Object.keys(TIER_MAP);
    const open = tiers.filter(tierOpen);
    if (!open.length || (quest.rule === "every" && open.length < tiers.length)) continue;
    let pool = quest.scope === "character" ? quest.characters : slot.enabled_characters;
    if (["kill", "weapon_kill"].includes(quest.kind)) {
      const routes = open.flatMap(tier => enemiesOnTier(quest, tier).map(enemy => desertGrave(enemy, tier)));
      if (!routes.length) continue;
      if (routes.every(Boolean)) pool = pool.filter(id => id === "Calcium");
    }
    const unassigned = quest.scope === "character" ? quest.characters.length - quest.characterCount : 0;
    const guaranteed = pool.filter(id => forced.has(id)).length
      + Math.max(0, slot.starting_character_count - starters.filter(id => !pool.includes(id) || forced.has(id)).length);
    if (guaranteed > unassigned) return true;
    if (!unassigned) for (const id of pool) covered.add(id);
  }
  return starters.filter(id => !covered.has(id)).length < slot.starting_character_count;
}

function copies(value) {
  const count = Math.round(Number(value));
  if (!Number.isFinite(count) || count <= 0) return 0;
  return count;
}

function itemKind(name, promoteTomes) {
  if (
    name.startsWith("Item - ")
    || name.startsWith("Powerup - ")
    || name.startsWith("Shrine Upgrade - ")
    || name.startsWith("Shady Guy - ")
    || name.startsWith("Starting Item - ")
  ) return "useful";
  if (name.startsWith("Tome - ")) return promoteTomes ? "progression" : "useful";
  return "progression";
}

function combatRank(quest, tiers) {
  if (quest.combat_logic === "expert" || !COMBAT_KINDS.has(quest.kind)) return 0;
  const listed = tiers.filter((tier) => TIER_RANK[tier]);
  if (!listed.length) return 0;
  const enemies = quest.enemies || [quest.enemy];
  let boss = quest.kind === "complete_tier";
  if (!boss && (quest.kind === "kill" || quest.kind === "weapon_kill")) {
    boss = enemies.every((enemy) => BOSSES.has(enemy));
  }
  if (quest.kind === "complete_tier" && quest.rule === "every") {
    return Math.max(...listed.map((tier) => TIER_RANK[tier]));
  }
  const easiest = listed.reduce((best, tier) => (TIER_RANK[tier] < TIER_RANK[best] ? tier : best));
  const rank = TIER_RANK[easiest];
  if (rank === 1 && !boss) return 0;
  return rank;
}

function combatRequired(quest, tiers) {
  let rank = combatRank(quest, tiers);
  if (quest.combat_logic === "expert") return rank > 0;
  const known = tiers.filter((tier) => TIER_RANK[tier]);
  if (known.length) {
    const tierRank = Math.min(...known.map((tier) => TIER_RANK[tier]));
    let traversal = 0;
    if (quest.kind === "survive_swarm") traversal = tierRank;
    else {
      traversal = Math.min(...known.map((tier) => (
        MAP_TIERS[TIER_MAP[tier]].length <= 1 ? 0 : TIER_RANK[tier] - 1
      )));
    }
    if (traversal) rank = Math.max(rank, traversal);
  }
  return rank > 0;
}

function promoteTomes(state) {
  const goal = state.goal || {};
  if ((goal.stageMode === "overall" || goal.stageMode === "total") && copies(goal.stageWins)) return true;
  if (goal.stageMode === "per_tier" && Object.values(goal.tiers || {}).some((count) => copies(count))) return true;
  if (goal.winMode === "random_group" || goal.winMode === "any_characters") return true;
  if (Object.keys(goal.tierWins ?? {}).length) return true;
  if (goal.winMode === "each_character" && copies(goal.characterWins)) return true;
  if (goal.winMode === "per_character" && Object.values(goal.wins || {}).some((count) => copies(count))) return true;
  for (const quest of state.questList || []) {
    if (quest.kind === "tome_level") return true;
    const tiers = Array.isArray(quest.tiers) ? quest.tiers : [];
    if (combatRequired(quest, tiers) || tiers.some((tier) => combatRequired(quest, [tier]))) return true;
  }
  return false;
}

export function questCheckParts(quests, namesFor) {
  let global = 0;
  let excluded = 0;
  const grouped = new Map();
  for (const quest of quests) {
    const names = namesFor(quest);
    if (!names.length) continue;
    if (quest.scope !== "character") {
      global += names.length;
      if (quest.progression === "exclude") excluded += names.length;
      continue;
    }
    const raw = Number(quest.characterCount);
    const give = Number.isFinite(raw) ? Math.round(raw) : names.length;
    const characters = Math.min(names.length, Math.max(0, give));
    if (characters <= 0) continue;
    if (quest.progression === "exclude") excluded += characters;
    grouped.set(characters, (grouped.get(characters) || 0) + 1);
  }
  const character = [...grouped.entries()]
    .sort((a, b) => b[0] - a[0])
    .map(([characters, count]) => ({ characters, quests: count }));
  const total = global + character.reduce((sum, group) => sum + group.quests * group.characters, 0);
  return { total, global, character, excluded };
}

export function countQuestChecks(quests, namesFor) {
  return questCheckParts(quests, namesFor).total;
}

function shopCopies(id, shop) {
  if (id === "Refresh") return copies(shop.refresh);
  if (id === "Skip") return copies(shop.skip);
  if (id === "Banish") return copies(shop.banish);
  return copies(gameData.shop_items[id]);
}

function mapGear(state) {
  const progressive = state.mapProgression !== "map_unlocks";
  const items = ITEM_GATES.has(state.mapGate);
  const rows = [];
  if (progressive) {
    for (const [map, count] of Object.entries(gameData.progressive_tiers)) {
      if (!items && map !== STARTING_MAP) continue;
      let left = count;
      if (map === STARTING_MAP) left -= 1;
      rows.push([named("Progressive Tier", map), left]);
    }
  } else if (items) {
    for (const map of Object.keys(gameData.progressive_tiers)) {
      if (map === STARTING_MAP) continue;
      rows.push([named("Map", map), 1]);
    }
  }
  return rows;
}

function shrineGear(mode) {
  if (mode !== "charge" && mode !== "charge_and_stats") return [];
  const names = ["Unlock - Shrines"];
  if (mode === "charge_and_stats") {
    for (const label of Object.values(gameData.shrine_stats)) names.push(named("Shrine Upgrade", label));
  }
  return names;
}

function interactableGear(spec) {
  const names = [];
  if (spec.moai) names.push("Unlock - Moai");
  if (spec.balance) names.push("Unlock - Balance Shrine");
  if (spec.shady === "unlock") names.push("Unlock - Shady Guy");
  else if (spec.shady === "rarities") {
    for (const color of gameData.interactables.shady_colors) names.push(named("Shady Guy", color));
  }
  if (spec.microwave === "unlock") names.push("Unlock - Microwaves");
  else if (spec.microwave === "tiers") {
    for (const tier of gameData.interactables.microwave_tiers) names.push(named("Microwave", tier));
  }
  if (spec.pots === "unlock") names.push("Unlock - Pots");
  else if (spec.pots === "types") names.push("Pot - Normal", "Pot - Silver");
  if (spec.tumbleweeds) names.push("Unlock - Tumbleweeds");
  if (spec.chests === "unlock") names.push("Unlock - Chests");
  else if (spec.chests === "types") {
    for (const kind of gameData.interactables.chest_kinds) names.push(named("Chest", kind));
  }
  if (spec.crypt) names.push("Unlock - Crypt");
  if (spec.difficulty === "unlock") names.push("Unlock - Greed Shrine");
  else if (spec.difficulty === "types") {
    names.push("Unlock - Greed Shrine", "Unlock - Boss Curse Shrine", "Unlock - Challenge Shrine");
  }
  if (spec.succ) names.push("Unlock - Shrine of Succ");
  return names;
}

function extraRows(state) {
  const rows = [];
  for (const trap of state.traps || []) {
    rows.push({ name: named("Trap", trap.name), count: copies(trap.count), bucket: "traps" });
  }
  const rewards = state.rewards || {};
  rows.push(
    { name: "Filler - Chest", count: copies(rewards.chest), bucket: "filler" },
    { name: "Filler - Moai", count: copies(rewards.moai), bucket: "filler" },
    { name: "Filler - Shrine", count: copies(rewards.shrine), bucket: "filler" },
    { name: "Filler - Gold", count: copies(rewards.gold), bucket: "filler" },
    { name: "Filler - Silver", count: copies(rewards.silver), bucket: "filler" },
  );
  const startingItems = state.runStart || {};
  for (const rarity of STARTING_ITEM_RARITIES) {
    rows.push({ name: named("Starting Item", rarity), count: copies(startingItems[rarity]), bucket: "useful" });
  }
  const fog = state.fog || {};
  if (fog.mode === "unlock") rows.push({ name: "Unlock - Fog", count: 1, bucket: "progression" });
  else if (fog.mode === "progressive") rows.push({ name: "Progressive - Fog", count: copies(fog.steps), bucket: "progression" });
  return rows.filter((row) => row.count > 0);
}

export function summarizeSlot(state) {
  const roster = state.enabledCharacters ?? gameData.characters;
  const tomesProgress = promoteTomes(state);
  const classify = (name) => itemKind(name, tomesProgress);
  const pool = new Map();
  const forcedLeft = {};
  for (const [name, count] of Object.entries(state.forced || {})) {
    const copiesLeft = copies(count);
    if (copiesLeft) forcedLeft[name] = copiesLeft;
  }

  const add = (name, count, kind) => {
    const left = copies(count);
    if (!left) return;
    const row = pool.get(name);
    if (row) row.count += left;
    else pool.set(name, { count: left, kind });
  };

  for (const id of roster) add(named("Character", gameData.names.characters[id]), 1, "progression");
  for (const id of gameData.weapons) add(named("Weapon", gameData.names.weapons[id]), 1, "progression");
  for (const id of Object.keys(gameData.items)) add(named("Item", gameData.names.items[id]), 1, "useful");
  for (const id of gameData.tomes) add(named("Tome", gameData.names.tomes[id]), 1, classify(named("Tome", gameData.names.tomes[id])));
  for (const id of Object.keys(gameData.shop_items)) {
    add(named("Shop", gameData.names.shop[id]), shopCopies(id, state.shop || {}), "progression");
  }
  for (const rarity of STARTING_ITEM_RARITIES) add(named("Starting Item", rarity), 1, "useful");

  const removeStarting = (names, count) => {
    const overlap = names.filter(name => forcedLeft[name]).length;
    let left = copies(count) - overlap;
    for (const name of names) {
      if (left <= 0) break;
      if (!forcedLeft[name] && pool.delete(name)) left--;
    }
  };

  const characters = state.startingCharacterNames ?? roster.map(id => named("Character", gameData.names.characters[id]));
  const itemIds = state.startingItemIds ?? Object.keys(gameData.items);
  const itemName = id => named("Item", gameData.names.items[id]);
  removeStarting(characters, state.startingCharacters);
  if (state.startingRarities) {
    for (const [rarity, count] of Object.entries(state.startingRarities)) {
      removeStarting(itemIds.filter(id => gameData.items[id] === rarity).map(itemName), count);
    }
  } else {
    removeStarting(state.startingItemNames ?? itemIds.map(itemName), state.startingItems);
  }

  for (const [name, count] of mapGear(state)) add(name, count, "progression");
  add(WEAPON_SLOT_ITEM, state.weaponSlots, "progression");
  add(TOME_SLOT_ITEM, state.tomeSlots, "progression");
  add("Shop - Archipelago Chest", state.chestUpgradeSteps, "progression");
  for (const id of state.powerups || []) add(named("Powerup", gameData.powerups[id].name), 1, "useful");
  for (const name of shrineGear(state.shrine)) add(name, 1, classify(name));
  for (const name of interactableGear(state.interactables || {})) add(name, 1, classify(name));

  const takeForced = (name, count) => {
    const left = forcedLeft[name] || 0;
    if (left <= 0) return count;
    const taken = Math.min(left, count);
    forcedLeft[name] = left - taken;
    return count - taken;
  };

  let progression = 0;
  let useful = 0;
  let traps = 0;
  let rewards = 0;
  for (const [name, row] of pool) {
    const count = takeForced(name, row.count);
    if (row.kind === "useful") useful += count;
    else progression += count;
  }
  for (const extra of extraRows(state)) {
    const count = takeForced(extra.name, extra.count);
    if (extra.bucket === "traps") traps += count;
    else if (extra.bucket === "useful") useful += count;
    else if (extra.bucket === "progression") progression += count;
    else rewards += count;
  }

  const chestEach = Math.min(100, copies(state.chestLocations));
  const chests = chestEach * roster.length;
  const shop = Math.min(100, copies(state.shopLocations));
  const quests = copies(state.quests);
  const locations = chests + shop + quests;
  const required = progression + useful;
  const open = locations - copies(state.excludedQuests) - required;
  const free = locations - required - traps - rewards;
  const warnings = [];
  const missing = Math.max(-open, -free);
  const checks = missing === 1 ? "check" : "checks";
  if (open < Math.min(free, 0)) {
    warnings.push(`Required items need ${missing} more ${checks} with progression allowed.`);
  } else if (free < 0) {
    warnings.push(`The item pool needs ${missing} more ${checks}.`);
  }
  const filler = rewards + Math.max(0, free);
  return {
    locations: { total: locations, chests, shop, quests, chestEach, characters: roster.length },
    items: { total: required + traps + filler, progression, useful, traps, filler },
    free,
    open,
    warnings,
  };
}
