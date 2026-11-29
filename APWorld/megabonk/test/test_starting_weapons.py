import random
import unittest
from types import SimpleNamespace
from unittest.mock import Mock

from test.general import setup_multiworld

from .. import MegabonkWorld
from ..catalog.load import STARTER_WEAPONS, WEAPONS
from ..catalog.quests import normalizeQuests
from ..generation.early import shuffledStarters
from ..options import RandomizeCharacterWeapons


class TestStartingWeapons(unittest.TestCase):
    def starters(self, mode, seed=0, rng=None):
        world = SimpleNamespace(
            options=SimpleNamespace(
                randomize_character_weapons=RandomizeCharacterWeapons.from_any(mode)),
            random=rng if rng is not None else random.Random(seed),
        )
        return shuffledStarters(world)

    def assert_randomized(self, starters):
        self.assertEqual(set(starters), set(STARTER_WEAPONS))
        self.assertEqual(len(set(starters.values())), len(STARTER_WEAPONS))
        self.assertTrue(set(starters.values()) <= set(WEAPONS))
        for character, weapon in starters.items():
            self.assertNotEqual(weapon, STARTER_WEAPONS[character])

    def test_off_preserves_vanilla(self):
        self.assertEqual(self.starters("off"), STARTER_WEAPONS)

    def test_default_and_legacy_values(self):
        self.assertEqual(RandomizeCharacterWeapons.default, RandomizeCharacterWeapons.option_vanilla)
        for value in (True, 1, "1", "true", "on", "yes", "enabled", "vanilla"):
            with self.subTest(value=value):
                self.assertEqual(self.starters(value), self.starters("vanilla"))
        for value in (False, 0, "0", "false", "off", "no", "disabled", "none", "null"):
            with self.subTest(value=value):
                self.assertEqual(self.starters(value), STARTER_WEAPONS)

    def test_vanilla_shuffles_only_original_starters(self):
        for seed in range(100):
            with self.subTest(seed=seed):
                starters = self.starters("vanilla", seed)
                self.assert_randomized(starters)
                self.assertCountEqual(starters.values(), STARTER_WEAPONS.values())

    def test_all_weapons_can_assign_every_weapon_and_omit_every_weapon(self):
        assigned = set()
        omitted = set()
        for seed in range(100):
            with self.subTest(seed=seed):
                starters = self.starters("all_weapons", seed)
                self.assert_randomized(starters)
                assigned.update(starters.values())
                omitted.update(set(WEAPONS) - set(starters.values()))
        self.assertEqual(assigned, set(WEAPONS))
        self.assertEqual(omitted, set(WEAPONS))

    def test_randomized_modes_are_reproducible(self):
        for mode in ("vanilla", "all_weapons"):
            self.assertEqual(self.starters(mode, 42), self.starters(mode, 42))
            self.assertNotEqual(self.starters(mode, 42), self.starters(mode, 43))

    def test_retry_fallbacks_preserve_pool_and_remove_originals(self):
        vanilla = list(STARTER_WEAPONS.values())
        nonstarter = next(weapon for weapon in WEAPONS if weapon not in vanilla)
        # Exercise multiple fixed points, a single fixed point, and the last index.
        single = vanilla[1:] + vanilla[:1]
        single[0] = vanilla[0]
        single[-1] = nonstarter
        last = vanilla[1:-1] + vanilla[:1] + vanilla[-1:]
        for sample in (vanilla, single, last):
            with self.subTest(sample=sample):
                rng = Mock()
                rng.sample.side_effect = lambda *args: sample[:]
                starters = self.starters("all_weapons", rng=rng)
                self.assert_randomized(starters)
                self.assertCountEqual(starters.values(), sample)
                self.assertEqual(rng.sample.call_count, 32)
        self.assert_randomized(self.starters("vanilla", rng=Mock()))

    def test_slot_data_exports_mode_and_generated_mapping(self):
        for mode in ("off", "vanilla", "all_weapons"):
            with self.subTest(mode=mode):
                multiworld = setup_multiworld(MegabonkWorld, seed=42, options={
                    "randomize_character_weapons": mode,
                    "quests": normalizeQuests([
                        dict(scope="character", kind="kill", enemy="Skeleton", count=1),
                    ]),
                })
                world = multiworld.worlds[1]
                slot = world.fill_slot_data()
                self.assertEqual(slot["randomize_character_weapons"],
                                 RandomizeCharacterWeapons.from_any(mode).value)
                self.assertEqual(slot["starting_weapons"], world.startingWeapons)
                if mode == "off":
                    self.assertEqual(slot["starting_weapons"], STARTER_WEAPONS)
                else:
                    self.assert_randomized(slot["starting_weapons"])