from collections import Counter

from BaseClasses import ItemClassification
from Options import OptionError

from ..catalog.ids import PROGRESSIVE_COUNTS, mapProgressionItemNames
from ..catalog.items import (
    BALANCE_UNLOCK,
    CHEST_TYPE_NAMES,
    CHEST_UNLOCK,
    CRYPT_UNLOCK,
    DIFFICULTY_TYPE_NAMES,
    DIFFICULTY_UNLOCK,
    MICROWAVE_TIER_NAMES,
    MICROWAVE_UNLOCK,
    MOAI_UNLOCK,
    POT_TYPES,
    POT_UNLOCK,
    POWERUP_ITEM_NAMES,
    PROGRESSIVE_FOG,
    PROGRESSIVE_TOME_SLOT,
    PROGRESSIVE_WEAPON_SLOT,
    REWARD_CHEST,
    REWARD_GOLD,
    REWARD_MOAI,
    REWARD_SHRINE,
    REWARD_SILVER,
    SHADY_COLOR_NAMES,
    SHADY_UNLOCK,
    SHOP_ARCHIPELAGO_CHEST,
    SHRINE_CHARGE,
    SHRINE_STAT_NAMES,
    SUCC_UNLOCK,
    TUMBLEWEED_UNLOCK,
    UNLOCK_FOG,
    item_table,
    rewardNames,
)
from ..catalog.load import MAP_UNLOCKS, PROGRESSIVE_TIERS, STARTING_MAP, TRAP_SPECS
from ..catalog.names import mapItem, progressiveTierItem, startingItem, trapItem
from ..options import (
    Chests,
    DifficultyShrines,
    FoggedMap,
    MapGate,
    MapProgression,
    Microwave,
    Pots,
    ShadyGuys,
    ShrineRandomization,
)
from .rules import assertRewardRoom

def createItems(world) -> None:
    from .. import MegabonkItem
    deferred = deferredItemNames() | world.disabledItems
    items: list[MegabonkItem] = []
    for name, data in item_table.items():
        if name in deferred or name in world.precollected:
            continue
        if data["classification"] == ItemClassification.trap:
            continue
        count = takeForced(world, name, progressiveCount(world, name))
        classification = data["classification"]
        if world.promoteTomes and name.startswith("Tome - "):
            classification = ItemClassification.progression
        for _ in range(count):
            items.append(MegabonkItem(name, classification, data["id"], world.player))
    for name in world.precollected:
        if name == progressiveTierItem(STARTING_MAP):
            continue
        items.append(world.create_item(world.random.choice(world.cosmeticNames)))
    for name in activeMapItems(world):
        count = progressiveCount(world, name)
        if name in world.precollected or int(world.options.start_inventory.value.get(name, 0) or 0) >= 1:
            count -= 1
        count = takeForced(world, name, max(count, 0))
        for _ in range(count):
            items.append(world.create_item(name))
    for name, copies in (
        (PROGRESSIVE_WEAPON_SLOT, world.weaponSlotMax - world.weaponSlotStart),
        (PROGRESSIVE_TOME_SLOT, world.tomeSlotMax - world.tomeSlotStart),
        (SHOP_ARCHIPELAGO_CHEST, int(world.options.chest_upgrade_steps.value)),
    ):
        for _ in range(takeForced(world, name, copies)):
            items.append(world.create_item(name))
    for name in withoutForced(world, configuredPowerups(world)):
        items.append(world.create_item(name))
    for name in withoutForced(world, configuredShrines(world)):
        items.append(world.create_item(name))
    for name in withoutForced(world, configuredInteractables(world)):
        items.append(world.create_item(name))

    locations = len(world.multiworld.get_unfilled_locations(world.player))
    fillerNames = set(world.cosmeticNames)
    if len(items) > locations:
        overflow = len(items) - locations
        trimmed: list[MegabonkItem] = []
        for item in items:
            if overflow and item.name in fillerNames:
                overflow -= 1
                continue
            trimmed.append(item)
        if overflow:
            raise OptionError(f"Required items exceed the {locations} available checks by {overflow}. Add chest/shop checks or quests, or reduce item copies")
        items = trimmed
    while len(items) < locations:
        items.append(world.create_item(world.random.choice(world.cosmeticNames)))

    rewards = configuredRewards(world)
    extraNames = withoutForced(world, configuredTraps(world) + rewards + configuredStartingItems(world) + configuredMapFog(world))
    if extraNames:
        fillerIndexes = []
        for index, item in enumerate(items):
            if item.name in fillerNames:
                fillerIndexes.append(index)
        if len(extraNames) > len(fillerIndexes):
            raise OptionError(
                f"Traps, rewards, run start items, and map fog need {len(extraNames)} filler slots, "
                f"but only {len(fillerIndexes)} are available"
            )
        for index, name in zip(fillerIndexes, extraNames):
            items[index] = world.create_item(name)

    if world.replacedCosmetics:
        indexes = [i for i, item in enumerate(items) if item.name in world.replacedCosmetics]
        for index, name in zip(indexes, replacementRewards(world, len(indexes), rewards)):
            items[index] = world.create_item(name)

    progressItems = set()
    for item in items + list(world.multiworld.precollected_items[world.player]):
        if item.advancement:
            progressItems.add(item.name)
    world.mapProgressItems = sorted(progressItems)
    world.multiworld.itempool += items
    assertRewardRoom(world, items)
    world.goalItemTotal = 0
    for item in items:
        if not item.classification & ItemClassification.trap:
            world.goalItemTotal += 1
    world.goalCheckTotal = locations

