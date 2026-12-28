import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";
import { ap } from "../ap-client.js";
import { refreshButtons } from "../site-shell.js";
import { tiers as allTiers } from "../tiers.js";
import { tierFilter } from "../goal-options.js";
import { characterWeaponMode } from "../weapon-settings.js";
import "./bonk-window.js";
import "./text-header.js";
import "./bonk-button.js";
import "./bonk-dropdown.js";

const STORAGE = "bonkipelago.dev";
const OFF = "118, 122, 118";
const ON = "74, 186, 122";
const HINT = "61, 140, 168";

const CATEGORIES = [
  "Character",
  "Skin",
  "Weapon",
  "Item",
  "Tome",
  "Shop",
  "Hat",
  "Progressive Tier",
  "Map",
  "Trap",
  "Other",
];

const TRAPS = [
  {
    id: "lose_money",
    label: "Lose Money",
    icon: "assets/powerups/stonks.png",
    fields: [{ key: "percent", label: "Gold %" }],
  },
  {
    id: "slow_player",
    label: "Slow Player",
    fields: [
      { key: "duration", label: "Seconds" },
      { key: "speed", label: "Speed %" },
    ],
  },
  { id: "swarm_spawn", label: "Swarm Spawn", fields: [{ key: "duration", label: "Seconds" }] },
  {
    id: "enemy_speedup",
    label: "Enemy Speedup",
    icon: "assets/powerups/haste.png",
    fields: [
      { key: "duration", label: "Seconds" },
      { key: "speed", label: "Speed %" },
    ],
  },
  { id: "random_warp", label: "Random Warp", fields: [{ key: "distance", label: "Distance" }] },
  { id: "disable_jump", label: "Disable Jump", fields: [{ key: "duration", label: "Seconds" }] },
  { id: "tornado_spawn", label: "Tornado Spawn", fields: [{ key: "multiplier", label: "Rate", suffix: "x" }] },
  { id: "greed_shrine", label: "Greed Shrine", fields: [{ key: "steps", label: "Steps" }] },
  { id: "miniboss_spawn", label: "Miniboss Spawn", fields: [{ key: "minibosses", label: "Minibosses" }, { key: "multiplier", label: "HP / Damage", suffix: "x" }] },
  { id: "remove_item", label: "Remove Item", fields: [{ key: "items", label: "Items" }] },
  {
    id: "map_fog",
    label: "Map Fog",
    fields: [
      { key: "duration", label: "Seconds" },
      { key: "vision", label: "Vision" },
    ],
  },
  { id: "boss_curse", label: "Boss Curse", fields: [{ key: "curses", label: "Curses" }] },
  { id: "chest_price_increase", label: "Chest Price Increase", icon: "assets/fillers/chest.png", fields: [] },
];

function loadForm() {
  try {
    const raw = JSON.parse(localStorage.getItem(STORAGE) || "{}");
    return {
      host: raw.host || "localhost",
      port: raw.port || "38281",
      slot: raw.slot || "",
      roomPassword: raw.roomPassword || "",
      adminPassword: raw.adminPassword || "",
    };
  } catch {
    return { host: "localhost", port: "38281", slot: "", roomPassword: "", adminPassword: "" };
  }
}

function categoryOf(name) {
  const cut = name.indexOf(" - ");
  if (cut < 0) return "Other";
  const prefix = name.slice(0, cut);
  return CATEGORIES.includes(prefix) ? prefix : "Other";
}

function locationLabel(name) {
  return name.startsWith("Check: ") ? name.slice("Check: ".length) : name;
}

function iconFor(name) {
  const cut = name.indexOf(" - ");
  if (cut < 0) return "";
  const kind = name.slice(0, cut);
  const rest = name.slice(cut + 3);
  if (kind === "Character") return `assets/characters/${rest}.png`;
  if (kind === "Item") return `assets/items/${rest}.png`;
  if (kind === "Trap") {
    const spec = TRAPS.find((trap) => trap.label === rest);
    return spec ? spec.icon || `assets/traps/${spec.id}.png` : "";
  }
  return "";
}

