import { rangeButton } from "../range-picker.js";
import { ranges } from "../random-ranges.js";
import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";
import { isItemName, itemSuggestions } from "../item-names.js";
import { playSound } from "../sounds.js";
import { refreshButtons } from "../site-shell.js";

const MAX_COUNT = 999;
const STEP_OFF = "118, 122, 118";
const STEP_ON = "74, 186, 122";

function clampCount(count) {
  const n = Math.round(Number(count));
  if (!Number.isFinite(n)) return 1;
  return Math.min(MAX_COUNT, Math.max(1, n));
}

function splitLine(line) {
  const match = /^(.*?):\s*(\d+)\s*$/.exec(line);
  if (!match) return { name: line.trim(), count: null };
  return { name: match[1].trim(), count: Number(match[2]) };
}

export class ForcedItems extends LitElement {
  static properties = {
    _rows: { state: true },
    disabledItems: { attribute: false },
    _draft: { state: true },
    _open: { state: true },
    _highlight: { state: true },
    _matches: { state: true },
  };

  constructor() {
    super();
    this.disabledItems = new Set();
    this._rows = [];
    this._draft = "";
    this._open = false;
    this._highlight = 0;
    this._matches = [];
    this._query = "";
    this._pendingFocus = null;
    this._focusDraft = false;
  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    this._onDocPointer = (event) => {
      if (!this.contains(event.target)) this._open = false;
    };
    document.addEventListener("pointerdown", this._onDocPointer);
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    document.removeEventListener("pointerdown", this._onDocPointer);
  }

  items() {
    const totals = {};
    const add = (name, count) => {
      const item = name.trim();
      if (!item) return;
      totals[item] = Math.min(MAX_COUNT, (totals[item] || 0) + clampCount(count));
    };
    for (const row of this._rows) add(row.name, row.count);
    const { name, count } = splitLine(this._draft);
    if (name && isItemName(name)) add(name, count ?? 1);
    return totals;
  }

  load(value) {
    const rows = [];
    if (value && typeof value === "object" && !Array.isArray(value)) {
      for (const [name, count] of Object.entries(value)) {
        const item = String(name).trim();
        const copies = Math.round(Number(count));
        if (!item || !Number.isFinite(copies) || copies < 1) continue;
        this._merge(rows, item, copies);
      }
    }
    this._rows = rows;
    this._draft = "";
    this._open = false;
    this._matches = [];
    this._query = "";
  }

  updated() {
    refreshButtons(this);
    this._revealHighlight();
    if (this._focusDraft) {
      this._focusDraft = false;
      this.querySelector("input.field-input")?.focus();
    }
    if (this._pendingFocus != null) {
      const option = this.querySelector(`#forced-item-${this._pendingFocus}`);
      this._pendingFocus = null;
      option?.focus();
    }
  }

  _merge(rows, name, count) {
    const copies = clampCount(count);
    const existing = rows.find((row) => row.name === name);
    if (existing) existing.count = Math.min(MAX_COUNT, existing.count + copies);
    else rows.push({ name, count: copies });
  }

  _revealHighlight() {
    const panel = this.querySelector(".dropdown-panel-body");
    const selected = panel?.querySelector('[aria-selected="true"]');
    if (!panel || !selected) return;
    const top = selected.offsetTop;
    const bottom = top + selected.offsetHeight;
    if (top < panel.scrollTop) panel.scrollTop = top;
    else if (bottom > panel.scrollTop + panel.clientHeight) {
      panel.scrollTop = bottom - panel.clientHeight;
    }
  }

  _refreshSuggestions() {
    const query = splitLine(this._draft).name;
    const matches = itemSuggestions(query).filter(name => !this.disabledItems.has(name));
    if (query !== this._query) this._highlight = 0;
    this._query = query;
    this._matches = matches;
    this._open = Boolean(query) && matches.length > 0 && !isItemName(query);
    if (this._highlight >= matches.length) this._highlight = 0;
  }

  _onInput(event) {
    const value = event.target.value;
    if (!value.includes("\n")) {
      this._draft = value;
      this._refreshSuggestions();
      return;
    }
    const parts = value.split("\n");
    const draft = parts.pop() ?? "";
    const rows = this._rows.map((row) => ({ ...row }));
    for (const part of parts) {
      const { name, count } = splitLine(part);
      if (name) this._merge(rows, name, count ?? 1);
    }
    this._rows = rows;
    this._draft = draft;
    this._refreshSuggestions();
  }

  _onKeyDown(event) {
    if (event.key === "Escape") {
      if (!this._open) return;
      event.preventDefault();
      this._open = false;
      return;
    }
    if (event.key === "Enter") {
      event.preventDefault();
      this._commitDraft();
      return;
    }
    if (!this._open || !this._matches.length) return;
    if (event.key === "ArrowDown") {
      event.preventDefault();
      this._highlight = Math.min(this._matches.length - 1, this._highlight + 1);
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      this._highlight = Math.max(0, this._highlight - 1);
    }
  }

