import json
import math
import pkgutil

from ..catalog.load import CHARACTERS, MICROWAVE_TIERS, STARTER_WEAPONS, TOMES, WEAPONS
from ..catalog.names import characterItem

def loadData(name):
    return json.loads(pkgutil.get_data(__package__.rsplit(".", 1)[0], f"data/{name}"))

WEIGHTS = loadData("difficulty_weights.json")
ENEMY_TIERS = loadData("enemy_tiers.json")
INTERACTABLE_BASELINES = loadData("interactable_baselines.json")
DESERT_GRAVE_ENEMIES = {'Ghost', 'GreaterGhost', 'GhostPurple', 'GhostRed', 'CalciumDad'}
FOREST_REPEAT = {'Bush', 'MinibossGolem', 'MinibossPig'}
DESERT_REPEAT = {'Bandit', 'MinibossGolemSand', 'MinibossScorpion'}
GRAVEYARD_REPEAT = {'Ghostham', 'CalciumDad'}

def questDifficulty(quest, weights=WEIGHTS, equipment=None, character=None):
    kind = quest['kind']
    spec = weights['kinds'][kind]
    mods = weights['modifiers']
    allMode = quest.get('all', False) or quest.get('count') == 'all'
    value = quest.get('seconds', quest.get('level', quest.get('count', 1)))
    if not isinstance(value, (int, float)):
        value = 1
    if allMode:
        base = spec['base'] + mods.get('all_' + kind, mods['all'])
    else:
        base = spec['base'] + spec['per_unit'] * value
    if kind in ('weapon_level', 'tome_level'):
        upgrades = max(0, value - 1)
        acceleration = mods.get('equipment_level_acceleration', 0)
        base += acceleration * upgrades * max(0, upgrades - 1)
        if kind == 'weapon_level':
            base += mods.get('weapon_pot_copy', 0) * weaponPotCopies(value)
    if kind in ('run_level', 'character_level'):
        if kind == 'character_level':
            steps = max(value - 1, 0)
        else:
            steps = value
        acceleration = mods.get(kind + '_acceleration', 0)
        work = spec['per_unit'] * steps * (1 + acceleration * max(steps - 1, 0))
        if kind == 'character_level':
            amount = quest.get('amount') or 1
            rankScale = mods.get('character_rank_multiplier', 0)
            work *= 1 + rankScale * max(0, amount - 1)
        base = spec['base'] + work
    tiers = quest.get('tiers') or list(weights['tiers'])
    tierValues = []
    for tier in tiers:
        if tier in weights['tiers']:
            tierValues.append(weights['tiers'][tier])
    tierScore = 0
    if tierValues:
        if kind == 'complete_tier' and quest.get('rule') == 'every':
            tierScore = sum(tierValues)
        else:
            tierScore = min(tierValues)
    details = {}
    if kind == 'blow_microwave' and quest.get('rarities'):
        rarityWeights = {}
        for name in MICROWAVE_TIERS:
            rarityWeights[name] = mods.get('microwave_' + name.lower(), 0)
        total = 0
        for weight in rarityWeights.values():
            total += weight
        selected = 0
        for name in set(quest['rarities']):
            if name in rarityWeights:
                selected += rarityWeights[name]
        if total > 0:
            probability = max(selected / total, 0.000001)
            choices = []
            scale = mods.get('microwave_rarity_scale', 0)
            for tier in tiers:
                mapName = tier.split(' ')[0]
                if tier not in weights['tiers'] or mapName not in INTERACTABLE_BASELINES:
                    continue
                stages = stageCount(tier)
                capacity = INTERACTABLE_BASELINES[mapName]['blow_microwave'] * stages
                rarityEffort = scale * (1 / probability - 1) / capacity
                effort = spec['base'] + spec['per_unit'] * value * (1 + rarityEffort)
                choices.append((effort + weights['tiers'][tier], effort, weights['tiers'][tier], tier, capacity))
            if choices:
                picked = min(choices)
                base = picked[1]
                tierScore = picked[2]
                tier = picked[3]
                capacity = picked[4]
                details['microwave'] = dict(
                    tier=tier,
                    probability=probability,
                    baseline_per_run=capacity,
                    expected_matching_per_run=capacity * probability,
                )
    if allMode and kind in ('open_chest', 'break_pot', 'charge_shrine'):
        baseline = INTERACTABLE_BASELINES['Forest'][kind]
        choices = []
        for tier in tiers:
            mapName = tier.split(' ')[0]
            if tier not in weights['tiers'] or mapName not in INTERACTABLE_BASELINES:
                continue
            allWeight = mods.get('all_' + kind, mods['all'])
            effort = spec['base'] + allWeight * INTERACTABLE_BASELINES[mapName][kind] / baseline
            choices.append((effort + weights['tiers'][tier], effort, weights['tiers'][tier]))
        if choices:
            picked = min(choices)
            base = picked[1]
            tierScore = picked[2]
    elif kind in ('open_chest', 'break_pot', 'charge_shrine'):
        choices = []
        for tier in tiers:
            mapName = tier.split(' ')[0]
            if tier not in weights['tiers'] or mapName not in INTERACTABLE_BASELINES:
                continue
            stages = stageCount(tier)
            capacity = INTERACTABLE_BASELINES[mapName][kind] * stages
            extra = mods.get('interactable_extra_run', 0) * max(0, value / capacity - 1)
            choices.append((extra + weights['tiers'][tier], extra, weights['tiers'][tier], tier, capacity, stages))
        if choices:
            best = choices[0]
            for choice in choices[1:]:
                if choice[:3] < best[:3]:
                    best = choice
            _total, extra, tierScore, tier, capacity, stages = best
            base += extra
            details['interactable_runs'] = dict(
                tier=tier,
                stage_count=stages,
                baseline_per_run=capacity,
                estimated_extra_runs=max(0, value / capacity - 1),
                added_score=extra,
            )
    if kind == 'complete_tier':
        choices = []
        for tier in tiers:
            if tier in weights['tiers']:
                choices.append((spec['base'] * stageCount(tier), weights['tiers'][tier]))
        if choices and quest.get('rule') == 'every':
            base = 0
            for choice in choices:
                base += choice[0]
        elif choices:
            best = choices[0]
            for objective, tierWeight in choices[1:]:
                bestTotal = best[0] + best[1]
                choiceTotal = objective + tierWeight
                if (choiceTotal, objective, tierWeight) < (bestTotal, best[0], best[1]):
                    best = (objective, tierWeight)
            base, tierScore = best
    if kind == 'survive_swarm' or (kind == 'greed_shrines' and quest.get('live')):
        choices = []
        clearBase = weights['kinds']['complete_tier']['base']
        for tier in tiers:
            if tier not in weights['tiers']:
                continue
            stages = stageCount(tier)
            shrineBase = spec['base'] if kind == 'greed_shrines' else 0
            extra = (stages - 1) * (clearBase + shrineBase)
            choices.append((extra + weights['tiers'][tier], extra, weights['tiers'][tier]))
        if choices:
            picked = min(choices)
            extra = picked[1]
            tierScore = picked[2]
            base += extra
    enemyScore = 0
    available = True
    if kind in ('kill', 'weapon_kill'):
        enemies = quest.get('enemies') or [quest.get('enemy') or 'any']
        estimates = []
        for tier in tiers:
            if tier not in weights['tiers']:
                continue
            candidates = []
            for enemy in enemies:
                if enemy != 'any' and tier not in ENEMY_TIERS.get(enemy, ()):
                    continue
                opportunities = 1
                numbered = tier[-1] in '123'
                repeatsOnForest = enemy in FOREST_REPEAT and tier.startswith('Forest ')
                repeatsOnDesert = enemy in DESERT_REPEAT and tier.startswith('Desert ')
                if numbered and (repeatsOnForest or repeatsOnDesert):
                    opportunities = int(tier[-1])
                if tier == 'Graveyard' and enemy in GRAVEYARD_REPEAT:
                    opportunities = 2
                if opportunities > 1:
                    adjustedCount = 1 + max(0, value - 1) / opportunities
                else:
                    adjustedCount = value
                enemySpec = weights['enemies'].get(enemy, weights['enemies']['any'])
                score = enemyDifficulty(enemySpec, adjustedCount)
                if tier.startswith('Desert ') and enemy in DESERT_GRAVE_ENEMIES:
                    graveBase = mods.get('desert_grave_base', 0)
                    gravePerKill = mods.get('desert_grave_per_kill', 0)
                    score += graveBase + gravePerKill * value ** 1.2
                candidates.append(score)
            if not candidates:
                continue
            score = min(candidates)
            perWeapon = kind == 'weapon_kill'
            combinedEnemies = quest.get('count_mode', 'combined') == 'combined'
            if len(candidates) > 1 and (perWeapon or combinedEnemies) and score > 0:
                effectiveTargets = 0
                for candidate in candidates:
                    effectiveTargets += (score / candidate) ** 2
                score /= math.sqrt(effectiveTargets)
            estimates.append((score + weights['tiers'][tier], score, weights['tiers'][tier]))
        if estimates:
            picked = min(estimates)
            enemyScore = picked[1]
            tierScore = picked[2]
        else:
            available = False
    modifier = 0
    namedWeapon = quest.get('weapons') or quest.get('weapon') not in (None, '', 'any')
    if kind in ('weapon_kill', 'weapon_level') and namedWeapon:
        modifier += mods['weapon']
    namedTome = quest.get('tomes') or quest.get('tome') not in (None, '', 'any')
    if kind == 'tome_level' and namedTome:
        modifier += mods['tome']
    rarities = quest.get('rarities')
    if kind == 'blow_microwave' and rarities and len(rarities) < len(MICROWAVE_TIERS):
        modifier += mods['rarity']
    if quest.get('live'):
        modifier += mods['live']
    if kind == 'character_level' and value > 1:
        amount = quest.get('amount') or 1
        modifier += mods['character_amount'] * max(0, amount - 1)
    gained = equipmentCost(quest, weights, equipment, character)
    if gained:
        modifier += gained['added_score']
        details['equipment'] = gained
    breakdown = dict(objective=base, enemies=enemyScore, tiers=tierScore, modifiers=modifier)
    return dict(score=sum(breakdown.values()), breakdown=breakdown, available=available, details=details)

