import { bounds, ranges } from "../random-ranges.js";
import { LitElement, html } from "lit";
import helpIcon from "../icons/help.svg";
import gameData from "../../../shared/game_data.json";
import { buttonText } from "../button-text.js";
import { refreshButtons } from "../site-shell.js";
import { attachTooltip } from "../tooltip.js";
import { DEFAULT_FORMULA, MAX_PRICE, preview } from "../chest-price.js";

const MAX_PRICES = 100;
const ON = "74, 186, 122";
const OFF = "118, 122, 118";

export class ChestSilver extends LitElement {
  static properties = {
    _prices: { state: true },
    characterCount: { attribute: false },
    _formula: { state: true },
    _mode: { state: true },
  };

  constructor() {
    super();
    this.characterCount = gameData.characters.length;
    this._prices = [];
    this._formula = DEFAULT_FORMULA;
    this._mode = "simple";
    this._count = 12;
    this._helpNodes = new WeakSet();
    this._onRange = event => {
      if (event.detail === "chest_locations") this.setCount(event.target.value);
    };
    this._onChestCount = (event) => {
      if (event.target.getAttribute?.("option") === "chest_locations") this.setCount(event.detail);
    };
  }

  connectedCallback() {
    super.connectedCallback();
    document.addEventListener("range-change", this._onRange);
    document.addEventListener("count-change", this._onChestCount);
    const counter = document.querySelector('run-start-count[option="chest_locations"]');
    this.setCount(counter?.value ?? counter?.getAttribute("value") ?? this._count);
  }

  disconnectedCallback() {
    document.removeEventListener("range-change", this._onRange);
    document.removeEventListener("count-change", this._onChestCount);
    super.disconnectedCallback();
  }

  setCount(value) {
    this._count = bounds("chest_locations", Math.round(Number(value) || 0), 0, MAX_PRICES)[1];
    const shown = preview(this._prices.slice(0, this._count), this.formula(), this._count);
    this._prices = shown.prices;
    // An invalid advanced formula must still leave one editable slot per check.
    while (this._prices.length < this._count) this._prices.push(0);
  }

  createRenderRoot() {
    return this;
  }

  prices() {
    return this._mode === "simple" ? this._prices.slice() : [];
  }

  formula() {
    return this._formula.trim() || DEFAULT_FORMULA;
  }

  static root() {
    return document.getElementById("chest-silver-settings") || document.querySelector("chest-silver");
  }

  load(settings) {
    const raw = settings && Array.isArray(settings.chest_silver_prices) ? settings.chest_silver_prices : [];
    const prices = [];
    for (const entry of raw) {
      if (prices.length >= MAX_PRICES) break;
      const n = Math.round(Number(entry));
      if (!Number.isFinite(n) || n < 0) continue;
      prices.push(Math.min(MAX_PRICE, n));
    }
    const formula = settings && typeof settings.chest_silver_formula === "string"
      ? settings.chest_silver_formula.trim()
      : "";
    this._prices = prices;
    this._formula = formula || DEFAULT_FORMULA;
    this._mode = prices.length === 0 && this._formula !== DEFAULT_FORMULA ? "advanced" : "simple";
    this.setCount(settings?.chest_locations ?? 12);
  }

  updated() {
    refreshButtons(this);
    const help = this.querySelector(".chest-price-help");
    if (help && !this._helpNodes.has(help)) {
      this._helpNodes.add(help);
      attachTooltip(help, () => this._pricingHelp());
    }
    const box = this.querySelector("textarea");
    if (box && document.activeElement !== box) box.value = this._formula;
    if (box) this._fit(box);
    const inputs = this.querySelectorAll("input.chest-silver-price");
    inputs.forEach((input, index) => {
      if (document.activeElement !== input) input.value = String(this._prices[index]);
      input.style.width = priceWidth(input.value);
    });
  }

  _pricingHelp() {
    return "Each character has their own price sequence. Death and starting another run do not reset it. "
      + "Simple gives one editable price per chest check; new slots are filled from the formula. "
      + "Advanced applies the formula to every chest. n is this character’s next unchecked chest index: "
      + "the first chest is n = 0, then n = 1. prev is the previous chest’s price, or 0 for the first. "
      + "round, pow, min, and max are available. Comparisons return 1 when true and 0 when false. "
      + this._example();
  }

  _fit(box) {
    box.style.height = "auto";
    box.style.height = `${box.scrollHeight}px`;
  }

