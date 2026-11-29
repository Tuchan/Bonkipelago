import { questDifficulty } from './quest-difficulty.js';

export function overviewScores(series, target, weights) {
  return series.map(entry => ({
    ...entry,
    score: entry.field && target > entry.limit ? null : questDifficulty({
      ...entry.quest, ...(entry.field ? { [entry.field]: target } : {}),
    }, weights).score,
  })).sort((a, b) => (a.score === null) - (b.score === null) ||
    (a.score ?? 0) - (b.score ?? 0) || a.name.localeCompare(b.name));
}

// Each line represents a concrete, minimally filtered quest. Fixed objectives
// are plotted across the axis for comparison even though they have no target.
export function overviewSeries(weights, max) {
  const end = Math.max(1, Math.min(20000, Math.round(max) || 1));
  const definitions = Object.keys(weights.enemies).map(enemy => ({
    id: `enemy:${enemy}`, name: enemy, group: 'Enemy kills', quest: { kind: 'kill', enemy }, field: 'count', limit: 20000,
  }));
  const fields = {
    weapon_kill: ['count', 20000, { weapon: 'Sword' }],
    open_chest: ['count', 20000], break_pot: ['count', 20000], charge_shrine: ['count', 20000],
    complete_tier: [null, 20000], survive_swarm: ['seconds', 3600],
    weapon_level: ['level', 99, { weapon: 'Sword' }], tome_level: ['level', 99, { tome: 'Damage' }],
    character_level: ['level', 100], run_level: ['level', 999], blow_microwave: ['count', 999],
    greed_shrines: [null, 20000],
  };
  for (const kind of Object.keys(weights.kinds)) {
    if (kind === 'kill' || !fields[kind]) continue;
    const [field, limit, extra = {}] = fields[kind];
    definitions.push({ id: `kind:${kind}`, name: kind, group: 'Quest types', quest: { kind, ...extra }, field, limit });
  }
  return { end, series: definitions.map(def => {
    const last = Math.min(end, def.limit);
    const steps = Math.min(101, last);
    const samples = [...new Set(Array.from({ length: steps }, (_, i) => Math.round(1 + i * (last - 1) / Math.max(1, steps - 1))))];
    return { ...def, points: samples.map(count => ({ count, score: questDifficulty({ ...def.quest, ...(def.field ? { [def.field]: count } : {}) }, weights).score })) };
  }) };
}