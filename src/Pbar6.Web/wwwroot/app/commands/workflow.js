import { get, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { time } from '../common/format.js';
import { poll } from '../common/poll.js';
import { commandsOf, findPlace, session } from '../common/session.js';
import { showProblem } from '../parts/dialogs.js';
import { isActive, jobMark, stateMark } from '../parts/runStates.js';
import { link } from '../router.js';
import { openJob } from './activity.js';
import { openCommand } from './commandDialog.js';

export function workflow(place, script, showRuns) {
  const steps = session.commands.workflows[script.kind];
  const isProduction = findPlace(place).isProduction;
  const safe = steps.filter(step => step.isSafe && isPossible(step));
  const list = h('ol', { class: 'panel steps' });
  const problem = h('div');
  const variant = h('select', { 'aria-label': 'Variant', onchange: refresh }, h('option', { value: '' }, 'Normal data sources'), script.variants.map(name => h('option', { value: name }, `Variant ${name}`)));
  const all = h('button', { class: 'button', onclick: startSafeSteps }, 'Do all safe steps');
  let jobs = [];
  let runs = [];
  render();

  return {
    stop: poll(refresh, 2500),
    element: h('section', { class: 'section' },
      h('header', { class: 'run-line' }, h('div', { class: 'words' }, h('h2', {}, 'From the first look to the end'), h('p', { class: 'small quiet' }, `On ${place}. The marks belong to the script as it is now.`)),
        h('div', { class: 'buttons' }, script.variants.length > 0 && h('div', {}, variant), safe.length > 1 && all)),
      problem, list),
  };

  async function refresh() {
    try {
      [jobs, runs] = await Promise.all([get('/api/jobs'), get(`/api/places/${encodeURIComponent(place)}/runs`)]);
      show(problem);
      render();
      showRuns?.(runs.filter(run => run.script === script.name));
    } catch (failure) {
      showProblem(problem, failure);
    }
  }

  async function startSafeSteps() {
    all.disabled = true;
    try {
      const started = await post('/api/jobs/safe-steps', { place, script: script.name, variant: variant.value || null });
      openJob(started[0].id);
      await refresh();
    } catch (failure) {
      showProblem(problem, failure);
    } finally {
      all.disabled = false;
    }
  }

  function render() {
    const results = steps.map(findResult);
    const next = steps.findIndex((step, index) => isPossible(step) && !results[index]?.isDone);
    show(list, steps.map((step, index) => h('li', { class: results[index]?.isDone ? 'done' : '', 'aria-current': index === next ? 'step' : undefined },
      h('div', {}, h('h3', {}, step.title), h('p', { class: 'small quiet' }, step.about)),
      h('div', { class: 'result small' }, isPossible(step) ? results[index]?.mark : h('span', { class: 'quiet' }, 'Not in production')),
      h('button', { class: `button ${index === next ? 'main' : ''}`, disabled: !isPossible(step), 'aria-label': `Open: ${step.title}`, onclick: () => open(step) }, results[index]?.isDone ? 'Again' : 'Open'))));
  }

  function open(step) {
    const form = commandsOf(script.kind).find(candidate => candidate.name === step.command);
    openCommand({ place, script: script.name, variants: script.variants, variant: variant.value, hasDates: script.hasDates, form: { ...form, title: step.title }, values: step.inputs });
  }

  function isPossible(step) {
    return step.isPossibleInProduction || !isProduction;
  }

  function findResult(step) {
    return step.command === 'run' ? findRun(step) : findJob(step);
  }

  function findRun(step) {
    const isSmall = Boolean(step.inputs.first);
    const run = runs.find(candidate => candidate.script === script.name && (candidate.variant ?? '') === variant.value && candidate.isWhole !== isSmall && isCurrent(candidate));
    return run && { isDone: run.state === 'passed' || run.state === 'forgotten', mark: [stateMark(run), h('a', { href: link(place, 'runs', run.id) }, isActive(run) ? 'Watch it' : time(run.startedAt))] };
  }

  function findJob(step) {
    const job = jobs.find(candidate => candidate.place === place && candidate.script === script.name && (candidate.variant ?? '') === variant.value && candidate.command === step.command && new Date(candidate.startedAt) > new Date(script.changedAt));
    return job && { isDone: job.state === 'succeeded', mark: [jobMark(job), h('button', { class: 'bare link', onclick: () => openJob(job.id) }, `${job.startedBy}, ${time(job.startedAt)}`)] };
  }

  function isCurrent(run) {
    return script.version ? run.version === script.version : new Date(run.startedAt) > new Date(script.changedAt);
  }
}
