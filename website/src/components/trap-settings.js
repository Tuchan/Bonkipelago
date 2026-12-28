import { rangeButton } from "../range-picker.js";
import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";
import { refreshButtons } from "../site-shell.js";

const OFF = "118, 122, 118";
const ON = "74, 186, 122";

const TRAPS = [
  {
    id: "lose_money",
    label: "Lose Money",
    icon: "assets/powerups/stonks.png",
    fields: [{ key: "percent", label: "Gold %", mild: 15, min: 1, max: 100 }],
  },
  {
    id: "slow_player",
    label: "Slow Player",
    fields: [
      { key: "duration", label: "Seconds", mild: 10, min: 1, max: 120 },
      { key: "speed", label: "Speed %", mild: 75, min: 1, max: 100 },
    ],
  },
  {
    id: "swarm_spawn",
    label: "Swarm Spawn",
    fields: [{ key: "duration", label: "Seconds", mild: 15, min: 1, max: 180 }],
  },
  {
    id: "enemy_speedup",
    label: "Enemy Speedup",
    icon: "assets/powerups/haste.png",
    fields: [
      { key: "duration", label: "Seconds", mild: 10, min: 1, max: 120 },
      { key: "speed", label: "Speed %", mild: 125, min: 101, max: 400 },
    ],
  },
  {
    id: "random_warp",
    label: "Random Warp",
    fields: [{ key: "distance", label: "Distance", mild: 18, min: 1, max: 80 }],
  },
  {
    id: "disable_jump",
    label: "Disable Jump",
    fields: [{ key: "duration", label: "Seconds", mild: 10, min: 1, max: 120 }],
  },
  {
    id: "tornado_spawn",
    label: "Tornado Spawn",
    fields: [{ key: "multiplier", label: "Rate", mild: 1, min: 1, max: 10, slider: true }],
  },
  {
    id: "greed_shrine",
    label: "Greed Shrine",
    fields: [{ key: "steps", label: "Steps", mild: 1, min: 1, max: 20 }],
  },
  {
    id: "miniboss_spawn",
    label: "Miniboss Spawn",
    fields: [
      { key: "minibosses", label: "Minibosses", mild: 1, min: 1, max: 5 },
      { key: "multiplier", label: "HP / Damage", mild: 2, min: 1, max: 10, slider: true },
    ],
  },
  {
    id: "remove_item",
    label: "Remove Item",
    fields: [{ key: "items", label: "Items", mild: 1, min: 1, max: 10 }],
  },
  {
    id: "map_fog",
    label: "Map Fog",
    fields: [
      { key: "duration", label: "Seconds", mild: 15, min: 1, max: 180 },
      { key: "vision", label: "Vision", mild: 60, min: 10, max: 200 },
    ],
  },
  {
    id: "boss_curse",
    label: "Boss Curse",
    fields: [{ key: "curses", label: "Curses", mild: 1, min: 1, max: 10 }],
  },
  {
    id: "chest_price_increase",
    label: "Chest Price Increase",
    icon: "assets/fillers/chest.png",
    fields: [],
  },
];

export function trapIcon(trap) {
  return trap.icon || `assets/traps/${trap.id}.png`;
}

function mildValues(specs) {
  const values = {};
  for (const trap of specs) {
    values[trap.id] = {};
    for (const field of trap.fields) values[trap.id][field.key] = field.mild;
  }
  return values;
}

function zeroCounts(specs) {
  const counts = {};
  for (const trap of specs) counts[trap.id] = 0;
  return counts;
}

export class TrapSettings extends LitElement {
  static properties = {
    _on: { state: true },
    _counts: { state: true },
    _values: { state: true },
    _modes: { state: true },
  };

  get specs() { return TRAPS; }
  get maxCount() { return 999; }

  constructor() {
    super();
    this._on = new Set();
    this._counts = zeroCounts(this.specs);
    this._values = mildValues(this.specs);
    this._modes = {};
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
    for (const input of this.querySelectorAll("input.starting-count-value")) {
      if (document.activeElement === input) continue;
      const spec = input.dataset.field === "count" ? null : this._field(input.dataset.trap, input.dataset.field);
      const n = this._number(input.dataset.trap, input.dataset.field);
      input.value = spec?.slider ? `${n}x` : String(n);
    }
  }

