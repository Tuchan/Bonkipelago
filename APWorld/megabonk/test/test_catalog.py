import unittest

from BaseClasses import ItemClassification, PlandoOptions
from Fill import distribute_items_restrictive
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.load import TOMES, PASSIVE_ITEMS, ENEMIES
from ..catalog.items import TUMBLEWEED_UNLOCK, item_table
from ..options import ForcedItems


class TestCatalog(unittest.TestCase):
    def test_tumbleweed_unlock_defaults_on_and_can_be_disabled(self):
        tumbleweed_id = item_table[TUMBLEWEED_UNLOCK]["id"]
        self.assertEqual(sum(item["id"] == tumbleweed_id for item in item_table.values()), 1)
        for enabled in (True, False):
            with self.subTest(enabled=enabled):
                options = {"quests": [], "chest_locations": 16}
                if not enabled:
                    options["tumbleweed_unlock"] = "false"
                multiworld = setup_multiworld(MegabonkWorld, seed=305, options=options)
                distribute_items_restrictive(multiworld)
                slot = multiworld.worlds[1].fill_slot_data()
                self.assertEqual(slot["tumbleweed_unlock"], int(enabled))
                self.assertEqual(slot["unlock_item_counts"].get(TUMBLEWEED_UNLOCK, 0), int(enabled))
                self.assertEqual(TUMBLEWEED_UNLOCK in slot["map_progress_items"], enabled)

    def test_unlock_item_counts_include_starting_and_placed_copies(self):
        multiworld = setup_multiworld(MegabonkWorld, seed=305, options={
            "quests": [],
            "chest_locations": 16,
            "shrine_randomization": "charge_and_stats",
            "microwave": "tiers",
            "powerups": {"health": True, "magnet": False},
            "run_start_items": True,
            "run_start_rare": 2,
            "reward_chest": 2,
            "reward_moai": 3,
            "reward_shrine": 1,
        })
        distribute_items_restrictive(multiworld)
        counts = multiworld.worlds[1].fill_slot_data()["unlock_item_counts"]
        self.assertEqual(counts["Progressive Tier - Forest"], 3)
        self.assertEqual(counts["Starting Item - Rare"], 3)
        self.assertEqual(counts["Filler - Chest"], 2)
        self.assertEqual(counts["Filler - Moai"], 3)
        self.assertEqual(counts["Filler - Shrine"], 1)
        self.assertEqual(counts["Powerup - Health"], 1)
        self.assertEqual(counts["Shrine Upgrade - Max HP"], 1)
        self.assertEqual(counts["Microwave - Common"], 1)
        self.assertNotIn("Unlock - Microwaves", counts)
        self.assertEqual(counts["Starting Item - Epic"], 1)
        self.assertNotIn("Powerup - Magnet", counts)

    def test_run_start_item_timing_is_sent_to_the_mod(self):
        for overrides, expected in (({}, 0), ({"run_start_item_timing": "once_per_run"}, 1)):
            with self.subTest(expected=expected):
                options = {"quests": [], "chest_locations": 16, **overrides}
                multiworld = setup_multiworld(MegabonkWorld, seed=305, options=options)
                distribute_items_restrictive(multiworld)
                slot = multiworld.worlds[1].fill_slot_data()
                self.assertEqual(slot["run_start_item_timing"], expected)

    def test_renamed_starting_items_keep_their_ids_and_classification(self):
        for offset, rarity in enumerate(("Common", "Rare", "Epic", "Legendary")):
            self.assertEqual(item_table[f"Starting Item - {rarity}"], {
                "id": 73648391 + offset, "classification": ItemClassification.useful,
            })
        for name, item_id in (("Shop - Weapon Slot", 73648397), ("Shop - Tome Slot", 73648398)):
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