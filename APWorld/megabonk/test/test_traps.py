import unittest

from BaseClasses import ItemClassification, PlandoOptions

from .generation_cases import generate_case
from .. import MegabonkWorld
from ..options import Traps


class TestTraps(unittest.TestCase):
    def test_chest_price_increase_needs_only_a_pool_count(self):
        traps_option = Traps.from_any({"chest_price_increase": {"count": 3}})
        traps_option.verify(MegabonkWorld, "Test player", PlandoOptions.none)
        multiworld = generate_case(1, overrides={
            "traps_enabled": True,
            "traps": traps_option.value,
        })
        traps = [item for item in multiworld.itempool if item.name == "Trap - Chest Price Increase"]
        self.assertEqual(len(traps), 3)
        self.assertTrue(all(item.classification == ItemClassification.trap for item in traps))
        slot = multiworld.worlds[1].fill_slot_data()
        self.assertEqual(slot["traps"], {"chest_price_increase": {"count": 3, "enabled": True}})
        self.assertEqual(slot["logic_version"], 4)
