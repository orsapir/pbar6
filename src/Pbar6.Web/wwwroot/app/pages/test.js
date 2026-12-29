import { openJob } from '../commands/activity.js';
import { get, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { time } from '../common/format.js';
import { poll } from '../common/poll.js';
import { findPlace, session } from '../common/session.js';
import { notice, showProblem } from '../parts/dialogs.js';
import { askPerson } from '../parts/questions.js';
import { jobMark } from '../parts/runStates.js';

const command = 'test';
const linesWhileWorking = 2;
const startOfAnswer = /^(PASSED|YOUR DECISION|Step \d+ DID NOT PASS)/;
const startOfAdvice = /^(Next, step|That was the last step)/;

export function testPage(place, target) {
  const isProduction = findPlace(place).isProduction;
  const steps = session.commands.testSteps;
  const problem = h('div');
  const list = h('ol', { class: 'panel steps' });
  const answers = new Map();
  let jobs = [];
  show(target,
    h('header', { class: 'page-head' }, h('div', { class: 'words' }, h('h1', {}, 'Test pbar'), h('p', { class: 'quiet' }, `Does it work on ${place}? Small steps with made-up records. Your data stays as it is.`))),
    problem,
    isProduction ? notice('The test never runs in production. Choose another place, such as load.') : list);
  if (isProduction) return undefined;
  render();
  return poll(refresh, 2500);

  async function refresh() {
    try {
      jobs = (await get('/api/jobs')).filter(job => job.command === command && job.place === place);
      await Promise.all(steps.map((step, index) => findJob(index)).filter(job => job && (isWorking(job) || answers.get(job.id)?.state !== job.state)).map(readAnswer));
      show(problem);
      render();
    } catch (failure) {
      showProblem(problem, failure);
    }
  }

  function render() {
    const results = steps.map((step, index) => findJob(index));
    const isBusy = results.some(isWorking);
    const next = steps.findIndex((step, index) => isPossible(step) && results[index]?.state !== 'succeeded');
    show(list, steps.map((step, index) => h('li', { class: results[index]?.state === 'succeeded' ? 'done' : '', 'aria-current': index === next ? 'step' : undefined },
      h('div', {}, h('h3', {}, step.title), h('p', { class: 'small quiet' }, `${step.part}. It ${step.touches}.`), results[index] && h('p', { class: `small answer ${results[index].state === 'failed' ? 'problem-text' : ''}` }, answers.get(results[index].id)?.text ?? '')),
      h('div', { class: 'result small' }, isPossible(step) ? describe(results[index]) : h('span', { class: 'quiet' }, 'Only on a computer')),
      h('button', { class: `button ${index === next ? 'main' : ''}`, disabled: isBusy || !isPossible(step), 'aria-label': `Do step ${index + 1}: ${step.title}`, onclick: () => start(step, index + 1) }, results[index] ? 'Again' : 'Do it'))));
  }

  function describe(job) {
    return job && [jobMark(job), h('button', { class: 'bare link', title: 'Show everything that it said', onclick: () => openJob(job.id) }, `${job.startedBy}, ${time(job.startedAt)}`)];
  }

  function findJob(index) {
    return jobs.find(job => job.step === `${index + 1}`);
  }

  async function readAnswer(job) {
    const { lines } = await get(`/api/jobs/${job.id}?after=0`);
    const texts = lines.flatMap(line => line.text.split('\n')).filter(Boolean);
    const start = texts.findIndex(text => startOfAnswer.test(text));
    const end = texts.findIndex(text => startOfAdvice.test(text));
    const answer = start < 0 ? texts.slice(-linesWhileWorking) : texts.slice(start, end < start ? undefined : end);
    answers.set(job.id, { state: job.state, text: answer.join('\n') });
  }

  function isPossible(step) {
    return !(step.onlyOnComputer && session.isDeployed);
  }

  async function start(step, number) {
    const mayDelete = number === steps.length;
    try {
      const given = await askPerson(place, `${step.title}. It ${step.touches}.`, { mayDelete, onlyOwnTables: true });
      if (given === null) return;
      await post('/api/jobs', { place, command, inputs: { step: [`${number}`], ...(mayDelete ? { 'may-delete': ['yes'] } : {}) }, answers: given });
      await refresh();
    } catch (failure) {
      showProblem(problem, failure);
    }
  }
}

function isWorking(job) {
  return Boolean(job) && ['waiting', 'working'].includes(job.state);
}
