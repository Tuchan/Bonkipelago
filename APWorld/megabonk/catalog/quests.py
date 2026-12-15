from .load import (
    CHARACTERS,
    CHARACTER_LEVEL_MAX,
    ENEMIES,
    MAP_TIERS,
    MICROWAVE_COUNT_MAX,
    MICROWAVE_RARITIES,
    QUEST_LIMIT,
    QUEST_MAPS,
    QUEST_TIERS,
    RUN_LEVEL_MAX,
    TOMES,
    WEAPON_INDEX,
    WEAPON_KILL_MAX,
    WEAPON_LEVEL_MAX,
    WEAPONS,
)
from .names import displayName
from .ids import extraQuestIndex, staticQuestIndex, storedQuestId

PLURAL_WORDS = frozenset({
    "Skeleton", "Goblin", "Ghost", "Golem", "Mummy", "Scorpion", "Shooter",
    "Tank", "Slime", "Ghoul", "Bee", "Wisp", "Zombie", "Boomer", "Bush",
    "Bandit", "Head",
})

def pluralWord(word: str) -> str:
    if word.endswith(("s", "x", "ch", "sh")):
        return word + "es"
    if len(word) > 1 and word.endswith("y") and word[-2].lower() not in "aeiou":
        return word[:-1] + "ies"
    return word + "s"

def enemyLabel(enemy: str, plural: bool) -> str:
    label = displayName("enemies", enemy)
    if not plural:
        return label
    parts = label.split(" ")
    if parts[-1] in PLURAL_WORDS:
        parts[-1] = pluralWord(parts[-1])
        return " ".join(parts)
    return label

def questDescription(enemy: str, count: int) -> str:
    if enemy == "any":
        return "Defeat any enemy" if count == 1 else f"Kill {count} of any one enemy type"
    if count == 1:
        return f"Defeat {enemyLabel(enemy, False)}"
    return f"Kill {count} {enemyLabel(enemy, True)}"

OBJECTIVE_KINDS = {
    "open_chest": ("Open", "chest", "chests", "Open every chest on any tier"),
    "break_pot": ("Break", "pot", "pots", "Break every pot on any tier"),
    "charge_shrine": ("Charge", "shrine", "shrines", "Charge every shrine on any tier"),
}

OBJECTIVE_LOCATIONS = {
    "open_chest": ("Open Chests", "Open All Chests on Any Tier"),
    "break_pot": ("Break Pots", "Break All Pots on Any Tier"),
    "charge_shrine": ("Charge Shrines", "Charge All Shrines on Any Tier"),
}

def questAction(kind: str, enemy: str, mode: str) -> str:
    if kind == "kill":
        if enemy == "any":
            return "Defeat Any Enemy" if mode == "one" else "Kill Any One Enemy Type"
        if mode == "one":
            return f"Defeat {enemyLabel(enemy, False)}"
        return f"Kill {enemyLabel(enemy, True)}"
    counted, clear = OBJECTIVE_LOCATIONS[kind]
    if mode == "all":
        return clear
    return counted

def questLocationName(kind: str, enemy: str, mode: str, who: str) -> str:
    return f"Quest - {questAction(kind, enemy, mode)} - {who}"

def joinTiers(tiers, word: str) -> str:
    if len(tiers) == 2:
        return f"{tiers[0]} {word} {tiers[1]}"
    return ", ".join(tiers[:-1]) + f", {word} " + tiers[-1]

