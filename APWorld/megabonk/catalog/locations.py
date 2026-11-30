from .ids import (
    CHESTS_PER_CHARACTER_LIMIT,
    SHOP_LOCATION_LIMIT,
    characterChestIndex,
    chestLocationId,
    chestLocationName,
    shopLocationId,
    staticQuestIndex,
    storedQuestId,
)
from .load import CHARACTERS
from .quests import QUEST_LOCATION_NAMES

static_location_table: dict[str, int] = {
    chestLocationName(character, number): chestLocationId(characterChestIndex(character_index, number))
    for character_index, character in enumerate(CHARACTERS)
    for number in range(1, CHESTS_PER_CHARACTER_LIMIT + 1)
}

quest_location_table: dict[str, int] = {
    name: storedQuestId(staticQuestIndex(name)) for name in QUEST_LOCATION_NAMES
}

shop_location_table: dict[str, int] = {
    f"Shop {index + 1}": shopLocationId(index) for index in range(SHOP_LOCATION_LIMIT)
}

location_name_to_id: dict[str, int] = {
    **static_location_table,
    **quest_location_table,
    **shop_location_table,
}

def publishLocations(world, multidata) -> None:
    import copy
    from worlds.AutoWorld import data_package_checksum

    package = multidata["datapackage"][world.game]
    names = package["location_name_to_id"]
    owned = {}
    pending = {}
    for name, location_id in names.items():
        owned.setdefault(location_id, name)
    for location in world.multiworld.get_locations(world.player):
        location_id = location.address
        if not isinstance(location_id, int):
            continue
        current = pending.get(location.name, names.get(location.name))
        if current == location_id:
            continue
        if current is not None:
            raise ValueError(f"{location.name} is already location {current}, not {location_id}")
        owner = owned.get(location_id)
        if owner is not None and owner != location.name:
            raise ValueError(f"location {location_id} is already {owner}, not {location.name}")
        pending[location.name] = location_id
        owned[location_id] = location.name
    if not pending:
        return
    if names is type(world).location_name_to_id:
        package = copy.deepcopy(package)
        names = package["location_name_to_id"]
    for name, location_id in sorted(pending.items()):
        names[name] = location_id
    body = {key: package[key] for key in sorted(package) if key != "checksum"}
    body["checksum"] = data_package_checksum(body)
    multidata["datapackage"][world.game] = body