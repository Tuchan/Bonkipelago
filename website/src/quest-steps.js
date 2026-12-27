import { overlaps } from "./random-ranges.js";

export const COUNT_MAX = 2147483647;
export const SECONDS_MAX = 3600;
export const WEAPON_KILL_MAX = 20000;
export const WEAPON_LEVEL_MAX = 99;
export const CHARACTER_LEVEL_MAX = 100;
export const RUN_LEVEL_MAX = 999;
export const MICROWAVE_COUNT_MAX = 999;

const targets = {
  kill: { field: "count", label: "Kills", max: COUNT_MAX },
  open_chest: { field: "count", label: "Chests", max: COUNT_MAX },
  break_pot: { field: "count", label: "Pots", max: COUNT_MAX },
  charge_shrine: { field: "count", label: "Shrines", max: COUNT_MAX },
  survive_swarm: { field: "seconds", label: "Seconds", max: SECONDS_MAX },
  weapon_kill: { field: "count", label: "Kills", max: WEAPON_KILL_MAX },
  weapon_level: { field: "level", label: "Weapon level", max: WEAPON_LEVEL_MAX },
  tome_level: { field: "level", label: "Tome level", max: WEAPON_LEVEL_MAX },
  character_level: { field: "level", label: "Rank", max: CHARACTER_LEVEL_MAX },
  run_level: { field: "level", label: "Run level", max: RUN_LEVEL_MAX },
  blow_microwave: { field: "count", label: "Microwaves", max: MICROWAVE_COUNT_MAX },
};

export function stepTarget(item) {
  return item.all ? null : targets[item.kind] ?? null;
}

export function existingTargets(source, objectives) {
  return objectives
    .filter(row => row.key === source.key && overlaps(source.intervals.slice(1), row.intervals.slice(1)))
    .map(row => row.intervals[0]);
}

export function createStepQuest(source, value, id) {
  const copy = structuredClone(source);
  const { field } = stepTarget(source);
  copy.id = id;
  copy[field] = value;
  delete copy.ranges?.[field];
  return copy;
}

export function stepPreview(values, skipped) {
  const targets = [...values, ...skipped].sort((a, b) => a - b);
  const edge = targets.at(-1) >= 1000 ? 2 : 3;
  if (targets.length <= 2 * edge + 1) return targets;
  return [...targets.slice(0, edge), null, ...targets.slice(-edge)];
}

export function planSteps({ start, step, multiply, count, end }, { max, existing, remaining, limit }) {
  const invalid = error => ({ values: [], skipped: [], error });
  if (!Number.isInteger(start) || start < 1 || start > max)
    return invalid(`Start between 1 and ${max}.`);
  if (multiply ? !Number.isFinite(step) || step <= 1 : !Number.isInteger(step) || step < 1)
    return invalid(multiply ? "Use a multiplier greater than 1." : "Use a whole step of at least 1.");
  if (end != null) {
    if (!Number.isInteger(end) || end < start || end > max)
      return invalid(`Stop between ${start} and ${max}.`);
  } else if (!Number.isInteger(count) || count < 1 || count > limit) {
    return invalid(`Choose between 1 and ${limit} targets.`);
  }

  const values = [];
  const skipped = [];
  let value = start;
  for (let i = 0; end != null ? value <= end : i < count; i++) {
    if (i >= limit) return invalid(`More than ${limit} targets. Increase the step or lower the end.`);
    if (value > max) return invalid(`This sequence exceeds ${max}. Use fewer targets or a smaller step.`);
    if (existing.some(([low, high]) => value >= low && value <= high)) skipped.push(value);
    else values.push(value);
    value = multiply ? Math.max(value + 1, Math.round(value * step)) : value + step;
  }
  let error = "";
  if (!values.length) error = "All targets are already covered by existing quests.";
  else if (values.length > remaining)
    error = `Only ${remaining} quest slots left across both lists. Choose fewer targets.`;
  return { values, skipped, error };
}
