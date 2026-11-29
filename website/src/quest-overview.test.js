import { test } from 'node:test';
import assert from 'node:assert/strict';
import { defaults, questDifficulty } from './quest-difficulty.js';
import { overviewScores, overviewSeries } from './quest-overview.js';

test('overview includes every enemy and quest type using the live scoring path', () => {
  const {series} = overviewSeries(defaults, 250);
  assert.equal(series.length, Object.keys(defaults.enemies).length + Object.keys(defaults.kinds).length - 1);
  for (const enemy of Object.keys(defaults.enemies)) assert.ok(series.some(s => s.id === `enemy:${enemy}`));
  for (const kind of Object.keys(defaults.kinds).filter(k => k !== 'kill')) assert.ok(series.some(s => s.id === `kind:${kind}`));
  const weapon = series.find(s => s.id === 'kind:weapon_level');
  assert.equal(weapon.points.at(-1).count, 99);
  assert.equal(weapon.points.at(-1).score, questDifficulty({kind:'weapon_level', weapon:'Sword', level:99}, defaults).score);
  const goblin = series.find(s => s.id === 'enemy:Goblin');
  assert.equal(goblin.points.at(-1).score, questDifficulty({kind:'kill', enemy:'Goblin', count:250}, defaults).score);
  const tier = series.find(s => s.id === 'kind:complete_tier');
  assert.equal(tier.points[0].score, tier.points.at(-1).score);
});

test('scores use the exact target, sort ascending, and mark unsupported targets', () => {
  const { series } = overviewSeries(defaults, 250);
  const scores = overviewScores(series, 137, defaults);
  const goblin = scores.find(s => s.id === 'enemy:Goblin');
  assert.equal(goblin.score, questDifficulty({ kind: 'kill', enemy: 'Goblin', count: 137 }, defaults).score);
  assert.equal(scores.find(s => s.id === 'kind:weapon_level').score, null);
  assert.equal(scores.find(s => s.id === 'kind:complete_tier').score,
    questDifficulty({ kind: 'complete_tier' }, defaults).score);
  const available = scores.filter(s => s.score !== null);
  assert.ok(available.every((s, i) => i === 0 || available[i - 1].score <= s.score));
  assert.ok(scores.slice(available.length).every(s => s.score === null));
  assert.notEqual(overviewScores(series, 20, defaults).find(s => s.id === 'enemy:Goblin').score, goblin.score);
});