import { html } from "lit";

export function buttonText(label) {
  return html`<span class="text">${label}</span>`;
}

export function filterButton(label, on, click, color) {
  return html`
    <button type="button" class="quest-toggle"
      style=${`--button-color: ${on ? color : "118, 122, 118"}`}
      aria-pressed=${String(on)} @click=${click}>
      ${buttonText(label)}
    </button>
  `;
}
