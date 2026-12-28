import assert from "node:assert/strict";
import test from "node:test";
import { characterGoalYaml, tierFilter } from "./goal-options.js";
import { settingsFromYaml } from "./yaml-settings.js";

function exported(kind, slot) {
  return settingsFromYaml("Megabonk:\n" + characterGoalYaml(kind, slot)).settings;
}

test("any characters exports only the count and target without drawing names", t => {
  const random = t.mock.method(Math, "random", () => 0);
  for (const kind of ["level", "win"]) {
    const prefix = `goal_${kind}`;
    const slot = {
      enabled_characters: ["Fox", "Ninja", "Vlad"],
      [prefix + "_mode"]: "any_characters",
      [prefix + "_size"]: 2,
      [prefix + "_target"]: 20,
      [prefix + "s"]: { Vlad: 5 },
    };
    assert.deepEqual(exported(kind, slot), {
      [prefix + "_mode"]: "any_characters",
      [prefix + "_size"]: 2,
      [prefix + "_target"]: 20,
    });
  }
  assert.equal(random.mock.calls.length, 0);
});

test("rank ranges respect the roster and only Random group assigns names", t => {
  t.mock.method(Math, "random", () => 0.99999);
  const slot = {
    enabled_characters: ["Fox", "Ninja", "Vlad"],
    goal_level_mode: "any_characters", goal_level_size: 2, goal_level_target: 10,
    goal_character_levels: 0, ranges: { goal_level_size: [1, 5], goal_level_target: [10, 20] },
  };
  assert.deepEqual(exported("level", slot), { goal_level_mode: "any_characters", goal_level_size: 3, goal_level_target: 20 });
  const random = exported("level", { ...slot, goal_level_mode: "random_group" });
  assert.equal(random.goal_level_mode, "per_character");
  assert.deepEqual(random.goal_levels, { Fox: 20, Ninja: 20, Vlad: 20 });
});

test("win tier selections accept old single values, default to every tier, and preserve subsets", () => {
  const all = ["Forest 1", "Forest 2", "Forest 3", "Desert 1", "Desert 2", "Desert 3", "Graveyard"];
  for (const value of ["any", "", undefined, all]) assert.deepEqual(tierFilter(value), all);
  assert.deepEqual(tierFilter("forest_3"), ["Forest 3"]);
  assert.deepEqual(tierFilter(["Desert 3", "forest_3", "Desert 3"]), ["Forest 3", "Desert 3"]);
  assert.deepEqual(tierFilter([]), []);
  for (const value of ["tier_3", ["Forest 4"], ["Forest 1", "Forest 4"]]) assert.throws(() => tierFilter(value));
});
