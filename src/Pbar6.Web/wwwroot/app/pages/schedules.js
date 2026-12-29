import { get, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { time } from '../common/format.js';
import { icon } from '../common/icons.js';
import { poll } from '../common/poll.js';
import { findPlace, session } from '../common/session.js';
import { notice, openDialog, showProblem } from '../parts/dialogs.js';
import { askPerson } from '../parts/questions.js';
import { jobMark } from '../parts/runStates.js';
import { link } from '../router.js';
import { describeHours, describeRhythm } from '../schedules/rhythm.js';
import { openSchedule } from '../schedules/scheduleDialog.js';

export function schedulesPage(place, scriptName, target) {
  const path = `/api/places/${encodeURIComponent(place)}/schedules`;
  const status = h('div');
  const body = h('div', { class: 'page' }, h('div', { class: 'panel empty' }, 'Reading the schedules.'));
  const mayChange = !findPlace(place).isProduction || session.mayChangeProduction;
  let scripts = [];
  let shown = '';
  const add = () => openSchedule({ place, scripts, scriptName, added: refresh });
  const addButton = h('button', { class: 'button main', disabled: true, onclick: add }, icon('plus'), 'New schedule');
  show(target,
    h('header', { class: 'page-head' }, h('div', { class: 'words' }, h('h1', {}, 'Schedules'), h('p', { class: 'quiet' }, `Scripts that start by themselves on ${place}, again and again.`)), addButton),
    !session.isDeployed && notice('These pages run on your computer, and nothing starts by itself here. The workers of the deployed pages start the schedules.'),
    status, body);
  get('/api/scripts').then(found => {
    scripts = found;
    addButton.disabled = !mayChange;
    if (scriptName && mayChange) add();
  }, problem => showProblem(status, problem));
  return poll(refresh, 4000);

  async function refresh() {
    try {
      const schedules = await get(path);
      show(status);
      const text = JSON.stringify(schedules);
      if (text === shown) return;
      shown = text;
      show(body, schedules.length === 0 ? nothingYet() : table(schedules));
    } catch (problem) {
      showProblem(status, problem);
    }
  }

  function table(schedules) {
    return h('div', { class: 'panel scroll' }, h('table', { class: 'table' },
      h('thead', {}, h('tr', {}, h('th', {}, 'Script'), h('th', {}, 'When'), h('th', {}, 'Records'), h('th', {}, 'Next'), h('th', {}, 'Last result'), h('th', {}, ''))),
      h('tbody', {}, schedules.map(schedule => h('tr', {},
        h('td', {}, h('a', { href: link(place, 'scripts', schedule.script) }, `${schedule.script}${schedule.variant ? ` (${schedule.variant})` : ''}`), h('div', { class: 'small quiet' }, `Added by ${schedule.createdBy}`)),
        h('td', {}, describeRhythm(schedule.rhythm)),
        h('td', {}, describeHours(schedule.lastHours)),
        h('td', {}, describeNext(schedule)),
        h('td', { class: 'wide' }, describeLast(schedule)),
        h('td', {}, mayChange && h('div', { class: 'buttons tight' },
          h('button', { class: 'button', onclick: () => (schedule.isActive ? change(schedule, 'pause') : askAndChange(schedule, 'resume', changesData(schedule))) }, schedule.isActive ? 'Pause' : 'Resume'),
          h('button', { class: 'button', onclick: () => (findPlace(place).isProduction ? askAndChange(schedule, 'delete', true) : askToDelete(schedule)) }, 'Delete'))))))));
  }

  function describeNext(schedule) {
    if (!schedule.isActive) return h('span', { class: 'state neutral' }, icon('pause'), 'Paused');
    if (schedule.isWorking) return [jobMark({ state: 'working' }), h('div', { class: 'small' }, runLink(schedule, 'Watch it'))];
    return [time(schedule.tryAt), schedule.lastState === 'failed' && h('div', { class: 'small quiet' }, 'Tries the failed one again')];
  }

  function describeLast(schedule) {
    if (!schedule.lastState) return h('span', { class: 'quiet' }, 'Not started yet');
    return [jobMark({ state: schedule.lastState }), h('div', { class: 'small' }, schedule.isWorking ? time(schedule.lastEndedAt) : runLink(schedule, time(schedule.lastEndedAt))), schedule.lastState === 'failed' && h('p', { class: 'small problem-text' }, schedule.lastProblem)];
  }

  function runLink(schedule, text) {
    return schedule.lastRunId ? h('a', { href: link(place, 'runs', schedule.lastRunId) }, text) : text;
  }

  function changesData(schedule) {
    return scripts.find(script => script.name === schedule.script)?.kind === 'reflow';
  }

  async function askAndChange(schedule, action, isAsked) {
    try {
      const answers = await askPerson(place, `${action === 'delete' ? 'Delete' : 'Resume'} the schedule of ${schedule.script} on ${place}.`, { changesData: isAsked });
      if (answers !== null) await change(schedule, action, answers);
    } catch (problem) {
      showProblem(status, problem);
    }
  }

  async function change(schedule, action, answers = []) {
    try {
      await post(`${path}/${schedule.id}/${action}`, { answers });
      await refresh();
    } catch (problem) {
      showProblem(status, problem);
    }
  }

  function askToDelete(schedule) {
    const dialog = openDialog(h('div', { class: 'dialog' },
      h('header', {}, h('h2', {}, `Delete the schedule of ${schedule.script}?`), h('p', { class: 'quiet' }, 'A run that is working goes on. Runs that ended stay in the list.')),
      h('footer', {}, h('button', { class: 'button', onclick: () => dialog.close() }, 'Cancel'), h('button', { class: 'button danger', onclick: () => { dialog.close(); change(schedule, 'delete'); } }, 'Delete schedule'))));
  }

  function nothingYet() {
    return h('div', { class: 'panel empty' }, h('h2', {}, `No schedule on ${place} yet`), h('p', {}, 'For example: repair the last 24 hours every night, or compare two data sources every 10 minutes.'), !findPlace(place).isProduction && h('a', { class: 'button', href: link(place, 'test') }, 'See one work with made-up records'));
  }
}
