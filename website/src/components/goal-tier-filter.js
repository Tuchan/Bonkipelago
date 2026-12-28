import { LitElement, html } from "lit";
import { filterButton } from "../button-text.js";
import { WIN_TIER_WARNINGS } from "../goal-options.js";
import { refreshButtons } from "../site-shell.js";
import { tiers, TIER_COLORS } from "../tiers.js";

class GoalTierFilter extends LitElement {
  static properties = {
    kind: { type: String },
    selected: { attribute: false },
  };

  constructor() {
    super();
    this.selected = tiers;
  }

  createRenderRoot() {
    return this;
  }

  updated() {
    refreshButtons(this);
  }

  toggle(tier) {
    const picked = new Set(this.selected);
    if (picked.has(tier)) picked.delete(tier);
    else picked.add(tier);
    this.selected = tiers.filter(name => picked.has(name));
    this.dispatchEvent(new CustomEvent("bonk-change", { bubbles: true, detail: this.selected }));
  }

  render() {
    return html`
      <div class="goal-tier-filter">
        <span>Count wins on</span>
        <div class="quest-tiers-picks">
          ${tiers.map(tier => filterButton(tier, this.selected.includes(tier), () => this.toggle(tier), TIER_COLORS[tier]))}
        </div>
      </div>
      <p class="starting-warning" role="alert" ?hidden=${this.selected.length > 0}>${WIN_TIER_WARNINGS[this.kind]}</p>
    `;
  }
}

customElements.define("goal-tier-filter", GoalTierFilter);
