const root = document.querySelector(".section-jump");
const toggle = root.querySelector(".section-jump-toggle");
const errors = root.querySelector(".section-jump-errors");
const errorsLong = errors.querySelector(".section-jump-errors-long");
const errorsMid = errors.querySelector(".section-jump-errors-mid");
const errorsShort = errors.querySelector(".section-jump-errors-short");
const badge = root.querySelector(".section-jump-badge");
const panel = root.querySelector(".section-jump-panel");
const list = root.querySelector(".section-jump-list");

const WARN_ICON =
  '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M7 1h2v2H7zm0 4h2v6H7zm0 7h2v2H7z"/></svg>';

let items = [];
let hashed = false;
let ticking = false;
let warningFrame = 0;
let summaryKey = "";
let jumpFrame = 0;

function slug(value) {
  return value
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-|-$/g, "");
}

function headerName(header) {
  return header.text || header.getAttribute("text");
}

function collect() {
  const next = [];
  for (const windowEl of document.querySelectorAll("main > bonk-window")) {
    const name = windowEl.getAttribute("heading");
    const id = "jump-" + slug(name);
    windowEl.id = id;
    next.push({ id, name, kind: "window" });
    for (const header of windowEl.querySelectorAll("text-header")) {
      if (header.closest("bonk-dropdown")) continue;
      const label = headerName(header);
      const headerId = id + "-" + slug(label);
      header.id = headerId;
      next.push({ id: headerId, name: label, kind: "header" });
    }
  }
  return next;
}

function fill() {
  list.replaceChildren();
  for (const item of items) {
    const row = document.createElement("li");
    const link = document.createElement("a");
    link.className =
      "section-jump-link" + (item.kind === "header" ? " is-header" : "");
    link.href = "#" + item.id;
    link.dataset.jump = item.id;
    const mark = document.createElement("span");
    mark.className = "section-jump-mark";
    mark.innerHTML = WARN_ICON;
    const label = document.createElement("span");
    label.className = "section-jump-label";
    label.textContent = item.name.toUpperCase();
    link.append(mark, label);
    link.addEventListener("click", (event) => {
      event.preventDefault();
      jump(item.id);
    });
    row.append(link);
    list.append(row);
  }
}

function mark(id) {
  for (const link of list.querySelectorAll(".section-jump-link")) {
    const on = link.dataset.jump === id;
    link.classList.toggle("is-here", on);
    if (on) link.setAttribute("aria-current", "location");
    else link.removeAttribute("aria-current");
  }
}

function previousHeader(note) {
  let el = note;
  while (el && el.tagName !== "BONK-WINDOW") {
    let prev = el.previousElementSibling;
    while (prev) {
      if (prev.tagName === "TEXT-HEADER") return prev;
      prev = prev.previousElementSibling;
    }
    el = el.parentElement;
  }
  return null;
}

function warningNotes() {
  return [...document.querySelectorAll(".starting-warning")].filter(
    (note) => note.textContent.trim() && !note.closest("[hidden]"),
  );
}

function paintErrors(count) {
  const noun = count === 1 ? "error" : "errors";
  const phrase = `${count} ${noun} found`;
  errorsLong.textContent = phrase;
  errorsMid.textContent = `${count} ${noun}`;
  errorsShort.textContent = String(count);
  badge.textContent = String(count);
  errors.setAttribute("aria-label", phrase);
  errors.hidden = count === 0;
  badge.hidden = count === 0;
}

function warningPlaces() {
  const windows = new Map();
  for (const note of warningNotes()) {
    const windowEl = note.closest("bonk-window");
    if (!windowEl?.id) continue;
    const block = note.closest(".starting-block");
    const header = block?.querySelector("text-header") || previousHeader(note);
    let place = windows.get(windowEl.id);
    if (!place) {
      place = {
        id: windowEl.id,
        name: windowEl.getAttribute("heading"),
        parts: new Map(),
      };
      windows.set(windowEl.id, place);
    }
    if (header?.id) place.parts.set(header.id, headerName(header));
  }
  return [...windows.values()];
}

