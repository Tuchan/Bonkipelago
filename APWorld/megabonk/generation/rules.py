import json
import zipfile
from pathlib import Path
from types import SimpleNamespace

from BaseClasses import CollectionState, LocationProgressType
from Options import OptionError
from worlds.generic.Rules import add_rule

from ..catalog.ids import chestLocationName, isChestLocation
from ..catalog.items import (
    CHEST_TYPE_NAMES,
    CHEST_UNLOCK,
    DIFFICULTY_UNLOCK,
    MICROWAVE_TIER_NAMES,
    MICROWAVE_UNLOCK,
    POT_TYPES,
    POT_UNLOCK,
    PROGRESSIVE_TOME_SLOT,
    PROGRESSIVE_WEAPON_SLOT,
    SHOP_ARCHIPELAGO_CHEST,
    SHRINE_CHARGE,
)
from ..catalog.load import BOSSES, MAP_TIERS, TIER_MAP, TIER_RANK, TOMES, WEAPONS
from ..catalog.names import characterItem, tomeItem, weaponItem
from ..options import Chests, DifficultyShrines, Microwave, Pots, ShrineRandomization
from .regions import ENEMY_TIERS, questTarget

def readManifest() -> dict:
    bundled = Path(__file__).resolve().parents[1] / "archipelago.json"
    if bundled.is_file():
        return json.loads(bundled.read_text())
    root = bundled.parent.parent
    archive = root.parent / root.name
    if root.name.endswith(".apworld") and archive.is_file() and zipfile.is_zipfile(archive):
        with zipfile.ZipFile(archive) as archiveFile:
            return json.loads(archiveFile.read("megabonk/archipelago.json").decode())
    raise FileNotFoundError(f"archipelago.json missing at {bundled}")

def readLogicVersion() -> int:
    value = readManifest()["logic_version"]
    if isinstance(value, bool) or not isinstance(value, int):
        raise ValueError("logic_version in archipelago.json must be an integer")
    return value

LOGIC_VERSION = readLogicVersion()
ORDINARY_CHEST_PRICE = 50
CHEST_INTRO = 6
SHOP_INTRO = 3
BATCH_EXTRAS = (1, 3, 6)

def prepareGates(world) -> None:
    baseline = characterBaseline(world)
    findable = len(world.characters) - baseline
    chestCount = int(world.options.chest_locations)
    shopCount = int(world.options.shop_locations)
    world.characterBaseline = baseline
    world.chestExtra = [0] * chestCount
    shopGates = bool(world.options.shop_character_requirements.value)
    world.shopExtra = gateNeeds(shopCount, SHOP_INTRO, findable) if shopGates else [0] * shopCount
    world.gatesCollapsed = findable == 0 and (
        chestCount > CHEST_INTRO or (shopGates and shopCount > SHOP_INTRO)
    )

def requestEarlyItem(world) -> None:
    from .pool import configuredMapFog
    if world.chestExtra and not int(world.options.archipelago_chests) and not any(
        item.name == SHOP_ARCHIPELAGO_CHEST for item in world.multiworld.precollected_items[world.player]
    ):
        world.multiworld.early_items[world.player][SHOP_ARCHIPELAGO_CHEST] = 1
        return
    names = configuredMapFog(world)
    if not names:
        return
    name = names[0]
    if name in world.precollected or name in world.options.start_inventory.value:
        return
    if name in world.options.forced_items.value:
        return
    world.multiworld.early_items[world.player][name] = 1

def applyQuestProgress(world) -> None:
    world.promoteTomes = bool(world.goalSpec.encounters())
    for quest in getattr(world, "quests", None) or ():
        if quest.get("kind") == "tome_level":
            world.promoteTomes = True
        tiers = placedTiers(quest)
        need = effectiveCombatNeed(world, quest, tiers)
        requireLoadout(world, quest, need)
        tierNeedsLoadout = False
        for tier in tiers:
            if effectiveCombatNeed(world, quest, [tier]):
                tierNeedsLoadout = True
                break
        if need or tierNeedsLoadout:
            world.promoteTomes = True
        progress = LocationProgressType.DEFAULT
        if rewardExcluded(quest):
            progress = LocationProgressType.EXCLUDED
        for name, _character in questChecks(quest):
            world.get_location(name).progress_type = progress

