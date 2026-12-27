import { html, render } from "lit";
import { showModal } from "./popup-scroll.js";
import { buttonText } from "./button-text.js";
import { stepPreview, planSteps } from "./quest-steps.js";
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
  showModal(dialog);
  dialog.scrollTop = 0;
  const first = body.querySelector("run-start-count");
  if (first && window.matchMedia("(pointer: fine)").matches) {
    first.updateComplete.then(() => first.querySelector("input")?.select());
  } else {
    dialog.focus({ preventScroll: true });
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

function actions(label, disabled, submit) {
  return html`<div class="quest-tool-actions">
    <button type="button" class="quest-cancel" @click=${close}>${buttonText("Cancel")}</button>
    <button type="button" class="quest-create" ?disabled=${disabled}
      @click=${() => { close(); submit(); }}>${buttonText(label)}</button>
  </div>`;
}

export function questCount(n) {
  return `${n} quest${n === 1 ? "" : "s"}`;
}

function preview(label, values, skipped) {
  const targets = stepPreview(values, skipped);
  if (!targets.length) return "";
  return html`
    <div class="quest-preview">
      <text-header text=${label}></text-header>
      <div class="quest-values" role="group" aria-label=${`Steps for ${label}`}>
        ${targets.map((value, index) => {
          if (value === null) return html`<div class="quest-ellipsis">...</div>`;
          return html`<div>
            ${targets[index - 1] != null ? html`<img src="assets/arrow.png" alt="">` : ""}
            ${skipped.includes(value)
              ? html`<s title="Already covered" aria-label=${`${value} already covered`}>${value}</s>`
              : html`<strong>${value}</strong>`}
          </div>`;
        })}
      </div>
    </div>`;
}

export function showSteps(options, add) {
  const { label, start, max, limit } = options;
  const draft = {
    start, add: Math.min(start, Math.max(1, Math.floor((max - start) / 4))),
    factor: "2", count: Math.min(5, max - start + 1), end: null, multiply: false, bounded: false,
  };
  show("Steps", update => {
    const set = (key, value) => {
      draft[key] = value;
      update();
    };
    const number = (key, name, upper) => html`
      <run-start-count min="1" .max=${upper} .value=${Math.min(upper, Math.max(1, draft[key]))}
        class=${draft[key] >= 100_000_000 ? "range-large-number" : ""}
        label=${name} value-label=${name} inc-label=${`Increase ${name}`} dec-label=${`Decrease ${name}`}
        @input=${event => set(key, Number(event.target.value))}
        @focusout=${event => { if (event.target.matches("input")) set(key, Number(event.target.value)); }}
        @count-change=${event => set(key, event.detail)}>
      </run-start-count>`;
    const { values, skipped, error } = planSteps({
      start: draft.start, multiply: draft.multiply,
      step: draft.multiply ? Number(draft.factor.replace(",", ".")) : draft.add,
      count: draft.count, end: draft.bounded ? draft.end : null,
    }, options);
    return html`
      ${number("start", "Start at", max)}
      <div class="quest-tool-option">
        ${modes("Growth", ["Add", "Multiply"], draft.multiply, value => set("multiply", value))}
        ${draft.multiply ? html`<label class="quest-factor">
          <span class="bonk-value-box starting-count">
            <input class="starting-count-value" type="text" inputmode="decimal" autocomplete="off" aria-label="Multiply by"
              .value=${draft.factor} @input=${event => set("factor", event.target.value)}>
          </span>
        </label>` : number("add", "Step", max)}
      </div>
      <div class="quest-tool-option">
        ${modes("Stop at", ["Targets", "Up to"], draft.bounded, value => {
          draft.end ??= Math.max(draft.start, values.at(-1) ?? 0, skipped.at(-1) ?? 0);
          set("bounded", value);
        })}
        ${draft.bounded ? number("end", "Maximum", max) : number("count", "Targets", limit)}
      </div>
      ${preview(label, values, skipped)}
      <div aria-live="polite">
        ${error ? html`<p class="range-error">${error}</p>` : ""}
        ${actions(error ? "Add quests" : `Add ${questCount(values.length)}`, !!error, () => add(values))}
      </div>`;
  });
}
