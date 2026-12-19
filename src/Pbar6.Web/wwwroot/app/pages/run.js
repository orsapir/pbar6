import { describeDates } from '../commands/dateFields.js';
import { runButtons } from '../commands/runButtons.js';
import { get } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { count, duration, plural, secondsBetween, time } from '../common/format.js';
import { poll } from '../common/poll.js';
import { notice, showProblem } from '../parts/dialogs.js';
import { facts, observe, passes } from '../parts/runProgress.js';
import { isAbandoned, isActive, stateMark } from '../parts/runStates.js';
import { speedChart } from '../parts/speedChart.js';
import { link } from '../router.js';
import { nameOf } from './runs.js';

const outcomeNames = { written: 'Written', alreadyRight: 'Already right', filtered: 'Filtered by the script', missing: 'Missing in a database', goneFromSource: 'Gone from the source', putAside: 'Put aside' };
const secondsBetweenCharts = 10;
const mostItems = 1000;
const secondsUntilLost = 100;

export function runPage(place, id, target) {
  const path = `/api/places/${encodeURIComponent(place)}/runs/${id}`;
  const [status, messages, progress, outcomes, chart, below] = Array.from({ length: 6 }, () => h('div'));
  const head = h('header', { class: 'page-head' });
  const side = h('div', { class: 'side' });
  const grid = h('div', { class: 'run-grid', hidden: true },
    h('div', {}, messages, block('Progress', progress), block('What happened to the records', outcomes), block('Records per second', chart)), side);
  let shown = '';
  let chartAt = -Infinity;
  show(target, h('a', { class: 'back', href: link(place, 'runs') }, 'All runs'), status, head, grid, below);

  return poll(async () => {
    try {
      const details = await get(path);
      if (isActive(details.run)) observe(place, details.run);
      const isNew = JSON.stringify(details) !== shown;
      shown = JSON.stringify(details);
      show(status);
      if (isNew || isActive(details.run)) render(details);
      if (isNew) await refreshChart(isActive(details.run));
    } catch (problem) {
      showProblem(status, problem);
    }
  }, 1500);

  async function refreshChart(mayWait) {
    const now = performance.now() / 1000;
    if (mayWait && now - chartAt < secondsBetweenCharts) return;
    chartAt = now;
    show(chart, speedChart(await get(`${path}/speed`)));
  }

  function render({ run, workers, items, hasSameVersion }) {
    grid.hidden = false;
    show(head, h('div', { class: 'words' }, h('h1', {}, nameOf(run)), h('div', { class: 'facts' }, stateMark(run), isActive(run) && facts(place, run))), h('div', { class: 'buttons' }, runButtons(place, run)));
    show(messages, explain(run, workers, hasSameVersion));
    messages.hidden = !messages.hasChildNodes();
    show(progress, passes(run, true));
    show(outcomes, describeOutcomes(run));
    show(side, block('This run', describeRun(place, run)), workers.length > 0 && block('Workers', describeWorkers(workers)));
    show(below, items.length > 0 && describeItems(run, items));
  }
}

function block(title, content) {
  return h('section', { class: 'panel block' }, h('h2', {}, title), content);
}

function explain(run, workers, hasSameVersion) {
  if (isAbandoned(run)) return notice('No worker was seen for a while. Nothing is lost. "Work on it" goes on at the same place.');
  if (run.reason && !isActive(run)) return notice(run.reason);
  const lost = isActive(run) ? workers.filter(worker => worker.secondsSinceSeen > secondsUntilLost && worker.heldChunks > 0) : [];
  if (lost.length > 0) return notice(`${plural(lost.length, 'worker is', 'workers are')} gone and still ${lost.length === 1 ? 'holds' : 'hold'} parts of the run. The other workers take them over 5 minutes after the last sign of life.`);
  return !hasSameVersion && isActive(run) && notice('This run works with another version of the script than the one on these pages. It was started from another image.');
}

function describeOutcomes(run) {
  const list = [
    ['Read', run.work.read],
    ...Object.entries(outcomeNames).map(([key, name]) => [name, run.work[key]]),
    ['Removed again', run.removed],
    ['Written again in the second pass', run.secondPass.written],
  ].filter(([, number], index) => index === 0 || number > 0);
  return h('dl', { class: 'outcomes' }, list.map(([name, number]) => h('div', {}, h('dt', {}, name), h('dd', {}, count(number)))));
}

function describeRun(place, run) {
  const end = isActive(run) ? new Date() : run.lastChunkAt;
  const list = [
    ['Script', h('a', { href: link(place, 'scripts', run.script) }, run.script)],
    ['Variant', run.variant],
    ['Dates', describeDates(run.from, run.until)],
    ['Undo', run.state === 'forgotten' || !run.keepsOldValues ? 'Not possible, no old values are kept' : 'Possible, the old values are kept'],
    ['Started', time(run.startedAt)],
    [isActive(run) ? 'Working for' : 'Took', end && duration(secondsBetween(run.startedAt, end))],
    ['Name', h('span', { class: 'mono small' }, run.name)],
    ['Version of the script', h('span', { class: 'mono small' }, run.version.slice(0, 10))],
  ].filter(([, value]) => value);
  return h('dl', {}, list.map(([name, value]) => h('div', {}, h('dt', {}, name), h('dd', {}, value))));
}

function describeWorkers(workers) {
  return h('dl', {}, workers.map(worker => h('div', {}, h('dt', { class: 'mono' }, worker.name), h('dd', { class: 'small' }, `${plural(worker.heldChunks, 'part', 'parts')}, seen ${duration(worker.secondsSinceSeen)} ago`))));
}

function describeItems(run, items) {
  const groups = new Map();
  for (const item of items) {
    const key = `${item.state}|${item.reason.replace(/\d[\d.,:T-]*/g, '#')}`;
    groups.set(key, [...(groups.get(key) ?? []), item]);
  }
  const sorted = [...groups.values()].sort((one, other) => other.length - one.length);
  return h('section', { class: 'section' },
    h('header', {}, h('h2', {}, 'Records that were not written'), h('span', { class: 'small' }, `${count(run.openItems)} need a decision${items.length >= mostItems ? `. The first ${count(mostItems)} are shown` : ''}`)),
    h('div', { class: 'panel scroll' }, h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, h('th', { class: 'right' }, 'Records'), h('th', {}, 'Reason'), h('th', {}, 'Examples'), h('th', {}, 'State'))),
      h('tbody', {}, sorted.map(group => h('tr', {},
        h('td', { class: 'right' }, count(group.length)),
        h('td', {}, group[0].reason),
        h('td', { class: 'mono' }, group.slice(0, 4).map(item => item.recordId).join(', ')),
        h('td', {}, describeItemState(group[0]))))))));
}

function describeItemState(item) {
  if (item.state === 'accepted') return `Accepted by ${item.acceptedBy}: ${item.comment}`;
  return item.state === 'onlyReported' ? 'Only reported' : 'Open';
}