function placeLink(id, name) {
  const link = document.createElement("a");
  link.href = "#" + id;
  link.textContent = name;
  link.addEventListener("click", (event) => {
    event.preventDefault();
    jump(id);
  });
  return link;
}

function setGenerateBlocked(blocked) {
  for (const id of ["download-yaml", "local-generate"]) {
    const button = document.querySelector(`#${id} button`);
    if (button && button.disabled !== blocked) button.disabled = blocked;
  }
}

function paintGenerateErrors(places, count) {
  const box = document.querySelector("#generate-errors");
  setGenerateBlocked(count > 0);
  if (!box) return;
  const key =
    count +
    "|" +
    places
      .map((place) => `${place.id}:${[...place.parts.keys()].join(",")}`)
      .join(";");
  if (key === summaryKey) return;
  summaryKey = key;
  box.replaceChildren();
  if (count === 0) {
    box.hidden = true;
    return;
  }
  const noun = count === 1 ? "error" : "errors";
  const lead = document.createElement("p");
  lead.textContent = `There ${count === 1 ? "is" : "are"} still ${count} ${noun} before you can generate a config file.`;
  const list = document.createElement("ul");
  for (const place of places) {
    const item = document.createElement("li");
    item.append(placeLink(place.id, place.name));
    const parts = [...place.parts];
    if (parts.length) {
      item.append(document.createTextNode(" - "));
      parts.forEach(([id, name], index) => {
        if (index) item.append(document.createTextNode(", "));
        item.append(placeLink(id, name));
      });
    }
    list.append(item);
  }
  box.append(lead, list);
  box.hidden = false;
}

function markWarnings() {
  const notes = warningNotes();
  const places = warningPlaces();
  const warned = new Set();
  for (const place of places) {
    warned.add(place.id);
    for (const id of place.parts.keys()) warned.add(id);
  }
  for (const link of list.querySelectorAll(".section-jump-link")) {
    const on = warned.has(link.dataset.jump);
    link.classList.toggle("is-warn", on);
    if (on) link.title = "This section still has a warning";
    else link.removeAttribute("title");
  }
  paintErrors(notes.filter(note => !note.hasAttribute("data-finish-only")).length);
  paintGenerateErrors(places, notes.length);
}

function revealFirstWarning() {
  const link = list.querySelector(".section-jump-link.is-warn");
  if (!link) return;
  const top = link.offsetTop - list.clientHeight / 2 + link.offsetHeight / 2;
  list.scrollTop = Math.max(0, top);
}

function scheduleWarnings() {
  cancelAnimationFrame(warningFrame);
  warningFrame = requestAnimationFrame(markWarnings);
}

function currentId() {
  const line = 96;
  let current = items[0]?.id;
  for (const item of items) {
    const el = document.getElementById(item.id);
    if (!el.closest("[hidden]") && el.getBoundingClientRect().top <= line) current = item.id;
  }
  return current;
}

function markFromScroll() {
  const id = currentId();
  if (id) mark(id);
}

function revealCurrent() {
  const link = list.querySelector(".is-here");
  if (!link) return;
  const top = link.offsetTop - list.clientHeight / 2 + link.offsetHeight / 2;
  list.scrollTop = Math.max(0, top);
}

function setOpen(open) {
  root.classList.toggle("is-open", open);
  toggle.setAttribute("aria-expanded", String(open));
  toggle.setAttribute("aria-label", open ? "Hide sections" : "Show sections");
  panel.hidden = !open;
  if (open) revealCurrent();
}

function covering() {
  const content = document.querySelector("main > bonk-window");
  return panel.getBoundingClientRect().right > content.getBoundingClientRect().left;
}

function stopJump() {
  cancelAnimationFrame(jumpFrame);
  jumpFrame = 0;
}

