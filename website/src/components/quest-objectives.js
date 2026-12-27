import { rangeButton } from "../range-picker.js";
import { overlaps, validRanges } from "../random-ranges.js";
import { LitElement, html, noChange } from "lit";
import { selectQuest } from "../quest-selection.js";
import { branchTarget } from "../quest-targets.js";
import { repeat } from "lit/directives/repeat.js";
import {
  CHARACTER_LEVEL_MAX, COUNT_MAX, MICROWAVE_COUNT_MAX, RUN_LEVEL_MAX, SECONDS_MAX,
  WEAPON_KILL_MAX, WEAPON_LEVEL_MAX, existingTargets, createStepQuest, stepTarget,
} from "../quest-steps.js";
import { questCount, showSteps } from "../quest-tools.js";
import { ref } from "lit/directives/ref.js";
import { attachTooltip } from "../tooltip.js";

const progressionTooltipRows = new WeakSet();
import "./bonk-toggle.js";
import { buttonText } from "../button-text.js";
import gameData from "../../../shared/game_data.json";
import { CHARACTERS, enemyName, weaponLabel } from "../display-names.js";
import { liftPanel, placeOnScreen } from "../popup-scroll.js";
import { playSound } from "../sounds.js";
import { refreshButtons } from "../site-shell.js";

const ENEMY_IDS = ["any", ...gameData.enemies];
const ENEMY_LABELS = ENEMY_IDS.map((id) => id === "any" ? "Any enemy" : enemyName(id));

const MAP_COLORS = { Forest: "93, 206, 106", Desert: "230, 193, 74", Graveyard: "176, 140, 220" };

const ENEMY_GROUPS = [
  {
    label: "Any enemy",
    note: "Count kills from any enemy. Use Combine kills to choose how they count.",
    ids: ["any"],
  },
  {
    label: "Forest",
    color: MAP_COLORS.Forest,
    note: "Most appear in Forest. Skeletons, armored skeletons, and ghouls also appear in Graveyard.",
    ids: ["Skeleton", "ArmoredSkeleton", "Ghoul", "MinibossPig", "Slime",
      "Goblin", "GoblinStrong", "GoblinTank", "MinibossGolem", "Ent1",
      "Ent2", "Ent3", "BoomerSpider", "Golem", "Bee", "Bush",
      "FrogGreen", "FrogBlue", "FrogRed"],
  },
  {
    label: "Desert",
    color: MAP_COLORS.Desert,
    note: "These enemies only appear in Desert.",
    ids: ["SkeletonDusty", "ArmoredSkeletonDusty", "Mummy", "MinibossGolemSand",
      "Scorpion", "MinibossScorpion", "Wisp", "CactusShooter", "ScorpionMedium",
      "MummyTank", "MummyAncient", "Tumblebone", "Pharaoh1", "Pharaoh2", "Pharaoh3", "Bandit"],
  },
  {
    label: "Graveyard",
    color: MAP_COLORS.Graveyard,
    note: "Most appear in Graveyard. Spooky Steve can appear in other maps' crypts; Calcium's Dad also appears at Desert graves when playing as Calcium on tier 2 or 3.",
    ids: ["Zombie", "Head", "GhostKing", "GhostGrave1", "GhostGrave2",
      "GhostGrave3", "GhostGrave4", "GhostInvincible", "Ghostham", "CalciumDad"],
  },
  {
    label: "Multiple maps",
    note: "Golden and XP Skeletons can appear on every map. Ghosts appear in Graveyard and at Desert graves when playing as Calcium on tier 2 or 3.",
    ids: ["GoldenSkeleton", "XpSkeleton", "Ghost", "GreaterGhost", "GhostRed", "GhostPurple"],
  },
];

const KIND_IDS = [
  "kill",
  "open_chest",
  "break_pot",
  "charge_shrine",
  "complete_tier",
  "survive_swarm",
  "weapon_kill",
  "weapon_level",
  "tome_level",
  "character_level",
  "run_level",
  "blow_microwave",
  "greed_shrines",
];
const KIND_LABELS = [
  "Kill",
  "Open chests",
  "Break pots",
  "Charge shrines",
  "Complete tier",
  "Survive swarm",
  "Kill with weapon",
  "Upgrade weapon",
  "Upgrade tome",
  "Character rank",
  "Run level",
  "Blow up microwave",
  "Activate all Greed Shrines",
];
function tierNames(map, count) {
  if (count <= 1) return [map];
  return Array.from({ length: count }, (_, index) => `${map} ${index + 1}`);
}
const MAP_TIERS = Object.fromEntries(
  Object.entries(gameData.progressive_tiers).map(([map, count]) => [map, tierNames(map, count)]),
);
const QUEST_TIERS = Object.values(MAP_TIERS).flat();
const TIER_COLORS = Object.fromEntries(
  Object.entries(MAP_TIERS).flatMap(([map, names]) => names.map((name) => [name, MAP_COLORS[map]])),
);
const SECONDS_MIN = 1;
const MICROWAVE_RARITIES = gameData.interactables.microwave_tiers;
const RARITY_COLORS = {
  Common: "93, 206, 106",
  Rare: "74, 156, 220",
  Epic: "176, 110, 220",
  Legendary: "230, 176, 64",
};
const WEAPON_IDS = ["any", ...gameData.weapons];
const TOME_IDS = ["any", ...gameData.tomes];
const TOME_LABELS = TOME_IDS.map(id => id === "any" ? "Any tome" : gameData.names.tomes[id]);
const WEAPON_LABELS = WEAPON_IDS.map((id) => id === "any" ? "Any weapon" : weaponLabel(id));

const PLURAL_WORDS = new Set([
  "Skeleton",
  "Goblin",
  "Ghost",
  "Golem",
  "Mummy",
  "Scorpion",
  "Shooter",
  "Tank",
  "Slime",
  "Ghoul",
  "Bee",
  "Wisp",
  "Zombie",
  "Boomer",
  "Bush",
  "Bandit",
  "Head",
]);

const OBJECTIVE_LOCATIONS = {
  open_chest: ["Open", "Chest", "Chests"],
  break_pot: ["Break", "Pot", "Pots"],
  charge_shrine: ["Charge", "Shrine", "Shrines"],
};

function allCharacters() {
  return new Set(CHARACTERS.map((character) => character.id));
}

function pluralWord(word) {
  if (/(?:s|x|ch|sh)$/.test(word)) return `${word}es`;
  if (word.length > 1 && word.endsWith("y") && !"aeiou".includes(word[word.length - 2].toLowerCase()))
    return `${word.slice(0, -1)}ies`;
  return `${word}s`;
}

function enemyLabel(enemy, plural) {
  let label = enemy === "any" ? "Any enemy" : enemyName(enemy);
  if (!plural) return label;
  const parts = label.split(" ");
  const last = parts[parts.length - 1];
  if (PLURAL_WORDS.has(last)) {
    parts[parts.length - 1] = pluralWord(last);
    return parts.join(" ");
  }
  return label;
}

function orderedTiers(tiers) {
  const picked = tiers instanceof Set ? tiers : new Set(Array.isArray(tiers) ? tiers : []);
  return QUEST_TIERS.filter((name) => picked.has(name));
}

function joinTiers(tiers, word) {
  if (tiers.length === 2) return `${tiers[0]} ${word} ${tiers[1]}`;
  return `${tiers.slice(0, -1).join(", ")}, ${word} ${tiers[tiers.length - 1]}`;
}

function completeAction(tiers, rule) {
  const key = tiers.join("|");
  const forest = MAP_TIERS.Forest.join("|");
  const desert = MAP_TIERS.Desert.join("|");
  if (key === QUEST_TIERS.join("|")) return rule === "any" ? "Complete Any Tier" : "Complete Every Tier";
  if (key === forest) return rule === "any" ? "Complete Any Forest Tier" : "Complete Every Forest Tier";
  if (key === desert) return rule === "any" ? "Complete Any Desert Tier" : "Complete Every Desert Tier";
  if (key === "Graveyard") return "Complete Graveyard";
  if (key === `${forest}|${desert}`)
    return rule === "any" ? "Complete Any Forest or Desert Tier" : "Complete Every Forest Tier and Every Desert Tier";
  if (key === `${forest}|Graveyard`)
    return rule === "any" ? "Complete Any Forest Tier or Graveyard" : "Complete Every Forest Tier and Graveyard";
  if (key === `${desert}|Graveyard`)
    return rule === "any" ? "Complete Any Desert Tier or Graveyard" : "Complete Every Desert Tier and Graveyard";
  if (tiers.length === 1) return `Complete ${tiers[0]}`;
  return `Complete ${joinTiers(tiers, rule === "any" ? "or" : "and")}`;
}

function tierWhere(tiers) {
  const picked = tiers.join("|");
  if (picked === QUEST_TIERS.join("|")) return "Any Tier";
  if (picked === MAP_TIERS.Forest.join("|")) return "Any Forest Tier";
  if (picked === MAP_TIERS.Desert.join("|")) return "Any Desert Tier";
  if (picked === "Graveyard") return "Graveyard";
  return tiers.join(" or ");
}

function surviveAction(seconds, tiers) {
  const unit = seconds === 1 ? "Second" : "Seconds";
  return `Survive the Final Swarm for ${seconds} ${unit} on ${tierWhere(tiers)}`;
}

function greedAction(live, tiers) {
  const where = tierWhere(tiers);
  if (live) return `Activate All Greed Shrines and Finish ${where}`;
  return `Activate All Greed Shrines on ${where}`;
}

function weaponKillAction(count, weapon, tiers) {
  if (weapon === "any") return `Kill ${count} with Any One Weapon on ${tierWhere(tiers)}`;
  return `Kill ${count} with the ${weaponLabel(weapon)} on ${tierWhere(tiers)}`;
}

function weaponLevelAction(level, weapon, tiers) {
  if (weapon === "any") return `Upgrade Any Weapon to level ${level} on ${tierWhere(tiers)}`;
  return `Upgrade the ${weaponLabel(weapon)} to level ${level} on ${tierWhere(tiers)}`;
}

function usesMapTiers(kind) {
  return kind !== "character_level";
}

function orderedRarities(rarities) {
  const picked = rarities instanceof Set ? rarities : new Set(rarities || []);
  return MICROWAVE_RARITIES.filter((name) => picked.has(name));
}

