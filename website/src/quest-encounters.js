import enemyTiers from "../../APWorld/megabonk/data/enemy_tiers.json" with { type: "json" };

const desertGraveEnemies = new Set(["Ghost", "GreaterGhost", "GhostPurple", "GhostRed", "CalciumDad"]);

export function desertGrave(enemy, tier) {
  return (tier === "Desert 2" || tier === "Desert 3") && desertGraveEnemies.has(enemy);
}

export function enemiesOnTier(quest, tier) {
  const targets = quest.enemies?.length ? quest.enemies : [quest.enemy || "any"];
  return targets.filter(enemy => enemy === "any" || enemyTiers[enemy]?.includes(tier));
}

export function encounterWarning(quest, roster) {
  if (!["kill", "weapon_kill"].includes(quest.kind) || !quest.tiers?.length || quest.enemy === "none") return "";
  let calciumOnly = false;
  for (const tier of quest.tiers) {
    for (const enemy of enemiesOnTier(quest, tier)) {
      if (!desertGrave(enemy, tier)) return "";
      calciumOnly = true;
    }
  }
  if (!calciumOnly) return "The selected enemies do not spawn on these tiers. Change the enemies or tiers.";
  if (quest.scope === "character") {
    if (quest.characters.some(id => id !== "Calcium"))
      return "Only Calcium can fight these enemies at Desert graves. Assign this quest to Calcium only or include Graveyard.";
  } else if (!roster.includes("Calcium")) {
    return "Only Calcium can fight these enemies at Desert graves. Enable Calcium or include Graveyard.";
  }
  return "";
}