  selection(resolve = (_, value) => value) {
    const traps = this.specs.map(trap => {
      const on = this._on.has(trap.id);
      const count = this._counts[trap.id];
      const fields = {};
      for (const field of trap.fields) {
        const value = this._values[trap.id][field.key];
        fields[field.key] = resolve(this._key(trap.id, field.key), value, field.min, field.max);
      }
      if (trap.modes) fields.mode = this._modes[trap.id] || "fixed";
      return {
        id: trap.id,
        on,
        count,
        fields,
      };
    });
    return {
      enabled: traps.some((trap) => trap.on && trap.count >= 1),
      traps,
    };
  }

  load(traps) {
    const on = new Set();
    const counts = zeroCounts(this.specs);
    const values = mildValues(this.specs);
    const modes = {};
    for (const trap of traps) {
      const spec = this.specs.find((entry) => entry.id === trap.id);
      if (!spec) continue;
      const enabled = trap.enabled !== false && trap.on !== false;
      const count = Number(trap.count);
      counts[trap.id] = !enabled && count === 0 ? 0 : this._clamp(trap.id, "count", count);
      if (enabled) on.add(trap.id);
      const fields = trap.fields || trap;
      if (spec.modes) modes[trap.id] = fields.mode === "chest_price" || fields.mode === 1 || fields.mode === "1" ? "chest_price" : "fixed";
      for (const field of spec.fields) {
        if (fields[field.key] == null) continue;
        values[trap.id][field.key] = this._clamp(
          trap.id,
          field.key,
          Number(fields[field.key]),
        );
      }
    }
    this._on = on;
    this._counts = counts;
    this._values = values;
    this._modes = modes;
  }

  _field(trapId, key) {
    return this.specs.find((trap) => trap.id === trapId).fields.find((field) => field.key === key);
  }

  _number(trapId, field) {
    if (field === "count") return this._counts[trapId];
    return this._values[trapId][field];
  }

  _clamp(trapId, field, value) {
    if (field === "count") {
      const n = Number.isFinite(value) ? value : 1;
      return Math.min(this.maxCount, Math.max(1, n));
    }
    const spec = this._field(trapId, field);
    const n = Number.isFinite(value) ? value : spec.mild;
    return Math.min(spec.max, Math.max(spec.min, n));
  }

  _setNumber(trapId, field, value) {
    const next = this._clamp(trapId, field, value);
    if (field === "count") {
      this._counts = { ...this._counts, [trapId]: next };
    } else {
      this._values = {
        ...this._values,
        [trapId]: { ...this._values[trapId], [field]: next },
      };
    }
    return next;
  }

  _step(trapId, field, delta) {
    this._setNumber(trapId, field, this._number(trapId, field) + delta);
  }

  _onInput(event) {
    const input = event.target;
    const digits = input.value.replace(/\D/g, "");
    if (input.value !== digits) input.value = digits;
  }

  _onBlur(trapId, field, event) {
    const input = event.target;
    const n = parseInt(input.value, 10);
    if (!Number.isFinite(n)) {
      input.value = String(this._number(trapId, field));
      return;
    }
    input.value = String(this._setNumber(trapId, field, n));
  }

