import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';
function setup() {
  const nodes=[];
  function node() {
    const handlers=new Map(), classes=new Set();
    return {style:{},offsetWidth:200,offsetHeight:60,children:[],classList:{add:(...ns)=>ns.forEach(n=>classes.add(n)),remove:(...ns)=>ns.forEach(n=>classes.delete(n)),toggle:(n,on)=>on?classes.add(n):classes.delete(n),contains:n=>classes.has(n)},
      setAttribute(){},matches:()=>false,appendChild(n){this.children.push(n);},contains(n){return this===n;},getBoundingClientRect:()=>({top:100,bottom:130,left:10,width:200}),
      addEventListener(event,fn){handlers.set(event,fn);},fire(event,detail={}){handlers.get(event)?.(detail);}};
  }
  const label=node();
  const document={createElement(){const n=node();nodes.push(n);return n;},body:{appendChild(){}},addEventListener(){}};
  const window={matchMedia:()=>({matches:false}),innerWidth:390,scrollX:0,scrollY:0,setTimeout:()=>1};
  const context=vm.createContext({document,window,clearTimeout(){},helpIcon:'help.svg',label});
  const source=readFileSync(new URL('./tooltip.js',import.meta.url),'utf8').replace(/^import .*;\n/,'').replace('export function','function');
  vm.runInContext(source+'\nattachTooltip(label,()=>"Help text");',context);
  return {label,tooltip:()=>nodes.find(n=>n.className==='bonk-tooltip')};
}
test('first touch stays open despite focus, second touch closes',()=>{
  const h=setup();h.label.fire('pointerdown');h.label.fire('focusin');assert.equal(h.tooltip(),undefined);
  h.label.fire('click');assert.equal(h.tooltip().classList.contains('is-in'),true);
  h.label.fire('pointerdown');h.label.fire('click');assert.equal(h.tooltip().classList.contains('is-in'),false);
});
test('keyboard focus still opens help and Escape dismisses it',()=>{
  const h=setup();h.label.fire('focusin');assert.equal(h.tooltip().classList.contains('is-in'),true);
  h.label.fire('keydown',{key:'Escape'});assert.equal(h.tooltip().classList.contains('is-in'),false);
});