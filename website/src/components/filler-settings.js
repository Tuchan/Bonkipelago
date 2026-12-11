import { TrapSettings } from "./trap-settings.js";

const currencyFields = (amount) => [
  { key: "amount", label: "Amount", mild: amount, min: 0, max: 99999, mode: "fixed" },
  { key: "variance", label: "Variance", mild: 0, min: 0, max: 99999, mode: "fixed" },
  { key: "percent", label: "Chest price %", mild: 100, min: 0, max: 1000, mode: "chest_price" },
];
const FILLERS = [
  { id: "chest", label: "Free Chest", icon: "assets/fillers/chest.png", fields: [] },
  { id: "moai", label: "Free Moai", icon: "assets/fillers/moai.png", fields: [] },
  { id: "shrine", label: "Free Shrine", icon: "assets/fillers/shrine.png", fields: [] },
  { id: "gold", label: "Give Gold", icon: "assets/gold.png", fields: currencyFields(200), modes: true },
  { id: "silver", label: "Give Silver", icon: "assets/fillers/silver.png", fields: currencyFields(20), modes: true },
];

export class FillerSettings extends TrapSettings {
  get specs() { return FILLERS; }
  get maxCount() { return 500; }
}

customElements.define("filler-settings", FillerSettings);
