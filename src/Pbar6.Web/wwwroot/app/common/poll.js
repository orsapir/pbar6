export function poll(work, milliseconds) {
  let timer;
  let ended = false;

  async function turn() {
    if (!document.hidden) await work();
    if (!ended) timer = setTimeout(turn, milliseconds);
  }

  function wake() {
    if (document.hidden || ended) return;
    clearTimeout(timer);
    turn();
  }

  document.addEventListener('visibilitychange', wake);
  turn();
  return () => {
    ended = true;
    clearTimeout(timer);
    document.removeEventListener('visibilitychange', wake);
  };
}
