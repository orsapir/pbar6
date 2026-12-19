import { openCommand } from '../commands/commandDialog.js';
import { differences } from '../commands/differences.js';
import { workflow } from '../commands/workflow.js';
import { get } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { time } from '../common/format.js';
import { commandsOf, session } from '../common/session.js';
import { codeView } from '../parts/codeView.js';
import { showProblem } from '../parts/dialogs.js';
import { stateMark } from '../parts/runStates.js';
import { goTo, link } from '../router.js';
import { nameOf } from './runs.js';
import { describeCreator } from './scripts.js';

const mostRuns = 8;

export function scriptPage(place, name, target) {
  const body = h('div', { class: 'page' });
  let isLeft = false;
  let stop = () => {};
  show(target, h('a', { class: 'back', href: link(place, 'scripts') }, 'All scripts'), body);
  load();
  return () => {
    isLeft = true;
    stop();
  };

  async function load() {
    try {
      const script = (await get('/api/scripts')).find(candidate => candidate.name === name);
      if (!script) return show(body, h('h1', {}, `There is no script ${name}`));
      const files = await get(`/api/scripts/${encodeURIComponent(name)}/files`);
      if (isLeft) return undefined;
      const runs = h('div');
      const steps = workflow(place, script, found => showRuns(runs, found));
      stop = steps.stop;
      return show(body,
        h('header', { class: 'page-head' }, h('div', { class: 'words' }, h('h1', {}, script.name), h('p', {}, script.description), h('p', { class: 'small quiet' }, describeCreator(script))), h('a', { class: 'button', href: link(place, 'schedules', script.name) }, 'Repeat it on a schedule')),
        steps.element,
        h('details', {}, h('summary', {}, 'All commands of this script'), commandList(script)),
        script.kind === 'check' && differences(place, script),
        runs,
        h('section', { class: 'section' }, h('header', {}, h('h2', {}, 'Code'), session.isDeployed && h('span', { class: 'small' }, 'To change it, open a merge request')), codeView(files, { script: name, canSave: !session.isDeployed, saved: file => { script.changedAt = file.changedAt ?? new Date().toISOString(); } })));
    } catch (problem) {
      return showProblem(body, problem);
    }
  }

  function commandList(script) {
    return h('ul', { class: 'panel commands' }, commandsOf(script.kind).map(form => h('li', {},
      h('div', {}, h('h3', {}, form.title), h('p', { class: 'small quiet' }, form.about)),
      h('button', { class: 'button', 'aria-label': `Open: ${form.title}`, onclick: () => openCommand({ place, script: script.name, variants: script.variants, hasDates: script.hasDates, form }) }, 'Open'))));
  }

  function showRuns(runsTarget, found) {
    show(runsTarget, found.length > 0 && h('section', { class: 'section' }, h('header', {}, h('h2', {}, 'Runs'), h('span', { class: 'small' }, `on ${place}`)), h('div', { class: 'panel scroll' }, h('table', { class: 'table' },
      h('tbody', {}, found.slice(0, mostRuns).map(run => h('tr', { class: 'link', onclick: () => goTo(place, 'runs', run.id) },
        h('td', {}, h('a', { href: link(place, 'runs', run.id) }, nameOf(run))), h('td', {}, stateMark(run)), h('td', { class: 'right' }, time(run.startedAt)))))))));
  }
}
