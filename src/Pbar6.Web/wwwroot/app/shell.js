import { openList } from './commands/activity.js';
import { h, show } from './common/dom.js';
import { icon } from './common/icons.js';
import { readName, switchTheme } from './common/memory.js';
import { findPlace, session } from './common/session.js';
import { askName } from './parts/dialogs.js';
import { goTo, link, readRoute } from './router.js';

const entries = [['runs', 'Runs', 'runs'], ['scripts', 'Scripts', 'script'], ['schedules', 'Schedules', 'schedule'], ['tools', 'Tools', 'tools'], ['test', 'Test', 'check']];
const menu = h('nav', { class: 'menu', 'aria-label': 'Pages' });
const placeBox = h('div', { class: 'place' });
const placeSelect = h('select', { id: 'place', onchange: changePlace });
const person = h('button', { class: 'bare', title: 'Change your name', onclick: async () => showPerson(await askName(false)) });

export function mountShell() {
  const content = h('main', { class: 'content' });
  showPerson(readName());
  show(placeSelect, session.places.map(place => h('option', { value: place.name }, place.isProduction && !place.problem ? `${place.name} (production)` : place.name)));
  show(placeBox, h('label', { for: 'place' }, 'Place'), placeSelect);
  show(document.body, h('div', { class: 'shell' },
    h('div', { class: 'rail' },
      h('a', { class: 'brand', href: link(session.places[0]?.name ?? '', 'runs') }, h('img', { src: 'mark.svg', alt: '' }), 'pbar6'),
      placeBox, menu,
      h('div', { class: 'rail-foot' },
        h('button', { class: 'bare', title: 'Commands that were started here', onclick: openList }, icon('output'), h('span', { class: 'long' }, 'Commands')),
        h('button', { class: 'bare', title: 'Light or dark', onclick: switchTheme }, icon('theme'), h('span', { class: 'long' }, 'Light or dark')),
        person)),
    content));
  return content;
}

export function markCurrent(place, page) {
  const current = page === 'new' ? 'scripts' : page;
  placeSelect.value = place;
  placeBox.classList.toggle('production', Boolean(findPlace(place)?.isProduction));
  document.title = `${entries.find(([name]) => name === current)?.[1] ?? 'pbar6'} on ${place} · pbar6`;
  show(menu, entries.map(([name, title, shape]) => h('a', { href: link(place, name), 'aria-current': name === current ? 'page' : undefined }, icon(shape), title)));
}

function changePlace() {
  const { page, detail } = readRoute();
  goTo(...(page === 'runs' ? [placeSelect.value, 'runs'] : [placeSelect.value, page, detail].filter(Boolean)));
}

function showPerson(name) {
  show(person, icon('person'), h('span', { class: 'long' }, name));
}
