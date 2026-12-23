import { html, render } from "lit";
import { repeat } from "lit/directives/repeat.js";
import { buttonText } from "./button-text.js";
import { planMilestones } from "./quest-milestones.js";
import { refreshButtons } from "./site-shell.js";

const dialog = document.createElement("dialog");
dialog.className = "range-picker quest-tools";
const close = () => dialog.close();
render(html`
  <bonk-window compact>
    <div class="quest-tool-body"></div>
    <button class="range-close" type="button" aria-label="Close" @click=${close}>
      <img src="assets/banish.png" alt="" />
    </button>
  </bonk-window>
`, dialog);
document.body.append(dialog);
const body = dialog.querySelector(".quest-tool-body");
dialog.onpointerdown = event => {
  event.stopPropagation();
  if (event.target === dialog) close();
};
dialog.onkeydown = event => event.stopPropagation();
for (const type of ["input", "change", "count-change"]) {
  dialog.addEventListener(type, event => event.stopPropagation());
}
dialog.onclose = () => {
  if (!dialog.open) render(null, body);
};

function show(title, content) {
  dialog.setAttribute("aria-label", title);
  dialog.querySelector("bonk-window").heading = title;
  const update = () => {
    render(content(update), body);
    refreshButtons(dialog);
  };
  update();
  dialog.showModal();
  dialog.scrollTop = 0;
  const first = body.querySelector("run-start-count");
  if (first && window.matchMedia("(pointer: fine)").matches) {
    first.updateComplete.then(() => first.querySelector("input")?.select());
  }
}

function modes(label, choices, active, change) {
  return html`<div class="picker-modes" role="group" aria-label=${label}>
    ${choices.map((choice, index) => html`
      <button type="button" aria-pressed=${index === Number(active)} @click=${() => change(Boolean(index))}>
        ${buttonText(choice)}
      </button>`)}
  </div>`;
}

function actions(label, disabled, submit, remove = false) {
  return html`<div class="quest-tool-actions">
    <button type="button" class="quest-cancel" @click=${close}>${buttonText("Cancel")}</button>
    <button type="button" class=${remove ? "quest-delete" : "quest-create"} ?disabled=${disabled}
      @click=${() => { close(); submit(); }}>${buttonText(label)}</button>
  </div>`;
}

export function questCount(n) {
  return `${n} quest${n === 1 ? "" : "s"}`;
}

export function showMilestones(options, add) {
  const { label, start, max, limit, title, detail } = options;
  const draft = {
    start, add: Math.min(start, Math.max(1, Math.floor((max - start) / 4))),
    factor: "2", count: Math.min(5, max - start + 1), end: null, multiply: false, bounded: false,
  };
  show("Milestones", update => {
    const set = (key, value) => {
      draft[key] = value;
      update();
    };
    const number = (key, name, upper) => html`
      <run-start-count min="1" .max=${upper} .value=${Math.min(upper, Math.max(1, draft[key]))}
        label=${name} value-label=${name} inc-label=${`Increase ${name}`} dec-label=${`Decrease ${name}`}
        @input=${event => set(key, Number(event.target.value))}
        @focusout=${event => { if (event.target.matches("input")) set(key, Number(event.target.value)); }}
        @count-change=${event => set(key, event.detail)}>
      </run-start-count>`;
    const { values, skipped, error } = planMilestones({
      start: draft.start, multiply: draft.multiply,
      step: draft.multiply ? Number(draft.factor.replace(",", ".")) : draft.add,
      count: draft.count, end: draft.bounded ? draft.end : null,
    }, options);
    return html`
      <div class="quest-tool-source">
        <strong>${title}</strong>
        <span>${detail}</span>
      </div>
      ${number("start", "Start at", max)}
      <div class="quest-tool-option">
        ${modes("Growth", ["Add", "Multiply"], draft.multiply, value => set("multiply", value))}
        ${draft.multiply ? html`<label class="quest-factor">
          <span class="run-start-count-label">Multiply by</span>
          <span class="bonk-value-box starting-count">
            <input class="starting-count-value" type="text" inputmode="decimal" autocomplete="off"
              .value=${draft.factor} @input=${event => set("factor", event.target.value)}>
          </span>
        </label>` : number("add", "Step", max)}
      </div>
      <div class="quest-tool-option">
        ${modes("Stop at", ["Count", "Up to"], draft.bounded, value => {
          draft.end ??= Math.max(draft.start, values.at(-1) ?? 0, skipped.at(-1) ?? 0);
          set("bounded", value);
        })}
        ${draft.bounded ? number("end", "Maximum", max) : number("count", "Targets", limit)}
      </div>
      <div class="quest-preview">
        <div class="quest-preview-heading">${label} <span>${values.length} new · ${skipped.length} skipped</span></div>
        <div class="quest-values">
          ${[...values, ...skipped].sort((a, b) => a - b).map(value => skipped.includes(value)
            ? html`<s title="Already covered">${value}</s>` : html`<strong>${value}</strong>`)}
        </div>
        <p>${draft.multiply ? "Each step rounds to the nearest whole number and adds at least 1. " : ""}
          The original stays. Crossed-out targets are already covered.</p>
      </div>
      <div aria-live="polite">
        ${error ? html`<p class="range-error">${error}</p>` : ""}
        ${actions(`Add ${questCount(values.length)}`, !!error, () => add(values))}
      </div>`;
  });
}

