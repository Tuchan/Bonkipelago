import assert from "node:assert/strict";
import { existsSync } from "node:fs";
import test from "node:test";
import { completionRow, goalRows, locationRows, playRows } from "./finish-recap.js";
import { difficultyPresets } from "./presets.js";
import { tiers } from "./tiers.js";

const base = difficultyPresets[0].settings;
const goals = {
  enabled_characters: ["Fox", "SirOofie", "Vlad"],
  goal_stage_mode: "off", goal_win_mode: "off", goal_level_mode: "off",
};
const text = rows => rows.map(row => row.text).join(" ");
const byTarget = (rows, target) => rows.find(row => row.target === target);

test("unlock percentages round up and the two progress modes stay distinct", () => {
  const s = { ...goals, goal_characters: "percent", goal_character_percent: 50, goal_track: "separate", goal_checks: 40, goal_items: 80 };
  assert.match(text(goalRows(s)), /50%.*2 of 3.*40%.*80%/);
  const progress = text(goalRows({ ...s, goal_characters: "specific", goal_character_list: ["SirOofie", "Calcium"], goal_track: "progress", goal_progress: 65 }));
  assert.match(progress, /Sir Oofie.*65%.*average/);
  assert.doesNotMatch(progress, /Calcium|40%|80%/);
});

test("stage goals keep pooled wins, each tier and individual counts separate", () => {
  const s = { ...goals, goal_stage_tier: ["Forest 3", "Desert 3"], goal_stage_wins: 5, goal_stage_unique: "true",
    goal_forest_tier_3: 2, goal_desert_tier_3: 0, goal_graveyard_wins: 33 };
  assert.match(text(goalRows({ ...s, goal_stage_mode: "total" })), /5 wins in total on Forest 3 or Desert 3.*once across/);
  assert.match(text(goalRows({ ...s, goal_stage_mode: "overall" })), /5 wins on each of these tiers - Forest 3 and Desert 3.*once per tier/);
  const per = text(goalRows({ ...s, goal_stage_mode: "per_tier" }));
  assert.match(per, /2 wins on Forest 3/);
  assert.doesNotMatch(per, /Desert|Graveyard/);
  assert.deepEqual(goalRows({ ...s, goal_stage_mode: "total", goal_stage_tier: [] }), []);
});

test("character choices, randomized groups and exact assignments use the active roster without rolling", t => {
  const random = t.mock.method(Math, "random", () => assert.fail("Recap rolled a value"));
  const s = { ...goals, goal_win_mode: "any_characters", goal_win_tier: ["Graveyard"], goal_win_size: 2, goal_win_target: 1,
    goal_level_mode: "random_group", goal_level_size: 1, goal_level_target: 20,
    goal_tier_mode: "on", goal_tier_wins: { "Forest 3": { Vlad: 2, Fox: 0, Calcium: 7 } },
    ranges: { "goal_tier_wins.Forest 3.Fox": [0, 3], goal_level_size: [2, 9] } };
  const recap = goalRows(s);
  assert.match(recap[0].text, /Choose any 2 characters.*1 win.*Graveyard/);
  assert.equal(recap[1].label, "Forest 3");
  assert.match(recap[1].text, /0-3 wins with Fox.*2 wins with Vlad/);
  assert.doesNotMatch(recap[1].text, /Calcium/);
  assert.match(recap[2].text, /2-3 characters at random.*export.*rank 20/);
  assert.equal(random.mock.calls.length, 0);
  const fixed = goalRows({ ...s, goal_tier_mode: "off", goal_win_mode: "each_character", goal_character_wins: 2,
    goal_level_mode: "per_character", goal_levels: { Fox: 0, SirOofie: 12 } });
  assert.equal(fixed.length, 2);
  assert.match(fixed[0].text, /2 wins with every enabled character/);
  assert.match(fixed[1].text, /rank 12 with Sir Oofie/);
});

test("inactive features stay out of the recap even with stored values and ranges", () => {
  const s = { ...base, character_completion: "off", shop_locations: 0, quests: [], item_stack_caps: "true",
    run_start_items: "false", death_link_deaths: 0, traps: [], powerups: {}, fogged_map: "off",
    ranges: { run_start_common: [3, 10], death_link_deaths: [1, 3] } };
  const rows = [...locationRows(s), ...playRows(s)];
  for (const id of ["shop-shop-checks", "quests-global", "quests-per-character", "run-item-stack-caps",
    "run-run-start-items", "death-link", "traps", "run-powerups", "start-fogged-map"]) assert.equal(byTarget(rows, id), undefined);
  const on = { ...s, item_stack_caps: "false", run_start_items: "true", run_start_item_timing: "once_per_run" };
  assert.match(text(playRows(on)), /stack limits are removed.*start of each run.*next run.*3-10 Common/);
  assert.match(text(playRows({ ...on, run_start_item_timing: "per_tier" })), /start of each tier.*immediately/);
});

