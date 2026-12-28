from dataclasses import dataclass
from Options import Choice, DefaultOnToggle, FreeText, OptionDict, OptionError, OptionList, PerGameCommonOptions, Range, Toggle, Visibility

from .catalog.items import LEGACY_STARTING_SLOT_NAMES, item_table
from .catalog.ids import CHESTS_PER_CHARACTER_LIMIT, SHOP_LOCATION_LIMIT
from .catalog.load import (
    CHARACTERS,
    ITEM_RARITIES,
    POWERUP_DEFAULTS,
    QUEST_TIERS,
    TRAP_SPECS,
    normalizePowerups,
    normalizeTraps,
)
from .catalog.quests import normalizeQuests
from .pricing.formula import DEFAULT_FORMULA, MAX_PRICES, FormulaError, checkFormula, wholePrice

DEFAULT_STARTING_RARITIES = ("common", "rare", "epic")


class YamlEditorWarning(FreeText):
    """Use the Bonkipelago YAML Creator to configure your YAML.
    We only provide support for files configured through that site.
    """
    display_name = "!! USE THE BONKIPELAGO YAML CREATOR !! Use https://bonkipelago.tuchan.fun/ to edit your YAML. Editing this here is a mistake. Support will not be given."
    default = "https://bonkipelago.tuchan.fun/"


class DeathLinkDeaths(Range):
    display_name = "Death Link Deaths"
    range_start = 0
    range_end = 9999
    default = 0


class DeathLinkMessage(FreeText):
    display_name = "Death Link Message"
    default = "{player} is ded, maybe him skill issue?"


class DeathLinkResetOnReceive(DefaultOnToggle):
    display_name = "Death Link Reset On Receive"


class FoggedMap(Choice):
    display_name = "Fogged Map"
    option_off = 0
    option_unlock = 1
    option_progressive = 2
    default = 1

    @classmethod
    def from_text(cls, text: str) -> "FoggedMap":
        key = text.lower()
        if key in {"on", "true", "yes", "enabled"}:
            text = "unlock"
        elif key in {"false", "none", "null", "no", "disabled"}:
            text = "off"
        return super().from_text(text)


class FogVision(Range):
    display_name = "Fog Vision"
    range_start = 25
    range_end = 200
    default = 60


class FogSteps(Range):
    display_name = "Fog Steps"
    range_start = 2
    range_end = 5
    default = 5


class MapProgression(Choice):
    display_name = "Map Progression"
    option_progressive_tiers = 1
    option_map_unlocks = 2
    default = option_progressive_tiers


class MapGate(Choice):
    display_name = "Map Gate"
    option_none = 0
    option_items = 1
    option_progress = 2
    option_characters = 3
    option_items_progress = 4
    option_items_characters = 5
    option_progress_characters = 6
    option_all = 7
    default = option_items


class MapDesertProgress(Range):
    display_name = "Desert Progress"
    range_start = 0
    range_end = 100
    default = 20


class MapGraveyardProgress(Range):
    display_name = "Graveyard Progress"
    range_start = 0
    range_end = 100
    default = 40


class MapDesertCharacters(Range):
    display_name = "Desert Characters"
    range_start = 0
    range_end = len(CHARACTERS)
    default = 3


class MapGraveyardCharacters(MapDesertCharacters):
    display_name = "Graveyard Characters"
    default = 6


class RewardPreference(Choice):
    display_name = "Reward Preference"
    option_both = 0
    option_quests = 1
    option_chests = 2
    default = 0


class Quests(OptionList):
    display_name = "Quests"
    default = (
        {
            "scope": "character",
            "kind": "kill",
            "enemy": "MinibossPig",
            "count": 1,
        },
    )

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        try:
            self.value = normalizeQuests(self.value)
        except ValueError as error:
            raise OptionError(str(error)) from error


