import { createContext, useContext, useEffect, useMemo, useState } from "react";
import type { ButtonHTMLAttributes, ReactNode } from "react";
import type { LucideIcon } from "lucide-react";
import { AlertTriangle, CheckCircle2, Inbox, X } from "lucide-react";
import { label } from "../utils/format";

const tones: Record<string, string> = {
  Completed: "bg-emerald-50 text-emerald-700 ring-emerald-200 [--dot:var(--color-emerald-500)]",
  InProgress: "bg-indigo-50 text-indigo-700 ring-indigo-200 [--dot:var(--color-indigo-500)]",
  Blocked: "bg-amber-50 text-amber-800 ring-amber-200 [--dot:var(--color-amber-500)]",
  Planned: "bg-slate-100 text-slate-700 ring-slate-200 [--dot:var(--color-slate-400)]",
  Cancelled: "bg-slate-100 text-slate-500 ring-slate-200 [--dot:var(--color-slate-300)]",
  Submitted: "bg-emerald-50 text-emerald-700 ring-emerald-200 [--dot:var(--color-emerald-500)]",
  Pending: "bg-amber-50 text-amber-800 ring-amber-200 [--dot:var(--color-amber-500)]",
  Open: "bg-sky-50 text-sky-700 ring-sky-200 [--dot:var(--color-sky-500)]",
  Locked: "bg-slate-200 text-slate-800 ring-slate-300 [--dot:var(--color-slate-500)]",
  Active: "bg-emerald-50 text-emerald-700 ring-emerald-200 [--dot:var(--color-emerald-500)]",
  OnHold: "bg-amber-50 text-amber-800 ring-amber-200 [--dot:var(--color-amber-500)]",
  Ongoing: "bg-sky-50 text-sky-700 ring-sky-200 [--dot:var(--color-sky-500)]",
  Overdue: "bg-rose-50 text-rose-700 ring-rose-200 [--dot:var(--color-rose-500)]",
  Failed: "bg-rose-50 text-rose-700 ring-rose-200 [--dot:var(--color-rose-500)]",
  Critical: "bg-rose-50 text-rose-700 ring-rose-200 [--dot:var(--color-rose-500)]",
  High: "bg-orange-50 text-orange-700 ring-orange-200 [--dot:var(--color-orange-500)]",
  Medium: "bg-sky-50 text-sky-700 ring-sky-200 [--dot:var(--color-sky-500)]",
  Low: "bg-slate-100 text-slate-600 ring-slate-200 [--dot:var(--color-slate-400)]",
};

export const inputClass = "w-full rounded-xl border border-line bg-white px-3 py-2 text-sm text-ink shadow-[0_1px_0_rgb(15_23_42/0.02)] outline-none transition placeholder:text-slate-400 hover:border-slate-300 focus:border-brass focus:ring-4 focus:ring-brass/15 disabled:bg-slate-50 disabled:text-muted";

export function Badge({ value }: { value: string }) {
  return (
    <span className={`inline-flex items-center gap-1.5 rounded-full px-2 py-0.5 text-xs font-semibold whitespace-nowrap ring-1 ring-inset ${tones[value] ?? "bg-slate-100 text-slate-700 ring-slate-200 [--dot:var(--color-slate-400)]"}`}>
      <span className="h-1.5 w-1.5 rounded-full bg-[var(--dot)]" aria-hidden="true" />
      <span className="sr-only">Status: </span>{label(value)}
    </span>
  );
}

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & { variant?: "primary" | "secondary" | "ghost" | "danger" };

export function Button({ variant = "primary", className = "", ...props }: ButtonProps) {
  const styles = {
    primary: "bg-brass text-white shadow-[0_1px_2px_rgb(79_70_229/0.3),inset_0_1px_0_rgb(255_255_255/0.15)] hover:bg-brass-strong",
    secondary: "bg-ink text-white shadow-sm hover:bg-slate-800",
    ghost: "border border-line bg-white text-ink shadow-[0_1px_0_rgb(15_23_42/0.03)] hover:border-slate-300 hover:bg-slate-50",
    danger: "bg-rose-600 text-white shadow-sm hover:bg-rose-700",
  }[variant];
  return <button className={`inline-flex items-center justify-center gap-2 rounded-xl px-3.5 py-2 text-sm font-semibold transition active:scale-[0.98] disabled:cursor-not-allowed disabled:opacity-50 disabled:active:scale-100 ${styles} ${className}`} {...props} />;
}

