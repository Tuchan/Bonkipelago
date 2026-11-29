import unittest
from BaseClasses import CollectionState
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.quests import normalizeQuests
from ..generation.rules import routeRule, effectiveCombatNeed
from ..catalog.items import CHEST_UNLOCK, POT_UNLOCK, SHRINE_CHARGE, MICROWAVE_UNLOCK, DIFFICULTY_UNLOCK

CASES = [
    dict(kind='kill', enemy='Skeleton', count=1),
    dict(kind='weapon_kill', weapon='Sword', count=1),
    dict(kind='weapon_level', weapon='Sword', level=10),
    dict(kind='character_level', level=5),
    dict(kind='run_level', level=30),
    dict(kind='open_chest', count=1),
    dict(kind='break_pot', count=1),
    dict(kind='charge_shrine', count=1),
    dict(kind='complete_tier', tiers=['Forest 2'], rule='any'),
    dict(kind='survive_swarm', seconds=180),
    dict(kind='blow_microwave', count=1),
    dict(kind='greed_shrines', live=False),
]


class TestQuestDependencies(unittest.TestCase):
    def test_target_size_does_not_add_loadout_gates(self):
        for count in (1, 250, 1000):
            self.assertIsNone(effectiveCombatNeed(self.world, dict(kind='kill', enemy='Skeleton', count=count), ['Forest 1']))
        for seconds in (30, 120, 180):
            self.assertEqual(effectiveCombatNeed(self.world, dict(kind='survive_swarm', seconds=seconds), ['Forest 1']), (2, 2, 1, 1))

    def test_tier_traversal_and_final_swarm_require_boss_loadouts(self):
        quest = dict(kind='open_chest', count=1)
        self.assertIsNone(effectiveCombatNeed(self.world, quest, ['Forest 1']))
        self.assertEqual(effectiveCombatNeed(self.world, quest, ['Forest 2']), (2, 2, 1, 1))
        self.assertEqual(effectiveCombatNeed(self.world, quest, ['Forest 3']), (3, 3, 2, 2))
        self.assertIsNone(effectiveCombatNeed(self.world, quest, ['Graveyard']))
        self.assertEqual(effectiveCombatNeed(self.world, dict(kind='survive_swarm', seconds=30),
                                               ['Forest 3']), (4, 4, 3, 3))

    def setUp(self):
        self.mw = setup_multiworld(MegabonkWorld, seed=15, options=dict(
            quests=normalizeQuests([dict(scope='global', kind='kill', enemy='Skeleton', count=1)]),
            chests='unlock', pots='unlock', shrine_randomization='charge', microwave='unlock', difficulty_shrines='unlock'))
        self.world = self.mw.worlds[1]

    def test_each_kind_has_a_route_and_requires_assigned_character(self):
        for fields in CASES:
            with self.subTest(kind=fields['kind']):
                q = normalizeQuests([dict(scope='character', characters=['Ninja'], **fields)])[0]
                rule = routeRule(self.world, q, 'Ninja')
                full = self.mw.get_all_state(False)
                self.assertTrue(rule(full))
                full.remove(self.world.create_item('Character - Ninja'))
                self.assertFalse(rule(full))

    def test_interactable_unlocks_are_dependencies(self):
        for kind, item in [('open_chest',CHEST_UNLOCK),('break_pot',POT_UNLOCK),('charge_shrine',SHRINE_CHARGE),
                           ('blow_microwave',MICROWAVE_UNLOCK),('greed_shrines',DIFFICULTY_UNLOCK)]:
            with self.subTest(kind=kind):
                q = normalizeQuests([dict(scope='global',kind=kind,count=1)])[0]
                rule = routeRule(self.world,q,None)
                state = self.mw.get_all_state(False)
                self.assertTrue(rule(state))
                state.remove(self.world.create_item(item))
                self.assertFalse(rule(state))

    def test_low_caps_reduce_slots_and_generic_type_counts(self):
        self.world.weaponSlotMax = self.world.tomeSlotMax = 1
        self.assertEqual(effectiveCombatNeed(self.world,dict(kind='complete_tier'),['Graveyard']), (1,1,1,1))
        state = CollectionState(self.mw)
        for name in ('Character - Fox','Progressive Tier - Graveyard','Tome - Silver'):
            state.collect(self.world.create_item(name),True)
        self.assertTrue(routeRule(self.world,dict(kind='complete_tier',tiers=['Graveyard']),'Fox')(state))

    def test_configured_unlocks_are_not_duplicated(self):
        for item in (CHEST_UNLOCK,POT_UNLOCK,SHRINE_CHARGE,MICROWAVE_UNLOCK,DIFFICULTY_UNLOCK):
            with self.subTest(item=item):
                self.assertEqual(sum(i.name == item for i in self.mw.itempool),1)