import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';

test('button refreshes coalesce, scope reads and preserve unchanged styles',()=>{
  const nodes=new Map();let reads=0,writes=0;const frames=[];
  function node(){return {style:{},setAttribute(k,v){this[k]=v;},getAttribute(k){return this[k]??null;},appendChild(n){nodes.set(n.id,n);},set textContent(v){this.text=v;writes++;},get textContent(){return this.text||'';}};}
  const buttons=[node(),node()];
  const doc={body:{firstChild:null,insertBefore(n){nodes.set(n.id,n);}},head:{appendChild(n){nodes.set(n.id,n);}},documentElement:node(),createElement:node,createElementNS:node,getElementById:id=>nodes.get(id),querySelector:()=>null,querySelectorAll:()=>buttons,addEventListener(){},contains:()=>true};
  const source=readFileSync(new URL('./site-shell.js',import.meta.url),'utf8').replace(/^import[\s\S]*?from ".\/sounds.js";\n/,'').replace(/^export \{.*\} from .*;\n/m,'').replaceAll('export function','function');
  const context=vm.createContext({document:doc,window:{addEventListener(){}},requestAnimationFrame:fn=>{frames.push(fn);return frames.length;},getComputedStyle:()=>{reads++;return {getPropertyValue:()=> '74, 186, 122'};}});
  vm.runInContext(source,context);frames.shift()();assert.equal(reads,2);const previousWrites=writes;
  const root={isConnected:true,querySelectorAll:()=>[buttons[0]],contains:()=>false};context.root=root;
  vm.runInContext('refreshButtons(root);refreshButtons(root);refreshButtons(root);',context);assert.equal(frames.length,1);
  frames.shift()();assert.equal(reads,3);assert.equal(writes,previousWrites);
});