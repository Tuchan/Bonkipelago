from .load import (
    BASE_ID,
    CHARACTERS,
    HATS,
    MAP_UNLOCKS,
    PASSIVE_ITEMS,
    PROGRESSIVE_TIERS,
    SHOP_ITEMS,
    SKINS_MAP,
    TOMES,
    WEAPONS,
)
from .names import characterItem, hatItem, mapItem, passiveItem, progressiveTierItem, shopItem, skinItem, tomeItem, weaponItem

CHESTS_PER_CHARACTER_LIMIT = 100
SHOP_LOCATION_LIMIT = 100
CHEST_LOCATION_LIMIT = CHESTS_PER_CHARACTER_LIMIT * len(CHARACTERS)
COMPLETION_CHARACTER_ITEMS: list[str] = [characterItem(c) for c in CHARACTERS]

def menuQuestCount() -> int:
    from .quests import QUEST_LOCATION_NAMES
    return len(QUEST_LOCATION_NAMES)

def staticQuestIndex(name: str) -> int:
    from .quests import QUEST_LOCATION_NAMES
    try:
        return QUEST_LOCATION_NAMES.index(name)
    except ValueError:
        return extraQuestIndex(name, "")

extraQuestIndexes: dict[tuple, int] = {}

def extraQuestIndex(action: str, who: str, tiers=None) -> int:
    key = (action, who, None if tiers is None else tuple(tiers))
    index = extraQuestIndexes.get(key)
    if index is None:
        index = len(extraQuestIndexes)
        extraQuestIndexes[key] = index
    return menuQuestCount() + SHOP_LOCATION_LIMIT + index

def mapProgressionItemNames() -> list[str]:
    names = [progressiveTierItem(name) for name in PROGRESSIVE_TIERS]
    names.extend(mapItem(name) for name in MAP_UNLOCKS)
    return names

def nonShopNames() -> list[str]:
    names: list[str] = []
    names.extend(characterItem(c) for c in CHARACTERS)
    for c in CHARACTERS:
        skin_list = SKINS_MAP.get(c, [])
        for s in skin_list[1:]:
            names.append(skinItem(s))
    names.extend(weaponItem(w) for w in WEAPONS)
    names.extend(passiveItem(n) for n in PASSIVE_ITEMS)
    names.extend(tomeItem(n) for n in TOMES)
    return names

def buildUniqueItemNames() -> list[str]:
    names = nonShopNames()
    names.extend(shopItem(name) for name, count in SHOP_ITEMS.items() if count > 0)
    names.extend(hatItem(n) for n in HATS)
    names.extend(mapProgressionItemNames())
    if len(names) != len(set(names)):
        seen: set[str] = set()
        dupes: set[str] = set()
        for n in names:
            if n in seen:
                dupes.add(n)
            seen.add(n)
        raise ValueError(f"Duplicate AP item names: {dupes}")
    return names

UNIQUE_ITEM_NAMES: list[str] = buildUniqueItemNames()
TOTAL_UNIQUE_ITEMS: int = len(UNIQUE_ITEM_NAMES)

PROGRESSIVE_COUNTS: dict[str, int] = {
    shopItem(name): max_lv for name, max_lv in SHOP_ITEMS.items()
}
PROGRESSIVE_COUNTS.update({
    progressiveTierItem(name): count for name, count in PROGRESSIVE_TIERS.items()
})

def questLocationBase() -> int:
    return BASE_ID + CHEST_LOCATION_LIMIT

def chestLocationName(character: str, number: int) -> str:
    return f"AP Chest {number} - {character}"

def isChestLocation(name: str) -> bool:
    return name.startswith("AP Chest ")

def characterChestIndex(character_index: int, number: int) -> int:
    return character_index * CHESTS_PER_CHARACTER_LIMIT + (number - 1)

def chestLocationId(index: int) -> int:
    return BASE_ID + index

def shopLocationBase() -> int:
    return questLocationBase() + menuQuestCount()

def shopLocationId(index: int) -> int:
    return shopLocationBase() + index

def storedQuestId(index: int) -> int:
    return questLocationBase() + index