from ..catalog.names import characterItem
from .shops import swapItems
from .simulation import allGoalsMet, checkRanks, simulate


def preferLaterCharacters(world):
    targets = {characterItem(name) for name in world.goalSpec.preferredLateCharacters(world.characters)}
    targets.difference_update(item.name for item in world.multiworld.precollected_items[world.player])
    if not targets:
        return

    result = simulate(world.multiworld)
    ranks = checkRanks(world, result)
    sources = []
    others = []
    for location in ranks:
        if location.locked or location.address is None or location.item.player != world.player:
            continue
        if location.item.name in targets:
            sources.append(location)
        elif location.item.name in world.characterItems:
            others.append(location)
    if not others:
        return
    sources.sort(key=lambda loc: (ranks[loc], loc.player, loc.name))
    attempts = 0
    for source in sources:
        if ranks[source] >= 0.5:
            continue
        candidates = sorted(others, key=lambda loc: (-ranks[loc], loc.player, loc.name))
        for candidate in candidates:
            if attempts >= 32:
                return
            if candidate.player != source.player or ranks[candidate] <= ranks[source]:
                continue
            if not (source.can_fill(result.state, candidate.item, False)
                    and candidate.can_fill(result.state, source.item, False)):
                continue
            attempts += 1
            swapItems(source, candidate)
            try:
                proposal = simulate(world.multiworld)
                nextRanks = checkRanks(world, proposal)
                valid = (result.reachable <= proposal.reachable and nextRanks[candidate] > ranks[source]
                         and allGoalsMet(world.multiworld, proposal))
            except Exception:
                swapItems(source, candidate)
                raise
            if valid:
                candidate.locked = True
                others.remove(candidate)
                result = proposal
                ranks = nextRanks
                break
            swapItems(source, candidate)
