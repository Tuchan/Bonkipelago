import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { questDifficulty, weaponPotCopies } from './quest-difficulty.js';

const cases = JSON.parse(await readFile(new URL('../../APWorld/megabonk/test/difficulty_cases.json', import.meta.url)));
test('shared difficulty cases match the generator', () => {
  for (const { quest, score } of cases) {
    assert.ok(Math.abs(questDifficulty(quest).score - score) < 1e-9, JSON.stringify(quest));
  }
});
test('flags targets that do not appear on any selected tier', () => {
  assert.equal(questDifficulty({kind:'kill', enemy:'FrogBlue', count:3, tiers:['Forest 1']}).available, false);
  assert.equal(questDifficulty({kind:'kill', enemy:'FrogBlue', count:3, tiers:['Forest 2']}).available, true);
});
test('weapon levels reflect the diminishing bonuses from Pot copies', () => {
  for (const [level, expected] of [[40,0],[41,1],[50,1],[51,2],[59,2],[60,3],[92,8],[93,9],[99,12]]) {
    assert.equal(weaponPotCopies(level), expected);
  }
  const score = (kind, level) => questDifficulty({kind, level}).score;
  assert.ok(score('weapon_level', 41) - score('weapon_level', 40) > score('tome_level', 41) - score('tome_level', 40));
});
test('explains the map capacity used for counted interactables', () => {
  const result = questDifficulty({kind:'break_pot', count:110, tiers:['Forest 1']});
  assert.deepEqual(result.details.interactable_runs, {tier:'Forest 1', stage_count:1, baseline_per_run:55, estimated_extra_runs:1, added_score:20});
});