import { bounds } from "../random-ranges.js";
import { rangeButton } from "../range-picker.js";
import { LitElement, html } from "lit";
import { CHARACTERS } from "../display-names.js";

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
    roster: { attribute: false },
    _counts: { state: true },
  };

  constructor() {
    super();
    this.roster = CHARACTERS;
    this._counts = blank();
  }

  createRenderRoot() {
    return this;
  }

  get rangeKey() {
    if (this.dataset.tier) return `goal_tier_wins.${this.dataset.tier}`;
    return this.id === "goal-win-characters" ? "goal_wins" : "goal_levels";
  }

  selection() {
    return Object.fromEntries(this.roster.map(({ id }) => [id, this._counts[id]]));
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

  _commit(id, input) {
    const value = clamp(input.value);
    input.value = String(value);
    if (value === this._counts[id]) return;
    this._counts = { ...this._counts, [id]: value };
    this.dispatchEvent(new CustomEvent("count-change", { bubbles: true }));
  }

  render() {
    const tier = this.dataset.tier;
    if (tier && this.hidden) return null;
    return html`
      <div class="starting-grid character-grid goal-character-grid">
        ${this.roster.map(
          (character) => {
            const key = `${this.rangeKey}.${character.id}`;
            const on = bounds(key, this._counts[character.id], 0, 999)[1] > 0;
            const label = tier ? `${character.label} on ${tier}` : character.label;
            return html`
              <div class="goal-character ${on ? "is-on" : ""}">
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
                    aria-label=${tier ? `${character.label} wins on ${tier}` : `${character.label} count`}
                    .value=${String(this._counts[character.id])}
                    @input=${(event) => {
                      const digits = event.target.value.replace(/\D/g, "");
                      if (event.target.value !== digits) event.target.value = digits;
                    }}
                    @blur=${(event) => this._commit(character.id, event.target)}
                    @keydown=${(event) => {
                      if (event.key !== "Enter") return;
                      event.preventDefault();
                      event.target.blur();
                    }}
                  />
                </span>
                ${rangeButton(this, key, 0, 999, this._counts[character.id], label)}
              </div>
            `;
          },
        )}
      </div>
    `;
  }
}

customElements.define("goal-character-counts", GoalCharacterCounts);