  _commitPrice(index, event) {
    const digits = event.target.value.replace(/\D/g, "");
    const n = parseInt(digits, 10);
    const next = this._prices.slice();
    next[index] = Number.isFinite(n) ? Math.min(MAX_PRICE, n) : 0;
    this._prices = next;
  }

  _onFormula(event) {
    const text = event.target.value.slice(0, 500);
    if (event.target.value !== text) event.target.value = text;
    this._formula = text;
    this._fit(event.target);
  }

  _onFormulaBlur(event) {
    const text = event.target.value.trim().slice(0, 500);
    this._formula = text || DEFAULT_FORMULA;
    if (event.target.value !== this._formula) event.target.value = this._formula;
    this._fit(event.target);
  }

  _example() {
    const start = 0;
    const shown = preview([], this.formula(), start + 2);
    if (shown.error) return shown.error;
    return shown.prices.slice(start).map((price, index) => {
      const opening = start + index + 1;
      const n = start + index;
      return `Opening ${opening} is n = ${n} and costs ${price}.`;
    }).join(" ");
  }

  _modeButton(mode, label) {
    const on = this._mode === mode;
    return html`
      <button
        type="button"
        class="starting-mode-button"
        style=${`--button-color: ${on ? ON : OFF}`}
        aria-pressed=${on ? "true" : "false"}
        @click=${() => {
          this._mode = mode;
        }}
      >
        ${buttonText(label)}
      </button>
    `;
  }

  _cell(price, index) {
    return html`
      <span class="chest-silver-cell">
        <span class="chest-silver-index">${index + 1}</span>
        <input
          class="chest-silver-price"
          type="text"
          inputmode="numeric"
          spellcheck="false"
          autocomplete="off"
          aria-label=${`Silver for opening ${index + 1}`}
          .value=${String(price)}
          style=${`width: ${priceWidth(price)}`}
          @input=${(event) => {
            const digits = event.target.value.replace(/\D/g, "");
            if (event.target.value !== digits) event.target.value = digits;
            event.target.style.width = priceWidth(digits);
          }}
          @blur=${(event) => this._commitPrice(index, event)}
          @keydown=${(event) => {
            if (event.key !== "Enter") return;
            event.preventDefault();
            this._commitPrice(index, event);
            event.target.blur();
          }}
        />
        <img class="chest-silver-coin" src="assets/silver.png" alt="" />

      </span>
    `;
  }

  render() {
    const simple = this._mode === "simple";
    return html`
      <div class="chest-silver">
        <p aria-live="polite">${ranges.chest_locations ? "Up to " : ""}${this._count} checks × ${this.characterCount} ${this.characterCount === 1 ? "character" : "characters"} = <strong>${this._count * this.characterCount} chest locations</strong> added to the game.</p>

        <text-header text="Pricing"></text-header>
        <span class="starting-mode chest-silver-mode">
          ${this._modeButton("simple", "Simple")}
          ${this._modeButton("advanced", "Advanced")}
          <button type="button" class="chest-price-help" aria-label="Help with chest pricing"><img class="hint-badge" src=${helpIcon} alt="" aria-hidden="true" /></button>
        </span>
        ${simple ? html`
          <div class="chest-silver-grid">
            ${this._prices.map((price, index) => this._cell(price, index))}

          </div>
          ${this._prices.length === 0 ? html`
            <p class="chest-silver-note">No chest checks configured. Increase Chests per Character to add price slots.</p>
          ` : ""}
        ` : html`
          <div class="chest-silver-advanced-body">

            <label class="chest-silver-formula">
              <span class="field-shell">
                <textarea
                  class="field-input"
                  spellcheck="false"
                  autocomplete="off"
                  aria-label="Price formula"
                  @input=${this._onFormula}
                  @blur=${this._onFormulaBlur}
                ></textarea>
              </span>
            </label>

          </div>
        `}
      </div>
    `;
  }
}

function priceWidth(value) {
  const digits = String(value ?? "").replace(/\D/g, "");
  return `${Math.max(3, digits.length + 1)}ch`;
}

customElements.define("chest-silver", ChestSilver);

export function readChestSilver() {
  const root = ChestSilver.root();
  const proto = ChestSilver.prototype;
  if (!root) {
    return { prices: [], formula: DEFAULT_FORMULA };
  }
  return {
    prices: typeof proto.prices === "function" ? proto.prices.call(root) : [],
    formula: typeof proto.formula === "function" ? proto.formula.call(root) : DEFAULT_FORMULA,
  };
}

export function loadChestSilver(settings) {
  const root = ChestSilver.root();
  const load = ChestSilver.prototype.load;
  if (root && typeof load === "function") load.call(root, settings);
}
