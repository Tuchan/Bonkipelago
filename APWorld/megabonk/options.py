from dataclasses import dataclass
from Options import Choice, DefaultOnToggle, FreeText, OptionDict, OptionError, OptionList, PerGameCommonOptions, Range, Toggle, Visibility

from .catalog.items import item_table
from .catalog.ids import CHESTS_PER_CHARACTER_LIMIT, SHOP_LOCATION_LIMIT
from .catalog.load import (
    CHARACTERS,
    ITEM_RARITIES,
    POWERUP_DEFAULTS,
    TRAP_SPECS,
    normalizePowerups,
    normalizeTraps,
)
from .catalog.quests import normalizeQuests
from .pricing.formula import DEFAULT_FORMULA, MAX_PRICES, FormulaError, checkFormula, wholePrice

DEFAULT_STARTING_RARITIES = ("common", "rare", "epic")


class DeathLinkDeaths(Range):
    """How many deaths are required before a death link is sent to other players.
    Set to 0 to disable death link entirely.
    Set to 1 to send a death link on every death."""
    display_name = "Death Link Deaths"
    range_start = 0
    range_end = 9999
    default = 0


class DeathLinkMessage(FreeText):
    """The message sent to other players when a death link is triggered.
    Use {player} to insert the player's name."""
    display_name = "Death Link Message"
    default = "{player} is ded, maybe him skill issue?"


class DeathLinkResetOnReceive(DefaultOnToggle):
    """Whether to reset the death count back to 0 when receiving a death link from another player."""
    display_name = "Death Link Reset On Receive"


class FoggedMap(Choice):
    """How the stage fog starts.

    Off leaves the map visible and adds no fog item.
    Unlock keeps the starting view until Unlock - Fog is found.
    Progressive places Fog Steps copies of Progressive - Fog. Each one opens the
    view from Fog Vision toward a normal view, in equal steps. The last one clears the fog.
    """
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
    """How far you can see while the map is fogged.
    25 keeps the shell behind the camera. 60 is the Blind challenge hole. 200 is a normal view.
    Unlock uses this until the item is found. Progressive starts here."""
    display_name = "Fog Vision"
    range_start = 25
    range_end = 200
    default = 60


class FogSteps(Range):
    """How many Progressive - Fog items to place.
    The gap from Fog Vision to a normal view is split into this many steps.
    Two is the smallest split. Five is the largest."""
    display_name = "Fog Steps"
    range_start = 2
    range_end = 5
    default = 5


class MapProgression(Choice):
    """How maps and tiers unlock.

    Progressive Tiers: Forest starts on tier 1. Each Forest item opens the next tier.
    Desert and Graveyard start locked; each of their items opens the next tier, starting at tier 1.

    Map Unlocks: Desert and Graveyard are items. After a map is unlocked, its tiers follow the game.
    Forest and its tiers are entirely the game's."""
    display_name = "Map Progression"
    option_progressive_tiers = 1
    option_map_unlocks = 2
    default = option_progressive_tiers


class MapGate(Choice):
    """Requirements for Desert and Graveyard. Combined requirements must all be met.

    Items retains map/tier items. Progress counts unique progression unlocks.
    Characters counts owned characters, including starting characters.
    Items Progress requires items and progress. None opens both maps.
    A seed that omits this option uses Items.
    """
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
    """Percent of unique configured progression unlocks received required for Desert when progress is enabled.
    0 requires no progress."""
    display_name = "Desert Progress"
    range_start = 0
    range_end = 100
    default = 20


class MapGraveyardProgress(Range):
    """Percent of unique configured progression unlocks received required for Graveyard when progress is enabled.
    0 requires no progress."""
    display_name = "Graveyard Progress"
    range_start = 0
    range_end = 100
    default = 40


class MapDesertCharacters(Range):
    """Total characters owned to open Desert with character gates."""
    display_name = "Desert Characters"
    range_start = 0
    range_end = len(CHARACTERS)
    default = 3


