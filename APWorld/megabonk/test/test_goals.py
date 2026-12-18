import unittest
from BaseClasses import CollectionState
from Fill import distribute_items_restrictive
from Options import OptionError
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.names import characterItem
from ..catalog.quests import normalizeQuests
from ..placement.simulation import simulate, validateWorld

BASE = dict(quests=normalizeQuests([dict(scope='global', kind='kill', enemy='Skeleton', count=1)]),
            starting_characters=['Fox'], starting_character_count=1)


def setup(**options):
    return setup_multiworld(MegabonkWorld, seed=123, options=BASE | options)


class TestGoals(unittest.TestCase):
    def test_each_character_and_legacy_name_use_same_slot_value(self):
        for name in ('each_character', 'every_character'):
            with self.subTest(name=name):
                mw = setup(goal_win_mode=name, goal_level_mode=name)
                world = mw.worlds[1]
                self.assertEqual(world.options.goal_win_mode.value, 0)
                self.assertEqual(world.options.goal_level_mode.value, 0)
                self.assertEqual(world.options.goal_win_mode.current_key, 'each_character')
                self.assertEqual(world.options.goal_level_mode.current_key, 'each_character')
                self.assertEqual(world.fill_slot_data()['goal_win_mode'], 0)
                self.assertEqual(world.fill_slot_data()['goal_level_mode'], 0)

    def test_no_goal_rejected(self):
        with self.assertRaisesRegex(OptionError, 'No active victory'):
            setup(goal_characters='off', goal_stage_mode='off', goal_win_mode='off', goal_level_mode='off')

    def test_impossible_character_count_rejected(self):
        with self.assertRaisesRegex(Exception, 'maximum 21'):
            setup(goal_characters='amount', goal_character_amount=22)

    def test_stage_goal_requires_equipment_and_tier(self):
        mw = setup(goal_characters='off', goal_stage_mode='per_tier', goal_graveyard_wins=3)
        w = mw.worlds[1]
        empty = CollectionState(mw)
        self.assertFalse(w.goalMet(empty))
        full = mw.get_all_state(False)
        self.assertTrue(w.goalMet(full))
        full.remove(w.create_item('Progressive Tier - Graveyard'))
        self.assertFalse(w.goalMet(full))

    def test_total_wins_allow_repeats_and_ignore_individual_tiers(self):
        mw = setup(goal_characters='off', goal_stage_mode='total', goal_stage_wins=5, goal_graveyard_wins=9)
        world = mw.worlds[1]
        self.assertEqual(world.goalSpec.totalWins, 5)
        self.assertEqual(world.goalSpec.stages, ())
        self.assertTrue(world.clientGoal())
        self.assertTrue(world.promoteTomes)
        self.assertFalse(world.goalMet(CollectionState(mw)))
        full = mw.get_all_state(False)
        full.remove(world.create_item('Progressive Tier - Graveyard'))
        self.assertTrue(world.goalMet(full))
        slot = world.fill_slot_data()
        self.assertEqual((slot['goal_stage_mode'], slot['goal_stage_wins']), (3, 5))

    def test_overall_still_requires_each_tier(self):
        mw = setup(goal_characters='off', goal_stage_mode='overall', goal_stage_wins=2)
        world = mw.worlds[1]
        self.assertEqual(world.goalSpec.totalWins, 0)
        self.assertEqual(len(world.goalSpec.stages), 7)
        full = mw.get_all_state(False)
        full.remove(world.create_item('Progressive Tier - Graveyard'))
        self.assertFalse(world.goalMet(full))

    def test_character_completion_is_optional_and_never_a_goal(self):
        with self.assertRaisesRegex(OptionError, 'No active victory'):
            setup(goal_characters='off', goal_stage_mode='total', goal_stage_wins=0, character_completion='both')
        for index, name in enumerate(('off', 'quests', 'chests', 'both')):
            with self.subTest(name=name):
                settings = {} if index == 0 else dict(character_completion=name)
                world = setup(**settings, character_completion_quests=75, character_completion_chests=90).worlds[1]
                slot = world.fill_slot_data()
                self.assertEqual(slot['character_completion'], index)
                self.assertEqual(slot['character_completion_quests'], 75)
                self.assertEqual(slot['character_completion_chests'], 90)

    def test_combined_goal_does_not_ignore_characters(self):
        mw = setup(goal_characters='specific', goal_character_list=['Ninja'], goal_stage_mode='per_tier', goal_forest_tier_1=1)
        w = mw.worlds[1]
        full = mw.get_all_state(False)
        self.assertTrue(w.goalMet(full))
        full.remove(w.create_item(characterItem('Ninja')))
        self.assertFalse(w.goalMet(full))

    def test_character_win_and_rank_goals_require_character(self):
        for options in [dict(goal_win_mode='per_character', goal_wins={'Ninja':2}),
                        dict(goal_level_mode='per_character', goal_levels={'Ninja':5})]:
            mw = setup(goal_characters='off', **options)
            w = mw.worlds[1]
            full = mw.get_all_state(False)
            self.assertTrue(w.goalMet(full))
            full.remove(w.create_item(characterItem('Ninja')))
            self.assertFalse(w.goalMet(full))

    def test_percentage_goals_exact_after_fill(self):
        for mode in ('separate', 'progress'):
            mw = setup(goal_characters='off', goal_track=mode, goal_checks=100, goal_items=100, goal_progress=100)
            w = mw.worlds[1]
            self.assertFalse(w.goalMet(CollectionState(mw), exact=True))
            distribute_items_restrictive(mw)
            validateWorld(w)
            self.assertTrue(w.goalMet(simulate(mw).state, exact=True))

    def test_final_validator_detects_self_locked_character(self):
        mw = setup()
        distribute_items_restrictive(mw)
        w = mw.worlds[1]
        source = next(l for l in mw.get_filled_locations() if l.item.name == characterItem('Ninja'))
        target = w.get_location('AP Chest 1 - Ninja')
        from ..placement.shops import swapItems
        swapItems(source, target)
        with self.assertRaises(OptionError): validateWorld(w)
