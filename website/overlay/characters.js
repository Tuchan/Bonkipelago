import { connect, loadConfig } from "./tracker.js";

function label(id) {
  return data.names.characters[id];
}

const grid = document.querySelector(".roster");
const status = document.querySelector(".status");
const APPEARANCE_KEY = "bonkipelago.overlay.appearance";
const LAYOUTS = ["grid", "row", "column"];

function appearanceKey() {
  const layout = new URLSearchParams(location.search).get("layout");
  return LAYOUTS.includes(layout) ? `${APPEARANCE_KEY}.${layout}` : APPEARANCE_KEY;
}

function loadAppearance() {
  const layout = new URLSearchParams(location.search).get("layout");
  const appearance = {
    layout: LAYOUTS.includes(layout) ? layout : "grid",
    names: true,
    shadow: false,
    width: 0,
    height: 0,
  };
  try {
    const saved = JSON.parse(localStorage.getItem(appearanceKey()) || "");
    if (LAYOUTS.includes(saved.layout)) appearance.layout = saved.layout;
    if (typeof saved.names === "boolean") appearance.names = saved.names;
    if (typeof saved.shadow === "boolean") appearance.shadow = saved.shadow;
    if (typeof saved.width === "number" && saved.width >= 96) appearance.width = saved.width;
    if (typeof saved.height === "number" && saved.height >= 72) appearance.height = saved.height;
  } catch {}
  return appearance;
}

function saveAppearance(appearance) {
  localStorage.setItem(appearanceKey(), JSON.stringify(appearance));
}

const appearance = loadAppearance();
const settings = document.querySelector(".settings");
const panel = document.querySelector(".settings-panel");

function applyAppearance() {
  document.body.classList.remove("layout-grid", "layout-row", "layout-column");
  document.body.classList.add(`layout-${appearance.layout}`);
  document.body.classList.toggle("show-names", appearance.names);
  document.body.classList.toggle("show-shadow", appearance.shadow);
  const sized = appearance.width >= 96 && appearance.height >= 72;
  grid.classList.toggle("is-sized", sized);
  grid.style.width = sized ? `${appearance.width}px` : "";
  grid.style.height = sized ? `${appearance.height}px` : "";
  for (const button of document.querySelectorAll("[data-layout]")) {
    button.classList.toggle("is-selected", button.dataset.layout === appearance.layout);
  }
  document.querySelector(".settings-names").classList.toggle("is-selected", appearance.names);
  document.querySelector(".settings-shadow").classList.toggle("is-selected", appearance.shadow);
}

applyAppearance();

document.querySelector(".settings-open").addEventListener("click", () => {
  panel.hidden = !panel.hidden;
  settings.classList.toggle("is-open", !panel.hidden);
});

document.querySelector(".settings-layouts").addEventListener("click", (event) => {
  const layout = event.target.closest("[data-layout]")?.dataset.layout;
  if (!LAYOUTS.includes(layout)) return;
  appearance.layout = layout;
  saveAppearance(appearance);
  applyAppearance();
});

document.querySelector(".settings-names").addEventListener("click", () => {
  appearance.names = !appearance.names;
  saveAppearance(appearance);
  applyAppearance();
});

document.querySelector(".settings-shadow").addEventListener("click", () => {
  appearance.shadow = !appearance.shadow;
  saveAppearance(appearance);
  applyAppearance();
});

document.querySelector(".settings-reset").addEventListener("click", () => {
  appearance.width = 0;
  appearance.height = 0;
  saveAppearance(appearance);
  applyAppearance();
});

const resize = document.querySelector(".resize");
resize.addEventListener("pointerdown", (event) => {
  event.preventDefault();
  const origin = grid.getBoundingClientRect();
  const pointerId = event.pointerId;
  let done = false;

  function move(moveEvent) {
    if (moveEvent.pointerId !== pointerId) return;
    if (moveEvent.buttons === 0) {
      finish();
      return;
    }
    appearance.width = Math.max(96, Math.round(moveEvent.clientX - origin.left));
    appearance.height = Math.max(72, Math.round(moveEvent.clientY - origin.top));
    applyAppearance();
  }

  function left(leaveEvent) {
    if (leaveEvent.relatedTarget) return;
    finish();
  }

  function finish() {
    if (done) return;
    done = true;
    window.removeEventListener("pointermove", move);
    window.removeEventListener("pointerup", finish);
    window.removeEventListener("pointercancel", finish);
    window.removeEventListener("blur", finish);
    document.removeEventListener("pointerout", left, true);
    document.removeEventListener("mouseout", left, true);
    document.documentElement.removeEventListener("pointerleave", finish);
    document.documentElement.removeEventListener("mouseleave", finish);
    saveAppearance(appearance);
  }

  window.addEventListener("pointermove", move);
  window.addEventListener("pointerup", finish);
  window.addEventListener("pointercancel", finish);
  window.addEventListener("blur", finish);
  document.addEventListener("pointerout", left, true);
  document.addEventListener("mouseout", left, true);
  document.documentElement.addEventListener("pointerleave", finish);
  document.documentElement.addEventListener("mouseleave", finish);
});

function paint(unlocked) {
  for (const figure of grid.querySelectorAll(".character")) {
    figure.classList.toggle("is-locked", !unlocked.has(figure.dataset.id));
  }
}

const response = await fetch(new URL("game_data.json", import.meta.url));
const data = await response.json();

for (const id of data.characters) {
  const figure = document.createElement("figure");
  figure.className = "character is-locked";
  figure.dataset.id = id;
  const img = document.createElement("img");
  img.src = new URL(`assets/characters/${id}.png`, import.meta.url).href;
  img.alt = label(id);
  const caption = document.createElement("figcaption");
  caption.textContent = label(id);
  figure.append(img, caption);
  grid.append(figure);
}

let stop = () => {};
let applied = "";

function apply(config) {
  const key = JSON.stringify([config.host, config.port, config.slot, config.password]);
  if (key === applied) return;
  applied = key;
  stop();
  if (!(config.slot || "").trim()) {
    status.textContent = "Not connected";
    return;
  }
  stop = connect(config, {
    onStatus(text) {
      status.textContent = text === "Connected" ? "" : text;
    },
    onCharacters: paint,
  });
}

function onLocalServer() {
  const host = location.hostname;
  return host === "localhost" || host === "127.0.0.1" || host === "::1";
}

async function pullLocal() {
  try {
    const response = await fetch("/connection", { cache: "no-store" });
    if (!response.ok) {
      if (!applied) status.textContent = "Not connected";
      return;
    }
    const data = await response.json();
    apply({
      host: data.host || "localhost",
      port: String(data.port ?? "38281"),
      slot: data.slot || "",
      password: data.password || "",
    });
  } catch {
    if (!applied) status.textContent = "Not connected";
  }
}

if (new URLSearchParams(location.search).get("slot")) {
  apply(loadConfig());
} else if (onLocalServer()) {
  await pullLocal();
  setInterval(pullLocal, 2000);
} else {
  apply(loadConfig());
}