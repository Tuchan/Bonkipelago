import { LitElement, html } from "lit";
import { buttonText } from "../button-text.js";

export class BonkButton extends LitElement {
  static properties = {
    label: { type: String },
    color: { type: String },
    variant: { type: String },
  };

  constructor() {
    super();
    this.label = "";
    this.color = "74, 186, 122";
    this.variant = "";
  }

  createRenderRoot() {
    return this;
  }

  render() {
    const cls = this.variant === "error" ? "btn-error" : "";
    return html`
      <button
        type="button"
        class=${cls}
        style=${`--button-color: ${this.color}`}
      >
        ${buttonText(this.label)}
      </button>
    `;
  }
}

customElements.define("bonk-button", BonkButton);