def completeAction(tiers, rule: str) -> str:
    tiers = list(tiers)
    forest_names = set(MAP_TIERS.get("Forest", ()))
    desert_names = set(MAP_TIERS.get("Desert", ()))
    grave_names = set(MAP_TIERS.get("Graveyard", ()))
    forest = []
    desert = []
    for name in tiers:
        if name in forest_names:
            forest.append(name)
        if name in desert_names:
            desert.append(name)
    grave = any(name in grave_names for name in tiers)
    full_forest = forest == list(MAP_TIERS.get("Forest", ()))
    full_desert = desert == list(MAP_TIERS.get("Desert", ()))
    if tiers == list(QUEST_TIERS):
        return "Complete Any Tier" if rule == "any" else "Complete Every Tier"
    if full_forest and not desert and not grave:
        return "Complete Any Forest Tier" if rule == "any" else "Complete Every Forest Tier"
    if full_desert and not forest and not grave:
        return "Complete Any Desert Tier" if rule == "any" else "Complete Every Desert Tier"
    if grave and not forest and not desert:
        return "Complete Graveyard"
    if full_forest and full_desert and not grave:
        if rule == "any":
            return "Complete Any Forest or Desert Tier"
        return "Complete Every Forest Tier and Every Desert Tier"
    if full_forest and grave and not desert:
        if rule == "any":
            return "Complete Any Forest Tier or Graveyard"
        return "Complete Every Forest Tier and Graveyard"
    if full_desert and grave and not forest:
        if rule == "any":
            return "Complete Any Desert Tier or Graveyard"
        return "Complete Every Desert Tier and Graveyard"
    if len(tiers) == 1:
        return f"Complete {tiers[0]}"
    if rule == "any":
        return f"Complete {joinTiers(tiers, 'or')}"
    return f"Complete {joinTiers(tiers, 'and')}"

def completeDescription(tiers, rule: str) -> str:
    return completeAction(tiers, rule).replace("Any", "any").replace("Every", "every").replace(" Tier", " tier")

def tierWhere(tiers):
    picked = tuple(tiers)
    if picked == QUEST_TIERS:
        return "Any Tier", "any tier"
    if picked == MAP_TIERS.get("Forest"):
        return "Any Forest Tier", "any Forest tier"
    if picked == MAP_TIERS.get("Desert"):
        return "Any Desert Tier", "any Desert tier"
    if picked == MAP_TIERS.get("Graveyard"):
        return "Graveyard", "Graveyard"
    listed = " or ".join(picked)
    return listed, listed

def surviveAction(seconds: int, tiers) -> str:
    unit = "Second" if seconds == 1 else "Seconds"
    return f"Survive the Final Swarm for {seconds} {unit} on {tierWhere(tiers)[0]}"

def surviveDescription(seconds: int, tiers) -> str:
    unit = "second" if seconds == 1 else "seconds"
    return f"Survive the final swarm for {seconds} {unit} on {tierWhere(tiers)[1]}"

def greedAction(live: bool, tiers) -> str:
    where = tierWhere(tiers)[0]
    if live:
        return f"Activate All Greed Shrines and Finish {where}"
    return f"Activate All Greed Shrines on {where}"

def greedDescription(live: bool, tiers) -> str:
    where = tierWhere(tiers)[1]
    if live:
        return f"Activate all greed shrines and finish {where}"
    return f"Activate all greed shrines on {where}"

def weaponLabel(weapon: str) -> str:
    label = []
    for index, char in enumerate(weapon):
        if index and char.isupper() and weapon[index - 1].islower():
            label.append(" ")
        label.append(char)
    return "".join(label)

def weaponKillAction(count: int, weapon: str, tiers) -> str:
    if weapon == "any":
        return f"Kill {count} with Any One Weapon on {tierWhere(tiers)[0]}"
    return f"Kill {count} with the {weaponLabel(weapon)} on {tierWhere(tiers)[0]}"

def weaponKillDescription(count: int, weapon: str, tiers) -> str:
    if weapon == "any":
        return f"Kill {count} with any one weapon on {tierWhere(tiers)[1]}"
    return f"Kill {count} with the {weaponLabel(weapon)} on {tierWhere(tiers)[1]}"

def weaponLevelAction(level: int, weapon: str, tiers) -> str:
    if weapon == "any":
        return f"Upgrade Any Weapon to level {level} on {tierWhere(tiers)[0]}"
    return f"Upgrade the {weaponLabel(weapon)} to level {level} on {tierWhere(tiers)[0]}"