class EnabledCharacters(OptionList):
    display_name = "Enabled Characters"
    default = tuple(CHARACTERS)

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        values = []
        for entry in self.value:
            name = str(entry).strip()
            if name not in CHARACTERS:
                raise OptionError(f"Unknown character {name!r} in {self.display_name}")
            if name not in values:
                values.append(name)
        if not values:
            raise OptionError(f"Pick at least one character in {self.display_name}")
        self.value = values


class CharacterCompletion(Choice):
    display_name = "Character Completion"
    option_off = 0
    option_quests = 1
    option_chests = 2
    option_both = 3
    default = 0


class CharacterCompletionQuests(Range):
    display_name = "Character Quests Required (%)"
    range_start = 1
    range_end = 100
    default = 80


class CharacterCompletionChests(Range):
    display_name = "Character Chest Checks Required (%)"
    range_start = 1
    range_end = 100
    default = 80


class StartingCharacters(EnabledCharacters):
    display_name = "Starting Characters"


class StartingCharacterCount(Range):
    display_name = "Starting Character Count"
    range_start = 1
    range_end = len(CHARACTERS)
    default = 1


class StartingItems(OptionList):
    display_name = "Starting Items"
    default = tuple(
        name for name, rarity in ITEM_RARITIES.items() if rarity in DEFAULT_STARTING_RARITIES
    )

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        values = []
        for entry in self.value:
            name = str(entry).strip()
            if name not in ITEM_RARITIES:
                raise OptionError(f"Unknown starting item {name!r}")
            if name not in values:
                values.append(name)
        if not values:
            raise OptionError("Pick at least one starting item")
        self.value = values


class StartingItemCount(Range):
    display_name = "Starting Item Count"
    range_start = 1
    range_end = len(ITEM_RARITIES)
    default = 1


def raritySize(rarity: str) -> int:
    return sum(1 for value in ITEM_RARITIES.values() if value == rarity)


class StartingItemMode(Choice):
    display_name = "Starting Item Mode"
    option_all = 0
    option_rarity = 1
    default = 0


class StartingItemCommon(Range):
    display_name = "Starting Item Common"
    range_start = 0
    range_end = raritySize("common")
    default = 0


class StartingItemRare(Range):
    display_name = "Starting Item Rare"
    range_start = 0
    range_end = raritySize("rare")
    default = 0


class StartingItemEpic(Range):
    display_name = "Starting Item Epic"
    range_start = 0
    range_end = raritySize("epic")
    default = 0


class StartingItemLegendary(Range):
    display_name = "Starting Item Legendary"
    range_start = 0
    range_end = raritySize("legendary")
    default = 0


class ItemStackCaps(DefaultOnToggle):
    display_name = "Item Stack Caps"


class RunStartItems(Toggle):
    display_name = "Run Start Items"


class RunStartItemTiming(Choice):
    display_name = "Run Start Item Timing"
    option_per_tier = 0
    option_once_per_run = 1
    default = 0


class RunStartCommon(Range):
    display_name = "Run Start Common"
    range_start = 0
    range_end = 99
    default = 0


class RunStartRare(Range):
    display_name = "Run Start Rare"
    range_start = 0
    range_end = 99
    default = 0


class RunStartEpic(Range):
    display_name = "Run Start Epic"
    range_start = 0
    range_end = 99
    default = 0


class RunStartLegendary(Range):
    display_name = "Run Start Legendary"
    range_start = 0
    range_end = 99
    default = 0


class RandomizeCharacterWeapons(Choice):
    display_name = "Randomize Character Weapons"
    option_off = 0
    option_vanilla = 1
    option_all_weapons = 2
    default = 1

    @classmethod
    def from_text(cls, text: str) -> "RandomizeCharacterWeapons":
        key = text.lower()
        if key in {"on", "1", "true", "yes", "enabled"}:
            text = "vanilla"
        elif key in {"0", "false", "none", "null", "no", "disabled"}:
            text = "off"
        return super().from_text(text)


