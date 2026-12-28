import assert from "node:assert/strict";
import test from "node:test";

test("map gates round-trip all requirement combinations and show the matching settings", async t => {
  const sections = { items: "map-item-settings", progress: "map-progress", characters: "map-characters" };
  const elements = {};
  for (const [name, id] of Object.entries(sections)) {
    elements[id] = {};
    elements["map-require-" + name] = {
      initialIndex: name === "items" ? 1 : 0,
      addEventListener() {},
      setValue(value) {
        this.hasUpdated = true;
        this._i = value === "on" ? 1 : 0;
      },
    };
  }
  globalThis.document = { getElementById: id => elements[id] };
  t.after(() => { delete globalThis.document; });
  const { mapGateValue, setMapGate } = await import("./map-settings.js");
  assert.equal(mapGateValue(), "items");

  for (const [mode, expected] of [
    ["none", []],
    ["items", ["items"]],
    ["progress", ["progress"]],
    ["characters", ["characters"]],
    ["items_progress", ["items", "progress"]],
    ["items_characters", ["items", "characters"]],
    ["progress_characters", ["progress", "characters"]],
    ["all", ["items", "progress", "characters"]],
  ]) {
    setMapGate(mode);
    assert.equal(mapGateValue(), mode);
    for (const [name, id] of Object.entries(sections)) {
      assert.equal(elements[id].hidden, !expected.includes(name), mode + " / " + name);
    }
  }

  setMapGate("unknown");
  assert.equal(mapGateValue(), "items");
});