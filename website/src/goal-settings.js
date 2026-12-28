import { html, render } from "lit";
import { buttonText } from "./button-text.js";
import { bounds } from "./random-ranges.js";
import { stageCountKey, stageLimitWarning } from "./goal-options.js";
import { tiers } from "./tiers.js";
import "./components/goal-tier-filter.js";

const stageFilter = document.getElementById("goal-stage-tier");
const tierList = document.getElementById("goal-tier-list");
render(html`
  <div role="tablist" aria-label="Character win tiers">
    ${tiers.map((tier, i) => html`
      <button type="button" role="tab" id="goal-tab-${i}" aria-controls="goal-grid-${i}"
        @click=${() => selectTier(i)} @keydown=${event => navigateTier(event, i)}>
        ${buttonText(tier)}
      </button>
    `)}
  </div>
  ${tiers.map((tier, i) => html`
    <goal-character-counts role="tabpanel" data-tier=${tier} id="goal-grid-${i}"
      aria-labelledby="goal-tab-${i}" hidden></goal-character-counts>
  `)}
`, tierList);

const tabs = [...tierList.querySelectorAll('[role="tab"]')];
export const tierGrids = [...tierList.querySelectorAll("goal-character-counts")];

function selectTier(index) {
  tabs.forEach((tab, i) => {
    const active = i === index;
    tab.tabIndex = active ? 0 : -1;
    tab.setAttribute("aria-selected", String(active));
    tierGrids[i].hidden = !active;
  });
  tierGrids[index].requestUpdate();
}

function navigateTier(event, index) {
  const keys = { Home: 0, End: tabs.length - 1, ArrowLeft: index - 1, ArrowRight: index + 1 };
  if (!Object.hasOwn(keys, event.key)) return;
  event.preventDefault();
  const next = (keys[event.key] + tabs.length) % tabs.length;
  selectTier(next);
  tabs[next].focus();
}

selectTier(0);

function syncTierWins() {
  const mode = selected(document.getElementById("goal-tier-mode"));
  show("goal-tier-choices", mode !== "off");
  if (mode === "off") return false;
  const active = tierGrids.some(anyCharacterCount);
  show("goal-tier-empty", !active);
  return active;
}

function selected(el) {
  if (!el) return "";
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  const index = el.hasUpdated ? el._i : Number(el.getAttribute("initial-index"));
  const i = Number.isFinite(index) ? index : 0;
  return values[i] ?? values[0] ?? "";
}

function show(id, on) {
  const el = document.getElementById(id);
  if (el) el.hidden = !on;
}

function positive(option) {
  const counter = document.querySelector(`run-start-count[option="${option}"]`);
  return bounds(option, counter.value, counter.min, counter.max)[0] > 0;
}

function anyCharacterCount(host) {
  return Object.entries(host.selection()).some(([name, count]) =>
    bounds(`${host.rangeKey}.${name}`, count, 0, 999)[0] > 0);
}

function hasGoal() {
  const characters = selected(document.querySelector("#goal-characters"));
  if (characters !== "off") return true;

  const track = selected(document.querySelector("#goal-track"));
  if (track !== "off") return true;

  const stage = selected(document.querySelector("#goal-stage-mode"));
  if ((stage === "overall" || stage === "total") && positive("goal_stage_wins")) return true;
  if (stage === "per_tier" && stageFilter.selected.some(tier => positive(stageCountKey(tier)))) return true;

  for (const kind of ["win", "level"]) {
    const mode = selected(document.getElementById(`goal-${kind}-mode`));
    if (mode === "random_group" || mode === "any_characters") return true;
    if (mode === "each_character" && positive(`goal_character_${kind}s`)) return true;
    if (mode === "per_character" && anyCharacterCount(document.getElementById(`goal-${kind}-characters`))) return true;
  }
  return false;
}

export function syncCompletion() {
  const mode = selected(document.querySelector("#character-completion"));
  show("completion-quests", mode === "quests" || mode === "both");
  show("completion-chests", mode === "chests" || mode === "both");
  show("completion-details", mode !== "off");
  show("completion-release", mode !== "off");
  const targets = mode === "both" ? "Meet both targets separately. Each rounds up." : "The target rounds up.";
  document.getElementById("completion-details").textContent =
    `${targets} A character needs at least one check of each selected type.`;
}

export function syncGoal() {
  const track = selected(document.querySelector("#goal-track"));
  show("goal-checks", track === "separate");
  show("goal-items", track === "separate");
  show("goal-progress", track === "progress");

  const stage = selected(document.querySelector("#goal-stage-mode"));
  show("goal-stage-overall", stage === "overall" || stage === "total");
  const total = stage === "total";
  const unique = selected(document.getElementById("goal-stage-unique")) === "true";
  const selectedTiers = stageFilter.selected;
  const stageLabel = selectedTiers.length === tiers.length ? "any tier"
    : selectedTiers.length === 1 ? selectedTiers[0] : "selected tiers";
  show("goal-stage-tier", stage !== "off");
  for (const tier of tiers) {
    const counter = document.querySelector(`run-start-count[option="${stageCountKey(tier)}"]`);
    counter.hidden = !selectedTiers.includes(tier);
  }
  show("goal-stage-unique", stage !== "off");
  show("goal-stage-example", stage !== "off");
  document.getElementById("goal-stage-example").textContent = !unique
    ? "Repeat wins with the same character count."
    : total
      ? "After a character wins, switch characters to add another win."
      : "Each character can count once on each selected tier.";
  document.getElementById("goal-stage-prefix").textContent = total
    ? (unique ? "Different winners on " : "Wins on ") + stageLabel : (unique ? "Different winners on each selected tier" : "Wins on each selected tier");
  const warning = stageLimitWarning(stage, unique, tierGrids[0].roster.length, key => {
    const input = document.querySelector(`run-start-count[option="${key}"]`);
    return bounds(key, input.value, 0, 999)[1];
  }, selectedTiers);
  document.getElementById("goal-stage-warning").textContent = warning;
  show("goal-stage-warning", !!warning);
  show("goal-stage-tiers", stage === "per_tier" && selectedTiers.length > 0);

  for (const kind of ["win", "level"]) {
    const mode = selected(document.getElementById(`goal-${kind}-mode`));
    if (kind === "win") show("goal-win-tier", mode !== "off");
    show(`goal-${kind}-group`, mode === "random_group" || mode === "any_characters");
    show(`goal-${kind}-random`, mode === "random_group");
    show(`goal-${kind}-any`, mode === "any_characters");
    show(`goal-${kind}-global`, mode === "each_character");
    show(`goal-${kind}-characters`, mode === "per_character");
  }

  const characters = selected(document.querySelector("#goal-characters"));
  show("goal-character-percent", characters === "percent");
  show("goal-character-amount", characters === "amount");
  show("goal-character-picks", characters === "specific");

  document.getElementById("goal-missing").hidden = syncTierWins() || hasGoal();
}

for (const id of ["goal-characters", "goal-track", "goal-stage-mode", "goal-stage-tier", "goal-stage-unique", "goal-win-mode", "goal-tier-mode", "goal-level-mode"]) {
  document.getElementById(id).addEventListener("bonk-change", syncGoal);
}

document.getElementById("character-completion").addEventListener("bonk-change", syncCompletion);
syncCompletion();

const goalWindow = document.getElementById("goal-characters").closest("bonk-window");
goalWindow.addEventListener("range-change", syncGoal);
goalWindow.addEventListener("count-change", syncGoal);
goalWindow.addEventListener("focusout", syncGoal);
syncGoal();
document.addEventListener("settings-applied", syncGoal);