class MapGraveyardCharacters(MapDesertCharacters):
    """Total characters owned to open Graveyard with character gates."""
    display_name = "Graveyard Characters"
    default = 6


class RewardPreference(Choice):
    """Soft preference for where important rewards appear; reachability takes priority."""
    display_name = "Reward Preference"
    option_both = 0
    option_quests = 1
    option_chests = 2
    default = 0


class Quests(OptionList):
    """Objectives for this slot.

    Each entry needs a scope (`global` or `character`) and a kind.
    kill, open_chest, break_pot, and charge_shrine use a count.
    kill accepts enemy: any. Use enemies or weapons lists to choose custom groups.
    weapon_kill and weapon_level accept weapon: any. weapon_kill can also filter enemies.
    tome_level uses tome or tomes and a level from 1 to 99; tome: any accepts any tome.
    count_mode is combined (default) or per_target (one enemy type or weapon reaches the count);
    levels use the highest level reached by any single weapon.
    Every quest except character_level can list tiers. Leave tiers off for all seven.
    A shorter list only counts on those tiers.
    complete_tier uses tiers and a rule of any or every.
    survive_swarm uses seconds (1 to 3600) and tiers.
    character_level is a rank from 1 to 100. That is the same character rank as the goal.
    On global, amount is how many characters have to reach it, and they can be any characters.
    run_level is the XP level shown during a run, from 1 to 999, on those same tiers.
    blow_microwave uses a count from 1 to 999. rarities is Common, Rare, Epic, and Legendary.
    Leave rarities off, or list all four, and any microwave counts. A shorter list counts only those.
    Those rarities are the microwave, and tiers are the map.
    greed_shrines activates every greed shrine that spawned. live is true or false, and false is the default.
    False finishes on one stage, so dying afterward still counts. True also finishes that same tier.
    Global objectives share one counter. Character objectives are tracked separately
    on each character who receives that quest, and that character sends the check.
    `characters` is the pool. `character_count` is how many of that pool receive it.
    Leave both off to give the quest to every character. A count equal to the pool
    gives those characters the quest. A smaller count rolls that many from the pool.
    """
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


class StartingCharacters(OptionList):
    """Characters this slot can roll at the start.

    One checked character is always that character. Several are a random pick
    from that list. The number rolled is Starting Character Count.
    """
    display_name = "Starting Characters"
    default = tuple(CHARACTERS)

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        values = []
        for entry in self.value:
            name = str(entry).strip()
            if name not in CHARACTERS:
                raise OptionError(f"Unknown starting character {name!r}")
            if name not in values:
                values.append(name)
        if not values:
            raise OptionError("Pick at least one starting character")
        self.value = values


class StartingCharacterCount(Range):
    """How many of the checked characters this slot starts with."""
    display_name = "Starting Character Count"
    range_start = 1
    range_end = len(CHARACTERS)
    default = 1


class StartingItems(OptionList):
    """Items this slot can roll at the start.

    One checked item is always that item. Several are a random pick from that
    list. All rolls Starting Item Count from the whole list. Rarity rolls a
    separate amount from each tier. common is green, rare is blue, epic is
    pink, and legendary is yellow.
    """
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
    """How many checked items this slot starts with when Starting Item Mode is All."""
    display_name = "Starting Item Count"
    range_start = 1
    range_end = len(ITEM_RARITIES)
    default = 1


def raritySize(rarity: str) -> int:
    return sum(1 for value in ITEM_RARITIES.values() if value == rarity)


class StartingItemMode(Choice):
    """How the checked items are rolled at the start.

    All rolls Starting Item Count items from every checked item.
    Rarity rolls a separate amount from the checked items of each rarity.
    """
    display_name = "Starting Item Mode"
    option_all = 0
    option_rarity = 1
    default = 0


class StartingItemCommon(Range):
    """How many Common items to roll when Starting Item Mode is Rarity."""
    display_name = "Starting Item Common"
    range_start = 0
    range_end = raritySize("common")
    default = 0


