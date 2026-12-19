import { h } from '../common/dom.js';

const hour = 3_600_000;
const quickChoices = [['Last hour', 1], ['Last 24 hours', 24], ['Last 7 days', 168], ['Last 30 days', 720]];

export function createDateFields(values = {}, isRequired = false) {
  const from = createMoment('from', 'From', values.from);
  const until = createMoment('until', 'Until', values.until);
  return h('fieldset', { class: 'dates' },
    h('legend', {}, 'Dates'),
    h('p', { class: 'hint' }, `${isRequired ? 'A run always needs both dates.' : 'Leave them empty for all records.'} "From" counts, "Until" does not. Times are in your time zone, ${Intl.DateTimeFormat().resolvedOptions().timeZone}.`),
    from.element, until.element,
    h('div', { class: 'buttons' }, quickChoices.map(([title, hours]) => h('button', { class: 'button small', type: 'button', onclick: () => choose(hours) }, title)), h('button', { class: 'bare small', type: 'button', onclick: clear }, 'Clear')));

  function choose(hours) {
    const now = Math.floor(Date.now() / 60_000) * 60_000;
    from.set(now - hours * hour);
    until.set(now);
  }

  function clear() {
    from.set(null);
    until.set(null);
  }
}

export function describeDates(from, until) {
  if (!from && !until) return '';
  if (!until) return `from ${show(from)}`;
  return from ? `${show(from)} until ${show(until)}` : `before ${show(until)}`;
}

function show(value) {
  return new Date(value).toLocaleString([], { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}

function createMoment(name, title, value) {
  const picker = h('input', { type: 'datetime-local', id: `input-${name}`, step: 1, oninput: () => { milliseconds.value = picker.value ? new Date(picker.value).getTime() : ''; } });
  const milliseconds = h('input', { type: 'text', name, inputmode: 'numeric', autocomplete: 'off', placeholder: 'Milliseconds', 'aria-label': `${title}, in milliseconds`, oninput: () => { picker.value = toLocal(milliseconds.value); } });
  set(value);
  return { element: h('div', { class: 'moment' }, h('label', { for: picker.id }, title), picker, milliseconds), set };

  function set(moment) {
    milliseconds.value = moment ?? '';
    picker.value = toLocal(milliseconds.value);
  }
}

function toLocal(text) {
  const moment = Number(text);
  if (!text || !Number.isFinite(moment)) return '';
  const local = new Date(moment - new Date(moment).getTimezoneOffset() * 60_000);
  return Number.isNaN(local.getTime()) ? '' : local.toISOString().slice(0, 19);
}
