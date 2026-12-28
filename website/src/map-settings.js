const items = document.getElementById("map-require-items");
const progress = document.getElementById("map-require-progress");
const characters = document.getElementById("map-require-characters");
const toggles = [items, progress, characters];
const gates = new Map([
  ["none", []],
  ["items", [items]],
  ["progress", [progress]],
  ["characters", [characters]],
  ["items_progress", [items, progress]],
  ["items_characters", [items, characters]],
  ["progress_characters", [progress, characters]],
  ["all", toggles],
]);

function enabled(el) {
  return (el.hasUpdated ? el._i : Number(el.initialIndex ?? el.getAttribute("initial-index"))) === 1;
}

export function mapGateValue() {
  const active = toggles.filter(enabled);
  for (const [mode, required] of gates) {
    if (required.length === active.length && required.every(el => active.includes(el))) return mode;
  }
}

export function setMapGate(mode) {
  const required = gates.get(mode) ?? gates.get("items");
  for (const toggle of toggles) toggle.setValue(required.includes(toggle) ? "on" : "off");
  sync();
}

function sync() {
  document.getElementById("map-item-settings").hidden = !enabled(items);
  document.getElementById("map-progress").hidden = !enabled(progress);
  document.getElementById("map-characters").hidden = !enabled(characters);
}

for (const toggle of toggles) toggle.addEventListener("bonk-change", sync);
sync();