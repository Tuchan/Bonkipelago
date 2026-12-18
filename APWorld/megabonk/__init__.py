from collections import Counter

from BaseClasses import Item, ItemClassification, Location, MultiWorld, Tutorial
from worlds.AutoWorld import WebWorld, World

from .catalog.items import filler_item_names, item_name_to_id, item_table, rewardNames
from .catalog.locations import location_name_to_id, publishLocations
from .generation.early import prepareEarly
from .generation.pool import configuredRewards, createItems
from .generation.regions import createRegions
from .generation.rules import LOGIC_VERSION, ORDINARY_CHEST_PRICE, applyQuestProgress, setRules
from .generation.updates import warnAboutApworldUpdate
from .options import GoalLevelMode, GoalStageMode, GoalTrack, GoalWinMode, MegabonkOptions
from .placement.report import buildReport, writeReport
from .placement.rewards import preferRewards
from .placement.shops import preferMiddleShopRewards
from .placement.simulation import validateWorld
from .placement.slots import preferSlotPacing
from .pricing.offers import shopOfferData


class MegabonkItem(Item):
    game: str = "Megabonk"

class MegabonkLocation(Location):
    game: str = "Megabonk"

class MegabonkWebWorld(WebWorld):
    theme = "dirt"
    tutorials = [
        Tutorial(
            tutorial_name="Setup Guide",
            description="Setup instructions are on the Bonkipelago wiki.",
            language="English",
            file_name="en_Megabonk.md",
            link="guide/en",
            authors=["Tuchan"],
        )
    ]

