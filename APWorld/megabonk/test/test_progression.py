import unittest
from types import SimpleNamespace

from BaseClasses import CollectionState
from Options import OptionError
from test.general import setup_multiworld
from .. import MegabonkWorld
from ..catalog.load import CHARACTERS
from ..catalog.names import characterItem
from ..catalog.quests import normalizeQuests
from ..generation.rules import routeRule, characterBaseline, gateNeeds, rewardExcluded
from ..generation.regions import questTarget
from ..pricing.formula import priceAt


class TestProgression(unittest.TestCase):
    def setUp(self):
        self.multiworld = setup_multiworld(MegabonkWorld, seed=123, options={"quests": normalizeQuests([dict(scope="character", kind="kill", enemy="MinibossPig", count=1)])})
        self.world = self.multiworld.worlds[1]
        self.world.startingWeapons = {name: "Axe" for name in CHARACTERS}
        self.state = CollectionState(self.multiworld)
        # Use explicitly controlled starting inventory in rule tests.
        self.state.prog_items[1].clear()

    def collect(self, *names):
        for name in names:
            self.state.collect(self.world.create_item(name), True)

    def rule(self, kind="kill", character=None, **fields):
        quest = normalizeQuests([dict(scope="global", kind=kind, **fields)])[0]
        return routeRule(self.world, quest, character)

    def test_desert_ghost_requires_calcium_and_second_tier(self):
        rule = self.rule(enemy="Ghost", tiers=["Desert 1", "Desert 2"], combat_logic="expert")
        self.collect("Character - Fox", "Progressive Tier - Desert")
        self.assertFalse(rule(self.state))
        self.collect("Character - Calcium")
        self.assertFalse(rule(self.state))
        self.collect("Progressive Tier - Desert")
        self.assertTrue(rule(self.state))
        with self.assertRaises(OptionError):
            self.rule(enemy="Ghost", tiers=["Desert 2"], character="Fox")

    def test_graveyard_is_independent_of_calcium(self):
        rule = self.rule(enemy="Ghost", tiers=["Desert 2", "Graveyard"], character="Fox", combat_logic="expert")
        self.collect("Character - Fox", "Progressive Tier - Graveyard")
        self.assertTrue(rule(self.state))

    def test_mixed_route_does_not_borrow_easier_loadout(self):
        rule = self.rule("weapon_kill", weapon="Axe", count=1, tiers=["Forest 2", "Desert 1"])
        self.collect("Character - Fox", "Progressive Tier - Forest")
        self.assertFalse(rule(self.state))
        self.collect("Progressive Tier - Desert")
        self.assertTrue(rule(self.state))

    def test_global_loadout_cannot_pool_character_starters(self):
        self.world.startingWeapons.update(Fox="Sword", Calcium="Axe", Ogre="Bow")
        rule = self.rule(enemy="Ent2", tiers=["Forest 2"])
        self.collect("Character - Fox", "Character - Calcium", "Character - Ogre",
                     "Progressive Tier - Forest", "Progressive Tier - Forest", "Shop - Weapon Slot",
                     "Tome - Damage", "Tome - Cooldown")
        self.assertFalse(rule(self.state))
        self.collect("Weapon - Sword", "Weapon - Axe")
        self.assertTrue(rule(self.state))

    def test_nonstarter_weapon_needs_second_slot(self):
        self.world.weaponSlotStart = 1
        rule = self.rule("weapon_kill", weapon="Sword", count=1, character="Fox")
        self.collect("Character - Fox", "Weapon - Sword", "Progressive Tier - Forest")
        self.assertFalse(rule(self.state))
        self.collect("Shop - Weapon Slot")
        self.assertTrue(rule(self.state))

    def test_all_starting_sources_count_once(self):
        world = SimpleNamespace(player=1, characterItems=["Character - Fox", "Character - Calcium", "Character - Ogre"],
            multiworld=SimpleNamespace(precollected_items={1: [
            SimpleNamespace(name="Character - Fox"), SimpleNamespace(name="Character - Calcium")]}),
            options=SimpleNamespace(start_inventory=SimpleNamespace(value={"Character - Fox": 1, "Character - Ogre": 1})))
        self.assertEqual(characterBaseline(world), 3)

    def test_batches_and_prices(self):
        for count in (0, 6, 12, 24, 100):
            needs = gateNeeds(count, 6, 20)
            self.assertEqual(len(needs), count)
            self.assertEqual(needs[:6], [0] * min(count, 6))
            self.assertEqual(needs, sorted(needs))
        self.assertEqual(gateNeeds(12, 6, 20), [0]*6 + [1]*2 + [3]*2 + [6]*2)
        self.assertEqual(gateNeeds(24, 6, 0), [0]*24)
        prices = [priceAt([], None, n) for n in range(15)]
        self.assertEqual(sum(prices[:6]), 38)
        self.assertEqual(sum(prices[:12]), 198)
        self.assertEqual(prices[13:], [50, 50])

    def test_spawn_coverage_and_grind_exclusion(self):
        for enemy in ("Skeleton", "Ghoul", "ArmoredSkeleton", "GoldenSkeleton", "XpSkeleton"):
            self.assertEqual(questTarget(dict(kind="kill", enemy=enemy, tiers=["Graveyard"]))[1], ["Graveyard"])
        self.assertTrue(rewardExcluded(dict(kind="weapon_kill", count=501)))
        self.assertFalse(rewardExcluded(dict(kind="weapon_kill", count=501, progression="allow")))

    def test_quest_progression_toggle_controls_placement(self):
        for mode, allowed in (("allow", True), ("exclude", False)):
            with self.subTest(progression=mode):
                multiworld = setup_multiworld(MegabonkWorld, seed=23, options={
                    "quests": normalizeQuests([dict(
                        scope="global", kind="kill", enemy="Skeleton", count=1,
                        progression=mode,
                    )]),
                })
                quests = [loc for loc in multiworld.get_locations(1)
                          if loc.name.startswith("Quest - ")]
                self.assertEqual(len(quests), 1)
                item = multiworld.worlds[1].create_item("Character - Bandit")
                self.assertTrue(item.advancement)
                self.assertEqual(quests[0].can_fill(
                    CollectionState(multiworld), item, check_access=False), allowed)

    def test_special_ghost_spawn_routes(self):
        self.assertEqual(questTarget(dict(kind="kill", enemy="GhostKing")),
                         ("one", ["Graveyard"]))
        self.assertIn("Forest 1", questTarget(dict(kind="kill", enemy="GhostInvincible"))[1])
        self.assertIn("Graveyard", questTarget(dict(kind="kill", enemy="GhostInvincible"))[1])

    def test_earlier_stage_encounters_exist_on_higher_selected_tiers(self):
        for first, second, map_name in (("Ent1", "Ent2", "Forest"),
                                        ("FrogGreen", "FrogBlue", "Forest"),
                                        ("Pharaoh1", "Pharaoh2", "Desert")):
            with self.subTest(enemy=first):
                self.assertEqual(questTarget(dict(kind="kill", enemy=first))[1],
                                 [f"{map_name} {n}" for n in (1, 2, 3)])
            with self.subTest(enemy=second):
                self.assertEqual(questTarget(dict(kind="kill", enemy=second))[1],
                                 [f"{map_name} {n}" for n in (2, 3)])

    def test_website_templates_have_spawnable_quest_enemies(self):
        import json
        from pathlib import Path
        templates_path = Path(__file__).resolve().parents[3] / "website/src/templates.json"
        if not templates_path.is_file():
            self.skipTest("Website templates are only available in the source checkout")
        for template in json.loads(templates_path.read_text()):
            for quest in template["settings"].get("quests", []):
                if quest.get("kind") != "kill":
                    continue
                with self.subTest(template=template["title"], enemy=quest.get("enemy")):
                    questTarget(quest)

    def test_every_tier_requires_all_routes(self):
        rule = self.rule("complete_tier", rule="every", tiers=["Forest 1", "Desert 1"], combat_logic="expert")
        self.collect("Character - Fox", "Progressive Tier - Forest")
        self.assertFalse(rule(self.state))
        self.collect("Progressive Tier - Desert")
        self.assertTrue(rule(self.state))

    def test_deliberate_low_caps_are_respected(self):
        self.world.weaponSlotMax = 1
        self.world.tomeSlotMax = 1
        rule = self.rule(enemy="Ent3", tiers=["Forest 3"], combat_logic="expert")
        self.collect("Character - Fox", "Progressive Tier - Forest", "Progressive Tier - Forest", "Progressive Tier - Forest")
        self.assertTrue(rule(self.state))

    def test_precollected_tomes_are_logically_counted(self):
        world = setup_multiworld(MegabonkWorld, seed=9, options={
            "quests": normalizeQuests([dict(scope="global", kind="complete_tier", tiers=["Forest 1"])]),
            "forced_items": {"Tome - Damage": 1},
        })
        self.assertTrue(CollectionState(world).has("Tome - Damage", 1))

    def test_zero_spawn_checks_require_upgrade(self):
        world = setup_multiworld(MegabonkWorld, seed=9, options={
            "quests": [], "shop_locations": 3, "archipelago_chests": 0,
            "chest_upgrade_steps": 1,
        })
        state = CollectionState(world)
        starter = next(name for name in CHARACTERS if state.has(characterItem(name), 1))
        loc = world.get_location(f"AP Chest 1 - {starter}", 1)
        self.assertFalse(loc.can_reach(state))
        state.collect(world.worlds[1].create_item("Shop - Archipelago Chest"), True)
        self.assertTrue(loc.can_reach(state))

    def test_forced_chest_upgrade_needs_an_enabled_spawn_step(self):
        options = {
            "quests": [], "shop_locations": 0, "chest_locations": 12, "archipelago_chests": 0,
            "forced_items": {"Shop - Archipelago Chest": 1},
        }
        for steps, extra in ((0, 1), (1, 0)):
            with self.subTest(steps=steps, extra=extra), self.assertRaisesRegex(OptionError, "upgrade step"):
                setup_multiworld(MegabonkWorld, seed=305, options={
                    **options, "chest_upgrade_steps": steps, "chest_upgrade_chests": extra,
                })

        world = setup_multiworld(MegabonkWorld, seed=305, options={
            **options, "chest_upgrade_steps": 1, "chest_upgrade_chests": 1,
        })
        state = CollectionState(world)
        starter = next(name for name in CHARACTERS if state.has(characterItem(name), 1))
        self.assertTrue(world.get_location(f"AP Chest 1 - {starter}", 1).can_reach(state))

    def test_only_starting_quest_can_hold_the_first_spawn_upgrade(self):
        from Fill import distribute_items_restrictive
        world = setup_multiworld(MegabonkWorld, seed=305, options={
            "starting_characters": ["Calcium"], "shop_locations": 0, "chest_locations": 12,
            "archipelago_chests": 0, "chest_upgrade_steps": 1, "fogged_map": "unlock",
            "quests": normalizeQuests([dict(scope="character", kind="kill", enemy="any", count=1,
                                            tiers=["Forest 1"], characters=["Calcium"], progression="allow")]),
        })
        distribute_items_restrictive(world)
        opening = next(loc for loc in world.get_locations(1) if loc.name.startswith("Quest - "))
        self.assertEqual(opening.item.name, "Shop - Archipelago Chest")
        self.assertTrue(world.can_beat_game())

    def test_fixed_seed_multiworld_fills(self):
        from Fill import distribute_items_restrictive
        from worlds.AutoWorld import AutoWorldRegister
        companion = AutoWorldRegister.world_types["Celeste (Open World)"]
        for seed in (11, 22, 33):
            with self.subTest(seed=seed):
                quests = normalizeQuests([
                    dict(scope="character", kind="kill", enemy="Skeleton", count=1),
                    dict(scope="global", kind="kill", enemy="Ghost", count=1),
                    dict(scope="global", kind="complete_tier", tiers=["Forest 2", "Desert 1"]),
                ])
                options = {"quests": quests, "chest_locations": 12 if seed == 11 else 24}
                world = setup_multiworld([MegabonkWorld, companion], seed=seed,
                                         options=[options, options if companion is MegabonkWorld else {}])
                distribute_items_restrictive(world)
                self.assertTrue(world.can_beat_game())
                self.assertFalse(world.get_unfilled_locations())
                spheres = list(world.get_spheres())
                self.assertTrue(all(spheres))