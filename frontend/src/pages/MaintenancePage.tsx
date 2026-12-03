export function MaintenancePage() {
  return (
    <div className="grid min-h-screen place-items-center bg-gradient-to-br from-indigo-700 via-indigo-600 to-violet-700 px-6 text-white">
      <div className="max-w-lg text-center">
        <div className="mx-auto grid h-14 w-14 place-items-center rounded-2xl bg-white/15 ring-1 ring-white/25">
          <svg viewBox="0 0 24 24" width="26" height="26" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 7l3.5 10L12 9l4.5 8L20 7" /></svg>
        </div>
        <h1 className="mt-6 font-display text-3xl font-extrabold tracking-tight">Server under maintenance</h1>
        <p className="mt-3 text-indigo-100">WorkTracker is unavailable while an update is in progress. Please wait a few minutes, then refresh this page.</p>
      </div>
    </div>
  );
}
