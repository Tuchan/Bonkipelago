from dataclasses import dataclass
from BaseClasses import CollectionState
from Options import OptionError

@dataclass
class Simulation:
    state: CollectionState
    spheres: list
    unreachable: set

    @property
    def reachable(self):
        found = set()
        for sphere in self.spheres:
            found.update(sphere)
        return found

def simulate(multiworld):
    state = CollectionState(multiworld)
    pending = set(multiworld.get_filled_locations())
    spheres = []
    while pending:
        sphere = set()
        for location in pending:
            if location.can_reach(state):
                sphere.add(location)
        if not sphere:
            break
        spheres.append(sphere)
        ordered = sorted(sphere, key=lambda location: (location.player, location.name))
        for location in ordered:
            state.collect(location.item, True, location)
        pending -= sphere
    return Simulation(state, spheres, pending)

def validateWorld(world, simulation=None):
    result = simulation or simulate(world.multiworld)
    if not world.goalMet(result.state, exact=True):
        raise OptionError(f"{world.player_name}: the final placements cannot satisfy the selected goals; "
                          "check required characters, map access, equipment, and progress thresholds")
    if int(world.options.accessibility) == 0:
        missing = []
        for location in result.unreachable:
            if location.player == world.player or location.item.player == world.player:
                missing.append(location)
        if missing:
            ordered = sorted(missing, key=lambda location: (location.player, location.name))
            labels = []
            for location in ordered[:5]:
                labels.append(str(location))
            names = ", ".join(labels)
            raise OptionError(f"{world.player_name}: full accessibility leaves unreachable checks/items: {names}")
    return result

def allGoalsMet(multiworld, simulation):
    for player, world in multiworld.worlds.items():
        if player not in multiworld.player_ids:
            continue
        if hasattr(world, "goalMet"):
            met = world.goalMet(simulation.state, exact=True)
        else:
            met = multiworld.has_beaten_game(simulation.state, player)
        if not met:
            return False
    return True

def checkRanks(world, simulation):
    shops = set(getattr(world, "shopLocationNames", ()))
    checks = set()
    for location in simulation.reachable:
        if location.player == world.player and location.address is not None and location.name not in shops:
            checks.add(location)
    ranks = {}
    count = 0
    total = len(checks)
    for sphere in simulation.spheres:
        local = sphere & checks
        if total:
            midpoint = (count + len(local) / 2) / total
        else:
            midpoint = 0
        for location in sphere:
            ranks[location] = midpoint
        count += len(local)
    return ranks