class StartingWeaponSlots(Range):
    display_name = "Starting Weapon Slots"
    range_start = 1
    range_end = 7
    default = 2


class MaxWeaponSlots(Range):
    display_name = "Maximum Weapon Slots"
    range_start = 1
    range_end = 7
    default = 4


class StartingTomeSlots(Range):
    display_name = "Starting Tome Slots"
    range_start = 1
    range_end = 7
    default = 2


class MaxTomeSlots(Range):
    display_name = "Maximum Tome Slots"
    range_start = 1
    range_end = 7
    default = 4


class Powerups(OptionDict):
    display_name = "Powerups"
    default = dict(POWERUP_DEFAULTS)
    valid_keys = frozenset(POWERUP_DEFAULTS)

    def verify(self, world, player_name: str, plando_options) -> None:
        self.verify_keys()
        try:
            self.value = normalizePowerups(self.value)
        except ValueError as error:
            raise OptionError(str(error)) from error


class TrapsEnabled(Toggle):
    display_name = "Traps"


class Traps(OptionDict):
    display_name = "Trap Settings"
    default = {}
    valid_keys = frozenset(TRAP_SPECS)

    def verify(self, world, player_name: str, plando_options) -> None:
        self.verify_keys()
        try:
            self.value = normalizeTraps(self.value)
        except ValueError as error:
            raise OptionError(str(error)) from error


class GoalCharacters(Choice):
    display_name = "Unlock Characters"
    option_off = 0
    option_all = 1
    option_percent = 2
    option_amount = 3
    option_specific = 4
    default = 1

    @classmethod
    def from_text(cls, text: str) -> "GoalCharacters":
        key = text.lower()
        if key in {"on", "true", "yes", "enabled"}:
            text = "all"
        elif key in {"false", "none", "null", "no", "disabled"}:
            text = "off"
        return super().from_text(text)


class GoalCharacterPercent(Range):
    display_name = "Character Goal Percent"
    range_start = 1
    range_end = 100
    default = 50


class GoalCharacterCount(Range):
    display_name = "Character Goal Amount"
    range_start = 1
    range_end = len(CHARACTERS)
    default = 10


class GoalCharacterList(OptionList):
    display_name = "Character Goal List"
    default = ()

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        values = []
        for entry in self.value:
            name = str(entry).strip()
            if name not in CHARACTERS:
                raise OptionError(f"Unknown character {name!r}")
            if name not in values:
                values.append(name)
        self.value = values


class GoalTrack(Choice):
    display_name = "Checks and Items"
    option_off = 0
    option_separate = 1
    option_progress = 2
    default = 0


class GoalChecks(Range):
    display_name = "Goal Checks"
    range_start = 1
    range_end = 100
    default = 50


class GoalItems(Range):
    display_name = "Goal Items"
    range_start = 1
    range_end = 100
    default = 50


class GoalProgress(Range):
    display_name = "Goal Progress"
    range_start = 1
    range_end = 100
    default = 50


class GoalStageMode(Choice):
    display_name = "Goal Stage Mode"
    option_overall = 0
    option_per_tier = 1
    option_off = 2
    option_total = 3
    default = 0


class GoalStageTier(OptionList):
    display_name = "Tiers for Stage Wins"
    default = tuple(QUEST_TIERS)

    @classmethod
    def from_any(cls, data):
        if isinstance(data, str):
            if data == "any":
                return cls(cls.default)
            data = [data]
        if not isinstance(data, (list, tuple)) or not data:
            raise OptionError(f"Select at least one tier in {cls.display_name}")
        selected = set()
        for entry in data:
            tier = str(entry).strip().replace("_", " ").title()
            if tier not in QUEST_TIERS:
                raise OptionError(f"Unknown tier {entry!r} in {cls.display_name}")
            selected.add(tier)
        return cls([tier for tier in QUEST_TIERS if tier in selected])


