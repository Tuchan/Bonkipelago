import './styles-href.js';
import './components/bonk-window.js';
import './components/text-header.js';
import './components/bonk-dropdown.js';
import './components/run-start-count.js';
import './components/quest-objectives.js';
import './site-shell.js';
import { installHistory, trackEdits } from './editor-history.js';
import { defaults, enemyDifficulty, questDifficulty } from './quest-difficulty.js';
import { graphData, killScore } from './difficulty-graph.js';
import { importWeights } from './difficulty-weights.js';
import { overviewScores, overviewSeries } from './quest-overview.js';
import './quest-tuning.css';
import gameData from "../../shared/game_data.json";

let weights = structuredClone(defaults);
const recordWeights = trackEdits(() => weights, value => {
  weights = value;
  status.textContent = "";
  syncWeightControls();
  refresh();
});
const container = document.querySelector('#weights');
const status = document.querySelector('#status');
const enemyA = document.querySelector('#enemy-a');
const enemyB = document.querySelector('#enemy-b');
const graphMax = document.querySelector('#graph-max');
const killCount = document.querySelector('#kill-count');
const label = id => id === "any" ? "Any enemy" : gameData.names.enemies[id];
const format = n => Number(n.toFixed(2)).toLocaleString('en-US', { maximumFractionDigits: 2 });
const weightValue = n => String(n);
const make = (tag, text, className) => {
  const el = document.createElement(tag);
  if (text != null) el.textContent = text;
  if (className) el.className = className;
  return el;
};

for (const select of [enemyA, enemyB]) {
  for (const enemy of Object.keys(weights.enemies)) {
    const option = make('option', label(enemy)); option.value = enemy; select.append(option);
  }
}
enemyA.value = 'Goblin'; enemyB.value = 'GoblinTank';

function syncWeightControls(source = null) {
  for (const el of document.querySelectorAll('[data-weight-group]')) {
    if (el !== source) el.value = weights[el.dataset.weightGroup][el.dataset.weightKey]?.[el.dataset.weightField] ?? weights[el.dataset.weightGroup][el.dataset.weightKey];
  }
  for (const card of document.querySelectorAll('[data-enemy-card]')) {
    const rate = card.querySelector('[data-weight-field=per_unit]');
    if (rate) { const name = weights.enemies[card.dataset.enemyCard].curve === 'linear' ? 'Per kill' : 'Rate at reference'; rate.closest('.lab-weight-field').querySelector('label').textContent = name; rate.setAttribute('aria-label', `${label(card.dataset.enemyCard)} ${name}`); }
    for (const field of card.querySelectorAll('.lab-curve-dependent')) field.hidden = weights.enemies[card.dataset.enemyCard].curve !== 'power';
  }
}

