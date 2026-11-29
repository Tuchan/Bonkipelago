import unittest

from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.quests import normalizeQuests


class TestShopChargeLimits(unittest.TestCase):
    def test_charge_counts_are_independent(self):
        for counts in ((1, 6, 20), (20, 1, 6), (6, 20, 1)):
            with self.subTest(counts=counts):
                options = dict(zip(
                    ('shop_refresh_max', 'shop_skip_max', 'shop_banish_max'), counts))
                options['quests'] = normalizeQuests([dict(scope='character', kind='kill', enemy='MinibossPig', count=1)])
                world = setup_multiworld(MegabonkWorld, seed=123, options=options).worlds[1]
                for name, count in zip(('Refresh', 'Skip', 'Banish'), counts):
                    self.assertEqual(world.progressiveCount('Shop - ' + name), count)