import { html, render } from "lit";
import { EditHistory, historyShortcut } from "./edit-history.js";

const history = new EditHistory();
const controls = document.querySelector(".page-history");
let timer;
let activeControl = null;
let restoring = false;

function historyButton(direction, label, disabled, shortcut) {
  return html`
    <button type="button" class=${direction} ?disabled=${disabled}
      aria-keyshortcuts=${direction === "undo" ? "Control+Z Meta+Z" : "Control+Shift+Z Meta+Shift+Z Control+Y"}
      aria-label=${label} title=${`${label} (${shortcut})`}
      @click=${() => step(direction)}>
      <svg aria-hidden="true" viewBox="0 0 20 20" fill="currentColor">
        <path d="M1 8 8 1v5h5v2h3v2h2v6h-2v2H8v-3h7v-4h-2V9H8v5z"/>
      </svg>
    </button>`;
}

function refresh() {
  const pending = (!history.past.length || history.future.length) && history.hasChanges;
  render(html`
    ${historyButton("undo", "Undo", !history.past.length && !pending, "Ctrl/⌘ Z")}
    ${historyButton("redo", "Redo", !history.future.length || pending, "Ctrl/⌘ Shift Z")}
  `, controls);
}

function switchControl(control = null) {
  if (control && activeControl === control) return;
  if (history.commit()) refresh();
  activeControl = control;
}

export function trackEdits(read, write) {
  const mark = history.track(read, write);
  return () => {
    if (restoring) return;
    mark();
    timer ??= setTimeout(() => {
      timer = undefined;
      if (activeControl) refresh();
      else switchControl();
    }, 0);
  };
}

function step(direction) {
  activeControl = null;
  const picker = document.querySelector("template-picker");
  restoring = true;
  if (picker) picker._applying = true;
  try {
    if (!history.step(direction)) return;
    if (picker) picker._status = "";
    document.dispatchEvent(new CustomEvent("settings-applied"));
    refresh();
  } finally {
    if (picker) picker._applying = false;
    restoring = false;
  }
}

function isTextField(target) {
  return target.isContentEditable || target.matches?.('textarea, input:not([type="range"], [type="checkbox"], [type="radio"], [type="file"])');
}

export function installHistory() {
  refresh();
  for (const host of document.querySelectorAll("quest-objectives")) {
    const record = trackEdits(() => host._items, items => host.restoreQuests(items));
    host.addEventListener("quest-change", record);
  }

  document.addEventListener("click", event => {
    const button = event.target.closest(".starting-step, .lab-number-button");
    switchControl(button?.parentElement.querySelector("input"));
  }, true);
  document.addEventListener("input", event => {
    const field = event.target;
    switchControl(isTextField(field) || field.matches('input[type="range"]') ? field : null);
  }, true);
  const finishField = event => {
    const field = event.target;
    queueMicrotask(() => {
      if (field === activeControl) switchControl();
    });
  };
  document.addEventListener("change", event => {
    if (event.target.matches('input[type="range"]')) finishField(event);
  });
  document.addEventListener("focusout", event => {
    if (isTextField(event.target)) finishField(event);
  });
  document.addEventListener("keydown", event => {
    const direction = historyShortcut(event);
    if (!direction || isTextField(event.target) || document.querySelector("dialog[open]")) return;
    event.preventDefault();
    const dropdown = document.querySelector("bonk-dropdown > .dropdown.is-open");
    if (dropdown) {
      dropdown.parentElement.close();
      queueMicrotask(() => step(direction));
    } else {
      step(direction);
    }
  });
}
