from test.bases import WorldTestBase

from ..catalog.items import MICROWAVE_TIER_NAMES
from ..catalog.load import MICROWAVE_TIERS
from ..catalog.quests import normalizeQuests


class TestMicrowaveQuests(WorldTestBase):
    game = "Megabonk"
    options = {
        "accessibility": "full",
        "microwave": "tiers",
        "quests": normalizeQuests([
            {"scope": "global", "kind": "blow_microwave", "count": 1, "rarities": [rarity]}
            for rarity in MICROWAVE_TIERS
        ]),
    }

    def test_rarity_unlocks_matching_quest(self):
        self.collect_all_but(MICROWAVE_TIER_NAMES)
        for rarity, item_name in zip(MICROWAVE_TIERS, MICROWAVE_TIER_NAMES):
            location = f"Quest - Blow Up 1 {rarity} Microwave - Global"
            with self.subTest(rarity=rarity):
                self.assertFalse(self.can_reach_location(location))
                item = self.get_item_by_name(item_name)
                self.collect(item)
                self.assertTrue(self.can_reach_location(location))
                self.remove(item)
                self.assertFalse(self.can_reach_location(location))