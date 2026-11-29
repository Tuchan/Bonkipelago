import { questDifficulty } from './quest-difficulty.js';

// Keep chart points on the exact same scoring path as the live quest ranking.
export function killScore(enemy, count, weights) {
  return questDifficulty({ kind: 'kill', enemy, count }, weights).score;
}

export function graphData(enemies, max, weights) {
  const end = Math.max(1, Math.min(20000, Math.round(max) || 1));
  const counts = [...new Set([1, Math.max(1, Math.round(end / 4)), Math.max(1, Math.round(end / 2)), Math.max(1, Math.round(end * 3 / 4)), end])];
  const steps = Math.min(101, end);
  const samples = [...new Set(Array.from({ length: steps }, (_, i) => Math.round(1 + i * (end - 1) / Math.max(1, steps - 1))))];
  return { end, counts, series: enemies.map(enemy => ({ enemy, points: samples.map(count => ({ count, score: killScore(enemy, count, weights) })) })) };
}