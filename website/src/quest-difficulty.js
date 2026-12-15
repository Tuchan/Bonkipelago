import defaults from '../../APWorld/megabonk/data/difficulty_weights.json' with { type: 'json' };
import enemyTiers from '../../APWorld/megabonk/data/enemy_tiers.json' with { type: 'json' };
import interactableBaselines from '../../APWorld/megabonk/data/interactable_baselines.json' with { type: 'json' };
import gameData from '../../shared/game_data.json' with { type: 'json' };
export { defaults };
const weaponPool = gameData.weapons;
const tomePool = gameData.tomes;
const tomeNames = new Set(tomePool);
const defaultEquipment = {
  assignments: gameData.starting_weapons,
  starting: null,
  starting_count: 1,
  tome_slots: 2,
};
const desertGraveEnemies = new Set(['Ghost', 'GreaterGhost', 'GhostPurple', 'GhostRed', 'CalciumDad']);

export function weaponPotCopies(level) {
  const extra = Math.max(0, Math.ceil(level) - 40);
  const thresholds = [10, 19, 27, 34, 40, 45, 49, 52];
  if (!extra) return 0;
  const index = thresholds.findIndex(threshold => extra <= threshold);
  return index >= 0 ? index + 1 : 8 + Math.ceil((extra - 52) / 2);
}

export function enemyDifficulty(spec, count) {
  const multiplier = spec.curve === 'power' ? (count / spec.reference) ** (spec.exponent - 1) : 1;
  return spec.base + spec.per_unit * count * multiplier;
}

