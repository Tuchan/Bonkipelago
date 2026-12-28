import { LitElement, html } from "lit";
import { filterButton } from "../button-text.js";
import { refreshButtons } from "../site-shell.js";
import { tiers, TIER_COLORS } from "../tiers.js";

class GoalTierFilter extends LitElement {
  static properties = {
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
    if (picked.has(tier)) {
      if (picked.size === 1) return;
      picked.delete(tier);
    } else {
      picked.add(tier);
    }
    this.selected = tiers.filter(name => picked.has(name));
    this.dispatchEvent(new CustomEvent("bonk-change", { bubbles: true, detail: this.selected }));
  }

  render() {
    return html`
      <div class="goal-tier-filter">
        <span>Count wins on</span>
        <div class="quest-tiers-picks">
          ${tiers.map(tier => filterButton(tier, this.selected.includes(tier), () => this.toggle(tier),
            TIER_COLORS[tier], this.selected.length === 1 && this.selected[0] === tier))}
        </div>
      </div>
    `;
  }
}

customElements.define("goal-tier-filter", GoalTierFilter);
