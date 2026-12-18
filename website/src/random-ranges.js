export const ranges = Object.create(null);

export function validRanges(raw) {
  return Object.fromEntries(Object.entries(raw ?? {}).filter(([key, pair]) =>
    !key.startsWith("price.") && Array.isArray(pair) && pair.length === 2 && pair.every(Number.isSafeInteger)
    && pair[0] >= 0 && pair[0] <= pair[1] && pair[1] <= 2147483647));
}

export function loadRanges(raw) {
  for (const key of Object.keys(ranges)) delete ranges[key];
  Object.assign(ranges, validRanges(raw));
}

export function bounds(key, fixed, min, max, source = ranges) {
  const pair = source[key] ?? [fixed, fixed];
  return pair.map(n => Math.max(min, Math.min(n, max)));
}

export function roll([low, high]) {
  return low === high ? low : low + Math.floor(Math.random() * (high - low + 1));
}

export function rolled(key, fixed, min, max) {
  return roll(bounds(key, fixed, min, max));
}

export function slotPair(start, cap, gap = Infinity) {
  const first = roll([Math.max(start[0], cap[0] - gap), Math.min(start[1], cap[1])]);
  return [first, roll([Math.max(first, cap[0]), Math.min(cap[1], first + gap)])];
}

export function randomGroup(roster, size, requirement) {
  const pool = [...roster];
  const result = {};
  while (size-- > 0 && pool.length) {
    const [name] = pool.splice(Math.floor(Math.random() * pool.length), 1);
    result[name] = requirement;
  }
  return result;
}

export function overlaps(left, right) {
  return left.every(([min, max], i) => min <= right[i][1] && max >= right[i][0]);
}
