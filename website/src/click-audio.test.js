import test from 'node:test';
import assert from 'node:assert/strict';
import {createClickAudio} from './click-audio.js';
const flush = async () => { for(let i=0;i<6;i++) await Promise.resolve(); };
function harness() {
  let time=0, loads=0, starts=0, stops=0, finishLoad, finishResume;
  const context={state:'running',destination:{},decodeAudioData:async()=>({}),createGain:()=>({gain:{},connect(){},disconnect(){}}),createBufferSource:()=>({connect(){},disconnect(){},start(){starts++;},stop(){stops++;}}),resume:()=>new Promise(resolve=>{finishResume=()=>{context.state='running';resolve();};})};
  const player=createClickAudio({context,fetchBytes:()=>{loads++;return new Promise(resolve=>{finishLoad=resolve;});},now:()=>time});
  return {player,context,load:()=>finishLoad(new ArrayBuffer(1)),resume:()=>finishResume(),time:n=>time=n,stats:()=>({loads,starts,stops})};
}
test('loading effects does not queue taps; decoded sounds are reused',async()=>{
  const h=harness(); h.player.play('click',1);h.player.play('click',1);
  assert.equal(h.stats().loads,1);h.load();await flush();assert.equal(h.stats().starts,0);
  h.player.play('click',1);h.player.play('click',1);
  assert.deepEqual(h.stats(),{loads:1,starts:2,stops:1});
});
test('a slow audio resume drops stale clicks',async()=>{
  const h=harness();void h.player.preload('click');h.load();await flush();h.context.state='suspended';
  h.player.play('click',1);h.time(200);h.resume();await flush();assert.equal(h.stats().starts,0);
});
test('muting invalidates pending playback and stops active effects',async()=>{
  const h=harness();void h.player.preload('click');h.load();await flush();h.player.play('click',1);h.player.stop();
  assert.equal(h.stats().stops,1);h.context.state='suspended';h.player.play('click',1);h.player.stop();h.resume();await flush();assert.equal(h.stats().starts,1);
});