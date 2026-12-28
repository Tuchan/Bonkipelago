import { installHistory, trackEdits } from "./editor-history.js";
import { loadRanges, ranges } from "./random-ranges.js";
import { readRoster, restoreRoster } from "./template-state.js";

function trackControl(host, keys, restore = state => Object.assign(host, state)) {
  const read = () => Object.fromEntries(keys.map(key => [key, host[key]]));
  const record = trackEdits(read, restore);
  host.addController({ hostUpdated: record });
}

export function installGeneratorHistory() {
  installHistory();
  const fields = {
    "template-picker": ["_value", "_title", "_credit", "_description", "_forked", "_baseline"],
    "starting-loadout": ["_characters", "_count", "_items", "_itemCount", "_itemMode", "_rarityCounts"],
    "goal-character-picks": ["_picked"],
    "goal-character-counts": ["_counts"],
    "goal-tier-filter": ["selected"],
    "powerup-settings": ["_on"],
    "trap-settings, filler-settings": ["_on", "_counts", "_values", "_modes"],
    "chest-silver": ["_prices", "_formula", "_mode", "_count"],
    "forced-items": ["_rows", "_draft"],
    "text-box[option], #slot-name, #yaml-description": ["value"],
  };
  for (const [selector, keys] of Object.entries(fields)) {
    for (const host of document.querySelectorAll(selector)) trackControl(host, keys);
  }
  const pool = document.querySelector("character-pool");
  pool.addController({ hostUpdated: trackEdits(readRoster, restoreRoster) });
  for (const host of document.querySelectorAll("setting-enum")) {
    const values = host.getAttribute("values").split("|").map(value => value.trim());
    trackControl(host, ["_i"], state => host.setValue(values[state._i]));
  }
  for (const host of document.querySelectorAll("main run-start-count, main setting-slider")) {
    if (!host.closest("starting-loadout")) trackControl(host, ["value"]);
  }
  const recordRanges = trackEdits(() => ranges, value => {
    loadRanges(value);
    for (const host of document.querySelectorAll(
      "main run-start-count, setting-slider, goal-character-counts, forced-items, starting-loadout, trap-settings, filler-settings"
    )) host.requestUpdate();
  });
  document.addEventListener("range-change", recordRanges);
  document.addEventListener("settings-applied", recordRanges);
  document.querySelector("forced-items").addController({ hostUpdated: recordRanges });
}
