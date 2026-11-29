import { LitElement, html } from "lit";
import gameData from "../../../shared/game_data.json";
import { refreshButtons } from "../site-shell.js";

const ICONS = {
  nuke: "assets/powerups/nuke.png",
  haste: "assets/powerups/haste.png",
  rage: "assets/powerups/rage.png",
  time_freeze: "assets/powerups/time_freeze.png",
  shield: "assets/powerups/shield.png",
  stonks: "assets/powerups/stonks.png",
  magnet: "assets/powerups/magnet.png",
  health: "assets/powerups/health.png",
};

export const POWERUPS = Object.entries(gameData.powerups).map(([id, powerup]) => ({
  id,
  label: powerup.name,
  icon: ICONS[id],
}));

const DEFAULT_ON = new Set(POWERUPS.map((powerup) => powerup.id));

export function defaultPowerups() {
  const values = {};
  for (const powerup of POWERUPS) values[powerup.id] = true;
  return values;
}

export function sanitizePowerups(raw) {
  const values = defaultPowerups();
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return values;
  for (const powerup of POWERUPS) {
    if (!(powerup.id in raw)) continue;
    const value = raw[powerup.id];
    values[powerup.id] = value === true || value === "true";
  }
  return values;
}

export class PowerupSettings extends LitElement {
  static properties = {
    _on: { state: true },
  };

  constructor() {
    super();
    this._on = new Set([...DEFAULT_ON]);
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
  }

  selection() {
    const values = {};
    for (const powerup of POWERUPS) values[powerup.id] = this._on.has(powerup.id);
    return values;
  }

  load(powerups) {
    const values = sanitizePowerups(powerups);
    const on = new Set();
    for (const powerup of POWERUPS) {
      if (values[powerup.id]) on.add(powerup.id);
    }
    this._on = on;
  }

  _toggle(id) {
    const next = new Set(this._on);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._on = next;
  }

  render() {
    return html`
      <div class="starting-grid">
        ${POWERUPS.map(
          (powerup) => html`
            <button
              type="button"
              class="starting-pick ${this._on.has(powerup.id) ? "is-on" : ""}"
              aria-pressed=${this._on.has(powerup.id) ? "true" : "false"}
              aria-label=${powerup.label}
              @click=${() => this._toggle(powerup.id)}
            >
              <span class="starting-pick-square">
                <img src=${powerup.icon} alt="" />
                <span class="starting-pick-frame" aria-hidden="true"></span>
              </span>
              <span class="starting-pick-name">${powerup.label}</span>
            </button>
          `,
        )}
      </div>
    `;
  }
}

customElements.define("powerup-settings", PowerupSettings);