export function showQuestManager(scope, rows, remove, edit) {
  const selected = new Set();
  let query = "";
  let anchor;
  const select = (row, checked) => checked ? selected.add(row.id) : selected.delete(row.id);
  show("Manage quests", update => {
    const terms = query.toLowerCase().trim().split(/\s+/);
    const matches = rows.filter(row => terms.every(term => row.search.includes(term)));
    const visible = matches.filter(row => selected.has(row.id)).length;
    const hidden = selected.size - visible;
    const all = matches.length > 0 && visible === matches.length;
    const toggle = (row, event) => {
      const first = matches.indexOf(anchor);
      const last = matches.indexOf(row);
      const checked = event.target.checked;
      if (event.shiftKey && first >= 0) {
        matches.slice(Math.min(first, last), Math.max(first, last) + 1).forEach(item => select(item, checked));
      } else {
        select(row, checked);
      }
      anchor = row;
      update();
    };
    return html`
      <div class="field-shell">
        <input type="search" class="field-input" placeholder="Search quests" aria-label="Search quests"
          autocomplete="off" @input=${event => {
            query = event.target.value;
            anchor = null;
            body.querySelector(".quest-matches").scrollTop = 0;
            update();
          }}>
      </div>
      <div class="quest-select-bar">
        <span>${scope} · ${matches.length}${query ? `/${rows.length}` : ""}</span>
        <button type="button" class="quest-who-bulk" ?disabled=${!matches.length} @click=${() => {
          matches.forEach(row => select(row, !all));
          anchor = null;
          update();
        }}>${buttonText(all ? "Unselect all" : "Select all")}</button>
      </div>
      <div class="quest-matches">
        ${repeat(matches, row => row.id, row => html`
          <div class="quest-match">
            <label>
              <input type="checkbox" .checked=${selected.has(row.id)} @click=${event => toggle(row, event)}>
              <span>${row.title}<small>${row.detail}</small></span>
            </label>
            <button type="button" aria-label=${`Edit ${row.title}`} @click=${() => { close(); edit(row.id); }}>
              ${buttonText("Edit")}
            </button>
          </div>`)}
        ${matches.length ? "" : html`<p>No quests match this search.</p>`}
      </div>
      <div class="quest-selection" aria-live="polite">
        ${selected.size} selected${hidden ? ` · ${hidden} hidden by search` : ""}
        ${!selected.size ? html`<small>Shift-click to select a range</small>` : ""}
        ${selected.size ? html`<button type="button" @click=${() => { selected.clear(); anchor = null; update(); }}>
          ${buttonText("Clear")}</button>` : ""}
      </div>
      ${actions(`Remove ${selected.size || ""}`, !selected.size, () => remove(selected), true)}
    `;
  });
}
