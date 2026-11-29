import unittest
from .generation_cases import generate_case
from ..placement.report import buildReport


class TestGenerationPipeline(unittest.TestCase):
    def test_each_preference_with_calibrated_quest_types(self):
        from ..catalog.quests import normalizeQuests
        quests = normalizeQuests([
            dict(scope='global', kind='kill', enemy='Goblin', count=100),
            dict(scope='global', kind='kill', enemy='GoldenSkeleton', count=3),
            dict(scope='global', kind='kill', enemy='GhostRed', count=10, tiers=['Graveyard']),
            dict(scope='global', kind='kill', enemy='FrogBlue', count=3, tiers=['Forest 3']),
            dict(scope='global', kind='break_pot', count='all'),
            dict(scope='global', kind='charge_shrine', count=10),
            dict(scope='global', kind='blow_microwave', count=1, rarities=['Legendary']),
            dict(scope='global', kind='character_level', level=5, amount=2),
            dict(scope='global', kind='survive_swarm', seconds=30, tiers=['Forest 2']),
        ])
        for preference in ('quests', 'chests', 'both'):
            for index in (8, 9):
                with self.subTest(preference=preference, seed=index):
                    mw = generate_case(index, overrides={'quests': quests, 'reward_preference': preference, 'chest_locations': 24, 'shop_locations': 12})
                    self.assertTrue(buildReport(mw.worlds[1])['goal_attainable'])

    def test_32_full_pipeline_cases(self):
        for index in range(32):
            with self.subTest(index=index):
                mw=generate_case(index, ('solo','megabonk','celeste')[index%3])
                report=buildReport(mw.worlds[1])
                self.assertTrue(report['goal_attainable'])
                self.assertIn('distribution', report)

    def test_reproducible_placements(self):
        def signature():
            mw=generate_case(1)
            return sorted((l.player,l.name,l.item.player,l.item.name) for l in mw.get_filled_locations())
        self.assertEqual(signature(),signature())

    def test_locked_slot_placement_is_preserved(self):
        from ..placement.slots import preferSlotPacing, SLOT_ITEMS
        mw = generate_case(1)
        world = mw.worlds[1]
        source = next(loc for loc in mw.get_filled_locations() if loc.item.name in SLOT_ITEMS)
        source.locked = True
        original = source.item
        preferSlotPacing(world)
        self.assertIs(source.item, original)
        self.assertLessEqual(world.slotPacingStats['attempts'], 128)

    def test_upgrade_targets(self):
        from ..placement.slots import acquisitionSchedule
        from ..placement.simulation import simulate
        from ..catalog.items import PROGRESSIVE_WEAPON_SLOT
        mw = generate_case(1)
        world = mw.worlds[1]
        schedule = acquisitionSchedule(world, simulate(mw), PROGRESSIVE_WEAPON_SLOT, 1, 4)
        self.assertEqual([target for _,target,_ in schedule], [0.25,0.5,0.75])

    def test_report_renderer(self):
        import io
        from ..placement.report import writeReport
        mw = generate_case(2)
        report = buildReport(mw.worlds[1])
        out = io.StringIO()
        writeReport(report, out)
        text = out.getvalue()
        self.assertIn('Starting equipment:', text)
        self.assertIn('Unlocks (wave 0', text)
        self.assertIn('Slot upgrade estimates', text)
        self.assertIn('alternative routes may also exist', text)