import assert from "node:assert/strict";
import test from "node:test";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { planSlot } from "./slot-plan.js";

function settings(overrides = {}) {
  return {
    chest_locations: 12, shop_locations: 0, archipelago_chests: 3,
    shop_refresh_max: 6, shop_skip_max: 6, shop_banish_max: 6,
    map_progression: "progressive_tiers", map_gate: "items",
    starting_weapon_slots: 2, max_weapon_slots: 4, starting_tome_slots: 2, max_tome_slots: 4,
    chest_upgrade_steps: 0, chest_upgrade_chests: 1, powerups: {}, traps: [], quests: [],
    fogged_map: "unlock", fog_steps: 5, forced_items: {},
    starting_characters: gameData.characters, starting_character_count: 1,
    starting_items: Object.keys(gameData.items), starting_item_count: 1,
    starting_item_common: 1, starting_item_rare: 0, starting_item_epic: 0, starting_item_legendary: 0,
    run_start_items: "true", run_start_common: 0, run_start_rare: 0, run_start_epic: 0, run_start_legendary: 0,
    reward_chest: 0, reward_moai: 0, reward_shrine: 0, reward_gold: 0, reward_silver: 0,
    ...overrides,
  };
}

function checkFit(summary) {
  assert.deepEqual(summary.warnings, []);
  assert.equal(summary.items.total, summary.locations.total);
  assert.ok(summary.open >= 0);
  assert.ok(summary.free >= 0);
}

test("base pool includes one starting item per rarity even with run starts disabled", () => {
  const { summary } = planSlot(settings({ run_start_items: "false" }));
  assert.equal(summary.items.useful, Object.keys(gameData.items).length - 1 + gameData.tomes.length + 4);
});

test("one feasible outcome among wide ranges is found even at either random extreme", t => {
  const free = planSlot(settings()).summary.free;
  const input = settings({
    reward_gold: 2, reward_silver: free - 5, traps: [{ id: "lose_money", count: 1 }],
    ranges: {
      chest_locations: [0, 12], shop_locations: [0, 3], shop_refresh_max: [6, 20],
      shop_skip_max: [6, 20], shop_banish_max: [6, 20], run_start_common: [0, 99],
      reward_gold: [5, 500], "trap.lose_money.count": [3, 999],
    },
  });
  const original = structuredClone(input);
  const random = t.mock.method(Math, "random", () => 0);
  checkFit(planSlot(input).summary);
  assert.equal(random.mock.callCount(), 0);
  for (const n of [0, 0.999999]) {
    random.mock.mockImplementation(() => n);
    const { settings: s, summary } = planSlot(input, true);
    checkFit(summary);
    assert.equal(summary.free, 0);
    assert.equal(s.chest_locations, 12);
    assert.equal(s.shop_locations, 3);
    assert.equal(s.reward_gold, 5);
    assert.equal(s.traps[0].count, 3);
    assert.equal(s.reward_silver, free - 5);
    assert.deepEqual([s.shop_refresh_max, s.shop_skip_max, s.shop_banish_max], [6, 6, 6]);
  }
  assert.deepEqual(input, original);
  input.reward_silver++;
  for (const randomize of [false, true]) {
    assert.match(planSlot(input, randomize).summary.warnings.join(" "), /1 more check/);
  }
});

test("excluded quests can hold traps and rewards while required items use open checks", () => {
  const free = planSlot(settings()).summary.free;
  const input = settings({
    quests: [
      { scope: "character", progression: "exclude", ranges: { characterCount: [1, 10] } },
      { scope: "character", progression: "allow", ranges: { characterCount: [1, 5] } },
    ],
    run_start_common: free + 5, reward_chest: 1,
    ranges: { reward_chest: [3, 100], run_start_common: [free + 5, 99] },
  });
  for (let i = 0; i < 30; i++) {
    const { summary, settings: s } = planSlot(input, true);
    checkFit(summary);
    assert.equal(summary.open, 0);
    assert.equal(s.quests[1].characterCount, 5);
    assert.ok(s.reward_chest >= 3 && s.reward_chest <= s.quests[0].characterCount);
  }
  input.ranges.run_start_common[0]++;
  assert.match(planSlot(input).summary.warnings.join(" "), /progression allowed/);
});

test("a forced item that can also be drawn at start only frees one check", t => {
  t.mock.method(Math, "random", () => 0);
  const free = planSlot(settings()).summary.free;
  const pool = Object.keys(gameData.items).filter(id => gameData.items[id] === "common").slice(0, 5);
  const forced = Object.fromEntries(pool.slice(0, 3).map(id => [`Item - ${gameData.names.items[id]}`, 1]));
  const input = settings({
    starting_items: pool, starting_item_mode: "rarity", forced_items: forced,
    ranges: { starting_item_common: [1, 5] }, reward_gold: free + 3,
  });
  const result = planSlot(input, true);
  checkFit(result.summary);
  assert.equal(result.settings.starting_item_common, 4);
  input.ranges.starting_item_common[1] = 3;
  assert.equal(planSlot(input).summary.free, -1);
});

test("forced copies, progressive slots and mixed counters keep their limits", () => {
  const input = settings({
    fogged_map: "progressive", reward_moai: 1, traps: [{ id: "slow_player", count: 3 }],
    forced_items: { "Shop - Weapon Slot": 1, "Shop - Refresh": 1, "Trap - Slow Player": 1 },
    ranges: {
      starting_character_count: [1, 5], starting_item_count: [2, 8],
      chest_locations: [1, 13], shop_locations: [0, 40],
      starting_weapon_slots: [2, 6], max_weapon_slots: [3, 5],
      starting_tome_slots: [1, 3], max_tome_slots: [4, 6],
      "forced.Shop - Refresh": [1, 5], "forced.Trap - Slow Player": [2, 6],
      shop_refresh_max: [1, 20], shop_skip_max: [1, 20], shop_banish_max: [1, 20],
      fog_steps: [2, 5], chest_upgrade_steps: [0, 20], run_start_rare: [0, 99],
      reward_moai: [1, 500], "trap.slow_player.count": [1, 999],
    },
  });
  for (let i = 0; i < 60; i++) {
    const { summary, settings: s } = planSlot(input, true);
    checkFit(summary);
    assert.ok(s.starting_weapon_slots <= s.max_weapon_slots);
    for (const [key, [min, max]] of Object.entries(input.ranges)) {
      let value = s[key];
      if (key.startsWith("forced.")) value = s.forced_items[key.slice(7)];
      if (key.startsWith("trap.")) value = s.traps[0].count;
      assert.ok(value >= min && value <= max, key);
    }
  }
});

test("random chest checks cannot depend on a zero spawn roll without a usable upgrade", t => {
  t.mock.method(Math, "random", () => 0);
  const input = settings({ ranges: { archipelago_chests: [0, 3], chest_upgrade_chests: [0, 2] } });
  assert.equal(planSlot(input, true).settings.archipelago_chests, 1);
  input.archipelago_chests = 0;
  delete input.ranges.archipelago_chests;
  assert.match(planSlot(input).summary.warnings.join(" "), /spawn chests/);
  input.ranges.chest_upgrade_steps = [0, 3];
  input.ranges.shop_locations = [0, 10];
  const result = planSlot(input, true);
  checkFit(result.summary);
  assert.equal(result.settings.chest_upgrade_chests, 1);
  assert.equal(result.settings.chest_upgrade_steps, 1);
  assert.equal(result.settings.shop_locations, 1);
});