function trapSpec(name) {
  if (!name.startsWith("Trap - ")) return null;
  return TRAPS.find((trap) => trap.label === name.slice("Trap - ".length)) || null;
}

function trapNote(name, traps) {
  const spec = trapSpec(name);
  if (!spec?.fields.length) return "";
  const setting = traps?.[spec.id];
  if (!setting || typeof setting !== "object") return "No settings in this seed";
  return spec.fields
    .map((field) => `${field.label} ${setting[field.key] ?? "?"}${field.suffix || ""}`)
    .join(", ");
}

function onOff(value) {
  if (value === true || value === 1 || value === "1" || value === "true") return "On";
  if (value === false || value === 0 || value === "0" || value === "false") return "Off";
  if (value == null || value === "") return "";
  return String(value);
}

function chestSilverLine(data) {
  const prices = Array.isArray(data.chest_silver_prices) ? data.chest_silver_prices : [];
  const listed = prices.length ? prices.join(", ") : "none";
  const formula = typeof data.chest_silver_formula === "string" ? data.chest_silver_formula.trim() : "";
  const start = Number(data.archipelago_chests);
  const steps = Number(data.chest_upgrade_steps);
  const extra = Number(data.chest_upgrade_chests);
  const cut = Number(data.chest_upgrade_discount);
  return `Exact prices: ${listed}. Formula: ${formula || "default"}. Starting ${Number.isFinite(start) ? start : 3}. Steps ${Number.isFinite(steps) ? steps : 0}, plus ${Number.isFinite(extra) ? extra : 1} chests, ${Number.isFinite(cut) ? cut : 5}% off.`;
}

function splitMode(value, splitName, label) {
  if (value === 1 || value === "1" || value === "unlock" || value === true || value === "true")
    return "Unlock";
  if (value === 2 || value === "2" || value === splitName) return label;
  return "Off";
}

function shrineMode(value) {
  if (value === 1 || value === "1" || value === "charge") return "Charge";
  if (value === 2 || value === "2" || value === "charge_and_stats" || value === "stats")
    return "Charge and stats";
  return "Off";
}

function fogMode(value) {
  if (value === 0 || value === "off" || value === false || value === "false") return "Off";
  if (value === 2 || value === "progressive") return "Progressive";
  if (value === 1 || value === "unlock" || value === true || value === "true") return "Unlock";
  return onOff(value) || "Off";
}

function anyCount(raw) {
  if (!raw || typeof raw !== "object") return false;
  return Object.values(raw).some((value) => Number(value) > 0);
}