class StartingItemRare(Range):
    """How many Rare items to roll when Starting Item Mode is Rarity."""
    display_name = "Starting Item Rare"
    range_start = 0
    range_end = raritySize("rare")
    default = 0


class StartingItemEpic(Range):
    """How many Epic items to roll when Starting Item Mode is Rarity."""
    display_name = "Starting Item Epic"
    range_start = 0
    range_end = raritySize("epic")
    default = 0


class StartingItemLegendary(Range):
    """How many Legendary items to roll when Starting Item Mode is Rarity."""
    display_name = "Starting Item Legendary"
    range_start = 0
    range_end = raritySize("legendary")
    default = 0


class ItemStackCaps(DefaultOnToggle):
    """Keep the game's stack limits on items such as Overpowered Lamp.

    On leaves those limits in place.
    A run that gives exactly one starting item will not give a limited item.
    A chest stays closed when every item is already at its limit.
    Off removes the limits.
    """
    display_name = "Item Stack Caps"


class RunStartItems(Toggle):
    """Place Starting Slot items in this slot's pool.

    Each one gives an item of that rarity at the start of a run.
    Finding one during a run also gives an item of that rarity immediately.
    The item is picked from items this slot has unlocked.
    The same item can be picked more than once.
    """
    display_name = "Run Start Items"


class RunStartCommon(Range):
    """How many Common starting slots to place when Run Start Items is on."""
    display_name = "Run Start Common"
    range_start = 0
    range_end = 99
    default = 0


class RunStartRare(Range):
    """How many Rare starting slots to place when Run Start Items is on."""
    display_name = "Run Start Rare"
    range_start = 0
    range_end = 99
    default = 0


class RunStartEpic(Range):
    """How many Epic starting slots to place when Run Start Items is on."""
    display_name = "Run Start Epic"
    range_start = 0
    range_end = 99
    default = 0


class RunStartLegendary(Range):
    """How many Legendary starting slots to place when Run Start Items is on."""
    display_name = "Run Start Legendary"
    range_start = 0
    range_end = 99
    default = 0


class RandomizeCharacterWeapons(Choice):
    """Choose the pool for randomized starting weapons.

    Off leaves each character with their original weapon.
    Vanilla shuffles only the original character starting weapons.
    All Weapons picks distinct weapons from the entire weapon pool, including weapons
    no character normally starts with. Some weapons will not be assigned to anyone.
    Both modes prevent characters from keeping their original weapon.
    """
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
    """Weapon slots available at the start of a run.
    Each step up to Maximum Weapon Slots is one Starting Slot - Weapon."""
    display_name = "Starting Weapon Slots"
    range_start = 1
    range_end = 7
    default = 2


class MaxWeaponSlots(Range):
    """The most weapon slots this slot can open."""
    display_name = "Maximum Weapon Slots"
    range_start = 1
    range_end = 7
    default = 4


class StartingTomeSlots(Range):
    """Tome slots available at the start of a run.
    Each step up to Maximum Tome Slots is one Starting Slot - Tome."""
    display_name = "Starting Tome Slots"
    range_start = 1
    range_end = 7
    default = 2


class MaxTomeSlots(Range):
    """The most tome slots this slot can open."""
    display_name = "Maximum Tome Slots"
    range_start = 1
    range_end = 7
    default = 4


class Powerups(OptionDict):
    """Which powerup drops are Archipelago items.

    True places that powerup in the pool. It only drops after it is found.
    False leaves it in the normal drop pool.
    Health starts false, so a drop can still be health.
    When every powerup is false, the game picks the drop itself.
    """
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
    """Put the enabled traps into this slot's item pool."""
    display_name = "Traps"


