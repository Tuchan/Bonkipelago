import json
import pkgutil

from BaseClasses import Region
from Options import OptionError

from ..catalog.ids import characterChestIndex, chestLocationId, chestLocationName
from ..catalog.load import CHARACTERS, MAP_TIERS, QUEST_TIERS, STARTING_MAP
from ..catalog.locations import shop_location_table
from ..catalog.names import characterItem, mapItem, progressiveTierItem
from ..options import MapGate, MapProgression

ENEMY_TIERS = json.loads(pkgutil.get_data(__package__.rsplit(".", 1)[0], "data/enemy_tiers.json"))

def createRegions(world, location_class) -> None:
    menu = Region("Menu", world.player, world.multiworld)
    player = world.player
    regions = [menu]
    chest_count = int(world.options.chest_locations)
    for character_index, character in enumerate(CHARACTERS):
        if character not in world.characters:
            continue
        if not chest_count:
            break
        chests = Region(f"Chests - {character}", player, world.multiworld)
        chests.add_locations(characterChests(character_index, character, chest_count), location_class)
        item = characterItem(character)
        menu.connect(
            chests,
            f"Chests - {character}",
            lambda state, item=item, player=player: state.has(item, player),
        )
        regions.append(chests)
    tier_regions = connectTiers(world, menu)
    regions.extend(tier_regions.values())
    quests = getattr(world, "quests", None)
    if quests is None:
        quests = world.options.quests.value
    if quests:
        placeQuests(world, menu, tier_regions, regions, quests, location_class)
    count = int(world.options.shop_locations)
    names = []
    if count:
        created = countedLocations(shop_location_table, count)
        names.extend(created)
        menu.add_locations(created, location_class)
    world.shopLocationNames = names
    world.multiworld.regions += regions

def questLocations(quest) -> dict[str, int]:
    locations = quest.get("locations")
    if locations:
        return {
            entry["location_name"]: entry["location_id"]
            for entry in locations
        }
    return {quest["location_name"]: quest["location_id"]}

def countedLocations(table: dict[str, int], count: int) -> dict[str, int]:
    created = {}
    for index, (name, location_id) in enumerate(table.items()):
        if index >= count:
            break
        created[name] = location_id
    return created

def characterChests(character_index: int, character: str, count: int) -> dict[str, int]:
    return {
        chestLocationName(character, number): chestLocationId(characterChestIndex(character_index, number))
        for number in range(1, count + 1)
    }

def questLabel(quest) -> str:
    return quest.get("location_name") or quest.get("description") or quest.get("id", "quest")

def questTarget(quest):
    kind = quest.get("kind") or "kill"
    if kind == "character_level":
        return "menu", ()
    listed = list(quest.get("tiers") or QUEST_TIERS)
    if kind == "complete_tier" and quest.get("rule") == "every":
        if len(listed) == 1:
            return "one", listed
        return "every", listed
    if kind in ("kill", "weapon_kill") and quest.get("enemy", "any") != "any":
        enemies = quest.get("enemies") or [quest.get("enemy") or ""]
        homes = set()
        for enemy in enemies:
            found = ENEMY_TIERS.get(enemy)
            if found is None:
                raise OptionError(
                    f"{questLabel(quest)} needs {enemy}, and that encounter's spawn rules are not verified. "
                    "Remove this quest, or confirm where it spawns before using it."
                )
            homes.update(found)
        listed = [tier for tier in listed if tier in homes]
        if not listed:
            raise OptionError(f"{questLabel(quest)} does not spawn on the listed tiers")

    return "one", listed

def itemTierRule(world, map_name: str, index: int):
    player = world.player
    if world.options.map_progression == MapProgression.option_map_unlocks:
        if map_name == STARTING_MAP:
            return None
        item = mapItem(map_name)
        return lambda state, item=item, player=player: state.has(item, player)
    need = index + 1
    if need <= 0:
        return None
    item = progressiveTierItem(map_name)
    return lambda state, item=item, need=need, player=player: state.has(item, player, need)

def tierRule(world, map_name: str, index: int):
    item_rule = itemTierRule(world, map_name, index)
    gate = int(world.options.map_gate)
    if map_name == STARTING_MAP:
        return item_rule
    player = world.player
    prefix = "map_desert_" if map_name == "Desert" else "map_graveyard_"
    items = gate in (MapGate.option_items, MapGate.option_items_progress, MapGate.option_items_characters, MapGate.option_all)
    progress = gate in (MapGate.option_progress, MapGate.option_items_progress, MapGate.option_progress_characters, MapGate.option_all)
    characters = gate in (MapGate.option_characters, MapGate.option_items_characters, MapGate.option_progress_characters, MapGate.option_all)
    def rule(state):
        if items and item_rule is not None and not item_rule(state):
            return False
        if characters and sum(state.has(name, player) for name in world.characterItems) < int(getattr(world.options, prefix + "characters")):
            return False
        names = world.mapProgressItems
        return not progress or not names or sum(state.has(name, player) for name in names) * 100 >= int(getattr(world.options, prefix + "progress")) * len(names)
    return rule

def connectTiers(world, menu) -> dict[str, Region]:
    player = world.player
    created = {}
    for map_name, tiers in MAP_TIERS.items():
        parent = menu
        for index, tier in enumerate(tiers):
            region = Region(tier, player, world.multiworld)
            parent.connect(region, tier, tierRule(world, map_name, index))
            created[tier] = region
            parent = region
    return created

def anyRegion(world, tier_regions, regions, tiers) -> Region:
    if len(tiers) == 1:
        return tier_regions[tiers[0]]
    name = " or ".join(tiers)
    found = next((region for region in regions if region.name == name), None)
    if found is not None:
        return found
    player = world.player
    region = Region(name, player, world.multiworld)
    for tier in tiers:
        tier_regions[tier].connect(region, f"{tier} -> {name}")
    regions.append(region)
    return region

def placeQuests(world, menu, tier_regions, regions, quests, location_class) -> None:
    player = world.player
    for quest in quests:
        kind, tiers = questTarget(quest)
        created = questLocations(quest)
        if kind == "every":
            menu.add_locations(created, location_class)
            names = tuple(tiers)
            rule = lambda state, names=names, player=player: all(
                state.can_reach(name, "Region", player) for name in names
            )
            for location in menu.locations[-len(created):]:
                location.access_rule = rule
            continue
        home = menu if kind == "menu" else anyRegion(world, tier_regions, regions, tiers)
        home.add_locations(created, location_class)