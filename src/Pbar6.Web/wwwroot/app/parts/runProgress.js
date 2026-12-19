import { h } from '../common/dom.js';
import { count, duration, percent, plural, shortCount } from '../common/format.js';
import { describePhase, isActive } from './runStates.js';

const keptSeconds = 25;
const samples = new Map();

export function observe(place, run) {
  const key = `${place}/${run.id}`;
  const now = performance.now() / 1000;
  const read = run.work.read + run.secondPass.read + run.undo.read;
  const known = (samples.get(key) ?? []).filter(sample => now - sample.now <= keptSeconds && sample.read <= read);
  known.push({ now, read });
  samples.set(key, known);
}

export function passes(run, isLarge = false) {
  if (run.phase === 'undo') return undoPass(run);
  return h('div', { class: `passes ${isLarge ? 'large' : ''}` },
    pass('First pass', '', run.work.read, run.records, run.phase === 'work' && isActive(run), isLarge),
    pass('Second pass', 'second', run.secondPass.read, run.records, run.phase === 'secondPass' && isActive(run), isLarge));
}

export function facts(place, run) {
  const speed = findSpeed(place, run);
  const left = Math.max(0, run.records - run.work.read) + Math.max(0, run.records - run.secondPass.read);
  return h('div', { class: 'facts' },
    h('span', {}, describePhase(run)),
    speed !== null && h('span', {}, h('b', {}, shortCount(speed)), ' records per second'),
    speed > 0 && run.phase !== 'undo' && left > 0 && h('span', {}, 'about ', h('b', {}, duration(left / speed)), ' left'),
    h('span', {}, h('b', {}, count(run.liveProcesses)), run.liveProcesses === 1 ? ' worker' : ' workers'),
    run.openItems > 0 && h('span', {}, h('b', {}, count(run.openItems)), run.openItems === 1 ? ' needs a decision' : ' need a decision'));
}

function findSpeed(place, run) {
  const known = samples.get(`${place}/${run.id}`) ?? [];
  if (known.length < 2) return null;
  const [first, last] = [known[0], known.at(-1)];
  return last.now - first.now < 1.5 ? null : (last.read - first.read) / (last.now - first.now);
}

function pass(name, kind, read, total, isNow, isLarge) {
  const share = percent(read, total);
  const bar = h('div', { class: 'fill' });
  bar.style.width = `${share}%`;
  return h('div', { class: `pass ${kind} ${isNow ? 'now' : ''}` },
    h('span', {}, name),
    h('div', { class: 'track', role: 'progressbar', 'aria-label': name, 'aria-valuenow': share, 'aria-valuemin': 0, 'aria-valuemax': 100 }, bar),
    h('span', { class: 'share' }, isLarge && h('span', { class: 'long quiet' }, `${shortCount(Math.min(read, total))} of ${shortCount(total)}   `), `${share}%`));
}

function undoPass(run) {
  return h('p', { class: 'facts' }, h('span', {}, h('b', {}, count(run.undo.written + run.undo.removed)), ` changed records are back as before. ${plural(run.undo.read, 'record', 'records')} looked at.`));
}