class Traps(OptionDict):
    """How many of each trap to place, and how strong it is.

    Each entry has enabled, count, and the strength fields for that trap.
    A trap is placed only when Traps is on, enabled is true, and count is at least 1.
    """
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
    """Which character unlocks are required to finish this slot.

    Off leaves characters out.
    All requires every character.
    Percent requires that share of the roster. 50 of 21 characters is 11. 1 is 1. The count rounds up.
    Amount requires that many characters, any of them.
    Specific requires each character in Character Goal List.
    Other character items stay in the pool. Characters this slot starts with already count.
    true still means all, and false still means off.
    """
    display_name = "Characters"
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
    """Percent of characters required when Characters is Percent.
    50 of 21 characters is 11. 1 is 1. The count rounds up.
    """
    display_name = "Character Goal Percent"
    range_start = 1
    range_end = 100
    default = 50


class GoalCharacterCount(Range):
    """How many characters are required when Characters is Amount."""
    display_name = "Character Goal Amount"
    range_start = 1
    range_end = len(CHARACTERS)
    default = 10


class GoalCharacterList(OptionList):
    """Characters required when Characters is Specific.

    Other character items stay in the pool. An empty list is an error in Specific mode.
    """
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
    """How checks and items count toward the goal.

    Off leaves them out.
    Separate requires both the Checks percent and the Items percent.
    Progress requires the average of those two percents.
    """
    display_name = "Checks and Items"
    option_off = 0
    option_separate = 1
    option_progress = 2
    default = 0


class GoalChecks(Range):
    """Percent of this slot's checks required when the goal is Checks."""
    display_name = "Goal Checks"
    range_start = 1
    range_end = 100
    default = 50


class GoalItems(Range):
    """Percent of this slot's items required when the goal is Items. Traps are left out."""
    display_name = "Goal Items"
    range_start = 1
    range_end = 100
    default = 50


class GoalProgress(Range):
    """Percent of the run required when the goal is Run Progress.

    The percent is the average of checks sent and items received.
    """
    display_name = "Goal Progress"
    range_start = 1
    range_end = 100
    default = 50


class GoalStageMode(Choice):
    """Off leaves stage wins out.
    Overall uses one win count on every tier.
    Per tier gives Forest 1, 2, and 3, Desert 1, 2, and 3, and Graveyard their own counts.
    0 means that count is not required.
    """
    display_name = "Goal Stage Mode"
    option_overall = 0
    option_per_tier = 1
    option_off = 2
    default = 0


class GoalStageWins(Range):
    """Wins required on every tier when Stage wins is Overall. 0 leaves stages out."""
    display_name = "Goal Stage Wins"
    range_start = 0
    range_end = 999
    default = 0


class GoalTierWins(Range):
    """Wins required on one tier when Stage wins is Per tier. 0 leaves that tier out."""
    display_name = "Goal Tier Wins"
    range_start = 0
    range_end = 999
    default = 0


class GoalWinMode(Choice):
    """Off leaves character wins out.
    Every character uses one win count for every character.
    Per character uses the number under each portrait. 0 means that character is not required.
    """
    display_name = "Goal Win Mode"
    option_every_character = 0
    option_per_character = 1
    option_off = 2
    default = 0


class GoalLevelMode(Choice):
    """Off leaves character ranks out.
    Every character uses one rank for every character.
    Per character uses the number under each portrait. 0 means that character is not required.
    """
    display_name = "Goal Rank Mode"
    option_every_character = 0
    option_per_character = 1
    option_off = 2
    default = 0


class GoalCharacterAmount(Range):
    """Wins or ranks required for every character. 0 leaves that row out."""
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
    """Per-character win counts. 0 means that character is not required."""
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
    """Per-character rank counts. 0 means that character is not required."""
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
    """Whether charge shrines are Archipelago items.

    Off leaves charging and the stat offers alone, and adds no shrine items.
    Charge places Unlock - Shrines. The bubble does not fill until that item is found.
    After that, the three offers still roll from every stat.
    Charge and Stats places Unlock - Shrines and one item for each of the 28 stats.
    Offers roll only from the stat items already found. A shrine can finish with no offer.
    """
    display_name = "Shrine Randomization"
    option_off = 0
    option_charge = 1
    option_charge_and_stats = 2
    default = 0