export function questDifficulty(quest, weights = defaults, equipment = null, character = null) {
  const kind = quest.kind, spec = weights.kinds[kind], mods = weights.modifiers;
  const all = quest.all || quest.count === 'all';
  let value = quest.seconds ?? quest.level ?? quest.count ?? 1;
  if (typeof value !== 'number') value = 1;
  let objective = spec.base + (all ? (mods[`all_${kind}`] ?? mods.all) : spec.per_unit * value);
  if (kind === 'weapon_level' || kind === 'tome_level') {
    const upgrades = Math.max(0, value - 1);
    objective += (mods.equipment_level_acceleration ?? 0) * upgrades * Math.max(0, upgrades - 1);
    if (kind === 'weapon_level') objective += (mods.weapon_pot_copy ?? 0) * weaponPotCopies(value);
  }
  if (kind === 'run_level' || kind === 'character_level') {
    const steps = kind === 'character_level' ? Math.max(value - 1, 0) : value;
    let work = spec.per_unit * steps * (1 + (mods[`${kind}_acceleration`] ?? 0) * Math.max(steps - 1, 0));
    if (kind === 'character_level') work *= 1 + (mods.character_rank_multiplier ?? 0) * Math.max(0, (quest.amount || 1) - 1);
    objective = spec.base + work;
  }
  const selectedTiers = quest.tiers?.length ? quest.tiers : Object.keys(weights.tiers);
  const details = {};
  const tierValues = selectedTiers.filter(t => t in weights.tiers).map(t => weights.tiers[t]);
  let tiers = tierValues.length ? (kind === 'complete_tier' && quest.rule === 'every' ? tierValues.reduce((a,b) => a+b, 0) : Math.min(...tierValues)) : 0;
  if (kind === 'blow_microwave' && quest.rarities?.length) {
    const names = ['Common', 'Rare', 'Epic', 'Legendary'];
    const rarityWeights = Object.fromEntries(names.map(name => [name, mods[`microwave_${name.toLowerCase()}`] ?? 0]));
    const total = names.reduce((sum, name) => sum + rarityWeights[name], 0);
    const selected = [...new Set(quest.rarities)].reduce((sum, name) => sum + (rarityWeights[name] ?? 0), 0);
    if (total > 0) {
      const probability = Math.max(selected / total, 0.000001);
      const choices = selectedTiers.filter(t => t in weights.tiers && t.split(' ')[0] in interactableBaselines).map(t => {
        const stages = /^(Forest|Desert) [123]$/.test(t) ? Number(t.at(-1)) : 1;
        const capacity = interactableBaselines[t.split(' ')[0]].blow_microwave * stages;
        const effort = spec.base + spec.per_unit * value * (1 + (mods.microwave_rarity_scale ?? 0) * (1 / probability - 1) / capacity);
        return [effort + weights.tiers[t], effort, weights.tiers[t], t, capacity];
      });
      choices.sort((a,b) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2] || a[3].localeCompare(b[3]));
      if (choices.length) {
        const [, effort, tierScore, tier, capacity] = choices[0];
        objective = effort; tiers = tierScore;
        details.microwave = {tier, probability, baseline_per_run: capacity, expected_matching_per_run: capacity * probability};
      }
    }
  }
  if (all && ['open_chest', 'break_pot', 'charge_shrine'].includes(kind)) {
    const baseline = interactableBaselines.Forest[kind];
    const choices = selectedTiers.filter(t => t in weights.tiers && t.split(' ')[0] in interactableBaselines).map(t => {
      const effort = spec.base + (mods[`all_${kind}`] ?? mods.all) * interactableBaselines[t.split(' ')[0]][kind] / baseline;
      return [effort + weights.tiers[t], effort, weights.tiers[t]];
    });
    choices.sort((a,b) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2]);
    if (choices.length) [, objective, tiers] = choices[0];
  } else if (['open_chest', 'break_pot', 'charge_shrine'].includes(kind)) {
    const choices = selectedTiers.filter(t => t in weights.tiers && t.split(' ')[0] in interactableBaselines).map(t => {
      const stages = /^(Forest|Desert) [123]$/.test(t) ? Number(t.at(-1)) : 1;
      const capacity = interactableBaselines[t.split(' ')[0]][kind] * stages;
      const extra = (mods.interactable_extra_run ?? 0) * Math.max(0, value / capacity - 1);
      return [extra + weights.tiers[t], extra, weights.tiers[t], t, capacity, stages];
    });
    choices.sort((a,b) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2]);
    if (choices.length) {
      const [, extra, tierScore, tier, capacity, stages] = choices[0];
      objective += extra; tiers = tierScore;
      details.interactable_runs = {tier, stage_count: stages, baseline_per_run: capacity,
        estimated_extra_runs: Math.max(0, value / capacity - 1), added_score: extra};
    }
  }
  if (kind === 'complete_tier') {
    const choices = selectedTiers.filter(t => t in weights.tiers).map(t => [spec.base * (/^(Forest|Desert) [123]$/.test(t) ? Number(t.at(-1)) : 1), weights.tiers[t]]);
    if (choices.length && quest.rule === 'every') objective = choices.reduce((sum, pair) => sum + pair[0], 0);
    else if (choices.length) {
      choices.sort((a,b) => a[0] + a[1] - b[0] - b[1] || a[0] - b[0] || a[1] - b[1]);
      [objective, tiers] = choices[0];
    }
  }
  if (kind === 'survive_swarm' || (kind === 'greed_shrines' && quest.live)) {
    const choices = selectedTiers.filter(t => t in weights.tiers).map(t => {
      const stages = /^(Forest|Desert) [123]$/.test(t) ? Number(t.at(-1)) : 1;
      const extra = (stages - 1) * (weights.kinds.complete_tier.base + (kind === 'greed_shrines' ? spec.base : 0));
      return [extra + weights.tiers[t], extra, weights.tiers[t]];
    });
    choices.sort((a,b) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2]);
    if (choices.length) { objective += choices[0][1]; tiers = choices[0][2]; }
  }
  let enemies = 0, available = true;
  if (kind === 'kill' || kind === 'weapon_kill') {
    const targets = quest.enemies?.length ? quest.enemies : [quest.enemy || 'any'];
    const estimates = [];
    for (const tier of selectedTiers) {
      if (!(tier in weights.tiers)) continue;
      const candidates = targets.filter(e => e === 'any' || enemyTiers[e]?.includes(tier));
      if (!candidates.length) continue;
      const candidateScores = candidates.map(e => {
        const repeatable = (['Bush', 'MinibossGolem', 'MinibossPig'].includes(e) && /^Forest [123]$/.test(tier)) ||
          (['Bandit', 'MinibossGolemSand', 'MinibossScorpion'].includes(e) && /^Desert [123]$/.test(tier));
        const opportunities = repeatable ? Number(tier.at(-1)) :
          (tier === 'Graveyard' && ['Ghostham', 'CalciumDad'].includes(e) ? 2 : 1);
        const count = opportunities > 1 ? 1 + Math.max(0, value - 1) / opportunities : value;
        return enemyDifficulty(weights.enemies[e] || weights.enemies.any, count) +
          (tier.startsWith('Desert ') && desertGraveEnemies.has(e) ? (mods.desert_grave_base ?? 0) + (mods.desert_grave_per_kill ?? 0) * value ** 1.2 : 0);
      });
      let score = Math.min(...candidateScores);
      if (candidates.length > 1 && score > 0 && (kind === 'weapon_kill' || (quest.count_mode || 'combined') === 'combined')) {
        const effectiveTargets = candidateScores.reduce((sum, candidate) => sum + (score / candidate) ** 2, 0);
        score /= Math.sqrt(effectiveTargets);
      }
      estimates.push([score + weights.tiers[tier], score, weights.tiers[tier]]);
    }
    estimates.sort((a, b) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2]);
    if (estimates.length) [, enemies, tiers] = estimates[0];
    else available = false;
  }
  let modifiers = 0;
  if (['weapon_kill','weapon_level'].includes(kind) && (quest.weapons?.length || (quest.weapon && quest.weapon !== 'any'))) modifiers += mods.weapon;
  if (kind === 'tome_level' && (quest.tomes?.length || (quest.tome && quest.tome !== 'any'))) modifiers += mods.tome;
  if (kind === 'blow_microwave' && quest.rarities?.length && quest.rarities.length < 4) modifiers += mods.rarity;
  if (quest.live) modifiers += mods.live;
  if (kind === 'character_level' && value > 1) modifiers += mods.character_amount * Math.max(0, (quest.amount || 1) - 1);
  const gained = equipmentCost(quest, weights, equipment, character);
  if (gained) { modifiers += gained.added_score; details.equipment = gained; }
  const breakdown = { objective, enemies, tiers, modifiers };
  return { score: objective + enemies + tiers + modifiers, breakdown, available, details };
}

