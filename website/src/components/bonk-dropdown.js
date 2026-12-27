import { LitElement, html, nothing } from "lit";
import { toggleTargetGroup } from "../quest-targets.js";
import { buttonText } from "../button-text.js";
import { liftPanel, placeOnScreen } from "../popup-scroll.js";
import { playSound } from "../sounds.js";
import { refreshButtons } from "../site-shell.js";

let dropdownUid = 0;

export class BonkDropdown extends LitElement {
  static properties = {
    options: { type: String },
    labels: { type: String },
    value: { type: String },
    icons: { type: String },
    sheetLabel: { type: String, attribute: "sheet-label" },
    multi: { type: Boolean },
    grouped: { type: Boolean },
    deferSelection: { type: Boolean, attribute: "defer-selection" },
    selected: { attribute: false },
    targetName: { type: String, attribute: "target-name" },
    taken: { type: String },
    max: { type: Number },
    groups: { attribute: false },
    renderLabel: { attribute: false },
    header: { attribute: false },
    branchTaken: { attribute: false },
    _open: { state: true },
    _uid: { state: true },
    _selecting: { state: true },
    _picked: { state: true },
  };

  constructor() {
    super();
    this.options = "";
    this.labels = "";
    this.value = "";
    this.icons = "";
    this.multi = false;
    this.grouped = false;
    this.deferSelection = false;
    this.selected = [];
    this.targetName = "mob";
    this.taken = "";
    this.max = 0;
    this.groups = [];
    this.branchTaken = () => [];
    this._open = false;
    this._uid = ++dropdownUid;
    this._selecting = false;
    this._picked = [];

  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    this._onDocPointer = (e) => {
      if (!this.contains(e.target)) this.close();
    };
    this._onDocKey = (e) => {
      if (!this._open) return;
      if (e.key === "Escape") {
        e.preventDefault();
        this.close();
        this._trigger()?.focus();
      }
    };
    this._onWinResize = () => {
      this._fitPanel();
      this._liftPanel();
    };
    if (this._open) this._listen();
  }

  _listen() {
    document.addEventListener("pointerdown", this._onDocPointer);
    document.addEventListener("keydown", this._onDocKey);
    window.addEventListener("resize", this._onWinResize);
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    this._unlisten();
  }

  _unlisten() {
    document.removeEventListener("pointerdown", this._onDocPointer);
    document.removeEventListener("keydown", this._onDocKey);
    window.removeEventListener("resize", this._onWinResize);
  }

  willUpdate(changed) {
    if (changed.has("_selecting") || changed.has("branchTaken")) {
      this._taken = new Set(this._selecting ? ["any", ...this.branchTaken()] : []);
    }
    if (changed.has("options")) {
      const opts = this._opts();
      if (
        opts.length &&
        (!this.value || !opts.includes(this.value))
      ) {
        this.value = opts[0];
      }
    }
  }

  updated(changed) {
    if (!this._open && !changed.get("_open")) return;
    if (this.grouped || this.multi) refreshButtons(this);
    this._fitPanel();
    this._liftPanel();
  }

  _opts() {
    return this.options
      .split("|")
      .map((s) => s.trim())
      .filter(Boolean);
  }

  _labels() {
    return this.labels.split("|").map((s) => s.trim());
  }

  _caption(id) {
    const opts = this._opts();
    const labels = this._labels();
    const index = opts.indexOf(id);
    return (index >= 0 && labels[index]) || id;
  }

  _takenSet() {
    return new Set(
      (this.taken || "")
        .split("|")
        .map((s) => s.trim())
        .filter(Boolean),
    );
  }

  _isTaken(id) {
    return this._taken.has(id);
  }

  _room() {
    const max = Number(this.max);
    if (!Number.isFinite(max) || max < 0) return 0;
    return max;
  }

  _pickedIds() {
    return this._picked || [];
  }

  _trigger() {
    return this.querySelector(".dropdown-trigger");
  }

  _panel() {
    return this.querySelector(".dropdown-panel");
  }

  _fitPanel() {
    const panel = this._panel();
    if (!panel || !this.icons) return;
    if (!this._open || this.closest("quest-objectives")) {
      panel.style.maxHeight = "";
      return;
    }
    const room = Math.floor(window.innerHeight - panel.getBoundingClientRect().top - 16);
    panel.style.maxHeight = `min(36rem, ${Math.max(224, room)}px)`;
  }

