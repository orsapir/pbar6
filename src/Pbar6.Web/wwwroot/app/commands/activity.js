import { get, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { duration, secondsBetween, time } from '../common/format.js';
import { icon } from '../common/icons.js';
import { poll } from '../common/poll.js';
import { showProblem } from '../parts/dialogs.js';
import { jobMark } from '../parts/runStates.js';

const panel = h('aside', { class: 'activity', 'aria-label': 'Commands', hidden: true });
const pill = h('button', { class: 'button pill', hidden: true, onclick: openList });
const isWorking = job => job.state === 'working' || job.state === 'waiting';
let stopPolling = () => {};

export function mountActivity() {
  document.body.append(panel, pill);
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !panel.hidden && !document.querySelector('dialog')) close();
  });
  poll(async () => {
    const working = (await get('/api/jobs').catch(() => [])).filter(isWorking).length;
    pill.hidden = working === 0 || !panel.hidden;
    show(pill, icon('working', 'turning'), working === 1 ? '1 command is working' : `${working} commands are working`);
  }, 4000);
}

export function openList() {
  const list = h('ul', { class: 'jobs' });
  open(h('h2', {}, 'Commands'), list);
  stopPolling = poll(async () => {
    try {
      const jobs = await get('/api/jobs');
      show(list, jobs.length === 0 ? h('div', { class: 'empty' }, h('h2', {}, 'No commands yet'), h('p', {}, 'Commands that your team starts on these pages show up here, until the server starts again.')) : jobs.map(describe));
    } catch (problem) {
      showProblem(list, problem);
    }
  }, 2000);
}

export function openJob(id) {
  const head = h('header');
  const output = h('pre', { class: 'output', tabindex: 0, 'aria-label': 'Output' });
  let last = 0;
  open(h('button', { class: 'bare', onclick: openList }, 'All commands'), h('div', { class: 'job' }, head, output));
  const stop = stopPolling = poll(async () => {
    try {
      const { job, lines } = await get(`/api/jobs/${id}?after=${last}`);
      last = job.lastLine;
      const isAtEnd = output.scrollTop + output.clientHeight >= output.scrollHeight - 30;
      if (last === 0 && !output.hasChildNodes()) output.append(h('span', { class: 'soft' }, 'Starting. This can take a few seconds.\n'));
      output.append(...lines.map(line => h('span', { class: line.isProblem ? 'problem' : '' }, `${line.text}\n`)));
      show(head, h('div', { class: 'run-line' }, h('h2', {}, job.title), jobMark(job)), h('p', { class: 'small quiet' }, describeStart(job)),
        isWorking(job) && h('div', { class: 'buttons' }, h('button', { class: 'button', onclick: () => post(`/api/jobs/${id}/stop`) }, 'Stop this command')));
      if (isAtEnd) output.scrollTop = output.scrollHeight;
      if (!isWorking(job)) stop();
    } catch (problem) {
      showProblem(head, problem);
      stop();
    }
  }, 700);
}

function describeStart(job) {
  const variant = job.variant ? `, variant ${job.variant}` : '';
  const took = job.endedAt ? `, took ${duration(secondsBetween(job.startedAt, job.endedAt))}` : '';
  return `${job.startedBy} on ${job.place}${variant}, ${time(job.startedAt)}${took}`;
}

function describe(job) {
  return h('li', { onclick: () => openJob(job.id) }, h('button', { class: 'bare' }, job.title), jobMark(job), h('span', { class: 'small quiet' }, `${job.startedBy} on ${job.place}`), h('span', { class: 'small quiet' }, time(job.startedAt)));
}

function open(title, content) {
  stopPolling();
  panel.hidden = false;
  pill.hidden = true;
  show(panel, h('header', {}, title, h('button', { class: 'bare', 'aria-label': 'Close', onclick: close }, icon('cross'))), content);
}

function close() {
  stopPolling();
  panel.hidden = true;
}
