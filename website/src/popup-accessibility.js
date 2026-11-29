// Shared mobile-sheet focus and background interaction lifecycle.
let active = null;
let restore = null;
let inertNodes = [];
const focusable = panel => [...panel.querySelectorAll('button,[tabindex="0"],input,select,textarea')]
  .filter(el => !el.disabled && el.getAttribute('aria-disabled') !== 'true' && el.getClientRects().length);
function sync() {
  const next = window.matchMedia('(max-width: 720px)').matches
    ? [...document.querySelectorAll('.mobile-fullscreen:not([hidden])')].find(el=>el.getClientRects().length) : null;
  if (next === active) return;
  for (const [node, prior] of inertNodes) node.inert = prior;
  inertNodes = [];
  active?.removeAttribute('aria-modal');
  if (active?.hasAttribute('popover')) {
    if (active.matches(':popover-open')) active.hidePopover();
    active.removeAttribute('popover');
  }
  const prior = restore;
  active = next;
  restore = null;
  if (!next) { if (prior?.isConnected) prior.focus({preventScroll:true}); return; }
  restore = document.activeElement;
  next.setAttribute('aria-modal','true');
  // Safari can clip nested fixed elements at their window/scroll ancestors.
  // Top-layer popovers keep DOM ancestry/events while escaping those clip regions.
  if (typeof next.showPopover === 'function') {
    next.setAttribute('popover','manual');
    next.showPopover();
  }
  for (let node=next; node?.parentElement && node !== document.body; node=node.parentElement) {
    for (const sibling of node.parentElement.children) {
      if (sibling === node) continue;
      inertNodes.push([sibling,sibling.inert]); sibling.inert=true;
    }
  }
  focusable(next)[0]?.focus({preventScroll:true});
}
new MutationObserver(sync).observe(document.body,{subtree:true,childList:true,attributes:true,attributeFilter:['hidden','class']});
window.addEventListener('resize',sync);
document.addEventListener('keydown',event=>{
  if (!active || event.key !== 'Tab') return;
  const nodes=focusable(active); const first=nodes[0], last=nodes.at(-1);
  if (!first) {event.preventDefault();return;}
  if (event.shiftKey && document.activeElement===first) {event.preventDefault();last.focus();}
  else if (!event.shiftKey && document.activeElement===last) {event.preventDefault();first.focus();}
});

// Follow the visible phone viewport as Safari's browser chrome/keyboard resizes it.
function sizeSheets() {
  const view = window.visualViewport;
  if (view && view.scale !== 1) return; // Preserve the user's pinch zoom.
  document.documentElement.style.setProperty('--mobile-sheet-height', `${view?.height || window.innerHeight}px`);
  document.documentElement.style.setProperty('--mobile-sheet-top', `${view?.offsetTop || 0}px`);
}
sizeSheets();
window.addEventListener('resize', sizeSheets);
window.visualViewport?.addEventListener('resize', sizeSheets);
window.visualViewport?.addEventListener('scroll', sizeSheets);