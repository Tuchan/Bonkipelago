import unittest

from BaseClasses import ItemClassification, PlandoOptions
from .. import MegabonkWorld
from ..catalog.load import TOMES, PASSIVE_ITEMS, ENEMIES
from ..catalog.items import item_table
from ..options import ForcedItems


class TestCatalog(unittest.TestCase):
    def test_renamed_starting_items_keep_their_ids_and_classification(self):
        for offset, rarity in enumerate(("Common", "Rare", "Epic", "Legendary")):
            self.assertEqual(item_table[f"Starting Item - {rarity}"], {
                "id": 73648392 + offset, "classification": ItemClassification.useful,
            })
        for name, item_id in (("Shop - Weapon Slot", 73648398), ("Shop - Tome Slot", 73648399)):
            self.assertEqual(item_table[name], {"id": item_id, "classification": ItemClassification.progression})
        self.assertNotIn("Shop - Weapon Slots", item_table)
        self.assertNotIn("Shop - Tome Slots", item_table)
        self.assertFalse(any(name.startswith("Starting Slot - ") for name in item_table))

    def test_forced_items_accept_previous_names(self):
        forced = ForcedItems({"Starting Slot - Weapon": 1, "Shop - Weapon Slot": 2, "Starting Slot - Rare": 1})
        forced.verify(MegabonkWorld, "Test player", PlandoOptions.none)
        self.assertEqual(forced.value, {"Shop - Weapon Slot": 3, "Starting Item - Rare": 1})

    def test_only_obtainable_tomes_are_items(self):
        expected = {
            'Agility', 'Size', 'Silver', 'Shield', 'Regeneration', 'ProjectileSpeed',
            'Precision', 'Knockback', 'Health', 'Armor', 'Attraction', 'Blood',
            'Quantity', 'Thorns', 'Cooldown', 'Damage', 'Golden', 'Evasion',
            'Duration', 'Luck', 'Xp', 'Cursed', 'Chaos',
        }
        self.assertEqual(set(TOMES), expected)
        self.assertEqual(len(TOMES), 23)
        self.assertEqual(sum(name.startswith('Tome - ') for name in item_table), 23)
        for name in ('Bounce', 'Balance', 'Gamba', 'Hoarder'):
            self.assertNotIn(f'Tome - {name}', item_table)
        self.assertFalse(any(name.startswith('Reserved Tome ID - ') for name in item_table))

    def test_unobtainable_passives_and_test_enemies_are_excluded(self):
        for internal, label in (
            ('WeebHeadset', 'Weeb Headset'),
            ('GoldenRing', 'Golden Ring'),
            ('CageKey', 'Golden key'),
            ('CryptKey', 'Crypt key'),
        ):
            self.assertNotIn(internal, PASSIVE_ITEMS)
            self.assertNotIn(f'Item - {label}', item_table)
        self.assertIn('ForbiddenJuice', PASSIVE_ITEMS)
        self.assertIn('Item - Forbidden Juice', item_table)
        self.assertIn('Unlock - Crypt', item_table)
        self.assertIn('IdleJuice', PASSIVE_ITEMS)
        self.assertIn('Item - Idle Juice', item_table)
        self.assertNotIn('Test', ENEMIES)
        self.assertNotIn('Test2', ENEMIES)