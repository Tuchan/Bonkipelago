import unittest
from collections import Counter

from Fill import distribute_items_restrictive
from Options import OptionError
from test.general import setup_multiworld
from worlds.AutoWorld import call_all

from .. import MegabonkWorld
from ..catalog.items import REWARD_CHEST
from ..catalog.load import CHARACTERS, SKINS_MAP
from ..catalog.names import skinItem


class TestSkinPool(unittest.TestCase):
    def test_only_skin_slots_change_to_free_chests(self):
        for roster, checks in ((CHARACTERS, 12), (CHARACTERS, 24), (CHARACTERS[:3], 90)):
            with self.subTest(characters=len(roster), checks=checks):
                options = dict(enabled_characters=roster, chest_locations=checks, shop_locations=0,
                               quests=[], reward_chest=2, reward_gold=3)
                mw = setup_multiworld(MegabonkWorld, seed=305, options=options)
                distribute_items_restrictive(mw)
                slot = mw.worlds[1].fill_slot_data()
                self.assertEqual(slot["skins_in_pool"], 1)
                expected = Counter()
                for name, count in slot["unlock_item_counts"].items():
                    expected[REWARD_CHEST if name.startswith("Skin - ") else name] += count
                self.assertGreater(expected[REWARD_CHEST], 2)

                mw = setup_multiworld(MegabonkWorld, seed=305, options=options | dict(skins_in_pool=False))
                distribute_items_restrictive(mw)
                call_all(mw, "post_fill")
                call_all(mw, "finalize_multiworld")
                world = mw.worlds[1]
                without = world.fill_slot_data()
                self.assertEqual(without["skins_in_pool"], 0)
                self.assertEqual(without["unlock_item_counts"], expected)
                self.assertEqual(without["goal_check_total"], slot["goal_check_total"])
                self.assertEqual(without["goal_item_total"], slot["goal_item_total"])
                self.assertFalse(any(name.startswith("Skin - ") for name in world.fillerNames))
                self.assertFalse(mw.get_unfilled_locations())
                self.assertTrue(mw.can_beat_game())

    def test_no_skin_slots_needed(self):
        mw = setup_multiworld(MegabonkWorld, seed=305, options=dict(
            enabled_characters=CHARACTERS[:3], chest_locations=70, shop_locations=0,
            quests=[], reward_chest=2, reward_gold=3))
        distribute_items_restrictive(mw)
        counts = mw.worlds[1].fill_slot_data()["unlock_item_counts"]
        self.assertFalse(any(name.startswith("Skin - ") for name in counts))

    def test_disabled_skins_cannot_be_granted_at_start(self):
        for key in ("forced_items", "start_inventory"):
            with self.subTest(key=key), self.assertRaisesRegex(OptionError, "skins_in_pool"):
                setup_multiworld(MegabonkWorld, seed=305, options={
                    "skins_in_pool": False, key: {skinItem(SKINS_MAP["Fox"][1]): 1},
                })
