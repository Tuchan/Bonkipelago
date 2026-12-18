import unittest

from BaseClasses import CollectionState
from Fill import distribute_items_restrictive
from Options import OptionError
from test.general import setup_multiworld
from worlds.AutoWorld import call_all

from .. import MegabonkWorld
from ..catalog.load import CHARACTERS, SKINS_MAP
from ..catalog.locations import static_location_table
from ..catalog.names import characterItem, skinItem
from ..catalog.quests import normalizeQuests
from ..generation.rules import routeRule


ROSTER = ["Calcium", "SirOofie", "Ninja"]


def setup(**overrides):
    options = dict(enabled_characters=ROSTER, chest_locations=90, shop_locations=12, quests=[])
    return setup_multiworld(MegabonkWorld, seed=42, options=options | overrides)


class TestCharacterPool(unittest.TestCase):
    def test_partial_roster_filters_items_and_locations_without_renumbering(self):
        quests = normalizeQuests([
            dict(scope="character", kind="kill", enemy="Skeleton", count=1),
            dict(scope="character", kind="open_chest", count=1, character_count=1,
                 characters=["Fox", "SirOofie", "Ninja"]),
            dict(scope="global", kind="character_level", level=2, amount=3),
        ])
        mw = setup(quests=quests, goal_character_wins=1, goal_character_levels=2)
        world = mw.worlds[1]
        distribute_items_restrictive(mw)
        call_all(mw, "post_fill")
        call_all(mw, "finalize_multiworld")
        slot = world.fill_slot_data()
        self.assertEqual(slot["enabled_characters"], ROSTER)
        self.assertEqual(slot["starting_characters"], ROSTER)
        self.assertCountEqual(slot["starting_weapons"], ROSTER)
        self.assertCountEqual(dict(world.goalSpec.wins), ROSTER)
        self.assertCountEqual(dict(world.goalSpec.ranks), ROSTER)
        self.assertEqual(world.characterGoalNeed(), 3)
        self.assertEqual(max(world.shopExtra), 2)
        self.assertEqual(slot["goal_check_total"], 3 * 90 + 12 + 3 + 1 + 1)
        self.assertEqual(slot["quests"][0]["character_count"], 3)
        self.assertEqual(slot["quests"][1]["characters"], ["SirOofie", "Ninja"])
        self.assertEqual(len(slot["quests"][1]["locations"]), 1)
        for location in mw.get_locations(1):
            if location.name.startswith("AP Chest "):
                self.assertIn(location.name.split(" - ")[1], ROSTER)
                self.assertEqual(location.address, static_location_table[location.name])
        for name in set(CHARACTERS) - set(ROSTER):
            self.assertNotIn(characterItem(name), slot["unlock_item_counts"])
            for skin in SKINS_MAP[name][1:]:
                self.assertNotIn(skinItem(skin), slot["unlock_item_counts"])
                self.assertNotIn(skinItem(skin), world.cosmeticNames)
        self.assertTrue(mw.can_beat_game())

    def test_disabled_characters_never_satisfy_goals_or_gates(self):
        mw = setup(starting_characters=["Ninja"], goal_characters="percent", goal_character_percent=50,
                   map_gate="characters", map_desert_characters=2, map_graveyard_characters=3)
        world = mw.worlds[1]
        self.assertEqual(world.characterGoalNeed(), 2)
        state = CollectionState(mw)
        state.collect(world.create_item(characterItem("Fox")), True)
        self.assertFalse(world.goalMet(state))
        self.assertFalse(state.can_reach("Desert 1", "Region", 1))
        self.assertFalse(world.get_location("Shop 4").can_reach(state))
        state.collect(world.create_item(characterItem("SirOofie")), True)
        self.assertTrue(world.goalMet(state))
        self.assertTrue(state.can_reach("Desert 1", "Region", 1))
        self.assertTrue(world.get_location("Shop 4").can_reach(state))

    def test_single_character_can_fill_and_cannot_use_calcium_routes(self):
        mw = setup(enabled_characters=["Roberto"], chest_locations=100, shop_locations=100,
                   starting_item_count=25)
        world = mw.worlds[1]
        self.assertEqual(world.characterBaseline, 1)
        self.assertFalse(any(world.shopExtra))
        with self.assertRaisesRegex(OptionError, "no valid encounter"):
            routeRule(world, dict(kind="kill", enemy="Ghost", tiers=["Desert 2"]), None)
        distribute_items_restrictive(mw)
        call_all(mw, "finalize_multiworld")
        self.assertFalse(mw.get_unfilled_locations())

    def test_conflicts_are_rejected(self):
        for options, message in (
            (dict(enabled_characters=[]), "at least one"),
            (dict(enabled_characters=["Unknown"]), "valid character"),
            (dict(starting_characters=["Fox"]), "starting characters"),
            (dict(forced_items={characterItem("Fox"): 1}), "disabled character"),
            (dict(start_inventory={skinItem(SKINS_MAP["Fox"][1]): 1}), "disabled character"),
            (dict(goal_characters="specific", goal_character_list=["Fox"]), "disabled character"),
            (dict(goal_characters="amount", goal_character_amount=4), "only 3"),
            (dict(goal_win_mode="per_character", goal_wins={"Fox": 1}), "disabled character"),
            (dict(goal_level_mode="per_character", goal_levels={"Fox": 2}), "disabled character"),
            (dict(map_gate="characters", map_graveyard_characters=4), "only 3"),
            (dict(chest_locations=12), "available checks"),
            (dict(quests=normalizeQuests([dict(scope="character", kind="kill", enemy="Skeleton",
                                               count=1, characters=["Fox"])])), "no enabled characters"),
            (dict(quests=normalizeQuests([dict(scope="global", kind="character_level", level=5,
                                               amount=4)])), "only 3"),
        ):
            with self.subTest(options=options), self.assertRaisesRegex(OptionError, message):
                setup(**options)