function goalLine(data) {
  const parts = [];
  const characters = data.goal_characters;
  const legacy = data.goal;
  const legacyCharacters = characters == null && (legacy == null || legacy === 0 || legacy === "characters");
  const characterOff =
    characters === false || characters === 0 || characters === "0" || characters === "false" || characters === "off";
  if (!characterOff && (characters === true || characters === 1 || characters === "1" || characters === "true" || characters === "all" || legacyCharacters))
    parts.push("All characters");
  else if (characters === 2 || characters === "percent")
    parts.push(`${data.goal_character_percent ?? 50}% of characters`);
  else if (characters === 3 || characters === "amount") {
    const amount = Number(data.goal_character_amount ?? 10);
    parts.push(amount === 1 ? "1 character" : `${amount} characters`);
  } else if (characters === 4 || characters === "specific") {
    const list = Array.isArray(data.goal_character_list) ? data.goal_character_list.filter(Boolean) : [];
    parts.push(list.length ? list.join(", ") : "Specific characters");
  }
  const track = data.goal_track;
  if (track === 1 || track === "separate" || legacy === 1 || legacy === 2 || legacy === "checks" || legacy === "items")
    parts.push(`${data.goal_checks ?? 50}% of checks and ${data.goal_items ?? 50}% of items`);
  if (track === 2 || track === "progress" || legacy === 3 || legacy === "progress")
    parts.push(`${data.goal_progress ?? 50}% of the run`);
  const stageLimit = [1, true, "true"].includes(data.goal_stage_unique) ? " (one per character)" : "";
  const stageTiers = tierFilter(data.goal_stage_tier);
  const winTiers = tierFilter(data.goal_win_tier);
  const tierSuffix = tiers => tiers.length === allTiers.length ? "" : " on " + tiers.join(" or ");
  const stageOff = data.goal_stage_mode === 2 || data.goal_stage_mode === "off";
  const perTier = data.goal_stage_mode === 1 || data.goal_stage_mode === "per_tier";
  if (!stageOff && perTier) {
    const tiers = [
      ["Forest 1", data.goal_forest_tier_1],
      ["Forest 2", data.goal_forest_tier_2],
      ["Forest 3", data.goal_forest_tier_3],
      ["Desert 1", data.goal_desert_tier_1],
      ["Desert 2", data.goal_desert_tier_2],
      ["Desert 3", data.goal_desert_tier_3],
      ["Graveyard", data.goal_graveyard_wins],
    ].filter(([tier, count]) => stageTiers.includes(tier) && Number(count) > 0);
    if (tiers.length) parts.push(tiers.map(([name, count]) => `${name} ${count}`).join(", ") + stageLimit);
  } else if (!stageOff && Number(data.goal_stage_wins) > 0) {
    const total = data.goal_stage_mode === 3 || data.goal_stage_mode === "total";
    const each = stageTiers.length === allTiers.length ? "each tier" : stageTiers.join(" and ");
    parts.push(`${data.goal_stage_wins} ${total ? "total wins" + tierSuffix(stageTiers) : "wins on " + each}${stageLimit}`);
  }
  const winTier = tierSuffix(winTiers);
  const winsOff = data.goal_win_mode === 2 || data.goal_win_mode === "off";
  const perWins = data.goal_win_mode === 1 || data.goal_win_mode === "per_character";
  if (data.goal_win_mode === 3 || data.goal_win_mode === "any_characters")
    parts.push(`${data.goal_win_target} wins each with any ${data.goal_win_size} characters${winTier}`);
  else if (!winsOff && perWins && anyCount(data.goal_wins)) parts.push("Wins per character" + winTier);
  else if (!winsOff && !perWins && Number(data.goal_character_wins) > 0) parts.push(`${data.goal_character_wins} wins on each character${winTier}`);
  for (const [tier, counts] of Object.entries(data.goal_tier_wins ?? {})) {
    for (const [name, count] of Object.entries(counts)) {
      if (count > 0) parts.push(`${count} wins with ${name} on ${tier}`);
    }
  }
  const levelsOff = data.goal_level_mode === 2 || data.goal_level_mode === "off";
  const perLevels = data.goal_level_mode === 1 || data.goal_level_mode === "per_character";
  if (data.goal_level_mode === 3 || data.goal_level_mode === "any_characters")
    parts.push(`Rank ${data.goal_level_target} with any ${data.goal_level_size} characters`);
  else if (!levelsOff && perLevels && anyCount(data.goal_levels)) parts.push("Ranks per character");
  else if (!levelsOff && !perLevels && Number(data.goal_character_levels) > 0)
    parts.push(`Rank ${data.goal_character_levels} on each character`);
  return parts.length ? parts.join(". ") + "." : "No goal";
}

function mapMode(value) {
  if (value === 0 || value === "vanilla") return "Vanilla";
  if (value === 1 || value === "progressive_tiers") return "Progressive Tiers";
  if (value === 2 || value === "map_unlocks") return "Map Unlocks";
  if (value == null || value === "") return "Not in this seed";
  return String(value);
}

function mapGate(data) {
  const modes = ["none", "items", "progress", "characters", "items_progress", "items_characters", "progress_characters", "all"];
  const labels = ["None", "Items", "Slot progress", "Character count", "Items and slot progress", "Items and character count", "Slot progress and character count", "Items, slot progress, and character count"];
  const index = typeof data.map_gate === "number" ? data.map_gate : modes.indexOf(data.map_gate);
  return labels[index] ?? "Items";
}

