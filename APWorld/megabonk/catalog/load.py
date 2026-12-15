import json
import zipfile
from pathlib import Path

def loadGameData() -> dict:
    packageRoot = Path(__file__).resolve().parents[1]
    bundled = packageRoot / "game_data.json"
    if bundled.is_file():
        return json.loads(bundled.read_text())
    for ancestor in packageRoot.parents:
        shared = ancestor / "shared" / "game_data.json"
        if shared.is_file():
            return json.loads(shared.read_text())
    archiveRoot = packageRoot.parent
    if archiveRoot.name.endswith(".apworld"):
        archive = archiveRoot.parent / archiveRoot.name
        if archive.is_file() and zipfile.is_zipfile(archive):
            with zipfile.ZipFile(archive) as opened:
                try:
                    raw = opened.read("megabonk/game_data.json")
                except KeyError:
                    pass
                else:
                    return json.loads(raw.decode())
    raise FileNotFoundError(
        f"megabonk/game_data.json missing at {bundled}. "
        "Rebuild with APWorld/build_apworld.sh and reinstall the .apworld zip. "
        "If you use a folder named megabonk.apworld, replace it with the zip or copy game_data.json into megabonk/."
    )

gameData = loadGameData()

BASE_ID: int = gameData["base_id"]
CHARACTERS: list[str] = list(gameData["characters"])
WEAPONS: list[str] = list(gameData["weapons"])
PASSIVE_ITEMS: list[str] = list(gameData["items"])
ITEM_RARITIES: dict[str, str] = dict(gameData["items"])
TOMES: list[str] = list(gameData["tomes"])
SHOP_ITEMS: dict[str, int] = dict(gameData["shop_items"])
HATS: list[str] = list(gameData["hats"])
SKINS_MAP: dict[str, list[str]] = gameData["skins"]
ENEMIES: list[str] = list(gameData.get("enemies") or [])
BOSSES: tuple[str, ...] = tuple(gameData["bosses"])
SURVIVE_ROOM = 64
WEAPON_ROOM = 128
LEVEL_ROOM = 64
MICROWAVE_ROOM = 64
GREED_ROOM = 32
RUN_LEVEL_ROOM = 64
QUEST_LIMIT = ((len(ENEMIES) + 1) * 2 + 6) * 2 + 7 * 2 * 2 + SURVIVE_ROOM + WEAPON_ROOM + LEVEL_ROOM + MICROWAVE_ROOM + GREED_ROOM + RUN_LEVEL_ROOM
WEAPON_KILL_MAX = 20000
WEAPON_LEVEL_MAX = 99
CHARACTER_LEVEL_MAX = 100
RUN_LEVEL_MAX = 999
interactables = gameData["interactables"]
SHADY_COLORS = tuple(interactables["shady_colors"])
MICROWAVE_TIERS = tuple(interactables["microwave_tiers"])
MICROWAVE_RARITIES = MICROWAVE_TIERS
POT_KINDS = tuple(interactables["pot_types"])
CHEST_KINDS = tuple(interactables["chest_kinds"])
DIFFICULTY_KINDS = tuple(interactables["difficulty_kinds"])
MICROWAVE_COUNT_MAX = 999
WEAPON_INDEX = {name: i for i, name in enumerate(WEAPONS)}

PROGRESSIVE_TIERS: dict[str, int] = {name: int(count) for name, count in gameData["progressive_tiers"].items()}
STARTING_MAP = "Forest"
MAP_UNLOCKS: tuple[str, ...] = tuple(name for name in PROGRESSIVE_TIERS if name != STARTING_MAP)

def tierNames(map_name: str, count: int) -> list[str]:
    count = int(count)
    if count <= 1:
        return [map_name]
    return [f"{map_name} {index}" for index in range(1, count + 1)]

def buildTierTables(progressive: dict[str, int]):
    names = []
    by_map = {}
    owner = {}
    for map_name, count in progressive.items():
        built = tuple(tierNames(map_name, count))
        by_map[map_name] = built
        for tier in built:
            owner[tier] = map_name
            names.append(tier)
    return tuple(names), by_map, owner

def tierRanks(byMap) -> dict[str, int]:
    hardest = 0
    for names in byMap.values():
        if len(names) > hardest:
            hardest = len(names)
    ranks = {}
    for names in byMap.values():
        if len(names) <= 1:
            ranks[names[0]] = hardest
            continue
        for index, name in enumerate(names, start=1):
            ranks[name] = index
    return ranks

