import { put } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { showProblem } from './dialogs.js';

export function codeView(files, { script, canSave = false, canEdit = canSave, footer, saved = () => {} } = {}) {
  let current = files[0];
  const tabs = h('div', { class: 'tabs', role: 'tablist' });
  const text = h('textarea', { 'aria-label': 'Code', spellcheck: 'false', wrap: 'off', readonly: !canEdit, oninput: remember, onkeydown: indent });
  const message = h('div');
  const save = h('button', { class: 'button main', onclick: store }, 'Save file');
  open(current);
  return h('div', { class: 'panel code' }, tabs, text, (canSave || footer) && h('footer', {}, message, footer ?? save));

  function open(file) {
    current = file;
    text.value = file.content;
    text.scrollTop = 0;
    refresh();
  }

  function remember() {
    current.content = text.value;
    current.isChanged = true;
    refresh();
  }

  function indent(event) {
    if (event.key !== 'Tab' || !canEdit || event.shiftKey || event.ctrlKey) return;
    event.preventDefault();
    text.setRangeText('    ', text.selectionStart, text.selectionEnd, 'end');
    remember();
  }

  function refresh() {
    show(tabs, files.map(file => h('button', { type: 'button', role: 'tab', 'aria-selected': String(file === current), onclick: () => open(file) }, file.isChanged && !footer ? `${file.name} *` : file.name)));
    save.disabled = !current.isChanged;
  }

  async function store() {
    try {
      Object.assign(current, await put(`/api/scripts/${encodeURIComponent(script)}/files/${encodeURIComponent(current.name)}`, { content: current.content, version: current.version }), { isChanged: false });
      saved(current);
      show(message, h('span', { class: 'quiet', role: 'status' }, `${current.name} was saved.`));
      refresh();
    } catch (problem) {
      showProblem(message, problem);
    }
  }
}
