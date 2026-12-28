import { html, render as renderTemplate } from "lit";
import { locationOptions } from "./location-options.js";
import { CHARACTERS } from "./display-names.js";
import { WIN_TIER_WARNINGS } from "./goal-options.js";
import { currentSettings } from "./template-state.js";
import { planSlot } from "./slot-plan.js";
import { attachTooltip } from "./tooltip.js";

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
  const plan = planSlot(currentSettings());
  const { summary, questParts, hasRanges } = plan;
  const { locations, items } = summary;
  const warnings = summary.warnings.filter(message => !Object.values(WIN_TIER_WARNINGS).includes(message));
  const lead = document.querySelector("#slot-summary-lead");
  const warning = document.querySelector("#slot-summary-warning");
  const fits = items.total === locations.total && warnings.length === 0;
  lead.textContent = fits
    ? `This slot adds ${noun(locations.total, "location")} and ${noun(items.total, "item")}.`
    : `This slot adds ${noun(locations.total, "location")}.`;
  if (hasRanges) {
    lead.textContent = fits
      ? "Preview with the most checks and fewest required items. YAML generation rolls values that fit."
      : "No combination within these ranges fits.";
  }
  document.querySelector("#slot-locations-total").textContent = String(locations.total);
  renderEquation(document.querySelector("#slot-chests"), chestPieces(locations.chestEach, locations.characters));
  document.querySelector("#slot-shop").textContent = String(locations.shop);
  renderEquation(document.querySelector("#slot-quests"), questPieces(questParts));
  document.querySelector("#slot-items-total").textContent = String(items.total);
  document.querySelector("#slot-progression").textContent = String(items.progression);
  document.querySelector("#slot-useful").textContent = String(items.useful);
  document.querySelector("#slot-rest").textContent = String(items.traps + items.filler);
  const { goal_characters, goal_track, goal_stage_mode, goal_win_mode, goal_level_mode } = plan.settings;
  const completion = plan.settings.character_completion;
  document.getElementById("completion-no-quests").hidden =
    !["quests", "both"].includes(completion) || questParts.character.length > 0;
  document.getElementById("completion-no-chests").hidden =
    !["chests", "both"].includes(completion) || locations.chestEach > 0;
  document.querySelector("character-pool").startsUnlocked = locations.characters === 1 && goal_characters !== "off"
    && !Object.keys(plan.settings.goal_tier_wins).length
    && [goal_track, goal_stage_mode, goal_win_mode, goal_level_mode].every(mode => mode === "off");
  const smallerPool = locations.characters > 0 && locations.characters < CHARACTERS.length;
  const shortage = summary.open < 0 || summary.free < 0;
  warning.toggleAttribute("data-finish-only", smallerPool && shortage && warnings.length === 1);
  renderTemplate(html`${warnings.join(" ")} ${shortage ? locationOptions : ""}`, warning);
  warning.hidden = !locations.characters || warnings.length === 0;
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
  "Traps, hats, optional skins and filler rewards. This number grows or shrinks so the slot has one item for every location.",
);

for (const type of ["click", "input", "change", "bonk-change", "bonk-change-group", "count-change", "range-change", "quest-change", "settings-applied"]) {
  document.addEventListener(type, schedule);
}

render();
schedule();