function jump(id) {
  const target = document.getElementById(id);
  history.replaceState(null, "", "#" + id);
  mark(id);
  if (covering()) setOpen(false);
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (reduced) {
    stopJump();
    target.scrollIntoView({ block: "start" });
    return;
  }
  const start = window.scrollY;
  const margin = parseFloat(getComputedStyle(target).scrollMarginTop) || 0;
  const end = Math.max(0, start + target.getBoundingClientRect().top - margin);
  const distance = Math.abs(end - start);
  if (distance < 2) return;
  const duration = Math.min(380, Math.max(160, distance * 0.2));
  const began = performance.now();
  stopJump();
  const step = (now) => {
    const t = Math.min(1, (now - began) / duration);
    const eased = 1 - (1 - t) ** 3;
    window.scrollTo(0, start + (end - start) * eased);
    if (t < 1) jumpFrame = requestAnimationFrame(step);
    else jumpFrame = 0;
  };
  jumpFrame = requestAnimationFrame(step);
}

function maybeHash() {
  if (hashed || !location.hash) return;
  const id = decodeURIComponent(location.hash.slice(1));
  if (!items.some((item) => item.id === id)) return;
  hashed = true;
  document.getElementById(id).scrollIntoView({ block: "start" });
  mark(id);
}

function build() {
  items = collect();
  fill();
  markFromScroll();
  markWarnings();
  maybeHash();
}

function watchLoadout() {
  const loadout = document.querySelector("starting-loadout");
  if (!loadout || loadout.querySelector("text-header")) return;
  const observer = new MutationObserver(() => {
    if (!loadout.querySelector("text-header")) return;
    observer.disconnect();
    build();
  });
  observer.observe(loadout, { childList: true, subtree: true });
}

toggle.addEventListener("click", () => {
  setOpen(panel.hidden);
});

errors.addEventListener("click", () => {
  if (panel.hidden) setOpen(true);
  revealFirstWarning();
});

document.addEventListener("pointerdown", (event) => {
  if (panel.hidden || root.contains(event.target) || !covering()) return;
  setOpen(false);
});

list.addEventListener(
  "wheel",
  (event) => {
    if (event.ctrlKey) return;
    const max = list.scrollHeight - list.clientHeight;
    if (max <= 0) return;
    let delta = event.deltaY;
    if (event.deltaMode === 1) delta *= 16;
    else if (event.deltaMode === 2) delta *= list.clientHeight;
    const next = list.scrollTop + delta;
    if (next > 0 && next < max) return;
    event.preventDefault();
    list.scrollTop = Math.min(max, Math.max(0, next));
  },
  { passive: false },
);

function cancelJumpForInput(event) {
  if (!jumpFrame) return;
  if (event.type === "keydown") {
    const scrolling =
      event.key === "ArrowUp" ||
      event.key === "ArrowDown" ||
      event.key === "PageUp" ||
      event.key === "PageDown" ||
      event.key === "Home" ||
      event.key === "End" ||
      event.key === " ";
    if (!scrolling) return;
  }
  stopJump();
}

document.addEventListener("wheel", cancelJumpForInput, { passive: true });
document.addEventListener("touchstart", cancelJumpForInput, { passive: true });

document.addEventListener("keydown", (event) => {
  cancelJumpForInput(event);
  if (event.key !== "Escape" || panel.hidden) return;
  setOpen(false);
  toggle.focus();
});

window.addEventListener(
  "scroll",
  () => {
    if (ticking) return;
    ticking = true;
    requestAnimationFrame(() => {
      ticking = false;
      markFromScroll();
    });
  },
  { passive: true }
);

const page = document.querySelector("main");
page.addEventListener("click", event => {
  const link = event.target.closest('a[href^="#jump-"]');
  if (!link || event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
  const target = document.getElementById(link.hash.slice(1));
  if (!target) return;
  event.preventDefault();
  target.tabIndex = -1;
  target.focus({ preventScroll: true });
  jump(target.id);
});

const warnings = new MutationObserver(scheduleWarnings);
warnings.observe(page, {
  subtree: true,
  childList: true,
  characterData: true,
  attributes: true,
  attributeFilter: ["class", "hidden"],
});

build();
watchLoadout();
window.addEventListener("load", build);