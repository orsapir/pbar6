import { h, show } from '../common/dom.js';
import { icon } from '../common/icons.js';
import { readName, saveName } from '../common/memory.js';

export function openDialog(content, { canClose = true } = {}) {
  const dialog = h('dialog', {}, content);
  dialog.addEventListener('close', () => dialog.remove());
  dialog.addEventListener('cancel', event => { if (!canClose) event.preventDefault(); });
  document.body.append(dialog);
  dialog.showModal();
  return dialog;
}

export function notice(text, isBad = false) {
  return h('div', { class: `notice ${isBad ? 'bad' : ''}`, role: isBad ? 'alert' : undefined }, icon('alert'), h('span', {}, text));
}

export function showProblem(target, problem) {
  show(target, notice(problem.message, true));
}

export function askName(isFirst = true) {
  return new Promise(resolve => {
    const input = h('input', { type: 'text', id: 'person', maxlength: 60, autocomplete: 'name', value: readName() ?? '' });
    const form = h('form', { class: 'dialog', onsubmit: save },
      h('header', {}, h('h2', {}, isFirst ? 'What is your name?' : 'Change your name'), h('p', { class: 'quiet' }, 'Your team sees it on the scripts you create and the commands you start. There is no password.')),
      h('div', { class: 'field' }, h('label', { for: 'person' }, 'Name'), input),
      h('footer', {}, !isFirst && h('button', { class: 'button', type: 'button', onclick: () => dialog.close() }, 'Cancel'), h('button', { class: 'button main' }, isFirst ? 'Continue' : 'Save name')));
    const dialog = openDialog(form, { canClose: !isFirst });
    input.focus();

    function save(event) {
      event.preventDefault();
      const name = input.value.trim().replace(/^-+/, '');
      if (!name) return;
      saveName(name);
      dialog.close();
      resolve(name);
    }
  });
}