test("starting collections list the actual portraits and item ids, including per-rarity choices", () => {
  const s = { ...base, starting_characters: ["Vlad", "Fox"], starting_character_count: 1,
    starting_item_mode: "rarity", starting_items: ["Clover", "Beacon"], starting_item_common: 1,
    starting_item_rare: 0, starting_item_epic: 0, starting_item_legendary: 0 };
  const rows = playRows(s);
  assert.deepEqual(byTarget(rows, "start-starting-characters").collection, { kind: "characters", ids: ["Vlad", "Fox"] });
  assert.deepEqual(rows.filter(row => row.target === "start-starting-items").map(row => row.collection.ids), [["Clover"]]);
});

test("Powerups keeps its heading icon separate from the selected drops", () => {
  const rows = playRows({ ...base, powerups: { haste: true, shield: true } });
  const row = byTarget(rows, "run-powerups");
  assert.equal(row.icon, "powerups/rage");
  assert.deepEqual(row.collection, { kind: "powerups", ids: ["haste", "shield"] });
});

test("Archipelago chests use the rainbow chest icon with and without checks", () => {
  for (const checks of [3, 0]) {
    const rows = locationRows({ ...base, archipelago_chests: 2, chest_locations: checks, quests: [] });
    assert.equal(byTarget(rows, "archipelago-chests").icon, "finish/ArchipelagoChest");
  }
});

test("optional character completion stays separate from win requirements and locations", () => {
  const s = { ...base, quests: [], character_completion: "both", character_completion_chests: 75,
    ranges: { character_completion_quests: [40, 60] } };
  const completion = completionRow(s);
  assert.equal(completion.target, "intro-character-completion");
  assert.match(completion.text, /40-60% of their assigned quests and 75% of their Archipelago chest checks/);
  assert.match(completion.note, /automatic release.*Finish in Unlocks/);
  assert.equal(byTarget([...goalRows(s), ...locationRows(s)], completion.target), undefined);
  assert.doesNotMatch(completionRow({ ...s, character_completion: "chests" }).text, /quests/);
  assert.doesNotMatch(completionRow({ ...s, character_completion: "quests" }).text, /chest/);
  assert.equal(completionRow({ ...s, character_completion: "off" }), null);
});

test("chest upgrades, shop checks and both quest scopes use distinct game textures", () => {
  const s = { ...base, chest_upgrade_steps: 1, chest_upgrade_chests: 1, shop_locations: 5,
    quests: [{ scope: "global" }, { scope: "character" }] };
  const rows = locationRows(s, () => "Open a chest");
  assert.equal(byTarget(rows, "archipelago-chests-upgrades").icon, "finish/psd_Chest");
  assert.equal(byTarget(rows, "shop-shop-checks").icon, "fillers/silver");
  assert.equal(byTarget(rows, "quests-global").icon, "finish/allQuests");
  assert.equal(byTarget(rows, "quests-per-character").icon, "finish/icon_question");
});

test("prices, objective assignments, map requirements and configured traps use the selected values", () => {
  const s = { ...base, shop_locations: 4, shop_names: "both", chest_locations: 3, chest_silver_prices: [0, 5, 10],
    map_gate: "progress_characters", map_desert_progress: 35, map_desert_characters: 3,
    quests: [{ scope: "character", characters: ["Fox", "Vlad"], character_count: 1, progression: "exclude", ranges: { count: [2, 5] } }],
    traps: [{ id: "slow_player", count: 2, speed: 60, duration: 12 }], ranges: { "trap.slow_player.count": [1, 5] } };
  const checks = locationRows(s, q => `Open ${q.count} chests`);
  assert.equal(byTarget(checks, "archipelago-chests").note, "Silver per chest, in order: 0 > 5 > 10.");
  assert.match(byTarget(checks, "shop-shop-checks").text, /4 one-time checks.*each item and who gets it/);
  assert.match(byTarget(checks, "quests-per-character").objectives[0], /Open 2 chests - Open 5 chests.*1 drawn from Fox and Vlad.*No progression/);
  const play = playRows(s);
  assert.match(byTarget(play, "maps").text, /35%.*3 unlocked characters/);
  assert.doesNotMatch(byTarget(play, "maps").text, /Desert tier item/);
  assert.deepEqual(byTarget(play, "traps").traps, [{ id: "slow_player", count: "1-5", effect: "Move at 60% speed for 12 seconds." }]);
});

test("all difficulty presets have complete summaries and available icons without modifying settings", () => {
  for (const { settings: s } of difficultyPresets) {
    const original = structuredClone(s);
    const rows = [...goalRows(s), completionRow(s), ...locationRows(s, q => q.kind), ...playRows(s)].filter(Boolean);
    assert.deepEqual(s, original);
    assert.doesNotMatch(JSON.stringify(rows), /undefined|NaN/);
    for (const row of rows) {
      const icons = row.collection ? row.collection.ids.map(id => row.collection.kind + "/" + id) : [];
      if (row.icon) icons.push(row.icon);
      for (const icon of icons) assert.ok(existsSync(new URL(`../public/assets/${icon}.png`, import.meta.url)), icon);
      for (const trap of row.traps ?? []) assert.ok(trap.effect, trap.id);
    }
    assert.equal(rows.reduce((n, row) => n + (row.objectives?.length ?? 0), 0), s.quests.length);
  }
});
