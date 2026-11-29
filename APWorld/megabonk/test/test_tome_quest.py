import unittest

from ..catalog.load import TOMES
from ..catalog.quests import normalizeQuests


class TestTomeQuest(unittest.TestCase):
    def test_targets_are_canonical_and_locations_are_stable(self):
        base = dict(scope="global", kind="tome_level", level=5, tiers=["Forest 1"])
        quest = normalizeQuests([dict(base, tomes=["Luck", "Damage"])])[0]
        reordered = normalizeQuests([dict(base, tomes=["Damage", "Luck"])])[0]
        self.assertEqual(quest["tomes"], ["Damage", "Luck"])
        self.assertEqual(quest["location_id"], reordered["location_id"])
        self.assertIn("Damage or Luck tome", quest["location_name"])
        any_quest = normalizeQuests([dict(base, tome="any")])[0]
        all_quest = normalizeQuests([dict(base, tomes=TOMES)])[0]
        self.assertEqual(any_quest["location_id"], all_quest["location_id"])

    def test_rejects_invalid_tome_and_level(self):
        base = dict(scope="global", kind="tome_level", tome="Damage", level=1)
        for changes in (dict(tome="missing"), dict(level=0), dict(level=100), dict(tomes=[])):
            with self.subTest(changes=changes), self.assertRaises(ValueError):
                normalizeQuests([dict(base, **changes)])