function questLine(quest, index) {
  if (!quest || typeof quest !== "object") return String(quest);
  if (quest.description) return quest.description;
  const bits = [quest.scope, quest.kind, quest.enemy, quest.count].filter(
    (part) => part != null && part !== "",
  );
  return bits.join(" ") || `Quest ${index + 1}`;
}

function trapSummary(traps) {
  if (!traps || typeof traps !== "object") return [];
  const lines = [];
  for (const [id, setting] of Object.entries(traps)) {
    if (!setting || typeof setting !== "object") continue;
    const spec = TRAPS.find((trap) => trap.id === id);
    const label = spec?.label || id;
    const enabled = onOff(setting.enabled) || "On";
    const fields = (spec?.fields || [])
      .map((field) => `${field.label} ${setting[field.key] ?? "?"}`)
      .join(", ");
    lines.push(`${label}: ${enabled}, in pool ${setting.count ?? 0}${fields ? `, ${fields}` : ""}`);
  }
  return lines;
}

function playerLabel(player) {
  if (player.alias && player.alias !== player.name) return `${player.alias} (${player.name})`;
  return player.name;
}

export class DevConsole extends LitElement {
  static properties = {
    _state: { state: true },
    _host: { state: true },
    _port: { state: true },
    _slot: { state: true },
    _roomPassword: { state: true },
    _adminPassword: { state: true },
    _category: { state: true },
    _itemQuery: { state: true },
    _locationQuery: { state: true },
    _count: { state: true },
    _cause: { state: true },
  };

  constructor() {
    super();
    const form = loadForm();
    this._state = ap.state;
    this._host = form.host;
    this._port = form.port;
    this._slot = form.slot;
    this._roomPassword = form.roomPassword;
    this._adminPassword = form.adminPassword;
    this._category = "All";
    this._itemQuery = "";
    this._locationQuery = "";
    this._count = 1;
    this._cause = "Dev console death link";
  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    this._unsub = ap.subscribe((state) => {
      this._state = state;
    });
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    this._unsub?.();
  }

  updated() {
    refreshButtons(this);
  }

  _saveForm() {
    try {
      localStorage.setItem(
        STORAGE,
        JSON.stringify({
          host: this._host,
          port: this._port,
          slot: this._slot,
          roomPassword: this._roomPassword,
          adminPassword: this._adminPassword,
        }),
      );
    } catch {
      /* the form still works for this visit */
    }
  }

  _connect() {
    this._saveForm();
    ap.connect({
      host: this._host,
      port: this._port,
      slot: this._slot,
      roomPassword: this._roomPassword,
      adminPassword: this._adminPassword,
    });
  }

  _setCount(next) {
    if (!Number.isFinite(next)) return;
    this._count = Math.max(1, Math.min(100, Math.round(next)));
  }

  _categories() {
    const found = new Set(this._state.items.map(categoryOf));
    return ["All", ...CATEGORIES.filter((category) => found.has(category))];
  }

  _items() {
    const query = this._itemQuery.trim().toLowerCase();
    return this._state.items
      .filter((name) => {
        if (this._category !== "All" && categoryOf(name) !== this._category) return false;
        return !query || name.toLowerCase().includes(query);
      })
      .sort((a, b) => {
        const order = CATEGORIES.indexOf(categoryOf(a)) - CATEGORIES.indexOf(categoryOf(b));
        if (order !== 0) return order;
        return a.localeCompare(b);
      });
  }

  _locations() {
    const query = this._locationQuery.trim().toLowerCase();
    return this._state.locations
      .filter((name) => !query || name.toLowerCase().includes(query))
      .sort((a, b) => a.localeCompare(b));
  }

  _field(label, value, key, extra) {
    return html`
      <div class="template-field">
        <span class="template-field-label">${label}</span>
        <div class="field-shell">
          <input
            class="field-input"
            type=${extra?.type || "text"}
            spellcheck="false"
            autocomplete="off"
            .value=${value}
            @input=${(event) => {
              this[key] = event.target.value;
              this._saveForm();
            }}
          />
        </div>
      </div>
    `;
  }

