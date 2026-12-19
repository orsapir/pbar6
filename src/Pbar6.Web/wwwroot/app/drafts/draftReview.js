import { download, post } from '../common/api.js';
import { h } from '../common/dom.js';
import { icon } from '../common/icons.js';
import { session } from '../common/session.js';
import { codeView } from '../parts/codeView.js';
import { notice, showProblem } from '../parts/dialogs.js';
import { goTo } from '../router.js';

export function draftReview(place, draft, startOver) {
  const message = h('div');
  const files = draft.files.map(file => ({ ...file }));
  const footer = session.isDeployed
    ? h('button', { class: 'button main', onclick: () => finish(() => download('/api/drafts/zip', { name: draft.name, files }, `${draft.name}.zip`)) }, icon('download'), 'Download script')
    : h('button', { class: 'button main', onclick: () => finish(save) }, 'Save script');
  return [
    notice('Now the rule: which fields, and how each value is made. Delete the fields that you do not need.'),
    h('section', { class: 'section' },
      h('header', { class: 'run-line' }, h('h2', {}, draft.name), h('button', { class: 'bare small quiet', onclick: startOver }, 'Start over')),
      codeView(files, { canEdit: true, footer })),
    message,
    session.isDeployed && nextSteps(place, draft),
  ];

  async function save() {
    await post('/api/drafts/save', { name: draft.name, files });
    goTo(place, 'scripts', draft.name);
  }

  async function finish(work) {
    try {
      await work();
    } catch (problem) {
      showProblem(message, problem);
    }
  }
}

function nextSteps(place, draft) {
  const steps = [
    `Unpack the download in your pbar6 folder. The files go to scripts/${draft.name}.`,
    `Try it: pbar ${draft.name} try --on ${place}`,
    'Open a pull request. When it is merged and the new image is deployed, the script shows up here.',
  ];
  return h('section', { class: 'section' }, h('h2', {}, 'What happens next'), h('ol', { class: 'panel steps' }, steps.map(text => h('li', {}, h('p', {}, text)))));
}
