const modes = ["none", "items", "progress", "characters", "items_progress", "items_characters", "progress_characters", "all"];
const flags = [0, 1, 2, 4, 3, 5, 6, 7];
const toggles = ["items", "progress", "characters"].map((name) => document.getElementById("map-require-" + name));
function enabled(el) {
  return (el.hasUpdated ? el._i : Number(el.initialIndex ?? el.getAttribute("initial-index"))) === 1;
}
export function mapGateValue() {
  const bits = toggles.reduce((value, el, i) => value | (enabled(el) ? 1 << i : 0), 0);
  return modes[flags.indexOf(bits)];
}
export function setMapGate(mode) {
  const bits = flags[modes.indexOf(mode)] ?? 1;
  toggles.forEach((el, i) => el.setValue(bits & (1 << i) ? "on" : "off"));
  sync();
}
function sync() {
  document.getElementById("map-item-settings").hidden = !enabled(toggles[0]);
  document.getElementById("map-progress").hidden = !enabled(toggles[1]);
  document.getElementById("map-characters").hidden = !enabled(toggles[2]);
}
for (const toggle of toggles) toggle.addEventListener("bonk-change", sync);
sync();