  _status() {
    const state = this._state;
    if (state.status === "connecting") return `Connecting to ${state.url}`;
    if (state.status === "connected") return `Connected as ${state.slotName}`;
    if (state.status === "refused") return `Connection refused: ${state.error}`;
    if (state.status === "error") return state.error || "Could not reach the server.";
    return "Not connected.";
  }

  _playerPicker() {
    const players = this._state.players;
    if (!players.length) return null;
    const options = players.map((player) => String(player.slot)).join("|");
    const labels = players.map((player) => playerLabel(player).replaceAll("|", "/")).join("|");
    return html`
      <div class="dev-target">
        <span class="template-field-label">Player</span>
        <bonk-dropdown
          options=${options}
          labels=${labels}
          .value=${this._state.targetSlot == null ? "" : String(this._state.targetSlot)}
          @bonk-change=${(event) => ap.setTarget(Number(event.detail))}
        ></bonk-dropdown>
      </div>
    `;
  }

  _entry(name, note, icon, sendLabel, onSend, onHint) {
    return html`
      <div class="dev-row">
        <button type="button" class="dev-pick" aria-label=${`${sendLabel} ${name}`} @click=${onSend}>
          ${icon
            ? html`<img
                class="trap-row-icon"
                src=${icon}
                alt=""
                @error=${(event) => {
                  event.target.hidden = true;
                }}
              />`
            : ""}
          <span class="dev-row-main">
            <span class="dev-row-name">${name}</span>
            ${note
              ? html`<span class="dev-row-note ${note === "No settings in this seed" ? "is-warn" : ""}"
                  >${note}</span
                >`
              : ""}
          </span>
        </button>
        <button
          type="button"
          class="starting-step dev-action"
          style=${`--button-color: ${HINT}`}
          @click=${onHint}
        >
          ${buttonText("Hint")}
        </button>
      </div>
    `;
  }

  _connectWindow() {
    const live = this._state.status === "connecting" || this._state.status === "connected";
    return html`
      <bonk-window heading="CONNECT">
        <p>
          This joins the same slot as the game, so the game stays connected. Put
          the server's server_password here. That is what lets this page run /send.
        </p>
        <div class="template-meta">
          ${this._field("Host", this._host, "_host")}
          ${this._field("Port", this._port, "_port")}
          ${this._field("Slot", this._slot, "_slot")}
          ${this._field("Room password", this._roomPassword, "_roomPassword", { type: "password" })}
          ${this._field("Admin password", this._adminPassword, "_adminPassword", { type: "password" })}
        </div>
        <div class="dev-actions">
          <bonk-button label="CONNECT" color=${ON} @click=${() => this._connect()}></bonk-button>
          ${live
            ? html`<bonk-button
                label="DISCONNECT"
                color="168, 84, 72"
                variant="error"
                @click=${() => ap.disconnect()}
              ></bonk-button>`
            : ""}
        </div>
        <p class="dev-status">${this._status()}</p>
        ${this._state.adminNote ? html`<p class="dev-status">${this._state.adminNote}</p>` : ""}
      </bonk-window>
    `;
  }

