import { post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { findPlace, loadContents, session } from '../common/session.js';
import { notice, openDialog, showProblem } from '../parts/dialogs.js';
import { askPerson } from '../parts/questions.js';
import { openJob } from './activity.js';
import { createField, readField } from './commandFields.js';
import { createDateFields } from './dateFields.js';

const effects = ['nothing', 'files', 'ownTables', 'yourData'];
const personInputs = ['by', 'owner'];
const everything = 'everything';
const mayDelete = 'may-delete';

export async function openCommand({ place, form, script, variants = [], variant, values = {}, hasDates = true }) {
  const sources = await loadContents(place).catch(() => ({ indices: [], topics: [], datasets: [], dataSources: [] }));
  const inputs = form.inputs.filter(input => !personInputs.includes(input.name) && (hasDates || (input.kind !== 'time' && input.name !== 'last-hours')));
  const canTakeEverything = form.inputs.some(input => input.name === everything);
  const lacksDates = !hasDates && !canTakeEverything && form.inputs.some(input => input.kind === 'time' && input.isRequired) && !values.name;
  const rare = inputs.filter(input => input.isRare);
  const effect = h('div');
  const problem = h('div');
  const submit = h('button', { class: 'button main' }, form.title);
  const variantSelect = h('select', { id: 'variant' }, h('option', { value: '' }, 'None, the normal data sources'), variants.map(name => h('option', { value: name }, name)));
  variantSelect.value = variant ?? '';

  const body = h('form', { class: 'dialog', novalidate: true, oninput: refresh, onsubmit: start },
    h('header', {}, h('h2', {}, script ? `${form.title}: ${script}` : form.title), h('p', { class: 'quiet' }, form.about)),
    variants.length > 0 && h('div', { class: 'field' }, h('label', { for: 'variant' }, 'Variant'), variantSelect),
    inputs.filter(input => !rare.includes(input) && input.kind !== 'time' && input.name !== everything).map(input => createField(input, sources, values[input.name])),
    inputs.some(input => input.kind === 'time') && createDateFields(values, explainDates(inputs, canTakeEverything)),
    inputs.filter(input => input.name === everything).map(input => createField(input, sources, values[input.name])),
    lacksDates && notice('A run needs dates, and this script does not say which field holds them. Add .DateField(row => row.SomeDate) to the script first.', true),
    !hasDates && !lacksDates && form.inputs.some(input => input.kind === 'time' || input.name === 'last-hours') && h('p', { class: 'quiet small' }, `To choose dates here, add ${canTakeEverything ? 'date: row => row.SomeDate to each table in the script' : '.DateField(row => row.SomeDate) to the script'}.`),
    rare.length > 0 && h('details', {}, h('summary', {}, 'More options'), rare.map(input => createField(input, sources, values[input.name]))),
    effect, problem,
    h('footer', {}, h('button', { class: 'button', type: 'button', onclick: () => dialog.close() }, 'Cancel'), submit));
  const dialog = openDialog(body);
  refresh();

  function refresh() {
    const isProduction = findPlace(place)?.isProduction;
    const chosen = inputs.filter(input => input.effect && readField(body, input).length > 0).map(input => input.effect);
    const strongest = [form.effect, ...chosen].sort((one, other) => effects.indexOf(other) - effects.indexOf(one))[0];
    const changesData = strongest === 'yourData';
    const isForbidden = isProduction && effects.indexOf(strongest) >= effects.indexOf('ownTables') && !session.mayChangeProduction;
    const isFinal = chosen.includes('yourData');
    submit.disabled = isForbidden || lacksDates;
    submit.className = `button ${isFinal || (isProduction && changesData) ? 'danger' : 'main'}`;
    show(effect, describe(strongest, isForbidden, isFinal));
  }

  function describe(strongest, isForbidden, isFinal) {
    if (isForbidden) return notice(`This page may only look at ${place}, because it is production.`);
    if (isFinal) return notice("This can't be undone.", true);
    if (strongest === 'yourData') return notice(`This changes data on ${place}.${findPlace(place)?.isProduction ? ' You are asked twice before it starts.' : ''}`);
    return strongest === 'nothing' && h('p', { class: 'quiet small' }, 'This only reads. Nothing is changed.');
  }

  function needsPerson(given) {
    return form.needsPerson || form.effect === 'yourData' || inputs.some(input => given[input.name] && (input.needsPerson || input.effect === 'yourData'));
  }

  function describeWish(given) {
    const chosen = inputs.filter(input => given[input.name]).map(input => (input.kind === 'switch' ? input.label : `${input.label}: ${(input.kind === 'time' ? given[input.name].map(moment => new Date(Number(moment)).toLocaleString()) : given[input.name]).join(', ')}`));
    return `${script ? `${form.title}: ${script}` : form.title}, on ${place}. ${chosen.join('. ')}`;
  }

  async function start(event) {
    event.preventDefault();
    const missing = inputs.find(input => input.isRequired && readField(body, input).length === 0 && !(input.notNeededWith && isGiven(body.elements[input.notNeededWith])));
    if (missing) {
      showProblem(problem, { message: `Fill in "${missing.label}".` });
      body.elements[missing.name].focus();
      return;
    }
    submit.disabled = true;
    try {
      const given = Object.fromEntries(inputs.map(input => [input.name, readField(body, input)]).filter(([, value]) => value.length > 0));
      const answers = await askPerson(place, describeWish(given), { changesData: needsPerson(given), mayDelete: Boolean(given[mayDelete]), onlyOwnTables: form.effect !== 'yourData' && !inputs.some(input => given[input.name] && input.effect === 'yourData') });
      if (answers === null) {
        refresh();
        return;
      }
      const job = await post('/api/jobs', { place, script, variant: variantSelect.value || null, command: form.name, inputs: given, answers });
      dialog.close();
      openJob(job.id);
    } catch (failure) {
      showProblem(problem, failure);
      submit.disabled = false;
    }
  }
}

function isGiven(control) {
  return control?.type === 'checkbox' ? control.checked : Boolean(control?.value);
}

function explainDates(inputs, canTakeEverything) {
  if (canTakeEverything) return 'A comparison needs both dates.';
  return inputs.some(input => input.kind === 'time' && input.isRequired) ? 'A run always needs both dates.' : 'Leave them empty for all records.';
}