let fieldId = 0;
function weightField(group, key, field, value) {
  const text = { base: 'Base points', per_unit: group === 'enemies' ? 'Rate at reference' : 'Per unit', curve: 'Curve shape', exponent: 'Growth strength', reference: 'Reference kills', value: 'Points' }[field];
  const fieldWrap = make('div', null, `lab-weight-field${field === 'exponent' || field === 'reference' ? ' lab-curve-dependent' : ''}`);
  const fieldLabel = make('label', text);
  const input = document.createElement(field === 'curve' ? 'select' : 'input');
  input.id = `weight-field-${fieldId++}`; fieldLabel.htmlFor = input.id;
  if (field === 'curve') {
    for (const [value, text] of [['power', 'Accelerating'], ['linear', 'Linear']]) { const option = make('option', text); option.value = value; input.append(option); }
  } else {
    input.type = 'number'; input.min = field === 'exponent' || field === 'reference' ? '1' : '0';
    input.max = field === 'exponent' ? '3' : field === 'reference' ? '20000' : '1000000000';
    input.step = field === 'reference' ? '1' : 'any';
  }
  input.value = value;
  input.dataset.weightGroup = group; input.dataset.weightKey = key; input.dataset.weightField = field;
  input.setAttribute('aria-label', `${group === 'enemies' ? label(key) : key.replaceAll('_', ' ')} ${text}`);
  input.addEventListener('input', () => {
    if (field !== 'curve' && (input.value === '' || !input.validity.valid || !Number.isFinite(input.valueAsNumber))) return;
    const next = field === 'curve' ? input.value : input.valueAsNumber;
    if (field === 'value') weights[group][key] = next; else weights[group][key][field] = next;
    syncWeightControls(input); refresh(); recordWeights();
  });
  fieldWrap.append(fieldLabel);
  if (field === 'curve') fieldWrap.append(input);
  else {
    const controls = make('div', null, 'lab-number-controls');
    const stepSize = () => field === 'exponent' ? 0.05 : field === 'reference' ? 1 : field === 'base' ? 1 :
      Math.abs(input.valueAsNumber || 0) >= 10 ? 1 : Math.abs(input.valueAsNumber || 0) >= 1 ? 0.1 : 0.01;
    const setValue = next => {
      const bounded = Math.max(Number(input.min), Math.min(Number(input.max), next));
      input.value = String(Number(bounded.toFixed(6)));
      input.dispatchEvent(new Event('input', { bubbles: true }));
    };
    const button = (symbol, action) => {
      const el = make('button', symbol, 'lab-number-button'); el.type = 'button';
      el.setAttribute('aria-label', `${action > 0 ? 'Increase' : 'Decrease'} ${input.getAttribute('aria-label')}`);
      let timer, repeat;
      const stop = () => { clearTimeout(timer); clearInterval(repeat); };
      el.addEventListener('pointerdown', event => {
        if (event.button !== 0) return;
        event.preventDefault(); el.setPointerCapture(event.pointerId);
        const step = stepSize(); const change = () => setValue((input.valueAsNumber || 0) + action * step);
        change(); timer = setTimeout(() => { repeat = setInterval(change, 75); }, 400);
      });
      el.addEventListener('pointerup', stop); el.addEventListener('pointercancel', stop); el.addEventListener('lostpointercapture', stop);
      el.addEventListener('click', event => { if (event.detail === 0) setValue((input.valueAsNumber || 0) + action * stepSize()); });
      return el;
    };
    const drag = make('button', '↔', 'lab-number-drag'); drag.type = 'button';
    drag.setAttribute('aria-label', `Drag to adjust ${input.getAttribute('aria-label')}`);
    drag.title = 'Drag left or right to adjust';
    let startX, startValue, dragStep;
    drag.addEventListener('pointerdown', event => {
      if (event.button !== 0) return;
      event.preventDefault(); drag.setPointerCapture(event.pointerId);
      startX = event.clientX; startValue = input.valueAsNumber || 0; dragStep = stepSize();
      drag.classList.add('is-dragging');
    });
    drag.addEventListener('pointermove', event => {
      if (drag.hasPointerCapture(event.pointerId)) setValue(startValue + Math.trunc((event.clientX - startX) / 5) * dragStep);
    });
    drag.addEventListener('lostpointercapture', () => drag.classList.remove('is-dragging'));
    controls.append(button('−', -1), input, button('+', 1), drag); fieldWrap.append(controls);
  }
  return fieldWrap;
}

function enemyCard(enemy) {
  const card = make('div', null, 'lab-weight-card'); card.dataset.enemyCard = enemy;
  card.append(make('strong', label(enemy), 'lab-weight-name'));
  const fields = make('div', null, 'lab-weight-fields');
  for (const field of ['curve', 'base', 'per_unit', 'exponent', 'reference']) fields.append(weightField('enemies', enemy, field, weights.enemies[enemy][field]));
  card.append(fields); return card;
}

function drawCurveEditors() {
  const editors = document.querySelector('#curve-editors'); editors.replaceChildren();
  for (const enemy of [enemyA.value, enemyB.value]) editors.append(enemyCard(enemy));
  syncWeightControls();
}

