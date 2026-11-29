function toggle() {
  return document.querySelector("#run-start-items");
}

function block() {
  return document.querySelector("#run-start-item-settings");
}

function selectedIndex(el) {
  if (el.hasUpdated) return el._i;
  const initial = Number(el.getAttribute("initial-index"));
  return Number.isFinite(initial) ? initial : 0;
}

export function runStartItemsEnabled() {
  const el = toggle();
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  return values[selectedIndex(el)] === "true";
}

function sync() {
  const on = runStartItemsEnabled();
  const settings = block();
  settings.classList.toggle("is-off", !on);
  settings.inert = !on;
}

toggle().addEventListener("bonk-change", sync);
sync();