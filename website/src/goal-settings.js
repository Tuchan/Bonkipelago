import gameData from "../../shared/game_data.json";

const amount = document.querySelector('setting-slider[option="goal_character_amount"]');
amount.max = gameData.characters.length;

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
  return Number(document.querySelector(`run-start-count[option="${option}"]`).value) > 0;
}

function anyCharacterCount(id) {
  return Object.values(document.getElementById(id).selection()).some((count) => count > 0);
}

const TIER_COUNTS = [
  "goal_forest_tier_1",
  "goal_forest_tier_2",
  "goal_forest_tier_3",
  "goal_desert_tier_1",
  "goal_desert_tier_2",
  "goal_desert_tier_3",
  "goal_graveyard_wins",
];

function hasGoal() {
  const characters = selected(document.querySelector("#goal-characters"));
  if (characters !== "off") return true;

  const track = selected(document.querySelector("#goal-track"));
  if (track !== "off") return true;

  const stage = selected(document.querySelector("#goal-stage-mode"));
  if (stage === "overall" && positive("goal_stage_wins")) return true;
  if (stage === "per_tier" && TIER_COUNTS.some(positive)) return true;

  const wins = selected(document.querySelector("#goal-win-mode"));
  if (wins === "every_character" && positive("goal_character_wins")) return true;
  if (wins === "per_character" && anyCharacterCount("goal-win-characters")) return true;

  const levels = selected(document.querySelector("#goal-level-mode"));
  if (levels === "every_character" && positive("goal_character_levels")) return true;
  if (levels === "per_character" && anyCharacterCount("goal-level-characters")) return true;

  return false;
}

export function syncGoal() {
  const track = selected(document.querySelector("#goal-track"));
  show("goal-checks", track === "separate");
  show("goal-items", track === "separate");
  show("goal-progress", track === "progress");

  const stage = selected(document.querySelector("#goal-stage-mode"));
  show("goal-stage-overall", stage === "overall");
  show("goal-stage-tiers", stage === "per_tier");

  const wins = selected(document.querySelector("#goal-win-mode"));
  show("goal-win-global", wins === "every_character");
  show("goal-win-characters", wins === "per_character");

  const levels = selected(document.querySelector("#goal-level-mode"));
  show("goal-level-global", levels === "every_character");
  show("goal-level-characters", levels === "per_character");

  const characters = selected(document.querySelector("#goal-characters"));
  show("goal-character-percent", characters === "percent");
  show("goal-character-amount", characters === "amount");
  show("goal-character-picks", characters === "specific");

  document.getElementById("goal-missing").hidden = hasGoal();
}

for (const id of ["goal-characters", "goal-track", "goal-stage-mode", "goal-win-mode", "goal-level-mode"]) {
  document.getElementById(id).addEventListener("bonk-change", syncGoal);
}

const goalWindow = document.getElementById("goal-characters").closest("bonk-window");
goalWindow.addEventListener("count-change", syncGoal);
goalWindow.addEventListener("focusout", syncGoal);
syncGoal();