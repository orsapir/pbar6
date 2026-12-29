import { get } from '../common/api.js';
import { h } from '../common/dom.js';
import { openDialog } from './dialogs.js';

export async function askPerson(place, what, { changesData = false, mayDelete = false, onlyOwnTables = false }) {
  if (!changesData && !mayDelete) return [];
  const { questions, where } = await get(`/api/places/${encodeURIComponent(place)}/questions?changesData=${changesData}&mayDelete=${mayDelete}&onlyOwnTables=${onlyOwnTables}`);
  const answers = [];
  for (const question of questions) {
    const answer = await ask(question, questions.length === 1 ? 'One question before it starts' : `Question ${answers.length + 1} of ${questions.length}`, what, answers.length === 0 ? where : [], answers.length + 1 === questions.length);
    if (answer === null) return null;
    answers.push(answer);
  }
  return answers;
}

function ask(question, title, what, where, isLast) {
  return new Promise(resolve => {
    let given = null;
    const input = h('input', { type: 'text', id: 'answer', autocomplete: 'off', spellcheck: 'false', oninput: refresh });
    const submit = h('button', { class: `button ${isLast ? 'danger' : 'main'}`, disabled: true }, isLast ? 'Start it' : 'Next question');
    const dialog = openDialog(h('form', { class: 'dialog', novalidate: true, onsubmit: answer },
      h('header', {}, h('h2', {}, title), h('p', { class: 'quiet' }, what)),
      where.length > 0 && h('ul', { class: 'small quiet' }, where.map(line => h('li', {}, line))),
      h('div', { class: 'field' }, h('label', { for: 'answer' }, `${question.text}:`), input),
      h('footer', {}, h('button', { class: 'button', type: 'button', onclick: () => dialog.close() }, 'Cancel, change nothing'), submit)));
    dialog.addEventListener('close', () => resolve(given));
    input.focus();

    function refresh() {
      submit.disabled = input.value.trim().toLowerCase() !== question.answer.toLowerCase();
    }

    function answer(event) {
      event.preventDefault();
      if (submit.disabled) return;
      given = input.value.trim();
      dialog.close();
    }
  });
}
