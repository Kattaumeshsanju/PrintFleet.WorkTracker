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
    <div className="grid min-h-screen bg-white lg:grid-cols-[1.05fr_0.95fr]">
      <section className="relative hidden overflow-hidden bg-gradient-to-br from-indigo-700 via-indigo-600 to-violet-700 p-12 text-white lg:flex lg:flex-col lg:justify-between">
        <div className="pointer-events-none absolute -top-32 -left-24 h-96 w-96 rounded-full bg-white/10 blur-3xl" aria-hidden="true" />
        <div className="pointer-events-none absolute right-[-6rem] bottom-[-8rem] h-[28rem] w-[28rem] rounded-full bg-fuchsia-400/25 blur-3xl" aria-hidden="true" />
        <div className="pointer-events-none absolute inset-0 bg-[radial-gradient(rgb(255_255_255/0.12)_1px,transparent_1px)] [background-size:22px_22px] [mask-image:linear-gradient(to_bottom,black,transparent)]" aria-hidden="true" />

        <div className="relative flex items-center gap-3">
          <span className="grid h-11 w-11 place-items-center rounded-2xl bg-white/15 ring-1 ring-white/25 backdrop-blur">
            <svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 7l3.5 10L12 9l4.5 8L20 7" /></svg>
          </span>
          <div className="font-display text-xl font-extrabold tracking-tight">WorkTracker</div>
        </div>

        <div className="relative max-w-lg">
          <p className="font-display text-[2.6rem] leading-[1.1] font-extrabold tracking-tight">Plan the month.<br />Record the day.<br /><span className="bg-gradient-to-r from-amber-200 to-pink-200 bg-clip-text text-transparent">Review the work.</span></p>
          <p className="mt-5 max-w-md text-indigo-100">Monthly plans, timed daily work and a clear view for every team lead, all in one place.</p>
          <div className="mt-8 grid max-w-md grid-cols-3 gap-3">
            {[["Plan", "Monthly goals"], ["Log", "Daily timeline"], ["Review", "Team reports"]].map(([title, text]) => (
              <div key={title} className="rounded-2xl bg-white/10 px-3 py-3 ring-1 ring-white/15 backdrop-blur">
                <div className="font-display font-bold">{title}</div>
                <div className="text-xs text-indigo-100">{text}</div>
              </div>
            ))}
          </div>
        </div>

        <div className="relative text-sm text-indigo-200">Internal engineering workspace</div>
      </section>

      <section className="flex items-center justify-center px-6 py-12">
        <form className="w-full max-w-sm animate-slide-up" onSubmit={submit}>
          <div className="mb-8 flex items-center gap-3 lg:hidden">
            <span className="grid h-10 w-10 place-items-center rounded-xl bg-gradient-to-br from-indigo-500 to-violet-600 text-white shadow-md shadow-indigo-500/25">
              <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M4 7l3.5 10L12 9l4.5 8L20 7" /></svg>
            </span>
            <div className="font-display text-lg font-extrabold tracking-tight">WorkTracker</div>
          </div>
          <h1 className="font-display text-3xl font-extrabold tracking-tight">Welcome back</h1>
          <p className="mt-1.5 text-sm text-muted">Sign in with your work email and password, or your company Microsoft account.</p>

          <button
            type="button"
            className="mt-7 flex h-11 w-full items-center justify-center gap-3 rounded-xl border border-line bg-white px-3 text-sm font-semibold text-ink shadow-[0_1px_0_rgb(15_23_42/0.03)] transition hover:border-slate-300 hover:bg-slate-50 disabled:opacity-60"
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

          <div className="my-6 flex items-center gap-3 text-xs font-medium text-slate-400">
            <span className="h-px flex-1 bg-line" />
            or with email
            <span className="h-px flex-1 bg-line" />
          </div>

          <label className="block text-sm font-medium text-slate-700">Email
            <input className={`${inputClass} mt-1.5 h-11`} type="email" autoComplete="username" placeholder="you@company.com" value={email} onChange={(event) => setEmail(event.target.value)} required />
          </label>
          <label className="mt-4 block text-sm font-medium text-slate-700">Password
            <input className={`${inputClass} mt-1.5 h-11`} type="password" autoComplete="current-password" placeholder="••••••••" value={password} onChange={(event) => setPassword(event.target.value)} required />
          </label>
          {error ? <div role="alert" className="mt-4 rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-800">{error}</div> : null}
          <Button className="mt-6 h-11 w-full" disabled={busy || returning}>{busy ? "Signing in…" : "Sign in"}</Button>
          <p className="mt-6 text-center text-xs text-muted">Trouble signing in? Ask your administrator to reset your password.</p>
        </form>
      </section>
    </div>
  );
}