QUEST_TIERS, MAP_TIERS, TIER_MAP = buildTierTables(PROGRESSIVE_TIERS)
TIER_RANK = tierRanks(MAP_TIERS)
QUEST_MAPS = tuple(PROGRESSIVE_TIERS)

POWERUP_LABELS: dict[str, str] = {
    key: spec["name"] for key, spec in gameData["powerups"].items()
}
POWERUP_DEFAULTS: dict[str, bool] = {key: key != "health" for key in POWERUP_LABELS}
SHRINE_STATS: tuple[tuple[str, str], ...] = tuple(gameData["shrine_stats"].items())

TRAP_SPECS: dict[str, dict] = {
    "lose_money": {"name": "Lose Money", "fields": {"percent": (1, 100)}},
    "slow_player": {"name": "Slow Player", "fields": {"duration": (1, 120), "speed": (1, 100)}},
    "swarm_spawn": {"name": "Swarm Spawn", "fields": {"duration": (1, 180)}},
    "enemy_speedup": {"name": "Enemy Speedup", "fields": {"duration": (1, 120), "speed": (101, 400)}},
    "random_warp": {"name": "Random Warp", "fields": {"distance": (1, 80)}},
    "disable_jump": {"name": "Disable Jump", "fields": {"duration": (1, 120)}},
    "tornado_spawn": {"name": "Tornado Spawn", "fields": {"multiplier": (1, 10)}},
    "greed_shrine": {"name": "Greed Shrine", "fields": {"steps": (1, 20)}},
    "miniboss_spawn": {"name": "Miniboss Spawn", "fields": {"minibosses": (1, 5), "multiplier": (1, 10)}},
    "remove_item": {"name": "Remove Item", "fields": {"items": (1, 10)}},
    "map_fog": {"name": "Map Fog", "fields": {"duration": (1, 180), "vision": (10, 200)}},
    "boss_curse": {"name": "Boss Curse", "fields": {"curses": (1, 10)}},
    "chest_price_increase": {"name": "Chest Price Increase", "fields": {}},
}

STARTER_WEAPONS: dict[str, str] = {
    name: str(weapon) for name, weapon in gameData["starting_weapons"].items()
}

def trapFlag(value) -> bool:
    if isinstance(value, str):
        return value.strip().lower() not in ("false", "off", "no", "0")
    return bool(value)

def trapInt(entry, trap_id: str, field: str, lo: int, hi: int) -> int:
    if field not in entry:
        raise ValueError(f"{trap_id} needs {field}")
    try:
        number = int(entry[field])
    except (TypeError, ValueError):
        raise ValueError(f"{trap_id} {field} must be a number") from None
    if number < lo or number > hi:
        raise ValueError(f"{trap_id} {field} must be from {lo} to {hi}")
    return number

def normalizePowerups(raw) -> dict[str, bool]:
    if raw is None:
        raw = {}
    if not isinstance(raw, dict):
        raise ValueError("powerups must be a mapping of powerup id to true or false")
    cleaned = dict(POWERUP_DEFAULTS)
    for key, value in raw.items():
        powerup_id = str(key).strip()
        if powerup_id not in POWERUP_DEFAULTS:
            raise ValueError(f"Unknown powerup {powerup_id}")
        cleaned[powerup_id] = trapFlag(value)
    return cleaned

def normalizeTraps(raw) -> dict:
    if raw is None:
        return {}
    if not isinstance(raw, dict):
        raise ValueError("traps must be a mapping of trap id to settings")
    cleaned = {}
    for key, entry in raw.items():
        trap_id = str(key).strip()
        spec = TRAP_SPECS.get(trap_id)
        if spec is None:
            raise ValueError(f"Unknown trap {trap_id!r}")
        if not isinstance(entry, dict):
            raise ValueError(f"{trap_id} must be a mapping")
        count = trapInt(entry, trap_id, "count", 0, 999)
        settings = {
            "enabled": trapFlag(entry.get("enabled", True)),
            "count": count,
        }
        for field, bounds in spec["fields"].items():
            settings[field] = trapInt(entry, trap_id, field, bounds[0], bounds[1])
        cleaned[trap_id] = settings
    return cleaned