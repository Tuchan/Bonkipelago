from BaseClasses import ItemClassification

from .ids import PROGRESSIVE_COUNTS, UNIQUE_ITEM_NAMES
from .load import (
    BASE_ID,
    CHARACTERS,
    CHEST_KINDS,
    HATS,
    MAP_UNLOCKS,
    MICROWAVE_TIERS,
    PASSIVE_ITEMS,
    POWERUP_LABELS,
    PROGRESSIVE_TIERS,
    SHADY_COLORS,
    SHOP_ITEMS,
    SHRINE_STATS,
    SKINS_MAP,
    TOMES,
    TRAP_SPECS,
    WEAPONS,
)
from .names import (
    characterItem,
    hatItem,
    mapItem,
    passiveItem,
    progressiveTierItem,
    shopItem,
    skinItem,
    startingItem,
    tomeItem,
    trapItem,
    weaponItem,
)

_progression = (
    {characterItem(c) for c in CHARACTERS}
    | {weaponItem(w) for w in WEAPONS}
    | {shopItem(s) for s in SHOP_ITEMS}
    | {progressiveTierItem(name) for name in PROGRESSIVE_TIERS}
    | {mapItem(name) for name in MAP_UNLOCKS}
)
_useful = {passiveItem(n) for n in PASSIVE_ITEMS} | {tomeItem(n) for n in TOMES}
_filler = set()
for skins in SKINS_MAP.values():
    for skin in skins[1:]:
        _filler.add(skinItem(skin))
for hat in HATS:
    _filler.add(hatItem(hat))

item_table: dict[str, dict] = {}
for offset, name in enumerate(UNIQUE_ITEM_NAMES):
    if name in _progression:
        classification = ItemClassification.progression
    elif name in _useful:
        classification = ItemClassification.useful
    elif name in _filler:
        classification = ItemClassification.filler
    else:
        raise RuntimeError(f"Unclassified item name: {name!r}")

    item_table[name] = {
        "id": BASE_ID + offset,
        "classification": classification,
    }

trapBase = BASE_ID + len(UNIQUE_ITEM_NAMES)
for offset, spec in enumerate(TRAP_SPECS.values()):
    item_table[trapItem(spec["name"])] = {
        "id": trapBase + offset,
        "classification": ItemClassification.trap,
    }

STARTING_ITEM_RARITIES = ("Common", "Rare", "Epic", "Legendary")

slotBase = trapBase + len(TRAP_SPECS)
for offset, rarity in enumerate(STARTING_ITEM_RARITIES):
    item_table[startingItem(rarity)] = {
        "id": slotBase + offset,
        "classification": ItemClassification.useful,
    }

UNLOCK_FOG = "Unlock - Fog"
item_table[UNLOCK_FOG] = {
    "id": slotBase + len(STARTING_ITEM_RARITIES),
    "classification": ItemClassification.progression,
}

PROGRESSIVE_FOG = "Progressive - Fog"
item_table[PROGRESSIVE_FOG] = {
    "id": slotBase + len(STARTING_ITEM_RARITIES) + 1,
    "classification": ItemClassification.progression,
}

PROGRESSIVE_WEAPON_SLOT = "Shop - Weapon Slot"
item_table[PROGRESSIVE_WEAPON_SLOT] = {
    "id": slotBase + len(STARTING_ITEM_RARITIES) + 2,
    "classification": ItemClassification.progression,
}

PROGRESSIVE_TOME_SLOT = "Shop - Tome Slot"
item_table[PROGRESSIVE_TOME_SLOT] = {
    "id": slotBase + len(STARTING_ITEM_RARITIES) + 3,
    "classification": ItemClassification.progression,
}

SLOT_ITEMS = (PROGRESSIVE_WEAPON_SLOT, PROGRESSIVE_TOME_SLOT)

LEGACY_STARTING_SLOT_NAMES = {
    **{f"Starting Slot - {rarity}": startingItem(rarity) for rarity in STARTING_ITEM_RARITIES},
    "Starting Slot - Weapon": PROGRESSIVE_WEAPON_SLOT,
    "Starting Slot - Tome": PROGRESSIVE_TOME_SLOT,
}

POWERUP_ITEM_NAMES: dict[str, str] = {
    key: f"Powerup - {label}" for key, label in POWERUP_LABELS.items()
}
powerupBase = slotBase + len(STARTING_ITEM_RARITIES) + 4
for offset, name in enumerate(POWERUP_ITEM_NAMES.values()):
    item_table[name] = {
        "id": powerupBase + offset,
        "classification": ItemClassification.useful,
    }

SHRINE_CHARGE = "Unlock - Shrines"
SHRINE_STAT_NAMES: tuple[str, ...] = tuple(f"Shrine Upgrade - {label}" for _, label in SHRINE_STATS)
shrineBase = powerupBase + len(POWERUP_ITEM_NAMES)
item_table[SHRINE_CHARGE] = {
    "id": shrineBase,
    "classification": ItemClassification.progression,
}
for offset, name in enumerate(SHRINE_STAT_NAMES):
    item_table[name] = {
        "id": shrineBase + 1 + offset,
        "classification": ItemClassification.useful,
    }