def configuredMapFog(world) -> list[str]:
    mode = world.options.fogged_map.value
    if mode == FoggedMap.option_unlock:
        return [UNLOCK_FOG]
    if mode == FoggedMap.option_progressive:
        return [PROGRESSIVE_FOG] * int(world.options.fog_steps.value)
    return []

def configuredStartingItems(world) -> list[str]:
    if not world.options.run_start_items:
        return []
    counts = (
        ("Common", int(world.options.run_start_common.value)),
        ("Rare", int(world.options.run_start_rare.value)),
        ("Epic", int(world.options.run_start_epic.value)),
        ("Legendary", int(world.options.run_start_legendary.value)),
    )
    names = []
    for rarity, count in counts:
        names.extend([startingItem(rarity)] * count)
    return names

def configuredPowerups(world) -> list[str]:
    enabled = world.options.powerups.value
    names = []
    for key, on in enabled.items():
        if on:
            names.append(POWERUP_ITEM_NAMES[key])
    return names

def configuredShrines(world) -> list[str]:
    mode = world.options.shrine_randomization.value
    if mode == ShrineRandomization.option_off:
        return []
    names = [SHRINE_CHARGE]
    if mode == ShrineRandomization.option_charge_and_stats:
        names.extend(SHRINE_STAT_NAMES)
    return names

def configuredInteractables(world) -> list[str]:
    names = []
    if world.options.moai_unlock:
        names.append(MOAI_UNLOCK)
    if world.options.balance_shrine:
        names.append(BALANCE_UNLOCK)
    shady = world.options.shady_guys.value
    if shady == ShadyGuys.option_unlock:
        names.append(SHADY_UNLOCK)
    elif shady == ShadyGuys.option_rarities:
        names.extend(SHADY_COLOR_NAMES)
    microwave = world.options.microwave.value
    if microwave == Microwave.option_unlock:
        names.append(MICROWAVE_UNLOCK)
    elif microwave == Microwave.option_tiers:
        names.extend(MICROWAVE_TIER_NAMES)
    pots = world.options.pots.value
    if pots == Pots.option_unlock:
        names.append(POT_UNLOCK)
    elif pots == Pots.option_types:
        names.extend(POT_TYPES)
    if world.options.tumbleweed_unlock:
        names.append(TUMBLEWEED_UNLOCK)
    chests = world.options.chests.value
    if chests == Chests.option_unlock:
        names.append(CHEST_UNLOCK)
    elif chests == Chests.option_types:
        names.extend(CHEST_TYPE_NAMES)
    if world.options.crypt_unlock:
        names.append(CRYPT_UNLOCK)
    difficulty = world.options.difficulty_shrines.value
    if difficulty == DifficultyShrines.option_unlock:
        names.append(DIFFICULTY_UNLOCK)
    elif difficulty == DifficultyShrines.option_types:
        names.extend(DIFFICULTY_TYPE_NAMES)
    if world.options.succ_shrine:
        names.append(SUCC_UNLOCK)
    return names