def assertRewardRoom(world, items) -> None:
    needed = 0
    for item in items:
        if item.advancement or item.useful:
            needed += 1
    openLocations = 0
    for location in world.multiworld.get_locations(world.player):
        if location.address is not None and location.progress_type != LocationProgressType.EXCLUDED:
            openLocations += 1
    if needed > openLocations:
        raise OptionError(
            f"Excluded quests leave {openLocations} locations for {needed} required items. "
            "Allow some of those quests to be progression, or add checks."
        )

def setRules(world) -> None:
    from .goals import configureGoal
    applyShopRules(world)
    setCharacterQuestRules(world)
    applyQuestRules(world)
    applyChestRules(world)
    configureGoal(world)
    assertOpening(world)

def applyShopRules(world) -> None:
    player = world.player
    baseline = world.characterBaseline
    names = getattr(world, "shopLocationNames", ())
    extras = world.shopExtra
    for index, name in enumerate(names):
        location = world.get_location(name)
        location.progress_type = LocationProgressType.DEFAULT
        extra = extras[index] if index < len(extras) else 0
        if extra <= 0:
            continue
        need = baseline + extra
        add_rule(
            location,
            lambda state, need=need, player=player: (
                state.count_from_list_unique(world.characterItems, player) >= need
            ),
        )

def setCharacterQuestRules(world) -> None:
    player = world.player
    for quest in world.quests:
        for entry in quest.get("locations") or ():
            item = characterItem(entry["character"])
            add_rule(
                world.get_location(entry["location_name"]),
                lambda state, item=item, player=player: state.has(item, player),
            )

def applyQuestRules(world) -> None:
    player = world.player
    for quest in getattr(world, "quests", None) or ():
        amount = int(quest.get("amount") or 1)
        if quest.get("kind") == "character_level" and quest.get("scope") == "global" and amount > len(world.characters):
            raise OptionError(
                f"{questLabel(quest)} needs {amount} characters, and only {len(world.characters)} are enabled."
            )
        for name, character in questChecks(quest):
            location = world.get_location(name)
            add_rule(location, routeRule(world, quest, character))
            if quest.get("kind") == "character_level" and quest.get("scope") == "global":
                add_rule(
                    location,
                    lambda state, amount=amount, player=player: (
                        state.count_from_list_unique(world.characterItems, player) >= amount
                    ),
                )

def applyChestRules(world) -> None:
    player = world.player
    baseline = world.characterBaseline
    needsUpgrade = int(world.options.archipelago_chests) == 0
    if needsUpgrade and world.chestExtra and (
        not int(world.options.chest_upgrade_steps) or not int(world.options.chest_upgrade_chests)
    ):
        raise OptionError(
            "Chest checks need starting AP chests or at least one upgrade step that adds a chest. "
            "A forced chest upgrade still needs an enabled step."
        )
    for character in world.characters:
        for number, extra in enumerate(world.chestExtra, start=1):
            if needsUpgrade:
                add_rule(world.get_location(chestLocationName(character, number)),
                         lambda state, player=player: state.has(SHOP_ARCHIPELAGO_CHEST, player))
            if extra <= 0:
                continue
            need = baseline + extra
            add_rule(
                world.get_location(chestLocationName(character, number)),
                lambda state, need=need, player=player: (
                    state.count_from_list_unique(world.characterItems, player) >= need
                ),
            )

def assertOpening(world) -> None:
    state = CollectionState(world.multiworld)
    state.update_reachable_regions(world.player)
    reachable = []
    for location in world.multiworld.get_locations(world.player):
        if location.address is None or location.progress_type == LocationProgressType.EXCLUDED:
            continue
        if location.can_reach(state):
            reachable.append(location)
    if not reachable:
        raise OptionError(
            "No reward checks can be reached with the starting characters and maps. "
            "Start with a character, a map, or a quest that is available immediately."
        )
    for location in reachable:
        if not isChestLocation(location.name):
            return
    owned = 0
    for item in world.multiworld.precollected_items[world.player]:
        if item.name == SHOP_ARCHIPELAGO_CHEST:
            owned += 1
    steps = min(owned, int(world.options.chest_upgrade_steps))
    spawn = int(world.options.archipelago_chests) + steps * int(world.options.chest_upgrade_chests)
    if spawn <= 0:
        raise OptionError(
            "The only reachable checks are Archipelago chests, and none can spawn. "
            "Raise Archipelago Chests, or start with Shop - Archipelago Chest."
        )

