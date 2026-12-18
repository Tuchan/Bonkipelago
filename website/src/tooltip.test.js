import test from 'node:test';
import assert from 'node:assert/strict';
import vm from 'node:vm';
import {readFileSync} from 'node:fs';
function setup(illustration) {
  const nodes=[];
  function node() {
    const handlers=new Map(), classes=new Set();
    return {style:{},offsetWidth:200,offsetHeight:60,children:[],classList:{add:(...ns)=>ns.forEach(n=>classes.add(n)),remove:(...ns)=>ns.forEach(n=>classes.delete(n)),toggle:(n,on)=>on?classes.add(n):classes.delete(n),contains:n=>classes.has(n)},
      set textContent(value){this.text=value;this.children=[];},get textContent(){return this.text;},
      prepend(n){this.children.unshift(n);n.remove=()=>{this.children=this.children.filter(child=>child!==n);};},
      setAttribute(name,value){this[name]=value;},matches:()=>false,appendChild(n){this.children.push(n);},contains(n){return this===n;},getBoundingClientRect:()=>({top:100,bottom:130,left:10,width:200,height:30}),
      addEventListener(event,fn){handlers.set(event,fn);},fire(event,detail={}){handlers.get(event)?.(detail);}};
  }
  const label=node();
  label.closest=()=>({getBoundingClientRect:()=>({top:50,bottom:180,height:130,left:10,width:200})});
  const document={...node(),documentElement:{clientWidth:375},createElement(){const n=node();nodes.push(n);return n;},body:{appendChild(){}}};
  const window={...node(),matchMedia:()=>({matches:false}),innerWidth:390,innerHeight:800,scrollX:0,scrollY:0,setTimeout:()=>1};
  const context=vm.createContext({document,window,clearTimeout(){},helpIcon:'help.svg',label,illustration});
  const source=readFileSync(new URL('./tooltip.js',import.meta.url),'utf8').replace(/^import .*;\n/,'').replace('export function','function');
  vm.runInContext(source+'\nattachTooltip(label,()=>"Help text",illustration);',context);
  return {label,document,window,nodes,tooltip:()=>nodes.find(n=>n.className==='bonk-tooltip')};
}
test('first touch stays open despite focus, second touch closes',()=>{
  const h=setup();h.label.fire('pointerdown');h.label.fire('focusin');assert.equal(h.tooltip(),undefined);
  h.label.fire('click');assert.equal(h.tooltip().classList.contains('is-in'),true);
  h.label.fire('pointerdown');h.label.fire('click');assert.equal(h.tooltip().classList.contains('is-in'),false);
});
test('keyboard focus still opens help and Escape dismisses it',()=>{
  const h=setup();h.label.fire('focusin');assert.equal(h.tooltip().classList.contains('is-in'),true);
  h.document.fire('keydown',{key:'Escape'});assert.equal(h.tooltip().classList.contains('is-in'),false);
});
test('live examples are created on open and refreshed when reopened',()=>{
  let cost=2, renders=0;
  const h=setup(()=>{ renders++; return {cost,offsetHeight:90}; });
  assert.equal(renders,0);
  h.label.fire('focusin');
  assert.equal(h.tooltip().children[0].cost,2);
  h.label.fire('focusout');
  cost=9;
  h.label.fire('focusin');
  assert.equal(h.tooltip().children[0].cost,9);
  assert.equal(h.tooltip().textContent,'Help text');
});
test('empty or oversized live examples leave the explanation visible',()=>{
  for(const example of [null,{offsetHeight:90}]){
    const h=setup(()=>example);
    h.window.innerHeight=250;
    h.label.fire('focusin');
    assert.equal(h.tooltip().children.length,0);
    assert.equal(h.tooltip().textContent,'Help text');
    assert.equal(h.tooltip().style.top,example ? '190px' : '90px');
  }
});
test('illustrated help loads on demand below the entire row and keeps the text if the image fails',()=>{
  const h=setup({src:'pots.webp',alt:'Two pots'});
  assert.equal(h.nodes.some(n=>n.src==='pots.webp'),false);
  h.label.fire('click');
  const tip=h.tooltip();
  const [frame]=tip.children;
  const [image]=frame.children;
  assert.equal(image.src,'pots.webp');
  assert.equal(image.alt,'');
  assert.equal(frame['aria-label'],'Two pots');
  assert.equal(tip.style.top,'190px');
  assert.equal(tip.classList.contains('is-below'),true);
  image.fire('error');
  assert.equal(tip.children.length,0);
  assert.equal(tip.textContent,'Help text');
});
test('paired hints load together and drop the whole comparison if the second image fails',()=>{
  const h=setup({src:'shrine.webp',second:'offer.webp',alt:'Only Damage is available',layout:'detail',ratio:'11 / 4'});
  assert.equal(h.nodes.some(n=>n.src==='shrine.webp'||n.src==='offer.webp'),false);
  h.label.fire('focusin');
  const [frame]=h.tooltip().children;
  assert.equal(frame.role,'img');
  assert.equal(frame['aria-label'],'Only Damage is available');
  assert.equal(frame['data-layout'],'detail');
  assert.equal(frame.style.aspectRatio,'11 / 4');
  assert.deepEqual(frame.children.map(n=>n.src),['shrine.webp','offer.webp']);
  frame.children[1].fire('error');
  assert.equal(h.tooltip().children.length,0);
  assert.equal(h.tooltip().textContent,'Help text');
});
test('regular chests share one row with their names in the accessible description',()=>{
  const html=readFileSync(new URL('../index.html',import.meta.url),'utf8');
  const [chests]=html.match(/<setting-enum\b[^>]*id="chests"[^>]*>/);
  const attrs=Object.fromEntries([...chests.matchAll(/hint-(\w+)="([^"]+)"/g)].map(([,name,value])=>[name,value]));
  const h=setup({src:attrs.image,second:attrs.second,alt:attrs.alt,ratio:attrs.ratio,layout:attrs.layout});
  h.label.fire('click');
  const [frame]=h.tooltip().children;
  assert.equal(frame['data-layout'],'pair');
  assert.equal(frame.style.aspectRatio,'24 / 5');
  assert.match(frame['aria-label'],/Normal.*Free.*Crypt.*Ghost/);
  assert.deepEqual(frame.children.map(n=>n.src),['assets/guide/chests.webp','assets/guide/chests-special.webp']);
});
test('every Unlocks setting has an illustration and all guide screenshots ship with the website',()=>{
  const html=readFileSync(new URL('../index.html',import.meta.url),'utf8');
  const unlocks=html.split('<text-header text="Unlocks">')[1].split('</bonk-window>')[0];
  const settings=unlocks.match(/<setting-enum\b[^>]*>/g);
  for(const setting of settings) assert.match(setting,/hint-image="/);
  for(const [setting] of html.matchAll(/<setting-enum\b[^>]*hint-image="[^>]*>/g)){
    assert.match(setting,/hint-alt="[^"]+"/);
    for(const [,path] of setting.matchAll(/hint-(?:image|second)="([^"]+)"/g)){
      const file=readFileSync(new URL('../public/'+path,import.meta.url));
      assert.equal(file.toString('ascii',8,12),'WEBP',path);
    }
  }
});
test('short screens keep the help text and resizing dismisses the illustrated hint',()=>{
  const h=setup({src:'pots.webp',alt:'Two pots'});
  h.window.innerHeight=250;
  h.label.fire('focusin');
  assert.equal(h.tooltip().children.length,0);
  assert.equal(h.tooltip().textContent,'Help text');
  h.window.fire('resize');
  assert.equal(h.tooltip().classList.contains('is-in'),false);
});
