import { defaults } from './quest-difficulty.js';

const addedModifiers = ['all_open_chest', 'all_break_pot', 'all_charge_shrine', 'desert_grave_base', 'desert_grave_per_kill', 'run_level_acceleration', 'character_level_acceleration', 'character_rank_multiplier', 'microwave_common', 'microwave_rare', 'microwave_epic', 'microwave_legendary', 'microwave_rarity_scale'];
const version4Modifiers = ['equipment_level_acceleration', 'weapon_pot_copy'];
const version5Modifiers = ['interactable_extra_run'];
const version6Modifiers = ['weapon_unlock_step', 'tome_unlock_step'];

function valid(candidate, template) {
  if (typeof template === 'number') return typeof candidate === 'number' && Number.isFinite(candidate) && candidate >= 0 && candidate <= 1000000000;
  if (typeof template === 'string') return typeof candidate === 'string';
  return candidate && typeof candidate === 'object' && Object.keys(template).every(k => valid(candidate[k], template[k])) && Object.keys(candidate).every(k => k in template);
}
export function importWeights(input) {
  const candidate = structuredClone(input);
  if (candidate?.version === 1) {
    const legacy = structuredClone(defaults); legacy.version = 1;
    for (const key of [...addedModifiers, ...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete legacy.modifiers[key];
    for (const enemy of Object.values(legacy.enemies)) { delete enemy.curve; delete enemy.exponent; delete enemy.reference; }
    if (!valid(candidate, legacy)) throw new Error('Invalid version 1 weights');
    for (const enemy of Object.values(candidate.enemies)) Object.assign(enemy, {curve: 'linear', exponent: 1.5, reference: 100});
    candidate.version = 2;
  }
  if (candidate?.version === 2) {
    const legacy = structuredClone(defaults); legacy.version = 2;
    for (const key of [...addedModifiers, ...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete legacy.modifiers[key];
    if (!valid(candidate, legacy)) throw new Error('Invalid version 2 weights');
    Object.assign(candidate.modifiers, {
      all_open_chest: candidate.modifiers.all, all_break_pot: candidate.modifiers.all,
      all_charge_shrine: candidate.modifiers.all, desert_grave_base: 0, desert_grave_per_kill: 0,
      run_level_acceleration: 0, character_level_acceleration: 0, character_rank_multiplier: 0,
      microwave_common: defaults.modifiers.microwave_common, microwave_rare: defaults.modifiers.microwave_rare,
      microwave_epic: defaults.modifiers.microwave_epic, microwave_legendary: defaults.modifiers.microwave_legendary,
      microwave_rarity_scale: 0,
    });
    candidate.version = 3;
  }
  if (candidate?.version === 3) {
    const legacy = structuredClone(defaults); legacy.version = 3;
    for (const key of [...version4Modifiers, ...version5Modifiers, ...version6Modifiers]) delete legacy.modifiers[key];
    if (!valid(candidate, legacy)) throw new Error('Invalid version 3 weights');
    Object.assign(candidate.modifiers, {equipment_level_acceleration: 0, weapon_pot_copy: 0});
    candidate.version = 4;
  }
  if (candidate?.version === 4) {
    const legacy = structuredClone(defaults); legacy.version = 4;
    for (const key of [...version5Modifiers, ...version6Modifiers]) delete legacy.modifiers[key];
    if (!valid(candidate, legacy)) throw new Error('Invalid version 4 weights');
    candidate.modifiers.interactable_extra_run = 0;
    candidate.version = 5;
  }
  if (candidate?.version === 5) {
    const legacy = structuredClone(defaults); legacy.version = 5;
    for (const key of version6Modifiers) delete legacy.modifiers[key];
    if (!valid(candidate, legacy)) throw new Error('Invalid version 5 weights');
    candidate.modifiers.weapon_unlock_step = 0;
    candidate.modifiers.tome_unlock_step = 0;
    candidate.version = 6;
  }
  if (!valid(candidate, defaults) || candidate.version !== defaults.version || Object.values(candidate.enemies).some(e => !['linear', 'power'].includes(e.curve) || e.exponent < 1 || e.exponent > 3 || !Number.isInteger(e.reference) || e.reference < 1 || e.reference > 20000)) throw new Error('Invalid weights schema, version, or curve values');
  return candidate;
}