class GoalWinTier(GoalStageTier):
    display_name = "Tiers for Character Wins"


class GoalStageUnique(Toggle):
    display_name = "One Win per Character for Stage Wins"


class GoalStageWins(Range):
    display_name = "Goal Stage Wins"
    range_start = 0
    range_end = 999
    default = 0


class GoalTierWins(Range):
    display_name = "Goal Tier Wins"
    range_start = 0
    range_end = 999
    default = 0


class GoalWinMode(Choice):
    display_name = "Goal Win Mode"
    option_each_character = 0
    alias_every_character = 0
    option_per_character = 1
    option_off = 2
    option_any_characters = 3
    default = 0


class GoalWinSize(Range):
    display_name = "Different Characters to Win With"
    range_start = 1
    range_end = len(CHARACTERS)
    default = 5


class GoalWinTarget(Range):
    display_name = "Wins per Chosen Character"
    range_start = 1
    range_end = 999
    default = 1


class GoalCharacterTierWins(OptionDict):
    display_name = "Character Wins by Tier"
    valid_keys = frozenset(QUEST_TIERS)
    default = {}

    @classmethod
    def from_any(cls, data):
        if not isinstance(data, dict):
            raise OptionError("goal_tier_wins must map tiers to character win counts")
        targets = {}
        for tier, counts in data.items():
            if tier not in QUEST_TIERS or not isinstance(counts, dict):
                raise OptionError(f"Expected a known tier and character win counts, got {tier!r}")
            for character, count in counts.items():
                if character not in CHARACTERS:
                    raise OptionError(f"Unknown character {character!r} in {tier} wins")
                if type(count) is not int or not 0 <= count <= 999:
                    raise OptionError(f"{tier} wins for {character} must be an integer from 0 to 999")
                if count:
                    targets.setdefault(tier, {})[character] = count
        return cls(targets)


class GoalLevelMode(GoalWinMode):
    display_name = "Goal Rank Mode"


class GoalLevelSize(GoalWinSize):
    display_name = "Different Characters to Rank Up"


class GoalLevelTarget(GoalWinTarget):
    display_name = "Required Character Rank"
    default = 20


class GoalCharacterAmount(Range):
    display_name = "Goal Character Amount"
    range_start = 0
    range_end = 999
    default = 0


def characterCounts(raw) -> dict[str, int]:
    if raw is None:
        raw = {}
    if not isinstance(raw, dict):
        raise ValueError("character counts must be a mapping")
    cleaned = {name: 0 for name in CHARACTERS}
    for key, value in raw.items():
        name = str(key)
        if name not in cleaned:
            raise ValueError(f"Unknown character {name!r}")
        if isinstance(value, bool):
            raise ValueError(f"{name} count must be a number")
        try:
            number = int(value)
        except (TypeError, ValueError) as error:
            raise ValueError(f"{name} count must be a number") from error
        if number < 0 or number > 999:
            raise ValueError(f"{name} count must be from 0 to 999")
        cleaned[name] = number
    return cleaned


class GoalWins(OptionDict):
    display_name = "Character Win Counts"
    default = {}
    valid_keys = frozenset(CHARACTERS)

    def verify(self, world, player_name: str, plando_options) -> None:
        self.verify_keys()
        try:
            self.value = characterCounts(self.value)
        except ValueError as error:
            raise OptionError(str(error)) from error


class GoalLevels(OptionDict):
    display_name = "Character Rank Counts"
    default = {}
    valid_keys = frozenset(CHARACTERS)

    def verify(self, world, player_name: str, plando_options) -> None:
        self.verify_keys()
        try:
            self.value = characterCounts(self.value)
        except ValueError as error:
            raise OptionError(str(error)) from error


class ShrineRandomization(Choice):
    display_name = "Shrine Randomization"
    option_off = 0
    option_charge = 1
    option_charge_and_stats = 2
    default = 0


