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
