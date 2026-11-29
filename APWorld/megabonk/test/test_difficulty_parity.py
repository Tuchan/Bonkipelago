import json
import os
from pathlib import Path
import shutil
import subprocess
import unittest

from ..placement.difficulty import questDifficulty


class TestDifficultyParity(unittest.TestCase):
    def test_browser_scores_across_enemy_roster_and_quest_kinds(self):
        node = os.environ.get('NODE_BINARY') or shutil.which('node')
        if not node:
            self.skipTest('Node is required for browser scoring parity')
        root = Path(__file__).resolve().parents[3]
        script = r'''
import {defaults, questDifficulty} from './website/src/quest-difficulty.js';
const cases = [], tiers = Object.keys(defaults.tiers);
const add = q => cases.push({q, result: questDifficulty(q)});
for (const enemy of Object.keys(defaults.enemies))
  for (const tier of tiers)
    for (const count of [1,3,10,40,100,501]) add({kind:'kill',enemy,count,tiers:[tier]});
for (const kind of ['open_chest','break_pot','charge_shrine'])
  for (const tier of tiers)
    for (const count of [1,15,55,110,500,'all']) add({kind,count,tiers:[tier]});
for (const kind of ['kill','weapon_kill'])
  for (const enemies of [['Goblin','Skeleton'],['Goblin','Mummy'],['Bush','FrogBlue'],['GhostRed','Ghost']])
    for (const count_mode of ['combined','per_target'])
      for (const selected of [tiers,['Forest 1','Desert 2'],['Forest 2','Forest 3'],['Graveyard']])
        for (const count of [3,100]) add({kind,enemies,count_mode,count,tiers:selected});
for (const kind of ['weapon_level','tome_level','character_level','run_level'])
  for (const level of [1,2,10,40,41,50,51,99]) add({kind,level,amount:3});
for (const rarities of [['Common'],['Rare'],['Epic'],['Legendary'],['Rare','Epic'],['Common','Rare','Epic','Legendary']])
  for (const count of [1,3,10]) add({kind:'blow_microwave',count,rarities});
process.stdout.write(JSON.stringify(cases));
'''
        try:
            process = subprocess.run([node, '--input-type=module', '-e', script], cwd=root,
                                     capture_output=True, text=True, timeout=30)
        except OSError as exc:
            self.skipTest(f'Node could not start: {exc}')
        if process.returncode:
            self.fail(f'Browser scoring could not run with {node}: {process.stderr}')
        cases = json.loads(process.stdout)
        self.assertGreater(len(cases), 2000)
        for case in cases:
            actual = questDifficulty(case['q'])
            expected = case['result']
            with self.subTest(quest=case['q']):
                self.assertEqual(actual['available'], expected['available'])
                self.assertAlmostEqual(actual['score'], expected['score'], delta=1e-8)
                for key, value in expected['breakdown'].items():
                    self.assertAlmostEqual(actual['breakdown'][key], value, delta=1e-8)
                self.assertEqual(actual['details'], expected['details'])