def routeRule(world, quest, character):
    player = world.player
    target, tiers = questTarget(quest)
    tiers = list(tiers) or [None]
    routes = []
    for tier in tiers:
        choices = []
        for who in ([character] if character else world.characters):
            enemies = quest.get("enemies") or [quest.get("enemy")]
            available = []
            for enemy in enemies:
                if tier in ENEMY_TIERS.get(enemy, ()):
                    available.append(enemy)
            if (quest.get("enemy") != "any" and available
                    and all(enemy in {"Ghost", "GreaterGhost", "GhostPurple", "GhostRed", "CalciumDad"} for enemy in available)
                    and tier in ("Desert 2", "Desert 3") and who != "Calcium"):
                continue
            proxy = SimpleNamespace(access_rule=lambda state: True)
            weapon = weaponRule(world, quest, who)
            if weapon:
                add_rule(proxy, weapon)
                if world.startingWeapons.get(who) != quest.get("weapon"):
                    if world.weaponSlotMax < 2:
                        continue
                    if world.weaponSlotStart < 2:
                        add_rule(proxy, lambda state: state.has(PROGRESSIVE_WEAPON_SLOT, player))
            if quest.get("kind") == "tome_level":
                targets = quest.get("tomes") or ([quest["tome"]] if quest.get("tome") != "any" else TOMES)
                items = tuple(tomeItem(name) for name in targets)
                add_rule(proxy, lambda state, items=items, player=player: state.has_any(items, player))
            interactable = interactableRule(world, quest)
            if interactable:
                add_rule(proxy, interactable)
            need = effectiveCombatNeed(world, quest, [tier] if tier else [])
            if need:
                if need[0] > world.weaponSlotMax or need[2] > world.tomeSlotMax:
                    continue
                addLoadout(world, proxy, need, who)
            choices.append((who, proxy.access_rule))
        if not choices and target == "every":
            raise OptionError(f"{questLabel(quest)} has no usable character/loadout on {tier}")
        routes.append((tier, choices))
    if not any(choices for _, choices in routes):
        raise OptionError(f"{questLabel(quest)} has no valid encounter for its assigned character and slot caps")
    def reachable(state):
        opened = []
        for tier, choices in routes:
            tierOpen = tier is None or state.can_reach(tier, "Region", player)
            someone = False
            for who, rule in choices:
                if state.has(characterItem(who), player) and rule(state):
                    someone = True
                    break
            opened.append(tierOpen and someone)
        if target == "every":
            return all(opened)
        return any(opened)
    return reachable

def characterBaseline(world) -> int:
    names = set()
    for item in world.multiworld.precollected_items[world.player]:
        if item.name in world.characterItems:
            names.add(item.name)
    for name, count in world.options.start_inventory.value.items():
        if count > 0 and name in world.characterItems:
            names.add(name)
    return len(names)

def gateNeeds(count: int, intro: int, findable: int) -> list[int]:
    first = min(max(intro, 0), max(count, 0))
    needs = [0] * first
    capped = max(findable, 0)
    for size, raw in zip(splitBatches(count - first), BATCH_EXTRAS):
        needs.extend([min(raw, capped)] * size)
    return needs

def splitBatches(count: int) -> tuple[int, int, int]:
    if count <= 0:
        return (0, 0, 0)
    base, remainder = divmod(count, 3)
    counts = []
    for index in range(3):
        extra = 1 if index < remainder else 0
        counts.append(base + extra)
    return tuple(counts)