  _seedWindow() {
    const data = this._state.slotData;
    if (!data) {
      return html`
        <bonk-window heading="SEED">
          <p>Connect to read the seed the server is running.</p>
        </bonk-window>
      `;
    }
    const deaths = Number(data.death_link_deaths);
    const listening = Number.isFinite(deaths) && deaths > 0;
    const quests = Array.isArray(data.quests) ? data.quests : [];
    const traps = trapSummary(data.traps);
    return html`
      <bonk-window heading="SEED">
        <p>This is the seed you are connected to, not the yaml open on the generator.</p>
        <text-header text="Death link"></text-header>
        <p>
          Amnesty ${Number.isFinite(deaths) ? deaths : "missing"}.
          ${listening ? "The game is listening." : "The game is not listening."}
        </p>
        <p>Message: ${data.death_link_message || ""}</p>
        <p>Reset on receive: ${onOff(data.death_link_reset_on_receive) || "missing"}</p>
        <p>Forced death: ${onOff(data.death_link_forced_death) || "missing"}</p>
        <text-header text="Goal"></text-header>
        <p>${goalLine(data)}</p>
        <text-header text="Map progression"></text-header>
        <p>${mapMode(data.map_progression)}</p>
        <p>${mapGate(data)}</p>
        <p>Fogged map: ${fogMode(data.fogged_map)}</p>
        <p>Shrines: ${shrineMode(data.shrine_randomization)}</p>
        <p>Moai: ${onOff(data.moai_unlock) || "Off"}</p>
        <p>Balance shrine: ${onOff(data.balance_shrine) || "Off"}</p>
        <p>Shady guys: ${splitMode(data.shady_guys, "rarities", "Rarities")}</p>
        <p>Microwave: ${splitMode(data.microwave, "tiers", "Tiers")}</p>
        <p>Pots: ${splitMode(data.pots, "types", "Types")}</p>
        <p>Tumbleweeds: ${onOff(data.tumbleweed_unlock) || "Off"}</p>
        <p>Chests: ${splitMode(data.chests, "types", "Types")}</p>
        <p>Crypt: ${onOff(data.crypt_unlock) || "Off"}</p>
        <p>Chest silver: ${chestSilverLine(data)}</p>
        <p>Difficulty shrines: ${splitMode(data.difficulty_shrines, "types", "Types")}</p>
        <p>Shrine of Succ: ${onOff(data.succ_shrine) || "Off"}</p>
        <p>Starting view ${data.fog_vision ?? 60}. Steps ${data.fog_steps ?? 5}.</p>
        <text-header text="Slots"></text-header>
        <p>
          Weapons ${data.starting_weapon_slots ?? 2} to ${data.max_weapon_slots ?? 4}.
          Tomes ${data.starting_tome_slots ?? 2} to ${data.max_tome_slots ?? 4}.
        </p>
        <p>
          Character weapons ${{ off: "Off", vanilla: "Vanilla", all_weapons: "All Weapons" }[characterWeaponMode(data.randomize_character_weapons)]}.
          ${characterWeaponMode(data.randomize_character_weapons) === "off"
            ? "Each character keeps their own."
            : characterWeaponMode(data.randomize_character_weapons) === "all_weapons"
              ? "Distinct weapons from the full pool. Nobody keeps their own."
              : "Original starter pool. Nobody keeps their own."}
        </p>
        <text-header text="Quests"></text-header>
        ${quests.length
          ? quests.map((quest, index) => html`<p>${questLine(quest, index)}</p>`)
          : html`<p>None</p>`}
        <text-header text="Traps"></text-header>
        <p>Traps ${onOff(data.traps_enabled) || "missing"}</p>
        ${traps.length ? traps.map((line) => html`<p>${line}</p>`) : html`<p>None</p>`}
      </bonk-window>
    `;
  }

