import unittest

from BaseClasses import CollectionState
from test.general import setup_multiworld

from .. import MegabonkWorld
from ..catalog.ids import CHEST_LOCATION_LIMIT, SHOP_LOCATION_LIMIT, chestLocationId, shopLocationId
from ..catalog.load import CHARACTERS, QUEST_TIERS, WEAPONS
from ..catalog.quests import normalizeQuests
from ..generation.rules import routeRule
from ..generation.regions import questTarget


CASES = [
    dict(kind="kill", enemy="any", count=10000),
    dict(kind="weapon_kill", weapon="any", count=10000),
    dict(kind="weapon_level", weapon="any", level=10),
]


class TestAnyQuestTargets(unittest.TestCase):
    def test_custom_groups_and_combined_enemy_weapon_filters(self):
        fields = dict(scope="global", kind="weapon_kill", enemies=["Goblin", "Skeleton"],
                      weapons=["Axe", "Sword"], count=50)
        combined = normalizeQuests([fields])[0]
        separate = normalizeQuests([dict(fields, count_mode="per_target")])[0]
        self.assertNotEqual(combined["location_id"], separate["location_id"])
        self.assertEqual(combined["location_id"], normalizeQuests([dict(fields, weapons=["Sword", "Axe"])])[0]["location_id"])
        self.assertEqual(questTarget(combined), ("one", ["Forest 1", "Forest 2", "Forest 3", "Graveyard"]))
        mw = setup_multiworld(MegabonkWorld, seed=15, options={"quests": [combined]})
        world = mw.worlds[1]
        world.startingWeapons["Fox"] = "Axe"
        world.weaponSlotStart = world.weaponSlotMax = 1
        state = CollectionState(mw)
        state.prog_items[1].clear()
        state.collect(world.create_item("Character - Fox"), True)
        state.collect(world.create_item("Progressive Tier - Forest"), True)
        self.assertTrue(routeRule(world, combined, "Fox")(state))
        for field in ("enemies", "weapons"):
            with self.assertRaises(ValueError):
                normalizeQuests([dict(fields, **{field: []})])

    def test_descriptions_and_slot_data(self):
        quests = normalizeQuests([dict(scope="global", **fields) for fields in CASES])
        self.assertEqual([q["description"] for q in quests], [
            "Kill 10000 enemies on any tier",
            "Kill 10000 enemies with any weapon on any tier",
            "Upgrade any weapon to level 10 on any tier",
        ])
        for fields in CASES:
            for scope in ("global", "character"):
                with self.subTest(kind=fields["kind"], scope=scope):
                    mw = setup_multiworld(MegabonkWorld, seed=15, options={
                        "quests": normalizeQuests([dict(scope=scope, **fields)]),
                    })
                    quest = mw.worlds[1].fill_slot_data()["quests"][0]
                    field = "enemy" if fields["kind"] == "kill" else "weapon"
                    self.assertEqual(quest[field], "any")
                    if scope == "character":
                        self.assertEqual(len(quest["locations"]), len(CHARACTERS))

    def test_any_target_accepts_all_tiers_and_needs_no_specific_weapon(self):
        mw = setup_multiworld(MegabonkWorld, seed=15, options={
            "quests": normalizeQuests([dict(scope="global", **fields) for fields in CASES]),
        })
        world = mw.worlds[1]
        world.weaponSlotStart = world.weaponSlotMax = 1
        for fields in CASES:
            for scope, character in (("global", None), ("character", "Fox")):
                with self.subTest(kind=fields["kind"], scope=scope):
                    quest = normalizeQuests([dict(scope=scope, combat_logic="expert", **fields)])[0]
                    self.assertEqual(questTarget(quest), ("one", list(QUEST_TIERS)))
                    state = CollectionState(mw)
                    state.prog_items[1].clear()
                    rule = routeRule(world, quest, character)
                    self.assertFalse(rule(state))
                    state.collect(world.create_item("Character - Fox"), True)
                    state.collect(world.create_item("Progressive Tier - Forest"), True)
                    self.assertTrue(rule(state))

    def test_ids_are_distinct_and_follow_existing_location_ranges(self):
        existing_max = max(chestLocationId(CHEST_LOCATION_LIMIT - 1),
                           shopLocationId(SHOP_LOCATION_LIMIT - 1))
        ids = set()
        for scope in ("global", "character"):
            for tiers in (["Forest 1"], ["Desert 2", "Graveyard"], list(QUEST_TIERS)):
                for fields in [dict(kind="kill", enemy="any", count=1), *CASES,
                               dict(kind="weapon_kill", weapon="any", count=1),
                               dict(kind="weapon_kill", weapon="any", count=20000),
                               dict(kind="weapon_level", weapon="any", level=1),
                               dict(kind="weapon_level", weapon="any", level=99)]:
                    quest = normalizeQuests([dict(scope=scope, tiers=tiers, **fields)])[0]
                    locations = quest.get("locations") or [quest]
                    for location in locations:
                        value = location["location_id"]
                        self.assertGreater(value, existing_max)
                        self.assertNotIn(value, ids)
                        ids.add(value)
        for weapon in WEAPONS:
            for fields in (dict(kind="weapon_kill", count=20000), dict(kind="weapon_level", level=99)):
                quest = normalizeQuests([dict(scope="global", weapon=weapon, **fields)])[0]
                self.assertNotIn(quest["location_id"], ids)
                self.assertGreater(quest["location_id"], existing_max)

    def test_targets_are_canonical_and_keep_validation(self):
        for fields in CASES:
            field = "enemy" if fields["kind"] == "kill" else "weapon"
            quest = normalizeQuests([dict(scope="global", **{**fields, field: " Any "})])[0]
            self.assertEqual(quest[field], "any")
            with self.assertRaises(ValueError):
                normalizeQuests([dict(scope="global", **{**fields, field: "anything"})])
            with self.assertRaises(ValueError):
                normalizeQuests([dict(scope="global", **fields)] * 2)
        for fields in (dict(kind="kill", enemy="any", count="all"),
                       dict(kind="weapon_kill", weapon="any", count=20001),
                       dict(kind="weapon_level", weapon="any", level=100)):
            with self.assertRaises(ValueError):
                normalizeQuests([dict(scope="global", **fields)])