def effectiveCombatNeed(world, quest, tiers):
    need = combatNeed(quest, tiers)
    if quest.get("combat_logic", "standard") != "expert":
        tierRanks = []
        for tier in tiers:
            if tier in TIER_RANK:
                tierRanks.append(TIER_RANK[tier])
        if tierRanks:
            tierRank = min(tierRanks)
            if quest.get("kind") == "survive_swarm":
                traversalRank = tierRank
            else:
                earlier = []
                for tier in tiers:
                    if tier not in TIER_RANK:
                        continue
                    if len(MAP_TIERS[TIER_MAP[tier]]) <= 1:
                        earlier.append(0)
                    else:
                        earlier.append(TIER_RANK[tier] - 1)
                traversalRank = min(earlier)
            if traversalRank:
                traversal = loadoutForRank(traversalRank)
                base = need or (0, 0, 0, 0)
                combined = []
                for index in range(4):
                    combined.append(max(base[index], traversal[index]))
                need = tuple(combined)
    if need is None:
        return None
    weaponSlots, weaponKinds, tomeSlots, tomeKinds = need
    weaponSlots = min(weaponSlots, world.weaponSlotMax)
    tomeSlots = min(tomeSlots, world.tomeSlotMax)
    return weaponSlots, min(weaponKinds, weaponSlots), tomeSlots, min(tomeKinds, tomeSlots)

def combatNeed(quest, tiers):
    if quest.get("combat_logic", "standard") == "expert":
        return None
    kind = quest.get("kind")
    if kind not in ("kill", "weapon_kill", "survive_swarm", "greed_shrines", "complete_tier"):
        return None
    listed = []
    for tier in tiers:
        if tier in TIER_RANK:
            listed.append(tier)
    if not listed:
        return None
    enemies = quest.get("enemies") or [quest.get("enemy")]
    boss = kind == "complete_tier"
    if not boss and kind in ("kill", "weapon_kill"):
        boss = True
        for enemy in enemies:
            if enemy not in BOSSES:
                boss = False
                break
    if kind == "complete_tier" and quest.get("rule") == "every":
        rank = 0
        for tier in listed:
            rank = max(rank, TIER_RANK[tier])
        return loadoutForRank(rank)
    easiest = listed[0]
    for tier in listed[1:]:
        if TIER_RANK[tier] < TIER_RANK[easiest]:
            easiest = tier
    rank = TIER_RANK[easiest]
    if rank == 1 and not boss:
        return None
    return loadoutForRank(rank)

def loadoutForRank(rank: int):
    if rank <= 1:
        return (2, 2, 1, 1)
    if rank == 2:
        return (3, 3, 2, 2)
    return (4, 4, 3, 3)

def rewardExcluded(quest) -> bool:
    mode = quest.get("progression", "auto")
    if mode == "allow":
        return False
    if mode == "exclude":
        return True
    kind = quest.get("kind")
    count = quest.get("count")
    level = quest.get("level")
    if kind in ("kill", "weapon_kill") and isinstance(count, int) and count > 500:
        return True
    if kind in ("open_chest", "break_pot", "charge_shrine") and isinstance(count, int) and count > 25:
        return True
    if kind == "blow_microwave" and isinstance(count, int) and count > 3:
        return True
    if kind == "character_level" and isinstance(level, int) and level > 1:
        return True
    if kind == "run_level" and isinstance(level, int) and level > 50:
        return True
    if kind in ("weapon_level", "tome_level") and isinstance(level, int) and level > 10:
        return True
    seconds = quest.get("seconds")
    if kind == "survive_swarm" and isinstance(seconds, int) and seconds > 120:
        return True
    return False

def requireLoadout(world, quest, need) -> None:
    if not need:
        return
    weaponSlots, weaponKinds, tomeSlots, tomeKinds = need
    label = questLabel(quest)
    if weaponSlots > world.weaponSlotMax or tomeSlots > world.tomeSlotMax:
        raise OptionError(
            f"{label} needs {weaponSlots} weapon slots and {tomeSlots} tome slots. "
            f"The caps are {world.weaponSlotMax} weapon slots and {world.tomeSlotMax} tome slots."
        )
    if weaponKinds > len(WEAPONS) or tomeKinds > len(TOMES):
        raise OptionError(
            f"{label} needs {weaponKinds} distinct weapons and {tomeKinds} distinct tomes. "
            f"The pools have {len(WEAPONS)} weapons and {len(TOMES)} tomes."
        )

def questChecks(quest):
    locations = quest.get("locations")
    if locations:
        checks = []
        for entry in locations:
            checks.append((entry["location_name"], entry.get("character")))
        return checks
    name = quest.get("location_name")
    if not name:
        return []
    return [(name, None)]

def placedTiers(quest):
    kind, tiers = questTarget(quest)
    if kind == "menu":
        return []
    return list(tiers)

def questLabel(quest) -> str:
    return quest.get("description") or quest.get("location_name") or quest.get("id", "quest")