def weaponLevelDescription(level: int, weapon: str, tiers) -> str:
    if weapon == "any":
        return f"Upgrade any weapon to level {level} on {tierWhere(tiers)[1]}"
    return f"Upgrade the {weaponLabel(weapon)} to level {level} on {tierWhere(tiers)[1]}"

def characterLevelAction(level: int, amount: int) -> str:
    if amount <= 0:
        return f"Reach Rank {level}"
    if amount == 1:
        return f"Reach Rank {level} on Any Character"
    return f"Reach Rank {level} on Any {amount} Characters"

def characterLevelDescription(level: int, amount: int) -> str:
    if amount <= 0:
        return f"Reach rank {level}"
    if amount == 1:
        return f"Reach rank {level} on any character"
    return f"Reach rank {level} on any {amount} characters"

def runLevelAction(level: int, tiers) -> str:
    return f"Reach Level {level} on {tierWhere(tiers)[0]}"

def runLevelDescription(level: int, tiers) -> str:
    return f"Reach level {level} on {tierWhere(tiers)[1]}"

def microwavePhrase(count: int, rarities, title: bool) -> str:
    picked = tuple(rarities)
    noun = "Microwave" if count == 1 else "Microwaves"
    if not title:
        noun = noun.lower()
    if not picked or picked == MICROWAVE_RARITIES:
        return noun
    if len(picked) == 1:
        return f"{picked[0]} {noun}"
    return f"{' or '.join(picked)} {noun}"

def microwaveAction(count: int, rarities) -> str:
    return f"Blow Up {count} {microwavePhrase(count, rarities, True)}"

def microwaveDescription(count: int, rarities) -> str:
    return f"Blow up {count} {microwavePhrase(count, rarities, False)}"

def placeTiers(action: str, description: str, tiers) -> tuple[str, str]:
    if tuple(tiers) == tuple(QUEST_TIERS):
        return action, description
    where, where_text = tierWhere(tiers)
    return f"{action} on {where}", f"{description} on {where_text}"

def objectiveDescription(kind: str, count: int, clear_tier: bool) -> str:
    verb, one, many, clear = OBJECTIVE_KINDS[kind]
    if clear_tier:
        return clear
    noun = one if count == 1 else many
    return f"{verb} {count} {noun}"

def questPool(entry, index) -> list[str]:
    raw = entry.get("characters", None)
    if raw is None:
        return list(CHARACTERS)
    if not isinstance(raw, (list, tuple)):
        raise ValueError(f"quest {index} characters must be a list of character ids")
    known = set(CHARACTERS)
    picked = []
    for name in raw:
        character = str(name).strip()
        if character not in known:
            raise ValueError(f"quest {index} character '{character}' is not a character id")
        if character not in picked:
            picked.append(character)
    if not picked:
        raise ValueError(f"quest {index} needs at least one character")
    order = {name: i for i, name in enumerate(CHARACTERS)}
    picked.sort(key=lambda name: order[name])
    return picked

def questCharacterCount(entry, index, poolSize: int) -> int:
    raw = entry.get("character_count", None)
    if raw is None:
        return poolSize
    if isinstance(raw, bool) or not isinstance(raw, (int, str)):
        raise ValueError(f"quest {index} character_count must be a number")
    if isinstance(raw, str):
        text = raw.strip()
        if not text.isdigit():
            raise ValueError(f"quest {index} character_count must be a number")
        count = int(text)
    else:
        count = raw
    if count < 1 or count > poolSize:
        raise ValueError(f"quest {index} character_count must be from 1 to {poolSize}")
    return count

def questMaps(entry, index) -> list[str]:
    raw = entry.get("maps", None)
    if raw is None:
        return list(QUEST_MAPS)
    if not isinstance(raw, (list, tuple)):
        raise ValueError(f"quest {index} maps must be a list of Forest, Desert, or Graveyard")
    known = {name.lower(): name for name in QUEST_MAPS}
    picked = []
    for name in raw:
        map_name = known.get(str(name).strip().lower())
        if map_name is None:
            raise ValueError(f"quest {index} map '{name}' is not Forest, Desert, or Graveyard")
        if map_name not in picked:
            picked.append(map_name)
    if not picked:
        raise ValueError(f"quest {index} needs at least one map")
    picked.sort(key=lambda name: QUEST_MAPS.index(name))
    return picked

