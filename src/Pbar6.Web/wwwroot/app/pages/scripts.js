import { get } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { time } from '../common/format.js';
import { icon } from '../common/icons.js';
import { showProblem } from '../parts/dialogs.js';
import { stateMark } from '../parts/runStates.js';
import { link } from '../router.js';

const kinds = [['reflow', 'Fill or repair data'], ['check', 'Compare data sources'], ['store', 'Keep Kafka messages']];

export function describeCreator(script) {
  return `Created by ${script.owner || 'nobody'}${script.variants.length > 0 ? ` · variants: ${script.variants.join(', ')}` : ''}`;
}

export function scriptsPage(place, target) {
  const body = h('div', { class: 'page' });
  const search = h('input', { type: 'search', 'aria-label': 'Filter scripts', placeholder: 'Filter by name, person or text', oninput: () => render() });
  let scripts = [];
  let runs = [];
  show(target,
    h('header', { class: 'page-head' },
      h('div', { class: 'words' }, h('h1', {}, 'Scripts'), h('p', { class: 'quiet' }, 'Everyone can use every script.')),
      h('a', { class: 'button main', href: link(place, 'new') }, icon('plus'), 'New script')),
    h('div', {}, search), body);
  load();

  async function load() {
    try {
      scripts = await get('/api/scripts');
      render();
      runs = await get(`/api/places/${encodeURIComponent(place)}/runs`);
      render();
    } catch (problem) {
      if (scripts.length === 0) showProblem(body, problem);
    }
  }

  function render() {
    const wanted = search.value.trim().toLowerCase();
    const found = scripts.filter(script => `${script.name} ${script.description} ${script.owner}`.toLowerCase().includes(wanted));
    show(body, found.length === 0 && wanted ? h('div', { class: 'panel empty' }, `No script fits "${search.value}".`) : kinds.map(([kind, title]) => {
      const ofKind = found.filter(script => script.kind === kind);
      return ofKind.length > 0 && h('section', { class: 'section' }, h('header', {}, h('h2', {}, title), h('span', { class: 'small' }, `${ofKind.length}`)), h('ul', { class: 'panel scripts' }, ofKind.map(describe)));
    }));
  }

  function describe(script) {
    const last = runs.find(run => run.script === script.name);
    return h('li', {},
      h('div', { class: 'words' }, h('a', { class: 'name', href: link(place, 'scripts', script.name) }, script.name), h('p', {}, script.description), h('p', { class: 'small quiet' }, describeCreator(script))),
      last && h('div', { class: 'last small' }, stateMark(last), h('a', { href: link(place, 'runs', last.id) }, time(last.startedAt))));
  }
}
