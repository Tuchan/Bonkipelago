import test from 'node:test';
import assert from 'node:assert/strict';
import {branchTarget, toggleTargetGroup} from './quest-targets.js';

test('branching retains filters, counts and other target pool with independent collections',()=>{
  const source={kind:'weapon_kill',count:51,weapon:'Sword',weapons:['Sword','Axe'],enemies:['Skeleton','Goblin'],tiers:new Set(['Forest 1']),characters:new Set(['Fox']),characterCount:1,progression:'exclude',count_mode:'per_target'};
  const a=branchTarget(source,'weapon','Bow'); const b=branchTarget(source,'weapon','Axe');
  assert.equal(a.count,51); assert.equal(a.progression,'exclude'); assert.equal(a.count_mode,'per_target');
  assert.equal(a.characterCount,1); assert.equal(a.weapons,undefined); assert.deepEqual(a.enemies,source.enemies);
  a.tiers.add('Desert 1'); a.characters.clear(); a.enemies.push('Slime');
  assert.equal(b.tiers.size,1); assert.equal(source.characters.size,1); assert.equal(b.enemies.length,2);
});
test('bulk actions affect only their group, replacing Any without losing other selections',()=>{
  assert.deepEqual(toggleTargetGroup(['any'],['Skeleton','Goblin']),['Skeleton','Goblin']);
  assert.deepEqual(toggleTargetGroup(['Ghost','Skeleton'],['Skeleton','Goblin']),['Ghost','Skeleton','Goblin']);
  assert.deepEqual(toggleTargetGroup(['Ghost','Skeleton','Goblin'],['Skeleton','Goblin']),['Ghost']);
});