function drawWeights() {
  container.replaceChildren();
  const titles = { kinds: 'Quest types', enemies: 'Individual enemies', tiers: 'Map tiers', modifiers: 'Other modifiers' };
  for (const group of ['kinds', 'enemies', 'tiers', 'modifiers']) {
    const section = document.createElement('details');
    const summary = make('summary', titles[group]); section.append(summary);
    const intro = group === 'enemies' ? 'Choose a curve and values for each enemy. You can also edit the two selected enemies above.' : group === 'kinds' ? 'Each quest type has a starting score and score per unit.' : group === 'modifiers' ? 'All-clear values estimate a full stage. Interactable extra run estimates extra effort when counted chests, pots or shrines exceed typical per-run capacity. Desert grave values add a route penalty for the limited Calcium encounter chain; per-kill scales with kills to the power of 1.2. Level acceleration makes XP objectives grow faster at higher levels; the rank multiplier accounts for extra characters. Equipment acceleration increases the estimate for high weapon and tome levels. Above weapon level 40, the Pot value is added for each required Pot copy. Weapon unlock step prices each expected step until a weapon you do not start with is in hand. Tome unlock step prices a named tome in the unlock order. Microwave rarity weights are normalized into chances; rarity scale controls their effect.' : 'These values are added to the score when they apply.';
    section.append(make('p', intro, 'lab-weight-help'));
    const grid = make('div', null, 'lab-grid');
    for (const [key, entry] of Object.entries(weights[group])) {
      if (group === 'enemies') { grid.append(enemyCard(key)); continue; }
      const card = make('div', null, 'lab-weight-card');
      card.append(make('strong', key.replaceAll('_', ' '), 'lab-weight-name'));
      const fields = make('div', null, 'lab-weight-fields');
      for (const [field, value] of Object.entries(typeof entry === 'object' ? entry : { value: entry })) fields.append(weightField(group, key, field, value));
      card.append(fields); grid.append(card);
    }
    section.append(grid); container.append(section);
  }
  syncWeightControls();
}

function drawChart() {
  const data = graphData([enemyA.value, enemyB.value], graphMax.valueAsNumber, weights);
  killCount.max = data.end;
  const count = Math.max(1, Math.min(data.end, Number(killCount.value) || 1));
  killCount.value = count; document.querySelector('#kill-count-value').textContent = count.toLocaleString();
  const legend = document.querySelector('#chart-legend'); legend.replaceChildren();
  const calculations = document.querySelector('#kill-calculations'); calculations.replaceChildren();
  data.series.forEach(({enemy}, i) => {
    const item = make('span', null, `lab-legend-item lab-series-${i}`);
    item.append(make('span', null, 'lab-swatch'), document.createTextNode(label(enemy))); legend.append(item);
    const w = weights.enemies[enemy];
    const score = killScore(enemy, count, weights);
    const breakdown = questDifficulty({ kind: 'kill', enemy, count }, weights).breakdown;
    const base = breakdown.objective + breakdown.tiers + breakdown.modifiers + breakdown.enemies - enemyDifficulty(w, count);
    const card = make('div', null, `lab-calc lab-series-${i}`);
    card.append(make('span', label(enemy), 'lab-calc-label'), make('strong', `${format(score)} pts`, 'lab-calc-score'));
    const formula = w.curve === 'power'
      ? `${weightValue(w.base)} base + ${weightValue(w.per_unit)} × ${count.toLocaleString()} kills × (${count.toLocaleString()} ÷ ${weightValue(w.reference)})^${format(w.exponent - 1)}`
      : `${weightValue(w.base)} base + ${count.toLocaleString()} × ${weightValue(w.per_unit)} per kill`;
    card.append(make('span', base ? `${formula} + ${format(base)} quest / tier / route` : formula, 'lab-calc-formula'));
    calculations.append(card);
  });
  const svg = document.querySelector('#chart-content'); svg.replaceChildren();
  const ns = 'http://www.w3.org/2000/svg';
  const add = (tag, attrs, text) => { const el = document.createElementNS(ns, tag); for (const [k, v] of Object.entries(attrs)) el.setAttribute(k, v); if (text != null) el.textContent = text; svg.append(el); return el; };
  const left = 62, right = 680, top = 20, bottom = 245;
  const maxScore = Math.max(1, ...data.series.flatMap(s => s.points.map(p => p.score)));
  const ceiling = Math.ceil(maxScore / 4) * 4;
  const x = n => left + ((n - 1) / Math.max(1, data.end - 1)) * (right - left);
  const y = n => bottom - n / ceiling * (bottom - top);
  for (let i = 0; i <= 4; i++) {
    const v = ceiling * i / 4, py = y(v);
    add('line', {x1:left, x2:right, y1:py, y2:py, class:'lab-chart-grid'});
    add('text', {x:left - 10, y:py + 5, 'text-anchor':'end', class:'lab-chart-tick'}, format(v));
  }
  for (const n of data.counts) add('text', {x:x(n), y:bottom + 25, 'text-anchor': n === 1 ? 'start' : n === data.end ? 'end' : 'middle', class:'lab-chart-tick'}, n.toLocaleString());
  add('text', {x:left, y:12, class:'lab-chart-tick'}, 'SCORE');
  add('line', {x1:x(count), x2:x(count), y1:top, y2:bottom, class:'lab-chart-probe'});
  data.series.forEach(({enemy,points},i) => {
    add('polyline', {points:points.map(p => `${x(p.count)},${y(p.score)}`).join(' '), class:`lab-line lab-line-${i}`});
    add('circle', {cx:x(count), cy:y(killScore(enemy, count, weights)), r:5, class:`lab-dot lab-dot-${i}`});
  });
  document.querySelector('#chart-description').textContent = `Estimated scores for ${label(enemyA.value)} and ${label(enemyB.value)} from 1 to ${data.end} kills. At ${count} kills: ${format(killScore(enemyA.value,count,weights))} and ${format(killScore(enemyB.value,count,weights))} points.`;
  const head = document.querySelector('#chart-table-head'); head.replaceChildren();
  const headRow = make('tr'); for (const h of ['Kills', ...data.series.map(s => label(s.enemy))]) headRow.append(make('th', h)); head.append(headRow);
  const body = document.querySelector('#chart-table-body'); body.replaceChildren();
  for (const n of data.counts) { const row = make('tr'); row.append(make('th', n.toLocaleString())); for (const s of data.series) row.append(make('td', format(killScore(s.enemy, n, weights)))); body.append(row); }
}

