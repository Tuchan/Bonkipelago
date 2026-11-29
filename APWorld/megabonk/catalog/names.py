from .load import gameData

def displayName(group: str, name: str) -> str:
    try:
        return gameData["names"][group][name]
    except KeyError:
        raise KeyError(f"No display name for {group} {name!r}") from None

def characterItem(name: str) -> str:
    return f"Character - {displayName('characters', name)}"

def skinItem(name: str) -> str:
    return f"Skin - {displayName('skins', name)}"

def weaponItem(name: str) -> str:
    return f"Weapon - {displayName('weapons', name)}"

def passiveItem(name: str) -> str:
    return f"Item - {displayName('items', name)}"

def tomeItem(name: str) -> str:
    return f"Tome - {displayName('tomes', name)}"

def shopItem(name: str) -> str:
    return f"Shop - {displayName('shop', name)}"

def hatItem(name: str) -> str:
    return f"Hat - {displayName('hats', name)}"

def progressiveTierItem(name: str) -> str:
    return f"Progressive Tier - {name}"

def mapItem(name: str) -> str:
    return f"Map - {name}"

def trapItem(name: str) -> str:
    return f"Trap - {name}"

def startingSlotItem(rarity: str) -> str:
    return f"Starting Slot - {rarity}"