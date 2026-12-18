import { html } from "lit";
import { buttonText } from "./button-text.js";

export function bulkButton(noun, full, toggle) {
  const label = full ? "Unselect all" : "Select all";
  return html`
    <button
      type="button"
      class="starting-rarity starting-bulk"
      aria-label=${`${label} ${noun}`}
      @click=${toggle}
    >
      ${buttonText(label)}
    </button>
  `;
}

export function pickButton(entry, selected, icons, toggle) {
  const on = selected.has(entry.id);
  return html`
    <button
      type="button"
      class="starting-pick ${on ? "is-on" : ""}"
      aria-pressed=${on ? "true" : "false"}
      aria-label=${entry.label}
      @click=${() => toggle(entry.id)}
    >
      <span class="starting-pick-square">
        <img src="${icons}/${entry.id}.png" alt="" />
        <span class="starting-pick-frame" aria-hidden="true"></span>
      </span>
      <span class="starting-pick-name">${entry.label}</span>
    </button>
  `;
}

export function characterGrid(label, characters, selected, toggle) {
  return html`
    <div class="starting-grid character-grid" role="group" aria-label=${label}>
      ${characters.map(entry => pickButton(entry, selected, "assets/characters", toggle))}
    </div>
  `;
}
