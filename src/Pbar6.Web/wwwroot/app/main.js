import { mountActivity } from './commands/activity.js';
import { h, show } from './common/dom.js';
import { applyTheme, readName, readPlace } from './common/memory.js';
import { findPlace, loadSession, session } from './common/session.js';
import { askName, notice } from './parts/dialogs.js';
import { goTo, startRouter } from './router.js';
import { mountShell } from './shell.js';

applyTheme();
try {
  await loadSession();
  if (!readName()) await askName();
  const content = mountShell();
  mountActivity();
  if (!location.hash) goTo((findPlace(readPlace()) ?? session.places.find(place => !place.problem) ?? session.places[0])?.name ?? '', 'runs');
  startRouter(content);
} catch (problem) {
  show(document.body, h('main', { class: 'content' }, notice(problem.message, true)));
}
