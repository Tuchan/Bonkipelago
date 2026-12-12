import test from "node:test";
import assert from "node:assert/strict";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { defaults } from "./quest-difficulty.js";
import { everyQuest } from "./every-quest.js";

for (const scope of ["global", "character"]) {
  test(`Every Quest covers all quest types and targets in ${scope}`, () => {
    const quests = everyQuest.settings.quests.filter((quest) => quest.scope === scope);
    assert.deepEqual(new Set(quests.map((quest) => quest.kind)), new Set(Object.keys(defaults.kinds)));
    const targets = (kind, key) => quests.filter((quest) => quest.kind === kind).flatMap((quest) => quest[key] ?? []);
    assert.deepEqual(targets("kill", "enemy"), ["any", ...gameData.enemies]);
    assert.deepEqual(targets("weapon_level", "weapon"), gameData.weapons);
    assert.deepEqual(targets("tome_level", "tome"), gameData.tomes);
    assert.deepEqual(targets("blow_microwave", "rarities"), gameData.interactables.microwave_tiers);
    assert.deepEqual(targets("complete_tier", "tiers").map((tier) => tier.replace(/ \d+$/, "")), Object.keys(gameData.progressive_tiers));
  });
}