  _liftPanel() {
    if (!this.sheetLabel && !this.closest("quest-objectives")) return;
    const panel = this._panel();
    if (!panel) return;
    if (panel.classList.contains("mobile-fullscreen") && window.matchMedia("(max-width: 720px)").matches) {
      panel.style.top = "";
      panel.style.maxHeight = "";
      panel.style.overflow = "";
      panel.style.transform = "";
      panel._viewShift = 0;
      return;
    }
    if (this.sheetLabel) {
      liftPanel(panel);
      return;
    }
    if (getComputedStyle(panel).position === "fixed") {
      if (this._open) placeOnScreen(panel, this);
      else {
        panel._viewShift = 0;
        panel.style.transform = "";
        panel.style.top = "";
        panel.style.maxHeight = "";
        panel.style.overflow = "";
      }
      return;
    }
    const body = panel.querySelector(".dropdown-panel-body");
    if (!this._open) {
      panel._viewShift = 0;
      panel.style.transform = "";
      panel.style.maxHeight = "";
      if (body) body.style.maxHeight = "";
      return;
    }
    if (body && !this.icons) {
      body.style.maxHeight = "none";
      panel.style.maxHeight = "none";
      const needed = panel.getBoundingClientRect().height;
      const available = window.innerHeight - 16;
      if (needed > available) {
        panel.style.maxHeight = `${available}px`;
        body.style.maxHeight = `${available}px`;
      }
    }
    liftPanel(panel);
  }

  _root() {
    return this.querySelector(".dropdown");
  }

  close() {
    if (!this._open) return;
    if (this.deferSelection && this._selectionChanged) {
      this.dispatchEvent(new CustomEvent("bonk-change-group", { detail: [...this.selected], bubbles: true }));
    }
    this._selectionChanged = false;
    this._open = false;
    this._unlisten();
    this._selecting = false;
    this._picked = [];
    this._root()?.classList.remove("is-open");
    this._trigger()?.setAttribute("aria-expanded", "false");
    const p = this._panel();
    const hadFocus = p?.contains(document.activeElement);
    if (p) p.hidden = true;
    if (hadFocus) this._trigger()?.focus({preventScroll:true});
  }

  _openPanel() {
    if (this.deferSelection) this._committedSelected = [...this.selected];
    this._selectionChanged = false;
    this._picked = [];
    this._selecting = false;
    this._open = true;
    this._listen();
    this._root()?.classList.add("is-open");
    this._trigger()?.setAttribute("aria-expanded", "true");
    const p = this._panel();
    if (p) { p.hidden = false; const body=p.querySelector(".dropdown-panel-body"); if(body) body.scrollTop=0; }
  }

  _toggle = (e) => {
    e.stopPropagation();
    if (this._open) this.close();
    else this._openPanel();
  };

  _onTriggerKey = (e) => {
    if (e.key === "Enter" || e.key === " ") {
      e.preventDefault();
      this._toggle(e);
    }
  };

  _togglePicked(id) {
    if (this._isTaken(id)) return;
    const picked = this._pickedIds();
    if (picked.includes(id)) {
      this._picked = picked.filter((value) => value !== id);
      return;
    }
    this._picked = [...picked, id];
  }

  _selectAll = (e) => {
    e.stopPropagation();
    this._bulk(this._opts().filter(id => id !== "any"));
  };

  _bulk(ids) {
    const values = this._selecting ? this._picked : this.selected;
    const available = ids.filter(id => !this._isTaken(id));
    const next = toggleTargetGroup(values, available);
    if (this._selecting) this._picked = next;
    else {
      const kept = next.length || this.deferSelection ? next : values.slice(0, 1);
      this.selected = kept;
      if (this.deferSelection) {
        this._selectionChanged = true;
        this.dispatchEvent(new CustomEvent("bonk-draft-group", {detail:kept,bubbles:true}));
      }
      else this.dispatchEvent(new CustomEvent("bonk-change-group", {detail:kept,bubbles:true}));
    }
  }

  _confirmMany = (e) => {
    e.stopPropagation();
    const ids = this._pickedIds();
    if (!ids.length || ids.length > this._room()) return;
    this.dispatchEvent(
      new CustomEvent("bonk-add-many", { detail: ids, bubbles: true }),
    );
    this.close();
  };

  _cancelSelecting = (e) => {
    e.stopPropagation();
    this.close();
  };

  _onOptionClick(id, e) {
    if (this._isTaken(id)) return;
    if (this.multi && this._selecting) {
      e.stopPropagation();
      e.preventDefault();
      this._togglePicked(id);
      return;
    }
    if (this.grouped) {
      e.stopPropagation();
      const selected = this.selected || [];
      const next = id === "any" ? (this.deferSelection && selected.includes(id) ? [] : ["any"])
        : selected.includes(id) ? selected.filter((value) => value !== id)
        : [...selected.filter((value) => value !== "any"), id];
      if (!next.length && !this.deferSelection) return;
      this.selected = next;
      if (this.deferSelection) {
        this._selectionChanged = true;
        this.dispatchEvent(new CustomEvent("bonk-draft-group", {detail:next,bubbles:true}));
      }
      else this.dispatchEvent(new CustomEvent("bonk-change-group", { detail: next, bubbles: true }));
      return;
    }
    this._selectOption(id, e);
  }

