import { get } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { icon } from '../common/icons.js';
import { notice, showProblem } from '../parts/dialogs.js';

const ownTables = 'PBAR6_';

export function createSources(kind, place, contents) {
  if (kind === 'apis') return indexAndApis(contents);
  if (kind === 'dataset') return dataset(contents);
  return tables(kind, place, contents);
}

export function labelled(id, title, control, hint) {
  return h('div', { class: 'field' }, h('label', { for: id }, title), control, hint && h('span', { class: 'hint' }, hint));
}

function tables(kind, place, contents) {
  const databases = contents.dataSources.filter(source => source.hasTables).map(source => source.name);
  const [choices, name, title] = kind === 'topic' ? [contents.topics, 'topic', 'Topic'] : [contents.indices, 'index', 'Index'];
  const goal = select('goal', choices);
  if (databases.length === 0) return nothing('database');
  if (choices.length === 0) return nothing(name);
  const source = tableRow(place, databases, 'Read from this table');
  const joins = rows(() => tableRow(place, databases, 'Join this table'), 'Join another table', 0);
  return {
    title: 'From where to where?',
    elements: [source.element, joins.element, labelled('goal', `${title} to fill`, goal)],
    read: () => ({ table: source.read(), join: joins.read(), [name]: [goal.value] }),
  };
}

function indexAndApis(contents) {
  const apis = contents.dataSources.filter(source => source.type === 'api').map(source => source.name);
  if (contents.indices.length === 0) return nothing('index');
  if (apis.length === 0) return nothing('API');
  const index = select('goal', contents.indices);
  const asks = rows(() => apiRow(apis), 'Ask another API', 1);
  return { title: 'Which index and APIs?', elements: [labelled('goal', 'Index', index), asks.element], read: () => ({ index: [index.value], ask: asks.read() }) };
}

function dataset(contents) {
  if (contents.datasets.length === 0) return nothing('dataset');
  const choice = select('goal', contents.datasets);
  return { title: 'Which dataset?', elements: [labelled('goal', 'Dataset', choice, 'A table and an index under one name in the settings')], read: () => ({ dataset: [choice.value] }) };
}

function nothing(what) {
  return { title: 'From where to where?', elements: [notice(`The settings of this place have no ${what}.`)], read: () => ({}) };
}

function tableRow(place, databases, title) {
  const database = select(undefined, databases);
  const table = h('select', {});
  const columns = h('div', { class: 'columns' });
  database.addEventListener('change', loadTables);
  table.addEventListener('change', loadColumns);
  loadTables();
  return {
    element: h('div', { class: 'section' }, h('div', { class: 'pair' }, wrapped(title, database), wrapped('Table', table)), columns),
    read: () => table.value ? [`${database.value}/${table.value}`] : [],
  };

  async function loadTables() {
    show(columns);
    show(table, h('option', { value: '' }, 'Reading the tables'));
    try {
      const names = await get(`/api/places/${encodeURIComponent(place)}/tables?source=${encodeURIComponent(database.value)}`);
      show(table, h('option', { value: '' }, 'Choose a table'), names.filter(name => !name.startsWith(ownTables)).map(name => h('option', { value: name }, name)));
    } catch (problem) {
      show(table, h('option', { value: '' }, 'Not readable'));
      showProblem(columns, problem);
    }
  }

  async function loadColumns() {
    show(columns);
    if (!table.value) return;
    try {
      const found = await get(`/api/places/${encodeURIComponent(place)}/columns?table=${encodeURIComponent(`${database.value}/${table.value}`)}`);
      show(columns, found.map(column => h('span', {}, h('b', {}, column.name), ` ${column.typeName}`)));
    } catch (problem) {
      showProblem(columns, problem);
    }
  }
}

function apiRow(apis) {
  const api = select(undefined, apis);
  const path = h('input', { type: 'text', placeholder: 'risk/score', spellcheck: 'false' });
  return { element: h('div', { class: 'pair' }, wrapped('API', api), wrapped('Path', path)), read: () => path.value.trim() ? [`${api.value}/${path.value.trim().replace(/^\//, '')}`] : [] };
}

function rows(create, title, atStart) {
  const list = h('div', { class: 'section' });
  const known = [];
  for (let index = 0; index < atStart; index++) add();
  return { element: h('div', { class: 'section' }, list, h('div', {}, h('button', { class: 'button', type: 'button', onclick: add }, icon('plus'), title))), read: () => known.flatMap(row => row.read()) };

  function add() {
    const row = create();
    const line = h('div', {}, row.element, h('button', { class: 'bare small quiet', type: 'button', onclick: () => {
      known.splice(known.indexOf(row), 1);
      line.remove();
    } }, 'Remove'));
    known.push(row);
    list.append(line);
  }
}

function select(id, names) {
  return h('select', { id }, names.map(name => h('option', { value: name }, name)));
}

function wrapped(title, control) {
  return h('label', { class: 'field' }, h('span', { class: 'label' }, title), control);
}