class MoaiUnlock(Toggle):
    """Whether Moai statues need an Archipelago item.

    Off leaves them alone and adds nothing.
    On places Unlock - Moai. A statue cannot be used until that item is found.
    The items it offers stay the game's.
    """
    display_name = "Moai Unlock"


class BalanceShrineUnlock(Toggle):
    """Whether the graveyard balance shrine needs an Archipelago item.

    Off leaves it alone and adds nothing.
    On places Unlock - Balance Shrine. It cannot be used until that item is found.
    The stat offers stay the game's.
    """
    display_name = "Balance Shrine Unlock"


class ShadyGuys(Choice):
    """Whether shady guys need Archipelago items.

    Off leaves them alone and adds nothing.
    Unlock places Unlock - Shady Guy. None of them can be talked to until it is found.
    Rarities places one item per color: Black, Blue, Pink, and Gold.
    You can talk only to the colors already found.
    """
    display_name = "Shady Guys"
    option_off = 0
    option_unlock = 1
    option_rarities = 2
    default = 0


class SuccShrineUnlock(Toggle):
    """Whether the Shrine of Succ needs an Archipelago item.

    Off leaves it alone and adds nothing.
    On places Unlock - Shrine of Succ. The magnet cannot pull XP until that item is found.
    """
    display_name = "Shrine of Succ"


class Microwave(Choice):
    """Whether microwaves need Archipelago items.

    Off leaves them alone and adds nothing.
    Unlock places Unlock - Microwaves. None of them can be used until it is found.
    Tiers places one item per microwave rarity: Common, Rare, Epic, and Legendary.
    A microwave can be used only when its rarity is already found.
    """
    display_name = "Microwave"
    option_off = 0
    option_unlock = 1
    option_tiers = 2
    default = 0


class Pots(Choice):
    """Whether pots need Archipelago items.

    Off leaves them alone and adds nothing.
    Unlock places Unlock - Pots. None of them can be broken until it is found.
    Types places Pot - Normal and Pot - Silver.
    A normal pot or pumpkin needs Pot - Normal. A silver pot needs Pot - Silver.
    """
    display_name = "Pots"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class Chests(Choice):
    """Whether chests need Archipelago items.

    Off leaves them alone and adds nothing.
    Unlock places Unlock - Chests. None of the chest kinds can be opened until it is found.
    Types places Chest - Normal, Free, Crypt, and Ghost, and no master unlock.
    A chest opens only when its kind is already found.
    Free covers map chests and chests dropped by enemies.
    """
    display_name = "Chests"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class CryptUnlock(Toggle):
    """Whether the graveyard crypt needs an Archipelago item.

    Off leaves it alone and adds nothing.
    On places Unlock - Crypt. The crypt cannot be opened until that item is found.
    The four coffin keys stay the game's.
    """
    display_name = "Crypt Unlock"


class ChestSilverPrices(OptionList):
    """Exact silver costs by chest number, separately for each character across runs.

    The first entry is the first chest. The next entry is the next chest.
    After the last entry, Chest Silver Formula continues.
    Leave this empty to use the formula from the first chest.
    """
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
    """How the silver cost grows after Chest Silver Prices.

    n is this character's next unchecked chest, starting at 0.
    The first check is free. The price stays with that character across runs.
    prev is the previous price, or 0 on the first check.
    Comparisons are 1 or 0. round, pow, min, and max are available.
    The default is 0, 2, 5, 8, 10, 13, 17, 20, 24, 28, 33, 38, then 50.
    Fifty is only the default formula's cap. A custom list or formula can go higher.
    """
    display_name = "Chest Silver Formula"
    default = DEFAULT_FORMULA

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        try:
            self.value = checkFormula(self.value)
        except FormulaError as error:
            raise OptionError(str(error)) from error


