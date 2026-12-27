import "./popup-accessibility.js";
const EDGE = 30;

const room = document.createElement("div");
room.id = "popup-scroll-room";
room.setAttribute("aria-hidden", "true");
document.body.append(room);

let height = 0;
let scheduled = false;

function popupBottom() {
  let bottom = 0;
  const scrollY = window.scrollY;
  for (const panel of document.querySelectorAll(".dropdown-panel:not([hidden])")) {
    if (getComputedStyle(panel).position === "fixed") continue;
    const rect = panel.getBoundingClientRect();
    if (rect.width === 0 && rect.height === 0) continue;
    bottom = Math.max(bottom, rect.bottom + scrollY);
  }
  return bottom;
}

function fitPopupScroll() {
  const bottom = popupBottom();
  const natural = document.documentElement.scrollHeight - height;
  const next = bottom > 0 ? Math.max(0, Math.ceil(bottom + EDGE - natural)) : 0;
  if (next === height) return;
  height = next;
  room.style.height = next ? `${next}px` : "0px";
  schedulePopupScroll();
}

function schedulePopupScroll() {
  if (scheduled) return;
  scheduled = true;
  requestAnimationFrame(() => {
    scheduled = false;
    fitPopupScroll();
  });
}

const sizes = new ResizeObserver(schedulePopupScroll);

function watchPanels() {
  for (const panel of document.querySelectorAll(".dropdown-panel")) {
    if (panel.dataset.scrollWatch) continue;
    panel.dataset.scrollWatch = "1";
    sizes.observe(panel);
  }
}

const observer = new MutationObserver(() => {
  watchPanels();
  schedulePopupScroll();
});
observer.observe(document.body, {
  subtree: true,
  childList: true,
  attributes: true,
  attributeFilter: ["hidden", "class"],
});
watchPanels();
window.addEventListener("resize", schedulePopupScroll);

export function showModal(dialog) {
  const preventBackgroundScroll = event => {
    if (event.touches?.length > 1) return;
    for (const node of event.composedPath()) {
      if (node instanceof Element && node.scrollHeight > node.clientHeight &&
          ["auto", "scroll"].includes(getComputedStyle(node).overflowY)) return;
      if (node === dialog) break;
    }
    event.preventDefault();
  };
  dialog.showModal();
  document.addEventListener("wheel", preventBackgroundScroll, { passive: false });
  document.addEventListener("touchmove", preventBackgroundScroll, { passive: false });
  dialog.addEventListener("close", () => {
    document.removeEventListener("wheel", preventBackgroundScroll);
    document.removeEventListener("touchmove", preventBackgroundScroll);
  }, { once: true });
}

function placeOnScreen(panel, anchor) {
  const edge = 8;
  const trigger = anchor.querySelector("button, .dropdown-trigger") || anchor;
  panel.style.transform = "";
  panel._viewShift = 0;
  panel.style.maxHeight = "none";
  panel.style.overflow = "";
  panel.style.top = `${edge}px`;
  const height = panel.offsetHeight;
  const room = window.innerHeight - edge * 2;
  const rect = trigger.getBoundingClientRect();
  let top = rect.bottom + 6;
  const shown = Math.min(height, room);
  if (top + shown > window.innerHeight - edge) {
    top = Math.max(edge, window.innerHeight - edge - shown);
  }
  if (top < edge) top = edge;
  panel.style.top = `${top}px`;
  const space = window.innerHeight - edge - top;
  if (height > space) {
    panel.style.maxHeight = `${space}px`;
    panel.style.overflow = "auto";
  }
}

function liftPanel(panel) {
  if (!panel) return;
  const applied = panel._viewShift || 0;
  if (panel.hidden || getComputedStyle(panel).position === "fixed") {
    panel._viewShift = 0;
    panel.style.transform = "";
    return;
  }
  const rect = panel.getBoundingClientRect();
  if (rect.width === 0 && rect.height === 0) return;
  const edge = 8;
  const overflow = rect.bottom + applied - (window.innerHeight - edge);
  const maxShift = Math.max(0, rect.top + applied - edge);
  const shift = Math.max(0, Math.min(overflow, maxShift));
  if (shift === applied) return;
  panel._viewShift = shift;
  panel.style.transform = shift ? `translateY(${-shift}px)` : "";
  schedulePopupScroll();
}

export { schedulePopupScroll, liftPanel, placeOnScreen };