import { h, s, show } from '../common/dom.js';
import { clock, count, shortCount } from '../common/format.js';

const [width, height, left, bottom, top] = [760, 190, 48, 22, 8];
const kinds = { work: 'first', sweepAfterWork: 'first', secondPass: 'second', sweepAfterSecondPass: 'second', undo: 'undo' };
const names = { first: 'First pass', second: 'Second pass', undo: 'Undo' };

export function speedChart(history) {
  const columns = toColumns(history);
  if (columns.length < 3) return h('p', { class: 'quiet' }, 'The speed shows up here after a few finished parts of the run.');
  const highest = niceCeiling(Math.max(...columns.map(column => column.total)));
  const used = [...new Set(columns.flatMap(column => column.parts.map(part => part.kind)))];
  const tip = h('div', { class: 'tip', hidden: true });
  return h('div', { class: 'section' },
    used.length > 1 && h('div', { class: 'legend' }, used.map(kind => h('span', {}, h('i', { class: kind }), names[kind]))),
    h('div', { class: 'chart' }, draw(columns, highest, tip), tip),
    h('details', {}, h('summary', {}, 'Show as a table'), table(columns)));
}

function toColumns({ secondsPerPoint, points }) {
  if (points.length === 0) return [];
  const step = secondsPerPoint * 1000;
  const start = new Date(points[0].from).getTime();
  const end = new Date(points.at(-1).from).getTime();
  const columns = Array.from({ length: Math.round((end - start) / step) + 1 }, (_, index) => ({ from: start + index * step, parts: [], total: 0 }));
  for (const point of points) {
    const column = columns[Math.round((new Date(point.from).getTime() - start) / step)];
    const speed = point.records / secondsPerPoint;
    const known = column.parts.find(part => part.kind === kinds[point.phase]);
    if (known) known.speed += speed;
    else column.parts.push({ kind: kinds[point.phase], speed });
    column.total += speed;
  }
  return columns;
}

function draw(columns, highest, tip) {
  const toY = speed => height - bottom - (speed / highest) * (height - bottom - top);
  const slot = (width - left) / columns.length;
  const bar = Math.max(1, Math.min(24, slot - 2));
  const hide = () => { tip.hidden = true; };
  return s('svg', { viewBox: `0 0 ${width} ${height}`, role: 'img', 'aria-label': `Records per second over time, at most ${shortCount(highest)}` },
    [0, highest / 2, highest].map(tick => [
      s('line', { class: 'grid', x1: left, x2: width, y1: toY(tick), y2: toY(tick) }),
      s('text', { x: left - 8, y: toY(tick) + 4, 'text-anchor': 'end' }, shortCount(tick)),
    ]),
    columns.map((column, index) => {
      const explain = event => place(tip, event.currentTarget, column);
      return s('g', { class: 'column', tabindex: column.total ? 0 : undefined, onpointerenter: explain, onfocus: explain, onpointerleave: hide, onblur: hide },
        s('rect', { class: 'hit', x: left + index * slot, y: 0, width: slot, height: height - bottom }),
        stack(column, left + index * slot + (slot - bar) / 2, bar, toY));
    }),
    s('text', { x: left, y: height - 4 }, clock(columns[0].from)),
    s('text', { x: width, y: height - 4, 'text-anchor': 'end' }, clock(columns.at(-1).from)));
}

function stack(column, x, bar, toY) {
  let below = 0;
  return column.parts.map(part => {
    const y = toY(below + part.speed);
    const size = toY(below) - y;
    below += part.speed;
    return s('rect', { class: `bar ${part.kind}`, x, y, width: bar, height: Math.max(0, size), rx: Math.min(3, bar / 3) });
  });
}

function place(tip, target, column) {
  show(tip, h('b', {}, `${count(Math.round(column.total))} per second`), column.parts.map(part => names[part.kind]).join(', ') || 'No part was finished', ` · ${clock(column.from)}`);
  tip.hidden = false;
  const frame = tip.parentElement.getBoundingClientRect();
  const box = target.getBoundingClientRect();
  const middle = box.left - frame.left + box.width / 2 - tip.offsetWidth / 2;
  tip.style.transform = `translate(${Math.max(0, Math.min(frame.width - tip.offsetWidth, middle))}px, -6px)`;
}

function table(columns) {
  return h('div', { class: 'scroll' }, h('table', { class: 'table' },
    h('thead', {}, h('tr', {}, h('th', {}, 'Time'), h('th', {}, 'Part'), h('th', { class: 'right' }, 'Records per second'))),
    h('tbody', {}, columns.flatMap(column => column.parts.map(part => h('tr', {}, h('td', {}, clock(column.from)), h('td', {}, names[part.kind]), h('td', { class: 'right' }, count(Math.round(part.speed)))))))));
}

function niceCeiling(value) {
  const unit = 10 ** Math.floor(Math.log10(Math.max(1, value)));
  return [1, 2, 4, 5, 10].map(step => step * unit).find(step => step >= value);
}
