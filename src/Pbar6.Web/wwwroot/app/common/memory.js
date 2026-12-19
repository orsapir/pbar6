const nameKey = 'pbar-name';
const themeKey = 'pbar-theme';
const placeKey = 'pbar-place';

export const readName = () => localStorage.getItem(nameKey);
export const saveName = name => localStorage.setItem(nameKey, name);
export const readPlace = () => localStorage.getItem(placeKey);
export const savePlace = place => localStorage.setItem(placeKey, place);

export function applyTheme() {
  const theme = localStorage.getItem(themeKey);
  if (theme) document.documentElement.dataset.theme = theme;
}

export function switchTheme() {
  const system = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  localStorage.setItem(themeKey, (localStorage.getItem(themeKey) ?? system) === 'dark' ? 'light' : 'dark');
  applyTheme();
}
