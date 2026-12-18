import { html, render } from "lit";
import { ref } from "lit/directives/ref.js";
import { buttonText } from "./button-text.js";
import { refreshButtons } from "./site-shell.js";
import { bounds, ranges } from "./random-ranges.js";

function createRangePicker() {
  const dialog = document.createElement("dialog");
  dialog.className = "range-picker";
  let target;
  const close = () => dialog.close();
  const field = (name, color) => html`
    <run-start-count label=${name} color=${color}
      dec-label=${`Decrease ${name.toLowerCase()}`} inc-label=${`Increase ${name.toLowerCase()}`}
      value-label=${name} @count-change=${event => { event.stopPropagation(); error.hidden = true; }}>
    </run-start-count>`;
  const submit = event => {
    event.preventDefault();
    if (low.value > high.value) {
      error.hidden = false;
      high.querySelector("input").focus();
      return;
    }
    target.save([low.value, high.value]);
    close();
  };
  render(html`
    <bonk-window compact heading="Random range">
    <form @submit=${submit}>
      <div class="range-counters">${field("Minimum", "74, 144, 224")}${field("Maximum", "224, 94, 94")}</div>
      <p class="range-error" role="alert" hidden>Minimum is bigger than maximum.</p>
      <div>
        <button type="submit">${buttonText("Apply")}</button>
        <button type="button" @click=${() => { target.save(null); close(); }}>${buttonText("Use fixed")}</button>
      </div>
      <button type="button" class="range-close" aria-label="Close" @click=${close}><img src="assets/banish.png" alt="" /></button>
    </form>
    </bonk-window>`, dialog);
  const fields = dialog.querySelectorAll("run-start-count");
  const [low, high] = fields;
  const error = dialog.querySelector(".range-error");
  dialog.onpointerdown = event => {
    event.stopPropagation();
    if (event.target === dialog) close();
  };
  const preventBackgroundScroll = event => {
    if (!dialog.contains(event.target) || dialog.scrollHeight <= dialog.clientHeight) event.preventDefault();
  };
  dialog.onkeydown = event => event.stopPropagation();
  dialog.onclose = () => {
    if (dialog.open || !target) return;
    document.removeEventListener("wheel", preventBackgroundScroll);
    document.removeEventListener("touchmove", preventBackgroundScroll);
    const { opener } = target;
    target = null;
    opener.focus({ preventScroll: true });
  };
  document.body.append(dialog);
  refreshButtons(dialog);

  return (opener, label, min, max, pair, save) => {
    target = { opener, save };
    dialog.setAttribute("aria-label", `Randomize ${label}`);
    error.hidden = true;
    fields.forEach((counter, index) => {
      counter.classList.toggle("range-large-number", max > 99999);
      counter.min = min;
      counter.max = max;
      counter.value = pair[index];
    });
    document.addEventListener("wheel", preventBackgroundScroll, { passive: false });
    document.addEventListener("touchmove", preventBackgroundScroll, { passive: false });
    dialog.showModal();
    low.updateComplete.then(() => low.querySelector("input")?.select());
  };
}

const edit = createRangePicker();

export function rangeButton(host, key, min, max, value, label, owner = null) {
  if (!key) return "";
  const source = owner ? owner.ranges ?? {} : ranges;
  const active = Object.hasOwn(source, key);
  const pair = bounds(key, value, min, max, source);
  const title = active ? `${label} · Random ${pair.join("–")}` : `Randomize ${label}`;
  function open(event) {
    const opener = event.currentTarget;
    edit(opener, label, min, max, pair, next => {
      const fixed = next && next[0] === next[1];
      if (next && !fixed) source[key] = next;
      else delete source[key];
      if (owner) owner.ranges = source;
      if (fixed) {
        const input = opener.parentElement.querySelector('input:not([type="range"])');
        input.value = String(next[0]);
        input.dispatchEvent(new Event("input", { bubbles: true }));
        input.dispatchEvent(new FocusEvent("blur"));
      }
      host.requestUpdate();
      host.dispatchEvent(new CustomEvent("range-change", { bubbles: true, detail: key }));
    });
  }
  function syncControls(button) {
    if (!button?.isConnected) return;
    const row = button.parentElement;
    for (const step of row.querySelectorAll(":scope > .starting-step")) step.disabled = active;
    const slider = row.querySelector(":scope > .bonk-slider");
    if (slider) {
      slider.disabled = active;
      row.style.setProperty("--range-low", `${100 * (pair[0] - min) / Math.max(1, max - min)}%`);
      row.style.setProperty("--range-high", `${100 * (pair[1] - min) / Math.max(1, max - min)}%`);
    }
  }
  return html`
    <button ${ref(button => button && queueMicrotask(() => syncControls(button)))} type="button" class="range-die" aria-label=${title}
      aria-haspopup="dialog" aria-pressed=${active} @click=${open}>
      <svg viewBox="0 0 20 20" aria-hidden="true">
        <rect x="2" y="2" width="16" height="16" rx="3" stroke="currentColor" stroke-width="2" fill="none"/>
        <path fill="currentColor" d="M5 5h3v3H5zM12 5h3v3h-3zM8.5 8.5h3v3h-3zM5 12h3v3H5zM12 12h3v3h-3z"/>
      </svg>
    </button>`;
}
