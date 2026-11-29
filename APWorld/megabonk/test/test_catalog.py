import unittest

from ..catalog.load import TOMES, PASSIVE_ITEMS, ENEMIES
from ..catalog.items import item_table


class TestCatalog(unittest.TestCase):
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