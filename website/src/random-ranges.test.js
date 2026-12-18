import { test } from "node:test";
import assert from "node:assert/strict";
import { bounds, loadRanges, overlaps, randomGroup, ranges, rolled, slotPair, validRanges } from "./random-ranges.js";
import { branchTarget } from "./quest-targets.js";

test("presets preserve inclusive ranges and replacing a preset clears previous rolls", t => {
  const random = t.mock.method(Math, "random", () => 0);
  loadRanges({ starting_item_count: [5, 10] });
  const saved = JSON.stringify(ranges);
  assert.equal(rolled("starting_item_count", 1, 1, 84), 5);
  random.mock.mockImplementation(() => 0.999999);
  assert.equal(rolled("starting_item_count", 1, 1, 84), 10);
  assert.equal(JSON.stringify(ranges), saved);
  loadRanges(undefined);
  assert.equal(rolled("starting_item_count", 1, 1, 84), 1);
  loadRanges(JSON.parse(saved));
  assert.deepEqual(bounds("starting_item_count", 1, 1, 7), [5, 7]);
  loadRanges({});
});

test("rejects malformed, reversed and fractional range pairs", () => {
  const pairs = validRanges({ a: [5], b: [3, 2], c: [1, 2.5], d: ["1", 2], e: [-1, 0], f: [0, 0], "price.0": [1, 5] });
  assert.deepEqual(pairs, { f: [0, 0] });
});

test("a random goal selects distinct characters and one shared rank", () => {
  const roster = Array.from({ length: 21 }, (_, i) => String(i));
  for (const size of [5, 10, 21]) {
    const group = randomGroup(roster, size, 20);
    assert.deepEqual(Object.values(group), Array(size).fill(20));
    assert.ok(Object.keys(group).every(name => roster.includes(name)));
    assert.equal(roster.length, 21);
  }
});

test("overlapping slot limits only produce feasible pairs", () => {
  for (let i = 0; i < 100; i++) {
    const [start, max] = slotPair([2, 6], [3, 5]);
    assert.ok(start >= 2 && start <= max && max >= 3 && max <= 5);
  }
  assert.deepEqual(slotPair([4, 4], [1, 4]), [4, 4]);
});

test("quest copies keep independent ranges and collisions need overlap in every quantity", () => {
  const source = { ranges: { count: [2, 5], characterCount: [1, 3] } };
  const branch = branchTarget(source, "enemy", "Skeleton");
  branch.ranges.count[0] = 4;
  assert.deepEqual(source.ranges.count, [2, 5]);
  assert.ok(overlaps([[2, 5], [4, 8]], [[5, 9], [6, 6]]));
  assert.ok(!overlaps([[2, 5], [4, 8]], [[5, 9], [9, 10]]));
});
