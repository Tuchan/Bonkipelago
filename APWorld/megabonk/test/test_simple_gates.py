import unittest
from types import SimpleNamespace
from BaseClasses import CollectionState, LocationProgressType
from Fill import distribute_items_restrictive
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..options import MapGate, MapProgression
from ..catalog.names import characterItem
from ..catalog.quests import normalizeQuests
from ..generation.regions import tierRule


class TestSimpleGates(unittest.TestCase):
    def test_shop_character_requirements_match_logic_and_slot_data(self):
        for setting in (None, False, True):
            with self.subTest(setting=setting):
                options = {"shop_locations": 6, "quests": []}
                if setting is not None:
                    options["shop_character_requirements"] = setting
                mw = setup_multiworld(MegabonkWorld, seed=123, options=options)
                world = mw.worlds[1]
                enabled = setting is not False
                expected = [0, 0, 0, 1, 3, 6] if enabled else [0] * 6
                self.assertEqual(world.shopExtra, expected)
                self.assertEqual([offer["characters"] for offer in world.shopOfferData()], expected)
                state = CollectionState(mw)
                self.assertTrue(world.get_location("Shop 1").can_reach(state))
                self.assertEqual(world.get_location("Shop 4").can_reach(state), not enabled)

    def test_character_owns_even_last_chest(self):
        mw = setup_multiworld(MegabonkWorld, seed=123, options={"chest_locations": 24, "quests": normalizeQuests([dict(scope="global", kind="kill", enemy="MinibossPig", count=1)])})
        world = mw.worlds[1]
        state = CollectionState(mw)
        state.prog_items[1].clear()
        chest = world.get_location("AP Chest 24 - Fox")
        self.assertFalse(chest.can_reach(state))
        state.collect(world.create_item(characterItem("Fox")), True)
        self.assertTrue(chest.can_reach(state))
        self.assertNotEqual(chest.progress_type, LocationProgressType.EXCLUDED)
        self.assertEqual(world.chestExtra, [0] * 24)

    def test_map_rules_use_same_thresholds_as_client(self):
        class State:
            owned = set()
            def has(self, name, player, count=1):
                return name in self.owned
        state = State()
        world = SimpleNamespace(player=1, characterItems=["Character - Fox", "Character - Calcium"], options=SimpleNamespace(
            map_gate=MapGate.option_characters, map_progression=MapProgression.option_map_unlocks, map_desert_characters=2,
            map_desert_progress=50), mapProgressItems=["Character - Fox", "Map - Desert"])
        rule = tierRule(world, "Desert", 0)
        state.owned = {"Character - Fox"}
        self.assertFalse(rule(state))
        state.owned.add("Character - Calcium")
        self.assertTrue(rule(state))
        world.options.map_gate = MapGate.option_progress
        rule = tierRule(world, "Desert", 0)
        state.owned = set()
        self.assertFalse(rule(state))
        state.owned.add("Character - Fox")
        self.assertTrue(rule(state))
        world.options.map_gate = MapGate.option_items_progress
        rule = tierRule(world, "Desert", 0)
        self.assertFalse(rule(state))
        state.owned.add("Map - Desert")
        self.assertTrue(rule(state))

    def test_combined_requirements_are_all_required(self):
        class State:
            owned = set()
            def has(self, name, player, count=1):
                return name in self.owned
        for gate in (MapGate.option_items_characters, MapGate.option_progress_characters, MapGate.option_all):
            with self.subTest(gate=gate):
                world = SimpleNamespace(player=1, characterItems=["Character - Fox", "Character - Calcium"], options=SimpleNamespace(
                    map_gate=gate, map_progression=MapProgression.option_map_unlocks, map_desert_characters=2,
                    map_desert_progress=100), mapProgressItems=["Unlock - Chests"])
                rule = tierRule(world, "Desert", 0)
                state = State()
                full = {"Map - Desert", "Unlock - Chests", "Character - Fox", "Character - Calcium"}
                state.owned = full
                self.assertTrue(rule(state))
                for missing in (["Character - Fox"] + (["Map - Desert"] if gate in (MapGate.option_items_characters, MapGate.option_all) else []) + (["Unlock - Chests"] if gate in (MapGate.option_progress_characters, MapGate.option_all) else [])):
                    state.owned = full - {missing}
                    self.assertFalse(rule(state), missing)

    def test_optional_map_modes_generate(self):
        for gate in ("none", "items", "progress", "characters", "items_progress", "items_characters", "progress_characters", "all"):
            with self.subTest(gate=gate):
                mw = setup_multiworld(MegabonkWorld, seed=123, options={"map_gate": gate, "quests": normalizeQuests([dict(scope="global", kind="kill", enemy="MinibossPig", count=1)])})
                distribute_items_restrictive(mw)
                self.assertTrue(mw.can_beat_game())
                self.assertFalse(mw.get_unfilled_locations())
                state = mw.get_all_state(False)
                self.assertTrue(state.can_reach("Desert 3", "Region", 1))
                self.assertTrue(state.can_reach("Graveyard", "Region", 1))