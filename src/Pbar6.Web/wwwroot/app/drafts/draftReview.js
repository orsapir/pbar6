import { download, post } from '../common/api.js';
import { h, show } from '../common/dom.js';
import { icon } from '../common/icons.js';
import { session } from '../common/session.js';
import { codeView } from '../parts/codeView.js';
import { notice, showProblem } from '../parts/dialogs.js';
import { goTo } from '../router.js';

export function draftReview(place, draft, startOver) {
  const message = h('div');
  const files = draft.files.map(file => ({ ...file }));
  const request = h('button', { class: 'button main', onclick: openRequest }, 'Open merge request');
  const footer = h('div', { class: 'buttons' }, session.isDeployed
    ? [session.opensRequests && request, h('button', { class: session.opensRequests ? 'button' : 'button main', onclick: () => finish(() => download('/api/drafts/zip', { name: draft.name, files }, `${draft.name}.zip`)) }, icon('download'), 'Download script')]
    : h('button', { class: 'button main', onclick: () => finish(save) }, 'Save script'));
  return [
    notice('Now the rule: which fields, and how each value is made. Delete the fields that you do not need.'),
    h('section', { class: 'section' },
      h('header', { class: 'run-line' }, h('h2', {}, draft.name), h('button', { class: 'bare small quiet', onclick: startOver }, 'Start over')),
      codeView(files, { canEdit: true, footer })),
    message,
    session.isDeployed && nextSteps(place, draft),
  ];

  async function openRequest() {
    request.disabled = true;
    await finish(async () => {
      const opened = await post('/api/drafts/request', { name: draft.name, files });
      show(message, h('p', { class: 'panel done', role: 'status' }, icon('check'), 'The merge request is open. ', h('a', { href: opened.address, target: '_blank', rel: 'noopener' }, 'Read it in GitLab')));
      request.textContent = 'Merge request is open';
    });
    if (!message.querySelector('a')) request.disabled = false;
  }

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
  const shown = 'When it is merged and the new image is deployed, the script shows up here.';
  const steps = session.opensRequests
    ? ['Open the merge request. GitLab checks the script by itself.', 'Somebody else reads the rule of each field, and merges it.', shown]
    : [`Unpack the download in your pbar6 folder. The files go to scripts/${draft.name}.`, `Try it: pbar ${draft.name} try --on ${place}`, `Open a merge request. ${shown}`];
  return h('section', { class: 'section' }, h('h2', {}, 'What happens next'), h('ol', { class: 'panel steps' }, steps.map(text => h('li', {}, h('p', {}, text)))));
}