export function Field({ label: text, hint, required, children }: { label: string; hint?: string; required?: boolean; children: ReactNode }) {
  return (
    <label className="block text-sm">
      <span className="mb-1.5 block font-medium text-slate-700">{text}{required ? <span className="text-rose-600"> *</span> : null}</span>
      {children}
      {hint ? <span className="mt-1 block text-xs text-muted">{hint}</span> : null}
    </label>
  );
}

export function Modal({ open, title, children, onClose }: { open: boolean; title: string; children: ReactNode; onClose: () => void }) {
  useEffect(() => {
    if (!open) return;
    function onKey(event: KeyboardEvent) {
      if (event.key === "Escape") onClose();
    }
    document.addEventListener("keydown", onKey);
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = overflow;
    };
  }, [open, onClose]);
  if (!open) return null;
  return (
    <div className="fixed inset-0 z-50 flex animate-fade-in items-start justify-center overflow-y-auto bg-slate-900/40 p-4 backdrop-blur-sm sm:p-8" onMouseDown={onClose}>
      <div className="my-4 w-full max-w-xl animate-pop-in rounded-2xl border border-line bg-card shadow-[var(--shadow-raised)]" role="dialog" aria-modal="true" aria-label={title} onMouseDown={(event) => event.stopPropagation()}>
        <div className="flex items-center justify-between gap-4 border-b border-line px-5 py-4">
          <h2 className="font-display text-lg font-bold tracking-tight">{title}</h2>
          <button className="grid h-8 w-8 place-items-center rounded-lg text-muted transition hover:bg-slate-100 hover:text-ink" onClick={onClose} aria-label="Close"><X size={18} /></button>
        </div>
        <div className="p-5">{children}</div>
      </div>
    </div>
  );
}

export function ConfirmDialog({ open, title, body, confirmLabel, busy, onConfirm, onClose }: { open: boolean; title: string; body: string; confirmLabel: string; busy?: boolean; onConfirm: () => void; onClose: () => void }) {
  return (
    <Modal open={open} title={title} onClose={onClose}>
      <div className="flex gap-3">
        <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-rose-50 text-rose-600"><AlertTriangle size={18} /></span>
        <p className="pt-2 text-sm text-muted">{body}</p>
      </div>
      <div className="mt-5 flex justify-end gap-2">
        <Button type="button" variant="ghost" onClick={onClose}>Cancel</Button>
        <Button type="button" variant="danger" disabled={busy} onClick={onConfirm}>{busy ? "Working…" : confirmLabel}</Button>
      </div>
    </Modal>
  );
}

const statTones = {
  indigo: "bg-indigo-50 text-indigo-600",
  emerald: "bg-emerald-50 text-emerald-600",
  amber: "bg-amber-50 text-amber-600",
  sky: "bg-sky-50 text-sky-600",
  rose: "bg-rose-50 text-rose-600",
  violet: "bg-violet-50 text-violet-600",
} as const;

export type StatTone = keyof typeof statTones;

export function Stat({ label: text, value, hint, icon: Icon, tone = "indigo" }: { label: string; value: string; hint?: string; icon?: LucideIcon; tone?: StatTone }) {
  return (
    <div className="group relative overflow-hidden rounded-2xl border border-line bg-card px-4 py-4 shadow-[var(--shadow-card)] transition hover:-translate-y-0.5 hover:shadow-md">
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <div className="text-xs font-medium text-muted">{text}</div>
          <div className="mt-1.5 font-display text-2xl font-bold tracking-tight text-ink tabular-nums">{value}</div>
        </div>
        {Icon ? <span className={`grid h-9 w-9 shrink-0 place-items-center rounded-xl ${statTones[tone]}`}><Icon size={18} /></span> : null}
      </div>
      {hint ? <div className="mt-1 text-xs text-muted">{hint}</div> : null}
    </div>
  );
}

export function ProgressMeter({ value, label: text }: { value: number | null; label: string }) {
  const ready = value !== null && !Number.isNaN(value);
  return (
    <div>
      <div className="mb-1.5 flex justify-between text-xs text-muted"><span>{text}</span><span className="font-semibold text-ink tabular-nums">{ready ? `${value}%` : "No counted goals"}</span></div>
      <div className="h-2 overflow-hidden rounded-full bg-slate-100" role="meter" aria-label={text} aria-valuemin={0} aria-valuemax={100} aria-valuenow={ready ? value : 0}>
        <div className="h-full rounded-full bg-gradient-to-r from-indigo-500 to-violet-500 transition-[width] duration-500" style={{ width: `${ready ? Math.max(0, Math.min(100, value)) : 0}%` }} />
      </div>
    </div>
  );
}

