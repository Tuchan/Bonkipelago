import {
  getClickVolume,
  getClickVolumeState,
  playSound,
  setClickVolume,
  toggleClickMute,
} from "./sounds.js";

export { playSound } from "./sounds.js";

const filterColors = new Map();

function setupButtonMultiplyFilters(root = document) {
  const ns = "http://www.w3.org/2000/svg";
  let host = document.getElementById("btn-multiply-filters");
  if (!host) {
    host = document.createElementNS(ns, "svg");
    host.id = "btn-multiply-filters";
    host.setAttribute("aria-hidden", "true");
    host.style.cssText = "position:absolute;width:0;height:0";
    document.body.insertBefore(host, document.body.firstChild);
  }

  const unique = filterColors;
  const assignments = [];
  const fallbackId = "btnmul-74-186-122";

  root.querySelectorAll(
    "button:not(.chest-price-help):not(.bonk-arrow-btn):not(.click-volume-mute):not(.section-jump-toggle):not(.section-jump-errors)"
  ).forEach((btn) => {
    let raw = getComputedStyle(btn).getPropertyValue("--button-color").trim();
    if (!raw) {
      raw = getComputedStyle(document.documentElement)
        .getPropertyValue("--button-color")
        .trim();
    }
    if (!raw) raw = "74, 186, 122";
    const parts = raw.split(",").map((s) => parseInt(s.trim(), 10));
    let norm = "74,186,122";
    let id = fallbackId;
    if (
      parts.length === 3 &&
      parts.every((n) => Number.isFinite(n) && n >= 0 && n <= 255)
    ) {
      norm = parts.join(",");
      id = "btnmul-" + norm.replace(/,/g, "-");
    }
    unique.set(norm, id);
    if (btn.getAttribute("data-btn-mul") !== id) assignments.push([btn, id]);
  });

  for (const [btn, id] of assignments) btn.setAttribute("data-btn-mul", id);

  for (const [norm, id] of unique) {
    if (document.getElementById(id)) continue;
    const filter = document.createElementNS(ns, "filter");
    filter.setAttribute("id", id);
    filter.setAttribute("x", "0%");
    filter.setAttribute("y", "0%");
    filter.setAttribute("width", "100%");
    filter.setAttribute("height", "100%");
    filter.setAttribute("color-interpolation-filters", "sRGB");

    const flood = document.createElementNS(ns, "feFlood");
    flood.setAttribute("flood-color", "rgb(" + norm + ")");
    flood.setAttribute("flood-opacity", "1");
    flood.setAttribute("result", "c");

    const blend = document.createElementNS(ns, "feBlend");
    blend.setAttribute("in", "SourceGraphic");
    blend.setAttribute("in2", "c");
    blend.setAttribute("mode", "multiply");
    blend.setAttribute("result", "b");

    const comp = document.createElementNS(ns, "feComposite");
    comp.setAttribute("in", "b");
    comp.setAttribute("in2", "SourceGraphic");
    comp.setAttribute("operator", "in");

    filter.appendChild(flood);
    filter.appendChild(blend);
    filter.appendChild(comp);
    host.appendChild(filter);
  }

  const rules = [];
  for (const [, id] of unique) {
    rules.push(
      'button[data-btn-mul="' +
        id +
        '"]::before{filter:url(#' +
        id +
        ")!important;}"
    );
  }
  let st = document.getElementById("btn-multiply-filter-styles");
  if (!st) {
    st = document.createElement("style");
    st.id = "btn-multiply-filter-styles";
    document.head.appendChild(st);
  }
  const css = rules.join("\n");
  if (st.textContent !== css) st.textContent = css;
}

const pendingButtonRoots = new Set();
let buttonFrame = 0;
export function refreshButtons(root = document) {
  pendingButtonRoots.add(root);
  if (buttonFrame) return;
  buttonFrame = requestAnimationFrame(() => {
    buttonFrame = 0;
    const roots = [...pendingButtonRoots];
    pendingButtonRoots.clear();
    for (const root of roots) {
      if (root !== document && (!root.isConnected || roots.some(other => other !== root && other.contains(root)))) continue;
      setupButtonMultiplyFilters(root);
    }
  });
}
refreshButtons();
window.addEventListener("load", () => refreshButtons());

function setupClickVolume() {
  const root = document.querySelector(".click-volume");
  if (!root) return;
  const mute = root.querySelector(".click-volume-mute");
  const slider = root.querySelector(".click-volume-slider");
  let previewAt = 0;

  const paint = () => {
    const { level, muted } = getClickVolumeState();
    const shown = muted || level <= 0 ? 0 : Math.round(level * 100);
    slider.value = String(shown);
    slider.style.setProperty("--fill", shown + "%");
    slider.setAttribute("aria-valuenow", String(shown));
    slider.setAttribute("aria-valuetext", shown === 0 ? "Muted" : shown + " percent");
    const isMuted = getClickVolume() <= 0;
    root.classList.toggle("is-muted", isMuted);
    mute.setAttribute("aria-pressed", String(isMuted));
    mute.setAttribute("aria-label", isMuted ? "Unmute" : "Mute");
  };

  const preview = () => {
    if (getClickVolume() <= 0) return;
    const now = performance.now();
    if (now - previewAt < 120) return;
    previewAt = now;
    playSound("assets/Select.ogg");
  };

  slider.addEventListener("input", () => {
    setClickVolume(Number(slider.value) / 100);
    paint();
    preview();
  });

  mute.addEventListener("click", () => {
    toggleClickMute();
    paint();
    preview();
  });

  paint();
}

setupClickVolume();

document.addEventListener("pointerdown", (e) => {
  if (e.button !== 0) return;
  if (e.target.closest(".click-volume")) return;
  playSound("assets/Select.ogg");
  const btn = e.target.closest("button");
  if (btn && !btn.classList.contains("bonk-arrow-btn")) {
    if (btn.classList.contains("btn-error")) {
      playSound("assets/Error.ogg", 0.35);
    } else {
      playSound("assets/Enter5.ogg");
    }
  }
});