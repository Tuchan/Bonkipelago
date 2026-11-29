function toggle() {
  return document.querySelector("#death-link-enabled");
}

function block() {
  return document.querySelector(".death-link-settings");
}

function slider() {
  return document.querySelector('setting-slider[option="death_link_deaths"]');
}

function selectedIndex(el) {
  if (el.hasUpdated) return el._i;
  const initial = Number(el.getAttribute("initial-index"));
  return Number.isFinite(initial) ? initial : 0;
}

export function deathLinkEnabled() {
  const el = toggle();
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  return values[selectedIndex(el)] === "true";
}

export function deathLinkDeaths() {
  if (!deathLinkEnabled()) return 0;
  return Math.max(1, Math.round(Number(slider()._sliderValue)));
}

function sync() {
  const on = deathLinkEnabled();
  const settings = block();
  settings.classList.toggle("is-off", !on);
  settings.inert = !on;
}

toggle().addEventListener("bonk-change", sync);
sync();