from ..catalog.ids import isChestLocation
from ..catalog.items import PROGRESSIVE_TOME_SLOT, PROGRESSIVE_WEAPON_SLOT
from .shops import swapItems
from .simulation import allGoalsMet, checkRanks, simulate

SLOT_ITEMS = (PROGRESSIVE_WEAPON_SLOT, PROGRESSIVE_TOME_SLOT)

def preferSlotPacing(world):
    multiworld = world.multiworld
    baseline = simulate(multiworld)
    preserve = baseline.reachable
    allState = multiworld.get_all_state()
    attempts = 0
    accepted = 0
    for itemName, start, cap in (
        (PROGRESSIVE_WEAPON_SLOT, world.weaponSlotStart, world.weaponSlotMax),
        (PROGRESSIVE_TOME_SLOT, world.tomeSlotStart, world.tomeSlotMax),
    ):
        result = simulate(multiworld)
        schedule = acquisitionSchedule(world, result, itemName, start, cap)
        score = 0
        for entry in schedule:
            score += abs(entry[1] - entry[2])
        for entry in schedule:
            source = entry[0]
            target = entry[1]
            if source.locked:
                continue
            ranks = checkRanks(world, result)
            candidates = []
            for location in ranks:
                if location == source or location.locked or location.address is None:
                    continue
                if location.item.name in SLOT_ITEMS or location.name in world.shopLocationNames:
                    continue
                candidates.append(location)
            preference = int(world.options.reward_preference)
            ranked = []
            for location in candidates:
                favored = False
                if location.player == world.player and preference == 1 and location.name.startswith('Quest - '):
                    favored = True
                if location.player == world.player and preference == 2 and isChestLocation(location.name):
                    favored = True
                bonus = 0.1 if favored else 0
                distance = abs(ranks[location] - target) - bonus
                ranked.append((distance, location.player, location.name, location))
            ranked.sort()
            ordered = []
            for entry in ranked:
                ordered.append(entry[3])
            for candidate in ordered[:32]:
                if attempts >= 128:
                    break
                if not candidate.can_fill(allState, source.item, False) or not source.can_fill(allState, candidate.item, False):
                    continue
                attempts += 1
                swapItems(source, candidate)
                try:
                    proposal = simulate(multiworld)
                    newSchedule = acquisitionSchedule(world, proposal, itemName, start, cap)
                    newScore = 0
                    for entry in newSchedule:
                        newScore += abs(entry[1] - entry[2])
                    valid = newScore < score - 1e-9 and preserve <= proposal.reachable and allGoalsMet(multiworld, proposal)
                except Exception:
                    swapItems(source, candidate)
                    raise
                if valid:
                    candidate.locked = True
                    result = proposal
                    score = newScore
                    accepted += 1
                    break
                swapItems(source, candidate)
    fallback = None
    if not accepted:
        fallback = "Locked placements or no safe improving swap"
    world.slotPacingStats = dict(attempts=attempts, accepted=accepted, fallback=fallback)

def acquisitionSchedule(world, simulation, itemName, start, cap):
    ranks = checkRanks(world, simulation)
    precollected = 0
    for item in world.multiworld.precollected_items[world.player]:
        if item.name == itemName:
            precollected += 1
    start = min(cap, start + precollected)
    entries = []
    for location in ranks:
        if location.item.player == world.player and location.item.name == itemName:
            entries.append((ranks[location], location))
    entries.sort(key=lambda pair: (pair[0], pair[1].player, pair[1].name))
    schedule = []
    for index, (actual, location) in enumerate(entries):
        if start + index < cap:
            schedule.append((location, (start + index) / cap, actual))
    return schedule