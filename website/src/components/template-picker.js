import { LitElement, html } from "lit";
import premades from "../templates.json";
import { everyQuest } from "../every-quest.js";
import { presetGroups } from "../presets.js";
import { refreshButtons } from "../site-shell.js";
import {
  applySettings,
  currentSettings,
  normalizeTemplate,
} from "../template-state.js";
import { settingsFromYaml } from "../yaml-settings.js";

function fileName(title) {
  const slug = title
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-|-$/g, "");
  return `${slug || "bonkipelago-preset"}.bonk`;
}

const PAGE_EDIT_EVENTS = ["click", "input", "change", "focusout", "keydown", "bonk-change", "range-change"];

const groups = [
  ...presetGroups,
  { label: "Community", layout: "community", templates: premades.map(template => ({
    description: "",
    ...template,
    byline: template.credit ? `by ${template.credit}` : "",
  })) },
  { label: "Other", templates: [everyQuest], extraIds: ["custom"] },
];
const templates = groups.flatMap(group => group.templates);
const dropdownGroups = groups.map(({ label, layout, templates: entries, extraIds = [] }) => ({
  label, layout,
  ids: [...entries.map(entry => String(templates.indexOf(entry))), ...extraIds],
}));

function presetLabel({ title, time, byline }) {
  if (time) return `${title} (${time})`;
  return byline ? `${title} ${byline}` : title;
}

function renderPreset(id, caption) {
  const preset = templates[id];
  if (!preset?.time && !preset?.byline) return html`<span>${caption}</span>`;
  return html`
    <span>${preset.title}</span>
    <small>${preset.time || preset.byline}</small>
  `;
}

