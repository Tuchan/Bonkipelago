import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';
function harness(supported=true) {
  const attrs=new Map(), observers=[], events={};let mobile=true, promoted=false, focusCount=0;
  const opener={isConnected:true,focus(){focusCount++;}};
  const panel={hidden:false,parentElement:null,getClientRects:()=>[{}],querySelectorAll:()=>[],setAttribute:(k,v)=>attrs.set(k,v),removeAttribute:k=>attrs.delete(k),hasAttribute:k=>attrs.has(k),matches:()=>promoted};
  if(supported){panel.showPopover=()=>{promoted=true;};panel.hidePopover=()=>{promoted=false;};}
  const context=vm.createContext({document:{activeElement:opener,querySelectorAll:()=>panel.hidden?[]:[panel],body:{},documentElement:{style:{setProperty(){}}},addEventListener(){}},window:{innerHeight:800,matchMedia:()=>({matches:mobile}),addEventListener:(k,fn)=>{(events[k] ||= []).push(fn);}},MutationObserver:class{constructor(fn){observers.push(fn);}observe(){}}});
  vm.runInContext(readFileSync(new URL('./popup-accessibility.js',import.meta.url),'utf8'),context);
  return {panel,attrs,sync:()=>observers[0](),desktop(){mobile=false;events.resize.forEach(fn=>fn());},promoted:()=>promoted,focusCount:()=>focusCount};
}
test('mobile sheets enter top layer, clean up on close, and restore focus',()=>{
  const h=harness();h.sync();assert.equal(h.promoted(),true);assert.equal(h.attrs.get('aria-modal'),'true');
  h.panel.hidden=true;h.sync();assert.equal(h.promoted(),false);assert.equal(h.attrs.has('popover'),false);assert.equal(h.focusCount(),1);
});
test('resizing to desktop removes popover state without hiding the editor',()=>{
  const h=harness();h.sync();h.desktop();assert.equal(h.promoted(),false);assert.equal(h.attrs.has('popover'),false);assert.equal(h.panel.hidden,false);
});
test('browsers without popovers retain fixed-sheet lifecycle',()=>{
  const h=harness(false);h.sync();assert.equal(h.attrs.get('aria-modal'),'true');assert.equal(h.attrs.has('popover'),false);h.panel.hidden=true;h.sync();assert.equal(h.focusCount(),1);
});