class MoaiUnlock(Toggle):
    display_name = "Moai Unlock"


class BalanceShrineUnlock(Toggle):
    display_name = "Balance Shrine Unlock"


class ShadyGuys(Choice):
    display_name = "Shady Guys"
    option_off = 0
    option_unlock = 1
    option_rarities = 2
    default = 0


class SuccShrineUnlock(Toggle):
    display_name = "Shrine of Succ"


class Microwave(Choice):
    display_name = "Microwave"
    option_off = 0
    option_unlock = 1
    option_tiers = 2
    default = 0


class Pots(Choice):
    display_name = "Pots"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class TumbleweedUnlock(DefaultOnToggle):
    display_name = "Tumbleweed Unlock"


class Chests(Choice):
    display_name = "Chests"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class CryptUnlock(Toggle):
    display_name = "Crypt Unlock"


class ChestSilverPrices(OptionList):
    display_name = "Chest Silver Prices"
    default = ()

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        if len(self.value) > MAX_PRICES:
            raise OptionError("Chest silver prices can list at most 100 openings")
        cleaned = []
        try:
            for entry in self.value:
                cleaned.append(wholePrice(entry))
        except FormulaError as error:
            raise OptionError(str(error)) from error
        self.value = cleaned


class ChestSilverFormula(FreeText):
    display_name = "Chest Silver Formula"
    default = DEFAULT_FORMULA

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        try:
            self.value = checkFormula(self.value)
        except FormulaError as error:
            raise OptionError(str(error)) from error


class ArchipelagoChests(Range):
    display_name = "Archipelago Chests"
    range_start = 0
    range_end = 10
    default = 3


class ChestUpgradeSteps(Range):
    display_name = "Chest Upgrade Steps"
    range_start = 0
    range_end = 20
    default = 0


class ChestUpgradeChests(Range):
    display_name = "Chest Upgrade Chests"
    range_start = 0
    range_end = 20
    default = 1


class ChestUpgradeDiscount(Range):
    display_name = "Chest Upgrade Discount"
    range_start = 0
    range_end = 100
    default = 5


class ChestLocations(Range):
    display_name = "Chests per Character"
    range_start = 0
    range_end = CHESTS_PER_CHARACTER_LIMIT
    default = 12


class ShopRefreshMax(Range):
    display_name = "Refresh Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopSkipMax(Range):
    display_name = "Skip Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopBanishMax(Range):
    display_name = "Banish Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopLocations(Range):
    display_name = "Shop Locations"
    range_start = 0
    range_end = SHOP_LOCATION_LIMIT
    default = 0


class ShopCharacterRequirements(DefaultOnToggle):
    display_name = "Shop Character Requirements"


class ShopPrice(Range):
    range_start = 0
    range_end = 9999
    default = 0


class ShopPriceProgression(ShopPrice):
    display_name = "Shop Price Progression"
    default = 120


class ShopPriceUseful(ShopPrice):
    display_name = "Shop Price Useful"
    default = 70


class ShopPriceFiller(ShopPrice):
    display_name = "Shop Price Filler"
    default = 35


class ShopPriceTrap(ShopPrice):
    display_name = "Shop Price Trap"
    visibility = Visibility.none
    default = 35


class ShopPriceVariance(Range):
    display_name = "Shop Price Variance"
    range_start = 0
    range_end = 999
    default = 15


class SkinsInPool(DefaultOnToggle):
    display_name = "Skins in Item Pool"


class HatsInPool(DefaultOnToggle):
    display_name = "Hats in Item Pool"


class RewardCount(Range):
    range_start = 0
    range_end = 500
    default = 0


class RewardChest(RewardCount):
    display_name = "Reward Chest"


class RewardMoai(RewardCount):
    display_name = "Reward Moai"


class RewardShrine(RewardCount):
    display_name = "Reward Shrine"


class RewardGold(RewardCount):
    display_name = "Reward Gold"


