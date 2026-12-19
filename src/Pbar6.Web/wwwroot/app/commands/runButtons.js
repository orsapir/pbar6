import { h } from '../common/dom.js';
import { commandsOf } from '../common/session.js';
import { isAbandoned } from '../parts/runStates.js';
import { openCommand } from './commandDialog.js';

const titles = { run: 'Work on it', continue: 'Continue', stop: 'Stop', retry: 'Retry open records', accept: 'Accept open records', update: 'Continue with the new script', undo: 'Undo', forget: 'Delete old values' };
const goOn = ['run', 'continue', 'retry'];
const needOldValues = ['undo', 'forget'];

const commandsByState = {
  running: ['stop'],
  changingVersion: [],
  needsDecision: ['retry', 'accept', 'update', 'undo'],
  stopped: ['continue', 'update', 'undo'],
  passed: ['undo', 'forget'],
  undone: [],
  forgotten: [],
};

export function runButtons(place, run) {
  return (isAbandoned(run) ? ['run', 'stop'] : commandsByState[run.state]).filter(name => run.keepsOldValues || !needOldValues.includes(name)).map(name => h('button', { class: `button ${goOn.includes(name) ? 'main' : ''}`, onclick: () => open(place, run, name) }, titles[name]));
}

function open(place, run, name) {
  const form = commandsOf('reflow').find(candidate => candidate.name === name);
  openCommand({ place, script: run.script, variant: run.variant, variants: run.variant ? [run.variant] : [], form: { ...form, title: titles[name] }, values: { name: run.name } });
}
