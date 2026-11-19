// Explicit release points make request races deterministic without timed sleeps.
export function deferred() {
  let resolve!: () => void;
  const promise = new Promise<void>((done) => { resolve = done; });
  return { promise, resolve };
}

export function gate() {
  const { promise, resolve } = deferred();
  return { promise, release: resolve };
}