function namedTargets(quest, plural, singular) {
  const source = quest[plural]?.length ? quest[plural] : quest[singular] ? [quest[singular]] : [];
  const chosen = [];
  for (const name of source) if (name && name !== 'any' && !chosen.includes(name)) chosen.push(name);
  return chosen;
}

function priced(band, steps, weight) {
  const added = steps * weight;
  if (added <= 0) return null;
  return { band, steps, added_score: added };
}

function cheapest(options, weight) {
  if (!options.length) return null;
  options.sort((a, b) => a[1] - b[1] || (a[0] === 'character' ? 0 : 1) - (b[0] === 'character' ? 0 : 1));
  return priced(options[0][0], options[0][1], weight);
}

function itemSteps(choices, pool) {
  return (pool + 1) / (choices + 1);
}

function expectedCharacterSteps(characterCount, holders, startingCount) {
  if (holders <= 0 || startingCount >= characterCount) return 0;
  const outsiders = characterCount - holders;
  if (startingCount > outsiders) return 0;
  let miss = 1;
  for (let index = 0; index < startingCount; index++) miss *= (outsiders - index) / (characterCount - index);
  if (miss === 0) return 0;
  return miss * (characterCount - startingCount + 1) / (holders + 1);
}

function weaponCost(quest, equipment, character, weight) {
  const accepted = namedTargets(quest, 'weapons', 'weapon');
  if (!accepted.length || weight <= 0) return null;
  const acceptedSet = new Set(accepted);
  const assignments = equipment.assignments;
  const pool = weaponPool.length;
  if (character != null) {
    if (acceptedSet.has(assignments[character])) return null;
    return priced('item', itemSteps(accepted.length, pool), weight);
  }
  const held = new Set(Object.values(assignments));
  const itemOnly = accepted.filter(name => !held.has(name));
  if (equipment.starting == null) {
    const options = [];
    const holders = Object.entries(assignments).filter(([, weapon]) => acceptedSet.has(weapon));
    if (holders.length) options.push(['character', expectedCharacterSteps(Object.keys(assignments).length, holders.length, equipment.starting_count || 1)]);
    if (itemOnly.length) options.push(['item', itemSteps(itemOnly.length, pool)]);
    return cheapest(options, weight);
  }
  const starting = new Set(equipment.starting);
  if (Object.entries(assignments).some(([who, weapon]) => starting.has(who) && acceptedSet.has(weapon))) return null;
  const options = [];
  const holders = Object.entries(assignments).filter(([who, weapon]) => !starting.has(who) && acceptedSet.has(weapon));
  if (holders.length) options.push(['character', (Object.keys(assignments).length - starting.size + 1) / (holders.length + 1)]);
  if (itemOnly.length) options.push(['item', itemSteps(itemOnly.length, pool)]);
  return cheapest(options, weight);
}

function tomeCost(quest, weight) {
  const accepted = namedTargets(quest, 'tomes', 'tome');
  if (!accepted.length || weight <= 0) return null;
  const known = accepted.filter(name => tomeNames.has(name));
  return priced('tome', itemSteps(known.length || accepted.length, tomePool.length), weight);
}

function equipmentCost(quest, weights, equipment, character) {
  const gear = equipment || defaultEquipment;
  const mods = weights.modifiers;
  if (quest.kind === 'weapon_kill' || quest.kind === 'weapon_level') return weaponCost(quest, gear, character, mods.weapon_unlock_step ?? 0);
  if (quest.kind === 'tome_level') return tomeCost(quest, mods.tome_unlock_step ?? 0);
  return null;
}