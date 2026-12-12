import gameData from "../../shared/game_data.json" with { type: "json" };

function questsFor(scope) {
  const objectives = [
    { kind: "open_chest", count: 1 },
    { kind: "break_pot", count: 1 },
    { kind: "charge_shrine", count: 1 },
    { kind: "greed_shrines", live: false },
    ...gameData.interactables.microwave_tiers.map((rarity) => ({
      kind: "blow_microwave", count: 1, rarities: [rarity],
    })),
    { kind: "survive_swarm", seconds: 60 },
    { kind: "complete_tier", rule: "any" },
    ...Object.entries(gameData.progressive_tiers).map(([map, count]) => ({
      kind: "complete_tier", rule: "any", tiers: [count === 1 ? map : `${map} 1`],
    })),
    { kind: "character_level", level: 2 },
    { kind: "run_level", level: 10 },
    { kind: "kill", enemy: "any", count: 10 },
    { kind: "kill", enemies: ["Skeleton", "Goblin"], count: 5 },
    ...gameData.enemies.map((enemy) => ({ kind: "kill", enemy, count: 1 })),
    { kind: "weapon_kill", weapon: "Sword", enemy: "any", count: 10 },
    ...gameData.weapons.map((weapon) => ({ kind: "weapon_level", weapon, level: 2 })),
    ...gameData.tomes.map((tome) => ({ kind: "tome_level", tome, level: 2 })),
  ];
  return objectives.map((objective) => ({ scope, ...objective }));
}

export const everyQuest = {
  title: "Every Quest",
  credit: "",
  description: "Preview every quest type in Global and Per Character, including every enemy, weapon, tome, map and microwave rarity. Each character gets the full list.",
  settings: {
    goal_characters: "off",
    goal_stage_mode: "overall",
    goal_stage_wins: 1,
    goal_win_mode: "off",
    goal_level_mode: "off",
    quests: [...questsFor("global"), ...questsFor("character")],
  },
};
