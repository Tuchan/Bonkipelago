import assert from "node:assert/strict";
import test from "node:test";
import gameData from "../../shared/game_data.json" with { type: "json" };
import { canonicalItemName, isItemName } from "./item-names.js";
import { countQuestChecks, questCheckParts, summarizeSlot } from "./slot-summary.js";

function state(overrides = {}) {
  return {
    chestLocations: 12,
    shopLocations: 0,
    quests: 0,
    mapProgression: "progressive_tiers",
    mapGate: "items",
    shop: { refresh: 6, skip: 6, banish: 6 },
    weaponSlots: 2,
    tomeSlots: 2,
    chestUpgradeSteps: 0,
    powerups: Object.keys(gameData.powerups),
    shrine: "off",
    interactables: {},
    traps: [],
    rewards: {},
    runStart: {},
    fog: { mode: "unlock", steps: 5 },
    startingCharacters: 1,
    startingItems: 1,
    forced: {},
    ...overrides,
  };
}

test("quest checks follow the character count when a quest rolls fewer characters", () => {
  const quests = [
    { scope: "global", characterCount: 4 },
    { scope: "character", characterCount: 3 },
    { scope: "character" },
  ];
  const names = (quest) => (quest.scope === "character" ? ["Fox", "Calcium", "SirOofie", "Cl4nk"] : ["Global"]);
  assert.equal(countQuestChecks(quests, names), 1 + 3 + 4);
  assert.deepEqual(questCheckParts(quests, names), {
    total: 8,
    global: 1,
    excluded: 0,
    character: [
      { characters: 4, quests: 1 },
      { characters: 3, quests: 1 },
    ],
  });
  assert.equal(countQuestChecks([{ scope: "global", tiers: [] }], () => []), 0);
});

test("default checks put one item on every location", () => {
  const summary = summarizeSlot(state());
  assert.equal(summary.locations.chests, gameData.characters.length * 12);
  assert.equal(summary.locations.shop, 0);
  assert.equal(summary.locations.quests, 0);
  assert.equal(summary.locations.total, summary.locations.chests);
  assert.equal(summary.items.total, summary.locations.total);
  assert.equal(
    summary.items.progression + summary.items.useful + summary.items.traps + summary.items.filler,
    summary.items.total,
  );
  assert.equal(summary.items.traps, 0);
  assert.ok(summary.items.progression > 0);
  assert.ok(summary.items.useful > 0);
  assert.ok(summary.items.filler > 0);
  assert.deepEqual(summary.warnings, []);
});

test("quests, shop checks, and traps change the counts they own", () => {
  const base = summarizeSlot(state());
  const withQuest = summarizeSlot(state({ quests: 4, shopLocations: 6 }));
  assert.equal(withQuest.locations.quests, 4);
  assert.equal(withQuest.locations.shop, 6);
  assert.equal(withQuest.locations.total, base.locations.total + 10);
  assert.equal(withQuest.items.total, withQuest.locations.total);
  assert.equal(withQuest.items.progression, base.items.progression);
  assert.equal(withQuest.items.useful, base.items.useful);
  assert.equal(withQuest.items.filler, base.items.filler + 10);

  const fewerPowerups = summarizeSlot(state({ powerups: Object.keys(gameData.powerups).slice(1) }));
  assert.equal(fewerPowerups.items.useful, base.items.useful - 1);
  assert.equal(fewerPowerups.items.progression, base.items.progression);
  assert.equal(fewerPowerups.items.filler, base.items.filler + 1);

  const trapped = summarizeSlot(state({ traps: [{ name: "Lose Money", count: 4 }] }));
  assert.equal(trapped.items.traps, 4);
  assert.equal(trapped.items.filler, base.items.filler - 4);
  assert.equal(trapped.items.total, base.items.total);
});

test("map unlocks replace the progressive tier copies", () => {
  const progressive = summarizeSlot(state());
  const unlocks = summarizeSlot(state({ mapProgression: "map_unlocks" }));
  assert.equal(unlocks.items.progression, progressive.items.progression - 4);
  assert.equal(unlocks.items.total, progressive.items.total);
});

test("tumbleweed randomization adds one progression item", () => {
  const name = "Unlock - Tumbleweeds";
  const base = summarizeSlot(state());
  const enabled = summarizeSlot(state({ interactables: { tumbleweeds: true } }));
  const forced = summarizeSlot(state({ interactables: { tumbleweeds: true }, forced: { [name]: 1 } }));
  assert.ok(isItemName(name));
  assert.equal(enabled.items.progression, base.items.progression + 1);
  assert.equal(enabled.items.filler, base.items.filler - 1);
  assert.equal(forced.items.progression, base.items.progression);
});

test("a slot with no checks cannot hold the required items", () => {
  const summary = summarizeSlot(state({ chestLocations: 0 }));
  assert.equal(summary.locations.total, 0);
  assert.ok(summary.items.progression + summary.items.useful > summary.locations.total);
  assert.equal(summary.warnings.length, 1);
});

test("forced copies of a starting character stay out of the pool", () => {
  const names = gameData.characters.map((id) => `Character - ${gameData.names.characters[id]}`);
  const started = summarizeSlot(state({ startingCharacters: names.length, startingCharacterNames: names }));
  const forced = summarizeSlot(
    state({
      startingCharacters: names.length,
      startingCharacterNames: names,
      forced: { [names[0]]: 1 },
    }),
  );
  assert.equal(forced.items.progression, started.items.progression);
  assert.equal(forced.items.filler, started.items.filler);
});

test("tomes move from useful to progression when the goal needs them", () => {
  const base = summarizeSlot(state());
  const promoted = summarizeSlot(state({ questList: [{ kind: "tome_level" }] }));
  assert.equal(promoted.items.progression, base.items.progression + gameData.tomes.length);
  assert.equal(promoted.items.useful, base.items.useful - gameData.tomes.length);
  for (const stageMode of ["overall", "total"]) {
    const wins = summarizeSlot(state({ goal: { stageMode, stageWins: 1 } }));
    assert.equal(wins.items.useful, base.items.useful - gameData.tomes.length);
  }
});

test("the renamed slots and starting items are available for forced-item selection and counted once", () => {
  for (const [legacy, current] of [
    ["Starting Slot - Weapon", "Shop - Weapon Slot"],
    ["Starting Slot - Tome", "Shop - Tome Slot"],
    ...["Common", "Rare", "Epic", "Legendary"].map((rarity) => [`Starting Slot - ${rarity}`, `Starting Item - ${rarity}`]),
  ]) {
    assert.equal(canonicalItemName(legacy), current);
    assert.equal(isItemName(legacy), false);
    assert.equal(isItemName(current), true);
  }
  assert.equal(isItemName("Shop - Weapon Slots"), false);
  assert.equal(isItemName("Shop - Tome Slots"), false);
  const withItems = summarizeSlot(state({ runStart: { Common: 2 } }));
  const forced = summarizeSlot(state({
    runStart: { Common: 2 },
    forced: { "Shop - Weapon Slot": 1, "Shop - Tome Slot": 1, "Starting Item - Common": 1 },
  }));
  assert.equal(forced.items.progression, withItems.items.progression - 2);
  assert.equal(forced.items.useful, withItems.items.useful - 1);
});