let overviewPinned = null;
let overviewHover = null;
let overviewData;
function highlightOverview() {
  const active = overviewHover || overviewPinned;
  const panel = document.querySelector('.lab-overview-panel');
  panel.classList.toggle('has-highlight', Boolean(active));
  for (const el of panel.querySelectorAll('[data-series]')) {
    el.classList.toggle('is-highlighted', el.dataset.series === active);
    if (el.tagName === 'BUTTON') el.setAttribute('aria-pressed', String(el.dataset.series === overviewPinned));
  }
  const selected = [...panel.querySelectorAll('.lab-overview-entry')].find(el => el.dataset.series === active);
  document.querySelector('#overview-active').textContent = selected ? `Highlighted: ${selected.textContent}` : 'Hover or focus a curve to follow it.';
}
function drawOverview() {
  const data = overviewSeries(weights, document.querySelector('#overview-max').valueAsNumber);
  overviewData = data;
  const target = document.querySelector('#overview-target');
  const value = document.querySelector('#overview-target-value');
  target.max = value.max = data.end;
  target.value = Math.min(Number(target.value), data.end);
  value.value = target.value;
  const svg = document.querySelector('#overview-content'); svg.replaceChildren();
  const legend = document.querySelector('#overview-legend'); legend.replaceChildren();
  const ns = 'http://www.w3.org/2000/svg';
  const add = (tag, attrs, text) => { const el = document.createElementNS(ns, tag); for (const [k,v] of Object.entries(attrs)) el.setAttribute(k,v); if (text != null) el.textContent = text; svg.append(el); return el; };
  const left = 70, right = 680, top = 20, bottom = 245;
  const maxScore = Math.max(1, ...data.series.flatMap(s => s.points.map(p => p.score)));
  const maxLog = Math.log10(1 + maxScore);
  const x = n => left + (n - 1) / Math.max(1, data.end - 1) * (right - left);
  const y = n => bottom - Math.log10(1 + n) / maxLog * (bottom - top);
  for (let i = 0; i <= 4; i++) {
    const value = 10 ** (maxLog * i / 4) - 1, py = y(value);
    add('line', { x1:left, x2:right, y1:py, y2:py, class:'lab-chart-grid' });
    add('text', { x:left - 10, y:py + 5, 'text-anchor':'end', class:'lab-chart-tick' }, format(value));
  }
  for (const n of [...new Set([1, Math.round(data.end / 4), Math.round(data.end / 2), Math.round(data.end * 3 / 4), data.end].map(n => Math.max(1,n)))]) add('text', {x:x(n), y:bottom + 25, 'text-anchor':n === 1 ? 'start' : n === data.end ? 'end' : 'middle', class:'lab-chart-tick'}, n.toLocaleString());
  add('text', {x:left, y:12, class:'lab-chart-tick'}, 'SCORE');
  add('line', {x1:x(Number(target.value)), x2:x(Number(target.value)), y1:top, y2:bottom, class:'lab-chart-probe', id:'overview-probe-line'});
  data.series.forEach((series, i) => {
    const color = `hsl(${Math.round(i * 137.508) % 360} 66% 68%)`;
    const points = series.points.map(p => `${x(p.count)},${y(p.score)}`).join(' ');
    const line = add('polyline', {points, class:'lab-overview-line', 'data-series':series.id, style:`--series-color:${color}`});
    const hit = add('polyline', {points, class:'lab-overview-hit', 'data-series':series.id});
    hit.addEventListener('pointerenter', () => { overviewHover = series.id; highlightOverview(); });
    hit.addEventListener('pointerleave', () => { overviewHover = null; highlightOverview(); });
    const button = make('button', null, 'lab-overview-entry'); button.type = 'button'; button.dataset.series = series.id;
    button.style.setProperty('--series-color', color);
    button.append(make('span', null, 'lab-overview-swatch'), make('span', series.group === 'Enemy kills' ? label(series.name) : series.name.replaceAll('_', ' ')), make('strong', '', 'lab-overview-score'));
    button.addEventListener('pointerenter', () => { overviewHover = series.id; highlightOverview(); });
    button.addEventListener('pointerleave', () => { overviewHover = null; highlightOverview(); });
    button.addEventListener('focus', () => { overviewHover = series.id; highlightOverview(); });
    button.addEventListener('blur', () => { overviewHover = null; highlightOverview(); });
    button.addEventListener('click', () => { overviewPinned = overviewPinned === series.id ? null : series.id; highlightOverview(); });
    legend.append(button);
  });
  updateOverviewTarget();
}
function updateOverviewTarget() {
  const target = Number(document.querySelector('#overview-target').value);
  const legend = document.querySelector('#overview-legend');
  const buttons = new Map([...legend.querySelectorAll('.lab-overview-entry')].map(button => [button.dataset.series, button]));
  for (const series of overviewScores(overviewData.series, target, weights)) {
    const button = buttons.get(series.id);
    button.querySelector('.lab-overview-score').textContent = series.score === null ? '-' : format(series.score);
    button.title = series.score === null ? `Maximum target: ${series.limit.toLocaleString()}` : '';
    legend.append(button);
  }
  const position = 70 + (target - 1) / Math.max(1, overviewData.end - 1) * 610;
  const line = document.querySelector('#overview-probe-line');
  line.setAttribute('x1', position); line.setAttribute('x2', position);
  document.querySelector('#overview-description').textContent = `Quest scores from 1 to ${overviewData.end}. The marker shows target ${target}. Scores below are sorted from lowest to highest.`;
  filterOverview(); highlightOverview();
}
function filterOverview() {
  const query = document.querySelector('#overview-search').value.trim().toLowerCase();
  let visible = 0;
  for (const button of document.querySelectorAll('.lab-overview-entry')) { button.hidden = !button.textContent.toLowerCase().includes(query); if (!button.hidden) visible++; }
  document.querySelector('#overview-empty').hidden = visible > 0;
}

