import { describeDates } from '../commands/dateFields.js';
import { runButtons } from '../commands/runButtons.js';
import { get } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { count, duration, secondsBetween, time } from '../common/format.js';
import { icon } from '../common/icons.js';
import { poll } from '../common/poll.js';
import { findPlace } from '../common/session.js';
import { showProblem } from '../parts/dialogs.js';
import { facts, observe, passes } from '../parts/runProgress.js';
import { isAbandoned, isActive, stateMark } from '../parts/runStates.js';
import { goTo, link } from '../router.js';

export function nameOf(run) {
  return `${run.script}${run.variant ? ` (${run.variant})` : ''}${run.isWhole ? '' : ', small run'}`;
}

export function runsPage(place, target) {
  const status = h('div');
  const live = h('div', { class: 'page' });
  const ended = h('div');
  const search = h('input', { type: 'search', 'aria-label': 'Filter by script', placeholder: 'Filter by script', oninput: () => showEnded() });
  const endedSection = h('section', { class: 'section', hidden: true }, h('header', { class: 'run-line' }, h('h2', {}, 'Ended'), h('div', {}, search)), ended);
  let runs = [];
  let endedBefore = '';
  show(target,
    h('header', { class: 'page-head' },
      h('div', { class: 'words' }, h('h1', {}, 'Runs'), h('p', { class: 'quiet' }, `Every run on ${place}, no matter where it was started.`)),
      h('a', { class: 'button main', href: link(place, 'new') }, icon('plus'), 'New script')),
    status, live, endedSection);
  show(live, h('div', { class: 'panel empty' }, `Reading the runs of ${place}.`));

  return poll(async () => {
    try {
      runs = await get(`/api/places/${encodeURIComponent(place)}/runs`);
      runs.filter(isActive).forEach(run => observe(place, run));
      show(status);
      render();
    } catch (problem) {
      if (runs.length === 0) show(live);
      showProblem(status, problem);
    }
  }, 2000);

  function render() {
    endedSection.hidden = runs.length === 0;
    show(live, runs.length === 0 ? nothingYet(place) : [working(place, runs.filter(isActive)), waiting(place, runs)]);
    const now = JSON.stringify(runs.filter(run => !isActive(run)));
    if (now !== endedBefore) showEnded();
    endedBefore = now;
  }

  function showEnded() {
    const wanted = search.value.trim().toLowerCase();
    const found = runs.filter(run => !isActive(run) && run.scriptName.toLowerCase().includes(wanted));
    show(ended, found.length > 0 ? table(place, found) : h('div', { class: 'panel empty' }, wanted ? `No ended run of "${search.value}".` : 'No run has ended yet.'));
  }
}

function working(place, active) {
  return section('Working now', active.length, active.length === 0
    ? h('div', { class: 'panel empty' }, 'No run is working.')
    : h('ul', { class: 'panel run-list' }, active.map(run => h('li', {},
      h('div', { class: 'run-line' }, h('a', { class: 'name', href: link(place, 'runs', run.id) }, nameOf(run)), stateMark(run)),
      datesOf(run) && h('p', { class: 'quiet' }, datesOf(run)),
      passes(run),
      facts(place, run),
      isAbandoned(run) && h('div', { class: 'run-line' }, h('span', { class: 'quiet' }, 'No worker was seen for a while. Nothing is lost, and any worker can go on.'), h('div', { class: 'buttons' }, runButtons(place, run)))))));
}

function waiting(place, runs) {
  const newest = new Map();
  for (const run of runs) if (!newest.has(subjectOf(run))) newest.set(subjectOf(run), run);
  const found = [...newest.values()].filter(run => run.state === 'needsDecision' || run.state === 'stopped');
  return found.length > 0 && section('Waiting for you', found.length, h('ul', { class: 'panel run-list' }, found.map(run => h('li', {},
    h('div', { class: 'run-line' }, h('a', { class: 'name', href: link(place, 'runs', run.id) }, nameOf(run)), stateMark(run)),
    datesOf(run) && h('p', { class: 'quiet' }, datesOf(run)),
    run.reason && h('p', { class: 'quiet' }, run.reason),
    h('div', { class: 'buttons' }, h('a', { class: 'button', href: link(place, 'runs', run.id) }, 'Look at it'))))));
}

function subjectOf(run) {
  return `${run.scriptName}|${run.from ?? ''}|${run.until ?? ''}`;
}

function datesOf(run) {
  return describeDates(run.from, run.until);
}

function table(place, ended) {
  return h('div', { class: 'panel scroll' }, h('table', { class: 'table' },
    h('thead', {}, h('tr', {}, h('th', {}, 'Script'), h('th', {}, 'State'), h('th', { class: 'right' }, 'Records'), h('th', { class: 'right' }, 'Written'), h('th', { class: 'right' }, 'Started'), h('th', { class: 'right' }, 'Took'))),
    h('tbody', {}, ended.map(run => h('tr', { class: 'link', onclick: () => goTo(place, 'runs', run.id) },
      h('td', {}, h('a', { href: link(place, 'runs', run.id) }, nameOf(run)), datesOf(run) && h('div', { class: 'small quiet' }, datesOf(run))),
      h('td', {}, stateMark(run)),
      h('td', { class: 'right' }, count(run.records)),
      h('td', { class: 'right' }, count(run.work.written + run.secondPass.written)),
      h('td', { class: 'right' }, time(run.startedAt)),
      h('td', { class: 'right' }, run.lastChunkAt ? duration(secondsBetween(run.startedAt, run.lastChunkAt)) : ''))))));
}

function section(title, number, content) {
  return h('section', { class: 'section' }, h('header', {}, h('h2', {}, title), number > 0 && h('span', { class: 'small' }, count(number))), content);
}

function nothingYet(place) {
  const { isProduction } = findPlace(place);
  return h('div', { class: 'panel empty' }, h('h2', {}, `No run on ${place} yet`),
    h('p', {}, isProduction ? 'Choose a script, try it on a few records, and start a small run.' : 'Is pbar new here? Test it first, in small steps with made-up records. Then choose a script and try it on a few records.'),
    h('div', { class: 'buttons' }, !isProduction && h('a', { class: 'button main', href: link(place, 'test') }, 'Test pbar'), h('a', { class: `button ${isProduction ? 'main' : ''}`, href: link(place, 'scripts') }, 'Choose a script')));
}
