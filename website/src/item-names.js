import gameData from "../../shared/game_data.json" with { type: "json" };

const STARTING_MAP = "Forest";

const TRAPS = [
  "Lose Money",
  "Slow Player",
  "Swarm Spawn",
  "Enemy Speedup",
  "Random Warp",
  "Disable Jump",
  "Tornado Spawn",
  "Greed Shrine",
  "Miniboss Spawn",
  "Remove Item",
  "Map Fog",
  "Boss Curse",
  "Chest Price Increase",
];

export const STARTING_ITEM_RARITIES = ["Common", "Rare", "Epic", "Legendary"];
export const WEAPON_SLOT_ITEM = "Shop - Weapon Slot";
export const TOME_SLOT_ITEM = "Shop - Tome Slot";

const LEGACY_STARTING_SLOT_NAMES = new Map([
  ...STARTING_ITEM_RARITIES.map((rarity) => [`Starting Slot - ${rarity}`, `Starting Item - ${rarity}`]),
  ["Starting Slot - Weapon", WEAPON_SLOT_ITEM],
  ["Starting Slot - Tome", TOME_SLOT_ITEM],
]);

export function canonicalItemName(name) {
  return LEGACY_STARTING_SLOT_NAMES.get(name) ?? name;
}

function named(prefix, names) {
  return names.map((name) => `${prefix} - ${name}`);
}

function labeled(prefix, group, ids) {
  return ids.map((id) => `${prefix} - ${gameData.names[group][id]}`);
}

export function disabledPoolItems(roster, skinsInPool, hatsInPool) {
  const disabled = gameData.characters.filter(id => !roster.includes(id));
  const disabledSkins = skinsInPool ? disabled : gameData.characters;
  return new Set([
    ...labeled("Character", "characters", disabled),
    ...labeled("Skin", "skins", disabledSkins.flatMap(id => gameData.skins[id].slice(1))),
    ...labeled("Hat", "hats", hatsInPool ? [] : gameData.hats),
  ]);
}

function collect() {
  const names = [
    ...labeled("Character", "characters", gameData.characters),
    ...labeled(
      "Skin",
      "skins",
      Object.values(gameData.skins).flatMap((skins) => skins.slice(1)),
    ),
    ...labeled("Weapon", "weapons", gameData.weapons),
    ...labeled("Item", "items", Object.keys(gameData.items)),
    ...labeled("Tome", "tomes", gameData.tomes),
    ...labeled("Shop", "shop", Object.keys(gameData.shop_items).filter((id) => gameData.shop_items[id] > 0)),
    ...labeled("Hat", "hats", gameData.hats),
    ...named("Progressive Tier", Object.keys(gameData.progressive_tiers)),
    ...named("Map", Object.keys(gameData.progressive_tiers).filter((name) => name !== STARTING_MAP)),
    ...named("Starting Item", STARTING_ITEM_RARITIES),
    "Unlock - Fog",
    "Progressive - Fog",
    WEAPON_SLOT_ITEM,
    TOME_SLOT_ITEM,
    ...named("Powerup", Object.values(gameData.powerups).map((powerup) => powerup.name)),
    "Unlock - Shrines",
    ...named("Shrine Upgrade", Object.values(gameData.shrine_stats)),
    "Unlock - Moai",
    "Unlock - Balance Shrine",
    "Unlock - Shady Guy",
    ...named("Shady Guy", gameData.interactables.shady_colors),
    "Unlock - Microwaves",
    ...named("Microwave", gameData.interactables.microwave_tiers),
    "Unlock - Shrine of Succ",
    "Unlock - Pots",
    "Pot - Normal",
    "Pot - Silver",
    "Unlock - Tumbleweeds",
    "Unlock - Chests",
    "Shop - Archipelago Chest",
    ...named("Chest", gameData.interactables.chest_kinds),
    "Unlock - Greed Shrine",
    "Unlock - Boss Curse Shrine",
    "Unlock - Challenge Shrine",
    ...named("Filler", ["Chest", "Moai", "Shrine", "Gold", "Silver"]),
    ...named("Trap", TRAPS),
  ];
  return [...new Set(names)].sort((a, b) => a.localeCompare(b));
}

export const ITEM_NAMES = collect();

const ITEM_SET = new Set(ITEM_NAMES);

export function isItemName(name) {
  return ITEM_SET.has(name);
}

function queryWords(query) {
  return query.trim().toLowerCase().split(/\s+/).filter(Boolean);
}

function suggestionRank(name, words) {
  const hay = name.toLowerCase();
  const tokens = hay.split(/[^a-z0-9]+/).filter(Boolean);
  let score = 0;
  if (words.every((word) => tokens.some((token) => token.startsWith(word)))) score -= 4;
  if (hay.startsWith(words[0])) score -= 2;
  let from = 0;
  for (const word of words) {
    const at = hay.indexOf(word, from);
    if (at < 0) return score;
    from = at + word.length;
  }
  return score - 1;
}

export function itemSuggestions(query) {
  const words = queryWords(query);
  if (!words.length) return [];
  return ITEM_NAMES.filter((name) => {
    const hay = name.toLowerCase();
    return words.every((word) => hay.includes(word));
  }).sort((a, b) => {
    const rank = suggestionRank(a, words) - suggestionRank(b, words);
    if (rank !== 0) return rank;
    return a.localeCompare(b);
  });
}