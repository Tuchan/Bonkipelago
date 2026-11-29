function fogEnum() {
  return document.querySelector("#fogged-map");
}

function selectedIndex(el) {
  if (el.hasUpdated) return el._i;
  const initial = Number(el.getAttribute("initial-index"));
  return Number.isFinite(initial) ? initial : 0;
}

function mode() {
  const el = fogEnum();
  const values = (el.getAttribute("values") || "")
    .split("|")
    .map((value) => value.trim())
    .filter(Boolean);
  return values[selectedIndex(el)] ?? "unlock";
}

function sync() {
  const picked = mode();
  document.querySelector(".fog-settings").classList.toggle("is-off", picked === "off");
  const steps = document.querySelector("#fog-steps");
  const unused = picked !== "progressive";
  steps.classList.toggle("is-off", picked === "unlock");
  steps.inert = unused;
}

fogEnum().addEventListener("bonk-change", sync);
sync();