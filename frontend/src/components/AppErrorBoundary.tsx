import { Component, type ErrorInfo, type ReactNode } from "react";
import { isMissingPageFile, reloadForUpdate } from "../reloadOnUpdate";

type State = { error: unknown; reloading: boolean };

/**
 * Catches a page that fails to draw, so people never see a blank white screen.
 * A missing page file after an update reloads the app; anything else shows a short message with a Reload button.
 */
export class AppErrorBoundary extends Component<{ children: ReactNode }, State> {
  state: State = { error: null, reloading: false };

  static getDerivedStateFromError(error: unknown): Partial<State> {
    return { error };
  }

  componentDidCatch(error: unknown, info: ErrorInfo) {
    if (isMissingPageFile(error) && reloadForUpdate()) {
      this.setState({ reloading: true });
      return;
    }
    console.error("Page failed to load", error, info.componentStack);
  }

  render() {
    if (!this.state.error) return this.props.children;
    const updated = isMissingPageFile(this.state.error);
    return (
      <div className="grid min-h-screen place-items-center bg-paper p-6">
        <div className="w-full max-w-md rounded-2xl border border-line bg-card p-6 text-center shadow-sm">
          <h1 className="text-lg font-semibold text-ink">
            {this.state.reloading ? "Loading the latest version…" : updated ? "WorkTracker was updated" : "This page could not be shown"}
          </h1>
          {this.state.reloading ? null : (
            <>
              <p className="mt-2 text-sm text-muted">
                {updated ? "Reload to open the new version. Nothing you saved is lost." : "Reload the page. If it happens again, tell your admin which page you were opening."}
              </p>
              <button type="button" className="mt-5 rounded-lg bg-brass px-4 py-2 text-sm font-semibold text-white hover:opacity-90" onClick={() => window.location.reload()}>
                Reload
              </button>
            </>
          )}
        </div>
      </div>
    );
  }
}
