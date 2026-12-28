import welcome from "./presets/welcome-to-bonk.json" with { type: "json" };
import easy from "./presets/easy.json" with { type: "json" };
import medium from "./presets/medium.json" with { type: "json" };
import hard from "./presets/hard.json" with { type: "json" };
import megabonk from "./presets/megabonk.json" with { type: "json" };

export const difficultyPresets = [
  { ...welcome, time: "~1 h" },
  { ...easy, time: "~2-3 h" },
  { ...medium, time: "~8-12 h" },
  { ...hard, time: "~14-22 h" },
  { ...megabonk, time: "? h" },
];

export const presetGroups = [
  { label: "Difficulty", layout: "difficulty", templates: difficultyPresets },
];
