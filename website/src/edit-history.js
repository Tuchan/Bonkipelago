function snapshot(value) {
  return JSON.stringify(value, (_, entry) => entry instanceof Set ? { $set: [...entry] } : entry);
}

function unpack(value) {
  return JSON.parse(value, (_, entry) => Array.isArray(entry?.$set) ? new Set(entry.$set) : entry);
}

export class EditHistory {
  constructor(limit = 100) {
    this.limit = limit;
    this.past = [];
    this.future = [];
    this.pending = new Set();
  }

  track(read, write) {
    const source = { read, write, value: snapshot(read()) };
    return () => this.pending.add(source);
  }

  get hasChanges() {
    for (const source of this.pending) {
      if (snapshot(source.read()) !== source.value) return true;
    }
    return false;
  }

  commit() {
    const edits = new Map();
    for (const source of this.pending) {
      const after = snapshot(source.read());
      if (after === source.value) continue;
      edits.set(source, { before: source.value, after });
      source.value = after;
    }
    this.pending.clear();
    if (!edits.size) return false;
    this.future.length = 0;
    this.past.push(edits);
    if (this.past.length > this.limit) this.past.shift();
    return true;
  }

  step(direction) {
    this.commit();
    const undo = direction === "undo";
    const action = (undo ? this.past : this.future).pop();
    if (!action) return false;
    for (const [source, edit] of action) {
      source.value = undo ? edit.before : edit.after;
      source.write(unpack(source.value));
    }
    (undo ? this.future : this.past).push(action);
    return true;
  }
}

export function historyShortcut(event) {
  if (event.defaultPrevented || event.isComposing || event.altKey || !(event.ctrlKey || event.metaKey)) return;
  const key = event.key.toLowerCase();
  if (key === "z") return event.shiftKey ? "redo" : "undo";
  if (key === "y" && event.ctrlKey && !event.shiftKey) return "redo";
}
