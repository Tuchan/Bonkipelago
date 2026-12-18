import math
from dataclasses import dataclass
from BaseClasses import ItemClassification
from Options import OptionError
from ..catalog.load import QUEST_TIERS
from ..catalog.names import characterItem
from ..options import GoalStageMode
from .rules import routeRule

@dataclass(frozen=True)
class GoalSpec:
    characterCount: int
    characters: tuple[str, ...]
    totalWins: int
    stages: tuple[tuple[str, int], ...]
    wins: tuple[tuple[str, int], ...]
    ranks: tuple[tuple[str, int], ...]
    track: int
    checks: int
    items: int
    progress: int

    @classmethod
    def fromWorld(cls, world):
        options = world.options
        mode = int(options.goal_characters)
        characters = tuple(options.goal_character_list.value) if mode == 4 else ()
        need = characterGoalNeed(world) if mode in (1, 2, 3) else 0
        if need > len(world.characters):
            raise OptionError(f"Character goal needs {need} characters, but only {len(world.characters)} are enabled")
        if mode == 4 and not characters:
            raise OptionError("Pick at least one character for the character goal")
        stageOptions = ("goal_forest_tier_1", "goal_forest_tier_2", "goal_forest_tier_3",
                         "goal_desert_tier_1", "goal_desert_tier_2", "goal_desert_tier_3", "goal_graveyard_wins")
        stages = []
        stageMode = int(options.goal_stage_mode)
        totalWins = int(options.goal_stage_wins) if stageMode == GoalStageMode.option_total else 0
        if stageMode in (GoalStageMode.option_overall, GoalStageMode.option_per_tier):
            for tier, field in zip(QUEST_TIERS, stageOptions):
                if stageMode == GoalStageMode.option_overall:
                    count = int(options.goal_stage_wins)
                else:
                    count = int(getattr(options, field))
                if count > 0:
                    stages.append((tier, count))
        def counts(mode, amount, values):
            rows = []
            if mode == 2:
                return tuple(rows)
            for character in world.characters:
                if mode == 0:
                    count = amount
                else:
                    count = int(values.get(character, 0))
                rows.append((character, count))
            return tuple(rows)
        wins = []
        for character, count in counts(int(options.goal_win_mode), int(options.goal_character_wins), options.goal_wins.value):
            if count > 0:
                wins.append((character, count))
        ranks = []
        for character, count in counts(int(options.goal_level_mode), int(options.goal_character_levels), options.goal_levels.value):
            if count > 0:
                ranks.append((character, count))
        spec = cls(need, characters, totalWins, tuple(stages), tuple(wins), tuple(ranks), int(options.goal_track),
                   int(options.goal_checks), int(options.goal_items), int(options.goal_progress))
        if not (need or characters or totalWins or stages or wins or ranks or spec.track):
            raise OptionError("No active victory condition. Enable a character, progress, win, or rank goal")
        return spec

    def encounters(self):
        found = []
        for tier, count in self.stages:
            found.append(dict(kind="complete_tier", tiers=[tier]))
        if self.totalWins or self.wins:
            found.append(dict(kind="complete_tier", tiers=list(QUEST_TIERS)))
        return found

def configureGoal(world):
    spec = world.goalSpec
    stageRules = []
    if spec.totalWins:
        stageRules.append(routeRule(world, dict(kind="complete_tier", tiers=list(QUEST_TIERS)), None))
    for tier, count in spec.stages:
        stageRules.append(routeRule(world, dict(kind="complete_tier", tiers=[tier]), None))
    winRules = []
    for character, count in spec.wins:
        winRules.append(routeRule(world, dict(kind="complete_tier", tiers=list(QUEST_TIERS)), character))

    def met(state, exact=False):
        player = world.player
        ownedCharacters = 0
        for character in world.characters:
            if state.has(characterItem(character), player):
                ownedCharacters += 1
        if ownedCharacters < spec.characterCount:
            return False
        for character in spec.characters:
            if not state.has(characterItem(character), player):
                return False
        for rule in stageRules + winRules:
            if not rule(state):
                return False
        if spec.ranks:
            if not state.can_reach("Forest 1", "Region", player):
                return False
            for character, count in spec.ranks:
                if not state.has(characterItem(character), player):
                    return False
        if not spec.track:
            return True
        locations = []
        for location in world.multiworld.get_locations(player):
            if location.address is not None:
                locations.append(location)
        checked = 0
        for location in locations:
            if exact:
                if location in state.locations_checked:
                    checked += 1
            elif location.can_reach(state):
                checked += 1
        pool = {}
        for item in world.multiworld.itempool:
            if item.player == player:
                pool[id(item)] = item
        for location in world.multiworld.get_filled_locations():
            if location.item.player == player:
                pool[id(location.item)] = location.item
        received = 0
        for item in pool.values():
            if item.classification & ItemClassification.trap:
                continue
            location = item.location
            if exact:
                received += location is not None and location.address is not None and location in state.locations_checked
            else:
                received += location is None or (location.address is not None and location.can_reach(state))
        if spec.track == 1:
            return percentMet(checked, len(locations), spec.checks) and percentMet(received, world.goalItemTotal, spec.items)
        return (percentOf(checked, len(locations)) + percentOf(received, world.goalItemTotal)) // 2 >= spec.progress

    world.goalMet = met
    world.multiworld.completion_condition[world.player] = met

def percentOf(have, total):
    return 0 if total <= 0 else have * 100 // total

def percentMet(have, total, percent):
    return total > 0 and have * 100 >= total * percent

def characterGoalNeed(world) -> int:
    from ..options import GoalCharacters
    total = len(world.characters)
    mode = world.options.goal_characters.value
    if mode == GoalCharacters.option_percent:
        percent = int(world.options.goal_character_percent.value)
        return max(1, math.ceil(total * percent / 100))
    if mode == GoalCharacters.option_amount:
        return int(world.options.goal_character_amount.value)
    return total
