import { rangeButton } from "../range-picker.js";
import { LitElement, html } from "lit";
import { attachTooltip } from "../tooltip.js";

export class SettingSlider extends LitElement {
  static properties = {
    label: { type: String },
    hint: { type: String },
    min: { type: Number },
    max: { type: Number },
    step: { type: Number },
    value: { type: Number },
    format: { type: String },
    ariaLabel: { type: String, attribute: "aria-label" },
    _sliderValue: { state: true },
    _display: { state: true },
  };

  constructor() {
    super();
    this.label = "";
    this.hint = "";
    this.min = 0;
    this.max = 100;
    this.step = 1;
    this.value = 0;
    this.format = "int";
    this.ariaLabel = "";
    this._sliderValue = 0;
    this._display = "0";
  }

  createRenderRoot() {
    return this;
  }

  firstUpdated() {
    const label = this.querySelector(".bonk-setting-label");
    if (!label || !this.hint) return;
    attachTooltip(label, () => this.hint);
  }

  willUpdate(changed) {
    if (changed.has("value")) {
      this._sliderValue = this.value;
      this._display = this._format(this.value);
    }
  }

  updated() {
    const inp = this.querySelector("input.bonk-value-input");
    if (inp && document.activeElement !== inp) {
      inp.value = this._display;
    }
  }

  _format(v) {
    const n = Number(v);
    if (this.format === "decimal") {
      return Number.isInteger(n) ? String(n) : n.toFixed(2);
    }
    return String(Math.round(n));
  }

  _fillPct() {
    const min = Number(this.min);
    const max = Number(this.max);
    const val = Number(this._sliderValue);
    const span = max - min;
    if (!Number.isFinite(span) || span <= 0) return 0;
    const t = (val - min) / span;
    return Math.min(100, Math.max(0, t * 100));
  }

  _snapToStep(n) {
    const min = Number(this.min);
    const max = Number(this.max);
    const step = Number(this.step);
    let x = Math.min(max, Math.max(min, n));
    if (Number.isFinite(step) && step > 0) {
      const k = Math.round((x - min) / step);
      x = min + k * step;
      x = Math.min(max, Math.max(min, x));
      x = parseFloat(x.toPrecision(12));
    }
    return x;
  }

  setValue(next) {
    const n = this._snapToStep(Number(next));
    this._sliderValue = n;
    this._display = this._format(n);
    if (this.value !== n) this.value = n;
    else this.requestUpdate();
  }

  _commitField(raw) {
    let n = parseFloat(String(raw).trim().replace(",", "."));
    if (!Number.isFinite(n)) {
      n = this._sliderValue;
    }
    n = this._snapToStep(n);
    this._sliderValue = n;
    this._display = this._format(n);
    if (this.value !== n) this.value = n;
    this.requestUpdate();
    const range = this.querySelector(".bonk-slider");
    if (range) {
      range.value = String(n);
      range.setAttribute("aria-valuenow", String(n));
    }
  }

  _onRangeInput = (e) => {
    const v = parseFloat(e.target.value);
    this._sliderValue = v;
    this._display = this._format(v);
    if (this.value !== v) this.value = v;
    e.target.setAttribute("aria-valuenow", String(v));
    const box = this.querySelector("input.bonk-value-input");
    if (box && document.activeElement !== box) {
      box.value = this._display;
    }
  };

  _onBoxFocus(e) {
    e.target.value = this._display;
    e.target.select();
  }

  _onBoxBlur(e) {
    this._commitField(e.target.value);
  }

  _onBoxKeydown(e) {
    if (e.key === "Enter") {
      e.preventDefault();
      this._commitField(e.target.value);
      e.target.blur();
    }
  }

  render() {
    const v = this._sliderValue;
    const label = this.ariaLabel || this.label;
    const inputMode = this.format === "decimal" ? "decimal" : "numeric";
    const fill = this._fillPct();
    return html`
      <div class="bonk-setting-row">
        <span class="bonk-setting-label">${this.label}</span>
        <div class="bonk-slider-row">
          <input
            type="range"
            class="bonk-slider"
            style=${`--fill: ${fill}%`}
            min=${this.min}
            max=${this.max}
            step=${this.step}
            .value=${String(v)}
            aria-valuemin=${this.min}
            aria-valuemax=${this.max}
            aria-valuenow=${v}
            aria-label=${label}
            @input=${this._onRangeInput}
          />
          <span class="bonk-value-box">
            <input
              type="text"
              class="bonk-value-input"
              inputmode=${inputMode}
              autocomplete="off"
              spellcheck="false"
              aria-label=${label + " value"}
              @focus=${this._onBoxFocus}
              @blur=${this._onBoxBlur}
              @keydown=${this._onBoxKeydown}
            />
          </span>
          ${rangeButton(this, this.getAttribute("option"), this.min, this.max, v, label)}
        </div>
      </div>
    `;
  }
}

customElements.define("setting-slider", SettingSlider);