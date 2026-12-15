import { test } from "node:test";
import assert from "node:assert/strict";
import { settingsFromYaml } from "./yaml-settings.js";

test("currency filler settings survive YAML import", () => {
  const imported = settingsFromYaml(`name: Test\nMegabonk:\n  reward_chest: 2\n  reward_gold: 3\n  reward_gold_mode: chest_price\n  reward_gold_percent: 50\n  reward_gold_amount: 250\n  reward_gold_variance: 20\n  reward_silver: 4\n  reward_silver_mode: fixed\n  reward_silver_amount: 75\n  reward_silver_variance: 10\n`);
  const settings = imported.settings;
  assert.equal(settings.reward_chest, 2);
  assert.equal(settings.reward_gold, 3);
  assert.equal(settings.reward_gold_mode, "chest_price");
  assert.equal(settings.reward_gold_percent, 50);
  assert.equal(settings.reward_gold_amount, 250);
  assert.equal(settings.reward_gold_variance, 20);
  assert.equal(settings.reward_silver, 4);
  assert.equal(settings.reward_silver_mode, "fixed");
  assert.equal(settings.reward_silver_amount, 75);
  assert.equal(settings.reward_silver_variance, 10);
});
