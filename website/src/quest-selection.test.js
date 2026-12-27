import test from "node:test";
import assert from "node:assert/strict";
import { selectQuest } from "./quest-selection.js";

const items = [9, 3, 5, 1, 6].map(id => ({ id }));
const empty = { anchor: null, ids: new Set() };

test("plain clicks and modified clicks toggle one quest without losing other checks", () => {
  const first = selectQuest(items, empty, 3, {});
  const second = selectQuest(items, first, 1, {});
  assert.deepEqual(second.ids, new Set([3, 1]));
  assert.deepEqual(selectQuest(items, second, 1, {}).ids, new Set([3]));
  assert.deepEqual(selectQuest(items, second, 5, { ctrlKey: true }).ids, new Set([3, 1, 5]));
  assert.deepEqual(selectQuest(items, second, 3, { metaKey: true }).ids, new Set([1]));
  assert.deepEqual(selectQuest(items, second, 6, {}).ids, new Set([3, 1, 6]));
  assert.deepEqual(first.ids, new Set([3]));
});

test("Shift selects in display order and keeps the anchor when reversing direction", () => {
  const first = selectQuest(items, empty, 5, { shiftKey: true });
  const forward = selectQuest(items, first, 6, { shiftKey: true });
  assert.deepEqual(forward.ids, new Set([5, 1, 6]));
  const reverse = selectQuest(items, forward, 9, { shiftKey: true });
  assert.deepEqual(reverse.ids, new Set([9, 3, 5]));
  assert.deepEqual(selectQuest(items, reverse, 3, { shiftKey: true }).ids, new Set([3, 5]));
});

test("Ctrl or Cmd with Shift adds a range to disjoint selections", () => {
  const first = selectQuest(items, empty, 9, {});
  const next = selectQuest(items, first, 6, { ctrlKey: true });
  for (const modifier of ["ctrlKey", "metaKey"]) {
    const range = selectQuest(items, next, 5, { [modifier]: true, shiftKey: true });
    assert.deepEqual(range.ids, new Set([9, 5, 1, 6]));
  }
});

test("toggling a quest after Shift preserves the rest of the range", () => {
  const start = selectQuest(items, empty, 3, {});
  const range = selectQuest(items, start, 6, { shiftKey: true });
  const removed = selectQuest(items, range, 5, {});
  assert.deepEqual(removed.ids, new Set([3, 1, 6]));
  const added = selectQuest(items, removed, 9, {});
  assert.deepEqual(added.ids, new Set([9, 3, 1, 6]));
});
