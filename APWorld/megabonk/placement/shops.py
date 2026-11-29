import logging

from .simulation import allGoalsMet, simulate

def preferMiddleShopRewards(world):
    multiworld = world.multiworld
    shops = []
    for name in world.shopLocationNames:
        shops.append(world.get_location(name))
    if not shops:
        return
    shopSet = set(shops)
    spheres = reachableSpheres(multiworld)
    originallyReachable = set()
    for sphere in spheres:
        originallyReachable.update(sphere)
    localChecks = set()
    for location in originallyReachable:
        if location.player == world.player and location not in shopSet:
            localChecks.add(location)
    if not localChecks:
        return
    ranks = {}
    count = 0
    for sphere in spheres:
        checks = sphere & localChecks
        midpoint = (count + len(checks) / 2) / len(localChecks)
        for location in checks:
            ranks[location] = midpoint
        count += len(checks)
    candidates = []
    for location in ranks:
        if location.locked or location.item is None:
            continue
        if location.item.player != world.player or not location.item.advancement:
            continue
        if location.item.name in ("Starting Slot - Weapon", "Starting Slot - Tome"):
            continue
        if 0.4 <= ranks[location] <= 0.6:
            candidates.append(location)
    candidates.sort(key=lambda location: (location.player, location.name))
    world.random.shuffle(candidates)
    from .slots import SLOT_ITEMS
    changed = 0
    attempts = 0
    allState = multiworld.get_all_state()
    for shop in shops:
        if shop.locked or shop.item is None or not shop.item.advancement or shop.item.name in SLOT_ITEMS:
            continue
        for candidate in candidates[:32]:
            if attempts >= 128:
                break
            if not shop.can_fill(allState, candidate.item, False):
                continue
            if not candidate.can_fill(allState, shop.item, False):
                continue
            attempts += 1
            swapItems(shop, candidate)
            try:
                reachable = set()
                for sphere in reachableSpheres(multiworld):
                    reachable.update(sphere)
                valid = originallyReachable <= reachable and allGoalsMet(multiworld, simulate(multiworld))
            except Exception:
                swapItems(shop, candidate)
                raise
            if valid:
                candidates.remove(candidate)
                shop.locked = True
                changed += 1
                break
            swapItems(shop, candidate)
    fallback = None
    if not changed:
        fallback = "No safe middle-game candidate or no eligible shop progression"
    world.shopPacingStats = dict(attempts=attempts, accepted=changed, fallback=fallback)
    logging.info("%s: moved %s shop progression rewards toward the 40–60%% check-access band (best effort)",
                 world.player_name, changed)

def reachableSpheres(multiworld):
    spheres = []
    for sphere in multiworld.get_spheres():
        if not sphere:
            break
        spheres.append(sphere)
    return spheres

def swapItems(left, right):
    left.item, right.item = right.item, left.item
    left.item.location, right.item.location = left, right