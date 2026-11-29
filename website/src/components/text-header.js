import { LitElement, html } from "lit";

export class TextHeader extends LitElement {
  static properties = {
    text: { type: String },
  };

  constructor() {
    super();
    this.text = "";
  }

  createRenderRoot() {
    return this;
  }

  render() {
    return html`<p class="blue-header">${this.text?.toUpperCase()}</p>`;
  }
}

customElements.define("text-header", TextHeader);