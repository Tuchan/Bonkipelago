import unittest

from test.general import setup_multiworld
from worlds.AutoWorld import call_all, data_package_checksum

from .. import MegabonkWorld
from ..catalog.locations import location_name_to_id
from ..catalog.quests import normalizeQuests


def package_for(multiworld):
    original = MegabonkWorld.get_data_package_data()
    multidata = {"datapackage": {MegabonkWorld.game: original}}
    call_all(multiworld, "modify_multidata", multidata)
    return original, multidata["datapackage"][MegabonkWorld.game]


def checksum_of(package):
    body = {key: package[key] for key in sorted(package) if key != "checksum"}
    return data_package_checksum(body)


class TestLocationNames(unittest.TestCase):
    def test_catalog_locations_keep_the_static_table(self):
        quests = normalizeQuests([dict(scope="global", kind="kill", enemy="Skeleton", count=1)])
        multiworld = setup_multiworld(MegabonkWorld, seed=15, options={"quests": quests})
        before = dict(location_name_to_id)
        original, package = package_for(multiworld)
        self.assertIs(package, original)
        self.assertEqual(location_name_to_id, before)
        self.assertEqual(package["location_name_to_id"]["Quest - Defeat Skeleton - Global"],
                         multiworld.get_location("Quest - Defeat Skeleton - Global", 1).address)

    def test_seed_quests_are_added_for_every_player(self):
        first = normalizeQuests([dict(scope="character", kind="kill", enemy="any", count=100)])
        second = normalizeQuests([dict(scope="global", kind="character_level", level=5, amount=2)])
        multiworld = setup_multiworld(
            [MegabonkWorld, MegabonkWorld],
            seed=15,
            options=[{"quests": first}, {"quests": second}],
        )
        before = dict(location_name_to_id)
        original, package = package_for(multiworld)
        names = package["location_name_to_id"]
        self.assertIsNot(package, original)
        self.assertIsNot(names, location_name_to_id)
        self.assertEqual(location_name_to_id, before)
        self.assertNotIn("Quest - Kill 100 enemies on Any Tier - Robinette", location_name_to_id)
        for player in multiworld.player_ids:
            for location in multiworld.get_locations(player):
                if isinstance(location.address, int):
                    self.assertEqual(names[location.name], location.address)
        robinette = multiworld.get_location("Quest - Kill 100 enemies on Any Tier - Robinette", 1)
        levels = multiworld.get_location("Quest - Reach Rank 5 on Any 2 Characters - Global", 2)
        self.assertEqual(names[robinette.name], robinette.address)
        self.assertEqual(names[levels.name], levels.address)
        self.assertEqual(package["checksum"], checksum_of(package))
        self.assertNotEqual(package["checksum"], original["checksum"])

    def test_numeric_quest_steps_have_separate_checks_and_hint_names(self):
        for kind, title in (("open_chest", "Open 10 Chests"), ("break_pot", "Break 10 Pots"),
                            ("charge_shrine", "Charge 10 Shrines"), ("kill", "Kill 10 Skeletons")):
            for scope in ("global", "character"):
                with self.subTest(kind=kind, scope=scope):
                    base = dict(kind=kind, scope=scope, characters=["Fox"], tiers=["Forest 1"])
                    if kind == "kill":
                        base["enemy"] = "Skeleton"
                    rows = [dict(base, count=n) for n in (100, 1, 10)]
                    if kind != "kill":
                        rows.append(dict(base, count="all"))
                    quests = normalizeQuests(rows)
                    with self.assertRaisesRegex(ValueError, "same objective"):
                        normalizeQuests(rows + [dict(base, count="10")])
                    mw = setup_multiworld(MegabonkWorld, seed=15, options={"quests": quests})
                    slot = mw.worlds[1].fill_slot_data()["quests"]
                    checks = [q["locations"][0] if scope == "character" else q for q in slot]
                    who = "Fox" if scope == "character" else "Global"
                    self.assertEqual(checks[2]["location_name"], f"Quest - {title} on Forest 1 - {who}")
                    self.assertEqual(len({q["location_id"] for q in checks}), len(rows))
                    self.assertEqual(len({q["location_name"] for q in checks}), len(rows))
                    _, package = package_for(mw)
                    for check in checks:
                        self.assertEqual(package["location_name_to_id"][check["location_name"]], check["location_id"])

    def test_all_tier_quest_steps_keep_ids_when_reordered(self):
        rows = [dict(scope="global", kind=kind, count=count, enemy="Skeleton")
                for kind in ("open_chest", "break_pot", "charge_shrine", "kill") for count in (10, 100, 1000)]
        quests = normalizeQuests(rows)
        self.assertEqual(len({q["location_id"] for q in quests}), len(rows))
        self.assertEqual([q["location_id"] for q in quests],
                         [q["location_id"] for q in reversed(normalizeQuests(rows[::-1]))])
