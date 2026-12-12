import { questLocationNames } from "./components/quest-objectives.js";
import { characterLabel, itemLabel } from "./display-names.js";
import { mapGateValue } from "./map-settings.js";
import { questCheckParts, summarizeSlot } from "./slot-summary.js";
import { attachTooltip } from "./tooltip.js";

const TRAP_LABELS = {
  lose_money: "Lose Money",
  slow_player: "Slow Player",
  swarm_spawn: "Swarm Spawn",
  enemy_speedup: "Enemy Speedup",
  random_warp: "Random Warp",
  disable_jump: "Disable Jump",
  tornado_spawn: "Tornado Spawn",
  greed_shrine: "Greed Shrine",
  miniboss_spawn: "Miniboss Spawn",
  remove_item: "Remove Item",
  map_fog: "Map Fog",
  boss_curse: "Boss Curse",
  chest_price_increase: "Chest Price Increase",
};

function counter(option, fallback, min, max) {
  const el = document.querySelector(`run-start-count[option="${option}"]`);
  const count = Math.round(Number(el ? el.value : fallback));
  if (!Number.isFinite(count)) return fallback;
  return Math.min(max, Math.max(min, count));
}

function enumValue(option, fallback) {
  const el = document.querySelector(`setting-enum[option="${option}"]`);
  if (!el) return fallback;
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  const index = el.hasUpdated ? el._i : Number(el.initialIndex ?? el.getAttribute("initial-index")) || 0;
  return values[index] ?? values[0] ?? fallback;
}

function on(option) {
  return enumValue(option, "false") === "true";
}

function slotSpan(startOption, maxOption, startFallback, maxFallback) {
  let start = counter(startOption, startFallback, 1, 7);
  let max = counter(maxOption, maxFallback, 1, 7);
  if (max < start) max = start;
  return max - start;
}

function readState() {
  const start = document.querySelector("starting-loadout").selection();
  const startingCharacters = Math.max(0, Math.round(Number(start.characterCount)) || 0);
  const startingItems =
    start.itemMode === "rarity"
      ? ["common", "rare", "epic", "legendary"].reduce(
          (total, rarity) => total + (Math.max(0, Math.round(Number(start.rarityCounts[rarity]))) || 0),
          0,
        )
      : Math.max(0, Math.round(Number(start.itemCount)) || 0);
  const power = document.querySelector("powerup-settings").selection();
  const traps = document.querySelector("trap-settings").selection();
  const questList = [];
  for (const el of document.querySelectorAll("quest-objectives")) questList.push(...el.objectives());
  const questParts = questCheckParts(questList, questLocationNames);
  return {
    chestLocations: counter("chest_locations", 12, 0, 100),
    shopLocations: counter("shop_locations", 0, 0, 100),
    quests: questParts.total,
    questParts,
    questList,
    goal: {
      stageMode: enumValue("goal_stage_mode", "off"),
      stageWins: counter("goal_stage_wins", 0, 0, 999),
      tiers: {
        forest1: counter("goal_forest_tier_1", 0, 0, 999),
        forest2: counter("goal_forest_tier_2", 0, 0, 999),
        forest3: counter("goal_forest_tier_3", 0, 0, 999),
        desert1: counter("goal_desert_tier_1", 0, 0, 999),
        desert2: counter("goal_desert_tier_2", 0, 0, 999),
        desert3: counter("goal_desert_tier_3", 0, 0, 999),
        graveyard: counter("goal_graveyard_wins", 0, 0, 999),
      },
      winMode: enumValue("goal_win_mode", "off"),
      characterWins: counter("goal_character_wins", 0, 0, 999),
      wins: document.getElementById("goal-win-characters").selection(),
    },
    mapProgression: enumValue("map_progression", "progressive_tiers"),
    mapGate: mapGateValue(),
    shop: {
      refresh: counter("shop_refresh_max", 6, 1, 20),
      skip: counter("shop_skip_max", 6, 1, 20),
      banish: counter("shop_banish_max", 6, 1, 20),
    },
    weaponSlots: slotSpan("starting_weapon_slots", "max_weapon_slots", 2, 4),
    tomeSlots: slotSpan("starting_tome_slots", "max_tome_slots", 2, 4),
    chestUpgradeSteps: counter("chest_upgrade_steps", 0, 0, 20),
    powerups: Object.entries(power)
      .filter(([, enabled]) => enabled)
      .map(([id]) => id),
    shrine: enumValue("shrine_randomization", "off"),
    interactables: {
      moai: on("moai_unlock"),
      balance: on("balance_shrine"),
      shady: enumValue("shady_guys", "off"),
      microwave: enumValue("microwave", "off"),
      pots: enumValue("pots", "off"),
      tumbleweeds: on("tumbleweed_unlock"),
      chests: enumValue("chests", "off"),
      crypt: on("crypt_unlock"),
      difficulty: enumValue("difficulty_shrines", "off"),
      succ: on("succ_shrine"),
    },
    traps: traps.enabled
      ? traps.traps
          .filter((trap) => trap.on && trap.count >= 1 && TRAP_LABELS[trap.id])
          .map((trap) => ({ name: TRAP_LABELS[trap.id], count: trap.count }))
      : [],
    rewards: Object.fromEntries(document.querySelector("filler-settings").selection().traps
      .map((filler) => [filler.id, filler.on ? filler.count : 0])),
    runStart: on("run_start_items")
      ? {
          Common: counter("run_start_common", 0, 0, 99),
          Rare: counter("run_start_rare", 0, 0, 99),
          Epic: counter("run_start_epic", 0, 0, 99),
          Legendary: counter("run_start_legendary", 0, 0, 99),
        }
      : {},
    fog: {
      mode: enumValue("fogged_map", "unlock"),
      steps: counter("fog_steps", 5, 2, 5),
    },
    startingCharacters,
    startingCharacterNames:
      start.characters.length === startingCharacters
        ? start.characters.map((id) => `Character - ${characterLabel(id)}`)
        : null,
    startingItems,
    startingItemNames:
      start.itemMode !== "rarity" && start.items.length === startingItems
        ? start.items.map((id) => `Item - ${itemLabel(id)}`)
        : null,
    forced: document.querySelector("forced-items").items(),
  };
}

