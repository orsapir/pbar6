import { h, show } from './common/dom.js';
import { savePlace } from './common/memory.js';
import { findPlace } from './common/session.js';
import { newScriptPage } from './pages/newScript.js';
import { runPage } from './pages/run.js';
import { runsPage } from './pages/runs.js';
import { schedulesPage } from './pages/schedules.js';
import { scriptPage } from './pages/script.js';
import { scriptsPage } from './pages/scripts.js';
import { testPage } from './pages/test.js';
import { toolsPage } from './pages/tools.js';
import { notice } from './parts/dialogs.js';
import { markCurrent } from './shell.js';

const pages = {
  runs: ({ place, detail, target }) => detail ? runPage(place, Number(detail), target) : runsPage(place, target),
  scripts: ({ place, detail, target }) => detail ? scriptPage(place, detail, target) : scriptsPage(place, target),
  schedules: ({ place, detail, target }) => schedulesPage(place, detail, target),
  new: ({ place, target }) => newScriptPage(place, target),
  tools: ({ place, target }) => toolsPage(place, target),
  test: ({ place, target }) => testPage(place, target),
};

export function link(...parts) {
  return `#/${parts.map(encodeURIComponent).join('/')}`;
}

export function goTo(...parts) {
  location.hash = link(...parts);
}

export function readRoute() {
  const [place, page = 'runs', detail] = location.hash.replace(/^#\//, '').split('/').map(decodeURIComponent);
  return { place, page, detail };
}

export function startRouter(content) {
  let leave;

  function open() {
    leave?.();
    const { place, page, detail } = readRoute();
    const target = h('div', { class: 'page' });
    show(content, target);
    scrollTo(0, 0);
    markCurrent(place, page);
    leave = openPage(target, place, page, detail);
  }

  addEventListener('hashchange', open);
  open();
}

function openPage(target, place, page, detail) {
  const known = findPlace(place);
  if (!known || !pages[page]) {
    show(target, h('h1', {}, 'This page does not exist'), h('p', { class: 'quiet' }, known ? 'Choose a page in the menu.' : `There is no place "${place}". Choose one in the menu.`));
    return undefined;
  }
  savePlace(place);
  if (known.problem) {
    show(target, h('h1', {}, `The settings of ${place} are not right`), notice(known.problem, true));
    return undefined;
  }
  return pages[page]({ place, detail, target });
}
