import unittest
from BaseClasses import CollectionState
from Fill import distribute_items_restrictive
from Options import OptionError
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.names import characterItem
from ..catalog.quests import normalizeQuests
from ..placement.characters import preferLaterCharacters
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

    def test_tier_three_requires_the_selected_map_and_can_require_different_winners(self):
        for unique in (False, True):
            mw = setup(goal_characters='off', goal_stage_mode='total', goal_stage_wins=5,
                       goal_stage_unique=unique, goal_stage_tier='forest_3')
            world = mw.worlds[1]
            slot = world.fill_slot_data()
            self.assertEqual(slot['goal_stage_tier'], ['Forest 3'])
            self.assertEqual(slot['goal_stage_unique'], unique)
            state = mw.get_all_state(False)
            for name in world.characters[5:]:
                state.remove(world.create_item(characterItem(name)))
            fifth = world.create_item(characterItem(world.characters[4]))
            state.remove(fifth)
            self.assertEqual(world.goalMet(state), not unique)
            state.collect(fifth, True)
            self.assertTrue(world.goalMet(state))
            forest = world.create_item('Progressive Tier - Forest')
            desert = world.create_item('Progressive Tier - Desert')
            state.remove(forest)
            self.assertFalse(world.goalMet(state))
            state.collect(forest, True)
            state.remove(desert)
            self.assertTrue(world.goalMet(state))

    def test_filtered_wins_and_stage_goals_keep_independent_routes(self):
        for mode in ('any_characters', 'per_character', 'each_character'):
            mw = setup(goal_characters='off', goal_stage_mode='total', goal_stage_tier='forest_2',
                       goal_stage_unique=True, goal_stage_wins=2, goal_win_mode=mode,
                       goal_win_size=3, goal_character_wins=2, goal_wins={'Vlad': 1, 'Fox': 1},
                       goal_win_tier='desert_3', goal_tier_wins={'Graveyard': {'Calcium': 2}})
            world = mw.worlds[1]
            slot = world.fill_slot_data()
            self.assertEqual(slot['goal_win_tier'], ['Desert 3'])
            self.assertEqual(slot['goal_stage_tier'], ['Forest 2'])
            state = mw.get_all_state(False)
            forest = world.create_item('Progressive Tier - Forest')
            state.remove(forest)
            self.assertTrue(world.goalMet(state))
            state.remove(forest)
            self.assertFalse(world.goalMet(state))
            state.collect(forest, True)
            state.remove(world.create_item('Progressive Tier - Desert'))
            self.assertFalse(world.goalMet(state))
            self.assertEqual(world.goalSpec.preferredLateCharacters(world.characters),
                             {'Calcium', 'Fox', 'Vlad'} if mode == 'per_character' else {'Calcium'})

    def test_stage_limit_preserves_character_win_counts(self):
        world = setup(goal_characters='off', goal_stage_mode='total', goal_stage_unique=True, goal_stage_wins=5,
                      goal_win_mode='per_character', goal_wins={'Vlad': 3}, goal_win_tier='graveyard',
                      goal_tier_wins={'Forest 2': {'Fox': 1}, 'Desert 2': {'Fox': 5}}).worlds[1]
        slot = world.fill_slot_data()
        self.assertTrue(slot['goal_stage_unique'])
        self.assertEqual(slot['goal_wins']['Vlad'], 3)
        self.assertEqual(slot['goal_tier_wins'], {'Forest 2': {'Fox': 1}, 'Desert 2': {'Fox': 5}})

    def test_any_characters_can_reach_the_rank_during_play(self):
        mw = setup(quests=[], goal_characters='off', goal_level_mode='any_characters', goal_level_size=5, goal_level_target=20,
                   goal_character_levels=50, goal_levels={'Ninja': 80})
        world = mw.worlds[1]
        slot = world.fill_slot_data()
        self.assertEqual((slot['goal_level_mode'], slot['goal_level_size'], slot['goal_level_target']), (3, 5, 20))
        self.assertEqual(world.goalSpec.ranks, ())
        self.assertEqual((world.goalSpec.rankSize, world.goalSpec.rankTarget), (5, 20))
        self.assertFalse(world.goalSpec.preferredLateCharacters(world.characters))
        self.assertTrue(world.clientGoal())
        self.assertFalse(world.promoteTomes)
        state = mw.get_all_state(False)
        for name in world.characters:
            if name not in ('Fox', 'Calcium', 'Vlad', 'Athena'):
                state.remove(world.create_item(characterItem(name)))
        self.assertFalse(world.goalMet(state))
        for name in ('Ninja', 'Monke'):
            item = world.create_item(characterItem(name))
            state.collect(item, True)
            self.assertTrue(world.goalMet(state))
            state.remove(item)
            self.assertFalse(world.goalMet(state))

    def test_rank_size_is_limited_to_enabled_characters_only_when_active(self):
        options = dict(goal_characters='off', enabled_characters=['Fox', 'Vlad', 'Ninja'], chest_locations=100,
                       goal_level_size=4, goal_levels={'Fox': 20})
        with self.assertRaisesRegex(OptionError, 'only 3 are enabled'):
            setup(**options, goal_level_mode='any_characters')
        world = setup(**options, goal_level_mode='per_character').worlds[1]
        self.assertEqual(world.goalSpec.ranks, (('Fox', 20),))
        self.assertEqual(world.goalSpec.rankSize, 0)

    def test_rank_and_win_choices_can_use_the_same_characters(self):
        mw = setup(goal_characters='off', goal_level_mode='any_characters', goal_level_size=3,
                   goal_win_mode='any_characters', goal_win_size=2)
        world = mw.worlds[1]
        self.assertEqual(world.goalSpec.rankTarget, 20)
        state = mw.get_all_state(False)
        for name in world.characters[3:]:
            state.remove(world.create_item(characterItem(name)))
        self.assertTrue(world.goalMet(state))
        state.remove(world.create_item(characterItem(world.characters[2])))
        self.assertFalse(world.goalMet(state))

    def test_unique_stage_goals_use_active_counts_only(self):
        for mode in ('overall', 'per_tier', 'total'):
            opts = dict(goal_characters='off', goal_stage_mode=mode, enabled_characters=['Fox', 'Vlad'], chest_locations=100,
                        goal_stage_wins=3, goal_desert_tier_1=3)
            with self.assertRaisesRegex(OptionError, 'One win per character'):
                setup(**opts, goal_stage_unique=True)
            self.assertTrue(setup(**opts).worlds[1].clientGoal())
        mw = setup(goal_characters='off', goal_stage_mode='per_tier', goal_stage_unique=True,
                   goal_stage_tier=['Forest 1', 'Desert 1'], goal_stage_wins=500, goal_forest_tier_1=2, goal_desert_tier_1=2)
        world = mw.worlds[1]
        self.assertEqual(world.fill_slot_data()['goal_stage_tier'], ['Forest 1', 'Desert 1'])
        state = mw.get_all_state(False)
        for name in world.characters[2:]:
            state.remove(world.create_item(characterItem(name)))
        self.assertTrue(world.goalMet(state))
        state.remove(world.create_item(characterItem(world.characters[1])))
        self.assertFalse(world.goalMet(state))

    def test_multi_tier_totals_and_character_wins_accept_either_selected_route(self):
        for options in (dict(goal_stage_mode='total', goal_stage_wins=4),
                        dict(goal_stage_mode='total', goal_stage_wins=4, goal_stage_unique=True),
                        dict(goal_win_mode='each_character', goal_character_wins=3),
                        dict(goal_win_mode='per_character', goal_wins={'Fox': 2}),
                        dict(goal_win_mode='any_characters', goal_win_size=3)):
            with self.subTest(options=options):
                tiers = ['Desert 3', 'Forest 3', 'Desert 3']
                mw = setup(goal_characters='off', goal_stage_tier=tiers, goal_win_tier=tiers, **options)
                world = mw.worlds[1]
                slot = world.fill_slot_data()
                self.assertEqual(slot['goal_stage_tier'], ['Forest 3', 'Desert 3'])
                self.assertEqual(slot['goal_win_tier'], ['Forest 3', 'Desert 3'])
                state = mw.get_all_state(False)
                desert = world.create_item('Progressive Tier - Desert')
                forest = world.create_item('Progressive Tier - Forest')
                state.remove(desert)
                self.assertTrue(world.goalMet(state))
                state.remove(forest)
                self.assertFalse(world.goalMet(state))
                state.collect(desert, True)
                self.assertTrue(world.goalMet(state))

    def test_each_and_per_tier_require_all_selected_stages_and_ignore_deselected_counts(self):
        for mode in ('overall', 'per_tier'):
            mw = setup(goal_characters='off', goal_stage_mode=mode, goal_stage_tier=['Forest 2', 'Desert 2'],
                       goal_stage_unique=True, goal_stage_wins=2, goal_forest_tier_2=2, goal_desert_tier_2=2,
                       goal_graveyard_wins=999)
            world = mw.worlds[1]
            self.assertEqual(world.goalSpec.stages, (('Forest 2', 2), ('Desert 2', 2)))
            state = mw.get_all_state(False)
            state.remove(world.create_item('Progressive Tier - Graveyard'))
            self.assertTrue(world.goalMet(state))
            for _ in range(2):
                state.remove(world.create_item('Progressive Tier - Desert'))
            self.assertFalse(world.goalMet(state))
        with self.assertRaisesRegex(OptionError, 'No active victory'):
            setup(goal_characters='off', goal_stage_mode='per_tier', goal_stage_tier=['Forest 1'], goal_desert_tier_1=3)

    def test_tier_lists_are_independent_and_reject_invalid_selections(self):
        for key in ('goal_win_tier', 'goal_stage_tier'):
            for invalid in ([], ['Forest 4'], ['Graveyard', 'Tier 3']):
                with self.assertRaises(OptionError):
                    setup(**{key: invalid})
        mw = setup(goal_characters='off', goal_win_mode='any_characters', goal_win_size=2,
                   goal_win_tier=['Forest 2', 'Graveyard'], goal_stage_mode='total', goal_stage_wins=3,
                   goal_stage_tier=['Desert 2', 'Desert 3'], goal_tier_wins={'Forest 1': {'Vlad': 1}})
        world = mw.worlds[1]
        self.assertEqual(world.goalSpec.winTiers, ('Forest 2', 'Graveyard'))
        self.assertEqual(world.goalSpec.stageTiers, ('Desert 2', 'Desert 3'))
        self.assertEqual(world.goalSpec.tierWins, (('Vlad', 'Forest 1', 1),))
        state = mw.get_all_state(False)
        self.assertTrue(world.goalMet(state))
        for _ in range(2):
            state.remove(world.create_item('Progressive Tier - Desert'))
        self.assertFalse(world.goalMet(state))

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

    def test_choose_winners_during_play(self):
        mw = setup(goal_characters="off", goal_win_mode="any_characters", goal_win_size=5, goal_win_target=2,
                   goal_wins={"Ninja": 10}, goal_character_wins=10)
        world = mw.worlds[1]
        slot = world.fill_slot_data()
        self.assertEqual((slot["goal_win_mode"], slot["goal_win_size"], slot["goal_win_target"]), (3, 5, 2))
        self.assertEqual(world.goalSpec.wins, ())
        self.assertTrue(world.clientGoal())
        self.assertTrue(world.promoteTomes)
        state = mw.get_all_state(False)
        for name in world.characters:
            if name not in ("Fox", "Calcium", "Vlad", "Ninja"):
                state.remove(world.create_item(characterItem(name)))
        self.assertFalse(world.goalMet(state))
        for name in ("Monke", "Athena"):
            item = world.create_item(characterItem(name))
            state.collect(item, True)
            self.assertTrue(world.goalMet(state))
            state.remove(item)
            self.assertFalse(world.goalMet(state))

    def test_exact_character_tier_needs_both_and_can_overlap_other_wins(self):
        targets = {"Desert 3": {"Calcium": 5}, "Forest 1": {"Vlad": 2}}
        mw = setup(goal_characters="off", goal_win_mode="any_characters", goal_win_size=2, goal_tier_wins=targets)
        world = mw.worlds[1]
        self.assertEqual(world.fill_slot_data()["goal_tier_wins"], targets)
        for missing in ("Progressive Tier - Desert", characterItem("Calcium"), characterItem("Vlad")):
            state = mw.get_all_state(False)
            self.assertTrue(world.goalMet(state))
            state.remove(world.create_item(missing))
            self.assertFalse(world.goalMet(state), missing)

    def test_character_tier_alone_and_starter_preference(self):
        for pool, starter in [(["Calcium", "Fox"], "Fox"), (["Calcium"], "Calcium")]:
            mw = setup(goal_characters="off", goal_win_mode="off", starting_characters=pool,
                       goal_tier_wins={"Forest 3": {"Calcium": 5, "Vlad": 0}})
            world = mw.worlds[1]
            self.assertTrue(world.clientGoal())
            self.assertTrue(world.promoteTomes)
            self.assertEqual(world.goalSpec.tierWins, (("Calcium", "Forest 3", 5),))
            self.assertIn(characterItem(starter), world.precollected)
            distribute_items_restrictive(mw)
            world.post_fill()
            validateWorld(world)

    def test_goal_character_moves_only_to_safe_later_checks(self):
        for laterOwner, locked, moves in [("Ninja", False, True), ("Ninja", True, False), ("Calcium", False, False)]:
            with self.subTest(laterOwner=laterOwner, locked=locked):
                mw = setup(goal_characters="off", goal_tier_wins={"Forest 1": {"Calcium": 1}})
                world = mw.worlds[1]
                for item in mw.itempool:
                    if item.name not in world.characterItems:
                        mw.push_precollected(item)
                early = world.get_location("AP Chest 1 - Fox")
                later = world.get_location(f"AP Chest 1 - {laterOwner}")
                world.get_location("AP Chest 2 - Fox").place_locked_item(world.create_item(characterItem("Ninja")))
                mw.push_item(early, world.create_item(characterItem("Calcium")), collect=False)
                mw.push_item(later, world.create_item(characterItem("Vlad")), collect=False)
                later.locked = locked
                preferLaterCharacters(world)
                self.assertEqual((later if moves else early).item.name, characterItem("Calcium"))
                self.assertIs(later.item.location, later)
                self.assertIs(early.item.location, early)
                validateWorld(world)

    def test_unavailable_character_win_goals_are_rejected(self):
        with self.assertRaisesRegex(OptionError, "only 2"):
            setup(enabled_characters=["Fox", "Ninja"], goal_win_mode="any_characters", goal_win_size=3)
        with self.assertRaisesRegex(OptionError, "disabled character"):
            setup(enabled_characters=["Fox", "Ninja"], goal_tier_wins={"Desert 2": {"Calcium": 2}})
        with self.assertRaisesRegex(OptionError, "No active victory"):
            setup(goal_characters="off", goal_tier_wins={"Forest 3": {"Fox": 0}})
        for targets in ({"Forest 4": {"Fox": 1}}, {"Forest 3": 3}, {"Forest 1": {"Invalid": 1}},
                        *({"Graveyard": {"Fox": count}} for count in (-1, 1000, True, 1.5))):
            with self.subTest(targets=targets), self.assertRaises(OptionError):
                setup(goal_tier_wins=targets)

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
