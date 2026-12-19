import { post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { loadContents } from '../common/session.js';
import { draftReview } from '../drafts/draftReview.js';
import { createSources, labelled } from '../drafts/draftSources.js';
import { showProblem } from '../parts/dialogs.js';
import { link } from '../router.js';

const kinds = [
  ['tables', 'Tables to an index', 'Fill fields in Elasticsearch from one or more tables.'],
  ['topic', 'Tables to Kafka', 'Send records from tables to a topic again.'],
  ['apis', 'An index and APIs', 'Ask APIs about each document, and save the answers.'],
  ['dataset', 'A table and its index', 'Change a table and its index together.'],
];

export function newScriptPage(place, target) {
  const body = h('div', { class: 'page' });
  show(target, h('a', { class: 'back', href: link(place, 'scripts') }, 'All scripts'),
    h('header', { class: 'page-head' }, h('div', { class: 'words' }, h('h1', {}, 'New script'), h('p', { class: 'quiet' }, `pbar6 reads the real tables on ${place} and writes the first version. Then you write the rule.`))), body);
  open();

  function open() {
    loadContents(place).then(contents => showForm(contents), problem => showProblem(body, problem));
  }

  function showForm(contents) {
    const details = h('fieldset');
    const problem = h('div');
    const submit = h('button', { class: 'button main' }, 'Write the first version');
    const name = h('input', { type: 'text', id: 'name', placeholder: 'orders-currency', autocomplete: 'off', spellcheck: 'false' });
    const about = h('input', { type: 'text', id: 'about', placeholder: 'Fills the currency of every order', autocomplete: 'off' });
    let sources;
    show(body, h('form', { class: 'form', onsubmit: write },
      h('fieldset', {}, h('legend', {}, 'What should it do?'), h('div', { class: 'choices' }, kinds.map(([kind, title, text], index) =>
        h('label', { class: 'choice' }, h('input', { type: 'radio', name: 'kind', value: kind, checked: index === 0, onchange: () => choose(kind) }), h('b', {}, title), h('span', { class: 'small quiet' }, text))))),
      details,
      h('fieldset', {}, h('legend', {}, 'What is it called?'), labelled('name', 'Name', name, 'Small letters and hyphens'), labelled('about', 'What it does, in one sentence', about)),
      problem, h('div', { class: 'buttons' }, submit)));
    choose('tables');

    function choose(kind) {
      sources = createSources(kind, place, contents);
      show(details, h('legend', {}, sources.title), sources.elements);
    }

    async function write(event) {
      event.preventDefault();
      submit.disabled = true;
      show(problem);
      try {
        if (!about.value.trim()) throw new Error('Write in one sentence what the script does.');
        const inputs = Object.fromEntries(Object.entries({ script: [name.value], about: [about.value], ...sources.read() }).filter(([, values]) => values.some(Boolean)));
        show(body, draftReview(place, await post('/api/drafts', { place, inputs }), open));
      } catch (failure) {
        showProblem(problem, failure);
      } finally {
        submit.disabled = false;
      }
    }
  }
}
