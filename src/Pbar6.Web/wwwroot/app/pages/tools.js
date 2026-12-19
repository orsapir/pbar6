import { openCommand } from '../commands/commandDialog.js';
import { h, show } from '../common/dom.js';
import { toolCommands } from '../common/session.js';

const groups = [
  ['Is everything right?', ['sources', 'check', 'fields']],
  ['Elasticsearch indices', ['indexes', 'compare']],
  ['Settings and more', ['settings', 'panels', 'list', 'new', 'playground']],
];

export function toolsPage(place, target) {
  const forms = toolCommands();
  show(target,
    h('header', { class: 'page-head' }, h('div', { class: 'words' }, h('h1', {}, 'Tools'), h('p', { class: 'quiet' }, `Commands that do not belong to one script. They use the settings of ${place}.`))),
    groups.map(([title, names]) => {
      const known = names.map(name => forms.find(form => form.name === name)).filter(Boolean);
      return known.length > 0 && h('section', { class: 'section' }, h('header', {}, h('h2', {}, title)), h('ul', { class: 'panel commands' }, known.map(form => h('li', {},
        h('div', {}, h('h3', {}, form.title), h('p', { class: 'small quiet' }, form.about)),
        h('button', { class: 'button', 'aria-label': `Open: ${form.title}`, onclick: () => openCommand({ place, form }) }, 'Open')))));
    }));
}