def questRarities(raw, index) -> list[str]:
    if raw is None:
        return list(MICROWAVE_RARITIES)
    if not isinstance(raw, (list, tuple)):
        raise ValueError(f"quest {index} rarities must be a list of Common, Rare, Epic, or Legendary")
    known = {name.lower(): name for name in MICROWAVE_RARITIES}
    picked = []
    for name in raw:
        rarity = known.get(str(name).strip().lower())
        if rarity is None:
            raise ValueError(f"quest {index} rarity '{name}' is not Common, Rare, Epic, or Legendary")
        if rarity not in picked:
            picked.append(rarity)
    if not picked or len(picked) == len(MICROWAVE_RARITIES):
        return list(MICROWAVE_RARITIES)
    picked.sort(key=lambda name: MICROWAVE_RARITIES.index(name))
    return picked

def questTiers(raw, index) -> list[str]:
    if not isinstance(raw, (list, tuple)):
        raise ValueError(f"quest {index} tiers must be a list of tier names")
    known = {name.lower(): name for name in QUEST_TIERS}
    picked = []
    for name in raw:
        tier = known.get(str(name).strip().lower())
        if tier is None:
            raise ValueError(f"quest {index} tier '{name}' is not a tier")
        if tier not in picked:
            picked.append(tier)
    if not picked:
        raise ValueError(f"quest {index} needs at least one tier")
    picked.sort(key=lambda name: QUEST_TIERS.index(name))
    return picked

def questWeapon(entry, index) -> str:
    weapon = str(entry.get("weapon", "")).strip()
    if weapon.lower() == "any":
        return "any"
    if weapon not in WEAPON_INDEX:
        raise ValueError(f"quest {index} weapon '{weapon}' is not a weapon id")
    return weapon

def questTargets(entry, index, plural, singular, known, default):
    raw = entry.get(plural)
    if raw is None:
        raw = entry.get(singular, default)
    if isinstance(raw, str):
        raw = [raw]
    if not isinstance(raw, (list, tuple)) or not raw:
        raise ValueError(f"quest {index} {plural} must be a nonempty list or any")
    picked = set()
    for value in raw:
        name = str(value).strip()
        if name.lower() == "any":
            picked.add("any")
        elif name in known:
            picked.add(name)
        else:
            raise ValueError(f"quest {index} {singular} '{name}' is not a {singular} id")
    if "any" in picked or picked == set(known):
        return []
    names = []
    for name in known:
        if name in picked:
            names.append(name)
    return names

def targetQuestAction(kind, count, enemies, weapons, count_mode, tiers, title=False):
    enemy_text = "enemies" if not enemies else " or ".join(enemyLabel(name, count != 1) for name in enemies)
    weapon_text = "any weapon" if not weapons else "the " + " or ".join(displayName("weapons", name) for name in weapons)
    if kind == "weapon_level":
        action = f"Upgrade {weapon_text} to level {count}"
    elif kind == "weapon_kill":
        if count_mode == "per_target":
            weapon_text = "any one weapon" if not weapons else "any one of " + " or ".join(displayName("weapons", name) for name in weapons)
        action = f"Kill {count} {enemy_text} with {weapon_text}"
    else:
        if count_mode == "per_target":
            enemy_text = "any one enemy type" if not enemies else "any one of " + " or ".join(enemyLabel(name, False) for name in enemies)
            action = f"Kill {count} of {enemy_text}"
        else:
            action = f"Kill {count} {enemy_text}"
    return f"{action} on {tierWhere(tiers)[0 if title else 1]}"