class ArchipelagoChests(Range):
    """How many custom Archipelago chests spawn before any upgrade.

    0 spawns none until Shop - Archipelago Chest is found.
    This does not change normal chests.
    """
    display_name = "Archipelago Chests"
    range_start = 0
    range_end = 10
    default = 3


class ChestUpgradeSteps(Range):
    """How many Shop - Archipelago Chest items to place.

    Each copy is one step on the shop card. 0 adds no item and no card.
    20 is the most, because that card has the same number of dots as Silver.
    """
    display_name = "Chest Upgrade Steps"
    range_start = 0
    range_end = 20
    default = 0


class ChestUpgradeChests(Range):
    """How many more Archipelago chests each Shop - Archipelago Chest adds.

    A copy found during a stage waits until the next stage spawns chests.
    """
    display_name = "Chest Upgrade Chests"
    range_start = 0
    range_end = 20
    default = 1


class ChestUpgradeDiscount(Range):
    """How much each Shop - Archipelago Chest cuts the silver price, in percent.

    The cuts add together and stop at 100. 10 with 3 copies makes the price 70% of the list or formula.
    """
    display_name = "Chest Upgrade Discount"
    range_start = 0
    range_end = 100
    default = 5


class ChestLocations(Range):
    """How many chest checks each character has.

    Owning the character opens all their checks.
    12 is the default. 0 adds none. This is not how many chests spawn in a run.
    The seed still has to fit every required item.
    """
    display_name = "Chests per Character"
    range_start = 0
    range_end = CHESTS_PER_CHARACTER_LIMIT
    default = 12


class ShopRefreshMax(Range):
    """How many Refresh copies this slot can find, and the in-game limit.

    Choose 1 to 20. The seed still has to fit these copies.
    """
    display_name = "Refresh Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopSkipMax(Range):
    """How many Skip copies this slot can find, and the in-game limit.

    Choose 1 to 20. The seed still has to fit these copies.
    """
    display_name = "Skip Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopBanishMax(Range):
    """How many Banish copies this slot can find, and the in-game limit.

    Choose 1 to 20. The seed still has to fit these copies.
    """
    display_name = "Banish Maximum"
    range_start = 1
    range_end = 20
    default = 6


class ShopLocations(Range):
    """How many checks to put in the shop.

    0 adds none. Each one is a card in the shop grid. Buying it spends silver and sends the check.
    All checks use the configured price for their item's classification, including the first checks.
    The grid already scrolls, so extra cards add rows under the ones that are there.
    The first cards are open immediately. Later cards need other items, so they are not all in the first sphere.
    """
    display_name = "Shop Locations"
    range_start = 0
    range_end = SHOP_LOCATION_LIMIT
    default = 0


class ShopCharacterRequirements(DefaultOnToggle):
    """Require more characters to access later shop checks. Off makes all checks available from the start."""
    display_name = "Shop Character Requirements"


class ShopPrice(Range):
    range_start = 0
    range_end = 9999
    default = 0


class ShopPriceProgression(ShopPrice):
    """Silver base for a shop check that holds a progression item."""
    display_name = "Shop Price Progression"
    default = 120


class ShopPriceUseful(ShopPrice):
    """Silver base for a shop check that holds a useful item."""
    display_name = "Shop Price Useful"
    default = 70


class ShopPriceFiller(ShopPrice):
    """Silver base for a shop check that holds a filler item or a trap."""
    display_name = "Shop Price Filler"
    default = 35


class ShopPriceTrap(ShopPrice):
    """Kept so older yamls still load. Shop traps use the filler price."""
    display_name = "Shop Price Trap"
    visibility = Visibility.none
    default = 35


class ShopPriceVariance(Range):
    """How far a shop price can move from its base, in silver.

    Each check rolls from minus this to plus this. The price never goes below 0.
    0 keeps every check of that kind at the base price.
    """
    display_name = "Shop Price Variance"
    range_start = 0
    range_end = 999
    default = 15


