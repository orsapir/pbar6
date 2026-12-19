import { h } from '../common/dom.js';

export function createField(input, sources, value) {
  if (input.kind === 'switch') return h('label', { class: 'switch' }, h('input', { type: 'checkbox', name: input.name, checked: Boolean(value) }), h('span', {}, input.label));
  const id = `input-${input.name}`;
  const given = (Array.isArray(value) ? value.join('\n') : value) ?? '';
  const shared = { id, name: input.name, 'aria-describedby': input.hint ? `${id}-hint` : undefined };
  return h('div', { class: 'field' }, h('label', { for: id }, input.label), createControl(input, sources, shared, given), input.hint && h('span', { class: 'hint', id: `${id}-hint` }, input.hint));
}

export function readField(body, input) {
  const control = body.elements[input.name];
  if (!control) return [];
  if (input.kind === 'switch') return control.checked ? ['yes'] : [];
  return (input.kind === 'list' ? control.value.split('\n') : [control.value]).map(text => text.trim()).filter(Boolean);
}

function createControl(input, sources, shared, given) {
  if (input.kind === 'list') return h('textarea', { ...shared, rows: 2, spellcheck: 'false', value: given });
  if (input.kind !== 'choice') return h('input', { ...shared, type: input.kind === 'number' ? 'number' : 'text', min: input.kind === 'number' ? 1 : undefined, placeholder: input.suggestion, value: given });
  const choices = input.choicesFrom ? findNames(sources, input.choicesFrom) : input.choices;
  const select = h('select', shared, h('option', { value: '' }, choices.length === 0 ? 'The settings have none' : 'Choose'), choices.map(choice => h('option', { value: choice }, choice)));
  select.value = given || (choices.length === 1 && input.isRequired ? choices[0] : '');
  return select;
}

function findNames(sources, from) {
  return from === 'dataSources' ? sources.dataSources.filter(source => source.hasDashboard).map(source => source.name) : sources[from] ?? [];
}