class MegabonkWorld(World):
    """Smash your way through endless waves of enemies and grow absurdly powerful! Grab loot, level up, unlock characters and upgrade to create unique and crazy builds as you fend off hordes of creatures!"""

    game = "Megabonk"
    origin_region_name = "Menu"
    topology_present = True
    web = MegabonkWebWorld()
    options_dataclass = MegabonkOptions
    options: MegabonkOptions
    item_name_to_id = item_name_to_id
    location_name_to_id = location_name_to_id

    def generate_early(self) -> None:
        prepareEarly(self)

    @classmethod
    def stage_generate_early(cls, multiworld: MultiWorld) -> None:
        warnAboutApworldUpdate(cls.world_version)

    def create_regions(self) -> None:
        createRegions(self, MegabonkLocation)
        applyQuestProgress(self)

    def create_items(self) -> None:
        createItems(self)

    def set_rules(self) -> None:
        setRules(self)

    def post_fill(self) -> None:
        preferSlotPacing(self)
        preferMiddleShopRewards(self)
        preferRewards(self)

    def finalize_multiworld(self) -> None:
        validateWorld(self)

    def modify_multidata(self, multidata) -> None:
        publishLocations(self, multidata)

    def write_spoiler(self, spoiler_handle) -> None:
        if getattr(self, "gatesCollapsed", False):
            spoiler_handle.write(
                "\nCharacter unlock gates collapsed because every character starts unlocked.\n"
            )

    def write_spoiler_end(self, spoiler_handle) -> None:
        writeReport(buildReport(self), spoiler_handle)

    def fill_slot_data(self) -> dict:
        data = self.options.as_dict(
            "map_progression",
            "map_gate",
            "map_desert_progress",
            "map_graveyard_progress",
            "map_desert_characters",
            "map_graveyard_characters",
            "fogged_map",
            "fog_vision",
            "fog_steps",
            "enabled_characters",
            "character_completion",
            "character_completion_quests",
            "character_completion_chests",
            "starting_characters",
            "starting_character_count",
            "starting_items",
            "starting_item_mode",
            "starting_item_count",
            "starting_item_common",
            "starting_item_rare",
            "starting_item_epic",
            "starting_item_legendary",
            "item_stack_caps",
            "run_start_items",
            "run_start_item_timing",
            "run_start_common",
            "run_start_rare",
            "run_start_epic",
            "run_start_legendary",
            "randomize_character_weapons",
            "starting_weapon_slots",
            "max_weapon_slots",
            "starting_tome_slots",
            "max_tome_slots",
            "goal_characters",
            "goal_character_percent",
            "goal_character_amount",
            "goal_character_list",
            "goal_track",
            "goal_checks",
            "goal_items",
            "goal_progress",
            "goal_stage_mode",
            "goal_stage_wins",
            "goal_forest_tier_1",
            "goal_forest_tier_2",
            "goal_forest_tier_3",
            "goal_desert_tier_1",
            "goal_desert_tier_2",
            "goal_desert_tier_3",
            "goal_graveyard_wins",
            "goal_win_mode",
            "goal_character_wins",
            "goal_wins",
            "goal_level_mode",
            "goal_character_levels",
            "goal_levels",
            "quests",
            "powerups",
            "shrine_randomization",
            "moai_unlock",
            "balance_shrine",
            "shady_guys",
            "microwave",
            "pots",
            "tumbleweed_unlock",
            "chests",
            "crypt_unlock",
            "chest_silver_prices",
            "chest_silver_formula",
            "archipelago_chests",
            "shop_refresh_max",
            "shop_skip_max",
            "shop_banish_max",
            "shop_names",
            "chest_upgrade_steps",
            "chest_upgrade_chests",
            "chest_upgrade_discount",
            "difficulty_shrines",
            "succ_shrine",
            "traps_enabled",
            "traps",
            "skins_in_pool",
            "hats_in_pool",
            "reward_gold_amount",
            "reward_gold_variance",
            "reward_silver_amount",
            "reward_silver_variance",
            "reward_gold_mode",
            "reward_gold_percent",
            "reward_silver_mode",
            "reward_silver_percent",
            "death_link_deaths",
            "death_link_message",
            "death_link_reset_on_receive",
            "death_link_forced_death",
        )
        data["starting_weapons"] = self.startingWeapons
        data["map_progress_items"] = self.mapProgressItems
        data["logic_version"] = LOGIC_VERSION
        data["character_baseline"] = self.characterBaseline
        data["chest_extra"] = list(self.chestExtra)
        data["ordinary_chest_price"] = ORDINARY_CHEST_PRICE
        data["goal_item_total"] = self.goalItemTotal
        data["goal_check_total"] = self.goalCheckTotal
        data["quests"] = self.quests
        data["shop_offers"] = shopOfferData(self)
        recipients = self.multiworld.get_player_groups(self.player) | {self.player}
        counts = Counter(
            location.item.name for location in self.multiworld.get_filled_locations()
            if isinstance(location.address, int) and location.item.player in recipients
        )
        counts.update(item.name for item in self.multiworld.precollected_items[self.player] if item.code is not None)
        data["unlock_item_counts"] = dict(sorted(counts.items()))
        return data

    cosmeticNames = filler_item_names
    replacedCosmetics = frozenset()

    def get_filler_item_name(self) -> str:
        name = self.random.choice(self.cosmeticNames)
        if name in self.replacedCosmetics:
            return self.random.choice(configuredRewards(self) or rewardNames)
        return name

    def progressiveCount(self, name: str) -> int:
        from .generation.pool import progressiveCount
        return progressiveCount(self, name)

    def shopOfferData(self) -> list[dict]:
        return shopOfferData(self)

    def priceKind(self, item) -> str:
        from .pricing.offers import priceKind
        return priceKind(item)

    def offerSquares(self, item) -> int:
        from .pricing.offers import offerSquares
        return offerSquares(self, item)

    def create_item(self, name: str) -> MegabonkItem:
        data = item_table[name]
        classification = data["classification"]
        if name.startswith("Tome - ") and getattr(self, "promoteTomes", True):
            classification = ItemClassification.progression
        return MegabonkItem(name, classification, data["id"], self.player)

    def clientGoal(self) -> bool:
        if self.options.goal_track.value != GoalTrack.option_off:
            return True
        stage_mode = self.options.goal_stage_mode.value
        if stage_mode in (GoalStageMode.option_overall, GoalStageMode.option_total):
            if int(self.options.goal_stage_wins.value) > 0:
                return True
        elif stage_mode == GoalStageMode.option_per_tier and any(
            int(getattr(self.options, name).value) > 0
            for name in (
                "goal_forest_tier_1",
                "goal_forest_tier_2",
                "goal_forest_tier_3",
                "goal_desert_tier_1",
                "goal_desert_tier_2",
                "goal_desert_tier_3",
                "goal_graveyard_wins",
            )
        ):
            return True
        win_mode = self.options.goal_win_mode.value
        if win_mode == GoalWinMode.option_each_character:
            if int(self.options.goal_character_wins.value) > 0:
                return True
        elif win_mode == GoalWinMode.option_per_character and any(
            int(count) > 0 for count in self.options.goal_wins.value.values()
        ):
            return True
        level_mode = self.options.goal_level_mode.value
        if level_mode == GoalLevelMode.option_each_character:
            if int(self.options.goal_character_levels.value) > 0:
                return True
        elif level_mode == GoalLevelMode.option_per_character and any(
            int(count) > 0 for count in self.options.goal_levels.value.values()
        ):
            return True
        return False

    def characterGoalNeed(self) -> int:
        from .generation.goals import characterGoalNeed
        return characterGoalNeed(self)