function download(name, text) {
  const blob = new Blob([text], { type: "application/x-bonk" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}

function editedFrom(preset) {
  const description = preset.description.trim();
  const credit = preset.credit.trim();
  const line = credit ? `Edited from ${credit}.` : "Edited from a preset.";
  return description ? `${description}\n${line}` : line;
}

export class TemplatePicker extends LitElement {
  static properties = {
    _templates: { state: true },
    _value: { state: true },
    _title: { state: true },
    _credit: { state: true },
    _description: { state: true },
    _status: { state: true },
    _forked: { state: true },
  };

  constructor() {
    super();
    this._templates = templates;
    this._value = "custom";
    this._title = "";
    this._credit = "";
    this._description = "";
    this._status = "";
    this._forked = false;
    this._applying = false;
    this._baseline = "";
    this._listening = false;
  }

  connectedCallback() {
    super.connectedCallback();
    if (this._listening) return;
    this._listening = true;
    this._resize = new ResizeObserver(([entry]) => {
      if (this._width === entry.contentRect.width) return;
      this._width = entry.contentRect.width;
      this._fitDescription();
    });
    this._resize.observe(this);
    this._onPageEdit = (event) => {
      if (this._applying || this._value === "custom") return;
      if (event.target instanceof Node && this.contains(event.target)) return;
      this._forkIfEdited();
    };
    for (const type of PAGE_EDIT_EVENTS) {
      document.addEventListener(type, this._onPageEdit);
    }
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    this._resize.disconnect();
    if (!this._onPageEdit) return;
    for (const type of PAGE_EDIT_EVENTS) {
      document.removeEventListener(type, this._onPageEdit);
    }
    this._listening = false;
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
    this._fitDescription();
  }

  _fitDescription() {
    const area = this.querySelector(".template-description");
    if (area) {
      area.style.height = "auto";
      area.style.height = `${area.scrollHeight}px`;
    }
  }

  _ids() {
    return [...this._templates.map((_, index) => String(index)), "custom"];
  }

  _labels() {
    return [
      ...this._templates.map(presetLabel),
      "Custom",
    ];
  }

  _creditMissing() {
    return this._forked && !this._credit.trim();
  }

  _choose(id) {
    this._value = id;
    this._status = "";
    this._forked = false;
    if (id === "custom") return;
    this._applying = true;
    applySettings(this._templates[Number(id)].settings);
    this._baseline = JSON.stringify(currentSettings());
    this._applying = false;
  }

  _forkIfEdited() {
    const preset = this._selected();
    if (!preset) return;
    if (JSON.stringify(currentSettings()) === this._baseline) return;
    this._value = "custom";
    this._title = preset.title;
    this._credit = "";
    this._description = editedFrom(preset);
    this._forked = true;
    this._status = "";
  }

  _export() {
    const title = this._title.trim() || "Untitled";
    const credit = this._credit.trim();
    const description = this._description.trim();
    const name = fileName(title);
    download(
      name,
      `${JSON.stringify({ title, credit, description, settings: currentSettings() }, null, 2)}\n`,
    );
    this._status = `Downloaded ${name}.`;
  }

  _openImport() {
    this.querySelector("input.template-file").click();
  }

  _applySlot(template) {
    if (typeof template.slotName !== "string") return;
    const name = document.getElementById("slot-name");
    const description = document.getElementById("yaml-description");
    if (name) name.value = template.slotName;
    if (description && typeof template.yamlDescription === "string") {
      description.value = template.yamlDescription;
    }
  }

  _applyImported(template) {
    this._applying = true;
    applySettings(template.settings);
    this._applySlot(template);
    this._applying = false;
    this._value = "custom";
    this._title = template.title;
    this._credit = template.credit;
    this._description = template.description;
    this._forked = false;
    this._status = `Loaded ${template.title}.`;
  }

  async _import(event) {
    const file = event.target.files[0];
    event.target.value = "";
    if (!file) return;
    const text = await file.text();
    const yamlFile = /\.ya?ml$/i.test(file.name);
    if (!yamlFile) {
      try {
        const template = normalizeTemplate(JSON.parse(text));
        if (!template) {
          this._status = "That file does not contain a Bonkipelago preset.";
          return;
        }
        this._applyImported(template);
        return;
      } catch {
      }
    }
    let template;
    try {
      template = settingsFromYaml(text);
    } catch {
      this._status = yamlFile ? "That file is not valid YAML." : "That file is not a valid preset.";
      return;
    }
    if (!template) {
      this._status = yamlFile
        ? "That file does not contain Megabonk options."
        : "That file does not contain a Bonkipelago preset.";
      return;
    }
    this._applyImported(template);
  }

  _selected() {
    if (this._value === "custom") return null;
    return this._templates[Number(this._value)];
  }

  _modify() {
    const preset = this._selected();
    this._title = preset.title;
    this._credit = preset.credit;
    this._description = preset.description;
    this._value = "custom";
    this._forked = false;
    this._status = "";
  }

  render() {
    const custom = this._value === "custom";
    const selected = this._selected();
    const title = custom ? this._title : selected.title;
    const credit = custom ? this._credit : selected.credit;
    const description = custom ? this._description : selected.description;
    return html`
      <bonk-dropdown
        sheet-label="Presets"
        options=${this._ids().join("|")}
        labels=${this._labels().join("|")}
        .groups=${dropdownGroups}
        .renderLabel=${renderPreset}
        .value=${this._value}
        @bonk-change=${(event) => this._choose(event.detail)}
      ></bonk-dropdown>
      <div class="template-meta">
        <div class="template-field">
          <span class="template-field-label">Title</span>
          <text-box
            placeholder="Preset title"
            .value=${title}
            .readonly=${!custom}
            @input=${(event) => {
              this._title = event.target.value;
            }}
          ></text-box>
        </div>
        <div class="template-field template-field--credit">
          <div class="template-field-head">
            <span class="template-field-label">Credit</span>
            ${this._creditMissing()
              ? html`<p class="starting-warning template-credit-warning">
                  <span class="template-credit-warning-full">Credit can't be empty.</span>
                  <span class="template-credit-warning-short">Can't be empty</span>
                </p>`
              : ""}
          </div>
          <text-box
            placeholder="Who made it"
            .value=${credit}
            .readonly=${!custom}
            @input=${(event) => {
              this._credit = event.target.value;
            }}
          ></text-box>
        </div>
        <div class="template-field template-field--wide">
          <span class="template-field-label">Description</span>
          <div class="field-shell">
            <textarea
              class="field-input template-description"
              aria-label="Description"
              rows="2"
              spellcheck="true"
              placeholder="What this preset is for"
              .value=${description}
              ?readonly=${!custom}
              @input=${(event) => {
                this._description = event.target.value;
              }}
            ></textarea>
          </div>
        </div>
      </div>
      <div class="generate-actions">
        ${custom
          ? html`
              <bonk-button
                color="74, 186, 122"
                label="EXPORT"
                @click=${() => this._export()}
              ></bonk-button>
              <bonk-button
                color="61, 140, 168"
                label="IMPORT"
                @click=${() => this._openImport()}
              ></bonk-button>
            `
          : html`
              <bonk-button
                color="230, 140, 70"
                label="MODIFY"
                @click=${() => this._modify()}
              ></bonk-button>
            `}
      </div>
      <p class="template-status" ?hidden=${!this._status}>${this._status}</p>
      <input
        class="template-file"
        type="file"
        accept=".bonk,.yaml,.yml,application/x-bonk,application/x-yaml,text/yaml"
        hidden
        @change=${(event) => this._import(event)}
      />
    `;
  }
}

customElements.define("template-picker", TemplatePicker);