function microwavePhrase(count, rarities) {
  const picked = orderedRarities(rarities);
  const noun = count === 1 ? "Microwave" : "Microwaves";
  if (!picked.length || picked.length === MICROWAVE_RARITIES.length) return noun;
  if (picked.length === 1) return `${picked[0]} ${noun}`;
  return `${picked.join(" or ")} ${noun}`;
}

function microwaveAction(count, rarities) {
  return `Blow Up ${count} ${microwavePhrase(count, rarities)}`;
}

function tierSuffix(tiers) {
  const picked = orderedTiers(tiers);
  if (!picked.length || picked.length === QUEST_TIERS.length) return "";
  return ` on ${tierWhere(picked)}`;
}

function characterLevelAction(level, amount) {
  if (!amount) return `Reach Rank ${level}`;
  if (amount === 1) return `Reach Rank ${level} on Any Character`;
  return `Reach Rank ${level} on Any ${amount} Characters`;
}

function runLevelAction(level, tiers) {
  return `Reach Level ${level} on ${tierWhere(tiers)}`;
}

function tiersFromQuest(quest) {
  if (Array.isArray(quest.tiers)) return new Set(quest.tiers.filter((name) => QUEST_TIERS.includes(name)));
  if (Array.isArray(quest.maps)) {
    const names = [];
    for (const map of quest.maps) names.push(...(MAP_TIERS[map] || []));
    return new Set(names);
  }
  const group = Array.isArray(quest.groups) ? quest.groups[0] : null;
  if (group && Array.isArray(group.tiers))
    return new Set(group.tiers.filter((name) => QUEST_TIERS.includes(name)));
  return new Set(QUEST_TIERS);
}

function targetQuestAction(quest) {
  const enemies = gameData.enemies.filter((id) => (quest.enemies || (quest.enemy && quest.enemy !== "any" ? [quest.enemy] : [])).includes(id));
  const weapons = gameData.weapons.filter((id) => (quest.weapons || (quest.weapon && quest.weapon !== "any" ? [quest.weapon] : [])).includes(id));
  const count = quest.kind === "weapon_level" ? quest.level : quest.count;
  let enemyText = enemies.length ? enemies.map((id) => enemyLabel(id, count !== 1)).join(" or ") : "enemies";
  let weaponText = weapons.length ? `the ${weapons.map(weaponLabel).join(" or ")}` : "any weapon";
  let action;
  if (quest.kind === "weapon_level") action = `Upgrade ${weaponText} to level ${count}`;
  else if (quest.kind === "weapon_kill") {
    if (quest.count_mode === "per_target") weaponText = weapons.length ? `any one of ${weapons.map(weaponLabel).join(" or ")}` : "any one weapon";
    action = `Kill ${count} ${enemyText} with ${weaponText}`;
  } else if (quest.count_mode === "per_target") {
    enemyText = enemies.length ? `any one of ${enemies.map((id) => enemyLabel(id, false)).join(" or ")}` : "any one enemy type";
    action = `Kill ${count} of ${enemyText}`;
  } else action = `Kill ${count} ${enemyText}`;
  return `${action} on ${tierWhere(orderedTiers(quest.tiers))}`;
}

function questAction(quest) {
  if (quest.enemy === "none") return null;
  if (["kill", "weapon_kill", "weapon_level"].includes(quest.kind) && ((quest.kind === "kill" && quest.enemy === "any") || quest.weapon === "any" || quest.enemies?.length > 1 || quest.weapons?.length > 1 || (quest.kind === "weapon_kill" && quest.enemy && quest.enemy !== "any"))) {
    return targetQuestAction(quest);
  }
  let action;
  if (quest.kind === "tome_level") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length) return null;
    const tomes = gameData.tomes.filter(id => (quest.tomes || (quest.tome !== "any" ? [quest.tome] : [])).includes(id));
    const target = tomes.length && tomes.length < gameData.tomes.length ? `the ${tomes.map(id => gameData.names.tomes[id]).join(" or ")} tome` : "any tome";
    action = `Upgrade ${target} to level ${quest.level} on ${tierWhere(tiers)}`;
  } else if (quest.kind === "complete_tier") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length) return null;
    action = completeAction(tiers, quest.rule === "every" ? "every" : "any");
  } else if (quest.kind === "survive_swarm") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length) return null;
    const seconds = parseInt(quest.seconds, 10);
    action = surviveAction(Number.isFinite(seconds) ? seconds : 1, tiers);
  } else if (quest.kind === "greed_shrines") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length) return null;
    action = greedAction(!!quest.live, tiers);
  } else if (quest.kind === "weapon_kill") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length || !WEAPON_IDS.includes(quest.weapon)) return null;
    const count = parseInt(quest.count, 10);
    action = weaponKillAction(Number.isFinite(count) ? count : 1, quest.weapon, tiers);
  } else if (quest.kind === "weapon_level") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length || !WEAPON_IDS.includes(quest.weapon)) return null;
    const level = parseInt(quest.level, 10);
    action = weaponLevelAction(Number.isFinite(level) ? level : 1, quest.weapon, tiers);
  } else if (quest.kind === "blow_microwave") {
    const count = parseInt(quest.count, 10);
    const times = Number.isFinite(count) ? count : 1;
    action = microwaveAction(times, quest.rarities || MICROWAVE_RARITIES) + tierSuffix(quest.tiers);
  } else if (quest.kind === "character_level") {
    const level = parseInt(quest.level, 10);
    const reached = Number.isFinite(level) ? level : 1;
    if (quest.scope === "global") {
      const amount = parseInt(quest.amount, 10);
      action = characterLevelAction(reached, Number.isFinite(amount) ? amount : 1);
    } else {
      action = characterLevelAction(reached, 0);
    }
  } else if (quest.kind === "run_level") {
    const tiers = orderedTiers(quest.tiers);
    if (!tiers.length) return null;
    const level = parseInt(quest.level, 10);
    action = runLevelAction(Number.isFinite(level) ? level : 1, tiers);
  } else if (quest.kind === "kill") {
    const count = parseInt(quest.count, 10);
    action = (count === 1
      ? `Defeat ${enemyLabel(quest.enemy, false)}`
      : `Kill ${count} ${enemyLabel(quest.enemy, true)}`) + tierSuffix(quest.tiers);
  } else {
    const words = OBJECTIVE_LOCATIONS[quest.kind];
    if (!words) return null;
    const [verb, one, many] = words;
    if (quest.count === "all") {
      const where = tierSuffix(quest.tiers) || " on Any Tier";
      action = `${verb} All ${many}${where}`;
    } else {
      action = `${verb} ${quest.count} ${Number(quest.count) === 1 ? one : many}${tierSuffix(quest.tiers)}`;
    }
  }
  return action;
}

export function questLocationNames(quest) {
  const action = questAction(quest);
  if (!action) return [];
  const whos =
    quest.scope === "character"
      ? Array.isArray(quest.characters)
        ? quest.characters
        : gameData.characters
      : ["Global"];
  return whos.map((who) => `Quest - ${action} - ${who}`);
}

const KINDS = {
  kill: {
    create() {
      return { kind: "kill", enemy: "any", count: 1, all: false, tiers: new Set(QUEST_TIERS) };
    },
  },
  open_chest: {
    create() {
      return { kind: "open_chest", enemy: "", count: 1, all: false, tiers: new Set(QUEST_TIERS) };
    },
  },
  break_pot: {
    create() {
      return { kind: "break_pot", enemy: "", count: 1, all: false, tiers: new Set(QUEST_TIERS) };
    },
  },
  charge_shrine: {
    create() {
      return { kind: "charge_shrine", enemy: "", count: 1, all: false, tiers: new Set(QUEST_TIERS) };
    },
  },
  complete_tier: {
    create() {
      return { kind: "complete_tier", rule: "any", tiers: new Set(QUEST_TIERS) };
    },
  },
  survive_swarm: {
    create() {
      return { kind: "survive_swarm", seconds: 60, tiers: new Set(QUEST_TIERS) };
    },
  },
  weapon_kill: {
    create() {
      return { kind: "weapon_kill", weapon: "Sword", count: 1, tiers: new Set(QUEST_TIERS) };
    },
  },
  weapon_level: {
    create() {
      return { kind: "weapon_level", weapon: "Sword", level: 1, tiers: new Set(QUEST_TIERS) };
    },
  },
  tome_level: {
    create() { return { kind: "tome_level", tome: "Damage", level: 1, tiers: new Set(QUEST_TIERS) }; },
  },
  character_level: {
    create() {
      return { kind: "character_level", level: 10, amount: 1 };
    },
  },
  run_level: {
    create() {
      return { kind: "run_level", level: 20, tiers: new Set(QUEST_TIERS) };
    },
  },
  blow_microwave: {
    create() {
      return {
        kind: "blow_microwave",
        count: 5,
        rarities: new Set(MICROWAVE_RARITIES),
        tiers: new Set(QUEST_TIERS),
      };
    },
  },
  greed_shrines: {
    create() {
      return { kind: "greed_shrines", live: false, tiers: new Set(QUEST_TIERS) };
    },
  },
};

const COUNT_MIN = 1;
const QUEST_LIMIT = ((gameData.enemies.length + 1) * 2 + 6) * 2 + 7 * 2 * 2 + 64 + 128 + 64 + 64 + 32 + 64;
const STEP_OFF = "118, 122, 118";
const STEP_ON = "74, 186, 122";

let nextId = 1;

export class QuestObjectives extends LitElement {
  static properties = {
    scope: { type: String },
    roster: { attribute: false },
    _items: { state: true },
    _selection: { state: true },
    _openFilters: { state: true },
    _openRarity: { state: true },
    _addOpen: { state: true },
  };

