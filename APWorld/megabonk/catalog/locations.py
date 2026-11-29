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