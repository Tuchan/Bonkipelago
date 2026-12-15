import { rangeButton } from "../range-picker.js";
import { bounds } from "../random-ranges.js";
import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";
import gameData from "../../../shared/game_data.json";
import { characterLabel, itemLabel } from "../display-names.js";
import { refreshButtons } from "../site-shell.js";

const OFF = "118, 122, 118";
const ON = "74, 186, 122";

const RARITIES = [
  { id: "common", label: "Common", color: "93, 206, 106" },
  { id: "rare", label: "Rare", color: "74, 144, 224" },
  { id: "epic", label: "Epic", color: "225, 94, 200" },
  { id: "legendary", label: "Legendary", color: "230, 193, 74" },
];

const CHARACTERS = gameData.characters.map((id) => ({
  id,
  label: characterLabel(id),
}));

const ITEMS = Object.entries(gameData.items)
  .map(([id, rarity]) => ({ id, rarity, label: itemLabel(id) }))
  .sort((a, b) => {
    const rank =
      RARITIES.findIndex((entry) => entry.id === a.rarity) -
      RARITIES.findIndex((entry) => entry.id === b.rarity);
    return rank || a.label.localeCompare(b.label);
  });

const DEFAULT_ITEMS = ITEMS.filter((item) => item.rarity !== "legendary").map(
  (item) => item.id,
);

export class StartingLoadout extends LitElement {
  static properties = {
    _characters: { state: true },
    _count: { state: true },
    _items: { state: true },
    _itemCount: { state: true },
    _itemMode: { state: true },
    _rarityCounts: { state: true },
  };

  constructor() {
    super();
    this._characters = new Set(CHARACTERS.map((character) => character.id));
    this._count = 1;
    this._items = new Set(DEFAULT_ITEMS);
    this._itemCount = 1;
    this._itemMode = "all";
    this._rarityCounts = { common: 0, rare: 0, epic: 0, legendary: 0 };
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
    for (const input of this.querySelectorAll("input.starting-count-value")) {
      if (!input.dataset.kind || document.activeElement === input) continue;
      input.value = String(this._countValue(input.dataset.kind));
    }
  }

  selection() {
    return {
      characters: CHARACTERS.filter((character) =>
        this._characters.has(character.id),
      ).map((character) => character.id),
      characterCount: this._count,
      items: ITEMS.filter((item) => this._items.has(item.id)).map(
        (item) => item.id,
      ),
      itemCount: this._itemCount,
      itemMode: this._itemMode,
      rarityCounts: { ...this._rarityCounts },
    };
  }

  load(pick) {
    const characters =
      pick.starting_characters === "all"
        ? CHARACTERS.map((character) => character.id)
        : pick.starting_characters.filter((id) =>
            CHARACTERS.some((character) => character.id === id),
          );
    const items =
      pick.starting_items === "all"
        ? ITEMS.map((item) => item.id)
        : pick.starting_items === "default"
          ? DEFAULT_ITEMS
          : pick.starting_items.filter((id) =>
              ITEMS.some((item) => item.id === id),
            );
    this._characters = new Set(characters);
    this._items = new Set(items);
    this._count = this._clampCount(pick.starting_character_count, "characters");
    this._itemCount = this._clampCount(pick.starting_item_count, "items");
    this._itemMode = pick.starting_item_mode === "rarity" ? "rarity" : "all";
    this._rarityCounts = {
      common: this._clampRarity("common", pick.starting_item_common),
      rare: this._clampRarity("rare", pick.starting_item_rare),
      epic: this._clampRarity("epic", pick.starting_item_epic),
      legendary: this._clampRarity("legendary", pick.starting_item_legendary),
    };
  }

  _clampRarity(id, value) {
    const n = Math.round(Number(value));
    const max = this._rarityItems(id).length;
    if (!Number.isFinite(n)) return 0;
    return Math.min(max, Math.max(0, n));
  }