  _toggle(id) {
    const next = new Set(this._on);
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
      if (this._counts[id] < 1) this._counts = { ...this._counts, [id]: 1 };
    }
    this._on = next;
  }

  _fill(trapId, field) {
    const spec = this._field(trapId, field);
    const span = spec.max - spec.min;
    if (span <= 0) return 0;
    return ((this._number(trapId, field) - spec.min) / span) * 100;
  }

  _key(trapId, field) {
    return this.localName === "filler-settings"
      ? `reward_${trapId}${field === "count" ? "" : "_" + field}`
      : `trap.${trapId}.${field}`;
  }

  _range(trapId, field, label, spec, value) {
    return rangeButton(this, this._key(trapId, field), spec.min, spec.max, value, label);
  }

  _slider(trapId, field, label) {
    const value = this._number(trapId, field);
    const spec = this._field(trapId, field);
    return html`
      <span class="trap-field">
        <span class="starting-count-label">${label}</span>
        <span class="trap-slider">
          <input
            type="range"
            class="bonk-slider"
            style=${`--fill: ${this._fill(trapId, field)}%`}
            min=${spec.min}
            max=${spec.max}
            step="1"
            .value=${String(value)}
            aria-valuemin=${spec.min}
            aria-valuemax=${spec.max}
            aria-valuenow=${value}
            aria-valuetext=${`${value}x`}
            aria-label=${label}
            @input=${(event) => this._setNumber(trapId, field, Number(event.target.value))}
          />
          <span class="bonk-value-box starting-count">
            <input
              type="text"
              class="starting-count-value"
              data-trap=${trapId}
              data-field=${field}
              inputmode="numeric"
              autocomplete="off"
              spellcheck="false"
              aria-label=${`${label} value`}
              value=${`${value}x`}
              @input=${this._onInput}
              @blur=${(event) => this._onBlur(trapId, field, event)}
              @keydown=${(event) => {
                if (event.key === "Enter") event.target.blur();
              }}
            />
          </span>
          ${this._range(trapId, field, label, spec, value)}
        </span>
      </span>
    `;
  }

  _stepper(trapId, field, label) {
    const value = this._number(trapId, field);
    const spec = field === "count" ? { min: 1, max: this.maxCount } : this._field(trapId, field);
    return html`
      <span class="trap-field">
        <span class="starting-count-label">${label}</span>
        <span class="starting-stepper">
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${value <= spec.min ? OFF : ON}`}
            aria-label=${`Decrease ${label}`}
            @click=${() => this._step(trapId, field, -1)}
          >
            ${buttonText("−")}
          </button>
          <span class="bonk-value-box starting-count">
            <input
              type="text"
              class="starting-count-value"
              data-trap=${trapId}
              data-field=${field}
              inputmode="numeric"
              autocomplete="off"
              spellcheck="false"
              aria-label=${label}
              value=${String(value)}
              @input=${this._onInput}
              @blur=${(event) => this._onBlur(trapId, field, event)}
              @keydown=${(event) => {
                if (event.key === "Enter") event.target.blur();
              }}
            />
          </span>
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${value >= spec.max ? OFF : ON}`}
            aria-label=${`Increase ${label}`}
            @click=${() => this._step(trapId, field, 1)}
          >
            ${buttonText("+")}
          </button>
          ${this._range(trapId, field, label, spec, value)}
        </span>
      </span>
    `;
  }

  render() {
    const picked = this.specs.filter((trap) => this._on.has(trap.id));
    return html`
      <div class="trap-settings">
        <div class="starting-grid">
          ${this.specs.map(
            (trap) => html`
              <button
                type="button"
                class="starting-pick ${this._on.has(trap.id) ? "is-on" : ""}"
                data-trap=${trap.id}
                aria-pressed=${this._on.has(trap.id) ? "true" : "false"}
                aria-label=${trap.label}
                @click=${() => this._toggle(trap.id)}
              >
                <span class="starting-pick-square">
                  <img src=${trapIcon(trap)} alt="" />
                  <span class="starting-pick-frame" aria-hidden="true"></span>
                </span>
                <span class="starting-pick-name">${trap.label}</span>
              </button>
            `,
          )}
        </div>
        ${picked.length
          ? html`
              <div class="trap-picked">
                ${picked.map(
                  (trap) => html`
                    <div class="trap-row">
                      <img class="trap-row-icon" src=${trapIcon(trap)} alt="" />
                      <span class="trap-name">${trap.label}</span>
                      ${this._stepper(trap.id, "count", "In pool")}
                      ${trap.modes ? html`<label class="trap-field"><span class="starting-count-label">Mode</span>
                        <select aria-label=${`${trap.label} mode`} .value=${this._modes[trap.id] || "fixed"}
                          @change=${(event) => { this._modes = { ...this._modes, [trap.id]: event.target.value }; }}>
                          <option value="fixed">Fixed</option><option value="chest_price">Chest price</option>
                        </select></label>` : ""}
                      ${trap.fields.filter((field) => !field.mode || field.mode === (this._modes[trap.id] || "fixed")).map((field) =>
                        field.slider
                          ? this._slider(trap.id, field.key, field.label)
                          : this._stepper(trap.id, field.key, field.label),
                      )}
                    </div>
                  `,
                )}
              </div>
            `
          : ""}
      </div>
    `;
  }
}

customElements.define("trap-settings", TrapSettings);