def questBounded(raw, index, field: str, limit: int) -> int:
    if isinstance(raw, bool) or not isinstance(raw, (int, str)):
        raise ValueError(f"quest {index} {field} must be a number")
    if isinstance(raw, str):
        text = raw.strip()
        if not text.isdigit():
            raise ValueError(f"quest {index} {field} must be a number")
        value = int(text)
    else:
        value = raw
    if value < 1 or value > limit:
        raise ValueError(f"quest {index} {field} must be from 1 to {limit}")
    return value

def questLive(entry, index) -> bool:
    raw = entry.get("live", None)
    if raw is None:
        return False
    if isinstance(raw, bool):
        return raw
    if isinstance(raw, int) and not isinstance(raw, bool) and raw in (0, 1):
        return raw == 1
    if isinstance(raw, str):
        text = raw.strip().lower()
        if text in ("true", "on", "yes", "1"):
            return True
        if text in ("false", "off", "no", "0", ""):
            return False
    raise ValueError(f"quest {index} live must be true or false")

def questSeconds(raw, index) -> int:
    if isinstance(raw, bool) or not isinstance(raw, (int, str)):
        raise ValueError(f"quest {index} seconds must be a number")
    if isinstance(raw, str):
        text = raw.strip()
        if not text.isdigit():
            raise ValueError(f"quest {index} seconds must be a number")
        seconds = int(text)
    else:
        seconds = raw
    if seconds < 1 or seconds > 3600:
        raise ValueError(f"quest {index} seconds must be from 1 to 3600")
    return seconds

def questTierList(entry, index) -> list[str]:
    raw = entry.get("tiers", None)
    if raw is not None:
        return questTiers(raw, index)
    if entry.get("maps", None) is not None:
        expanded = []
        for name in questMaps(entry, index):
            expanded.extend(MAP_TIERS[name])
        return expanded
    return list(QUEST_TIERS)

def namedLocations(scope: str, action: str, index_for, pool):
    if scope == "global":
        return f"Quest - {action} - Global", storedQuestId(index_for("Global")), None
    locations = []
    for character in pool:
        locations.append({
            "character": character,
            "location_name": f"Quest - {action} - {character}",
            "location_id": storedQuestId(index_for(character)),
        })
    return locations[0]["location_name"], None, locations

def questCount(entry, index):
    raw = entry.get("count", 1)
    if isinstance(raw, str) and raw.strip().lower() == "all":
        return 1, True
    flag = entry.get("all")
    if flag is True or flag == 1 or (isinstance(flag, str) and flag.strip().lower() in ("true", "all", "yes")):
        return 1, True
    try:
        return int(raw), False
    except (TypeError, ValueError):
        raise ValueError(f"quest {index} count must be a number or all") from None

