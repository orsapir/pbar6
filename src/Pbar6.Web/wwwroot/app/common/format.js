const whole = new Intl.NumberFormat('en-US');

export function count(number) {
  return whole.format(number);
}

export function shortCount(number) {
  if (number >= 1_000_000) return `${trim(number / 1_000_000)}M`;
  if (number >= 10_000) return `${trim(number / 1_000)}K`;
  return count(Math.round(number));
}

export function percent(part, total) {
  if (!total) return 0;
  return part < total ? Math.min(99, Math.floor((part / total) * 100)) : 100;
}

export function duration(seconds) {
  if (seconds < 60) return `${Math.max(0, Math.round(seconds))} s`;
  if (seconds < 3600) return `${Math.round(seconds / 60)} min`;
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.round((seconds % 3600) / 60);
  if (hours < 48) return minutes ? `${hours} h ${minutes} min` : `${hours} h`;
  return `${Math.round(seconds / 86400)} days`;
}

export function time(value) {
  const date = new Date(value);
  const hour = date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  if (date.toDateString() === new Date().toDateString()) return `today ${hour}`;
  const isThisYear = date.getFullYear() === new Date().getFullYear();
  return `${date.toLocaleDateString([], { day: 'numeric', month: 'short', year: isThisYear ? undefined : 'numeric' })}, ${hour}`;
}

export function clock(value) {
  return new Date(value).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' });
}

export function secondsBetween(from, to) {
  return (new Date(to) - new Date(from)) / 1000;
}

export function plural(number, one, many) {
  return `${count(number)} ${number === 1 ? one : many}`;
}

function trim(number) {
  return number.toFixed(number < 10 ? 1 : 0).replace('.0', '');
}
