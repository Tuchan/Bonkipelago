export function branchTarget(source, field, target) {
  const copy = structuredClone(source);
  copy[field] = target;
  delete copy[field === 'enemy' ? 'enemies' : field === 'tome' ? 'tomes' : 'weapons'];
  return copy;
}

export function toggleTargetGroup(selected, targets) {
  const full = targets.every(id => selected.includes(id));
  return full ? selected.filter(id => !targets.includes(id))
    : [...new Set([...selected.filter(id => id !== 'any'), ...targets])];
}