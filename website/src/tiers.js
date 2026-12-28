import gameData from "../../shared/game_data.json" with { type: "json" };

export const MAP_COLORS = { Forest: "93, 206, 106", Desert: "230, 193, 74", Graveyard: "176, 140, 220" };

export const MAP_TIERS = Object.fromEntries(Object.entries(gameData.progressive_tiers).map(([map, count]) =>
  [map, count === 1 ? [map] : Array.from({ length: count }, (_, i) => `${map} ${i + 1}`)]));
export const tiers = Object.values(MAP_TIERS).flat();
export const TIER_COLORS = Object.fromEntries(
  Object.entries(MAP_TIERS).flatMap(([map, names]) => names.map(name => [name, MAP_COLORS[map]])),
);