class RewardCount(Range):
    range_start = 0
    range_end = 500
    default = 0


class RewardChest(RewardCount):
    """How many Filler - Chest items replace filler.

    0 adds none. Receiving one opens a free chest. It is not a chest on the map.
    """
    display_name = "Reward Chest"


class RewardMoai(RewardCount):
    """How many Filler - Moai items replace filler.

    0 adds none. Receiving one opens a Moai choice from unlocked items. It is not a statue on the map.
    """
    display_name = "Reward Moai"


class RewardShrine(RewardCount):
    """How many Filler - Shrine items replace filler.

    0 adds none. Receiving one opens the stat choice from a finished charge shrine. It does not charge a shrine on the map.
    """
    display_name = "Reward Shrine"


class ShopNames(Choice):
    """What a shop check shows about the item it sends.

    Off leaves the card as Shop and its number.
    Slot shows ??? as the item. The description is For and who receives it, the same line a chest uses.
    Both shows the item name. The description is that same For line.
    """
    display_name = "Shop Names"
    option_off = 0
    option_both = 1
    option_slot = 2
    alias_on = 1
    default = 0


class DifficultyShrines(Choice):
    """Whether greed, boss curse, and challenge shrines need Archipelago items.

    Off leaves them alone and adds nothing.
    Unlock places Unlock - Greed Shrine. None of them can be used until it is found.
    Types places Unlock - Greed Shrine, Unlock - Boss Curse Shrine, and Unlock - Challenge Shrine.
    A shrine can be used only when its item is already found.
    """
    display_name = "Difficulty Shrines"
    option_off = 0
    option_unlock = 1
    option_types = 2
    default = 0


class ForcedItems(OptionDict):
    """Items this slot starts with that are left out of the item pool.

    Each key is an Archipelago item name. The value is how many copies to give.
    A copy that would have been placed is removed, so it does not take a check.
    Copies beyond the pool are still given at the start.
    """
    display_name = "Forced Items"
    default = {}

    def verify(self, world, player_name: str, plando_options) -> None:
        super().verify(world, player_name, plando_options)
        cleaned = {}
        for name, count in self.value.items():
            item_name = str(name).strip()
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
    """Whether to send a death link when you are forced to die (e.g. final swarm on tier 1).
    Recommended to be set to false, unless you want to be punished for completing a run."""
    display_name = "Death Link Forced Death"


@dataclass
class MegabonkOptions(PerGameCommonOptions):
    map_progression: MapProgression
    map_desert_characters: MapDesertCharacters
    map_graveyard_characters: MapGraveyardCharacters
    map_gate: MapGate
    map_desert_progress: MapDesertProgress
    map_graveyard_progress: MapGraveyardProgress
    fogged_map: FoggedMap
    fog_vision: FogVision
    fog_steps: FogSteps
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
    goal_stage_wins: GoalStageWins
    goal_forest_tier_1: GoalTierWins
    goal_forest_tier_2: GoalTierWins
    goal_forest_tier_3: GoalTierWins
    goal_desert_tier_1: GoalTierWins
    goal_desert_tier_2: GoalTierWins
    goal_desert_tier_3: GoalTierWins
    goal_graveyard_wins: GoalTierWins
    goal_win_mode: GoalWinMode
    goal_character_wins: GoalCharacterAmount
    goal_wins: GoalWins
    goal_level_mode: GoalLevelMode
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
    reward_chest: RewardChest
    reward_moai: RewardMoai
    reward_shrine: RewardShrine
    difficulty_shrines: DifficultyShrines
    succ_shrine: SuccShrineUnlock
    traps_enabled: TrapsEnabled
    traps: Traps
    death_link_deaths: DeathLinkDeaths
    death_link_message: DeathLinkMessage
    death_link_reset_on_receive: DeathLinkResetOnReceive
    death_link_forced_death: DeathLinkForcedDeath