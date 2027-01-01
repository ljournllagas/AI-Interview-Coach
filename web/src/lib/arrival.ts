// A client navigation keeps this variable and a reload clears it, so a target page can tell that the
// app opened it after an action, and not a link or a reload.
let arrival: string | null = null;

/** Names the page that the app is about to open. */
export function setArrival(path: string): void {
  arrival = path;
}

/** True one time, for the page that the app opened. */
export function takeArrival(path: string): boolean {
  if (arrival !== path) return false;
  arrival = null;
  return true;
}
