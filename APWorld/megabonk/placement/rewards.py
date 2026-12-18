from ..catalog.ids import isChestLocation
from ..catalog.items import SLOT_ITEMS
from .difficulty import equipmentContext, questDifficulty
from .shops import swapItems
from .simulation import allGoalsMet, simulate

MAX_REWARD_SWAP_ATTEMPTS = 32


def preferRewards(world):
    multiworld = world.multiworld
    context = equipmentContext(world)
    quests = {}
    for quest in world.quests:
        if quest.get('location_name'):
            quests[quest['location_name']] = questDifficulty(quest, equipment=context)['score']
        for entry in quest.get('locations', ()):
            quests[entry['location_name']] = questDifficulty(
                quest, equipment=context, character=entry.get('character'))['score']
    baseline = simulate(multiworld)
    placementState = baseline.state
    ranks = {}
    for wave, sphere in enumerate(baseline.spheres):
        for location in sphere:
            ranks[location] = wave
    locations = []
    for location in ranks:
        if location.player != world.player or location.address is None or location.locked or location.item is None:
            continue
        if location.name.startswith('Quest - ') or isChestLocation(location.name):
            locations.append(location)
    locations.sort(key=lambda location: location.name)
    preference = int(world.options.reward_preference)
    jitter = {}
    for location in locations:
        jitter[location] = world.random.uniform(-0.15, 0.15)
    maxWave = 1
    for wave in ranks.values():
        if wave > maxWave:
            maxWave = wave
    def locationValue(location):
        quest = location.name.startswith('Quest - ')
        source = 0.0
        if preference == 1 and quest:
            source = 0.45
        elif preference == 2 and not quest:
            source = 0.45
        if quest:
            difficulty = 1 / (1 + quests.get(location.name, 0) / 100)
        else:
            difficulty = 0.6
        earliness = 1 - ranks[location] / maxWave
        return source + 0.45 * difficulty + 0.35 * earliness + jitter[location]
    world.random.shuffle(locations)
    attempts = 0
    accepted = 0
    for index, left in enumerate(locations):
        for right in locations[index + 1:index + 33]:
            if attempts >= MAX_REWARD_SWAP_ATTEMPTS:
                break
            leftImportance = itemImportance(left.item, world.player)
            rightImportance = itemImportance(right.item, world.player)
            if (rightImportance - leftImportance) * (locationValue(left) - locationValue(right)) <= 0.01:
                continue
            if not left.can_fill(placementState, right.item, False) or not right.can_fill(placementState, left.item, False):
                continue
            attempts += 1
            swapItems(left, right)
            try:
                proposal = simulate(multiworld)
                valid = baseline.reachable <= proposal.reachable and allGoalsMet(multiworld, proposal)
            except Exception:
                swapItems(left, right)
                raise
            if valid:
                accepted += 1
                baseline = proposal
            else:
                swapItems(left, right)
        if attempts >= MAX_REWARD_SWAP_ATTEMPTS:
            break
    world.rewardPacingStats = dict(attempts=attempts, accepted=accepted, preference=world.options.reward_preference.current_key)

def itemImportance(item, player):
    if not item.advancement:
        if item.useful:
            return 0.25
        return 0.0
    if item.player == player and (item.name.startswith('Character - ') or item.name in SLOT_ITEMS):
        return 3.0
    return 1.0
