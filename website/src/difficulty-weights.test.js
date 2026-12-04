import { test } from 'node:test';
import assert from 'node:assert/strict';
import { defaults, enemyDifficulty, questDifficulty } from './quest-difficulty.js';
import { importWeights } from './difficulty-weights.js';

const addedModifiers = ['all_open_chest', 'all_break_pot', 'all_charge_shrine', 'desert_grave_base', 'desert_grave_per_kill', 'run_level_acceleration', 'character_level_acceleration', 'character_rank_multiplier', 'microwave_common', 'microwave_rare', 'microwave_epic', 'microwave_legendary', 'microwave_rarity_scale'];
const version4Modifiers = ['equipment_level_acceleration', 'weapon_pot_copy'];
const version5Modifiers = ['interactable_extra_run'];
const version6Modifiers = ['weapon_unlock_step', 'tome_unlock_step'];

test('legacy saved weights are imported as linear without changing their scores', () => {
  const old = structuredClone(defaults); old.version = 1;
  for (const key of [...addedModifiers, ...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete old.modifiers[key];
  for (const spec of Object.values(old.enemies)) { delete spec.curve; delete spec.exponent; delete spec.reference; }
  old.enemies.Skeleton.per_unit = 2;
  const result = importWeights(old);
  assert.equal(result.version, 6);
  assert.equal(result.enemies.Skeleton.curve, 'linear');
  assert.equal(enemyDifficulty(result.enemies.Skeleton, 20), 50);
  assert.equal(old.version, 1);
});
test('version 2 imports preserve all-clear and desert route modifiers', () => {
  const old = structuredClone(defaults); old.version = 2;
  for (const key of [...addedModifiers, ...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete old.modifiers[key];
  old.modifiers.all = 17;
  const result = importWeights(old);
  assert.equal(result.version, 6);
  assert.equal(result.modifiers.all_open_chest, 17);
  assert.equal(result.modifiers.all_break_pot, 17);
  assert.equal(result.modifiers.desert_grave_per_kill, 0);
  assert.equal(result.modifiers.microwave_rarity_scale, 0);
});
test('version 3 imports retain the old equipment score', () => {
  const old = structuredClone(defaults); old.version = 3;
  for (const key of [...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete old.modifiers[key];
  const imported = importWeights(old);
  assert.equal(imported.version, 6);
  assert.equal(questDifficulty({kind:'weapon_level', weapon:'Sword', level:50}, imported).score,
               old.kinds.weapon_level.base + old.kinds.weapon_level.per_unit * 50 + old.modifiers.weapon);
});
test('rejects invalid curves and parameters without modifying the input', () => {
  for (const [key, value] of [['curve','other'], ['exponent', 0], ['exponent', 4], ['reference', 0], ['reference', 1.5]]) {
    const bad = structuredClone(defaults); bad.enemies.Skeleton[key] = value;
    assert.throws(() => importWeights(bad));
  }
});

test('version 4 imports retain counted-interactable scores', () => {
  const old = structuredClone(defaults); old.version = 4;
  delete old.modifiers.interactable_extra_run;
  for (const key of version6Modifiers) delete old.modifiers[key];
  const imported = importWeights(old);
  assert.equal(imported.version, 6);
  assert.equal(imported.modifiers.interactable_extra_run, 0);
  assert.equal(imported.modifiers.weapon_unlock_step, 0);
  assert.equal(questDifficulty({kind:'break_pot', count:110, tiers:['Forest 1']}, imported).score, 115);
});

test('version 5 imports keep the old equipment score', () => {
  const old = structuredClone(defaults); old.version = 5;
  for (const key of version6Modifiers) delete old.modifiers[key];
  const imported = importWeights(old);
  assert.equal(imported.version, 6);
  assert.equal(imported.modifiers.weapon_unlock_step, 0);
  assert.equal(imported.modifiers.tome_unlock_step, 0);
  assert.equal(questDifficulty({kind:'weapon_level', weapon:'Sword', level:50}, imported).score,
    old.kinds.weapon_level.base + old.kinds.weapon_level.per_unit * 50
    + old.modifiers.equipment_level_acceleration * 49 * 48
    + old.modifiers.weapon_pot_copy + old.modifiers.weapon);
});