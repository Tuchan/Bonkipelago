import helpIcon from "./icons/help.svg";

const SHOW_DELAY = 300;
const ANIM_MS = 180;

let root = null;
let showTimer = 0;
let hideTimer = 0;
let currentEl = null;
let x = 0;
let y = 0;
let shown = false;

function canHover() {
  return window.matchMedia("(hover: hover) and (pointer: fine)").matches;
}

function ensure() {
  if (root) return root;
  root = document.createElement("div");
  root.className = "bonk-tooltip";
  root.setAttribute("role", "tooltip");
  if (typeof root.showPopover === "function") root.setAttribute("popover", "manual");
  document.body.appendChild(root);
  return root;
}

function reveal(node) {
  // Help must also paint above mobile sheets in the browser's top layer.
  if (typeof node.showPopover === "function" && !node.matches(":popover-open")) node.showPopover();
}

function conceal(node) {
  if (typeof node.hidePopover === "function" && node.matches(":popover-open")) node.hidePopover();
}

function place() {
  const node = ensure();
  const half = node.offsetWidth / 2;
  const margin = 12;
  const clamped = Math.min(
    window.innerWidth - margin - half,
    Math.max(margin + half, x),
  );
  node.style.left = `${clamped + window.scrollX}px`;
  node.style.top = `${y + window.scrollY}px`;
}

function hideNow() {
  clearTimeout(hideTimer);
  if (!root) return;
  root.classList.remove("is-in", "is-out", "is-below");
  root.textContent = "";
  conceal(root);
  shown = false;
}

function startHide() {
  currentEl = null;
  clearTimeout(showTimer);
  if (!shown || !root) return;
  root.classList.remove("is-in");
  root.classList.add("is-out");
  clearTimeout(hideTimer);
  hideTimer = window.setTimeout(() => {
    if (!root) return;
    root.classList.remove("is-out", "is-below");
    root.textContent = "";
    conceal(root);
    shown = false;
  }, ANIM_MS);
}

function show(el, text, clientX, clientY, below) {
  currentEl = el;
  x = clientX;
  y = clientY;
  clearTimeout(showTimer);
  clearTimeout(hideTimer);
  const node = ensure();
  reveal(node);
  node.textContent = text;
  node.classList.remove("is-out");
  node.classList.toggle("is-below", Boolean(below));
  place();
  node.classList.add("is-in");
  shown = true;
}

function showPinned(el, text) {
  const node = ensure();
  reveal(node);
  node.classList.remove("is-in", "is-out", "is-below");
  node.textContent = text;
  const rect = el.getBoundingClientRect();
  const gap = 10;
  const below = rect.top < node.offsetHeight + gap + 8;
  show(
    el,
    text,
    rect.left + rect.width / 2,
    below ? rect.bottom + gap : rect.top - gap,
    below,
  );
}

document.addEventListener("click", (event) => {
  if (canHover() || !shown || !currentEl) return;
  if (currentEl.contains(event.target)) return;
  startHide();
});

export function attachTooltip(el, getText) {
  if (getText()) {
    el.classList.add("has-hint");
    // The badge only advertises help; the existing label remains the hit area.
    if (!el.classList.contains("chest-price-help")) {
      const badge = document.createElement("img");
      badge.className = "hint-badge";
      badge.src = helpIcon;
      badge.alt = "";
      badge.setAttribute("aria-hidden", "true");
      el.appendChild(badge);
    }
    if (!el.matches("button, a[href], input, [tabindex]")) el.tabIndex = 0;
  }

  let pointerFocus = false;
  el.addEventListener("pointerdown", () => { pointerFocus = true; });
  el.addEventListener("pointercancel", () => { pointerFocus = false; });
  el.addEventListener("focusin", () => {
    // Touch focuses before click; only the click should toggle pointer-triggered help.
    if (pointerFocus) return;
    const text = getText();
    if (text) showPinned(el, text);
  });
  el.addEventListener("focusout", () => {
    if (currentEl === el) startHide();
  });
  el.addEventListener("keydown", (event) => {
    pointerFocus = false;
    if (event.key === "Escape" && currentEl === el) startHide();
  });

  el.addEventListener("pointerenter", (event) => {
    if (!canHover()) return;
    const text = getText();
    if (!text) return;
    currentEl = el;
    x = event.clientX;
    y = event.clientY;
    clearTimeout(showTimer);
    clearTimeout(hideTimer);
    if (shown) hideNow();
    showTimer = window.setTimeout(() => {
      if (currentEl !== el) return;
      show(el, getText(), x, y);
    }, SHOW_DELAY);
  });

  el.addEventListener("pointermove", (event) => {
    if (!canHover() || currentEl !== el) return;
    x = event.clientX;
    y = event.clientY;
    if (shown) place();
  });

  el.addEventListener("pointerleave", () => {
    if (!canHover() || currentEl !== el) return;
    startHide();
  });

  el.addEventListener("click", () => {
    pointerFocus = false;
    if (canHover()) return;
    const text = getText();
    if (!text) return;
    if (currentEl === el && shown) {
      startHide();
      return;
    }
    showPinned(el, text);
  });
}