  constructor() {
    super();
    this.scope = "global";
    this.roster = CHARACTERS;
    this._items = [];
    this._clearSelection();
    this._announced = null;
    this._cardSizes = new ResizeObserver(entries => {
      for (const { target, contentRect } of entries) {
        if (!contentRect.height) continue;
        this._cardSizes.unobserve(target);
        target.style.containIntrinsicBlockSize = `auto ${contentRect.height}px`;
        target.style.setProperty("--quest-visibility", "auto");
      }
    });
    this._openFilters = null;
    this._openRarity = null;
    this._addOpen = false;
  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    this._onQuestCount = event => {
      if (event.target !== this) this.requestUpdate();
    };
    this._onWhoPointer = (e) => {
      if (this._addOpen) {
        const add = this.querySelector(".quest-add.is-open");
        if (!add || !add.contains(e.target)) this._addOpen = false;
      }
      if (this._openFilters != null) {
        const open = this.querySelector(".quest-filters.is-open");
        if (!open || !open.contains(e.target)) this._openFilters = null;
      }
      if (this._openRarity != null) {
        const open = this.querySelector(".quest-rarity.is-open");
        if (!open || !open.contains(e.target)) this._openRarity = null;
      }
    };
    this._onWhoKey = (e) => {
      if (e.key !== "Escape") return;
      if (this._addOpen) {
        this.querySelector(".quest-add.is-open button")?.focus();
        this._addOpen = false;
      }
      this._openFilters = null;
      this._openRarity = null;
    };
    this._viewportWidth = window.innerWidth;
    this._onWhoResize = () => {
      if (this._viewportWidth !== window.innerWidth) {
        this._viewportWidth = window.innerWidth;
        for (const card of this.querySelectorAll(".quest-card")) {
          card.style.removeProperty("--quest-visibility");
          card.style.removeProperty("contain-intrinsic-block-size");
          this._cardSizes.observe(card);
        }
      }
      this._placeWhoPanel();
      this._placePanels();
    };
    this._onAddScroll = () => this._placePanels();
    document.addEventListener("quest-count", this._onQuestCount);
    document.addEventListener("pointerdown", this._onWhoPointer);
    document.addEventListener("keydown", this._onWhoKey);
    window.addEventListener("resize", this._onWhoResize);
    window.addEventListener("scroll", this._onAddScroll, { passive: true });
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    this._cardSizes.disconnect();
    document.removeEventListener("quest-count", this._onQuestCount);
    document.removeEventListener("pointerdown", this._onWhoPointer);
    document.removeEventListener("keydown", this._onWhoKey);
    window.removeEventListener("resize", this._onWhoResize);
    window.removeEventListener("scroll", this._onAddScroll);
  }

  willUpdate(changed) {
    this._previousSelection = changed.size === 1 ? changed.get("_selection") : undefined;
  }

  updated() {
    if (this._previousSelection) {
      if (!this._previousSelection.ids.size && this._selection.ids.size) {
        refreshButtons(this.querySelector(".quest-selection"));
      }
      return;
    }
    refreshButtons(this);
    this._placeWhoPanel();
    this._placePanels();
    this.dispatchEvent(new CustomEvent("quest-change", { bubbles: true }));
    if (this._announced === this._items.length) return;
    this._announced = this._items.length;
    this.dispatchEvent(new CustomEvent("quest-count", { bubbles: true }));
  }

  _placePanels() {
    const mobile = window.matchMedia("(max-width: 720px)").matches;
    for (const panel of this.querySelectorAll(".dropdown-panel:not([hidden])")) {
      const typeList = panel.closest(".quest-add, .quest-kind");
      if (!typeList) {
        liftPanel(panel);
        continue;
      }
      if (!mobile) {
        panel.style.top = "";
        panel.style.maxHeight = "";
        panel.style.overflow = "";
        liftPanel(panel);
        continue;
      }
      placeOnScreen(panel, typeList);
    }
  }

  _placeWhoPanel() {
    const panel = this.querySelector(".quest-filters.is-open .dropdown-panel");
    for (const other of this.querySelectorAll(".quest-filters:not(.is-open) .dropdown-panel"))
      other.style.marginTop = "";
    if (!panel) {
      this._whoBase = null;
      this._whoBaseId = null;
      return;
    }
    if (window.matchMedia("(max-width: 720px)").matches) {
      panel.style.left = "";
      panel.style.marginTop = "";
      this._whoBase = null;
      this._whoBaseId = null;
      return;
    }
    const anchor = panel.parentElement.getBoundingClientRect();
    const overflow = anchor.left + panel.offsetWidth + 8 - document.documentElement.clientWidth;
    panel.style.left = overflow > 0 ? `${-overflow}px` : "";
    const body = panel.querySelector(".dropdown-panel-body");
    if (!body) {
      panel.style.marginTop = "";
      this._whoBase = null;
      this._whoBaseId = null;
      return;
    }
    if (this._whoBaseId !== this._openFilters) {
      this._whoBaseId = this._openFilters;
      this._whoBase = body.offsetTop;
    }
    const extra = body.offsetTop - this._whoBase;
    panel.style.marginTop = extra ? `calc(0.35rem - ${extra}px)` : "";
  }

  _blank(fields) {
    const item = { id: nextId++, progression: "allow", ...fields };
    item.progression = item.progression === "exclude" ? "exclude" : "allow";
    if (this.scope === "character") {
      item.characters = allCharacters();
      item.characterCount = CHARACTERS.length;
    }
    return item;
  }

  _add(kind) {
    this._addOpen = false;
    if (!this._remaining()) return;
    const item = this._blank(KINDS[kind].create());
    this._changeItems([...this._items, item]);
    this._jump(item.id);
  }

  async _jump(id) {
    await this.updateComplete;
    const card = this.querySelector(`[data-quest-id="${id}"]`);
    card?.scrollIntoView({ block: "nearest" });
    card?.querySelector(".quest-kind .dropdown-trigger")?.focus({ preventScroll: true });
  }

  _clearSelection(event) {
    event?.stopPropagation();
    this._selection = { ids: new Set(), anchor: null };
  }

  _selectAll(event) {
    event.stopPropagation();
    this._selection = { ids: new Set(this._items.map(item => item.id)), anchor: null };
  }

  _selectRow(event, item) {
    if (!event.target.closest(".quest-select") &&
        event.target.closest("button, input, .dropdown, .quest-stepper")) return;
    if (event.type === "contextmenu") {
      if (!event.ctrlKey || event.button !== 0) return;
      event.preventDefault();
    }
    event.stopPropagation();
    event.currentTarget.querySelector(".quest-select").focus({ preventScroll: true });
    this._selection = selectQuest(this._items, this._selection, item.id, event);
  }

