import { LitElement, html } from "lit";
import { playSound } from "../sounds.js";
import { attachTooltip } from "../tooltip.js";

export class SettingEnum extends LitElement {
  static properties = {
    label: { type: String },
    options: { type: String },
    hints: { type: String },
    initialIndex: { type: Number, attribute: "initial-index" },
    prevLabel: { type: String, attribute: "prev-label" },
    nextLabel: { type: String, attribute: "next-label" },
    _i: { state: true },
  };

  constructor() {
    super();
    this.label = "";
    this.options = "Off|On";
    this.hints = "";
    this.initialIndex = 0;
    this.prevLabel = "Previous option";
    this.nextLabel = "Next option";
    this._i = 0;
    this._tooltipAttached = false;
  }

  createRenderRoot() {
    return this;
  }

  willUpdate(changed) {
    if (changed.has("initialIndex")) {
      this._i = this.initialIndex;
    }
  }

  setValue(value) {
    const values = (this.getAttribute("values") || "")
      .split("|")
      .map((entry) => entry.trim())
      .filter(Boolean);
    const index = values.indexOf(value);
    if (index < 0) return;
    this.initialIndex = index;
    this._i = index;
    this._emit();
  }

  _opts() {
    return this.options
      .split("|")
      .map((s) => s.trim())
      .filter(Boolean);
  }

  firstUpdated() {
    const label = this.querySelector(".bonk-setting-label");
    if (!label || this._tooltipAttached) return;
    this._tooltipAttached = true;
    const src = this.getAttribute("hint-image");
    const illustration = src && {
      src,
      alt: this.getAttribute("hint-alt") || "",
      second: this.getAttribute("hint-second"),
      layout: this.getAttribute("hint-layout"),
      ratio: this.getAttribute("hint-ratio"),
    };
    attachTooltip(label, () => this.hints.trim(), illustration);
  }

  _dotChar(i) {
    return i === this._i ? "●" : "○";
  }

  _emit() {
    const values = (this.getAttribute("values") || "")
      .split("|")
      .map((entry) => entry.trim())
      .filter(Boolean);
    this.dispatchEvent(
      new CustomEvent("bonk-change", {
        detail: values[this._i] ?? values[0] ?? "",
        bubbles: true,
      }),
    );
  }

  _prev = () => {
    const opts = this._opts();
    if (!opts.length) return;
    this._i = (this._i - 1 + opts.length) % opts.length;
    this._emit();
    playSound("assets/Enter5.ogg");
  };

  _next = () => {
    const opts = this._opts();
    if (!opts.length) return;
    this._i = (this._i + 1) % opts.length;
    this._emit();
    playSound("assets/Enter5.ogg");
  };

  render() {
    const opts = this._opts();
    const text = opts[this._i] ?? "";
    return html`
      <div class="bonk-setting-row">
        <span class="bonk-setting-label">${this.label}</span>
        <div class="bonk-enum-control">
          <div class="bonk-enum-cycle">
            <button
              type="button"
              class="bonk-arrow-btn bonk-arrow-btn--prev"
              aria-label=${this.prevLabel}
              @click=${this._prev}
            >
              <img src="assets/arrow.png" alt="" />
            </button>
            <div class="bonk-enum-core">
              <span class="bonk-enum-current">${text}</span>
              <div class="bonk-enum-dots" aria-hidden="true">
                ${opts.map(
                  (_, i) =>
                    html`<span class="bonk-enum-dot">${this._dotChar(i)}</span>`
                )}
              </div>
            </div>
            <button
              type="button"
              class="bonk-arrow-btn bonk-arrow-btn--next"
              aria-label=${this.nextLabel}
              @click=${this._next}
            >
              <img src="assets/arrow.png" alt="" />
            </button>
          </div>
        </div>
      </div>
    `;
  }
}

customElements.define("setting-enum", SettingEnum);
