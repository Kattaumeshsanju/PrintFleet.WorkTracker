// After the site is updated, a tab that was already open still runs the old app. When it opens a page it has not
// loaded yet, it asks for that page's old file, which the update removed. Reloading picks up the new app.

const KEY = "worktracker:reloaded-for-update";
// One automatic reload per minute at most, so a real outage cannot cause a reload loop.
const GAP_MS = 60_000;

/** True for the errors browsers give when a page's script file cannot be loaded. */
export function isMissingPageFile(error: unknown) {
  const text = error instanceof Error ? `${error.name} ${error.message}` : String(error ?? "");
  return /dynamically imported module|Importing a module script failed|error loading dynamically imported module|ChunkLoadError|Loading chunk .* failed|Unable to preload CSS/i.test(text);
}

/** Reloads the page unless it already did so in the last minute. Returns false when it held back. */
export function reloadForUpdate() {
  try {
    const last = Number(sessionStorage.getItem(KEY) ?? 0);
    if (Date.now() - last < GAP_MS) return false;
    sessionStorage.setItem(KEY, String(Date.now()));
  } catch {
    // Storage blocked: reload anyway; the browser's own back-off stops a loop.
  }
  window.location.reload();
  return true;
}

/** Vite reports a failed page-file load with this event; reload instead of leaving the screen blank. */
export function watchForUpdates() {
  window.addEventListener("vite:preloadError", (event) => {
    if (reloadForUpdate()) event.preventDefault();
  });
}
