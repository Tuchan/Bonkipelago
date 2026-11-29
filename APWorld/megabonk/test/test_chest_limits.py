import unittest
from ..catalog.ids import (
    BASE_ID,
    CHESTS_PER_CHARACTER_LIMIT,
    CHEST_LOCATION_LIMIT,
    SHOP_LOCATION_LIMIT,
    characterChestIndex,
    chestLocationId,
    shopLocationId,
    storedQuestId,
)
from ..catalog.load import CHARACTERS
from ..catalog.locations import quest_location_table, shop_location_table, static_location_table
from ..options import ChestLocations


class TestChestLimits(unittest.TestCase):
    def test_limit_and_compact_ids(self):
        self.assertEqual(CHESTS_PER_CHARACTER_LIMIT, 100)
        self.assertEqual(CHEST_LOCATION_LIMIT, 100 * len(CHARACTERS))
        self.assertEqual(len(static_location_table), CHEST_LOCATION_LIMIT)
        self.assertEqual(characterChestIndex(len(CHARACTERS) - 1, 100), CHEST_LOCATION_LIMIT - 1)
        self.assertEqual(ChestLocations.from_any(100).value, 100)
        with self.assertRaises(Exception):
            ChestLocations.from_any(101)
        chests = set(static_location_table.values())
        self.assertEqual(len(chests), CHEST_LOCATION_LIMIT)
        self.assertFalse(chests & set(quest_location_table.values()))
        self.assertFalse(chests & set(shop_location_table.values()))
        self.assertEqual(chestLocationId(0), BASE_ID)
        self.assertEqual(chestLocationId(CHEST_LOCATION_LIMIT - 1) + 1, storedQuestId(0))
        self.assertEqual(shopLocationId(0), storedQuestId(len(quest_location_table)))
        self.assertEqual(len(shop_location_table), SHOP_LOCATION_LIMIT)
        self.assertEqual(shopLocationId(SHOP_LOCATION_LIMIT - 1) + 1,
                         shopLocationId(0) + SHOP_LOCATION_LIMIT)