def normalizeQuests(raw) -> list[dict]:
    if len(raw) > QUEST_LIMIT:
        raise ValueError(f"quests has {len(raw)} entries; the limit is {QUEST_LIMIT}")
    known = set(ENEMIES)
    seen = {}
    used_ids = set()
    quests = []
    for index, entry in enumerate(raw, start=1):
        if not isinstance(entry, dict):
            raise ValueError(f"quest {index} must be a mapping with scope, kind, and count")
        scope = str(entry.get("scope", "")).strip().lower()
        kind = str(entry.get("kind", "kill")).strip().lower()
        enemy = str(entry.get("enemy", "")).strip()
        if enemy.lower() == "any":
            enemy = "any"
        enemies = weapons = None
        count_mode = "combined"
        if kind in ("kill", "weapon_kill"):
            enemies = questTargets(entry, index, "enemies", "enemy", ENEMIES, "any" if kind == "weapon_kill" else "")
            enemy = enemies[0] if enemies else "any"
            count_mode = str(entry.get("count_mode", "combined")).strip().lower()
            if count_mode not in ("combined", "per_target"):
                raise ValueError(f"quest {index} count_mode must be combined or per_target")
        if kind in ("weapon_kill", "weapon_level"):
            weapons = questTargets(entry, index, "weapons", "weapon", WEAPONS, "")
            entry = dict(entry, weapon=weapons[0] if weapons else "any")
        if scope not in ("global", "character"):
            raise ValueError(f"quest {index} scope must be global or character")
        pool = None
        characterCount = None
        if scope == "character":
            pool = questPool(entry, index)
            characterCount = questCharacterCount(entry, index, len(pool))
        tiers = None
        rule = None
        seconds = None
        live = None
        if kind == "complete_tier":
            tiers = questTierList(entry, index)
            rule = str(entry.get("rule", "any")).strip().lower()
            if rule not in ("any", "every"):
                raise ValueError(f"quest {index} rule must be any or every")
            enemy = ""
            count = 1 if rule == "any" else len(tiers)
            clear_tier = rule == "any"
            description = completeDescription(tiers, rule)
            action = completeAction(tiers, rule)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "survive_swarm":
            has_seconds = entry.get("seconds", None) is not None
            has_minutes = entry.get("minutes", None) is not None
            if entry.get("groups", None) is not None and not has_seconds and not has_minutes and entry.get("tiers", None) is None:
                raise ValueError(f"quest {index} survive_swarm uses seconds and tiers")
            if has_seconds:
                seconds = questSeconds(entry.get("seconds"), index)
            elif has_minutes:
                seconds = questSeconds(entry.get("minutes"), index) * 60
                if seconds > 3600:
                    raise ValueError(f"quest {index} seconds must be from 1 to 3600")
            else:
                seconds = 60
            tiers = questTierList(entry, index)
            enemy = ""
            count = seconds
            clear_tier = False
            description = surviveDescription(seconds, tiers)
            action = surviveAction(seconds, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "weapon_kill":
            weapon = questWeapon(entry, index)
            count, clear_tier = questCount(entry, index)
            if clear_tier:
                raise ValueError(f"quest {index} weapon_kill uses a count, not all")
            count = questBounded(count, index, "count", WEAPON_KILL_MAX)
            tiers = questTierList(entry, index)
            enemy = ""
            clear_tier = False
            description = weaponKillDescription(count, weapon, tiers)
            action = weaponKillAction(count, weapon, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "weapon_level":
            weapon = questWeapon(entry, index)
            raw_level = entry.get("level", None)
            if raw_level is None:
                raw_level = entry.get("count", 1)
            level = questBounded(raw_level, index, "level", WEAPON_LEVEL_MAX)
            tiers = questTierList(entry, index)
            enemy = ""
            count = level
            clear_tier = False
            description = weaponLevelDescription(level, weapon, tiers)
            action = weaponLevelAction(level, weapon, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "tome_level":
            tomes = questTargets(entry, index, "tomes", "tome", TOMES, "")
            level = questBounded(entry.get("level", entry.get("count", 1)), index, "level", WEAPON_LEVEL_MAX)
            tiers = questTierList(entry, index)
            count, clear_tier, enemy = level, False, ""
            target = "the " + " or ".join(displayName("tomes", t) for t in tomes) + " tome" if tomes else "any tome"
            action = f"Upgrade {target} to level {level} on {tierWhere(tiers)[0]}"
            description = f"Upgrade {target} to level {level} on {tierWhere(tiers)[1]}"
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "character_level":
            raw_level = entry.get("level", None)
            if raw_level is None:
                raw_level = entry.get("count", 1)
            level = questBounded(raw_level, index, "level", CHARACTER_LEVEL_MAX)
            amount = 1
            if scope == "global":
                raw_amount = entry.get("amount", 1)
                amount = questBounded(raw_amount, index, "amount", len(CHARACTERS))
            enemy = ""
            count = level
            clear_tier = False
            shown = amount if scope == "global" else 0
            description = characterLevelDescription(level, shown)
            action = characterLevelAction(level, shown)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action: extraQuestIndex(action, who), pool
            )
        elif kind == "run_level":
            raw_level = entry.get("level", None)
            if raw_level is None:
                raw_level = entry.get("count", 1)
            level = questBounded(raw_level, index, "level", RUN_LEVEL_MAX)
            tiers = questTierList(entry, index)
            enemy = ""
            count = level
            clear_tier = False
            description = runLevelDescription(level, tiers)
            action = runLevelAction(level, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "blow_microwave":
            count, clear_tier = questCount(entry, index)
            if clear_tier:
                raise ValueError(f"quest {index} blow_microwave uses a count, not all")
            count = questBounded(count, index, "count", MICROWAVE_COUNT_MAX)
            rarities = questRarities(entry.get("rarities", None), index)
            tiers = questTierList(entry, index)
            enemy = ""
            clear_tier = False
            description = microwaveDescription(count, rarities)
            action = microwaveAction(count, rarities)
            action, description = placeTiers(action, description, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "greed_shrines":
            live = questLive(entry, index)
            tiers = questTierList(entry, index)
            enemy = ""
            count = 1
            clear_tier = True
            description = greedDescription(live, tiers)
            action = greedAction(live, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
            )
        elif kind == "kill":
            count, clear_tier = questCount(entry, index)
            if clear_tier:
                raise ValueError(f"quest {index} kill objectives use a count, not all")
            if enemy != "any" and enemy not in known:
                raise ValueError(f"quest {index} enemy '{enemy}' is not an enemy id")
            if count < 1 or count > 2_147_483_647:
                raise ValueError(f"quest {index} count must be from 1 to 2147483647")
            tiers = questTierList(entry, index)
            description = questDescription(enemy, count)
            mode = "one" if count == 1 else "many"
            action = questAction(kind, enemy, mode)
            action, description = placeTiers(action, description, tiers)
            key = (scope, kind, enemy, mode, tuple(tiers))
            if tuple(tiers) == tuple(QUEST_TIERS):
                name, location_id, locations = expandQuestLocations(scope, kind, enemy, mode, pool)
            else:
                name, location_id, locations = namedLocations(
                    scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
                )
        elif kind in OBJECTIVE_KINDS:
            count, clear_tier = questCount(entry, index)
            enemy = ""
            if not clear_tier and (count < 1 or count > 2_147_483_647):
                raise ValueError(f"quest {index} count must be from 1 to 2147483647 or all")
            tiers = questTierList(entry, index)
            mode = "all" if clear_tier else "count"
            if clear_tier and tuple(tiers) != tuple(QUEST_TIERS):
                phrase, title = {
                    "open_chest": ("Open every chest", "Open All Chests"),
                    "break_pot": ("Break every pot", "Break All Pots"),
                    "charge_shrine": ("Charge every shrine", "Charge All Shrines"),
                }[kind]
                where, where_text = tierWhere(tiers)
                description = f"{phrase} on {where_text}"
                action = f"{title} on {where}"
            else:
                description = objectiveDescription(kind, count, clear_tier)
                action = questAction(kind, "", mode)
                action, description = placeTiers(action, description, tiers)
            key = (scope, kind, mode, tuple(tiers))
            if tuple(tiers) == tuple(QUEST_TIERS):
                name, location_id, locations = expandQuestLocations(scope, kind, enemy, mode, pool)
            else:
                name, location_id, locations = namedLocations(
                    scope, action, lambda who, action=action, tiers=tuple(tiers): extraQuestIndex(action, who, tiers), pool
                )
        else:
            raise ValueError(
                f"quest {index} kind must be kill, open_chest, break_pot, charge_shrine, complete_tier, survive_swarm, weapon_kill, weapon_level, tome_level, character_level, run_level, blow_microwave, or greed_shrines"
            )
        flexible = (
            kind == "kill" and (not enemies or len(enemies) > 1)
            or weapons is not None and (not weapons or len(weapons) > 1)
            or kind == "weapon_kill" and bool(enemies)
        )
        if flexible:
            value = level if kind == "weapon_level" else count
            action = targetQuestAction(kind, value, enemies, weapons, count_mode, tiers, True)
            description = targetQuestAction(kind, value, enemies, weapons, count_mode, tiers)
            key = (scope, kind, action)
            name, location_id, locations = namedLocations(
                scope, action, lambda who, action=action, tiers=tuple(tiers) if tiers is not None else None: extraQuestIndex(action, who, tiers), pool
            )
        if key in seen:
            raise ValueError(f"quest {index} is the same objective as quest {seen[key]} ({name})")
        seen[key] = index
        quest = {
            "id": str(index),
            "scope": scope,
            "kind": kind,
            "enemy": enemy,
            "count": "all" if clear_tier else count,
            "all": clear_tier,
            "character": scope == "character",
            "description": description,
            "reward": "Archipelago Unlock",
        }
        if tiers is not None:
            quest["tiers"] = tiers
        if rule is not None:
            quest["rule"] = rule
        if seconds is not None:
            quest["seconds"] = seconds
        if live is not None:
            quest["live"] = live
        if kind in ("weapon_kill", "weapon_level"):
            quest["weapon"] = weapon
            if len(weapons or []) > 1:
                quest["weapons"] = weapons
        if kind in ("kill", "weapon_kill"):
            quest["enemy"] = enemies[0] if enemies else "any"
            if len(enemies or []) > 1:
                quest["enemies"] = enemies
            quest["count_mode"] = count_mode
        if kind == "tome_level":
            quest["tome"] = tomes[0] if tomes else "any"
            if len(tomes) > 1:
                quest["tomes"] = tomes
        if kind in ("weapon_level", "tome_level", "character_level", "run_level"):
            quest["level"] = level
        if kind == "character_level" and scope == "global":
            quest["amount"] = amount
        if kind == "blow_microwave":
            quest["rarities"] = rarities
        combat = str(entry.get("combat_logic", "standard")).strip().lower()
        if combat not in ("standard", "expert"):
            raise ValueError(f"quest {index} combat_logic must be standard or expert")
        progression = str(entry.get("progression", "auto")).strip().lower()
        if progression not in ("auto", "allow", "exclude"):
            raise ValueError(f"quest {index} progression must be auto, allow, or exclude")
        quest["combat_logic"] = combat
        quest["progression"] = progression
        if locations is None:
            quest["location_name"] = name
            quest["location_id"] = location_id
        else:
            quest["characters"] = pool
            quest["character_count"] = characterCount
            quest["locations"] = locations
        ids = [location_id] if locations is None else [place["location_id"] for place in locations]
        for value in ids:
            if value in used_ids:
                raise ValueError(f"quest {index} location id collides with another quest")
            used_ids.add(value)
        quests.append(quest)
    return quests

def buildQuestLocations() -> tuple[list[str], dict[tuple, int]]:
    names = []
    index = {}
    whos = ("Global", *CHARACTERS)

    def add(kind: str, enemy: str, mode: str, who: str) -> None:
        name = questLocationName(kind, enemy, mode, who)
        if name in names:
            raise ValueError(f"duplicate quest location name {name}")
        index[(kind, enemy, mode, who)] = len(names)
        names.append(name)

    for enemy in ENEMIES:
        for mode in ("one", "many"):
            for who in whos:
                add("kill", enemy, mode, who)
    for kind in ("open_chest", "break_pot", "charge_shrine"):
        for mode in ("count", "all"):
            for who in whos:
                add(kind, "", mode, who)
    return names, index

QUEST_LOCATION_NAMES, QUEST_LOCATION_INDEX = buildQuestLocations()

def catalogQuestLocation(kind: str, enemy: str, mode: str, who: str) -> tuple[str, int]:
    name = questLocationName(kind, enemy, mode, who)
    return name, storedQuestId(staticQuestIndex(name))

def expandQuestLocations(scope: str, kind: str, enemy: str, mode: str, characters=None):
    if scope == "global":
        name, location_id = catalogQuestLocation(kind, enemy, mode, "Global")
        return name, location_id, None
    locations = []
    for character in CHARACTERS if characters is None else characters:
        name, location_id = catalogQuestLocation(kind, enemy, mode, character)
        locations.append({
            "character": character,
            "location_name": name,
            "location_id": location_id,
        })
    return locations[0]["location_name"], None, locations