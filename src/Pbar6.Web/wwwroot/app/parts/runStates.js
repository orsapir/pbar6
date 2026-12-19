import { h } from '../common/dom.js';
import { icon } from '../common/icons.js';

const runMarks = {
  running: ['working', 'working', 'Working'],
  changingVersion: ['working', 'working', 'Changing the script'],
  passed: ['good', 'check', 'Passed'],
  needsDecision: ['warning', 'alert', 'Needs a decision'],
  stopped: ['warning', 'pause', 'Stopped'],
  undone: ['neutral', 'undo', 'Undone'],
  forgotten: ['good', 'check', 'Passed, old values deleted'],
};

const jobMarks = {
  waiting: ['neutral', 'pause', 'Waiting'],
  working: ['working', 'working', 'Working'],
  succeeded: ['good', 'check', 'Done'],
  needsDecision: ['warning', 'alert', 'Needs a decision'],
  failed: ['bad', 'cross', 'Failed'],
  stopped: ['neutral', 'pause', 'Stopped'],
};

const phases = {
  work: 'First pass',
  sweepAfterWork: 'Looking for removed records',
  secondPass: 'Second pass',
  sweepAfterSecondPass: 'Last look',
  undo: 'Putting old values back',
};

export function isActive(run) {
  return run.state === 'running' || run.state === 'changingVersion';
}

export function isAbandoned(run) {
  return run.state === 'running' && run.liveProcesses === 0;
}

export function describePhase(run) {
  return phases[run.phase];
}

export function stateMark(run) {
  return isAbandoned(run) ? mark('warning', 'alert', 'Nobody works on it') : mark(...runMarks[run.state]);
}

export function jobMark(job) {
  return mark(...jobMarks[job.state]);
}

function mark(tone, shape, text) {
  return h('span', { class: `state ${tone}` }, icon(shape, shape === 'working' ? 'turning' : ''), text);
}