class RewardSilver(RewardCount):
    display_name = "Reward Silver"


class RewardAmount(Range):
    range_start = 0
    range_end = 99999
    default = 100


class RewardVariance(RewardAmount):
    default = 0


class RewardGoldAmount(RewardAmount):
    display_name = "Gold Reward Amount"
    default = 200


class RewardGoldVariance(RewardVariance):
    display_name = "Gold Reward Variance"


class RewardSilverAmount(RewardAmount):
    display_name = "Silver Reward Amount"
    default = 20


class RewardSilverVariance(RewardVariance):
    display_name = "Silver Reward Variance"


class RewardCurrencyMode(Choice):
    option_fixed = 0
    option_chest_price = 1
    default = 0


class RewardGoldMode(RewardCurrencyMode):
    display_name = "Gold Reward Mode"


class RewardSilverMode(RewardCurrencyMode):
    display_name = "Silver Reward Mode"


class RewardPercent(Range):
    range_start = 0
    range_end = 1000
    default = 100


class RewardGoldPercent(RewardPercent):
    display_name = "Gold Reward Chest Price Percent"


class RewardSilverPercent(RewardPercent):
    display_name = "Silver Reward Chest Price Percent"


class ShopNames(Choice):
    display_name = "Shop Names"
    option_off = 0
    option_both = 1
    option_slot = 2
    alias_on = 1
    default = 0


class DifficultyShrines(Choice):
    display_name = "Difficulty Shrines"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class ForcedItems(OptionDict):
    display_name = "Forced Items"
    default = {}

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        cleaned = {}
        for name, count in self.value.items():
            item_name = str(name).strip()
            item_name = LEGACY_STARTING_SLOT_NAMES.get(item_name, item_name)
            if item_name not in item_table:
                raise OptionError(f"Unknown forced item {item_name!r}")
            try:
                copies = int(count)
            except (TypeError, ValueError):
                raise OptionError(f"Forced item {item_name!r} needs a count") from None
            if copies < 1 or copies > 999:
                raise OptionError(f"Forced item {item_name!r} count must be from 1 to 999")
            cleaned[item_name] = cleaned.get(item_name, 0) + copies
        for item_name, copies in cleaned.items():
            if copies > 999:
                raise OptionError(f"Forced item {item_name!r} count must be from 1 to 999")
        self.value = cleaned


class DeathLinkForcedDeath(Toggle):
    display_name = "Death Link Forced Death"


