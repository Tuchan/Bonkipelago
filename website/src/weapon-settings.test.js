import assert from "node:assert/strict";
import test from "node:test";
import { characterWeaponMode } from "./weapon-settings.js";

test("all three weapon modes survive template and YAML normalization", () => {
  for (const mode of ["off", "vanilla", "all_weapons"]) {
    assert.equal(characterWeaponMode(mode), mode);
  }
  assert.equal(characterWeaponMode(2), "all_weapons");
  assert.equal(characterWeaponMode("2"), "all_weapons");
});

test("old boolean settings and numeric slot data keep their meaning", () => {
  for (const value of [true, "true", 1, "1", "on", "yes", "enabled"]) {
    assert.equal(characterWeaponMode(value), "vanilla");
  }
  for (const value of [false, "false", 0, "0", "off", "no", "disabled"]) {
    assert.equal(characterWeaponMode(value), "off");
  }
  assert.equal(characterWeaponMode(undefined), "vanilla");
});