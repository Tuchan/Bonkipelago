from collections import Counter
from dataclasses import asdict
import json
from ..catalog.ids import isChestLocation
from ..catalog.items import PROGRESSIVE_TOME_SLOT, PROGRESSIVE_WEAPON_SLOT
from ..catalog.load import QUEST_TIERS
from ..generation.rules import effectiveCombatNeed, placedTiers
from .difficulty import equipmentContext, questDifficulty
from .simulation import simulate
from .slots import acquisitionSchedule

def buildReport(world):
    multiworld = world.multiworld
    result = simulate(multiworld)
    waves = {}
    for wave, sphere in enumerate(result.spheres):
        for location in sphere:
            waves[location] = wave
    groups = {name: Counter() for name in ("Chest", "Quest", "Shop", "Other worlds")}
    unlocks = []
    filled = list(multiworld.get_filled_locations())
    filled.sort(key=lambda location: (location.player, location.name))
    for location in filled:
        item = location.item
        if location.player != world.player and item.player != world.player:
            continue
        kind = "Other worlds"
        if location.player == world.player:
            if isChestLocation(location.name):
                kind = "Chest"
            else:
                for prefix in ("Quest", "Shop"):
                    if location.name.startswith(prefix + " "):
                        kind = prefix
                        break
        counts = groups[kind]
        counts['total'] += 1
        if item.advancement:
            classification = 'progression'
        elif item.useful:
            classification = 'useful'
        elif item.trap:
            classification = 'trap'
        else:
            classification = 'filler'
        counts[classification] += 1
        if item.player == world.player:
            owner = 'own_'
        else:
            owner = 'other_'
        counts[owner + classification] += 1
        if item.player == world.player and item.name.startswith(("Character - ", "Map - ", "Progressive Tier - ")):
            unlocks.append(dict(
                item=item.name,
                location=location.name,
                source_player=multiworld.get_player_name(location.player),
                wave=waves.get(location),
            ))
    slots = []
    for name, start, cap in (
        (PROGRESSIVE_WEAPON_SLOT, world.weaponSlotStart, world.weaponSlotMax),
        (PROGRESSIVE_TOME_SLOT, world.tomeSlotStart, world.tomeSlotMax),
    ):
        for location, target, actual in acquisitionSchedule(world, result, name, start, cap):
            slots.append(dict(
                item=name,
                location=location.name,
                source_player=multiworld.get_player_name(location.player),
                target=target,
                actual=actual,
                locked=location.locked,
            ))
    context = equipmentContext(world)
    quests = []
    for quest in world.quests:
        tiers = placedTiers(quest)
        characters = []
        locations = quest.get('locations') or ()
        for entry in locations:
            characters.append(entry['character'])
        if locations:
            difficulty = []
            for entry in locations:
                scored = questDifficulty(quest, equipment=context, character=entry.get('character'))
                difficulty.append(dict(
                    character=entry.get('character'),
                    location=entry.get('location_name'),
                    score=scored['score'],
                    breakdown=scored['breakdown'],
                ))
        else:
            difficulty = questDifficulty(quest, equipment=context)
        quests.append(dict(
            description=quest['description'],
            kind=quest['kind'],
            tiers=tiers,
            equipment=effectiveCombatNeed(world, quest, tiers),
            characters=characters,
            progression=quest.get('progression', 'auto'),
            difficulty=difficulty,
        ))
    startingItems = []
    for item in multiworld.precollected_items[world.player]:
        startingItems.append(item.name)
    startingChecks = []
    if result.spheres:
        for location in result.spheres[0]:
            if location.player == world.player:
                startingChecks.append(location.name)
        startingChecks.sort()
    tierNeeds = {}
    for tier in QUEST_TIERS:
        tierNeeds[tier] = effectiveCombatNeed(world, dict(kind='complete_tier'), [tier])
    distribution = {}
    for kind, counts in groups.items():
        distribution[kind] = dict(counts)
    waveRows = []
    for wave, sphere in enumerate(result.spheres):
        checks = 0
        ownProgression = 0
        for location in sphere:
            if location.player == world.player:
                checks += 1
            if location.item.player == world.player and location.item.advancement:
                ownProgression += 1
        waveRows.append(dict(wave=wave, checks=checks, own_progression=ownProgression))
    unreachable = []
    for location in result.unreachable:
        if location.player == world.player:
            unreachable.append(str(location))
    unreachable.sort()
    return dict(
        player=world.player_name,
        goals=asdict(world.goalSpec),
        starting_equipment=dict(
            weapon_slots=world.weaponSlotStart,
            tome_slots=world.tomeSlotStart,
            starter_weapons=world.startingWeapons,
        ),
        goal_attainable=world.goalMet(result.state, exact=True),
        starting_items=startingItems,
        starting_checks=startingChecks,
        tiers=tierNeeds,
        map_gate=dict(
            mode=int(world.options.map_gate),
            desert_characters=int(world.options.map_desert_characters),
            graveyard_characters=int(world.options.map_graveyard_characters),
            desert_progress=int(world.options.map_desert_progress),
            graveyard_progress=int(world.options.map_graveyard_progress),
        ),
        distribution=distribution,
        unlocks=unlocks,
        slots=slots,
        quests=quests,
        slot_pacing=getattr(world, 'slotPacingStats', {}),
        shop_pacing=getattr(world, 'shopPacingStats', {}),
        reward_pacing=getattr(world, 'rewardPacingStats', {}),
        waves=waveRows,
        unreachable=unreachable,
    )

def writeReport(report, handle):
    handle.write('\nMegabonk Logic Report - ' + report['player'] + '\n')
    handle.write('Waves describe earliest potential access, not a mandatory character order or play time. Difficulty scores estimate relative difficulty, not access requirements.\n')
    handle.write('Map progress counts unique progression unlocks; victory progress counts checks/items.\n')
    handle.write("Goals: " + json.dumps(report['goals']) + "\n")
    handle.write("Starting items: " + ", ".join(report['starting_items']) + "\n")
    handle.write("Starting equipment: " + json.dumps(report['starting_equipment']) + "\n")
    handle.write("Initially accessible checks:\n  " + "\n  ".join(report['starting_checks']) + "\n")
    handle.write("Rewards (own = this player's items; other = items for other players):\n")
    for kind, counts in report['distribution'].items():
        handle.write("  " + kind + ": " + json.dumps(counts, sort_keys=True) + "\n")
    handle.write("Unlocks (wave 0 is the opening; alternative routes may also exist):\n")
    for entry in report['unlocks']:
        handle.write(f"  {entry['item']}: {entry['location']} ({entry['source_player']}), wave {entry['wave']}\n")
    handle.write("Slot upgrade estimates (target / actual access):\n")
    for entry in report['slots']:
        handle.write(f"  {entry['item']}: {entry['target']:.0%} / {entry['actual']:.0%} at {entry['location']} ({entry['source_player']})\n")
    for key in ('tiers', 'map_gate', 'slot_pacing', 'shop_pacing', 'reward_pacing', 'waves', 'quests', 'unreachable'):
        handle.write(key.replace('_', ' ').title() + ": " + json.dumps(report[key], ensure_ascii=False) + "\n")