@dataclass
class MegabonkOptions(PerGameCommonOptions):
    yaml_editor_warning: YamlEditorWarning
    map_progression: MapProgression
    map_desert_characters: MapDesertCharacters
    map_graveyard_characters: MapGraveyardCharacters
    map_gate: MapGate
    map_desert_progress: MapDesertProgress
    map_graveyard_progress: MapGraveyardProgress
    fogged_map: FoggedMap
    fog_vision: FogVision
    fog_steps: FogSteps
    enabled_characters: EnabledCharacters
    character_completion: CharacterCompletion
    character_completion_quests: CharacterCompletionQuests
    character_completion_chests: CharacterCompletionChests
    starting_characters: StartingCharacters
    starting_character_count: StartingCharacterCount
    starting_items: StartingItems
    starting_item_mode: StartingItemMode
    starting_item_count: StartingItemCount
    starting_item_common: StartingItemCommon
    starting_item_rare: StartingItemRare
    starting_item_epic: StartingItemEpic
    starting_item_legendary: StartingItemLegendary
    item_stack_caps: ItemStackCaps
    run_start_items: RunStartItems
    run_start_item_timing: RunStartItemTiming
    run_start_common: RunStartCommon
    run_start_rare: RunStartRare
    run_start_epic: RunStartEpic
    run_start_legendary: RunStartLegendary
    randomize_character_weapons: RandomizeCharacterWeapons
    starting_weapon_slots: StartingWeaponSlots
    max_weapon_slots: MaxWeaponSlots
    starting_tome_slots: StartingTomeSlots
    max_tome_slots: MaxTomeSlots
    goal_characters: GoalCharacters
    goal_character_percent: GoalCharacterPercent
    goal_character_amount: GoalCharacterCount
    goal_character_list: GoalCharacterList
    goal_track: GoalTrack
    goal_checks: GoalChecks
    goal_items: GoalItems
    goal_progress: GoalProgress
    goal_stage_mode: GoalStageMode
    goal_stage_tier: GoalStageTier
    goal_stage_unique: GoalStageUnique
    goal_stage_wins: GoalStageWins
    goal_forest_tier_1: GoalTierWins
    goal_forest_tier_2: GoalTierWins
    goal_forest_tier_3: GoalTierWins
    goal_desert_tier_1: GoalTierWins
    goal_desert_tier_2: GoalTierWins
    goal_desert_tier_3: GoalTierWins
    goal_graveyard_wins: GoalTierWins
    goal_win_mode: GoalWinMode
    goal_win_tier: GoalWinTier
    goal_win_size: GoalWinSize
    goal_win_target: GoalWinTarget
    goal_tier_wins: GoalCharacterTierWins
    goal_character_wins: GoalCharacterAmount
    goal_wins: GoalWins
    goal_level_mode: GoalLevelMode
    goal_level_size: GoalLevelSize
    goal_level_target: GoalLevelTarget
    goal_character_levels: GoalCharacterAmount
    goal_levels: GoalLevels
    reward_preference: RewardPreference
    quests: Quests
    forced_items: ForcedItems
    powerups: Powerups
    shrine_randomization: ShrineRandomization
    moai_unlock: MoaiUnlock
    balance_shrine: BalanceShrineUnlock
    shady_guys: ShadyGuys
    microwave: Microwave
    pots: Pots
    tumbleweed_unlock: TumbleweedUnlock
    chests: Chests
    crypt_unlock: CryptUnlock
    chest_silver_prices: ChestSilverPrices
    chest_silver_formula: ChestSilverFormula
    archipelago_chests: ArchipelagoChests
    chest_locations: ChestLocations
    shop_refresh_max: ShopRefreshMax
    shop_skip_max: ShopSkipMax
    shop_banish_max: ShopBanishMax
    shop_locations: ShopLocations
    shop_character_requirements: ShopCharacterRequirements
    shop_price_progression: ShopPriceProgression
    shop_price_useful: ShopPriceUseful
    shop_price_filler: ShopPriceFiller
    shop_price_trap: ShopPriceTrap
    shop_price_variance: ShopPriceVariance
    shop_names: ShopNames
    chest_upgrade_steps: ChestUpgradeSteps
    chest_upgrade_chests: ChestUpgradeChests
    chest_upgrade_discount: ChestUpgradeDiscount
    skins_in_pool: SkinsInPool
    hats_in_pool: HatsInPool
    reward_chest: RewardChest
    reward_moai: RewardMoai
    reward_shrine: RewardShrine
    reward_gold: RewardGold
    reward_silver: RewardSilver
    reward_gold_amount: RewardGoldAmount
    reward_gold_variance: RewardGoldVariance
    reward_silver_amount: RewardSilverAmount
    reward_silver_variance: RewardSilverVariance
    reward_gold_mode: RewardGoldMode
    reward_gold_percent: RewardGoldPercent
    reward_silver_mode: RewardSilverMode
    reward_silver_percent: RewardSilverPercent
    difficulty_shrines: DifficultyShrines
    succ_shrine: SuccShrineUnlock
    traps_enabled: TrapsEnabled
    traps: Traps
    death_link_deaths: DeathLinkDeaths
    death_link_message: DeathLinkMessage
    death_link_reset_on_receive: DeathLinkResetOnReceive
    death_link_forced_death: DeathLinkForcedDeath
