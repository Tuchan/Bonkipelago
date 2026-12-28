import { html, render as renderTemplate } from "lit";
import { repeat } from "lit/directives/repeat.js";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { questAction } from "./components/quest-objectives.js";
import { trapIcon } from "./components/trap-settings.js";
import { completionRow, goalRows, locationRows, playRows } from "./finish-recap.js";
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
      { op: "X" },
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
      { op: "X" },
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

function trapEntry(trap) {
  const spec = document.querySelector("trap-settings").specs.find(entry => entry.id === trap.id);
  return html`<li>
    <img src=${trapIcon(spec)} alt="" loading="lazy" />
    <strong>${trap.count} X ${spec.label}</strong>
    <span>${trap.effect}</span>
  </li>`;
}

function collectionIcons({ kind, ids }) {
  return html`<div class="recap-pool" data-kind=${kind}>
    ${repeat(ids, id => id, id => {
      const name = kind === "powerups" ? gameData.powerups[id].name : gameData.names[kind][id];
      return html`<img src=${`assets/${kind}/${id}.png`} alt=${name} title=${name}
        data-rarity=${kind === "items" ? gameData.items[id] : ""} loading="lazy" />`;
    })}
  </div>`;
}

function recapList(rows) {
  return html`<ul class="recap-rows">
    ${repeat(rows, row => row.label, row => html`
      <li>
        ${row.icon ? html`<img class="recap-icon" src=${`assets/${row.icon}.png`} alt="" loading="lazy" />` : null}
        <div>
          <a href=${"#jump-" + row.target} title=${`Edit ${row.label}`}>${row.label}</a>
          <p>${row.text}</p>
          ${row.note ? html`<p class="recap-note">${row.note}</p>` : null}
        </div>
        ${row.collection ? collectionIcons(row.collection) : null}
        ${row.objectives ? html`<ol>${row.objectives.map(line => html`<li>${line}</li>`)}</ol>` : null}
        ${row.traps ? html`<ul class="recap-traps">${row.traps.map(trapEntry)}</ul>` : null}
      </li>`)}
  </ul>`;
}

function renderRecap(settings, tierWarnings) {
  const goals = goalRows(settings);
  const completion = completionRow(settings);
  const winGoals = goals.filter(row => row.wins);
  renderTemplate(html`
    ${goals.length > 1 ? html`<p>Meet all of these goals to win.</p>` : null}
    ${!goals.length && !tierWarnings.length ? html`<p>Set a target in <a href="#jump-goal">Goal</a> to see how to win.</p>` : null}
    ${recapList(goals)}
    ${tierWarnings.map(message => html`<p><a href="#jump-goal">${message}</a></p>`)}
    ${winGoals.length ? html`<p>Defeat the tier boss to earn a win.${winGoals.length > 1 ? " A win can count toward several goals." : ""}</p>` : null}
    ${completion ? html`<aside aria-label="Character completion">${recapList([completion])}</aside>` : null}
  `, document.getElementById("finish-goals"));
  renderTemplate(recapList(locationRows(settings, questAction)), document.getElementById("finish-locations"));
  renderTemplate(recapList(playRows(settings)), document.getElementById("finish-play"));
  const slot = document.getElementById("slot-name").value.trim() || "Bonker{number}";
  const description = document.getElementById("yaml-description").value.trim();
  document.querySelector("#finish-slot a").textContent = slot;
  const note = document.getElementById("finish-description");
  note.hidden = !description || description === document.getElementById("yaml-description").getAttribute("value");
  note.textContent = description;
}

function showCount(id, count) {
  const el = document.getElementById(id);
  el.closest(".slot-summary-row").hidden = !count;
  el.textContent = String(count);
}

function render() {
  const settings = currentSettings();
  const plan = planSlot(settings);
  const { summary, questParts, hasRanges } = plan;
  const { locations, items } = summary;
  const tierWarnings = summary.warnings.filter(message => Object.values(WIN_TIER_WARNINGS).includes(message));
  const warnings = summary.warnings.filter(message => !tierWarnings.includes(message));
  const lead = document.querySelector("#slot-summary-lead");
  const warning = document.querySelector("#slot-summary-warning");
  const fits = items.total === locations.total && warnings.length === 0;
  lead.textContent = fits
    ? `This slot adds ${noun(locations.total, "location")} and ${noun(items.total, "item")}.`
    : `This slot adds ${noun(locations.total, "location")}.`;
  if (hasRanges) {
    lead.textContent = fits
      ? "These totals use the most checks and fewest required items. Export rolls values within your ranges that fit the available space."
      : "No combination within these ranges fits.";
  }
  document.querySelector("#slot-locations-total").textContent = String(locations.total);
  renderEquation(document.querySelector("#slot-chests"), chestPieces(locations.chestEach, locations.characters));
  document.querySelector("#slot-shop").textContent = String(locations.shop);
  renderEquation(document.querySelector("#slot-quests"), questPieces(questParts));
  document.querySelector("#slot-items-total").textContent = String(items.total);
  showCount("slot-progression", items.progression);
  showCount("slot-useful", items.useful);
  showCount("slot-traps", items.traps);
  showCount("slot-rest", items.filler);
  renderRecap(settings, tierWarnings);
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
  "Cosmetics and extra rewards fill the remaining locations. The total adjusts to the space left in the pool.",
);

for (const type of ["click", "input", "change", "bonk-change", "bonk-change-group", "count-change", "range-change", "quest-change", "settings-applied"]) {
  document.addEventListener(type, schedule);
}

render();
schedule();