function rank() {
  const quests = [...document.querySelectorAll('quest-objectives')].flatMap(el => el.objectives()).filter(q => q.enemy !== 'none');
  let seed = Number(document.querySelector('#seed').value) >>> 0;
  const random = () => { seed = (Math.imul(seed,1664525) + 1013904223) >>> 0; return seed / 4294967296; };
  const ranked = quests.map(q => ({q, result: questDifficulty(q, weights), roll: random()})).sort((a,b) => Number(b.result.available) - Number(a.result.available) || a.result.score - b.result.score || a.roll - b.roll);
  const previewOrder = ranked.filter(entry => entry.result.available).sort((a, b) => (1 / (1 + b.result.score / 100) + (b.roll - .5) * .3) - (1 / (1 + a.result.score / 100) + (a.roll - .5) * .3));
  const ranking = document.querySelector('#ranking'); ranking.replaceChildren();
  if (!ranked.length) { ranking.append(make('li', 'Add a quest above to see its score here.', 'lab-empty')); return; }
  const max = Math.max(1, ...ranked.map(entry => entry.result.score));
  for (const entry of ranked) {
    const {q, result} = entry;
    const li = make('li', null, 'lab-rank');
    const heading = make('div', null, 'lab-rank-heading');
    const target = q.enemies?.length > 1 ? q.enemies.map(label).join(' + ') : q.enemy ? label(q.enemy) : q.weapon || q.tome || '';
    const title = `${q.kind.replaceAll('_',' ')} ${target} ${q.seconds ?? q.level ?? q.count ?? ''}`.trim();
    const name = make('div'); name.append(make('strong', title, 'lab-rank-name'), make('span', result.available ? `${q.scope === 'character' ? 'Per character' : 'Global'} · preview rank ${previewOrder.indexOf(entry) + 1}` : 'No selected tier contains an eligible enemy. Change the tiers or targets.', 'lab-rank-meta'));
    if (!result.available) { heading.append(name); li.append(heading); ranking.append(li); continue; }
    heading.append(name, make('strong', `${format(result.score)} pts`, 'lab-rank-points')); li.append(heading);
    const bar = make('div', null, 'lab-score-bar'); bar.setAttribute('aria-hidden', 'true');
    for (const [key, value] of Object.entries(result.breakdown)) { const part = make('span', null, `lab-bar-${key}`); part.style.width = `${value / max * 100}%`; bar.append(part); }
    li.append(bar);
    const parts = make('div', null, 'lab-rank-parts');
    for (const [key, value] of Object.entries(result.breakdown)) parts.append(make('span', `${key === 'modifiers' ? 'Other' : key} ${format(value)}`, `lab-part-${key}`));
    li.append(parts); ranking.append(li);
    const runs = result.details?.interactable_runs;
    if (runs) li.append(make('div', `Estimated route: ${runs.tier} · ${runs.baseline_per_run} baseline per full run · ${format(runs.estimated_extra_runs)} estimated extra runs · +${format(runs.added_score)} points. Actual counts vary.`, 'lab-rank-meta'));
    const microwave = result.details?.microwave;
    if (microwave) li.append(make('div', `Estimated route: ${microwave.tier} · ${format(microwave.baseline_per_run)} microwaves per full run · ${format(microwave.expected_matching_per_run)} matching the selected rarities on average. Actual counts vary.`, 'lab-rank-meta'));
    const gear = result.details?.equipment;
    if (gear) {
      const band = gear.band === 'character' ? "another character's weapon" : gear.band === 'item' ? 'a weapon unlock' : 'a tome unlock';
      li.append(make('div', `Expected unlock: ${band} · step ${format(gear.steps)} · +${format(gear.added_score)} points.`, 'lab-rank-meta'));
    }
  }
}
function refresh() { drawChart(); drawOverview(); rank(); }
for (const el of [enemyA, enemyB]) el.addEventListener('input', () => { drawCurveEditors(); drawChart(); });
for (const el of [graphMax, killCount]) el.addEventListener('input', drawChart);
graphMax.addEventListener('change', () => { graphMax.value = graphData([], graphMax.valueAsNumber, weights).end; drawChart(); });
document.querySelector('#overview-max').addEventListener('input', drawOverview);
document.querySelector('#overview-max').addEventListener('change', event => { event.target.value = overviewSeries(weights, event.target.valueAsNumber).end; drawOverview(); });
document.querySelector('#overview-target').addEventListener('input', event => { document.querySelector('#overview-target-value').value = event.target.value; updateOverviewTarget(); });
document.querySelector('#overview-target-value').addEventListener('input', event => {
  const count = event.target.valueAsNumber;
  if (!Number.isInteger(count) || count < 1 || count > overviewData.end) return;
  document.querySelector('#overview-target').value = count; updateOverviewTarget();
});
document.querySelector('#overview-target-value').addEventListener('change', event => {
  const count = Math.max(1, Math.min(overviewData.end, Math.round(event.target.valueAsNumber) || 1));
  event.target.value = document.querySelector('#overview-target').value = count; updateOverviewTarget();
});
document.querySelector('#overview-search').addEventListener('input', filterOverview);
document.addEventListener('quest-change', rank);
document.querySelector('#seed').addEventListener('input', rank);
document.querySelector('#reset').addEventListener('click', () => { weights = structuredClone(defaults); drawWeights(); drawCurveEditors(); refresh(); recordWeights(); status.textContent = 'Defaults restored.'; });
document.querySelector('#export').addEventListener('click', () => { const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([JSON.stringify(weights,null,2)+'\n'],{type:'application/json'})); a.download = 'difficulty_weights.json'; a.click(); URL.revokeObjectURL(a.href); });
document.querySelector('#import').addEventListener('change', async event => { try { weights = importWeights(JSON.parse(await event.target.files[0].text())); drawWeights(); drawCurveEditors(); refresh(); recordWeights(); status.textContent = 'Weights imported locally.'; } catch (e) { status.textContent = `Import failed: ${e.message}`; } event.target.value = ''; });
drawWeights(); drawCurveEditors(); refresh();
queueMicrotask(installHistory);
