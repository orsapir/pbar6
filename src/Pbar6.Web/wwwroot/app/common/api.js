import { readName } from './memory.js';

export class Problem extends Error {}

export function get(path) {
  return send('GET', path);
}

export function post(path, body) {
  return send('POST', path, body ?? {});
}

export function put(path, body) {
  return send('PUT', path, body);
}

export async function download(path, body, fileName) {
  const answer = await request('POST', path, body);
  const address = URL.createObjectURL(await answer.blob());
  const link = document.createElement('a');
  link.href = address;
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(address), 10_000);
}

async function send(method, path, body) {
  const text = await (await request(method, path, body)).text();
  return text ? JSON.parse(text) : null;
}

async function request(method, path, body) {
  const headers = { 'X-Pbar-Name': encodeURIComponent(readName() ?? '') };
  if (body) headers['Content-Type'] = 'application/json';
  let answer;
  try {
    answer = await fetch(path, { method, headers, body: body && JSON.stringify(body) });
  } catch {
    throw new Problem('The server of this page does not answer.');
  }
  if (answer.ok) return answer;
  const problem = await answer.json().catch(() => null);
  throw new Problem(problem?.problem ?? `The server answered with ${answer.status}.`);
}
