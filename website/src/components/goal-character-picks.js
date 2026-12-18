import { LitElement, html } from "lit";
import { CHARACTERS } from "../display-names.js";

export class GoalCharacterPicks extends LitElement {
  static properties = {
    roster: { attribute: false },
    _picked: { state: true },
  };

  constructor() {
    super();
    this.roster = CHARACTERS;
    this._picked = new Set();
  }

  createRenderRoot() {
    return this;
  }

  selection() {
    return this.roster.filter((character) => this._picked.has(character.id)).map(
      (character) => character.id,
    );
  }

  load(raw) {
    const next = new Set();
    if (Array.isArray(raw)) {
      for (const id of raw) {
        if (CHARACTERS.some((character) => character.id === id)) next.add(id);
      }
    }
    this._picked = next;
  }

  _toggle(id) {
    const next = new Set(this._picked);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._picked = next;
  }

  render() {
    const empty = !this.selection().length;
    return html`
      ${empty
        ? html`<p class="starting-warning">You haven't selected any characters. Pick at least one.</p>`
        : ""}
      <div class="starting-grid character-grid">
        ${this.roster.map(
          (character) => html`
            <button
              type="button"
              class="starting-pick ${this._picked.has(character.id) ? "is-on" : ""}"
              aria-pressed=${this._picked.has(character.id) ? "true" : "false"}
              aria-label=${character.label}
              @click=${() => this._toggle(character.id)}
            >
              <span class="starting-pick-square">
                <img src="assets/characters/${character.id}.png" alt="" />
                <span class="starting-pick-frame" aria-hidden="true"></span>
              </span>
              <span class="starting-pick-name">${character.label}</span>
            </button>
          `,
        )}
      </div>
    `;
  }
}

customElements.define("goal-character-picks", GoalCharacterPicks);