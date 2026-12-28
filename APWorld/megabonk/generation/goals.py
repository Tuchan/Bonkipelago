import math
from dataclasses import dataclass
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
    stageTiers: tuple[str, ...]
    stageUnique: bool
    stages: tuple[tuple[str, int], ...]
    wins: tuple[tuple[str, int], ...]
    winTiers: tuple[str, ...]
    winSize: int
    winTarget: int
    tierWins: tuple[tuple[str, str, int], ...]
    ranks: tuple[tuple[str, int], ...]
    rankSize: int
    rankTarget: int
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
        stageTiers = tuple(options.goal_stage_tier.value)
        stages = []
        stageMode = int(options.goal_stage_mode)
        totalWins = int(options.goal_stage_wins) if stageMode == GoalStageMode.option_total else 0
        if stageMode in (GoalStageMode.option_overall, GoalStageMode.option_per_tier):
            for tier, field in zip(QUEST_TIERS, stageOptions):
                if tier not in stageTiers:
                    continue
                if stageMode == GoalStageMode.option_overall:
                    count = int(options.goal_stage_wins)
                else:
                    count = int(getattr(options, field))
                if count > 0:
                    stages.append((tier, count))
        stageUnique = bool(options.goal_stage_unique)
        if stageUnique:
            largest = max([totalWins] + [count for _, count in stages])
            if largest > len(world.characters):
                raise OptionError(f"One win per character requires {largest} characters, but only {len(world.characters)} are enabled")

        def characterTargets(mode, amount, values, size, target):
            if mode.value == mode.option_off:
                return (), 0, 0
            if mode.value == mode.option_any_characters:
                if int(size) > len(world.characters):
                    raise OptionError(f"{size.display_name} requires {int(size)} characters, but only {len(world.characters)} are enabled")
                return (), int(size), int(target)
            rows = []
            for name in world.characters:
                count = int(amount) if mode.value == mode.option_each_character else values.value.get(name, 0)
                if count > 0:
                    rows.append((name, count))
            return tuple(rows), 0, 0

        wins, winSize, winTarget = characterTargets(
            options.goal_win_mode, options.goal_character_wins, options.goal_wins,
            options.goal_win_size, options.goal_win_target)
        ranks, rankSize, rankTarget = characterTargets(
            options.goal_level_mode, options.goal_character_levels, options.goal_levels,
            options.goal_level_size, options.goal_level_target)
        tierWins = []
        for tier, targets in options.goal_tier_wins.value.items():
            for character, count in targets.items():
                if character not in world.characters:
                    raise OptionError(f"Wins on {tier} require disabled character {character}")
                tierWins.append((character, tier, count))
        spec = cls(
            characterCount=need, characters=characters, totalWins=totalWins, stageTiers=stageTiers,
            stageUnique=stageUnique, stages=tuple(stages), wins=wins, winTiers=tuple(options.goal_win_tier.value),
            winSize=winSize, winTarget=winTarget, tierWins=tuple(tierWins), ranks=ranks, rankSize=rankSize, rankTarget=rankTarget,
            track=int(options.goal_track), checks=int(options.goal_checks), items=int(options.goal_items),
            progress=int(options.goal_progress),
        )
        if not (need or characters or spec.track or spec.hasRanks or spec.hasWins):
            raise OptionError("No active victory condition. Enable a character, progress, win, or rank goal")
        return spec

    @property
    def hasWins(self):
        return bool(self.totalWins or self.stages or self.wins or self.winSize or self.tierWins)

    @property
    def hasRanks(self):
        return bool(self.rankSize or self.ranks)

    def preferredLateCharacters(self, roster):
        targets = {name for name, tier, count in self.tierWins}
        if len(self.wins) < len(roster):
            targets.update(name for name, count in self.wins)
        return targets

def configureGoal(world):
    spec = world.goalSpec

    def winRule(tiers, character=None):
        return routeRule(world, dict(kind="complete_tier", tiers=tiers), character)

    requiredWins = [winRule(spec.winTiers, name) for name, count in spec.wins]
    requiredWins.extend(winRule((tier,), name) for name, tier, count in spec.tierWins)
    choices = {spec.winTiers: spec.winSize} if spec.winSize else {}
    stages = [((tier,), count) for tier, count in spec.stages]
    if spec.totalWins:
        stages.append((spec.stageTiers, spec.totalWins))
    for tiers, count in stages:
        if spec.stageUnique:
            choices[tiers] = max(choices.get(tiers, 0), count)
        else:
            requiredWins.append(winRule(tiers))
    choiceRules = [(count, [winRule(tiers, name) for name in world.characters]) for tiers, count in choices.items()]
    minimumOwned = max(spec.characterCount, spec.rankSize, *choices.values())

    def met(state, exact=False):
        player = world.player
        ownedCharacters = 0
        for character in world.characters:
            if state.has(characterItem(character), player):
                ownedCharacters += 1
        if ownedCharacters < minimumOwned:
            return False
        for character in spec.characters:
            if not state.has(characterItem(character), player):
                return False
        for rule in requiredWins:
            if not rule(state):
                return False
        for count, rules in choiceRules:
            qualified = 0
            for rule in rules:
                if rule(state):
                    qualified += 1
                    if qualified == count:
                        break
            if qualified < count:
                return False
        if spec.hasRanks:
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
            if item.trap:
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
