import assert from "node:assert/strict";
import test from "node:test";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { planSlot } from "./slot-plan.js";
import { presetGroups } from "./presets.js";
import { tiers } from "./tiers.js";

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

for (const { templates } of presetGroups) {
  for (const { title, settings: preset } of templates) {
    test(`${title} can place the full item pool at both ends of its ranges`, t => {
      const input = settings({
        tumbleweed_unlock: true,
        ...preset,
        powerups: { ...gameData.powerups, ...preset.powerups },
      });
      for (const [key, value] of Object.entries(input)) {
        if (typeof value === "boolean") input[key] = String(value);
      }
      const random = t.mock.method(Math, "random", () => 0);
      checkFit(planSlot(input).summary);
      checkFit(planSlot(input, true).summary);
      random.mock.mockImplementation(() => 0.999999);
      checkFit(planSlot(input, true).summary);
    });
  }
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

test("roster controls both sides of the pool and preserves the capacity of random rolls", () => {
  const roster = ["SirOofie", "TonyMcZoom", "Amog", "Ninja", "Vlad"];
  const input = settings({
    enabled_characters: roster,
    quests: [
      { scope: "character", character_count: 21, characters: gameData.characters },
      { scope: "character", characters: ["Fox", "Ninja", "Vlad"], ranges: { characterCount: [1, 21] }, progression: "exclude" },
      { scope: "global" },
    ],
    ranges: { chest_locations: [1, 60], starting_character_count: [1, 21] },
  });
  const preview = planSlot(input);
  assert.deepEqual(preview.settings.starting_characters, roster);
  assert.equal(preview.summary.locations.chests, 300);
  assert.equal(preview.summary.locations.quests, 8);
  assert.equal(preview.questParts.excluded, 2);
  assert.equal(preview.summary.items.progression, planSlot(settings()).summary.items.progression - 20);
  for (let i = 0; i < 30; i++) {
    const { summary, settings: slot } = planSlot(input, true);
    checkFit(summary);
    assert.ok(slot.starting_character_count <= roster.length);
    assert.deepEqual(slot.quests[1].characters, ["Ninja", "Vlad"]);
    assert.ok(slot.quests[1].characterCount <= 2);
    assert.equal(summary.locations.total, slot.chest_locations * roster.length + 6 + slot.quests[1].characterCount);
  }
  assert.equal(input.quests[0].character_count, 21);
});

test("shortages leave the selected characters and location counts unchanged", () => {
  for (const size of [1, 2, 6, 12]) {
    const roster = gameData.characters.slice(-size);
    for (const [chests, shop] of [[12, 0], [0, 10], [4, 8]]) {
      const input = settings({ enabled_characters: roster, chest_locations: chests, shop_locations: shop });
      const original = structuredClone(input);
      for (const randomize of [false, true]) {
        const { summary, settings: slot } = planSlot(input, randomize);
        assert.match(summary.warnings.join(" "), /more checks/);
        assert.deepEqual(slot.enabled_characters, original.enabled_characters);
        assert.equal(slot.chest_locations, chests);
        assert.equal(slot.shop_locations, shop);
        assert.equal(summary.locations.total, size * chests + shop);
      }
      assert.deepEqual(input, original);
    }
  }
});

test("insufficient location ranges block export at the player's upper limits", () => {
  const ranges = { chest_locations: [1, 12], shop_locations: [0, 1] };
  const input = settings({ enabled_characters: gameData.characters.slice(-6), ranges });
  const { summary, settings: slot } = planSlot(input, true);
  assert.match(summary.warnings.join(" "), /more checks/);
  assert.equal(slot.chest_locations, 12);
  assert.equal(slot.shop_locations, 1);
  assert.deepEqual(input.ranges, { chest_locations: [1, 12], shop_locations: [0, 1] });
});

test("cosmetic pools independently block forced items and keep the same checks", () => {
  const skin = `Skin - ${gameData.names.skins[gameData.skins.Fox[1]]}`;
  const hat = `Hat - ${gameData.names.hats[gameData.hats[0]]}`;
  for (const randomize of [false, true]) {
    const original = planSlot(settings({ forced_items: { [skin]: 1, [hat]: 1 } }), randomize);
    checkFit(original.summary);
    for (const [options, blocked, allowed, message] of [
      [{ skins_in_pool: "false" }, skin, hat, /Skins in Item Pool/],
      [{ hats_in_pool: false }, hat, skin, /Hats in Item Pool/],
    ]) {
      const off = planSlot(settings({ ...options, forced_items: { [allowed]: 1 } }), randomize);
      checkFit(off.summary);
      assert.deepEqual(off.summary.items, original.summary.items);
      assert.deepEqual(off.summary.locations, original.summary.locations);
      const conflict = planSlot(settings({ ...options, forced_items: { [blocked]: 1 } }), randomize);
      assert.match(conflict.summary.warnings.join(" "), message);
    }
    const both = planSlot(settings({
      skins_in_pool: false, hats_in_pool: "false", forced_items: { [skin]: 1, [hat]: 1 },
    }), randomize);
    assert.match(both.summary.warnings.join(" "), /Skins in Item Pool/);
    assert.match(both.summary.warnings.join(" "), /Hats in Item Pool/);
  }
});

test("empty character selections and grants for disabled characters block export", () => {
  const roster = gameData.characters.slice(1);
  const skin = gameData.names.skins[gameData.skins.Fox[1]];
  for (const [extra, message] of [
    [{ enabled_characters: [] }, /Enable at least one/],
    [{ starting_characters: ["Fox"] }, /starting characters/],
    [{ goal_characters: "specific", goal_character_list: ["Fox"] }, /specific character goal/],
    [{ quests: [{ scope: "character", characters: ["Fox"] }] }, /per-character quest/],
    [{ forced_items: { "Character - Fox": 1 } }, /Forced Items/],
    [{ forced_items: { [`Skin - ${skin}`]: 1 } }, /Forced Items/],
  ]) {
    const input = settings({ enabled_characters: roster, ...extra });
    for (const randomize of [false, true]) {
      const plan = planSlot(input, randomize);
      assert.match(plan.summary.warnings.join(" "), message);
    }
  }
});

test("a forced chest upgrade needs a usable step even on the lowest roll", t => {
  t.mock.method(Math, "random", () => 0);
  const input = settings({ archipelago_chests: 0, forced_items: { "Shop - Archipelago Chest": 1 } });
  for (const randomize of [false, true]) {
    assert.match(planSlot(input, randomize).summary.warnings.join(" "), /upgrade step/);
  }
  input.ranges = { archipelago_chests: [0, 3], chest_upgrade_steps: [0, 3] };
  const base = planSlot(input, true);
  checkFit(base.summary);
  assert.equal(base.settings.archipelago_chests, 1);
  delete input.ranges.archipelago_chests;
  input.ranges.chest_upgrade_chests = [0, 2];
  const upgrade = planSlot(input, true);
  checkFit(upgrade.summary);
  assert.equal(upgrade.settings.archipelago_chests, 0);
  assert.equal(upgrade.settings.chest_upgrade_steps, 1);
  assert.equal(upgrade.settings.chest_upgrade_chests, 1);
});

test("Desert grave encounters require Calcium unless another enemy or tier works", () => {
  const roster = gameData.characters.filter(id => id !== "Calcium");
  for (const kind of ["kill", "weapon_kill"]) {
    const quest = { scope: "global", kind, enemy: "Ghost", tiers: ["Desert 2", "Desert 3"] };
    const plan = (q, enabled_characters = roster) => planSlot(settings({ quests: [q], enabled_characters }));
    assert.match(plan(quest).summary.warnings.join(" "), /Enable Calcium/);
    checkFit(plan(quest, gameData.characters).summary);
    checkFit(plan({ ...quest, tiers: ["Desert 2", "Graveyard"] }).summary);
    checkFit(plan({ ...quest, enemies: ["Ghost", "MinibossScorpion"] }).summary);
    assert.match(plan({ ...quest, tiers: ["Forest 1"] }).summary.warnings.join(" "), /do not spawn/);
    const assigned = { ...quest, scope: "character", characters: ["Calcium", "Fox"], character_count: 1 };
    assert.match(plan(assigned, gameData.characters).summary.warnings.join(" "), /Calcium only/);
    checkFit(plan({ ...assigned, characters: ["Calcium"] }, gameData.characters).summary);
  }
});

test("an upgrade cannot depend on a quest assigned only to a locked character", t => {
  t.mock.method(Math, "random", () => 0);
  const quest = { scope: "character", kind: "kill", enemy: "any", tiers: ["Forest 1"], characters: ["Calcium"] };
  const input = settings({ starting_characters: ["Fox"], quests: [quest], archipelago_chests: 0, chest_upgrade_steps: 1 });
  for (const randomize of [false, true]) {
    assert.match(planSlot(input, randomize).summary.warnings.join(" "), /starting character/);
    checkFit(planSlot({ ...input, forced_items: { "Character - Calcium": 1 } }, randomize).summary);
    checkFit(planSlot({ ...input, starting_characters: ["Calcium"] }, randomize).summary);
    checkFit(planSlot({ ...input, shop_locations: 1 }, randomize).summary);
  }
  const randomized = ranges => planSlot({ ...input, ranges }, true);
  assert.equal(randomized({ archipelago_chests: [0, 3] }).settings.archipelago_chests, 1);
  assert.equal(randomized({ shop_locations: [0, 3] }).settings.shop_locations, 1);
  quest.characters.push("Fox");
  quest.ranges = { characterCount: [1, 2] };
  assert.equal(randomized({}).settings.quests[0].characterCount, 2);
  quest.tiers = ["Desert 1"];
  assert.match(planSlot(input).summary.warnings.join(" "), /starting character/);
});

test("choosing winners during play and assigning a tier both promote tomes", () => {
  const base = planSlot(settings()).summary;
  for (const goals of [
    { goal_win_mode: "any_characters", goal_win_size: 5, goal_win_target: 2 },
    { goal_tier_mode: "on", goal_tier_wins: { "Forest 3": { Calcium: 2 } } },
  ]) {
    const plan = planSlot(settings(goals));
    checkFit(plan.summary);
    assert.ok(plan.summary.items.progression > base.items.progression);
  }
});

test("character tier wins respect roster, independent ranges, and the off switch", () => {
  const input = settings({
    goal_tier_mode: "on",
    goal_tier_wins: { "Forest 1": { Vlad: 2, Calcium: 0 }, "Desert 3": { Vlad: 4, Calcium: 5 } },
    ranges: { "goal_tier_wins.Forest 1.Vlad": [3, 3] },
    enabled_characters: gameData.characters.filter(name => name !== "Calcium"),
  });
  const result = planSlot(input, true);
  checkFit(result.summary);
  assert.deepEqual(result.settings.goal_tier_wins, { "Forest 1": { Vlad: 3 }, "Desert 3": { Vlad: 4 } });
  assert.equal(input.goal_tier_wins["Desert 3"].Calcium, 5);
  assert.deepEqual(planSlot({ ...input, goal_tier_mode: "off" }).settings.goal_tier_wins, {});
  const empty = planSlot({ ...input, goal_tier_wins: { "Forest 3": { Calcium: 5 } } });
  assert.match(empty.summary.warnings.join(" "), /Character Wins by Tier/);
});

test("one win per character checks each active target against the roster, including ranges", () => {
  const base = settings({
    goal_stage_mode: "total", goal_stage_tier: ["Forest 1", "Desert 1"], goal_stage_wins: 5, goal_stage_unique: "true",
    goal_forest_tier_1: 999,
  });
  checkFit(planSlot(base).summary);
  const rosterSize = gameData.characters.length;
  const large = { ...base, ranges: { goal_stage_wins: [1, rosterSize + 1] } };
  assert.match(planSlot(large, true).summary.warnings.join(" "), /One win per character/);
  checkFit(planSlot({ ...large, goal_stage_unique: "false" }).summary);
  checkFit(planSlot({ ...large, goal_stage_mode: "off" }).summary);
  for (const goal_stage_mode of ["overall", "per_tier"]) {
    assert.match(planSlot({ ...large, goal_stage_mode }).summary.warnings.join(" "), /One win per character/);
  }
  checkFit(planSlot({ ...large, goal_stage_mode: "per_tier",
    goal_forest_tier_1: rosterSize, goal_desert_tier_1: rosterSize }).summary);
});

test("empty win tier filters block each active mode until a tier is selected", () => {
  for (const [kind, modes, label] of [
    ["stage", ["total", "overall", "per_tier"], "stage wins"],
    ["win", ["any_characters", "each_character", "per_character", "random_group"], "character wins"],
  ]) {
    for (const mode of modes) {
      const key = `goal_${kind}_tier`;
      const input = settings({ [`goal_${kind}_mode`]: mode, [key]: [] });
      for (const randomize of [false, true]) {
        const plan = planSlot(input, randomize);
        assert.deepEqual(plan.summary.warnings, [`Select at least one tier for ${label}.`]);
        assert.deepEqual(plan.settings[key], []);
        const fixed = planSlot({ ...input, [key]: ["Forest 3"] }, randomize);
        checkFit(fixed.summary);
        assert.deepEqual(fixed.settings[key], ["Forest 3"]);
      }
    }
  }
});

test("turning off a goal with no tiers uses the export default without changing the draft", () => {
  const input = settings({ goal_stage_mode: "off", goal_stage_tier: [], goal_win_mode: "off", goal_win_tier: [] });
  const plan = planSlot(input, true);
  checkFit(plan.summary);
  assert.deepEqual(plan.settings.goal_stage_tier, tiers);
  assert.deepEqual(plan.settings.goal_win_tier, tiers);
  assert.deepEqual(input.goal_stage_tier, []);
  assert.deepEqual(input.goal_win_tier, []);
  const active = planSlot({ ...input, goal_stage_mode: "total", goal_win_mode: "any_characters" });
  assert.equal(active.summary.warnings.length, 2);
});

test("individual tier filters keep both fixed and random groups eligible for progression", () => {
  const base = planSlot(settings()).summary;
  for (const goal_win_mode of ["any_characters", "random_group", "per_character"]) {
    const input = settings({ goal_win_mode, goal_win_tier: "forest_3", goal_win_size: 5,
      goal_win_target: 1, goal_wins: { Fox: 1 } });
    const plan = planSlot(input, true);
    checkFit(plan.summary);
    assert.deepEqual(plan.settings.goal_win_tier, ["Forest 3"]);
    assert.ok(plan.summary.items.progression > base.items.progression);
  }
});

test("any character ranks leave win counts and combat progression unchanged", () => {
  const ranks = { goal_level_mode: "any_characters", goal_level_size: 5, goal_level_target: 20 };
  const base = planSlot(settings()).summary;
  const rankOnly = planSlot(settings(ranks), true);
  checkFit(rankOnly.summary);
  assert.equal(rankOnly.summary.items.progression, base.items.progression);
  const wins = { "Forest 3": { Calcium: 1, Fox: 5 }, "Desert 2": { Vlad: 3 } };
  const combined = planSlot(settings({ ...ranks, goal_tier_mode: "on", goal_tier_wins: wins,
    goal_stage_mode: "total", goal_stage_unique: "true", goal_stage_wins: 5 }), true);
  checkFit(combined.summary);
  assert.deepEqual(combined.settings.goal_tier_wins, wins);
});


test("deselected per-tier counters and dice do not affect stage limits or progression", () => {
  const input = settings({
    goal_stage_mode: "per_tier", goal_stage_unique: "true", goal_stage_tier: ["Desert 3", "Graveyard"],
    goal_forest_tier_1: 5, ranges: { goal_forest_tier_1: [1, 999] }, goal_win_tier: ["Forest 1"],
  });
  const plan = planSlot(input, true);
  checkFit(plan.summary);
  assert.equal(plan.summary.items.progression, planSlot(settings()).summary.items.progression);
  assert.equal(input.goal_forest_tier_1, 5);
  assert.deepEqual(plan.settings.goal_win_tier, ["Forest 1"]);
  const selected = planSlot({ ...input, goal_stage_tier: ["Forest 1"] });
  assert.match(selected.summary.warnings.join(" "), /One win per character/);
  assert.ok(selected.summary.items.progression > plan.summary.items.progression);
});
