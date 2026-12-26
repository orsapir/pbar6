import { post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { findPlace, session } from '../common/session.js';
import { notice, openDialog, showProblem } from '../parts/dialogs.js';
import { createRhythm, describeHours, hoursBetweenStarts } from './rhythm.js';

const hourChoices = [1, 6, 24, 48, 168, 720];
const everything = 'everything';

export function openSchedule({ place, scripts, scriptName, added }) {
  const isProduction = findPlace(place).isProduction;
  const script = h('select', { id: 'script', onchange: refresh }, scripts.map(candidate => h('option', { value: candidate.name }, candidate.name)));
  if (scriptName) script.value = scriptName;
  const variant = h('select', { id: 'variant' });
  const variantField = h('div', { class: 'field' }, h('label', { for: 'variant' }, 'Variant'), variant);
  const hours = h('select', { id: 'hours' });
  const hoursField = h('div', { class: 'field' }, h('label', { for: 'hours' }, 'Which records'), hours, h('span', { class: 'hint' }, 'Counted back from the planned time. After a break, the next run also covers the time that was missed.'));
  const explanation = h('div');
  const gap = h('div');
  const rhythm = createRhythm();
  const confirmation = h('input', { type: 'text', id: 'confirmation', autocomplete: 'off', spellcheck: 'false' });
  const confirmField = h('div', { class: 'field' }, h('label', { for: 'confirmation' }, `Type ${place} to confirm`), confirmation);
  const problem = h('div');
  const submit = h('button', { class: 'button main' }, 'Add schedule');
  const body = h('form', { class: 'dialog', novalidate: true, oninput: refreshButton, onsubmit: save },
    h('header', {}, h('h2', {}, 'New schedule'), h('p', { class: 'quiet' }, `The workers start it on ${place}. If the last run is still working, the next one waits for it.`)),
    h('div', { class: 'field' }, h('label', { for: 'script' }, 'Script'), script),
    variantField, rhythm.element, hoursField, gap, explanation, confirmField, problem,
    h('footer', {}, h('button', { class: 'button', type: 'button', onclick: () => dialog.close() }, 'Cancel'), submit));
  const dialog = openDialog(body);
  refresh();

  function findScript() {
    return scripts.find(candidate => candidate.name === script.value);
  }

  function refresh() {
    const chosen = findScript();
    show(variant, h('option', { value: '' }, 'None, the normal data sources'), chosen.variants.map(name => h('option', { value: name }, name)));
    variantField.hidden = chosen.variants.length === 0;
    const choices = [...(chosen.hasDates ? hourChoices.map(number => [number, describeHours(number)]) : []), ...(chosen.kind === 'check' ? [[everything, 'Every record there is, each time']] : [])];
    show(hours, h('option', { value: '' }, 'Choose'), choices.map(([value, title]) => h('option', { value }, title)));
    hoursField.hidden = chosen.kind === 'store' || lacksDates(chosen);
    show(explanation, explain(chosen));
    refreshButton();
  }

  function explain(chosen) {
    if (chosen.kind === 'check') return h('p', { class: 'quiet small' }, `It compares all data sources, and changes no data.${chosen.hasDates ? '' : ' To choose hours here, add date: row => row.SomeDate to each table in the script.'}`);
    if (chosen.kind === 'store') return h('p', { class: 'quiet small' }, 'It copies every message that is new, and stops until the next time.');
    return [notice(`Each run changes data on ${place}.`), lacksDates(chosen) && notice('A run needs dates, and this script does not say which field holds them. Add .DateField(row => row.SomeDate) to the script first.', true)];
  }

  function leavesGap() {
    return hours.value !== everything && hoursBetweenStarts(rhythm.read()) > Number(hours.value);
  }

  function lacksDates(chosen) {
    return chosen.kind === 'reflow' && !chosen.hasDates;
  }

  function refreshButton() {
    const needsName = isProduction && findScript().kind === 'reflow';
    confirmField.hidden = !needsName;
    const needsHours = !hoursField.hidden;
    show(gap, needsHours && hours.value && leavesGap() && notice(`Records are left out: it starts less often than that. Choose at least ${describeHours(Math.ceil(hoursBetweenStarts(rhythm.read()))).toLowerCase()}.`));
    submit.disabled = (needsHours && !hours.value) || lacksDates(findScript()) || (isProduction && !session.mayChangeProduction) || (needsName && confirmation.value !== place);
  }

  async function save(event) {
    event.preventDefault();
    submit.disabled = true;
    try {
      await post(`/api/places/${encodeURIComponent(place)}/schedules`, { script: script.value, variant: variant.value || null, rhythm: rhythm.read(), lastHours: hoursField.hidden || hours.value === everything ? null : Number(hours.value), everything: hours.value === everything, confirmation: confirmation.value || null });
      dialog.close();
      added();
    } catch (failure) {
      showProblem(problem, failure);
      refreshButton();
    }
  }
}