  _sendWindow() {
    const items = this._items();
    const traps = this._state.slotData?.traps;
    return html`
      <bonk-window heading="SEND">
        <p>
          Click an item to send the count below. Hint asks the server where
          that item is. A new custom item shows up here after you regenerate
          and restart the server.
        </p>
        ${this._playerPicker()}
        <div class="dev-count">
          <span class="starting-count-label">Count</span>
          <span class="starting-stepper">
            <button
              type="button"
              class="starting-step"
              style=${`--button-color: ${this._count <= 1 ? OFF : ON}`}
              aria-label="Decrease count"
              @click=${() => this._setCount(this._count - 1)}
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
                aria-label="Count"
                .value=${String(this._count)}
                @input=${(event) => {
                  const digits = event.target.value.replace(/\D/g, "");
                  if (digits === "") return;
                  this._setCount(parseInt(digits, 10));
                }}
                @blur=${(event) => {
                  const next = parseInt(event.target.value, 10);
                  this._setCount(Number.isFinite(next) ? next : 1);
                }}
              />
            </span>
            <button
              type="button"
              class="starting-step"
              style=${`--button-color: ${this._count >= 100 ? OFF : ON}`}
              aria-label="Increase count"
              @click=${() => this._setCount(this._count + 1)}
            >
              ${buttonText("+")}
            </button>
          </span>
        </div>
        ${this._state.items.length
          ? html`
              <div class="field-shell dev-search">
                <input
                  class="field-input"
                  type="text"
                  spellcheck="false"
                  autocomplete="off"
                  placeholder="Search items"
                  .value=${this._itemQuery}
                  @input=${(event) => {
                    this._itemQuery = event.target.value;
                  }}
                />
              </div>
              <div class="dev-filters">
                ${this._categories().map(
                  (category) => html`
                    <button
                      type="button"
                      class="dev-chip"
                      style=${`--button-color: ${this._category === category ? ON : OFF}`}
                      @click=${() => {
                        this._category = category;
                      }}
                    >
                      ${buttonText(category)}
                    </button>
                  `,
                )}
              </div>
              <div class="dev-catalog">
                ${items.length
                  ? items.map((name) =>
                      this._entry(
                        name,
                        trapNote(name, traps),
                        iconFor(name),
                        "Send",
                        () => ap.sendItem(name, this._count),
                        () => ap.hintItem(name),
                      ),
                    )
                  : html`<p>Nothing matches.</p>`}
              </div>
            `
          : html`<p>Connect to load this server's items.</p>`}
      </bonk-window>
    `;
  }

  _locationWindow() {
    const locations = this._locations();
    return html`
      <bonk-window heading="LOCATIONS">
        <p>Click a location to check it. Hint asks the server what is in it.</p>
        ${this._state.locations.length
          ? html`
              ${this._playerPicker()}
              <div class="field-shell dev-search">
                <input
                  class="field-input"
                  type="text"
                  spellcheck="false"
                  autocomplete="off"
                  placeholder="Search locations"
                  .value=${this._locationQuery}
                  @input=${(event) => {
                    this._locationQuery = event.target.value;
                  }}
                />
              </div>
              <div class="dev-catalog">
                ${locations.length
                  ? locations.map((name) =>
                      this._entry(
                        locationLabel(name),
                        "",
                        "",
                        "Check",
                        () => ap.sendLocation(name),
                        () => ap.hintLocation(name),
                      ),
                    )
                  : html`<p>Nothing matches.</p>`}
              </div>
            `
          : html`<p>Connect to load this server's locations.</p>`}
      </bonk-window>
    `;
  }

  _deathWindow() {
    const deaths = Number(this._state.slotData?.death_link_deaths);
    const known = this._state.slotData != null && Number.isFinite(deaths);
    return html`
      <bonk-window heading="DEATH LINK">
        <p>
          Sends a death to everyone on the link, including the game. The game
          only listens when this seed's amnesty is at least 1.
        </p>
        ${known
          ? html`<p>${deaths > 0 ? `This seed is listening. Amnesty is ${deaths}.` : "This seed is not listening. Amnesty is 0."}</p>`
          : html`<p>Connect to see whether this seed is listening.</p>`}
        <div class="field-shell dev-search">
          <input
            class="field-input"
            type="text"
            spellcheck="false"
            autocomplete="off"
            aria-label="Death link cause"
            .value=${this._cause}
            @input=${(event) => {
              this._cause = event.target.value;
            }}
          />
        </div>
        <div class="dev-actions">
          <bonk-button
            label="SEND DEATH"
            color="168, 84, 72"
            variant="error"
            @click=${() => ap.sendDeath(this._cause)}
          ></bonk-button>
        </div>
      </bonk-window>
    `;
  }

  _logWindow() {
    const log = this._state.log;
    return html`
      <bonk-window heading="LOG">
        ${log.length
          ? log.map((line) => html`<p class="dev-log-line">${line.text}</p>`)
          : html`<p>Nothing yet.</p>`}
      </bonk-window>
    `;
  }

  render() {
    return html`
      ${this._connectWindow()}
      ${this._seedWindow()}
      ${this._sendWindow()}
      ${this._locationWindow()}
      ${this._deathWindow()}
      ${this._logWindow()}
    `;
  }
}

customElements.define("dev-console", DevConsole);