  _selectOption(label, e) {
    e.stopPropagation();
    this.value = label;
    this.close();
    playSound("assets/Enter5.ogg");
    this.dispatchEvent(
      new CustomEvent("bonk-change", { detail: label, bubbles: true })
    );
    this.requestUpdate();
    const opts = [...this.querySelectorAll('[role="option"]')];
    opts.forEach((o) => {
      o.setAttribute(
        "aria-selected",
        o.dataset.value === label ? "true" : "false"
      );
    });
  }

  _selectBar() {
    if (!this.multi || !this._selecting) return "";
    const count = this._pickedIds().length;
    const noneLeft = this._room() <= 0 || this._opts().every(id => this._isTaken(id));
    return html`
      <div class="dropdown-select-bar">
        <p class="dropdown-select-count" aria-live="polite">${count > this._room() ? `Only ${this._room()} quest slots available; select fewer targets.` : `Add ${count} quests, one per ${this.targetName}. Source quest stays unchanged.`}</p>
        <button
          type="button"
          style="--button-color: 74, 186, 122"
          ?disabled=${count === 0 || count > this._room()}
          @click=${this._confirmMany}
        >
          ${buttonText(
            count === 0 ? "ADD QUESTS" : count === 1 ? "ADD 1 QUEST" : `ADD ${count} QUESTS`,
          )}
        </button>
        <button
          type="button"
          style="--button-color: 200, 72, 72"
          @click=${this._cancelSelecting}
        >
          ${buttonText("CANCEL")}
        </button>
      </div>
    `;
  }

  _groupHeading(group, selecting, picked) {
    const bulk = this.grouped && group.ids.length > 1;
    const allSelected = bulk && group.ids.every(id =>
      this._isTaken(id) || (selecting ? picked.has(id) : this.selected.includes(id))
    );
    return html`
      <div class="dropdown-group-heading" role="presentation">
        ${bulk ? html`
          <button type="button" class="starting-rarity starting-group"
            style=${`--button-color: ${group.color || "74, 186, 122"}`} @click=${() => this._bulk(group.ids)}>
            ${buttonText(group.label)}${buttonText(allSelected ? "Unselect all" : "Select all")}
          </button>
        ` : html`<text-header text=${group.label}></text-header>`}
        ${group.note ? html`<span>${group.note}</span>` : ""}
      </div>
    `;
  }

