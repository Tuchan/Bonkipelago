import { LitElement, html } from "lit";
import { CHARACTERS } from "../display-names.js";
import { locationOptions } from "../location-options.js";
import { bulkButton, characterGrid } from "../selection-grid.js";
import { refreshButtons } from "../site-shell.js";

const allIds = CHARACTERS.map(({ id }) => id);

export class CharacterPool extends LitElement {
  static properties = {
    _enabled: { state: true },
    startsUnlocked: { attribute: false },
  };

  constructor() {
    super();
    this._enabled = new Set(allIds);
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
  }

  get roster() {
    return CHARACTERS.filter(({ id }) => this._enabled.has(id));
  }

  load(ids) {
    this._enabled = new Set(ids);
  }

  _setPool(next) {
    this._enabled = next;
    this.dispatchEvent(new CustomEvent("roster-change", { bubbles: true, detail: this.roster }));
  }

  _toggle(id) {
    const next = new Set(this._enabled);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._setPool(next);
  }

  _guidance() {
    if (!this._enabled.size) {
      return html`<p class="starting-warning" role="status">Choose at least one character for your playthrough.</p>`;
    }
    if (this._enabled.size === CHARACTERS.length) return "";
    return html`
      <aside class="pool-guidance" aria-label="Planning your locations">
        <p class="starting-note">
          With fewer characters, you may have fewer locations than items.
          <strong>Go through the rest of the settings first.</strong> Your choices often balance out.
        </p>
        ${this.startsUnlocked ? html`
          <p class="starting-note">
            With one character, you meet the unlock goal as soon as you start.
            You can choose a different <a href="#jump-goal">goal</a> below.
          </p>
        ` : ""}
        <p class="starting-note">
          If you’re still short, <a href="#jump-finish">Finish</a> will show how many more locations
          you need before you can download your YAML. ${locationOptions}
        </p>
      </aside>
    `;
  }

  render() {
    const full = this._enabled.size === CHARACTERS.length;
    return html`
      <div class="starting-block bonk-setting-stack">
        <text-header text="Character Pool"></text-header>
        <p class="starting-note">
          Bonkipelago includes all ${CHARACTERS.length} characters by default. More characters usually mean more
          chest checks and quests to complete. For a shorter playthrough, keep just your favorites.
        </p>
        <p class="starting-note">
          <strong>Turning off a character removes them for the entire playthrough.</strong>
          They won’t appear in character select, and you can’t unlock them later.
          Their skins, chest checks and per-character quests disappear too. Goals only count the characters you keep.
        </p>
        <div class="starting-toolbar">
          <span class="starting-count-label" aria-live="polite">${this._enabled.size} of ${CHARACTERS.length} enabled</span>
          ${bulkButton("pool characters", full, () => this._setPool(new Set(full ? [] : allIds)))}
        </div>
        ${characterGrid("Character pool", CHARACTERS, this._enabled, id => this._toggle(id))}
        ${this._guidance()}
      </div>
    `;
  }
}

customElements.define("character-pool", CharacterPool);
