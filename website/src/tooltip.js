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
    (document.documentElement.clientWidth || window.innerWidth) - margin - half,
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

function pin(node, el, image, scalable) {
  const label = el.getBoundingClientRect();
  const row = image && el.closest(".bonk-setting-row");
  const rect = row ? row.getBoundingClientRect() : label;
  const gap = 10;
  const above = rect.top - gap - 8;
  const below = window.innerHeight - rect.bottom - gap - 8;
  const useBelow = above < node.offsetHeight && below > above;
  node.classList.toggle("is-below", useBelow);
  const stacked = rect.height > label.height;
  x = row && !stacked ? rect.left + node.offsetWidth / 2 : label.left + label.width / 2;
  y = useBelow ? rect.bottom + gap : rect.top - gap;
  if (image) {
    const available = Math.max(above, below) - node.offsetHeight + image.offsetHeight;
    if (available < 64 || (!scalable && available < image.offsetHeight)) image.remove();
    else if (available < image.offsetHeight) image.style.width = `${100 * available / image.offsetHeight}%`;
  }
}

function makeIllustration({ src, alt, second, layout, ratio }) {
  const frame = document.createElement("div");
  frame.className = "hint-illustration";
  frame.setAttribute("role", "img");
  frame.setAttribute("aria-label", alt);
  if (second) frame.setAttribute("data-layout", layout || "pair");
  if (ratio) frame.style.aspectRatio = ratio;
  for (const url of second ? [src, second] : [src]) {
    const image = document.createElement("img");
    image.alt = "";
    image.addEventListener("error", () => frame.remove(), { once: true });
    image.src = url;
    frame.appendChild(image);
  }
  return frame;
}

function show(el, text, illustration, pinned) {
  currentEl = el;
  clearTimeout(showTimer);
  clearTimeout(hideTimer);
  const node = ensure();
  reveal(node);
  node.classList.remove("is-in", "is-out", "is-below");
  node.classList.toggle("is-illustrated", Boolean(illustration));
  node.textContent = text;
  const custom = typeof illustration === "function";
  const image = custom ? illustration() : illustration && makeIllustration(illustration);
  if (image) node.prepend(image);
  if (pinned || illustration) pin(node, el, image, !custom);
  place();
  node.classList.add("is-in");
  shown = true;
}

document.addEventListener("click", (event) => {
  if (canHover() || !shown || !currentEl) return;
  if (currentEl.contains(event.target)) return;
  startHide();
});

document.addEventListener("keydown", (event) => {
  if (event.key === "Escape" && currentEl) startHide();
});

window.addEventListener("resize", () => {
  if (shown && root.classList.contains("is-illustrated")) startHide();
});

export function attachTooltip(el, getText, illustration) {
  if (getText()) {
    el.classList.add("has-hint");
    if (illustration?.alt) el.setAttribute("aria-description", `${illustration.alt} ${getText()}`.trim());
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
    if (text) show(el, text, illustration, true);
  });
  el.addEventListener("focusout", () => {
    if (currentEl === el) startHide();
  });
  el.addEventListener("keydown", () => { pointerFocus = false; });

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
      show(el, getText(), illustration, false);
    }, SHOW_DELAY);
  });

  el.addEventListener("pointermove", (event) => {
    if (illustration || !canHover() || currentEl !== el) return;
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
    show(el, text, illustration, true);
  });
}
