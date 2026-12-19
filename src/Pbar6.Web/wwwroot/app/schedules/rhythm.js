import { h } from '../common/dom.js';

const dayNames = ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'];
const everyDay = 7;
const units = [['minutes', 1], ['hours', 60], ['days', 1440]];

export function createRhythm() {
  const number = h('input', { type: 'number', min: 1, value: 1, 'aria-label': 'How many' });
  const unit = h('select', { 'aria-label': 'Minutes, hours or days' }, units.map(([name, minutes]) => h('option', { value: minutes }, name)));
  const time = h('input', { type: 'time', value: '02:00', 'aria-label': 'Time of the day' });
  const zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  const days = dayNames.map(name => h('input', { type: 'checkbox', value: name, checked: true }));
  unit.value = 60;
  const atTime = h('div', { class: 'rhythm' },
    h('div', { class: 'pair' }, time, h('span', { class: 'quiet' }, zone)),
    h('div', { class: 'days' }, days.map((day, index) => h('label', { class: 'switch' }, day, short(dayNames[index])))));
  const again = h('div', { class: 'pair', hidden: true }, number, unit);
  const kind = h('select', { id: 'rhythm', onchange: refresh }, h('option', { value: 'time' }, 'At a time of the day'), h('option', { value: 'again' }, 'Again and again'));
  return { element: h('div', { class: 'field' }, h('label', { for: 'rhythm' }, 'How often'), kind, atTime, again), read };

  function refresh() {
    atTime.hidden = kind.value !== 'time';
    again.hidden = kind.value === 'time';
  }

  function read() {
    return kind.value === 'time'
      ? { at: time.value, days: days.filter(day => day.checked).map(day => day.value), timeZone: zone }
      : { everyMinutes: Math.round(Number(number.value) * Number(unit.value)) };
  }
}

export function describeRhythm(rhythm) {
  if (rhythm.everyMinutes) {
    const [name, minutes] = units.findLast(([, size]) => rhythm.everyMinutes % size === 0);
    const number = rhythm.everyMinutes / minutes;
    return number === 1 ? `Every ${name.slice(0, -1)}` : `Every ${number} ${name}`;
  }
  const days = rhythm.days.length === everyDay ? 'Every day' : rhythm.days.map(short).join(', ');
  return `${days} at ${rhythm.at} (${rhythm.timeZone})`;
}

export function describeHours(hours) {
  if (!hours) return 'All records';
  if (hours % 24 === 0) return hours === 24 ? 'The last 24 hours' : `The last ${hours / 24} days`;
  return hours === 1 ? 'The last hour' : `The last ${hours} hours`;
}

function short(name) {
  return name[0].toUpperCase() + name.slice(1, 3);
}
