import unittest
from collections import Counter

from Fill import distribute_items_restrictive
from Options import OptionError
from test.general import setup_multiworld
from worlds.AutoWorld import call_all

from .. import MegabonkWorld
from ..catalog.items import REWARD_CHEST, REWARD_GOLD, rewardNames
from ..catalog.load import CHARACTERS, HATS, SKINS_MAP
from ..catalog.names import hatItem, skinItem


class TestCosmeticPool(unittest.TestCase):
    def generate(self, **options):
        mw = setup_multiworld(MegabonkWorld, seed=305, options=dict(
            chest_locations=16, shop_locations=0, quests=[]) | options)
        distribute_items_restrictive(mw)
        call_all(mw, "post_fill")
        call_all(mw, "finalize_multiworld")
        self.assertFalse(mw.get_unfilled_locations())
        self.assertTrue(mw.can_beat_game())
        return mw.worlds[1]

    def test_only_disabled_cosmetics_change_to_rewards(self):
        for roster, checks in ((CHARACTERS, 12), (CHARACTERS, 24), (CHARACTERS[:3], 90)):
            options = dict(enabled_characters=roster, chest_locations=checks)
            slot = self.generate(**options).fill_slot_data()
            self.assertEqual(slot["skins_in_pool"], 1)
            self.assertEqual(slot["hats_in_pool"], 1)
            for skins, hats in ((False, True), (True, False), (False, False)):
                with self.subTest(characters=len(roster), checks=checks, skins=skins, hats=hats):
                    world = self.generate(**options, skins_in_pool=skins, hats_in_pool=hats)
                    result = world.fill_slot_data()
                    self.assertEqual(result["skins_in_pool"], int(skins))
                    self.assertEqual(result["hats_in_pool"], int(hats))
                    counts = Counter(result["unlock_item_counts"])
                    removed = tuple(prefix for prefix, on in (("Skin - ", skins), ("Hat - ", hats)) if not on)
                    expected = Counter(slot["unlock_item_counts"])
                    replaced = sum(expected.pop(name) for name in list(expected) if name.startswith(removed))
                    rewards = [counts.pop(name, 0) for name in rewardNames]
                    self.assertGreater(replaced, 0)
                    self.assertEqual(sum(rewards), replaced)
                    self.assertLessEqual(max(rewards) - min(rewards), 1)
                    self.assertEqual(counts, expected)
                    self.assertEqual(result["goal_check_total"], slot["goal_check_total"])
                    self.assertEqual(result["goal_item_total"], slot["goal_item_total"])
                    for _ in range(100):
                        self.assertFalse(world.get_filler_item_name().startswith(removed))

    def test_extra_rewards_set_proportions_and_keep_their_own_copies(self):
        options = dict(reward_chest=2, reward_gold=3, run_start_items=True, run_start_rare=2)
        original = self.generate(**options).fill_slot_data()["unlock_item_counts"]
        world = self.generate(**options, skins_in_pool=False, hats_in_pool=False)
        counts = world.fill_slot_data()["unlock_item_counts"]
        replaced = sum(count for name, count in original.items() if name.startswith(("Skin - ", "Hat - ")))
        self.assertGreater(replaced, 5)
        self.assertEqual(counts[REWARD_GOLD], 3 + round(replaced * 3 / 5))
        self.assertEqual(counts[REWARD_CHEST], 2 + round(replaced * 2 / 5))
        self.assertEqual(set(counts).intersection(rewardNames), {REWARD_GOLD, REWARD_CHEST})
        self.assertEqual(counts["Starting Item - Rare"], original["Starting Item - Rare"])
        self.assertEqual({world.get_filler_item_name() for _ in range(100)}, {REWARD_GOLD, REWARD_CHEST})

    def test_no_replacements_when_all_skins_were_trimmed(self):
        options = dict(enabled_characters=CHARACTERS[:3], chest_locations=70, reward_chest=2, reward_gold=3)
        counts = self.generate(**options).fill_slot_data()["unlock_item_counts"]
        self.assertFalse(any(name.startswith("Skin - ") for name in counts))
        without = self.generate(**options, skins_in_pool=False).fill_slot_data()["unlock_item_counts"]
        self.assertEqual(without, counts)

    def test_zero_chest_weight_excludes_chests_and_matches_the_seed(self):
        options = dict(skins_in_pool=False, hats_in_pool=False, reward_gold=3,
                       reward_silver=2, reward_shrine=1, reward_moai=1)
        first = self.generate(**options).fill_slot_data()["unlock_item_counts"]
        second = self.generate(**options).fill_slot_data()["unlock_item_counts"]
        self.assertEqual(first, second)
        self.assertNotIn(REWARD_CHEST, first)
        for reward in ("gold", "silver", "shrine", "moai"):
            self.assertGreater(first[f"Filler - {reward.title()}"], options[f"reward_{reward}"])

    def test_disabled_cosmetics_cannot_be_granted_at_start(self):
        for option, name in (("skins_in_pool", skinItem(SKINS_MAP["Fox"][1])), ("hats_in_pool", hatItem(HATS[0]))):
            for key in ("forced_items", "start_inventory"):
                with self.subTest(key=key, option=option), self.assertRaisesRegex(OptionError, option):
                    setup_multiworld(MegabonkWorld, seed=305, options={option: False, key: {name: 1}})
