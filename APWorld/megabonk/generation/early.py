from Options import OptionError

from ..catalog.items import filler_item_names, item_table
from ..catalog.load import CHARACTERS, HATS, ITEM_RARITIES, SKINS_MAP, STARTING_MAP, STARTER_WEAPONS, WEAPONS
from ..catalog.names import characterItem, hatItem, passiveItem, progressiveTierItem, skinItem
from ..options import GoalCharacters, GoalLevelMode, GoalWinMode, MapGate, MapProgression, RandomizeCharacterWeapons, StartingItemMode
from .goals import GoalSpec
from .rules import prepareGates, requestEarlyItem

def prepareCharacters(world) -> None:
    options = world.options
    selected = set(options.enabled_characters.value)
    if not selected or not selected.issubset(CHARACTERS):
        raise OptionError("Select at least one valid character in enabled_characters")
    world.characters = [name for name in CHARACTERS if name in selected]
    world.characterItems = [characterItem(name) for name in world.characters]
    options.enabled_characters.value = world.characters
    options.starting_characters.value = [name for name in options.starting_characters.value if name in selected]
    disabled = set(CHARACTERS) - selected
    world.disabledItems = {characterItem(name) for name in disabled}
    world.disabledItems.update(skinItem(skin) for name in disabled for skin in SKINS_MAP.get(name, [])[1:])
    world.cosmeticNames = tuple(name for name in filler_item_names if name not in world.disabledItems)
    excluded = {}
    if not options.skins_in_pool:
        excluded.update({
            skinItem(skin): "skins_in_pool" for name in world.characters for skin in SKINS_MAP[name][1:]
        })
    if not options.hats_in_pool:
        excluded.update({hatItem(hat): "hats_in_pool" for hat in HATS})
    world.replacedCosmetics = frozenset(excluded)
    for option in (options.forced_items, options.start_inventory):
        for name, count in option.value.items():
            if count > 0 and name in world.disabledItems:
                raise OptionError(f"{name} belongs to a disabled character in {option.display_name}")
            if count > 0 and name in excluded:
                raise OptionError(f"Remove {name} from {option.display_name} or enable {excluded[name]}")
    if options.goal_characters.value == GoalCharacters.option_specific:
        for name in options.goal_character_list.value:
            if name not in selected:
                raise OptionError(f"Character goal requires disabled character {name}")
    for active, goals in (
        (options.goal_win_mode.value == GoalWinMode.option_per_character, options.goal_wins),
        (options.goal_level_mode.value == GoalLevelMode.option_per_character, options.goal_levels),
    ):
        if active:
            for name, count in goals.value.items():
                if count > 0 and name not in selected:
                    raise OptionError(f"{goals.display_name} requires disabled character {name}")
    if int(options.map_gate) in (MapGate.option_characters, MapGate.option_items_characters,
                                 MapGate.option_progress_characters, MapGate.option_all):
        for gate in (options.map_desert_characters, options.map_graveyard_characters):
            if int(gate) > len(selected):
                raise OptionError(f"{gate.display_name} requires {int(gate)} characters, but only {len(selected)} are enabled")

def prepareEarly(world) -> None:
    prepareCharacters(world)
    world.goalSpec = GoalSpec.fromWorld(world)
    world.goalItemTotal = 0
    world.goalCheckTotal = 0
    precollected: set[str] = set()
    startInventory = world.options.start_inventory.value

    if not any(startInventory.get(name, 0) > 0 for name in world.characterItems):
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
    world.startingWeapons = {name: weapon for name, weapon in shuffledStarters(world).items()
                             if name in world.characters}
    world.weaponSlotStart, world.weaponSlotMax = slotBounds(world, 
        world.options.starting_weapon_slots, world.options.max_weapon_slots, "weapon"
    )
    world.tomeSlotStart, world.tomeSlotMax = slotBounds(world, 
        world.options.starting_tome_slots, world.options.max_tome_slots, "tome"
    )
    world.quests = assignQuestCharacters(world)
    world.promoteTomes = False
    prepareGates(world)
    requestEarlyItem(world)

def assignQuestCharacters(world) -> list[dict]:
    assigned = []
    for quest in world.options.quests.value:
        quest = dict(quest)
        locations = quest.get("locations")
        if not locations:
            assigned.append(quest)
            continue
        enabled = [entry for entry in locations if entry["character"] in world.characters]
        pool = [entry["character"] for entry in enabled]
        if not pool:
            raise OptionError(f"Quest {quest['id']} has no enabled characters")
        count = int(quest.get("character_count", len(locations)))
        if count == len(locations):
            count = len(pool)
        quest["characters"] = pool
        quest["character_count"] = count
        if count > len(pool):
            raise OptionError(
                "Quest character count is higher than the number of characters in the pool"
            )
        if count < len(pool):
            chosen = set(world.random.sample(pool, count))
            enabled = [entry for entry in enabled if entry["character"] in chosen]
        quest["locations"] = enabled
        assigned.append(quest)
    return assigned

def startingCharacterNames(world) -> list[str]:
    pool = [str(name) for name in world.options.starting_characters.value]
    count = int(world.options.starting_character_count.value)
    if count > len(pool):
        raise OptionError(
            "Starting character count is higher than the number of enabled starting characters"
        )
    targets = world.goalSpec.preferredLateCharacters(world.characters)
    if targets:
        others = [name for name in pool if name not in targets]
        if len(others) < count:
            return others + world.random.sample([name for name in pool if name in targets], count - len(others))
        pool = others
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