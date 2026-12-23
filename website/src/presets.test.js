import assert from "node:assert/strict";
import test from "node:test";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { isItemName } from "./item-names.js";
import { defaults } from "./quest-difficulty.js";
import { difficultyPresets, presetGroups } from "./presets.js";

const presets = presetGroups.flatMap(group => group.templates);
const [intro, easy, medium, hard, megabonk] = difficultyPresets.map(preset => preset.settings);

test("the five difficulties run from the introduction to the untimed MEGABONK challenge", () => {
  assert.deepEqual(presets.map(preset => preset.title), ["Welcome to Bonk", "Easy", "Medium", "Hard", "MEGABONK"]);
  assert.deepEqual(presets.map(preset => preset.time), ["~1 h", "~2–3 h", "~8–12 h", "~14–22 h", "? h"]);
  assert.ok(presets.every(preset => preset.credit === "Dovahkiin1307" && preset.description));
});

test("built-in presets have usable rosters, items and quest assignments", () => {
  for (const { title, settings: slot } of presets) {
    const roster = slot.enabled_characters;
    assert.ok(roster.length && roster.every(id => gameData.characters.includes(id)), title);
    assert.ok(slot.starting_characters.every(id => roster.includes(id)), title);
    assert.ok(Object.keys(slot.forced_items).every(isItemName), title);
    for (const quest of slot.quests) {
      assert.ok(quest.kind in defaults.kinds, title);
      if (quest.scope !== "character") continue;
      assert.ok(quest.characters.every(id => roster.includes(id)), title);
      assert.ok(quest.character_count > 0 && quest.character_count <= quest.characters.length, title);
    }
  }
});

test("Welcome to Bonk and Long Easy finish on character unlocks alone", () => {
  for (const slot of [intro, easy]) {
    assert.equal(slot.goal_characters, "amount");
    assert.equal(slot.goal_track, "off");
    assert.equal(slot.goal_stage_mode, "off");
    assert.equal(slot.goal_win_mode, "off");
    assert.equal(slot.goal_level_mode, "off");
    assert.equal(slot.character_completion, "quests");
    assert.equal(slot.traps.length, 0);
  }
  assert.equal(intro.enabled_characters.length, 10);
  assert.equal(intro.goal_character_amount, 10);
  assert.equal(intro.chest_silver_formula, "0");
  assert.equal(intro.character_completion_quests, 50);
  assert.deepEqual(easy.enabled_characters, gameData.characters);
  assert.equal(easy.goal_character_amount, 13);
  assert.equal(easy.character_completion_quests, 67);
  assert.equal(easy.quests.length, 50);
});

test("Medium through MEGABONK require a win with every character and escalate tier goals and traps", () => {
  for (const [slot, tier, copies] of [[medium, 2, 20], [hard, 3, 40], [megabonk, 3, 60]]) {
    assert.deepEqual(slot.enabled_characters, gameData.characters);
    assert.equal(slot.goal_characters, "all");
    assert.equal(slot.goal_win_mode, "per_character");
    assert.ok(gameData.characters.every(id => slot.goal_wins[id] === 1));
    assert.equal(slot.goal_stage_mode, "per_tier");
    assert.equal(slot["goal_forest_tier_" + tier], 5);
    assert.equal(slot["goal_desert_tier_" + tier], 5);
    assert.equal(slot.goal_graveyard_wins, slot === megabonk ? 5 : 0);
    assert.equal(new Set(slot.traps.map(trap => trap.id)).size, 13);
    assert.ok(slot.traps.every(trap => trap.count === copies));
  }
  assert.equal(megabonk.max_weapon_slots, 2);
  assert.equal(megabonk.max_tome_slots, 2);
});
