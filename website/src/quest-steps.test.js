import test from "node:test";
import assert from "node:assert/strict";
import { existingTargets, stepPreview, createStepQuest, stepTarget, planSteps } from "./quest-steps.js";

const limits = { max: 20000, existing: [], remaining: 600, limit: 600 };

test("a 20-target sequence keeps the original and skips existing fixed and random targets", () => {
  const plan = planSteps({ start: 5, step: 5, count: 20 }, {
    ...limits, existing: [[5, 5], [12, 20], [95, 95]], remaining: 16,
  });
  assert.equal(plan.error, "");
  assert.deepEqual(plan.skipped, [5, 15, 20, 95]);
  assert.deepEqual(plan.values, [10, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 100]);
});

test("short previews include every target, including ones already covered", () => {
  assert.deepEqual(stepPreview([], []), []);
  assert.deepEqual(stepPreview([2, 4, 5, 6], [1, 3, 7]), [1, 2, 3, 4, 5, 6, 7]);
});

test("long previews abbreviate the middle without changing the quests to add", () => {
  const { values, skipped } = planSteps({ start: 1, step: 1, count: 100 }, {
    ...limits, existing: [[1, 1], [20, 25], [99, 99]],
  });
  assert.deepEqual(stepPreview(values, skipped), [1, 2, 3, null, 98, 99, 100]);
  assert.equal(values.length, 92);
  assert.deepEqual(skipped, [1, 20, 21, 22, 23, 24, 25, 99]);
  assert.deepEqual(stepPreview([10, 20, 30, 980, 990, 1000], []), [10, 20, null, 990, 1000]);
});

test("end values are inclusive without forcing an extra target off the progression", () => {
  const add = end => planSteps({ start: 10, step: 10, end }, limits).values;
  assert.deepEqual(add(10), [10]);
  assert.deepEqual(add(40), [10, 20, 30, 40]);
  assert.deepEqual(add(49), [10, 20, 30, 40]);
  const double = planSteps({ start: 2, step: 2, multiply: true, end: 64 }, limits);
  assert.deepEqual(double.values, [2, 4, 8, 16, 32, 64]);
});

test("fractional growth rounds each step and always advances", () => {
  const grow = step => planSteps({ start: 1, step, multiply: true, count: 7 }, limits).values;
  assert.deepEqual(grow(1.5), [1, 2, 3, 5, 8, 12, 18]);
  assert.deepEqual(grow(1.001), [1, 2, 3, 4, 5, 6, 7]);
});

test("invalid inputs, oversized sequences and a full list cannot commit partial batches", () => {
  for (const change of [
    { start: 0 }, { start: 1.1 }, { start: NaN }, { step: 0 }, { step: -1 }, { step: 1.2 },
    { multiply: true, step: 1 }, { multiply: true, step: Infinity }, { multiply: true, step: NaN },
    { count: 0 }, { count: 601 }, { end: 0 }, { end: 20001 }, { end: 20000 }, { end: NaN },
    { start: 20000 }, { start: 200, multiply: true, step: 12 },
  ]) {
    const plan = planSteps({ start: 1, step: 1, count: 3, ...change }, limits);
    assert.ok(plan.error);
    assert.deepEqual(plan.values, []);
  }
  const draft = { start: 1, step: 1, count: 3 };
  assert.match(planSteps(draft, { ...limits, remaining: 2 }).error, /2 quest slots/);
  assert.match(planSteps(draft, { ...limits, existing: [[1, 3]] }).error, /already/);
});

test("only matching objectives with overlapping secondary amounts block targets", () => {
  const rank = { key: "rank", intervals: [[10, 10], [2, 3]] };
  assert.deepEqual(existingTargets(rank, [
    rank,
    { key: "rank", intervals: [[15, 25], [3, 4]] },
    { key: "rank", intervals: [[30, 30], [4, 4]] },
    { key: "level", intervals: [[50, 50]] },
  ]), [[10, 10], [15, 25]]);
});

test("steps copy mutable filters and keep unrelated ranges independent", () => {
  const source = {
    id: 1, kind: "weapon_kill", count: 5, ranges: { count: [5, 10], characterCount: [1, 2] },
    tiers: new Set(["Forest 1"]), characters: new Set(["Fox", "Calcium"]), characterCount: 2,
    weapons: ["Sword", "Axe"], enemies: ["Skeleton", "Goblin"], count_mode: "per_target",
    progression: "exclude",
  };
  const sibling = createStepQuest(source, 15, 2);
  const changed = createStepQuest(source, 20, 3);
  changed.tiers.clear();
  changed.characters.delete("Fox");
  changed.weapons.pop();
  changed.enemies.push("Slime");
  changed.ranges.characterCount[0] = 2;
  assert.deepEqual(source.ranges, { count: [5, 10], characterCount: [1, 2] });
  assert.deepEqual(sibling, { ...source, count: 15, id: 2, ranges: { characterCount: [1, 2] } });
  assert.equal(sibling.tiers.size, 1);
  assert.equal(sibling.characters.size, 2);
  assert.equal(sibling.weapons.length, 2);
  assert.equal(sibling.enemies.length, 2);
});

test("only numeric objectives expose steps, with each editor's own cap", () => {
  const fields = {
    count: { kill: 2147483647, open_chest: 2147483647, break_pot: 2147483647, charge_shrine: 2147483647,
      weapon_kill: 20000, blow_microwave: 999 },
    level: { weapon_level: 99, tome_level: 99, character_level: 100, run_level: 999 },
    seconds: { survive_swarm: 3600 },
  };
  for (const [field, kinds] of Object.entries(fields)) {
    for (const [kind, max] of Object.entries(kinds)) {
      const target = stepTarget({ kind });
      assert.equal(target.field, field);
      assert.equal(target.max, max);
      const plan = planSteps({ start: max - 1, step: 1, count: 2 }, { ...limits, max });
      assert.deepEqual(plan.values, [max - 1, max]);
    }
  }
  for (const kind of ["open_chest", "break_pot", "charge_shrine"])
    assert.equal(stepTarget({ kind, all: true }), null);
  for (const kind of ["complete_tier", "greed_shrines"]) assert.equal(stepTarget({ kind }), null);
});