def replacementRewards(world, count: int, rewards: list[str]) -> list[str]:
    if not count:
        return []
    weights = Counter(rewards or rewardNames)
    total = sum(weights.values())
    names = []
    remainders = []
    for name, weight in weights.items():
        copies, remainder = divmod(count * weight, total)
        names.extend([name] * copies)
        remainders.append((remainder, name))
    world.random.shuffle(remainders)
    remainders.sort(key=lambda entry: entry[0], reverse=True)
    names.extend(name for _, name in remainders[:count - len(names)])
    world.random.shuffle(names)
    return names

def configuredRewards(world) -> list[str]:
    names = []
    for option, name in (
        (world.options.reward_chest, REWARD_CHEST),
        (world.options.reward_moai, REWARD_MOAI),
        (world.options.reward_shrine, REWARD_SHRINE),
        (world.options.reward_gold, REWARD_GOLD),
        (world.options.reward_silver, REWARD_SILVER),
    ):
        names.extend([name] * int(option.value))
    return names

def configuredTraps(world) -> list[str]:
    if not world.options.traps_enabled:
        return []
    names = []
    for trapId, settings in world.options.traps.value.items():
        if not settings["enabled"] or settings["count"] < 1:
            continue
        names.extend([trapItem(TRAP_SPECS[trapId]["name"])] * settings["count"])
    return names

def deferredItemNames() -> set[str]:
    names = set(mapProgressionItemNames())
    names.update((
        UNLOCK_FOG,
        PROGRESSIVE_FOG,
        PROGRESSIVE_WEAPON_SLOT,
        PROGRESSIVE_TOME_SLOT,
        SHOP_ARCHIPELAGO_CHEST,
        SHRINE_CHARGE,
        MOAI_UNLOCK,
        BALANCE_UNLOCK,
        SHADY_UNLOCK,
        MICROWAVE_UNLOCK,
        SUCC_UNLOCK,
        CHEST_UNLOCK,
        CRYPT_UNLOCK,
        POT_UNLOCK,
        TUMBLEWEED_UNLOCK,
        DIFFICULTY_UNLOCK,
        *rewardNames,
    ))
    names.update(POWERUP_ITEM_NAMES.values())
    names.update(SHRINE_STAT_NAMES)
    names.update(SHADY_COLOR_NAMES)
    names.update(MICROWAVE_TIER_NAMES)
    names.update(CHEST_TYPE_NAMES)
    names.update(POT_TYPES)
    names.update(DIFFICULTY_TYPE_NAMES)
    return names

def progressiveCount(world, name: str) -> int:
    if name in ("Shop - Refresh", "Shop - Skip", "Shop - Banish"):
        return int(getattr(world.options, "shop_" + name.removeprefix("Shop - ").lower() + "_max"))
    return PROGRESSIVE_COUNTS.get(name, 1)

def takeForced(world, name: str, count: int) -> int:
    left = world.forcedLeft.get(name, 0)
    if left <= 0 or count <= 0:
        return count
    taken = min(left, count)
    world.forcedLeft[name] = left - taken
    return count - taken

def withoutForced(world, names: list[str]) -> list[str]:
    kept = []
    for name in names:
        if takeForced(world, name, 1) == 0:
            continue
        kept.append(name)
    return kept

def activeMapItems(world) -> list[str]:
    if world.options.map_progression == MapProgression.option_map_unlocks:
        names = [mapItem(name) for name in MAP_UNLOCKS]
    else:
        names = [progressiveTierItem(name) for name in PROGRESSIVE_TIERS]
    if int(world.options.map_gate) in (MapGate.option_items, MapGate.option_items_progress, MapGate.option_items_characters, MapGate.option_all):
        return names
    skipped = {mapItem(name) for name in MAP_UNLOCKS}
    skipped.update(progressiveTierItem(name) for name in MAP_UNLOCKS)
    kept = []
    for name in names:
        if name not in skipped:
            kept.append(name)
    return kept