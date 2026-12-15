import { rangeButton } from "../range-picker.js";
import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";
import { refreshButtons } from "../site-shell.js";

const MAX = 99;
const STEP_OFF = "118, 122, 118";

export class RunStartCount extends LitElement {
  static properties = {
    label: { type: String },
    color: { type: String },
    option: { type: String },
    value: { type: Number },
    min: { type: Number },
    max: { type: Number },
    decLabel: { type: String, attribute: "dec-label" },
    incLabel: { type: String, attribute: "inc-label" },
    valueLabel: { type: String, attribute: "value-label" },
  };

  constructor() {
    super();
    this.label = "";
    this.color = "93, 206, 106";
    this.option = "";
    this.value = 0;
    this.min = 0;
    this.max = MAX;
    this.decLabel = "";
    this.incLabel = "";
    this.valueLabel = "";
  }

  createRenderRoot() {
    return this;
  }

  willUpdate() {
    this.style.setProperty("--rarity-color", this.color);
  }

  updated() {
    refreshButtons(this);
    const input = this.querySelector("input.starting-count-value");
    if (input && document.activeElement !== input) input.value = String(this.value);
  }

  setValue(next) {
    this.value = this._clamp(next);
  }

  _clamp(count) {
    const n = Math.round(Number(count));
    if (!Number.isFinite(n)) return this.min;
    return Math.min(this.max, Math.max(this.min, n));
  }

  _setCount(next) {
    const value = this._clamp(next);
    if (value === this.value) return;
    this.value = value;
    this.dispatchEvent(new CustomEvent("count-change", { detail: value, bubbles: true }));
  }

  _step(delta) {
    this._setCount(this.value + delta);
  }

  _onInput(event) {
    const input = event.target;
    const digits = input.value.replace(/\D/g, "");
    if (input.value !== digits) input.value = digits;
  }

  _commit(input) {
    const n = parseInt(input.value, 10);
    if (!Number.isFinite(n)) {
      input.value = String(this.value);
      return;
    }
    this._setCount(n);
    input.value = String(this.value);
  }

  _onBlur(event) {
    this._commit(event.target);
  }

  render() {
    const atMin = this.value <= this.min;
    const atMax = this.value >= this.max;
    const dec = this.decLabel || `Remove one ${this.label} run start slot`;
    const inc = this.incLabel || `Add one ${this.label} run start slot`;
    const valueLabel = this.valueLabel || `How many ${this.label} run start slots`;
    return html`
      <span class="run-start-count-label">${this.label}</span>
      <span class="run-start-count-stepper">
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${atMin ? STEP_OFF : this.color}`}
          aria-label=${dec}
          @click=${() => this._step(-1)}
        >
          ${buttonText("−")}
        </button>
        <span class="bonk-value-box starting-count">
          <input
            type="text"
            class="starting-count-value"
            inputmode="numeric"
            autocomplete="off"
            spellcheck="false"
              aria-label=${valueLabel}
            value=${String(this.value)}
            @input=${this._onInput}
            @blur=${this._onBlur}
            @keydown=${(event) => {
              if (event.key !== "Enter") return;
              event.preventDefault();
              this._commit(event.target);
              event.target.blur();
            }}
          />
        </span>
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${atMax ? STEP_OFF : this.color}`}
            aria-label=${inc}
          @click=${() => this._step(1)}
        >
          ${buttonText("+")}
        </button>
        ${rangeButton(this, this.option, this.min, this.max, this.value, valueLabel)}
      </span>
    `;
  }
}

customElements.define("run-start-count", RunStartCount);