  _setRarityCount(id, count) {
    const next = this._clampRarity(id, count);
    if (this._rarityCounts[id] === next) return;
    this._rarityCounts = { ...this._rarityCounts, [id]: next };
  }

  _maxCount(kind) {
    return kind === "items" ? ITEMS.length : CHARACTERS.length;
  }

  _clampCount(count, kind) {
    const n = Number.isFinite(count) ? count : 1;
    return Math.min(this._maxCount(kind), Math.max(1, n));
  }

  _setCharacters(next) {
    this._characters = next;
  }

  _toggleCharacter(id) {
    const next = new Set(this._characters);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._setCharacters(next);
  }

  _setItems(next) {
    this._items = next;
  }

  _toggleItem(id) {
    const next = new Set(this._items);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this._setItems(next);
  }

  _rarityItems(id) {
    return ITEMS.filter((item) => item.rarity === id);
  }

  _rarityFull(id) {
    return this._rarityItems(id).every((item) => this._items.has(item.id));
  }

  _rarityAny(id) {
    return this._rarityItems(id).some((item) => this._items.has(item.id));
  }

  _toggleRarity(id) {
    const next = new Set(this._items);
    const turnOn = !this._rarityFull(id);
    for (const item of ITEMS) {
      if (item.rarity !== id) continue;
      if (turnOn) next.add(item.id);
      else next.delete(item.id);
    }
    this._setItems(next);
  }

  _selectedSize(kind) {
    return kind === "items" ? this._items.size : this._characters.size;
  }

  _countValue(kind) {
    return kind === "items" ? this._itemCount : this._count;
  }

  _applyCount(kind, count) {
    const next = this._clampCount(count, kind);
    if (kind === "items") this._itemCount = next;
    else this._count = next;
    return next;
  }

  _stepCount(kind, delta) {
    this._applyCount(kind, this._countValue(kind) + delta);
  }

  _onCountInput(kind, event) {
    const input = event.target;
    const digits = input.value.replace(/\D/g, "");
    const max = this._maxCount(kind);
    if (digits === "") {
      input.value = "";
      return;
    }
    const n = parseInt(digits, 10);
    const next = n > max ? max : n < 1 ? 1 : n;
    const text = String(next);
    if (input.value !== text) input.value = text;
    this._applyCount(kind, next);
  }

  _onCountBlur(kind, event) {
    const input = event.target;
    const n = parseInt(input.value, 10);
    if (!Number.isFinite(n)) {
      input.value = String(this._countValue(kind));
      return;
    }
    input.value = String(this._applyCount(kind, n));
  }

