import { get, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { count, time } from '../common/format.js';
import { commandsOf } from '../common/session.js';
import { showProblem } from '../parts/dialogs.js';
import { describeHours } from '../schedules/rhythm.js';
import { openCommand } from './commandDialog.js';

const hourChoices = [1, 24, 168];

export function differences(place, script) {
  const body = h('div', { class: 'panel empty' }, 'Choose which records, and compare now. With a lot of data this takes some time.');
  const button = h('button', { class: 'button', disabled: true, onclick: load }, 'Show differences');
  const records = h('select', { 'aria-label': 'Which records', onchange: () => { button.disabled = !records.value; } },
    h('option', { value: '' }, 'Which records?'),
    script.hasDates && hourChoices.map(hours => h('option', { value: hours }, describeHours(hours))),
    h('option', { value: 'everything' }, 'Every record there is'));
  return h('section', { class: 'section' }, h('header', { class: 'run-line' }, h('h2', {}, 'Differences'), h('div', { class: 'buttons' }, h('div', {}, records), button)), body);

  async function load() {
    button.disabled = true;
    show(body, 'Comparing. You can stay here or come back later.');
    try {
      const { id } = await post('/api/jobs', { place, script: script.name, command: 'diffs', inputs: { json: ['yes'], ...chooseRecords() } });
      const { job, lines } = await waitFor(id);
      if (job.state !== 'succeeded') throw new Error(lines.map(line => line.text).join('\n') || 'The differences could not be read.');
      const text = lines.filter(line => !line.isProblem).map(line => line.text).join('\n');
      render(JSON.parse(text.slice(text.indexOf('['))));
    } catch (problem) {
      showProblem(body, problem);
    } finally {
      button.disabled = false;
    }
  }

  function chooseRecords() {
    if (records.value === 'everything') return { everything: ['yes'] };
    const now = Date.now();
    return { from: [String(now - Number(records.value) * 3_600_000)], until: [String(now)] };
  }

  function render(groups) {
    body.className = groups.length === 0 ? 'panel empty' : 'panel scroll';
    if (groups.length === 0) {
      show(body, h('h2', {}, 'No open differences'), h('p', {}, 'All data sources agree, or every difference has a rule.'));
      return;
    }
    show(body, h('table', { class: 'table differences' },
      h('thead', {}, h('tr', {}, h('th', {}, 'Where'), h('th', {}, 'What'), h('th', { class: 'right' }, 'Records'), h('th', {}, 'Example'), h('th', {}, 'Verdict'))),
      h('tbody', {}, groups.map(describe))));
  }

  function describe(group) {
    return h('tr', {},
      h('td', {}, h('b', {}, group.step), h('div', { class: 'quiet' }, group.field)),
      h('td', {}, group.pattern, h('div', { class: 'quiet' }, `since ${time(group.since)}`)),
      h('td', { class: 'right' }, count(group.records)),
      h('td', { class: 'mono' }, `${group.exampleId}: ${group.exampleLeft} | ${group.exampleRight}`),
      h('td', {}, group.proposedVerdict && h('p', {}, `${group.proposedVerdict}: ${group.proposedReason}`),
        h('div', { class: 'buttons' }, judge('propose', 'Propose', group), group.proposedVerdict && judge('approve', 'Approve', group))));
  }

  function judge(command, title, group) {
    const form = commandsOf('check').find(candidate => candidate.name === command);
    return h('button', { class: 'button', onclick: () => openCommand({ place, script: script.name, form, values: { group: group.id } }) }, title);
  }
}

async function waitFor(id) {
  while (true) {
    const answer = await get(`/api/jobs/${id}`);
    if (answer.job.state !== 'working' && answer.job.state !== 'waiting') return answer;
    await new Promise(resolve => setTimeout(resolve, 500));
  }
}