  render() {
    const opts = this._opts();
    const uid = this._uid;
    const triggerId = `bonk-dd-tr-${uid}`;
    const panelId = `bonk-dd-p-${uid}`;
    const current = this.value || opts[0] || "";
    const sheet = this.icons || this.sheetLabel;
    const displayed = this.deferSelection && this._open ? this._committedSelected : this.selected;
    const currentCaption = this.deferSelection && !displayed?.length ? "No enemy selected" : this.grouped && displayed?.length > 1
      ? `${displayed.length} ${this.targetName === "enemy" ? "enemies" : `${this.targetName}s`}` : this._caption(current);
    const selecting = this.multi && this._selecting;
    const picked = new Set(this._pickedIds());

    const renderOption = (id) => {
      const caption = this._caption(id);
      const isPicked = selecting ? picked.has(id) : this.grouped && this.selected.includes(id);
      const isTaken = this._isTaken(id);
      return html`
        <div
          class="dropdown-option ${this.icons ? "is-icon" : ""} ${isPicked ? "is-picked" : ""} ${isTaken ? "is-taken" : ""}"
          role=${this.icons ? "button" : "option"}
          tabindex="0"
          data-value=${id}
          title=${caption}
          aria-label=${caption}
          aria-pressed=${this.icons ? String(isPicked) : undefined}
          aria-selected=${selecting ? (isPicked ? "true" : "false") : (this.grouped ? isPicked : id === current) ? "true" : "false"}
          aria-disabled=${isTaken ? "true" : "false"}
          @keydown=${ev => { if (ev.key === "Enter" || ev.key === " ") {ev.preventDefault();this._onOptionClick(id,ev);} }}
          @click=${(ev) => this._onOptionClick(id, ev)}
        >
          ${this.icons
            ? html`<span class="dropdown-option-square"
                ><img src=${["any", "custom"].includes(id) ? "assets/any.svg" : `${this.icons}/${id}.png`} alt="" /><span
                  class="dropdown-option-frame"
                  aria-hidden="true"
                ></span
                >${isPicked
                  ? html`<span class="dropdown-option-pick" aria-hidden="true"></span
                      ><span class="dropdown-option-check" aria-hidden="true"></span>`
                  : ""}</span
              ><span class="dropdown-option-name">${caption}</span>`
            : this.renderLabel?.(id, caption) ?? html`<span>${caption}</span>`}
        </div>
      `;
    };

    const visibleGroups = this._open ? this.groups : [];
    const groupedIds = new Set(visibleGroups.flatMap(group => group.ids));
    const groups = visibleGroups.map(group => {
      const options = group.ids.filter(id => opts.includes(id)).map(renderOption);
      if (!options.length) return nothing;
      const heading = this._groupHeading(group, selecting, picked);
      if (!this.sheetLabel) return html`${heading}${options}`;
      return html`
        <div class="dropdown-group" role="group" aria-label=${group.label} data-layout=${group.layout ?? nothing}>
          ${heading}
          ${options}
        </div>
      `;
    });

    return html`
      <div class="dropdown ${this._open ? "is-open" : ""} ${selecting ? "is-selecting" : ""}">
        <div class="field-shell">
          <div
            class="dropdown-trigger"
            id=${triggerId}
            tabindex="0"
            role="button"
            aria-expanded=${this._open ? "true" : "false"}
            aria-haspopup=${sheet ? "dialog" : "listbox"}
            aria-controls=${panelId}
            @click=${this._toggle}
            @keydown=${this._onTriggerKey}
          >
            <span class="dropdown-label">
              ${this.icons && !(this.deferSelection && !displayed?.length)
                ? html`<img
                    class="dropdown-current"
                    src=${["any", "custom"].includes(current) ? "assets/any.svg" : `${this.icons}/${current}.png`}
                    alt=""
                  />`
                : ""}
              ${currentCaption}
            </span>
            <span class="dropdown-chevron" aria-hidden="true"
              ><img src="assets/arrow.png" alt=""
            /></span>
          </div>
        </div>
        <div
          class="dropdown-panel ${this.icons ? "is-icons" : ""} ${sheet ? "mobile-fullscreen" : ""} ${selecting ? "is-selecting" : ""}"
          id=${panelId}
          role=${sheet ? "dialog" : "listbox"}
          aria-label=${this.sheetLabel || (this.icons ? `${this.targetName === "enemy" ? "Enemy" : this.targetName === "tome" ? "Tome" : "Weapon"} selection` : "Options")}
          ?hidden=${!this._open}
          @keydown=${event => {
            if (!["ArrowDown", "ArrowUp", "Home", "End"].includes(event.key)) return;
            const options = [...this.querySelectorAll(".dropdown-option")].filter(el=>el.getAttribute("aria-disabled") !== "true");
            const index = options.indexOf(document.activeElement);
            const next = event.key === "Home" ? 0 : event.key === "End" ? options.length-1 : (index + (event.key === "ArrowDown" ? 1 : -1) + options.length) % options.length;
            event.preventDefault(); options[next]?.focus();
          }}
          @contextmenu=${(e) => {
            if (!this.multi) return;
            e.preventDefault();
          }}
        >
          ${sheet ? html`<button type="button" class="quest-who-close"
            aria-label="Close picker" @click=${() => { this.close(); this._trigger()?.focus(); }}
          ><img src="assets/banish.png" alt="" /></button>` : ""}
          <div class="dropdown-panel-body ${this.icons ? "is-icons" : ""}"
            role=${this.sheetLabel ? "listbox" : nothing} aria-label=${this.sheetLabel || nothing}>
            ${this._open && this.grouped ? html`<div class="picker-toolbar">
              ${this.multi ? html`<div class="picker-modes" role="group" aria-label="Quest creation mode">
                <button type="button" aria-pressed=${!selecting} @click=${() => {this._selecting=false;this._picked=[];}}>${buttonText("One quest")}</button>
                <button type="button" aria-pressed=${selecting} @click=${() => {this._selecting=true;this._picked=[];}}>${buttonText("Separate quests")}</button>
              </div>` : ""}
              <p>${selecting ? "Choose targets, then add one quest for each. Counts and filters are copied." : `Select ${this.targetName === "enemy" ? "enemies" : "weapons"} for this quest.`}</p>
              <button type="button" class="quest-who-bulk" @click=${this._selectAll}>${buttonText(this._opts().filter(id=>id!=="any" && !this._isTaken(id)).every(id=>(selecting?this._picked:this.selected).includes(id)) ? "Unselect all" : "Select all")}</button>
            </div>` : ""}
            ${this._open && !selecting ? this.header || "" : ""}
            ${groups}
            ${this._open ? opts.filter(id => !groupedIds.has(id)).map(renderOption) : ""}
          </div>
          ${this._selectBar()}
          <div class="dropdown-panel-frame" aria-hidden="true"></div>
        </div>
      </div>
    `;
  }
}

customElements.define("bonk-dropdown", BonkDropdown);