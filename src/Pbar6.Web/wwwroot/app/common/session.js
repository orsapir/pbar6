import { get } from './api.js';

export const session = { isDeployed: false, opensRequests: false, mayChangeProduction: false, places: [], commands: { tool: [], ofScripts: {} } };

const contents = new Map();

export async function loadSession() {
  Object.assign(session, await get('/api/session'));
}

export function findPlace(name) {
  return session.places.find(place => place.name === name);
}

export function commandsOf(kind) {
  return session.commands.ofScripts[kind] ?? [];
}

export function toolCommands() {
  return session.commands.tool.filter(command => !(session.isDeployed && command.effect === 'files'));
}

export function loadContents(place) {
  if (!contents.has(place)) {
    contents.set(place, get(`/api/places/${encodeURIComponent(place)}/contents`).catch(problem => {
      contents.delete(place);
      throw problem;
    }));
  }
  return contents.get(place);
}
