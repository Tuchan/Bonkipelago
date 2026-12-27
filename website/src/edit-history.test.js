import test from "node:test";
import assert from "node:assert/strict";
import { EditHistory, historyShortcut } from "./edit-history.js";

test("undo and redo follow edits across sections and keep compound actions together", () => {
  const history = new EditHistory();
  let quests = [];
  let count = 0;
  const questEdit = history.track(() => quests, value => quests = value);
  const countEdit = history.track(() => count, value => count = value);
  quests.push({ count: 10, tiers: new Set(["Forest 1"]) });
  questEdit();
  history.commit();
  count = 3;
  countEdit();
  history.commit();
  quests[0].tiers.clear();
  count = 5;
  questEdit();
  countEdit();
  history.commit();
  history.step("undo");
  assert.equal(count, 3);
  assert.deepEqual(quests[0].tiers, new Set(["Forest 1"]));
  history.step("undo");
  history.step("undo");
  assert.deepEqual(quests, []);
  assert.equal(count, 0);
  assert.equal(history.step("undo"), false);
  history.step("redo");
  history.step("redo");
  history.step("redo");
  assert.equal(count, 5);
  assert.deepEqual(quests[0].tiers, new Set());
});

test("a counter saves just the first and last values, including changes to its cap", () => {
  const history = new EditHistory();
  let start = 2;
  let cap = 4;
  const markStart = history.track(() => start, value => start = value);
  const markCap = history.track(() => cap, value => cap = value);
  for (const next of [3, 4, 5, 6, 5]) {
    start = next;
    markStart();
    cap = Math.max(start, cap);
    markCap();
  }
  assert.equal(history.hasChanges, true);
  assert.equal(history.past.length, 0);
  history.step("undo");
  assert.deepEqual([start, cap], [2, 4]);
  assert.equal(history.step("undo"), false);
  history.step("redo");
  assert.deepEqual([start, cap], [5, 6]);
});

test("returning to the original value preserves the oldest undo and an existing redo", () => {
  const history = new EditHistory(2);
  let count = 0;
  const mark = history.track(() => count, value => count = value);
  function change(value) {
    count = value;
    mark();
  }
  change(1);
  history.commit();
  change(2);
  history.commit();
  change(3);
  change(2);
  assert.equal(history.hasChanges, false);
  assert.equal(history.commit(), false);
  history.step("undo");
  history.step("undo");
  assert.equal(count, 0);
  change(1);
  change(0);
  assert.equal(history.step("redo"), true);
  assert.equal(count, 1);
  change(3);
  history.commit();
  assert.equal(history.step("redo"), false);
});

test("the last 100 edits survive repeated undo and redo without reading untouched controls", () => {
  const history = new EditHistory();
  let value = 0;
  let reads = 0;
  const mark = history.track(() => value, next => value = next);
  history.track(() => ++reads, () => {});
  for (let i = 1; i <= 105; i++) {
    value = i;
    mark();
    history.commit();
  }
  for (let i = 0; i < 100; i++) {
    assert.equal(history.step("undo"), true);
    mark();
    assert.equal(history.commit(), false);
  }
  assert.equal(history.step("undo"), false);
  assert.equal(value, 5);
  for (let i = 0; i < 100; i++) assert.equal(history.step("redo"), true);
  assert.equal(history.step("redo"), false);
  assert.equal(value, 105);
  assert.equal(reads, 1);
});

test("standard undo and redo chords respect modifiers and consumed events", () => {
  for (const modifier of ["ctrlKey", "metaKey"]) {
    assert.equal(historyShortcut({ key: "z", [modifier]: true }), "undo");
    assert.equal(historyShortcut({ key: "Z", shiftKey: true, [modifier]: true }), "redo");
  }
  assert.equal(historyShortcut({ key: "y", ctrlKey: true }), "redo");
  for (const flag of ["altKey", "isComposing", "defaultPrevented"]) {
    assert.equal(historyShortcut({ key: "z", ctrlKey: true, [flag]: true }), undefined);
  }
  assert.equal(historyShortcut({ key: "z" }), undefined);
});
