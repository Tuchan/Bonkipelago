import unittest
from types import SimpleNamespace
from unittest.mock import Mock
from BaseClasses import ItemClassification, LocationProgressType
from Fill import distribute_items_restrictive
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.quests import normalizeQuests
from ..options import ShopNames
from ..placement.rewards import preferRewards
from ..placement.shops import preferMiddleShopRewards, reachableSpheres
from ..placement.slots import preferSlotPacing


class TestShopPlacement(unittest.TestCase):
    def test_all_shop_checks_use_configured_prices(self):
        classifications = (ItemClassification.progression, ItemClassification.useful,
                           ItemClassification.filler, ItemClassification.trap)
        items = [SimpleNamespace(name=str(i), player=1, classification=kind)
                 for i, kind in enumerate(classifications)]
        locations = {str(i): SimpleNamespace(item=item, address=i + 1)
                     for i, item in enumerate(items)}
        world = SimpleNamespace(
            options=SimpleNamespace(shop_price_progression=200, shop_price_useful=100,
                                    shop_price_filler=40, shop_price_variance=10,
                                    shop_names=SimpleNamespace(value=ShopNames.option_both)),
            shopLocationNames=list(locations),
            get_location=locations.get,
            priceKind=lambda item: MegabonkWorld.priceKind(None, item),
            offerSquares=lambda item: 1,
            multiworld=SimpleNamespace(is_race=False, get_player_name=lambda player: "Player"),
            random=SimpleNamespace(randint=Mock(side_effect=[-10, 0, 10, -10])),
        )
        offers = MegabonkWorld.shopOfferData(world)
        self.assertEqual([offer["price"] for offer in offers], [190, 100, 50, 30])
        self.assertEqual(world.random.randint.call_count, 4)

    def test_shop_slot_data_only_exposes_enabled_previews(self):
        for race, names, expected in (
            (False, "both", {"item", "player", "squares"}),
            (False, "slot", {"player"}),
            (False, "off", set()),
            (True, "both", set()),
        ):
            with self.subTest(race=race, names=names):
                mw = setup_multiworld(MegabonkWorld, seed=123,
                                      options={"shop_locations": 6, "shop_names": names, "quests": []})
                mw.is_race = race
                distribute_items_restrictive(mw)
                offers = mw.worlds[1].fill_slot_data()["shop_offers"]
                self.assertEqual(len(offers), 6)
                for offer in offers:
                    self.assertEqual(set(offer) & {"item", "player", "squares"}, expected)
                    self.assertEqual(set(offer) - expected, {"name", "id", "price", "characters"})

    def test_middle_shop_preserves_fill_and_mixed_rewards(self):
        moved = 0
        for seed in (11, 22, 33):
            with self.subTest(seed=seed):
                quests = normalizeQuests([dict(scope="character", kind="kill", enemy="Skeleton", count=1)])
                mw = setup_multiworld(MegabonkWorld, seed=seed, options={"quests": quests, "shop_locations": 12})
                world = mw.worlds[1]
                shops = [world.get_location(n) for n in world.shopLocationNames]
                self.assertTrue(all(s.progress_type == LocationProgressType.DEFAULT for s in shops))
                distribute_items_restrictive(mw)
                all_items = {id(loc.item) for loc in mw.get_filled_locations()}
                preferSlotPacing(world)
                before = {s: s.item for s in shops}
                reachable = set().union(*reachableSpheres(mw))
                spheres = reachableSpheres(mw)
                non_shop = {loc for loc in reachable if loc.player == 1 and loc not in shops}
                middle_items = set()
                count = 0
                for sphere in spheres:
                    checks = sphere & non_shop
                    midpoint = (count + len(checks) / 2) / len(non_shop)
                    if 0.4 <= midpoint <= 0.6:
                        middle_items.update(id(loc.item) for loc in checks)
                    count += len(checks)
                preferMiddleShopRewards(world)
                preferRewards(world)
                self.assertTrue(mw.can_beat_game())
                self.assertTrue(reachable <= set().union(*reachableSpheres(mw)))
                self.assertEqual(all_items, {id(loc.item) for loc in mw.get_filled_locations()})
                self.assertFalse(mw.get_unfilled_locations())
                for shop, item in before.items():
                    if not item.advancement:
                        self.assertIs(shop.item, item)
                    elif shop.item is not item and item.name not in ("Starting Slot - Weapon", "Starting Slot - Tome"):
                        moved += 1
                        self.assertTrue(shop.locked)
                        self.assertIn(id(shop.item), middle_items)
                self.assertTrue(all(loc.item.location is loc for loc in mw.get_filled_locations()))
        self.assertGreater(moved, 0)
