import { LitElement, html } from "lit";

export class BonkToggle extends LitElement {
  static properties = {
    checked: { type: Boolean },
    disabled: { type: Boolean },
    label: { type: String },
    description: { type: String },
  };

  constructor() {
    super();
    this.checked = false;
    this.disabled = false;
    this.label = "";
    this.description = "";
  }

  createRenderRoot() {
    return this;
  }

  render() {
    return html`
      <button
        type="button"
        class="bonk-toggle-control"
        role="switch"
        aria-checked=${String(this.checked)}
        aria-label=${this.label}
        aria-description=${this.description}
        ?disabled=${this.disabled}
        @click=${() => {
          this.checked = !this.checked;
          this.dispatchEvent(new CustomEvent("bonk-change", {
            detail: this.checked, bubbles: true, composed: true,
          }));
        }}
      >
        <span class="bonk-toggle-track" aria-hidden="true"><span class="bonk-toggle-thumb"></span></span>
      </button>
    `;
  }
}

customElements.define("bonk-toggle", BonkToggle);