  _countField(kind) {
    const items = kind === "items";
    const noun = items ? "item" : "character";
    const count = this._countValue(kind);
    const max = this._maxCount(kind);
    return html`
      <span class="starting-count-label">Start with</span>
      <span class="starting-stepper">
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${count <= 1 ? OFF : ON}`}
          aria-label=${`Remove one starting ${noun}`}
          @click=${() => this._stepCount(kind, -1)}
        >
          ${buttonText("−")}
        </button>
        <span class="bonk-value-box starting-count">
          <input
            type="text"
            class="starting-count-value"
            data-kind=${kind}
            inputmode="numeric"
            autocomplete="off"
            spellcheck="false"
            aria-label=${`How many ${noun}s to start with`}
            value=${String(count)}
            @input=${(event) => this._onCountInput(kind, event)}
            @blur=${(event) => this._onCountBlur(kind, event)}
            @keydown=${(event) => {
              if (event.key === "Enter") event.target.blur();
            }}
          />
        </span>
        <button
          type="button"
          class="starting-step"
          style=${`--button-color: ${count >= max ? OFF : ON}`}
          aria-label=${`Add one starting ${noun}`}
          @click=${() => this._stepCount(kind, 1)}
        >
          ${buttonText("+")}
        </button>
        ${rangeButton(this, `starting_${noun}_count`, 1, max, count, `Starting ${noun}s`)}
      </span>
    `;
  }

  _guide(kind) {
    if (kind === "items") {
      if (this._itemMode === "rarity") {
        return "Each rarity rolls its own amount from the items you checked there. Set Legendary to 1 and the others to 0 to start with one random legendary. 0 rolls none of that rarity. If you want to guarantee a specific item, only select that one.";
      }
      return "All items start locked. The items you select below, will be added to the pool and chosen at random from. If you start with 1 item and select 3, you will choose a random one from these 3. If you want to guarantee a specific item, only select that one.";
    }
    return "All characters start locked. The ones you select below, will be chosen at random from. If you start with 1 character and select 3, you will choose a random one from these 3. If you want to guarantee a specific character, only select that one.";
  }

  _shortage(kind) {
    const key = kind === "items" ? "starting_item_count" : "starting_character_count";
    const count = bounds(key, this._countValue(kind), 1, this._maxCount(kind))[1];
    const selected = this._selectedSize(kind);
    if (selected >= count) return "";
    const noun = kind === "items" ? "items" : "characters";
    const checked =
      selected === 0
        ? "none are checked"
        : selected === 1
          ? "only 1 is checked"
          : `only ${selected} are checked`;
    return `You haven't selected enough starting ${noun}. You asked for ${count}, but ${checked}.`;
  }

  _rarityWarnings() {
    const warnings = [];
    let total = 0;
    for (const rarity of RARITIES) {
      const [low, count] = bounds(`starting_item_${rarity.id}`, this._rarityCounts[rarity.id], 0, this._rarityItems(rarity.id).length);
      total += low;
      const selected = this._rarityItems(rarity.id).filter((item) =>
        this._items.has(item.id),
      ).length;
      if (selected >= count) continue;
      const checked =
        selected === 0
          ? "none are checked"
          : selected === 1
            ? "only 1 is checked"
            : `only ${selected} are checked`;
      warnings.push(
        `You haven't selected enough ${rarity.label.toLowerCase()} items. You asked for ${count}, but ${checked}.`,
      );
    }
    if (total === 0) warnings.push("Set at least one rarity or its minimum above 0.");
    return warnings;
  }

  _copy(kind) {
    const warnings =
      kind === "items" && this._itemMode === "rarity"
        ? this._rarityWarnings()
        : [this._shortage(kind)].filter(Boolean);
    return html`
      <p class="starting-note">${this._guide(kind)}</p>
      ${warnings.map((text) => html`<p class="starting-warning">${text}</p>`)}
    `;
  }

  _itemModeSwitch() {
    const all = this._itemMode === "all";
    return html`
      <span class="starting-mode">
        <button
          type="button"
          class="starting-rarity starting-mode-button"
          style=${`--button-color: ${all ? ON : OFF}`}
          aria-pressed=${all ? "true" : "false"}
          @click=${() => {
            this._itemMode = "all";
          }}
        >
          ${buttonText("All items")}
        </button>
        <button
          type="button"
          class="starting-rarity starting-mode-button"
          style=${`--button-color: ${all ? OFF : ON}`}
          aria-pressed=${all ? "false" : "true"}
          @click=${() => {
            this._itemMode = "rarity";
          }}
        >
          ${buttonText("By rarity")}
        </button>
      </span>
    `;
  }

  _everythingSelected(kind) {
    if (kind === "items") return ITEMS.every((item) => this._items.has(item.id));
    return CHARACTERS.every((character) => this._characters.has(character.id));
  }

  _toggleEverything(kind) {
    if (this._everythingSelected(kind)) {
      if (kind === "items") this._setItems(new Set());
      else this._setCharacters(new Set());
      return;
    }
    if (kind === "items") this._setItems(new Set(ITEMS.map((item) => item.id)));
    else this._setCharacters(new Set(CHARACTERS.map((character) => character.id)));
  }

  _bulk(kind) {
    const noun = kind === "items" ? "items" : "characters";
    const label = this._everythingSelected(kind) ? "Unselect all" : "Select all";
    return html`
      <button
        type="button"
        class="starting-rarity starting-bulk"
        style=${`--button-color: ${ON}`}
        aria-label=${`${label} ${noun}`}
        @click=${() => this._toggleEverything(kind)}
      >
        ${buttonText(label)}
      </button>
    `;
  }

  _pick(entry, selected, icons, toggle) {
    return html`
      <button
        type="button"
        class="starting-pick ${selected.has(entry.id) ? "is-on" : ""}"
        aria-pressed=${selected.has(entry.id) ? "true" : "false"}
        aria-label=${entry.label}
        @click=${() => toggle(entry.id)}
      >
        <span class="starting-pick-square">
          <img src="${icons}/${entry.id}.png" alt="" />
          <span class="starting-pick-frame" aria-hidden="true"></span>
        </span>
        <span class="starting-pick-name">${entry.label}</span>
      </button>
    `;
  }

  _itemGrid() {
    return html`
      <div class="starting-grid">
        ${RARITIES.map((rarity) => {
          const items = this._rarityItems(rarity.id);
          if (!items.length) return null;
          const full = this._rarityFull(rarity.id);
          const any = this._rarityAny(rarity.id);
          const action = full ? "Unselect all" : "Select all";
          return html`
            <button
              type="button"
              class="starting-rarity starting-group"
              style=${`--button-color: ${any ? rarity.color : OFF}`}
              aria-pressed=${any ? "true" : "false"}
              aria-label=${`${action} ${rarity.label} items`}
              @click=${() => this._toggleRarity(rarity.id)}
            >
              ${buttonText(rarity.label)}
              ${buttonText(action)}
            </button>
            ${items.map((entry) =>
              this._pick(entry, this._items, "assets/items", (id) =>
                this._toggleItem(id),
              ),
            )}
          `;
        })}
      </div>
    `;
  }

  render() {
    return html`
      <div class="starting-loadout">
        <div class="starting-block bonk-setting-stack">
          <text-header text="Starting Characters"></text-header>
          <div class="starting-toolbar">
            <div class="starting-toolbar-start">${this._countField("characters")}</div>
            ${this._bulk("characters")}
          </div>
          ${this._copy("characters")}
          <div class="starting-grid character-grid">
            ${CHARACTERS.map((entry) =>
              this._pick(entry, this._characters, "assets/characters", (id) =>
                this._toggleCharacter(id),
              ),
            )}
          </div>
        </div>
        <div class="starting-block bonk-setting-stack">
          <text-header text="Starting Items"></text-header>
          <div class="starting-toolbar starting-toolbar-modes">
            <div class="starting-toolbar-start">
              ${this._itemMode === "all" ? this._countField("items") : ""}
            </div>
            ${this._itemModeSwitch()}
            <div class="starting-toolbar-end">${this._bulk("items")}</div>
          </div>
          ${this._copy("items")}
          ${this._itemMode === "rarity"
            ? html`
                <div class="run-start-settings">
                  <div class="run-start-grid">
                    ${RARITIES.map(
                      (rarity) => html`
                        <run-start-count
                          option=${`starting_item_${rarity.id}`}
                          label=${rarity.label}
                          color=${rarity.color}
                          .value=${this._rarityCounts[rarity.id]}
                          .max=${this._rarityItems(rarity.id).length}
                          dec-label=${`Remove one starting ${rarity.label} item`}
                          inc-label=${`Add one starting ${rarity.label} item`}
                          value-label=${`How many ${rarity.label} items to start with`}
                          @range-change=${() => this.requestUpdate()}
                          @count-change=${(event) =>
                            this._setRarityCount(rarity.id, event.detail)}
                        ></run-start-count>
                      `,
                    )}
                  </div>
                </div>
              `
            : ""}
          ${this._itemGrid()}
        </div>
      </div>
    `;
  }
}

customElements.define("starting-loadout", StartingLoadout);