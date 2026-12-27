export function selectQuest(items, selection, id, { shiftKey, ctrlKey, metaKey }) {
  const { anchor, ids } = selection;
  if (shiftKey && anchor != null) {
    const from = items.findIndex(item => item.id === anchor);
    const to = items.findIndex(item => item.id === id);
    const range = items.slice(Math.min(from, to), Math.max(from, to) + 1);
    const next = new Set(ctrlKey || metaKey ? ids : []);
    for (const item of range) next.add(item.id);
    return { anchor, ids: next };
  }

  const next = new Set(ids);
  if (next.has(id)) next.delete(id);
  else next.add(id);
  return { anchor: id, ids: next };
}