  _selectionKey(event) {
    if (event.target.closest("input, textarea, .dropdown-panel") || this.querySelector(".is-open")) return;
    if (event.key === "Escape") this._clearSelection();
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "a") {
      event.preventDefault();
      this._selectAll(event);
    }
  }

  _changeItems(items) {
    this._clearSelection();
    this._items = items;
  }

  _remove(ids) {
    this._changeItems(this._items.filter(item => !ids.has(item.id)));
  }

  restoreQuests(items) {
    this._clearSelection();
    this._addOpen = false;
    this._openFilters = null;
    this._openRarity = null;
    this._items = items;
  }

  _steps(item) {
    const target = stepTarget(item);
    const source = this._objective(item);
    const existing = existingTargets(source, this._items.map(row => this._objective(row)));
    const start = item.ranges?.[target.field]?.[1] ?? this._serialize(item)[target.field];
    showSteps({
      ...target, existing, start,
      remaining: this._remaining(), limit: QUEST_LIMIT,
    }, values => {
      const items = [...this._items];
      const index = items.indexOf(item);
      if (index < 0 || values.length > this._remaining()) return;
      items.splice(index + 1, 0, ...values.map(value => createStepQuest(item, value, nextId++)));
      this._changeItems(items);
    });
  }

  _setKind(item, kind) {
    const characterRange = item.ranges?.characterCount;
    const progression = item.progression === "exclude" ? "exclude" : "allow";
    const created = KINDS[kind].create();
    for (const key of Object.keys(item)) {
      if (key === "id" || key === "characters" || key === "characterCount") continue;
      delete item[key];
    }
    Object.assign(item, created);
    if (characterRange) item.ranges = { characterCount: characterRange };
    item.progression = progression;
    this._items = [...this._items];
  }

  _setAll(item, all) {
    item.all = all;
    this._items = [...this._items];
  }

  _setEnemy(item, enemy) {
    item.enemy = enemy;
    delete item.enemies;
    this._items = [...this._items];
  }

  _shownCount(item) {
    const count = parseInt(item.count, 10);
    if (!Number.isFinite(count) || count < COUNT_MIN) return COUNT_MIN;
    return Math.min(COUNT_MAX, count);
  }

  _setCount(item, raw) {
    item.count = raw;
    this._items = [...this._items];
  }

  _commitCount(item) {
    item.count = this._shownCount(item);
    this._items = [...this._items];
  }

  _stepCount(item, delta) {
    item.count = Math.min(COUNT_MAX, Math.max(COUNT_MIN, this._shownCount(item) + delta));
    this._items = [...this._items];
  }

  _shownMicrowaveCount(item) {
    const count = parseInt(item.count, 10);
    if (!Number.isFinite(count) || count < 1) return 1;
    return Math.min(MICROWAVE_COUNT_MAX, count);
  }

  _setMicrowaveCount(item, raw) {
    item.count = raw;
    this._items = [...this._items];
  }

  _commitMicrowaveCount(item) {
    item.count = this._shownMicrowaveCount(item);
    this._items = [...this._items];
  }

  _stepMicrowaveCount(item, delta) {
    item.count = Math.min(MICROWAVE_COUNT_MAX, Math.max(1, this._shownMicrowaveCount(item) + delta));
    this._items = [...this._items];
  }

  _shownWeaponCount(item) {
    const count = parseInt(item.count, 10);
    if (!Number.isFinite(count) || count < 1) return 1;
    return Math.min(WEAPON_KILL_MAX, count);
  }

  _commitWeaponCount(item) {
    item.count = this._shownWeaponCount(item);
    this._items = [...this._items];
  }

  _stepWeaponCount(item, delta) {
    item.count = Math.min(WEAPON_KILL_MAX, Math.max(1, this._shownWeaponCount(item) + delta));
    this._items = [...this._items];
  }

  _shownWeaponLevel(item) {
    const level = parseInt(item.level, 10);
    if (!Number.isFinite(level) || level < 1) return 1;
    return Math.min(WEAPON_LEVEL_MAX, level);
  }

  _setWeaponLevel(item, raw) {
    item.level = raw;
    this._items = [...this._items];
  }

  _commitWeaponLevel(item) {
    item.level = this._shownWeaponLevel(item);
    this._items = [...this._items];
  }

  _stepWeaponLevel(item, delta) {
    item.level = Math.min(WEAPON_LEVEL_MAX, Math.max(1, this._shownWeaponLevel(item) + delta));
    this._items = [...this._items];
  }

  _shownCharacterLevel(item, max = CHARACTER_LEVEL_MAX) {
    const level = parseInt(item.level, 10);
    if (!Number.isFinite(level) || level < 1) return 1;
    return Math.min(max, level);
  }

  _setCharacterLevel(item, raw) {
    item.level = raw;
    this._items = [...this._items];
  }

  _commitCharacterLevel(item, max = CHARACTER_LEVEL_MAX) {
    item.level = this._shownCharacterLevel(item, max);
    this._items = [...this._items];
  }

  _stepCharacterLevel(item, delta, max = CHARACTER_LEVEL_MAX) {
    item.level = Math.min(max, Math.max(1, this._shownCharacterLevel(item, max) + delta));
    this._items = [...this._items];
  }

  get characterLimit() {
    return Math.max(1, this.roster.length);
  }

  _selectedCharacters(item) {
    return this.roster.filter(({ id }) => item.characters.has(id));
  }

  _characterLimit(item) {
    const selected = this._selectedCharacters(item).length;
    return selected < item.characters.size ? Math.max(1, selected) : this.characterLimit;
  }

  _characterRange(item) {
    return item.ranges?.characterCount?.map(n => Math.min(n, this._characterLimit(item)));
  }

  _shownCharacterAmount(item) {
    const amount = parseInt(item.amount, 10);
    if (!Number.isFinite(amount) || amount < 1) return 1;
    return Math.min(this.characterLimit, amount);
  }

  _setCharacterAmount(item, raw) {
    item.amount = raw;
    this._items = [...this._items];
  }

  _commitCharacterAmount(item) {
    item.amount = this._shownCharacterAmount(item);
    this._items = [...this._items];
  }

  _stepCharacterAmount(item, delta) {
    item.amount = Math.min(this.characterLimit, Math.max(1, this._shownCharacterAmount(item) + delta));
    this._items = [...this._items];
  }

  _shownSeconds(group) {
    const seconds = parseInt(group.seconds, 10);
    if (!Number.isFinite(seconds) || seconds < SECONDS_MIN) return SECONDS_MIN;
    return Math.min(SECONDS_MAX, seconds);
  }

  _setSeconds(group, raw) {
    group.seconds = raw;
    this._items = [...this._items];
  }

  _commitSeconds(group) {
    group.seconds = this._shownSeconds(group);
    this._items = [...this._items];
  }

  _stepSeconds(group, delta) {
    group.seconds = Math.min(SECONDS_MAX, Math.max(SECONDS_MIN, this._shownSeconds(group) + delta));
    this._items = [...this._items];
  }

  _setLive(item, live) {
    item.live = live;
    this._items = [...this._items];
  }

  _setRule(item, rule) {
    item.rule = rule;
    this._items = [...this._items];
  }

  _toggleTier(item, name) {
    const next = new Set(item.tiers);
    if (next.has(name)) next.delete(name);
    else next.add(name);
    item.tiers = next;
    this._items = [...this._items];
    playSound("assets/Enter5.ogg");
  }

  _shownCharacterCount(item) {
    const count = parseInt(item.characterCount, 10);
    if (!Number.isFinite(count) || count < 1) return 1;
    return Math.min(this._characterLimit(item), count);
  }

  _setCharacterCount(item, raw) {
    item.characterCount = raw;
    this._items = [...this._items];
  }

  _commitCharacterCount(item) {
    const parsed = parseInt(item.characterCount, 10);
    const cap = this._selectedCharacters(item).length;
    let next = Number.isFinite(parsed) ? parsed : 1;
    if (next < 1) next = 1;
    if (next > CHARACTERS.length) next = CHARACTERS.length;
    if (cap >= 1 && next > cap) next = cap;
    item.characterCount = next;
    this._items = [...this._items];
  }

  _stepCharacterCount(item, delta) {
    const shown = this._shownCharacterCount(item);
    const cap = this._selectedCharacters(item).length;
    if (delta > 0 && (cap < 1 || shown >= cap)) return;
    item.characterCount = Math.max(1, shown + delta);
    this._items = [...this._items];
  }

  _toggleCharacter(item, id) {
    const next = new Set(this._selectedCharacters(item).map(({ id }) => id));
    if (next.has(id)) next.delete(id);
    else next.add(id);
    item.characters = next;
    if (next.size >= 1 && this._shownCharacterCount(item) > next.size)
      item.characterCount = next.size;
    this._items = [...this._items];
    playSound("assets/Enter5.ogg");
  }

  _toggleAllCharacters(item) {
    const allOn = this.roster.every((character) => item.characters.has(character.id));
    item.characters = allOn ? new Set() : allCharacters();
    this._items = [...this._items];
  }

  _characterWarning(item) {
    const count = this._characterRange(item)?.[1] ?? this._shownCharacterCount(item);
    const selected = this._selectedCharacters(item).length;
    if (selected >= count) return "";
    const checked =
      selected === 0
        ? "none are checked"
        : selected === 1
          ? "only 1 is checked"
          : `only ${selected} are checked`;
    return `You haven't selected enough characters. You asked for ${count}, but ${checked}.`;
  }

  _questTotal() {
    let total = 0;
    for (const el of document.querySelectorAll("quest-objectives")) {
      total += el._items.length;
    }
    return total;
  }

  _remaining() {
    return Math.max(0, QUEST_LIMIT - this._questTotal());
  }

  objectives(resolve = null) {
    return this._items.map((item, index) => {
      if (!item.ranges || !Object.keys(item.ranges).length) return this._serialize(item);
      const ranges = { ...item.ranges };
      if (ranges.characterCount) ranges.characterCount = this._characterRange(item);
      if (ranges.amount) ranges.amount = ranges.amount.map(n => Math.min(n, this.characterLimit));
      if (!resolve) return { ...this._serialize(item), ranges };
      const copy = { ...item };
      for (const key of ["count", "level", "amount", "seconds", "characterCount"]) {
        if (ranges[key]) copy[key] = resolve(ranges[key], key, index);
      }
      return this._serialize(copy);
    });
  }

  _serialize(item) {
      const quest = {
        scope: this.scope,
        kind: item.kind,
      };
      if (item.kind === "complete_tier") {
        quest.rule = item.rule === "every" ? "every" : "any";
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "survive_swarm") {
        quest.seconds = this._shownSeconds(item);
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "greed_shrines") {
        quest.live = !!item.live;
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "weapon_kill") {
        quest.weapon = item.weapon;
        quest.count = this._shownWeaponCount(item);
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "weapon_level") {
        quest.weapon = item.weapon;
        quest.level = this._shownWeaponLevel(item);
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "tome_level") {
        quest.tome = item.tome;
        if (item.tomes?.length) quest.tomes = item.tomes;
        quest.level = this._shownWeaponLevel(item);
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "character_level") {
        quest.level = this._shownCharacterLevel(item);
        if (this.scope === "global") quest.amount = this._shownCharacterAmount(item);
      } else if (item.kind === "run_level") {
        quest.level = this._shownCharacterLevel(item, RUN_LEVEL_MAX);
        quest.tiers = orderedTiers(item.tiers);
      } else if (item.kind === "blow_microwave") {
        quest.count = this._shownMicrowaveCount(item);
        const rarities = orderedRarities(item.rarities);
        if (rarities.length && rarities.length < MICROWAVE_RARITIES.length) quest.rarities = rarities;
        quest.tiers = orderedTiers(item.tiers);
      } else {
        quest.enemy = item.kind === "kill" ? item.enemy : "";
        quest.count = item.all ? "all" : this._shownCount(item);
        quest.tiers = orderedTiers(item.tiers);
      }
      if (this.scope === "character") {
        quest.characters = this._selectedCharacters(item).map(({ id }) => id);
        quest.characterCount = this._shownCharacterCount(item);
      }
      quest.progression = item.progression === "exclude" ? "exclude" : "allow";
      if (["kill", "weapon_kill", "weapon_level"].includes(item.kind)) {
        if (item.weapons?.length) quest.weapons = item.weapons;
        if (item.enemies?.length) quest.enemies = item.enemies;
        if (item.kind === "weapon_kill") quest.enemy = item.enemy || "any";
        if (item.kind !== "weapon_level") quest.count_mode = item.count_mode || "combined";
      }
      return quest;
  }

  _poolFromQuest(quest) {
    if (!Object.prototype.hasOwnProperty.call(quest, "characters") || quest.characters == null)
      return allCharacters();
    const raw = Array.isArray(quest.characters) ? quest.characters : [];
    const known = new Set(CHARACTERS.map((character) => character.id));
    return new Set(raw.filter((id) => known.has(id)));
  }

  load(quests) {
    this._clearSelection();
    this._openFilters = null;
    this._openRarity = null;
    this._addOpen = false;
    this._items = quests
      .filter((quest) => quest.scope === this.scope && KINDS[quest.kind])
      .map((quest) => {
        const all = quest.kind !== "kill" && quest.count === "all";
        const parsed = parseInt(quest.count, 10);
        const count = all
          ? 1
          : Math.min(
              COUNT_MAX,
              Math.max(COUNT_MIN, Number.isFinite(parsed) ? parsed : 1),
            );
        const item = {
          id: nextId++,
          kind: quest.kind,
          ranges: validRanges(quest.ranges),
          enemy: quest.kind === "kill" ? quest.enemies?.[0] || quest.enemy || "any" : "",
          count,
          all,
          weapons: quest.weapons,
          enemies: quest.enemies,
          count_mode: quest.count_mode || "combined",
        };
        if (quest.kind === "complete_tier") {
          item.rule = quest.rule === "every" ? "every" : "any";
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "greed_shrines") {
          item.live = quest.live === true || quest.live === "true" || quest.live === "on" || quest.live === 1;
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "survive_swarm") {
          const rawSeconds = quest.seconds ?? quest.groups?.[0]?.seconds;
          const rawMinutes = quest.minutes ?? quest.groups?.[0]?.minutes;
          const seconds = parseInt(rawSeconds, 10);
          const minutes = parseInt(rawMinutes, 10);
          const value = Number.isFinite(seconds) ? seconds : Number.isFinite(minutes) ? minutes * 60 : 60;
          item.seconds = Math.min(SECONDS_MAX, Math.max(SECONDS_MIN, value));
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "weapon_kill") {
          item.enemy = quest.enemies?.[0] || quest.enemy || "any";
          item.weapon = WEAPON_IDS.includes(quest.weapons?.[0] || quest.weapon) ? quest.weapons?.[0] || quest.weapon : "Sword";
          const kills = parseInt(quest.count, 10);
          item.count = Math.min(WEAPON_KILL_MAX, Math.max(1, Number.isFinite(kills) ? kills : 1));
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "weapon_level") {
          item.weapon = WEAPON_IDS.includes(quest.weapons?.[0] || quest.weapon) ? quest.weapons?.[0] || quest.weapon : "Sword";
          const level = parseInt(quest.level ?? quest.count, 10);
          item.level = Math.min(WEAPON_LEVEL_MAX, Math.max(1, Number.isFinite(level) ? level : 1));
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "tome_level") {
          item.tome = TOME_IDS.includes(quest.tome) ? quest.tome : "Damage";
          item.tomes = quest.tomes?.length > 1 ? quest.tomes : undefined;
          const level = parseInt(quest.level ?? quest.count, 10);
          item.level = Math.min(WEAPON_LEVEL_MAX, Math.max(1, Number.isFinite(level) ? level : 1));
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "character_level") {
          const level = parseInt(quest.level ?? quest.count, 10);
          item.level = Math.min(CHARACTER_LEVEL_MAX, Math.max(1, Number.isFinite(level) ? level : 10));
          const amount = parseInt(quest.amount, 10);
          item.amount = Math.min(CHARACTERS.length, Math.max(1, Number.isFinite(amount) ? amount : 1));
        }
        if (quest.kind === "run_level") {
          const level = parseInt(quest.level ?? quest.count, 10);
          item.level = Math.min(RUN_LEVEL_MAX, Math.max(1, Number.isFinite(level) ? level : 20));
          item.tiers = tiersFromQuest(quest);
        }
        if (quest.kind === "blow_microwave") {
          const blows = parseInt(quest.count, 10);
          item.count = Math.min(MICROWAVE_COUNT_MAX, Math.max(1, Number.isFinite(blows) ? blows : 5));
          const raw = Array.isArray(quest.rarities) ? quest.rarities : MICROWAVE_RARITIES;
          const picked = raw.filter((name) => MICROWAVE_RARITIES.includes(name));
          item.rarities = new Set(picked.length ? picked : MICROWAVE_RARITIES);
          item.tiers = tiersFromQuest(quest);
        }
        if (
          quest.kind === "kill" ||
          quest.kind === "open_chest" ||
          quest.kind === "break_pot" ||
          quest.kind === "charge_shrine"
        ) {
          item.tiers = tiersFromQuest(quest);
        }
        if (this.scope === "character") {
          const characters = this._poolFromQuest(quest);
          const give = parseInt(quest.character_count, 10);
          item.characters = characters;
          item.characterCount = Number.isFinite(give)
            ? Math.min(CHARACTERS.length, Math.max(1, give))
            : Math.max(1, characters.size);
        }
        item.progression = quest.progression === "exclude" ? "exclude" : "allow";
        return item;
      });
  }

  _field(note, content, className = "") {
    return html`
      <div class="quest-field ${className}">
        ${content}
        <span class="quest-seconds-note">${note}</span>
      </div>
    `;
  }

  _countField(item) {
    const count = this._shownCount(item);
    const stepper = html`
      <span class="starting-stepper quest-stepper">
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${count <= COUNT_MIN ? STEP_OFF : STEP_ON}`}
          aria-label="Lower the amount"
          @click=${() => this._stepCount(item, -1)}
        >
          ${buttonText("−")}
        </button>
        <span class="bonk-value-box starting-count quest-count">
          <input
            type="text"
            class="starting-count-value bonk-value-input"
            inputmode="numeric"
            autocomplete="off"
            spellcheck="false"
            aria-label="Times"
            .value=${String(item.count)}
            @input=${(e) => this._setCount(item, e.target.value)}
            @blur=${() => this._commitCount(item)}
          />
        </span>
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${count >= COUNT_MAX ? STEP_OFF : STEP_ON}`}
          aria-label="Raise the amount"
          @click=${() => this._stepCount(item, 1)}
        >
          ${buttonText("+")}
        </button>
        ${rangeButton(this, "count", COUNT_MIN, COUNT_MAX, count, "Times", item)}
      </span>
    `;
    return this._field("times", stepper, "quest-field-count");
  }

  _secondsField(group) {
    const seconds = this._shownSeconds(group);
    const stepper = html`
      <span class="starting-stepper quest-stepper quest-seconds">
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${seconds <= SECONDS_MIN ? STEP_OFF : STEP_ON}`}
            aria-label="Fewer seconds"
            @click=${() => this._stepSeconds(group, -1)}
          >
            ${buttonText("−")}
          </button>
          <span class="bonk-value-box starting-count quest-count">
            <input
              type="text"
              class="starting-count-value bonk-value-input"
              inputmode="numeric"
              autocomplete="off"
              spellcheck="false"
              aria-label="Seconds"
              .value=${String(group.seconds)}
              @input=${(e) => this._setSeconds(group, e.target.value)}
              @blur=${() => this._commitSeconds(group)}
            />
          </span>
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${seconds >= SECONDS_MAX ? STEP_OFF : STEP_ON}`}
            aria-label="More seconds"
            @click=${() => this._stepSeconds(group, 1)}
          >
            ${buttonText("+")}
          </button>
          ${rangeButton(this, "seconds", SECONDS_MIN, SECONDS_MAX, seconds, "Seconds", group)}
        </span>
    `;
    return this._field("seconds", stepper, "quest-field-seconds");
  }

  _boundedField(item, shown, min, max, label, note, step, set, commit, className = "", field = "count", stepperClass = "") {
    const value = typeof item[field] === "string" ? item[field] : shown;
    const stepper = html`
      <span class="starting-stepper quest-stepper ${stepperClass}">
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${shown <= min ? STEP_OFF : STEP_ON}`}
            aria-label=${`Lower the ${label}`}
            @click=${() => step(-1)}
          >
            ${buttonText("−")}
          </button>
          <span class="bonk-value-box starting-count quest-count">
            <input
              type="text"
              class="starting-count-value bonk-value-input"
              inputmode="numeric"
              autocomplete="off"
              spellcheck="false"
              aria-label=${label}
              .value=${String(value)}
              @input=${(e) => set(e.target.value)}
              @blur=${() => commit()}
            />
          </span>
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${shown >= max ? STEP_OFF : STEP_ON}`}
            aria-label=${`Raise the ${label}`}
            @click=${() => step(1)}
          >
            ${buttonText("+")}
          </button>
          ${rangeButton(this, field, min, max, shown, label, item)}
        </span>
    `;
    return this._field(note, stepper, className);
  }

  _toggleButton(label, on, click, color = STEP_ON) {
    return html`
      <button
        type="button"
        class="quest-toggle"
        style=${`--button-color: ${on ? color : STEP_OFF}`}
        aria-pressed=${on ? "true" : "false"}
        @click=${click}
      >
        ${buttonText(label)}
      </button>
    `;
  }

  _tierLabel(item) {
    const tiers = orderedTiers(item.tiers);
    if (tiers.length === 0) return "No tiers";
    if (tiers.length === QUEST_TIERS.length) return "All tiers";
    if (tiers.join("|") === MAP_TIERS.Forest.join("|")) return "Forest";
    if (tiers.join("|") === MAP_TIERS.Desert.join("|")) return "Desert";
    if (tiers.length === 1) return tiers[0];
    if (tiers.length <= 3) return tiers.join(", ");
    return `${tiers.length} tiers`;
  }

  _tierNote(item) {
    const count = item.tiers.size;
    if (count === 0) return "Pick at least one tier.";
    if (item.kind === "survive_swarm") {
      if (count === 1) return "Lasting the seconds on this tier finishes this quest.";
      return "Turn on the tiers that share this quest. Lasting the seconds on any one of them finishes it.";
    }
    if (item.kind === "greed_shrines") {
      const tier = count === 1 ? "the selected tier" : "any selected tier";
      if (item.live)
        return `Activate all Greed Shrines on one stage of ${tier}, then win that tier in the same run.`;
      return `Activate all Greed Shrines on one stage of ${tier}. You can die afterward and still get credit.`;
    }
    if (item.kind === "weapon_kill") {
      if (item.weapon === "any") return item.count_mode === "per_target" ? "Reach the kill count with any one weapon on the selected tiers." : "All matching weapon kills on the selected tiers count together.";
      if (count === 1) return "Kills with this weapon on this tier count.";
      return "Turn on the tiers that share this quest. Kills with this weapon on any one of them count.";
    }
    if (item.kind === "weapon_level") {
      if (item.weapon === "any") return "Reaching the level with any single weapon on a selected tier finishes this quest.";
      if (count === 1) return "Reaching the level on this tier finishes this quest.";
      return "Turn on the tiers that share this quest. Reaching the level on any one of them finishes it.";
    }
    if (item.kind === "tome_level") {
      if (item.tome === "any") return "Reaching the level with any single tome on a selected tier finishes this quest.";
      return "Reaching the level with a selected tome on any selected tier finishes this quest.";
    }
    if (item.kind === "run_level") {
      if (count === 1) return "Reaching the level on this tier finishes this quest.";
      return "Turn on the tiers that share this quest. Reaching the level on any one of them finishes it.";
    }
    if (item.kind === "blow_microwave") {
      if (count === 1) return "Explosions on this tier count.";
      return "Turn on the tiers where an explosion counts. Any one of them counts.";
    }
    if (item.kind === "kill") {
      if (count === 1) return "Kills on this tier count.";
      return "Turn on the tiers where a kill counts. Any one of them counts.";
    }
    if (item.kind === "open_chest" || item.kind === "break_pot" || item.kind === "charge_shrine") {
      if (count === 1) return "Progress on this tier counts.";
      return "Turn on the tiers where this counts. Any one of them counts.";
    }
    if (count === 1) return "Clearing this tier finishes this quest.";
    if (item.rule === "every")
      return "Turn on the tiers that share this quest. Clearing all of them finishes it.";
    return "Turn on the tiers that share this quest. Clearing any one of them finishes it.";
  }

  _tierSection(item) {
    return html`
      <section class="quest-filter-section">
        <p class="quest-filter-heading">Tiers</p>
        <div class="quest-tiers-picks">
          ${QUEST_TIERS.map((name) =>
            this._toggleButton(name, item.tiers.has(name), () => this._toggleTier(item, name), TIER_COLORS[name]),
          )}
        </div>
        <p class="quest-tiers-note">${this._tierNote(item)}</p>
      </section>
    `;
  }

  _rarityLabel(item) {
    const picked = orderedRarities(item.rarities);
    if (!picked.length || picked.length === MICROWAVE_RARITIES.length) return "Any microwave";
    if (picked.length === 1) return picked[0];
    return picked.join(", ");
  }

  _toggleRarity(item, name) {
    const next = new Set(item.rarities);
    if (next.has(name)) next.delete(name);
    else next.add(name);
    item.rarities = next;
    this._items = [...this._items];
  }

  _toggleRarityMenu(item, event) {
    event.stopPropagation();
    this._openFilters = null;
    this._openRarity = this._openRarity === item.id ? null : item.id;
  }

  _rarityField(item) {
    const open = this._openRarity === item.id;
    const label = this._rarityLabel(item);
    return this._field(
      "type",
      html`
        <div class="dropdown quest-rarity ${open ? "is-open" : ""}">
          <div class="field-shell">
            <div
              class="dropdown-trigger"
              tabindex="0"
              role="button"
              aria-expanded=${open ? "true" : "false"}
              aria-haspopup="dialog"
              aria-label=${`Microwave type, ${label}`}
              @click=${(event) => this._toggleRarityMenu(item, event)}
              @keydown=${(event) => {
                if (event.key !== "Enter" && event.key !== " ") return;
                event.preventDefault();
                this._toggleRarityMenu(item, event);
              }}
            >
              <span class="dropdown-label">${label}</span>
              <span class="dropdown-chevron" aria-hidden="true"><img src="assets/arrow.png" alt="" /></span>
            </div>
          </div>
          <div class="dropdown-panel" role="dialog" aria-label="Microwave type" ?hidden=${!open}>
            <div class="dropdown-panel-body">
              <div class="quest-tiers-picks">
                ${MICROWAVE_RARITIES.map((name) =>
                  this._toggleButton(
                    name,
                    item.rarities.has(name),
                    () => this._toggleRarity(item, name),
                    RARITY_COLORS[name],
                  ),
                )}
              </div>
              <p class="quest-tiers-note">
                You can change what rarity this quest applies to.
              </p>
            </div>
            <div class="dropdown-panel-frame" aria-hidden="true"></div>
          </div>
        </div>
      `,
      "quest-field-mode",
    );
  }

  _microwaveCountField(item) {
    return this._boundedField(
      item,
      this._shownMicrowaveCount(item),
      1,
      MICROWAVE_COUNT_MAX,
      "Times",
      "times",
      (delta) => this._stepMicrowaveCount(item, delta),
      (raw) => this._setMicrowaveCount(item, raw),
      () => this._commitMicrowaveCount(item),
      "quest-field-count",
      "count",
      "quest-times",
    );
  }

  _characterAmountField(item) {
    return this._boundedField(
      item,
      this._shownCharacterAmount(item),
      1,
      this.characterLimit,
      "Characters",
      "characters",
      (delta) => this._stepCharacterAmount(item, delta),
      (raw) => this._setCharacterAmount(item, raw),
      () => this._commitCharacterAmount(item),
      "quest-field-count",
      "amount",
    );
  }

  _anyCharacters() {
    return html`
      <div class="dropdown quest-any">
        <div class="field-shell">
          <div class="dropdown-trigger" aria-disabled="true">
            <span class="dropdown-label">
              <span class="quest-who-text">Any</span>
            </span>
          </div>
        </div>
      </div>
    `;
  }

  _characterLevelField(item) {
    return this._boundedField(
      item,
      this._shownCharacterLevel(item),
      1,
      CHARACTER_LEVEL_MAX,
      "Rank",
      "rank",
      (delta) => this._stepCharacterLevel(item, delta),
      (raw) => this._setCharacterLevel(item, raw),
      () => this._commitCharacterLevel(item),
      "quest-field-level",
      "level",
    );
  }

  _runLevelField(item) {
    return this._boundedField(
      item,
      this._shownCharacterLevel(item, RUN_LEVEL_MAX),
      1,
      RUN_LEVEL_MAX,
      "Level",
      "level",
      (delta) => this._stepCharacterLevel(item, delta, RUN_LEVEL_MAX),
      (raw) => this._setCharacterLevel(item, raw),
      () => this._commitCharacterLevel(item, RUN_LEVEL_MAX),
      "quest-field-level",
      "level",
    );
  }

  _weaponField(item) {
    if (item.kind === "weapon_level" || item.kind === "tome_level") {
      return this._boundedField(
        item,
        this._shownWeaponLevel(item),
        1,
        WEAPON_LEVEL_MAX,
        "Level",
        "level",
        (delta) => this._stepWeaponLevel(item, delta),
        (raw) => this._setWeaponLevel(item, raw),
        () => this._commitWeaponLevel(item),
        "quest-field-level",
        "level",
      );
    }
    return this._boundedField(
      item,
      this._shownWeaponCount(item),
      1,
      WEAPON_KILL_MAX,
      "Kills",
      "kills",
      (delta) => this._stepWeaponCount(item, delta),
      (raw) => this._setCount(item, raw),
      () => this._commitWeaponCount(item),
      "quest-field-kills",
    );
  }

  _branch(item, singular, id) {
    return branchTarget(item, singular, id);
  }

  _branchTaken(item, singular, ids) {
    const existing = this._items.map(row => this._objective(row));
    return ids.filter(id => {
      if (id === "any") return false;
      const candidate = this._objective(this._branch(item, singular, id));
      return existing.some(row => row.key === candidate.key && overlaps(row.intervals, candidate.intervals));
    });
  }

  _branchMany(item, singular, ids) {
    const taken = this._branchTaken(item, singular, ids);
    const available = [...new Set(ids)].filter(id => id !== "any" && !taken.includes(id));
    if (!available.length || available.length > this._remaining()) return;
    this._changeItems([...this._items, ...available.map(id => ({...this._branch(item, singular, id), id:nextId++}))]);
  }

  _counting(item, noun) {
    return html`<div class="dropdown-counting">
      <div class="quest-progression-row"><span>Combine kills</span>
        <bonk-toggle label="Combine kills" .checked=${(item.count_mode || "combined") === "combined"}
          @bonk-change=${event=>{item.count_mode=event.detail?"combined":"per_target";this._items=[...this._items];}}
        ></bonk-toggle></div>
      <p>${item.count_mode === "per_target" ? `One selected ${noun} type must reach the kill goal.` : `Kills from selected ${noun} types count together.`}</p>
    </div>`;
  }

  _fields(item, remaining) {
    const weapon = item.kind === "weapon_kill" || item.kind === "weapon_level";
    const tome = item.kind === "tome_level";
    const characterLevel = item.kind === "character_level";
    const runLevel = item.kind === "run_level";
    const microwave = item.kind === "blow_microwave";
    const counted =
      !weapon &&
      !tome &&
      !characterLevel &&
      !runLevel &&
      !microwave &&
      item.kind !== "complete_tier" &&
      item.kind !== "survive_swarm" &&
      item.kind !== "greed_shrines";
    return html`
        ${this._field(
          "quest",
          html`
            <bonk-dropdown
              class="quest-kind"
              options=${KIND_IDS.join("|")}
              labels=${KIND_LABELS.join("|")}
              .value=${item.kind}
              @bonk-change=${(e) => this._setKind(item, e.detail)}
            ></bonk-dropdown>
          `,
          "quest-field-kind",
        )}
        ${weapon
          ? html`
              ${this._field(
                "weapon",
                html`
                  <bonk-dropdown
                    class="quest-weapon"
                    icons="assets/weapons"
                    multi
                    grouped
                    target-name="weapon"
                    .max=${remaining}
                    .selected=${item.weapons?.length ? item.weapons : [item.weapon]}
                    options=${WEAPON_IDS.join("|")}
                    labels=${WEAPON_LABELS.join("|")}
                    .value=${item.weapon}
                    .branchTaken=${() => this._branchTaken(item, "weapon", WEAPON_IDS)}
                    .header=${item.kind === "weapon_kill" ? this._counting(item,"weapon") : ""}
                    @bonk-add-many=${event=>this._branchMany(item,"weapon",event.detail)}
                    @bonk-change-group=${(e) => {
                      item.weapon = e.detail[0];
                      item.weapons = e.detail.length > 1 ? e.detail : undefined;
                      this._items = [...this._items];
                    }}
                  ></bonk-dropdown>
                `,
                "quest-field-weapon",
              )}
            `
          : ""}
        ${tome ? this._field("tome", html`
          <bonk-dropdown class="quest-weapon" icons="assets/tomes" grouped multi target-name="tome"
            .selected=${item.tomes?.length ? item.tomes : [item.tome]}
            .max=${remaining} .branchTaken=${() => this._branchTaken(item, "tome", TOME_IDS)}
            @bonk-add-many=${event=>this._branchMany(item,"tome",event.detail)}
            options=${TOME_IDS.join("|")} labels=${TOME_LABELS.join("|")} .value=${item.tome}
            @bonk-change-group=${e => { item.tome = e.detail[0]; item.tomes = e.detail.length > 1 ? e.detail : undefined; this._items = [...this._items]; }}
          ></bonk-dropdown>`, "quest-field-weapon") : ""}
        ${["kill", "weapon_kill"].includes(item.kind)
          ? this._field(
              "enemy",
              html`
                <bonk-dropdown
                  class="quest-enemy"
                  grouped
                  defer-selection
                  ?multi=${item.kind === "kill"}
                  .max=${remaining}
                  .branchTaken=${() => this._branchTaken(item, "enemy", ENEMY_IDS)}
                  @bonk-add-many=${event=>this._branchMany(item,"enemy",event.detail)}
                  target-name="enemy"
                  icons="assets/enemies"
                  options=${ENEMY_IDS.join("|")}
                  labels=${ENEMY_LABELS.join("|")}
                  .groups=${ENEMY_GROUPS}
                  .selected=${item.enemy === "none" ? [] : item.enemies?.length ? item.enemies : [item.enemy || "any"]}
                  .value=${item.enemy}
                  .header=${item.kind === "kill" ? this._counting(item,"enemy") : html`<div class="dropdown-counting"><p>Only kills against selected enemies count for this weapon quest.</p></div>`}
                  @bonk-draft-group=${event => {
                    if (event.detail.length) event.currentTarget.closest(".quest-card")?.querySelector(".quest-enemy-warning")?.setAttribute("hidden", "");
                  }}
                  @bonk-change-group=${(event) => {
                    if (!event.detail.length) event.currentTarget.closest(".quest-card")?.querySelector(".quest-enemy-warning")?.removeAttribute("hidden");
                    item.enemy = event.detail[0] || "none";
                    item.enemies = event.detail.length > 1 ? event.detail : undefined;
                    this._items = [...this._items];
                  }}
                ></bonk-dropdown>
              `,
              "quest-field-enemy",
            )
          : ""}
        ${item.kind === "complete_tier"
          ? html`
              ${this._field(
                "rule",
                html`
                  <bonk-dropdown
                    class="quest-mode"
                    options="any|every"
                    labels="Any|Every"
                    .value=${item.rule === "every" ? "every" : "any"}
                    @bonk-change=${(e) => this._setRule(item, e.detail)}
                  ></bonk-dropdown>
                `,
                "quest-field-mode",
              )}
            `
          : ""}
        ${item.kind === "survive_swarm"
          ? html`
              ${this._secondsField(item)}
            `
          : ""}
        ${item.kind === "greed_shrines"
          ? html`
              ${this._field(
                "requirement",
                html`
                  <bonk-dropdown
                    class="quest-mode"
                    options="off|on"
                    labels="Shrines only|Shrines + win the tier"
                    .value=${item.live ? "on" : "off"}
                    @bonk-change=${(e) => this._setLive(item, e.detail === "on")}
                  ></bonk-dropdown>
                `,
                "quest-field-mode",
              )}
            `
          : ""}
        ${counted && item.kind !== "kill"
          ? this._field(
              "amount",
              html`
                <bonk-dropdown
                  class="quest-mode"
                  options="count|all"
                  labels="Amount|All in the run"
                  .value=${item.all ? "all" : "count"}
                  @bonk-change=${(e) => this._setAll(item, e.detail === "all")}
                ></bonk-dropdown>
              `,
              "quest-field-mode",
            )
          : ""}
        ${characterLevel && this.scope === "global"
          ? this._field("who", this._anyCharacters(), "quest-field-any")
          : ""}
        ${characterLevel && this.scope === "global" ? this._characterAmountField(item) : ""}
        ${characterLevel ? this._characterLevelField(item) : ""}
        ${runLevel ? this._runLevelField(item) : ""}
        ${weapon || tome ? this._weaponField(item) : ""}
        ${microwave ? this._rarityField(item) : ""}
        ${microwave ? this._microwaveCountField(item) : ""}
        ${counted && !item.all ? this._countField(item) : ""}
        <div class="quest-row-end">
          ${this._filterField(item)}
          <div class="quest-actions">
            ${stepTarget(item) ? this._field("steps", html`
              <button type="button" class="quest-steps" aria-label="Create quest steps"
                ?disabled=${item.enemy === "none" || item.tiers?.size === 0 || (this.scope === "character" && !!this._characterWarning(item))}
                @click=${() => this._steps(item)}>
                <svg viewBox="0 0 24 16" aria-hidden="true" fill="currentColor">
                  <path d="M1 11h6v4H1zm8-5h6v9H9zm8-5h6v14h-6z"/>
                </svg>
              </button>`) : ""}
            ${this._field("remove", html`
              <button type="button" class="quest-remove" aria-label="Remove quest"
                @click=${() => this._remove(new Set([item.id]))}>
                <img src="assets/banish.png" alt="" />
              </button>`)}
          </div>
        </div>
    `;
  }

  _whoLabel(item) {
    if (item.ranges?.characterCount) return { text: `${this._characterRange(item).join("–")} characters`, icon: "" };
    const selected = this._selectedCharacters(item);
    const count = this._shownCharacterCount(item);
    if (selected.length === this.roster.length && count === this.roster.length)
      return { text: "Every character", icon: "" };
    if (selected.length === 1) return { text: selected[0].label, icon: selected[0].id };
    if (selected.length > 1 && selected.length === count && selected.length <= 3)
      return {
        text: selected.map((character) => character.label).join(", "),
        icon: selected[0].id,
      };
    if (selected.length === 0) return { text: "None", icon: "" };
    return { text: count === 1 ? "1 character" : `${count} characters`, icon: "" };
  }

  _nameList(labels) {
    if (labels.length <= 1) return labels[0] || "";
    if (labels.length === 2) return `${labels[0]} and ${labels[1]}`;
    return `${labels.slice(0, -1).join(", ")}, and ${labels[labels.length - 1]}`;
  }

  _whoSummary(item) {
    if (item.ranges?.characterCount) return `This quest rolls ${this._characterRange(item).join("–")} of the ${this._selectedCharacters(item).length} selected characters.`;
    const selected = this._selectedCharacters(item);
    const count = this._shownCharacterCount(item);
    if (selected.length < count) return "";
    if (count === selected.length && selected.length === this.roster.length)
      return "This quest will be given to every character.";
    const names = this._nameList(selected.map((character) => character.label));
    if (count === selected.length) return `This quest will be given to ${names}.`;
    const picked = count === 1 ? "1 random character" : `${count} random characters`;
    const pool = selected.length === this.roster.length ? "every character" : names;
    return `This quest will be given to ${picked} from the pool of ${pool}.`;
  }

  _filterSections(item) {
    const sections = ["logic"];
    if (usesMapTiers(item.kind)) sections.push("tiers");
    if (this.scope === "character") sections.push("characters");
    return sections;
  }

  _filterLabel(item) {
    const parts = [];
    if (usesMapTiers(item.kind)) parts.push(this._tierLabel(item));
    if (this.scope === "character") parts.push(this._whoLabel(item).text);
    if (!parts.length) parts.push("Logic");
    return parts.join(" · ");
  }

  _toggleFilters(item, event) {
    event.stopPropagation();
    this._openRarity = null;
    this._openFilters = this._openFilters === item.id ? null : item.id;
  }

  _filterField(item) {
    if (!this._filterSections(item).length) return "";
    return this._field("filters", this._filters(item), "quest-field-who quest-field-filters");
  }

  _filters(item) {
    const open = this._openFilters === item.id;
    const label = this._filterLabel(item);
    const sections = this._filterSections(item);
    const icons = sections.includes("characters");
    return html`
      <div class="dropdown quest-who quest-filters ${open ? "is-open" : ""}">
        <div class="field-shell">
          <div
            class="dropdown-trigger"
            tabindex="0"
            role="button"
            aria-expanded=${open ? "true" : "false"}
            aria-haspopup="dialog"
            aria-label=${`Filters, ${label}`}
            @click=${(event) => this._toggleFilters(item, event)}
            @keydown=${(event) => {
              if (event.key !== "Enter" && event.key !== " ") return;
              event.preventDefault();
              this._toggleFilters(item, event);
            }}
          >
            <span class="dropdown-label">
              <span class="quest-who-text">${label}</span>
            </span>
            <span class="dropdown-chevron" aria-hidden="true"
              ><img src="assets/arrow.png" alt=""
            /></span>
          </div>
        </div>
        <div
          class="dropdown-panel mobile-fullscreen ${icons ? "is-icons" : ""}"
          role="dialog"
          aria-label="Filters"
          ?hidden=${!open}
        >
          <button
            type="button"
            class="quest-who-close"
            aria-label="Close"
            @click=${() => {
              this._openFilters = null;
            }}
          >
            <img src="assets/banish.png" alt="" />
          </button>
          <div class="quest-filter-scroll">
            ${open && sections.includes("logic") ? this._logicSection(item) : ""}
            ${open && sections.includes("tiers") ? this._tierSection(item) : ""}
            ${open && sections.includes("characters") ? this._characterSection(item) : ""}
          </div>
          <div class="dropdown-panel-frame" aria-hidden="true"></div>
        </div>
      </div>
    `;
  }

  _logicSection(item) {
    return html`
      <section class="quest-filter-section">
        <div class="quest-progression-row">
          <span class="quest-progression-label" ${ref((row) => {
            if (!row || progressionTooltipRows.has(row)) return;
            progressionTooltipRows.add(row);
            attachTooltip(row, () => row.parentElement.querySelector("bonk-toggle")?.description || "");
          })}>Allow progression items</span>
          <bonk-toggle
            label="Allow progression items"
            description="When turned off, this quest's reward cannot be a progression item."
            .checked=${item.progression !== "exclude"}
            @bonk-change=${(event) => {
              item.progression = event.detail ? "allow" : "exclude";
              this._items = [...this._items];
            }}
          ></bonk-toggle>
        </div>
      </section>
    `;
  }

  _characterSection(item) {
    const count = this._shownCharacterCount(item);
    const cap = this._selectedCharacters(item).length;
    const allOn = this.roster.every((character) => item.characters.has(character.id));
    const bulk = allOn ? "Unselect all" : "Select all";
    const warning = this._characterWarning(item);
    const summary = this._whoSummary(item);
    return html`
      <section class="quest-filter-section">
        <p class="quest-filter-heading">Characters</p>
        <div class="quest-who-bar">
            <span class="starting-count-label">Roll</span>
            <span class="starting-stepper quest-stepper">
              <button
                type="button"
                class="starting-step"
                style=${`--button-color: ${count <= 1 ? STEP_OFF : STEP_ON}`}
                aria-label="Roll one fewer character"
                @click=${() => this._stepCharacterCount(item, -1)}
              >
                ${buttonText("−")}
              </button>
              <span class="bonk-value-box starting-count quest-count">
                <input
                  type="text"
                  class="starting-count-value bonk-value-input"
                  inputmode="numeric"
                  autocomplete="off"
                  spellcheck="false"
                  aria-label="How many characters to roll"
                  .value=${String(typeof item.characterCount === "string" ? item.characterCount : count)}
                  @input=${(e) => this._setCharacterCount(item, e.target.value)}
                  @blur=${() => this._commitCharacterCount(item)}
                />
              </span>
              <button
                type="button"
                class="starting-step"
                style=${`--button-color: ${cap < 1 || count >= cap ? STEP_OFF : STEP_ON}`}
                aria-label="Roll one more character"
                @click=${() => this._stepCharacterCount(item, 1)}
              >
                ${buttonText("+")}
              </button>
              ${rangeButton(this, "characterCount", 1, this._characterLimit(item), count, "Characters to roll", item)}
            </span>
            <button
              type="button"
              class="quest-who-bulk"
              style=${`--button-color: ${STEP_ON}`}
              aria-label=${`${bulk} characters`}
              @click=${() => this._toggleAllCharacters(item)}
            >
              ${buttonText(bulk)}
            </button>
          </div>
          <p class="quest-who-note">
            Rolls this quest for ${this._characterRange(item)?.join("–") ?? count} from the pool of characters you've selected below.
          </p>
          ${warning ? html`<p class="starting-warning quest-who-warning">${warning}</p>` : ""}
          <div class="dropdown-panel-body is-icons">
            ${this.roster.map((entry) => {
              const on = item.characters.has(entry.id);
              return html`
                <div
                  class="dropdown-option is-icon ${on ? "is-picked" : ""}"
                  role="option"
                  aria-selected=${on ? "true" : "false"}
                  aria-label=${entry.label}
                  title=${entry.label}
                  @click=${() => this._toggleCharacter(item, entry.id)}
                >
                  <span class="dropdown-option-square">
                    <img src="assets/characters/${entry.id}.png" alt="" />
                    <span class="dropdown-option-frame" aria-hidden="true"></span>
                    ${on
                      ? html`<span class="dropdown-option-pick" aria-hidden="true"></span
                          ><span class="dropdown-option-check" aria-hidden="true"></span>`
                      : ""}
                  </span>
                  <span class="dropdown-option-name">${entry.label}</span>
                </div>
              `;
            })}
          </div>
          ${summary ? html`<p class="quest-who-summary">${summary}</p>` : ""}
      </section>
    `;
  }

  _cardWarnings(item, duplicates) {
    const open = this._openFilters === item.id;
    const warnings = [];
    const missingEnemy = ["kill", "weapon_kill"].includes(item.kind) && item.enemy === "none";
    if (item.kind === "complete_tier" && item.tiers.size === 0)
      warnings.push("A complete tier quest needs a tier.");
    if (item.kind === "survive_swarm" && item.tiers.size === 0)
      warnings.push("A swarm quest needs a tier.");
    if (item.kind === "greed_shrines" && item.tiers.size === 0)
      warnings.push("A greed shrine quest needs a tier.");
    if (item.kind === "weapon_kill" && item.tiers.size === 0)
      warnings.push("A weapon kill quest needs a tier.");
    if (item.kind === "tome_level" && item.tiers.size === 0)
      warnings.push("A tome level quest needs a tier.");
    if (item.kind === "weapon_level" && item.tiers.size === 0)
      warnings.push("A weapon level quest needs a tier.");
    if (item.kind === "run_level" && item.tiers.size === 0)
      warnings.push("A run level quest needs a tier.");
    if (
      (item.kind === "kill" ||
        item.kind === "open_chest" ||
        item.kind === "break_pot" ||
        item.kind === "charge_shrine" ||
        item.kind === "blow_microwave") &&
      item.tiers.size === 0
    )
      warnings.push("This quest needs a tier.");
    if (duplicates.has(item.id))
      warnings.push("Two quests here can produce the same objective.");
    if (this.scope === "character" && !open) {
      const character = this._characterWarning(item);
      if (character) warnings.push(character);
    }
    return html`
      ${missingEnemy ? html`<p class="starting-warning quest-enemy-warning">Select at least one enemy for this quest.</p>` : ""}
      ${warnings.map(text => html`<p class="starting-warning">${text}</p>`)}
    `;
  }

  _row(item, remaining, index, selected) {
    const tiered = [
      "weapon_kill", "weapon_level", "tome_level", "run_level", "complete_tier", "survive_swarm", "greed_shrines",
    ].includes(item.kind);
    return html`
      <div class="quest-row ${item.kind === "kill" ? "is-kill" : ""} ${tiered ? "is-tiers" : ""}"
        ?data-selected=${selected}
        @click=${event => this._selectRow(event, item)}
        @contextmenu=${event => this._selectRow(event, item)}>
        <button type="button" class="quest-select" aria-label=${`Select quest ${index + 1}`}
          aria-pressed=${selected} title="Select quest">
          <svg viewBox="0 0 20 20" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2">
            <rect x="2" y="2" width="16" height="16" rx="2" />
            <path d="M5 10l4 4 6-8" />
          </svg>
        </button>
        ${this._previousSelection ? noChange : this._fields(item, remaining)}
      </div>
    `;
  }

  _card(item, duplicates, remaining, index) {
    const selected = this._selection.ids.has(item.id);
    if (this._previousSelection?.ids.has(item.id) === selected) return noChange;
    return html`
      <div class="quest-card" data-quest-id=${item.id}
        ${ref(card => {
          if (card && !card.style.containIntrinsicBlockSize) this._cardSizes.observe(card);
        })}>
        ${this._row(item, remaining, index, selected)}
        ${this._previousSelection ? noChange : this._cardWarnings(item, duplicates)}
      </div>
    `;
  }

  _objective(item) {
    const quest = this._serialize(item);
    const intervals = [];
    for (const key of ["count", "level", "amount", "seconds"]) {
      if (typeof quest[key] !== "number") continue;
      const pair = item.ranges?.[key] ?? [quest[key], quest[key]];
      intervals.push(key === "amount" ? pair.map(n => Math.min(n, this.characterLimit)) : pair);
      quest[key] = 1;
    }
    const key = questAction({ ...quest, scope: "global" }) ?? item.id;
    return { key, intervals, id: item.id };
  }

  _duplicates() {
    const seen = new Map();
    const duplicates = new Set();
    for (const item of this._items) {
      const row = this._objective(item);
      const group = seen.get(row.key) ?? [];
      for (const other of group) {
        if (overlaps(row.intervals, other.intervals)) {
          duplicates.add(row.id);
          duplicates.add(other.id);
        }
      }
      group.push(row);
      seen.set(row.key, group);
    }
    return duplicates;
  }

  _warnings() {
    const total = this._questTotal();
    if (total > QUEST_LIMIT) return [`There can only be ${QUEST_LIMIT} quests.`];
    return [];
  }

  _toolbar(position, remaining) {
    const open = this._addOpen === position;
    const count = this._items.length;
    return html`
      <div class="quest-toolbar">
        <div class="quest-add ${open ? "is-open" : ""}">
          <button
            type="button"
            ?disabled=${!remaining}
            aria-expanded=${open}
            aria-haspopup="listbox"
            aria-label="Add quest"
            @click=${async event => {
              this._addOpen = open ? false : position;
              if (!open && event.detail === 0) {
                await this.updateComplete;
                this.querySelector(".quest-add.is-open .dropdown-option")?.focus();
              }
            }}
          >
            ${buttonText("ADD QUEST")}
          </button>
          <div class="dropdown-panel" role="listbox" aria-label="Quest type" ?hidden=${!open}
            @keydown=${event => {
              if (["Enter", " "].includes(event.key)) {
                event.preventDefault();
                event.target.click();
              } else if (["ArrowDown", "ArrowUp"].includes(event.key)) {
                event.preventDefault();
                const list = event.target.parentElement;
                const next = event.key === "ArrowDown" ? event.target.nextElementSibling ?? list.firstElementChild
                  : event.target.previousElementSibling ?? list.lastElementChild;
                next.focus();
              }
            }}>
            <div class="dropdown-panel-body">
              ${KIND_IDS.map(
                (id, index) => html`
                  <div
                    class="dropdown-option"
                    role="option"
                    tabindex="0"
                    @click=${() => this._add(id)}
                  >
                    <span>${KIND_LABELS[index]}</span>
                  </div>
                `,
              )}
            </div>
            <div class="dropdown-panel-frame" aria-hidden="true"></div>
          </div>
        </div>
        ${count ? html`<span>${questCount(count)}</span>` : ""}
        ${!remaining ? html`<span>Quest limit reached</span>` : ""}
      </div>
    `;
  }

  render() {
    const selectionOnly = !!this._previousSelection;
    const duplicates = selectionOnly ? null : this._duplicates();
    const remaining = selectionOnly ? null : this._remaining();
    return html`
      <div class="quest-objectives" @keydown=${this._selectionKey}>
        ${selectionOnly ? noChange : this._warnings().map(text => html`<p class="starting-warning">${text}</p>`)}
        ${selectionOnly ? noChange : this._toolbar("top", remaining)}
        ${repeat(this._items, item => item.id, (item, index) => this._card(item, duplicates, remaining, index))}
        ${this._items.length < 5 ? "" : selectionOnly ? noChange : this._toolbar("bottom", remaining)}
        ${this._selection.ids.size ? html`
          <div class="quest-toolbar quest-selection" role="group" aria-label="Selected quests">
            <button type="button" class="quest-select-all" ?disabled=${this._selection.ids.size === this._items.length}
              @click=${this._selectAll}>${buttonText("Select all")}</button>
            <button type="button" class="quest-clear" @click=${this._clearSelection}>${buttonText("Clear")}</button>
            <button type="button" class="quest-delete" aria-label=${`Remove ${questCount(this._selection.ids.size)}`}
              @click=${() => this._remove(this._selection.ids)}>
              ${buttonText(`Remove (${this._selection.ids.size})`)}
            </button>
          </div>` : ""}
      </div>
    `;
  }
}

customElements.define("quest-objectives", QuestObjectives);