  _onOptionKey(event, index) {
    const last = this._matches.length - 1;
    if (event.key === "ArrowDown" || (event.key === "Tab" && !event.shiftKey)) {
      if (index >= last) {
        if (event.key === "ArrowDown") event.preventDefault();
        return;
      }
      event.preventDefault();
      this._moveHighlight(index + 1);
      return;
    }
    if (event.key === "ArrowUp" || (event.key === "Tab" && event.shiftKey)) {
      if (index <= 0) {
        if (event.key === "ArrowUp") event.preventDefault();
        return;
      }
      event.preventDefault();
      this._moveHighlight(index - 1);
      return;
    }
    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      this._addName(this._matches[index]);
      return;
    }
    if (event.key === "Escape") {
      event.preventDefault();
      this._open = false;
      this._focusDraft = true;
    }
  }

  _moveHighlight(index) {
    this._highlight = index;
    this._pendingFocus = index;
  }

  _commitDraft() {
    const { name, count } = splitLine(this._draft);
    if (!name) return;
    if (this._open && this._matches.length && !isItemName(name)) {
      this._addName(this._matches[this._highlight]);
      return;
    }
    this._addName(name, count ?? 1);
  }

  _addName(name, extra = 1) {
    const rows = this._rows.map((row) => ({ ...row }));
    this._merge(rows, name, extra);
    this._rows = rows;
    this._draft = "";
    this._query = "";
    this._matches = [];
    this._open = false;
    this._highlight = 0;
    this._focusDraft = true;
    playSound("assets/Enter5.ogg");
  }

  _step(index, delta) {
    const rows = this._rows.map((row) => ({ ...row }));
    rows[index].count = clampCount(rows[index].count + delta);
    this._rows = rows;
  }

  _commitCount(index, event) {
    const n = parseInt(event.target.value, 10);
    const rows = this._rows.map((row) => ({ ...row }));
    rows[index].count = clampCount(Number.isFinite(n) ? n : rows[index].count);
    this._rows = rows;
  }

  _onCountInput(event) {
    const digits = event.target.value.replace(/\D/g, "");
    if (event.target.value !== digits) event.target.value = digits;
  }

  _remove(index) {
    delete ranges[`forced.${this._rows[index].name}`];
    this._rows = this._rows.filter((_, i) => i !== index);
  }

  _unknownNames() {
    const input = this.querySelector("input.field-input");
    const editing = input && document.activeElement === input;
    const bad = this._rows.filter((row) => !isItemName(row.name)).map((row) => row.name);
    const { name } = splitLine(this._draft);
    if (!editing && name && !isItemName(name)) bad.push(name);
    return bad;
  }

  _row(row, index) {
    const atMin = row.count <= 1;
    const atMax = row.count >= MAX_COUNT;
    return html`
      <div class="forced-row">
        <span class="forced-name">${row.name}</span>
        <span class="starting-stepper">
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${atMin ? STEP_OFF : STEP_ON}`}
            aria-label=${`Decrease ${row.name}`}
            @click=${() => this._step(index, -1)}
          >
            ${buttonText("−")}
          </button>
          <span class="bonk-value-box starting-count">
            <input
              type="text"
              class="starting-count-value"
              inputmode="numeric"
              autocomplete="off"
              spellcheck="false"
              aria-label=${`Copies of ${row.name}`}
              .value=${String(row.count)}
              @input=${this._onCountInput}
              @blur=${(event) => this._commitCount(index, event)}
              @keydown=${(event) => {
                if (event.key !== "Enter") return;
                event.preventDefault();
                this._commitCount(index, event);
                event.target.blur();
              }}
            />
          </span>
          <button
            type="button"
            class="starting-step"
            style=${`--button-color: ${atMax ? STEP_OFF : STEP_ON}`}
            aria-label=${`Increase ${row.name}`}
            @click=${() => this._step(index, 1)}
          >
            ${buttonText("+")}
          </button>
          ${rangeButton(this, `forced.${row.name}`, 1, MAX_COUNT, row.count, row.name)}
        </span>
        <button
          type="button"
          class="quest-remove"
          style="--button-color: 200, 72, 72"
          aria-label=${`Remove ${row.name}`}
          @click=${() => this._remove(index)}
        >
          ${buttonText("Remove")}
        </button>
      </div>
    `;
  }

  render() {
    const unknown = this._unknownNames();
    const listId = "forced-items-list";
    return html`
      <div class="forced-items">
        <div class="forced-list">
          ${this._rows.map((row, index) => this._row(row, index))}
          <div class="dropdown ${this._open ? "is-open" : ""}">
            <div class="field-shell">
              <input
                class="field-input"
                type="text"
                spellcheck="false"
                autocomplete="off"
                placeholder="Shady Guy - Gold"
                aria-autocomplete="list"
                aria-expanded=${this._open ? "true" : "false"}
                aria-controls=${listId}
                .value=${this._draft}
                @input=${this._onInput}
                @keydown=${this._onKeyDown}
              />
            </div>
            <div class="dropdown-panel" id=${listId} role="listbox" ?hidden=${!this._open}>
              <div class="dropdown-panel-body">
                ${this._matches.map(
                  (name, index) => html`
                    <div
                      class="dropdown-option"
                      id="forced-item-${index}"
                      role="option"
                      tabindex=${index === this._highlight ? "0" : "-1"}
                      aria-selected=${index === this._highlight ? "true" : "false"}
                      @click=${() => this._addName(name)}
                      @keydown=${(event) => this._onOptionKey(event, index)}
                    >
                      <span>${name}</span>
                    </div>
                  `,
                )}
              </div>
              <div class="dropdown-panel-frame" aria-hidden="true"></div>
            </div>
          </div>
        </div>
        ${unknown.length
          ? html`<p class="forced-note starting-warning">
              Unknown item${unknown.length === 1 ? "" : "s"}: ${unknown.join(", ")}.
            </p>`
          : ""}
      </div>
    `;
  }
}

customElements.define("forced-items", ForcedItems);