def stageCount(tier):
    if tier.startswith(("Forest ", "Desert ")) and tier[-1] in "123":
        return int(tier[-1])
    return 1

def weaponPotCopies(level):
    extra = max(0, math.ceil(level) - 40)
    thresholds = (10, 19, 27, 34, 40, 45, 49, 52)
    for copies, threshold in enumerate(thresholds, start=1):
        if extra <= threshold:
            return copies if extra else 0
    return 8 + math.ceil((extra - 52) / 2)

def enemyDifficulty(spec, count):
    if spec.get('curve', 'linear') == 'power':
        multiplier = (count / spec['reference']) ** (spec['exponent'] - 1)
    else:
        multiplier = 1
    return spec['base'] + spec['per_unit'] * count * multiplier

def equipmentContext(world):
    owned = set(world.precollected)
    inventory = world.options.start_inventory.value
    starting = []
    for name in CHARACTERS:
        item = characterItem(name)
        if item in owned or int(inventory.get(item, 0) or 0) >= 1:
            starting.append(name)
    return dict(
        assignments=dict(world.startingWeapons),
        starting=starting,
        starting_count=len(starting) or 1,
        tome_slots=int(world.options.starting_tome_slots),
    )

def equipmentCost(quest, weights, equipment, character):
    if equipment is None:
        equipment = dict(
            assignments=dict(STARTER_WEAPONS),
            starting=None,
            starting_count=1,
            tome_slots=2,
        )
    kind = quest['kind']
    mods = weights['modifiers']
    if kind in ('weapon_kill', 'weapon_level'):
        return weaponCost(quest, equipment, character, mods.get('weapon_unlock_step', 0))
    if kind == 'tome_level':
        return tomeCost(quest, mods.get('tome_unlock_step', 0))
    return None

