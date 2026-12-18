import test from "node:test";
import assert from "node:assert/strict";
import { DEFAULT_FORMULA, MAX_PRICE, pricingHelp } from "./chest-price.js";

test("Simple help uses the edited costs without changing the configured slots", () => {
  const slots = [7, 0, MAX_PRICE, 4];
  const help = pricingHelp(slots, DEFAULT_FORMULA, slots.length);
  assert.deepEqual(help.prices, [7, 0, MAX_PRICE]);
  assert.doesNotMatch(help.text, /prev|pow/);
  help.prices[0] = 8;
  assert.equal(slots[0], 7);
});

test("Advanced help starts at zero and carries the previous price forward", () => {
  const help = pricingHelp([], "prev + n + 4", 100);
  assert.deepEqual(help.prices, [4, 9, 15]);
  assert.match(help.text, /prev/);
  assert.deepEqual(pricingHelp([], DEFAULT_FORMULA, 12).prices, [0, 2, 5]);
});

test("the pricing example stops at the last configured check", () => {
  assert.deepEqual(pricingHelp([], DEFAULT_FORMULA, 0).prices, []);
  assert.deepEqual(pricingHelp([6], DEFAULT_FORMULA, 1).prices, [6]);
  assert.deepEqual(pricingHelp([], "2 + n", 2).prices, [2, 3]);
});

test("a broken formula identifies the failing chest without showing partial prices", () => {
  const help = pricingHelp([], "1 / (1 - n)", 3);
  assert.match(help.text, /chest 2.*Division by zero/);
  assert.deepEqual(help.prices, []);
  assert.ok(pricingHelp([], "a".repeat(500), 3).text.length < 100);
});
