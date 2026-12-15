import { bounds } from "../random-ranges.js";
import { rangeButton } from "../range-picker.js";
import { LitElement, html } from "lit";
import gameData from "../../../shared/game_data.json";
import { characterLabel } from "../display-names.js";

const CHARACTERS = gameData.characters.map((id) => ({
  id,
  label: characterLabel(id),
}));

function blank() {
  return Object.fromEntries(CHARACTERS.map((character) => [character.id, 0]));
}

function clamp(value) {
  const n = Math.round(Number(value));
  if (!Number.isFinite(n)) return 0;
  return Math.min(999, Math.max(0, n));
}

export class GoalCharacterCounts extends LitElement {
  static properties = {
    _counts: { state: true },
  };

  constructor() {
    super();
    this._counts = blank();
  }

  createRenderRoot() {
    return this;
  }

  get rangeKey() {
    return this.id === "goal-win-characters" ? "goal_wins" : "goal_levels";
  }

  selection() {
    return { ...this._counts };
  }

  load(raw) {
    const next = blank();
    if (raw && typeof raw === "object" && !Array.isArray(raw)) {
      for (const character of CHARACTERS) {
        if (raw[character.id] != null) next[character.id] = clamp(raw[character.id]);
      }
    }
    this._counts = next;
  }

  _set(id, value) {
    this._counts = { ...this._counts, [id]: clamp(value) };
  }

  render() {
    return html`
      <div class="starting-grid character-grid goal-character-grid">
        ${CHARACTERS.map(
          (character) => html`
            <div class="goal-character ${bounds(`${this.rangeKey}.${character.id}`, this._counts[character.id], 0, 999)[1] > 0 ? "is-on" : ""}">
              <span class="starting-pick-square">
                <img src="assets/characters/${character.id}.png" alt="" />
                <span class="starting-pick-frame" aria-hidden="true"></span>
              </span>
              <span class="starting-pick-name">${character.label}</span>
              <span class="bonk-value-box starting-count goal-character-count">
                <input
                  type="text"
                  class="starting-count-value"
                  inputmode="numeric"
                  autocomplete="off"
                  spellcheck="false"
                  aria-label=${`${character.label} count`}
                  .value=${String(this._counts[character.id])}
                  @input=${(event) => {
                    const digits = event.target.value.replace(/\D/g, "");
                    if (event.target.value !== digits) event.target.value = digits;
                  }}
                  @blur=${(event) => this._set(character.id, event.target.value)}
                  @keydown=${(event) => {
                    if (event.key !== "Enter") return;
                    event.preventDefault();
                    this._set(character.id, event.target.value);
                    event.target.blur();
                  }}
                />
              </span>
              ${rangeButton(this, `${this.rangeKey}.${character.id}`, 0, 999, this._counts[character.id], character.label)}
            </div>
          `,
        )}
      </div>
    `;
  }
}

customElements.define("goal-character-counts", GoalCharacterCounts);