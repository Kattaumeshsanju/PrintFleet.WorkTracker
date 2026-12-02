import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { Navigate } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { completeMicrosoftLogin, startMicrosoftLogin } from "../auth/microsoft";
import type { MicrosoftLoginConfig } from "../auth/microsoft";
import { Button, inputClass } from "../components/ui";
import { api, errorText } from "../services/api";

function MicrosoftLogo() {
  return (
    <svg width="18" height="18" viewBox="0 0 21 21" aria-hidden="true">
      <rect x="1" y="1" width="9" height="9" fill="#f25022" />
      <rect x="11" y="1" width="9" height="9" fill="#7fba00" />
      <rect x="1" y="11" width="9" height="9" fill="#00a4ef" />
      <rect x="11" y="11" width="9" height="9" fill="#ffb900" />
    </svg>
  );
}

export function LoginPage() {
  const { user, login, acceptLogin } = useAuth();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [microsoft, setMicrosoft] = useState<MicrosoftLoginConfig | null>(null);
  const [returning, setReturning] = useState(() => window.location.hash.includes("code=") || window.location.hash.includes("error="));

  useEffect(() => {
    let cancelled = false;
    completeMicrosoftLogin()
      .then((result) => {
        if (cancelled) return;
        if (result) acceptLogin(result);
      })
      .catch((err: unknown) => {
        if (!cancelled) setError(err instanceof Error ? err.message : "Microsoft sign-in failed.");
      })
      .finally(() => {
        if (!cancelled) setReturning(false);
      });
    api<MicrosoftLoginConfig>("/api/auth/microsoft")
      .then((config) => { if (!cancelled) setMicrosoft(config); })
      .catch(() => { if (!cancelled) setMicrosoft({ enabled: false, tenantId: "", clientId: "" }); });
    return () => { cancelled = true; };
  }, [acceptLogin]);

  if (user) return <Navigate to={user.role === "CEO" ? "/executive" : "/"} replace />;

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await login(email, password);
    } catch (err) {
      setError(errorText(err));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="grid min-h-screen lg:grid-cols-[1.1fr_0.9fr]">
      <section className="hidden flex-col justify-between bg-[#101820] p-12 text-white lg:flex">
        <div className="flex items-center gap-3">
          <div className="grid h-11 w-11 place-items-center rounded-xl bg-brass font-display font-bold">WT</div>
          <div className="font-display text-xl font-semibold">WorkTracker</div>
        </div>
        <div>
          <p className="font-display text-4xl leading-tight font-semibold">Plan the month.<br />Record the day.<br />Review the work.</p>
          <p className="mt-4 max-w-md text-[#d5cec2]">A ledger for an engineering team: monthly plans, timed daily work, and a clear view for the team lead.</p>
        </div>
        <div className="text-sm text-[#b7b0a4]">Internal engineering workspace</div>
      </section>
      <section className="flex items-center justify-center bg-paper px-6 py-12">
        <form className="w-full max-w-md" onSubmit={submit}>
          <div className="mb-6 flex items-center gap-3 lg:hidden">
            <div className="grid h-10 w-10 place-items-center rounded-xl bg-brass font-display text-sm font-bold text-white">WT</div>
            <div className="font-display text-lg font-semibold">WorkTracker</div>
          </div>
          <h1 className="font-display text-3xl font-semibold">Sign in</h1>
          <p className="mt-1 text-sm text-muted">Use your work email and password, or your company Microsoft account.</p>
          <label className="mt-6 block text-sm font-semibold">Email
            <input className={`${inputClass} mt-1`} type="email" autoComplete="username" value={email} onChange={(event) => setEmail(event.target.value)} required />
          </label>
          <label className="mt-3 block text-sm font-semibold">Password
            <input className={`${inputClass} mt-1`} type="password" autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} required />
          </label>
          {error ? <div role="alert" className="mt-3 rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-900">{error}</div> : null}
          <Button className="mt-5 w-full" disabled={busy || returning}>{busy ? "Signing in…" : "Sign in"}</Button>
          <div className="my-4 flex items-center gap-3 text-xs font-semibold uppercase tracking-wide text-muted">
            <span className="h-px flex-1 bg-line" />
            or
            <span className="h-px flex-1 bg-line" />
          </div>
          <button
            type="button"
            className="flex w-full items-center justify-center gap-3 rounded-xl border border-line bg-white px-3 py-2.5 text-sm font-semibold text-ink hover:bg-slate-50 disabled:opacity-60"
            disabled={busy || returning}
            onClick={() => {
              setError("");
              setBusy(true);
              startMicrosoftLogin(microsoft ?? { enabled: false, tenantId: "", clientId: "" }).catch((err: unknown) => {
                setError(err instanceof Error ? err.message : "Microsoft sign-in failed.");
                setBusy(false);
              });
            }}
          >
            <MicrosoftLogo />
            {returning ? "Finishing Microsoft sign-in…" : "Sign in with Microsoft"}
          </button>
        </form>
      </section>
    </div>
  );
}