def weaponRule(world, quest, character):
    if quest.get("kind") not in ("weapon_kill", "weapon_level"):
        return None
    weapon = quest.get("weapon")
    if not weapon or weapon == "any":
        return None
    weapons = quest.get("weapons") or [weapon]
    player = world.player
    items = tuple(weaponItem(name) for name in weapons)
    if character is not None:
        if world.startingWeapons.get(character) in weapons:
            return None
        return lambda state, items=items, player=player: state.has_any(items, player)
    owners = []
    for name, starter in world.startingWeapons.items():
        if starter in weapons:
            owners.append(characterItem(name))
    owners = tuple(owners)
    return lambda state, items=items, owners=owners, player=player: (
        state.has_any(items, player) or any(state.has(owner, player) for owner in owners)
    )

def interactableRule(world, quest):
    kind = quest.get("kind")
    player = world.player
    every = bool(quest.get("all"))
    options = world.options
    if kind == "open_chest":
        mode = options.chests.value
        if mode == Chests.option_off:
            return None
        if mode == Chests.option_unlock:
            return lambda state, player=player: state.has(CHEST_UNLOCK, player)
        return oneOrAll(player, CHEST_TYPE_NAMES, every)
    if kind == "break_pot":
        mode = options.pots.value
        if mode == Pots.option_off:
            return None
        if mode == Pots.option_unlock:
            return lambda state, player=player: state.has(POT_UNLOCK, player)
        return oneOrAll(player, POT_TYPES, every)
    if kind == "charge_shrine":
        if options.shrine_randomization.value == ShrineRandomization.option_off:
            return None
        return lambda state, player=player: state.has(SHRINE_CHARGE, player)
    if kind == "blow_microwave":
        mode = options.microwave.value
        if mode == Microwave.option_off:
            return None
        if mode == Microwave.option_unlock:
            return lambda state, player=player: state.has(MICROWAVE_UNLOCK, player)
        picked = quest.get("rarities") or ()
        names = tuple(f"Microwave - {name}" for name in picked) or MICROWAVE_TIER_NAMES
        return oneOrAll(player, names, False)
    if kind == "greed_shrines":
        if options.difficulty_shrines.value == DifficultyShrines.option_off:
            return None
        return lambda state, player=player: state.has(DIFFICULTY_UNLOCK, player)
    return None

def oneOrAll(player, names, every):
    names = tuple(names)
    if every:
        return lambda state, names=names, player=player: state.has_all(names, player)
    return lambda state, names=names, player=player: state.has_any(names, player)

def addLoadout(world, location, need, character) -> None:
    weaponSlots, weaponKinds, tomeSlots, tomeKinds = need
    player = world.player
    weaponExtra = weaponSlots - world.weaponSlotStart
    tomeExtra = tomeSlots - world.tomeSlotStart
    if weaponExtra > 0:
        add_rule(
            location,
            lambda state, count=weaponExtra, player=player: state.has(PROGRESSIVE_WEAPON_SLOT, player, count),
        )
    if tomeExtra > 0:
        add_rule(
            location,
            lambda state, count=tomeExtra, player=player: state.has(PROGRESSIVE_TOME_SLOT, player, count),
        )
    if weaponKinds > 0:
        weapons = tuple(weaponItem(name) for name in WEAPONS)
        starters = world.startingWeapons
        add_rule(
            location,
            lambda state, need=weaponKinds, weapons=weapons, starters=starters, character=character, player=player: (
                distinctWeapons(state, player, weapons, starters, character) >= need
            ),
        )
    if tomeKinds > 0:
        tomes = tuple(tomeItem(name) for name in TOMES)
        add_rule(
            location,
            lambda state, need=tomeKinds, tomes=tomes, player=player: (
                state.count_from_list_unique(tomes, player) >= need
            ),
        )

def distinctWeapons(state, player, weapons, starters, character) -> int:
    owned = set()
    for name in weapons:
        if state.has(name, player):
            owned.add(name)
    if character is None:
        highest = 0
        for name in starters:
            if not state.has(characterItem(name), player):
                continue
            count = distinctWeapons(state, player, weapons, starters, name)
            if count > highest:
                highest = count
        return highest
    starter = starters.get(character)
    if starter and state.has(characterItem(character), player):
        owned.add(weaponItem(starter))
    return len(owned)