interactBase = shrineBase + 1 + len(SHRINE_STAT_NAMES)

MOAI_UNLOCK = "Unlock - Moai"
item_table[MOAI_UNLOCK] = {
    "id": interactBase,
    "classification": ItemClassification.progression,
}

BALANCE_UNLOCK = "Unlock - Balance Shrine"
item_table[BALANCE_UNLOCK] = {
    "id": interactBase + 1,
    "classification": ItemClassification.progression,
}

SHADY_UNLOCK = "Unlock - Shady Guy"
item_table[SHADY_UNLOCK] = {
    "id": interactBase + 2,
    "classification": ItemClassification.progression,
}

SHADY_COLOR_NAMES: tuple[str, ...] = tuple(f"Shady Guy - {color}" for color in SHADY_COLORS)
for offset, name in enumerate(SHADY_COLOR_NAMES):
    item_table[name] = {
        "id": interactBase + 3 + offset,
        "classification": ItemClassification.useful,
    }

MICROWAVE_UNLOCK = "Unlock - Microwaves"
item_table[MICROWAVE_UNLOCK] = {
    "id": interactBase + 3 + len(SHADY_COLOR_NAMES),
    "classification": ItemClassification.progression,
}

MICROWAVE_TIER_NAMES: tuple[str, ...] = tuple(f"Microwave - {tier}" for tier in MICROWAVE_TIERS)
microwaveTierBase = interactBase + 4 + len(SHADY_COLOR_NAMES)
for offset, name in enumerate(MICROWAVE_TIER_NAMES):
    item_table[name] = {
        "id": microwaveTierBase + offset,
        "classification": ItemClassification.progression,
    }

SUCC_UNLOCK = "Unlock - Shrine of Succ"
succId = microwaveTierBase + len(MICROWAVE_TIER_NAMES)
item_table[SUCC_UNLOCK] = {
    "id": succId,
    "classification": ItemClassification.progression,
}

POT_UNLOCK = "Unlock - Pots"
lootBase = succId + 1
item_table[POT_UNLOCK] = {
    "id": lootBase,
    "classification": ItemClassification.progression,
}

POT_TYPES = ("Pot - Normal", "Pot - Silver")
for offset, name in enumerate(POT_TYPES):
    item_table[name] = {
        "id": lootBase + 1 + offset,
        "classification": ItemClassification.progression,
    }

CHEST_UNLOCK = "Unlock - Chests"
chestBase = lootBase + 1 + len(POT_TYPES)
item_table[CHEST_UNLOCK] = {
    "id": chestBase,
    "classification": ItemClassification.progression,
}

CHEST_TYPE_NAMES: tuple[str, ...] = tuple(f"Chest - {kind}" for kind in CHEST_KINDS)
for offset, name in enumerate(CHEST_TYPE_NAMES):
    item_table[name] = {
        "id": chestBase + 1 + offset,
        "classification": ItemClassification.progression,
    }

DIFFICULTY_UNLOCK = "Unlock - Greed Shrine"
DIFFICULTY_TYPE_NAMES: tuple[str, ...] = (
    "Unlock - Greed Shrine",
    "Unlock - Boss Curse Shrine",
    "Unlock - Challenge Shrine",
)
difficultyBase = chestBase + 1 + len(CHEST_TYPE_NAMES)
for offset, name in enumerate(DIFFICULTY_TYPE_NAMES):
    item_table[name] = {
        "id": difficultyBase + offset,
        "classification": ItemClassification.progression,
    }

REWARD_CHEST = "Filler - Chest"
REWARD_MOAI = "Filler - Moai"
REWARD_SHRINE = "Filler - Shrine"
REWARD_GOLD = "Filler - Gold"
REWARD_SILVER = "Filler - Silver"
rewardNames = (REWARD_CHEST, REWARD_MOAI, REWARD_SHRINE, REWARD_GOLD, REWARD_SILVER)
rewardBase = difficultyBase + len(DIFFICULTY_TYPE_NAMES)
for offset, name in enumerate(rewardNames):
    item_table[name] = {
        "id": rewardBase + offset,
        "classification": ItemClassification.filler,
    }

SHOP_ARCHIPELAGO_CHEST = "Shop - Archipelago Chest"
item_table[SHOP_ARCHIPELAGO_CHEST] = {
    "id": rewardBase + len(rewardNames),
    "classification": ItemClassification.progression,
}

CRYPT_UNLOCK = "Unlock - Crypt"
item_table[CRYPT_UNLOCK] = {
    "id": rewardBase + len(rewardNames) + 1,
    "classification": ItemClassification.progression,
}

TUMBLEWEED_UNLOCK = "Unlock - Tumbleweeds"
item_table[TUMBLEWEED_UNLOCK] = {
    "id": item_table[CRYPT_UNLOCK]["id"] + 1,
    "classification": ItemClassification.progression,
}

progressive_counts: dict[str, int] = PROGRESSIVE_COUNTS

item_name_to_id: dict[str, int] = {name: data["id"] for name, data in item_table.items()}

filler_item_names: tuple[str, ...] = tuple(
    name
    for name, data in item_table.items()
    if data["classification"] == ItemClassification.filler and name not in rewardNames
)