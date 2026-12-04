import unittest
from ..placement.difficulty import ENEMY_TIERS, WEIGHTS, questDifficulty, weaponPotCopies
from ..catalog.load import ENEMIES


class TestDifficulty(unittest.TestCase):
    def test_all_enemy_ids_have_individual_weights(self):
        self.assertTrue(set(ENEMIES) <= set(WEIGHTS['enemies']))
        self.assertTrue(set(ENEMIES) <= set(ENEMY_TIERS))

    def test_counts_and_enemy_categories(self):
        def score(enemy, count, **extra):
            return questDifficulty(dict(kind='kill', enemy=enemy, count=count, **extra))['score']
        self.assertLess(score('Skeleton', 10), score('Skeleton', 250))
        self.assertLess(score('Skeleton', 10), score('Ent1', 10))
        combined = score('Skeleton', 100, enemies=['Skeleton', 'Goblin'])
        separate = score('Skeleton', 100, enemies=['Skeleton', 'Goblin'], count_mode='per_target')
        self.assertLess(combined, separate)

    def test_all_kinds_and_tiers(self):
        for kind in WEIGHTS['kinds']:
            with self.subTest(kind=kind):
                low = questDifficulty(dict(kind=kind, count=1, tiers=['Forest 1']))['score']
                later = questDifficulty(dict(kind=kind, count=1, tiers=['Forest 3']))['score']
                self.assertGreaterEqual(later, low)
        q = dict(kind='open_chest', count='all', tiers=['Forest 2'])
        self.assertEqual(questDifficulty(q)['breakdown']['objective'], WEIGHTS['kinds']['open_chest']['base'] + WEIGHTS['modifiers']['all_open_chest'])
        q = dict(kind='complete_tier', rule='every', tiers=['Forest 2', 'Desert 3'])
        self.assertEqual(questDifficulty(q)['breakdown']['tiers'], 45)

    def test_shared_fixtures(self):
        import json
        from pathlib import Path
        for case in json.loads((Path(__file__).parent / 'difficulty_cases.json').read_text()):
            with self.subTest(quest=case['quest']):
                self.assertAlmostEqual(questDifficulty(case['quest'])['score'], case['score'])

    def test_accelerating_and_linear_curves(self):
        from ..placement.difficulty import enemyDifficulty
        spec = WEIGHTS['enemies']['Skeleton']
        low, middle, high = (enemyDifficulty(spec, n) for n in (50, 100, 150))
        self.assertGreater(high - middle, middle - low)
        self.assertAlmostEqual(middle, 20)
        self.assertEqual(enemyDifficulty(dict(base=10, per_unit=0.1), 250), 35)
        self.assertEqual(enemyDifficulty(dict(base=10, per_unit=0.1, curve='linear'), 250), 35)

    def test_calibration_distinguishes_timed_and_limited_encounters(self):
        def score(enemy, count):
            return questDifficulty(dict(kind='kill', enemy=enemy, count=count))['score']
        self.assertLess(score('Goblin', 100), score('GoblinTank', 100))
        self.assertLess(score('Mummy', 100), score('MummyAncient', 100))
        self.assertLess(score('Ghost', 100), score('GhostRed', 100))
        self.assertGreater(score('GoldenSkeleton', 3), score('Goblin', 100))
        self.assertLess(score('FrogGreen', 3), score('FrogGreen', 6))
        self.assertLess(score('Ent1', 1), score('Ent1', 2))
        self.assertGreater(score('Ent1', 2) - score('Ent1', 1),
                           score('Ent1', 1) - WEIGHTS['enemies']['Ent1']['base'])

    def test_target_alternatives_respect_maps_and_weapon_count_mode(self):
        def score(**fields):
            return questDifficulty(dict(kind='kill', count=100, **fields))['score']
        self.assertEqual(score(enemy='Goblin'), score(enemies=['Goblin', 'Mummy']))
        self.assertLess(score(enemies=['Goblin', 'Skeleton']), score(enemy='Goblin'))
        q = dict(kind='weapon_kill', count=100, enemies=['Goblin', 'Skeleton'])
        self.assertEqual(questDifficulty(dict(q, count_mode='combined')),
                         questDifficulty(dict(q, count_mode='per_target')))
        later = questDifficulty(dict(kind='kill', enemy='FrogBlue', count=3))
        self.assertEqual(later['breakdown']['tiers'], WEIGHTS['tiers']['Forest 2'])
        self.assertFalse(questDifficulty(dict(kind='kill', enemy='FrogBlue', count=3, tiers=['Forest 1']))['available'])

    def test_character_encounters_repeat_in_later_stages(self):
        for enemy, map_name in (('Bush', 'Forest'), ('Bandit', 'Desert')):
            def enemy_score(count, tier):
                return questDifficulty(dict(kind='kill', enemy=enemy, count=count, tiers=[f'{map_name} {tier}']))['breakdown']['enemies']
            self.assertEqual(enemy_score(1, 1), enemy_score(1, 3))
            self.assertLess(enemy_score(3, 3), enemy_score(3, 1))

    def test_miniboss_events_repeat_across_stages(self):
        for enemy, map_name in (('MinibossGolem', 'Forest'), ('MinibossPig', 'Forest'),
                                ('MinibossGolemSand', 'Desert'), ('MinibossScorpion', 'Desert')):
            def enemy_score(count, tier):
                return questDifficulty(dict(kind='kill', enemy=enemy, count=count,
                                             tiers=[f'{map_name} {tier}']))['breakdown']['enemies']
            self.assertEqual(enemy_score(1, 1), enemy_score(1, 3))
            self.assertLess(enemy_score(3, 3), enemy_score(3, 1))
        for enemy in ('Ghostham', 'CalciumDad'):
            from ..placement.difficulty import enemyDifficulty
            score = questDifficulty(dict(kind='kill', enemy=enemy, count=3,
                                          tiers=['Graveyard']))['breakdown']['enemies']
            self.assertAlmostEqual(score, enemyDifficulty(WEIGHTS['enemies'][enemy], 2))

    def test_combined_target_benefit_reflects_alternative_difficulty(self):
        def score(enemies):
            return questDifficulty(dict(kind='kill', count=100, enemies=enemies,
                                         tiers=['Forest 1']))['breakdown']['enemies']
        goblin = score(['Goblin'])
        ordinary = score(['Goblin', 'Skeleton'])
        exceptional = score(['Goblin', 'GhostInvincible'])
        self.assertLess(ordinary, exceptional)
        self.assertLessEqual(exceptional, goblin)
        self.assertGreater(exceptional, goblin * 0.99)

    def test_limited_desert_ghosts_and_all_clears(self):
        def ghost(tier, count):
            return questDifficulty(dict(kind='kill', enemy='GhostRed', count=count, tiers=[tier]))['score']
        self.assertGreater(ghost('Desert 2', 10), ghost('Graveyard', 10))
        self.assertGreater(ghost('Desert 2', 10) - ghost('Desert 2', 1),
                           ghost('Graveyard', 10) - ghost('Graveyard', 1))
        for kind, count in (('open_chest', 46), ('break_pot', 55), ('charge_shrine', 15)):
            with self.subTest(kind=kind):
                counted = questDifficulty(dict(kind=kind, count=count, tiers=['Forest 1']))['score']
                all_clear = questDifficulty(dict(kind=kind, count='all', tiers=['Forest 1']))['score']
                self.assertGreater(all_clear, counted)

    def test_all_clear_reflects_map_object_density(self):
        for kind in ('open_chest', 'break_pot', 'charge_shrine'):
            forest = questDifficulty(dict(kind=kind, count='all', tiers=['Forest 1']))
            grave = questDifficulty(dict(kind=kind, count='all', tiers=['Graveyard']))
            self.assertGreater(grave['breakdown']['objective'], forest['breakdown']['objective'])
            self.assertEqual(questDifficulty(dict(kind=kind, count='all', tiers=['Forest 1', 'Graveyard'])), forest)

    def test_counted_interactables_estimate_extra_runs(self):
        def estimate(count, tier):
            return questDifficulty(dict(kind='break_pot', count=count, tiers=[tier]))
        self.assertEqual(estimate(55, 'Forest 1')['score'], 60)
        self.assertEqual(estimate(110, 'Forest 1')['score'], 135)
        self.assertEqual(estimate(110, 'Forest 1')['details']['interactable_runs'],
                         dict(tier='Forest 1', stage_count=1, baseline_per_run=55,
                              estimated_extra_runs=1, added_score=20))
        self.assertEqual(estimate(110, 'Forest 2')['score'], 130)
        self.assertEqual(estimate(110, 'Graveyard')['breakdown']['objective'], 115 + 20 * (110 / 105 - 1))
        self.assertGreater(estimate(111, 'Forest 1')['score'], estimate(110, 'Forest 1')['score'])

    def test_xp_levels_accelerate_and_multiple_ranks_cost_more(self):
        for kind in ('run_level', 'character_level'):
            def score(level):
                return questDifficulty(dict(kind=kind, level=level))['score']
            with self.subTest(kind=kind):
                self.assertGreater(score(30) - score(20), score(20) - score(10))
        single = questDifficulty(dict(kind='character_level', level=20, amount=1))['score']
        triple = questDifficulty(dict(kind='character_level', level=20, amount=3))['score']
        self.assertGreater(triple, single * 2)

    def test_high_equipment_levels_and_pot_stacks(self):
        for level, expected in ((1, 0), (40, 0), (41, 1), (50, 1), (51, 2),
                                (59, 2), (60, 3), (92, 8), (93, 9), (99, 12)):
            with self.subTest(level=level):
                self.assertEqual(weaponPotCopies(level), expected)
        def score(kind, level):
            return questDifficulty(dict(kind=kind, level=level))['score']
        for kind in ('weapon_level', 'tome_level'):
            self.assertGreater(score(kind, 30) - score(kind, 20), score(kind, 20) - score(kind, 10))
        self.assertGreater(score('weapon_level', 41) - score('weapon_level', 40),
                           score('tome_level', 41) - score('tome_level', 40))
        self.assertGreater(score('weapon_level', 51) - score('weapon_level', 50),
                           score('weapon_level', 50) - score('weapon_level', 49))
        self.assertAlmostEqual(questDifficulty(dict(kind='weapon_level', weapon='Sword', level=50))['score'], 550.2)

    def test_equipment_waits_for_weapons_and_tomes_you_do_not_start_with(self):
        from ..catalog.load import STARTER_WEAPONS
        sword = dict(kind='weapon_level', weapon='Sword', level=1)
        starter = questDifficulty(sword)
        self.assertEqual(starter['details']['equipment']['band'], 'character')
        self.assertAlmostEqual(starter['details']['equipment']['steps'], 10)
        self.assertAlmostEqual(starter['details']['equipment']['added_score'], 60)
        hero = questDifficulty(dict(kind='weapon_level', weapon='HeroSword', level=1))
        self.assertEqual(hero['details']['equipment']['band'], 'item')
        self.assertAlmostEqual(hero['details']['equipment']['steps'], 15.5)
        self.assertGreater(hero['score'], starter['score'])
        self.assertNotIn('equipment', questDifficulty(dict(kind='weapon_level', weapon='any', level=1))['details'])
        held = dict(assignments=dict(STARTER_WEAPONS), starting=['SirOofie'], tome_slots=2)
        self.assertNotIn('equipment', questDifficulty(sword, equipment=held)['details'])
        self.assertNotIn('equipment', questDifficulty(sword, equipment=held, character='SirOofie')['details'])
        locked = questDifficulty(sword, equipment=held, character='Fox')
        self.assertEqual(locked['details']['equipment']['band'], 'item')
        self.assertAlmostEqual(locked['details']['equipment']['steps'], 15.5)
        self.assertGreater(locked['score'], questDifficulty(sword, equipment=held, character='SirOofie')['score'])
        others = dict(assignments=dict(STARTER_WEAPONS), starting=['Fox'], tome_slots=2)
        waiting = questDifficulty(dict(kind='weapon_kill', weapon='Bone', count=10), equipment=others)
        self.assertEqual(waiting['details']['equipment']['band'], 'character')
        self.assertAlmostEqual(waiting['details']['equipment']['steps'], 10.5)
        named = questDifficulty(dict(kind='tome_level', tome='Damage', level=1))
        self.assertEqual(named['details']['equipment']['band'], 'tome')
        self.assertAlmostEqual(named['details']['equipment']['steps'], 12)
        self.assertAlmostEqual(named['details']['equipment']['added_score'], 72)
        either = questDifficulty(dict(kind='tome_level', tomes=['Damage', 'Agility'], level=1))
        self.assertAlmostEqual(either['details']['equipment']['steps'], 8)
        self.assertGreater(named['score'], either['score'])
        self.assertNotIn('equipment', questDifficulty(dict(kind='tome_level', tome='any', level=1))['details'])

    def test_microwave_rarity_uses_normalized_game_weights(self):
        def score(rarities):
            return questDifficulty(dict(kind='blow_microwave', count=1, rarities=rarities))['score']
        self.assertLess(score(['Common']), score(['Rare']))
        self.assertLess(score(['Rare']), score(['Epic']))
        self.assertLess(score(['Epic']), score(['Legendary']))
        self.assertLess(score(['Rare', 'Epic']), score(['Rare']))
        self.assertAlmostEqual(score(['Legendary']), 245.5)

    def test_microwave_rarity_accounts_for_map_and_stages(self):
        def result(tier):
            return questDifficulty(dict(kind='blow_microwave', count=1,
                                         rarities=['Legendary'], tiers=[tier]))
        forest = result('Forest 1')
        self.assertEqual(forest['details']['microwave']['baseline_per_run'], 1.5)
        self.assertEqual(result('Forest 3')['details']['microwave']['baseline_per_run'], 4.5)
        graveyard = result('Graveyard')
        self.assertEqual(graveyard['details']['microwave']['baseline_per_run'], 6)
        self.assertAlmostEqual(graveyard['details']['microwave']['expected_matching_per_run'], .15)
        self.assertLess(graveyard['score'], forest['score'])

    def test_tier_clears_include_each_stage_and_each_requested_run(self):
        def score(tiers, rule='any'):
            return questDifficulty(dict(kind='complete_tier', tiers=tiers, rule=rule))['score']
        self.assertGreater(score(['Forest 3']), score(['Forest 2']))
        self.assertGreater(score(['Forest 2']), score(['Forest 1']))
        self.assertGreater(score(['Forest 1', 'Desert 1'], 'every'), score(['Forest 1']))
        self.assertEqual(score(['Forest 1', 'Desert 3']), score(['Forest 1']))
        from copy import deepcopy
        weights = deepcopy(WEIGHTS)
        weights['tiers']['Forest 1'] = 1000
        q = dict(kind='complete_tier', tiers=['Forest 1', 'Desert 2'])
        self.assertEqual(questDifficulty(q, weights), questDifficulty(dict(q, tiers=['Desert 2']), weights))

    def test_objectives_requiring_victory_account_for_prior_stages(self):
        for tier in ('Forest 1', 'Forest 2', 'Forest 3'):
            with self.subTest(tier=tier):
                clear = questDifficulty(dict(kind='complete_tier', tiers=[tier]))['score']
                swarm = questDifficulty(dict(kind='survive_swarm', seconds=1, tiers=[tier]))['score']
                greed = questDifficulty(dict(kind='greed_shrines', live=True, tiers=[tier]))['score']
                self.assertGreater(swarm, clear)
                self.assertGreater(greed, clear)