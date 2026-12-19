import { s } from './dom.js';

const shapes = {
  check: ['M20 6 9 17l-5-5'],
  alert: ['M12 9v4', 'M12 17h.01', 'M10.3 3.9 2.4 17.5A2 2 0 0 0 4.1 20.5h15.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z'],
  cross: ['M18 6 6 18', 'M6 6l12 12'],
  working: ['M21 12a9 9 0 1 1-6.2-8.6'],
  pause: ['M9 5v14', 'M15 5v14'],
  undo: ['M9 14 4 9l5-5', 'M4 9h10a6 6 0 0 1 0 12h-3'],
  plus: ['M12 5v14', 'M5 12h14'],
  runs: ['M3 7h18', 'M3 12h12', 'M3 17h7'],
  script: ['m8 8-4 4 4 4', 'm16 8 4 4-4 4', 'm13.5 5-3 14'],
  schedule: ['M12 7v5l3 2', 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z'],
  tools: ['M4 6h10', 'M18 6h2', 'M4 12h2', 'M10 12h10', 'M4 18h8', 'M16 18h4', 'M16 4v4', 'M8 10v4', 'M14 16v4'],
  output: ['m5 8 4 4-4 4', 'M12 17h7'],
  person: ['M19 20a7 7 0 0 0-14 0', 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8z'],
  theme: ['M12 3a9 9 0 1 0 0 18z', 'M12 3a9 9 0 0 1 0 18'],
  download: ['M12 4v11', 'm7 10 5 5 5-5', 'M5 20h14'],
};

export function icon(name, extra = '') {
  return s('svg', { class: `icon ${extra}`, viewBox: '0 0 24 24', 'aria-hidden': 'true' }, shapes[name].map(d => s('path', { d })));
}
