import unittest
from collections import Counter

from .generation_cases import generate_case
from ..catalog.items import item_name_to_id


class TestFillerRewards(unittest.TestCase):
    def test_selected_reward_counts_and_currency_settings(self):
        options = {
            'reward_chest': 2, 'reward_moai': 0, 'reward_shrine': 1,
            'reward_gold': 3, 'reward_silver': 4,
            'reward_gold_amount': 250, 'reward_gold_variance': 30,
            'reward_silver_amount': 75, 'reward_silver_variance': 10,
            'reward_gold_mode': 'chest_price', 'reward_gold_percent': 50,
            'reward_silver_mode': 'fixed', 'reward_silver_percent': 125,
        }
        mw = generate_case(1, overrides=options)
        world = mw.worlds[1]
        counts = Counter(item.name for item in mw.itempool if item.player == 1)
        for name, count in (('Chest', 2), ('Moai', 0), ('Shrine', 1), ('Gold', 3), ('Silver', 4)):
            self.assertEqual(counts[f'Filler - {name}'], count)
        slot = world.fill_slot_data()
        self.assertEqual(slot["logic_version"], 4)
        for key in ('reward_gold_amount', 'reward_gold_variance', 'reward_silver_amount', 'reward_silver_variance', 'reward_gold_percent', 'reward_silver_percent'):
            self.assertEqual(slot[key], options[key])
        self.assertEqual(slot["reward_gold_mode"], 1)
        self.assertEqual(slot["reward_silver_mode"], 0)

    def test_seed_without_currency_still_requires_current_logic_version(self):
        mw = generate_case(1)
        self.assertEqual(mw.worlds[1].fill_slot_data()["logic_version"], 4)

    def test_filler_reward_ids_are_grouped_and_unique(self):
        names = ("Chest", "Moai", "Shrine", "Gold", "Silver")
        reward_ids = [item_name_to_id[f"Filler - {name}"] for name in names]
        self.assertEqual(reward_ids, list(range(reward_ids[0], reward_ids[0] + len(names))))
        self.assertEqual(len(item_name_to_id), len(set(item_name_to_id.values())))