export function Skeleton({ className = "h-20" }: { className?: string }) {
  return <div className={`animate-pulse rounded-xl bg-slate-200/70 ${className}`} />;
}

export function Loading({ label: text = "Loading" }: { label?: string }) {
  return (
    <div className="space-y-3" role="status" aria-live="polite">
      <span className="sr-only">{text}</span>
      <Skeleton className="h-8 w-56" />
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{[0, 1, 2, 3].map((item) => <Skeleton key={item} />)}</div>
      <Skeleton className="h-64" />
    </div>
  );
}

export function Alert({ children }: { children: ReactNode }) {
  return (
    <div role="alert" className="flex items-start gap-2 rounded-xl border border-rose-200 bg-rose-50 px-3 py-2.5 text-sm text-rose-800">
      <AlertTriangle size={16} className="mt-0.5 shrink-0" />
      <div className="min-w-0">{children}</div>
    </div>
  );
}

export function Empty({ title, body, action }: { title: string; body: string; action?: ReactNode }) {
  return (
    <div className="rounded-2xl border border-dashed border-slate-300 bg-card/60 px-6 py-12 text-center">
      <span className="mx-auto grid h-12 w-12 place-items-center rounded-2xl bg-brass-soft text-brass"><Inbox size={22} /></span>
      <h3 className="mt-3 font-display text-lg font-bold">{title}</h3>
      <p className="mx-auto mt-1 max-w-md text-sm text-muted">{body}</p>
      {action ? <div className="mt-4">{action}</div> : null}
    </div>
  );
}

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-3">
      <div className="min-w-0">
        <h1 className="font-display text-2xl font-bold tracking-tight text-ink sm:text-[1.75rem]">{title}</h1>
        {subtitle ? <p className="mt-1 max-w-3xl text-sm text-muted">{subtitle}</p> : null}
      </div>
      {actions ? <div className="flex flex-wrap gap-2">{actions}</div> : null}
    </div>
  );
}

export function Panel({ title, children, action }: { title?: string; children: ReactNode; action?: ReactNode }) {
  return (
    <section className="rounded-2xl border border-line bg-card shadow-[var(--shadow-card)]">
      {title ? (
        <div className="flex items-center justify-between gap-3 border-b border-line/70 px-5 py-3.5">
          <h2 className="font-display text-base font-bold tracking-tight">{title}</h2>
          {action}
        </div>
      ) : null}
      <div className={title ? "p-5" : "p-4"}>{children}</div>
    </section>
  );
}

/** A row of pill buttons for switching between views. */
export function Segmented<T extends string>({ value, options, onChange, label: text }: { value: T; options: readonly (readonly [T, string])[]; onChange: (value: T) => void; label: string }) {
  return (
    <div className="inline-flex rounded-xl border border-line bg-white p-1 shadow-[var(--shadow-card)]" role="tablist" aria-label={text}>
      {options.map(([key, name]) => (
        <button
          key={key}
          role="tab"
          aria-selected={value === key}
          className={`rounded-lg px-3 py-1.5 text-sm font-semibold transition ${value === key ? "bg-brass text-white shadow-sm" : "text-muted hover:bg-slate-50 hover:text-ink"}`}
          onClick={() => onChange(key)}
        >
          {name}
        </button>
      ))}
    </div>
  );
}

type ToastItem = { id: number; message: string; tone: "ok" | "error" };
const ToastContext = createContext<(message: string, tone?: "ok" | "error") => void>(() => undefined);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);
  const push = useMemo(() => (message: string, tone: "ok" | "error" = "ok") => {
    const id = Date.now() + Math.random();
    setToasts((current) => [...current, { id, message, tone }]);
    window.setTimeout(() => setToasts((current) => current.filter((item) => item.id !== id)), 4200);
  }, []);

  return (
    <ToastContext.Provider value={push}>
      {children}
      <div className="fixed right-4 bottom-20 z-[60] flex w-[min(100%-2rem,24rem)] flex-col gap-2 lg:bottom-4" aria-live="polite">
        {toasts.map((toast) => (
          <div key={toast.id} className="flex animate-slide-up items-start gap-3 rounded-xl border border-line bg-white px-4 py-3 text-sm font-medium text-ink shadow-[var(--shadow-raised)]">
            {toast.tone === "error"
              ? <AlertTriangle size={18} className="mt-px shrink-0 text-rose-600" />
              : <CheckCircle2 size={18} className="mt-px shrink-0 text-emerald-600" />}
            <span className="min-w-0">{toast.message}</span>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  return useContext(ToastContext);
}
