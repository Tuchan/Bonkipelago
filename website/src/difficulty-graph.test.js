import { test } from 'node:test';
import assert from 'node:assert/strict';
import { defaults, enemyDifficulty } from './quest-difficulty.js';
import { graphData, killScore } from './difficulty-graph.js';

test('chart samples the accelerating curve using the generator scoring', () => {
  assert.equal(killScore('Skeleton', 100, defaults), 20);
  assert.equal(killScore('Ent1', 1, defaults), 100);
  const data = graphData(['Skeleton', 'Ent1'], 250, defaults);
  assert.deepEqual(data.counts, [1, 63, 125, 188, 250]);
  assert.equal(data.series[0].points.length, 101);
  assert.equal(data.series[1].points.at(-1).score, killScore('Ent1', 250, defaults));
  assert.ok(killScore('GhostRed', 100, defaults) > 0);
  const low = killScore('Skeleton', 50, defaults), middle = killScore('Skeleton', 100, defaults), high = killScore('Skeleton', 150, defaults);
  assert.ok(high - middle > middle - low);
});
test('linear and customized accelerating curves work at the reference count', () => {
  const weights = structuredClone(defaults);
  weights.enemies.Skeleton.per_unit = 1;
  assert.equal(killScore('Skeleton', 100, weights), 110);
  weights.enemies.Skeleton.curve = 'linear';
  assert.equal(killScore('Skeleton', 25, weights), 35);
  assert.equal(enemyDifficulty({base:10, per_unit:1}, 25), 35);
  assert.deepEqual(graphData(['Skeleton'], 1, weights).counts, [1]);
});