function noun(count, word) {
  return `${count} ${word}${count === 1 ? "" : "s"}`;
}

function term(value, label) {
  const node = document.createElement("span");
  node.className = "slot-eq-term";
  const num = document.createElement("span");
  num.className = "slot-eq-num";
  num.textContent = String(value);
  node.append(num);
  if (label) {
    const caption = document.createElement("span");
    caption.className = "slot-eq-label";
    caption.textContent = label;
    node.append(caption);
  }
  return node;
}

function operator(symbol) {
  const node = document.createElement("span");
  node.className = symbol === "=" ? "slot-eq-op slot-eq-eq" : "slot-eq-op";
  node.textContent = symbol;
  return node;
}

function renderEquation(el, pieces) {
  const nodes = [];
  for (const piece of pieces) {
    nodes.push(piece.op ? operator(piece.op) : term(piece.value, piece.label));
  }
  el.replaceChildren(...nodes);
}

function withResult(pieces, total) {
  if (!pieces.some((piece) => piece.op)) return pieces;
  return [...pieces, { op: "=" }, { value: total, label: "total" }];
}

function chestPieces(each, characters) {
  if (each <= 0) return [{ value: 0 }];
  return withResult(
    [
      { value: each, label: "each" },
      { op: "×" },
      { value: characters, label: "chars" },
    ],
    each * characters,
  );
}

function questPieces(parts) {
  const pieces = [];
  for (const group of parts.character) {
    if (pieces.length) pieces.push({ op: "+" });
    pieces.push(
      { value: group.quests, label: "per" },
      { op: "×" },
      { value: group.characters, label: "chars" },
    );
  }
  if (parts.global) {
    if (pieces.length) pieces.push({ op: "+" });
    pieces.push({ value: parts.global, label: "global" });
  }
  if (!pieces.length) return [{ value: 0 }];
  return withResult(pieces, parts.total);
}

function render() {
  const state = readState();
  const summary = summarizeSlot(state);
  const { locations, items, warnings } = summary;
  const lead = document.querySelector("#slot-summary-lead");
  const warning = document.querySelector("#slot-summary-warning");
  const fits = items.total === locations.total && warnings.length === 0;
  lead.textContent = fits
    ? `This slot adds ${noun(locations.total, "location")} and ${noun(items.total, "item")}.`
    : `This slot adds ${noun(locations.total, "location")}.`;
  document.querySelector("#slot-locations-total").textContent = String(locations.total);
  renderEquation(document.querySelector("#slot-chests"), chestPieces(locations.chestEach, locations.characters));
  document.querySelector("#slot-shop").textContent = String(locations.shop);
  renderEquation(document.querySelector("#slot-quests"), questPieces(state.questParts));
  document.querySelector("#slot-items-total").textContent = String(items.total);
  document.querySelector("#slot-progression").textContent = String(items.progression);
  document.querySelector("#slot-useful").textContent = String(items.useful);
  document.querySelector("#slot-rest").textContent = String(items.traps + items.filler);
  warning.textContent = warnings.join(" ");
  warning.hidden = warnings.length === 0;
}

let frame = 0;

function schedule() {
  cancelAnimationFrame(frame);
  frame = requestAnimationFrame(render);
}

function hintRow(valueId, text) {
  const row = document.querySelector(valueId).closest(".slot-summary-row");
  attachTooltip(row, () => text);
  const label = row.querySelector("span");
  label.classList.add("has-hint");
  label.append(row.querySelector(".hint-badge"));
}

hintRow(
  "#slot-progression",
  "Characters, weapons, shop items, map unlocks, fog, and the unlocks for chests, pots, shrines, and slots. A check or the goal can require these. Tomes move here when a win or a quest needs them.",
);
hintRow(
  "#slot-useful",
  "Passive items, tomes, powerups, shrine stat upgrades, shady guys, and starting items. They help a run, and nothing is locked behind them.",
);
hintRow(
  "#slot-rest",
  "Traps, extra skins and hats, and reward fillers. This number grows or shrinks so the slot has one item for every location.",
);

for (const type of ["click", "input", "change", "bonk-change", "bonk-change-group", "count-change", "quest-change", "settings-applied"]) {
  document.addEventListener(type, schedule);
}

render();
schedule();
