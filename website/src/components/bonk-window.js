import { LitElement, html } from "lit";
import { stylesCssHref } from "../styles-href.js";

export class BonkWindow extends LitElement {
  static properties = {
    heading: { type: String },
  };

  constructor() {
    super();
    this.heading = "";
  }

  render() {
    return html`
      <link rel="stylesheet" href=${stylesCssHref} />
      <div class="window-container">
        <div class="frame window-header">
          <span class="header-text">${this.heading}</span>
        </div>
        <div class="frame window">
          <slot></slot>
        </div>
      </div>
    `;
  }
}

customElements.define("bonk-window", BonkWindow);