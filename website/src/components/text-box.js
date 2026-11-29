import { LitElement, html } from "lit";

export class TextBox extends LitElement {
  static properties = {
    placeholder: { type: String },
    value: { type: String },
    readonly: { type: Boolean },
    label: { type: String },
  };

  constructor() {
    super();
    this.placeholder = "";
    this.value = "";
    this.readonly = false;
    this.label = "";
  }

  createRenderRoot() {
    return this;
  }

  _onInput(e) {
    this.value = e.target.value;
  }

  render() {
    return html`
      <div class="field-shell">
        <input
          class="field-input"
          type="text"
          aria-label=${this.label || this.getAttribute("aria-label") || this.previousElementSibling?.textContent?.trim() || this.placeholder || "Text"}
          spellcheck="false"
          autocomplete="off"
          placeholder=${this.placeholder}
          .value=${this.value}
          ?readonly=${this.readonly}
          @input=${this._onInput}
        />
      </div>
    `;
  }
}

customElements.define("text-box", TextBox);