def namedTargets(quest, plural, singular):
    names = quest.get(plural)
    if not names:
        single = quest.get(singular)
        names = [single] if single else []
    chosen = []
    for name in names:
        if name and name != 'any' and name not in chosen:
            chosen.append(name)
    return chosen

def priced(band, steps, weight):
    added = steps * weight
    if added <= 0:
        return None
    return dict(band=band, steps=steps, added_score=added)

def cheapest(options, weight):
    if not options:
        return None
    band, steps = min(options, key=lambda item: (item[1], 0 if item[0] == 'character' else 1))
    return priced(band, steps, weight)

def itemSteps(choices, pool):
    return (pool + 1) / (choices + 1)

def expectedCharacterSteps(characterCount, holders, startingCount):
    if holders <= 0 or startingCount >= characterCount:
        return 0
    outsiders = characterCount - holders
    if startingCount > outsiders:
        return 0
    miss = 1
    for index in range(startingCount):
        miss *= (outsiders - index) / (characterCount - index)
    if miss == 0:
        return 0
    return miss * (characterCount - startingCount + 1) / (holders + 1)

def weaponCost(quest, equipment, character, weight):
    accepted = namedTargets(quest, 'weapons', 'weapon')
    if not accepted or weight <= 0:
        return None
    acceptedSet = set(accepted)
    assignments = equipment['assignments']
    pool = len(WEAPONS)
    if character is not None:
        if assignments.get(character) in acceptedSet:
            return None
        return priced('item', itemSteps(len(accepted), pool), weight)
    held = set(assignments.values())
    itemOnly = [name for name in accepted if name not in held]
    starting = equipment.get('starting')
    if starting is None:
        options = []
        holders = [who for who, weapon in assignments.items() if weapon in acceptedSet]
        if holders:
            options.append(('character', expectedCharacterSteps(
                len(assignments), len(holders), int(equipment.get('starting_count') or 1))))
        if itemOnly:
            options.append(('item', itemSteps(len(itemOnly), pool)))
        return cheapest(options, weight)
    starting = set(starting)
    if any(assignments.get(who) in acceptedSet for who in starting):
        return None
    options = []
    holders = [who for who, weapon in assignments.items() if who not in starting and weapon in acceptedSet]
    if holders:
        options.append(('character', (len(assignments) - len(starting) + 1) / (len(holders) + 1)))
    if itemOnly:
        options.append(('item', itemSteps(len(itemOnly), pool)))
    return cheapest(options, weight)

def tomeCost(quest, weight):
    accepted = namedTargets(quest, 'tomes', 'tome')
    if not accepted or weight <= 0:
        return None
    known = [name for name in accepted if name in TOMES]
    choices = len(known) or len(accepted)
    return priced('tome', itemSteps(choices, len(TOMES)), weight)