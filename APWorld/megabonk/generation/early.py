from Options import OptionError

from ..catalog.items import item_table
from ..catalog.load import ITEM_RARITIES, STARTING_MAP, STARTER_WEAPONS, WEAPONS
from ..catalog.names import characterItem, passiveItem, progressiveTierItem
from ..options import GoalCharacters, MapProgression, RandomizeCharacterWeapons, StartingItemMode
from .goals import GoalSpec
from .rules import prepareGates, requestEarlyFog

def prepareEarly(world) -> None:
    if (
        world.options.goal_characters.value == GoalCharacters.option_specific
        and not world.options.goal_character_list.value
    ):
        raise OptionError("Pick at least one character for the character goal")
    world.goalItemTotal = 0
    world.goalCheckTotal = 0
    precollected: set[str] = set()
    startInventory = world.options.start_inventory.value

    if not any(name.startswith("Character - ") for name in startInventory):
        for name in startingCharacterNames(world):
            precollected.add(characterItem(name))
    if not any(name.startswith("Item - ") for name in startInventory):
        for name in startingItemNames(world):
            precollected.add(passiveItem(name))
    if world.options.map_progression == MapProgression.option_progressive_tiers:
        starting = progressiveTierItem(STARTING_MAP)
        if int(startInventory.get(starting, 0) or 0) < 1:
            precollected.add(starting)

    world.precollected = frozenset(precollected)
    for name in world.precollected:
        world.multiworld.push_precollected(world.create_item(name))
    grantForced(world)
    world.startingWeapons = shuffledStarters(world)
    world.weaponSlotStart, world.weaponSlotMax = slotBounds(world, 
        world.options.starting_weapon_slots, world.options.max_weapon_slots, "weapon"
    )
    world.tomeSlotStart, world.tomeSlotMax = slotBounds(world, 
        world.options.starting_tome_slots, world.options.max_tome_slots, "tome"
    )
    world.quests = assignQuestCharacters(world)
    world.promoteTomes = False
    prepareGates(world)
    requestEarlyFog(world)
    world.goalSpec = GoalSpec.fromWorld(world)

def assignQuestCharacters(world) -> list[dict]:
    assigned = []
    for quest in world.options.quests.value:
        quest = dict(quest)
        locations = quest.get("locations")
        if not locations:
            assigned.append(quest)
            continue
        pool = [entry["character"] for entry in locations]
        count = int(quest.get("character_count", len(pool)))
        if count > len(pool):
            raise OptionError(
                "Quest character count is higher than the number of characters in the pool"
            )
        if count < len(pool):
            chosen = set(world.random.sample(pool, count))
            kept = []
            for entry in locations:
                if entry["character"] in chosen:
                    kept.append(entry)
            quest["locations"] = kept
        else:
            quest["locations"] = list(locations)
        assigned.append(quest)
    return assigned

def startingCharacterNames(world) -> list[str]:
    pool = [str(name) for name in world.options.starting_characters.value]
    count = int(world.options.starting_character_count.value)
    if count > len(pool):
        raise OptionError(
            "Starting character count is higher than the number of checked characters"
        )
    return world.random.sample(pool, count)

def shuffledStarters(world) -> dict[str, str]:
    characters = list(STARTER_WEAPONS)
    vanilla = [STARTER_WEAPONS[name] for name in characters]
    if not world.options.randomize_character_weapons:
        return dict(zip(characters, vanilla))
    allWeapons = (
        world.options.randomize_character_weapons.value
        == RandomizeCharacterWeapons.option_all_weapons
    )
    for _ in range(32):
        if allWeapons:
            shuffled = world.random.sample(WEAPONS, len(characters))
        else:
            shuffled = vanilla[:]
            world.random.shuffle(shuffled)
        if all(
            weapon != STARTER_WEAPONS[character]
            for character, weapon in zip(characters, shuffled)
        ):
            return dict(zip(characters, shuffled))
    if allWeapons:
        for index, character in enumerate(characters):
            if shuffled[index] == STARTER_WEAPONS[character]:
                neighbor = (index + 1) % len(characters)
                shuffled[index], shuffled[neighbor] = shuffled[neighbor], shuffled[index]
        return dict(zip(characters, shuffled))
    shifted = vanilla[1:] + vanilla[:1]
    return dict(zip(characters, shifted))

def slotBounds(world, startOption, maxOption, label: str) -> tuple[int, int]:
    start = int(startOption.value)
    cap = int(maxOption.value)
    if cap < start:
        raise OptionError(
            f"Maximum {label} slots ({cap}) is lower than the starting amount ({start})"
        )
    return start, cap

def startingItemNames(world) -> list[str]:
    selected = [str(name) for name in world.options.starting_items.value]
    if world.options.starting_item_mode.value == StartingItemMode.option_all:
        count = int(world.options.starting_item_count.value)
        if count > len(selected):
            raise OptionError(
                "Starting item count is higher than the number of checked items"
            )
        return world.random.sample(selected, count)
    names = []
    for rarity, option in (
        ("common", world.options.starting_item_common),
        ("rare", world.options.starting_item_rare),
        ("epic", world.options.starting_item_epic),
        ("legendary", world.options.starting_item_legendary),
    ):
        count = int(option.value)
        pool = []
        for name in selected:
            if ITEM_RARITIES.get(name) == rarity:
                pool.append(name)
        if count > len(pool):
            raise OptionError(
                f"Starting {rarity} count is higher than the number of checked {rarity} items"
            )
        if count:
            names.extend(world.random.sample(pool, count))
    if not names:
        raise OptionError("Set a starting amount for at least one rarity")
    return names

def grantForced(world) -> None:
    world.forcedLeft = {}
    for name, count in world.options.forced_items.value.items():
        copies = int(count)
        if name not in item_table:
            raise OptionError(f"Unknown forced item {name!r}")
        extra = copies - 1 if name in world.precollected else copies
        for _ in range(extra):
            world.multiworld.push_precollected(world.create_item(name))
        if name not in world.precollected:
            world.forcedLeft[name] = copies