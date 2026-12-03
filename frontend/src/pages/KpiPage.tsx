import { useCallback, useEffect, useMemo, useState } from "react";
import type { FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import { Pencil, Plus, Target, Trash2 } from "lucide-react";
import { useAuth } from "../auth/AuthContext";
import { Button, ConfirmDialog, Empty, Field, inputClass, Loading, Modal, PageHeader, Panel, Stat, useToast } from "../components/ui";
import { api, errorText } from "../services/api";
import type { KpiAppliesTo, KpiDefinition, KpiMeasure, KpiScorecard, KpiScoreItem, KpiSetup, KpiTeam } from "../types";
import { canViewOrganization, currentMonthValue, monthLabel, parseMonth } from "../utils/format";

const KPI_MEASURES: { value: KpiMeasure; label: string; hint: string }[] = [
  { value: "PlanCompletion", label: "Plan completion", hint: "How much of the month's plan was completed, weighted by estimated hours." },
  { value: "OnTimeDelivery", label: "On-time delivery", hint: "Goals due so far that were completed on or before their planned end date." },
  { value: "HoursAttainment", label: "Hours against plan", hint: "Logged hours against the planned hours of the month's goals." },
  { value: "Utilization", label: "Utilisation", hint: "Logged hours against 8 hours on each working day." },
  { value: "UpdateCompliance", label: "Daily updates on time", hint: "Working days that were submitted." },
  { value: "Rating", label: "Lead's rating (1–5)", hint: "The team lead (or Admin, for team leads) rates it each month." },
];

const APPLIES_TO: { value: KpiAppliesTo; label: string }[] = [
  { value: "Everyone", label: "Employees and team leads" },
  { value: "TeamMember", label: "Employees only" },
  { value: "TeamLead", label: "Team leads only" },
];

function measureLabel(measure: KpiMeasure) {
  return KPI_MEASURES.find((item) => item.value === measure)?.label ?? measure;
}

function formatValue(value: number | null, unit: KpiScoreItem["unit"]) {
  if (value === null) return "—";
  return unit === "Rating" ? `${value} / 5` : `${value}%`;
}

function formatTarget(target: number, unit: KpiScoreItem["unit"]) {
  return unit === "Rating" ? `${target} / 5` : `${target}%`;
}

function bandTone(score: number | null) {
  if (score === null) return "bg-slate-100 text-slate-600 ring-slate-200";
  if (score >= 90) return "bg-emerald-50 text-emerald-700 ring-emerald-200";
  if (score >= 75) return "bg-sky-50 text-sky-700 ring-sky-200";
  if (score >= 60) return "bg-amber-50 text-amber-800 ring-amber-200";
  return "bg-rose-50 text-rose-700 ring-rose-200";
}

function barTone(achievement: number | null) {
  if (achievement === null) return "bg-slate-200";
  if (achievement >= 90) return "bg-emerald-500";
  if (achievement >= 75) return "bg-sky-500";
  if (achievement >= 60) return "bg-amber-500";
  return "bg-rose-500";
}

function BandBadge({ score, band }: { score: number | null; band: string | null }) {
  return <span className={`inline-flex rounded-full px-2 py-0.5 text-xs font-semibold whitespace-nowrap ring-1 ring-inset ${bandTone(score)}`}>{band ?? "No data yet"}</span>;
}

function MonthInput({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  return <input aria-label="Month" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" type="month" value={value} onChange={(event) => onChange(event.target.value)} />;
}

const scoreHelp = "Each KPI scores how much of its target was reached (0–100%, going past the target does not add extra). The overall score is the weighted average. KPIs with nothing to measure yet are left out.";

// ---------- Scorecard ----------

function RatingEditor({ card, item, onSaved }: { card: KpiScorecard; item: KpiScoreItem; onSaved: (card: KpiScorecard) => void }) {
  const toast = useToast();
  const [score, setScore] = useState(item.actual === null ? "" : String(item.actual));
  const [comment, setComment] = useState(item.comment ?? "");
  const [busy, setBusy] = useState(false);
  const changed = score !== (item.actual === null ? "" : String(item.actual)) || comment !== (item.comment ?? "");

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!score) return;
    setBusy(true);
    try {
      const updated = await api<KpiScorecard>("/api/kpis/ratings", {
        method: "PUT",
        body: JSON.stringify({ userId: card.userId, kpiId: item.kpiId, year: card.year, month: card.month, score: Number(score), comment }),
      });
      onSaved(updated);
      toast(`Rated ${item.name}`);
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="mt-2 flex flex-wrap items-center gap-2" onSubmit={save}>
      <select aria-label={`Rating for ${item.name}`} className="rounded-lg border border-line bg-white px-2 py-1.5 text-sm" value={score} onChange={(event) => setScore(event.target.value)}>
        <option value="">Rate…</option>
        {["1", "1.5", "2", "2.5", "3", "3.5", "4", "4.5", "5"].map((value) => <option key={value} value={value}>{value}</option>)}
      </select>
      <input aria-label={`Comment for ${item.name}`} className="min-w-0 flex-1 rounded-lg border border-line bg-white px-2 py-1.5 text-sm" placeholder="Comment (optional)" maxLength={1000} value={comment} onChange={(event) => setComment(event.target.value)} />
      <Button type="submit" className="px-3 py-1.5" disabled={busy || !score || !changed}>{busy ? "Saving…" : "Save"}</Button>
    </form>
  );
}

export function ScorecardView({ card, onChange }: { card: KpiScorecard; onChange?: (card: KpiScorecard) => void }) {
  if (card.items.length === 0)
    return <Empty title="No KPIs yet" body="No KPIs apply to this person yet. The Admin sets organization-wide KPIs and team leads set their department's under KPIs → Setup." />;

  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <Stat label="Overall score" value={card.score === null ? "—" : `${card.score}`} hint="Out of 100" icon={Target} />
        <div className="rounded-2xl border border-line bg-card px-4 py-4 shadow-[var(--shadow-card)]">
          <div className="text-xs font-medium text-muted">Rating band</div>
          <div className="mt-2"><BandBadge score={card.score} band={card.band} /></div>
          <div className="mt-2 text-xs text-muted">90+ Outstanding · 75+ Meets · 60+ Needs improvement</div>
        </div>
        <Stat label="Lead ratings" value={card.ratingsDue === 0 ? "None" : `${card.ratingsGiven} of ${card.ratingsDue}`} hint={card.ratingsDue > card.ratingsGiven ? "Some ratings are still to come" : "All rated"} tone="violet" />
      </div>
      <Panel title="KPIs" action={card.weightTotal !== 100 ? <span className="text-xs text-amber-700">Weights add up to {card.weightTotal}, scaled to 100</span> : undefined}>
        <p className="mb-3 text-sm text-muted">{scoreHelp}</p>
        <ul className="divide-y divide-line">
          {card.items.map((item) => (
            <li key={item.kpiId} className="py-3">
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <div className="min-w-0">
                  <div className="font-semibold">{item.name} <span className="text-xs font-normal text-muted">· weight {item.weight}{item.organizationWide ? " · all departments" : ""}</span></div>
                  {item.description ? <div className="text-xs text-muted">{item.description}</div> : null}
                </div>
                <div className="text-right text-sm tabular-nums">
                  <span className="font-semibold">{formatValue(item.actual, item.unit)}</span>
                  <span className="text-muted"> / target {formatTarget(item.target, item.unit)}</span>
                </div>
              </div>
              <div className="mt-2 flex items-center gap-3">
                <div className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100" role="meter" aria-label={`${item.name} achievement`} aria-valuemin={0} aria-valuemax={100} aria-valuenow={item.achievement ?? 0}>
                  <div className={`h-full rounded-full ${barTone(item.achievement)}`} style={{ width: `${item.achievement ?? 0}%` }} />
                </div>
                <span className="w-14 text-right text-xs font-semibold tabular-nums">{item.achievement === null ? "—" : `${item.achievement}%`}</span>
              </div>
              <div className="mt-1 text-xs text-muted">
                {item.basis ?? null}
                {item.ratedByName ? <>Rated by {item.ratedByName}{item.comment ? <>: “{item.comment}”</> : null}</> : null}
              </div>
              {item.measure === "Rating" && card.canRate && onChange ? <RatingEditor key={`${card.userId}-${card.year}-${card.month}-${item.kpiId}`} card={card} item={item} onSaved={onChange} /> : null}
            </li>
          ))}
        </ul>
      </Panel>
    </div>
  );
}

function useScorecard(path: (year: number, month: number) => string, month: string) {
  const [card, setCard] = useState<KpiScorecard | null>(null);
  const [error, setError] = useState("");
  useEffect(() => {
    const { year, month: monthNumber } = parseMonth(month);
    setCard(null);
    setError("");
    api<KpiScorecard>(path(year, monthNumber)).then(setCard).catch((err) => setError(errorText(err)));
  }, [path, month]);
  return { card, setCard, error };
}

export function MyScorecardPage() {
  const [month, setMonth] = useState(currentMonthValue());
  const path = useCallback((year: number, monthNumber: number) => `/api/kpis/scorecards/me?year=${year}&month=${monthNumber}`, []);
  const { card, error } = useScorecard(path, month);
  const { year, month: monthNumber } = parseMonth(month);
  return (
    <div className="space-y-4">
      <PageHeader title="My KPIs" subtitle={`${monthLabel(year, monthNumber)} · your scorecard from your monthly plan, daily updates and your lead's ratings`} actions={<MonthInput value={month} onChange={setMonth} />} />
      {error ? <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div> : card ? <ScorecardView card={card} /> : <Loading />}
    </div>
  );
}

export function PersonScorecardPage() {
  const { userId = "" } = useParams();
  const [month, setMonth] = useState(() => new URLSearchParams(window.location.search).get("month") ?? currentMonthValue());
  const path = useCallback((year: number, monthNumber: number) => `/api/kpis/scorecards/${userId}?year=${year}&month=${monthNumber}`, [userId]);
  const { card, setCard, error } = useScorecard(path, month);
  return (
    <div className="space-y-4">
      <PageHeader
        title={card ? card.name : "Scorecard"}
        subtitle={card ? `${card.jobTitle ?? (card.role === "TeamLead" ? "Team lead" : "Employee")}${card.departmentName ? ` · ${card.departmentName}` : ""} · ${monthLabel(card.year, card.month)}` : undefined}
        actions={<><MonthInput value={month} onChange={setMonth} /><Link className="rounded-xl border border-line bg-white px-3 py-2 text-sm font-semibold" to={`/kpis/team?month=${month}`}>Back to team</Link></>}
      />
      {error ? <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div> : card ? <ScorecardView card={card} onChange={setCard} /> : <Loading />}
    </div>
  );
}

// ---------- Team ----------

export function TeamScorecardsPage() {
  const { user } = useAuth();
  const organization = canViewOrganization(user?.role) || Boolean(user?.organizationReports);
  const [month, setMonth] = useState(() => new URLSearchParams(window.location.search).get("month") ?? currentMonthValue());
  const [departmentId, setDepartmentId] = useState("");
  const [departments, setDepartments] = useState<{ id: string; name: string }[]>([]);
  const [team, setTeam] = useState<KpiTeam | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const { year, month: monthNumber } = parseMonth(month);
    setTeam(null);
    setError("");
    api<KpiTeam>(`/api/kpis/scorecards?year=${year}&month=${monthNumber}${departmentId ? `&departmentId=${departmentId}` : ""}`)
      .then(setTeam)
      .catch((err) => setError(errorText(err)));
  }, [month, departmentId]);

  useEffect(() => {
    if (organization) api<{ id: string; name: string; isActive: boolean }[]>("/api/departments").then((rows) => setDepartments(rows.filter((row) => row.isActive))).catch(() => undefined);
  }, [organization]);

  const { year, month: monthNumber } = parseMonth(month);
  const pending = team?.rows.reduce((sum, row) => sum + (row.canRate ? row.ratingsDue - row.ratingsGiven : 0), 0) ?? 0;
  const scored = team?.rows.filter((row) => row.score !== null).length ?? 0;

  return (
    <div className="space-y-4">
      <PageHeader title="Team KPIs" subtitle={`${monthLabel(year, monthNumber)} · monthly scorecards. Open a person to see each KPI${user?.role === "CEO" ? "" : " and give ratings"}.`} actions={
        <>
          <MonthInput value={month} onChange={setMonth} />
          {organization ? <select aria-label="Department" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" value={departmentId} onChange={(event) => setDepartmentId(event.target.value)}><option value="">All departments</option>{departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}</select> : null}
        </>
      } />
      {error ? <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div> : !team ? <Loading /> : team.rows.length === 0 ? (
        <Empty title="Nobody to show" body="There are no active employees or team leads here." />
      ) : (
        <>
          <div className="grid gap-3 sm:grid-cols-3">
            <Stat label="Average score" value={team.averageScore === null ? "—" : String(team.averageScore)} hint={`${scored} of ${team.rows.length} people have a score`} icon={Target} />
            <Stat label="Meets or better" value={String(team.rows.filter((row) => (row.score ?? 0) >= 75).length)} hint="Score of 75 or more" tone="emerald" />
            <Stat label="Ratings to give" value={String(pending)} hint={pending === 0 ? "Nothing waiting on you" : "Open a person to rate them"} tone={pending ? "amber" : "sky"} />
          </div>
          <div className="overflow-x-auto rounded-2xl border border-line bg-card">
            <table className="w-full min-w-[720px] text-left text-sm">
              <thead className="bg-slate-50 text-xs tracking-wide text-muted uppercase">
                <tr>{["Person", "Department", "Score", "Band", "Ratings", ""].map((heading) => <th key={heading} className="px-3 py-2">{heading}</th>)}</tr>
              </thead>
              <tbody>
                {team.rows.map((row) => (
                  <tr key={row.userId} className="border-t border-line">
                    <td className="px-3 py-2 font-semibold">{row.name}<div className="text-xs font-normal text-muted">{row.jobTitle ?? (row.role === "TeamLead" ? "Team lead" : "Employee")}</div></td>
                    <td className="px-3">{row.departmentName ?? "—"}</td>
                    <td className="px-3 font-display text-lg font-bold tabular-nums">{row.score ?? "—"}</td>
                    <td className="px-3"><BandBadge score={row.score} band={row.band} /></td>
                    <td className="px-3 tabular-nums">{row.ratingsDue === 0 ? "—" : `${row.ratingsGiven} of ${row.ratingsDue}`}{row.canRate && row.ratingsGiven < row.ratingsDue ? <span className="ml-1 text-xs text-amber-700">· to rate</span> : null}</td>
                    <td className="px-3 text-right"><Link className="font-semibold text-brass hover:underline" to={`/kpis/team/${row.userId}?month=${month}`}>{row.canRate && row.ratingsGiven < row.ratingsDue ? "Rate" : "Open"}</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}

// ---------- Setup ----------

type Draft = { id?: string; departmentId: string; name: string; description: string; measure: KpiMeasure; appliesTo: KpiAppliesTo; target: string; weight: string };

const ORGANIZATION = "organization";

export function KpiSetupPage() {
  const toast = useToast();
  const [setup, setSetup] = useState<KpiSetup | null>(null);
  const [error, setError] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [formError, setFormError] = useState("");
  const [busy, setBusy] = useState(false);
  const [removing, setRemoving] = useState<KpiDefinition | null>(null);

  const load = useCallback(() => api<KpiSetup>("/api/kpis").then(setSetup).catch((err) => setError(errorText(err))), []);
  useEffect(() => { load(); }, [load]);

  const groups = useMemo(() => {
    const map = new Map<string, { name: string; kpis: KpiDefinition[] }>();
    for (const kpi of setup?.kpis ?? []) {
      const key = kpi.departmentId ?? ORGANIZATION;
      if (!map.has(key)) map.set(key, { name: kpi.departmentName, kpis: [] });
      map.get(key)!.kpis.push(kpi);
    }
    return [...map.entries()];
  }, [setup]);

  if (error) return <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div>;
  if (!setup) return <Loading />;
  const canAdd = setup.canManageOrganization || setup.departments.length > 0;
  const defaultDepartment = setup.canManageOrganization ? ORGANIZATION : setup.departments[0]?.id ?? "";

  function openNew() {
    setFormError("");
    setDraft({ departmentId: defaultDepartment, name: "", description: "", measure: "PlanCompletion", appliesTo: "Everyone", target: "85", weight: "20" });
  }

  function openEdit(kpi: KpiDefinition) {
    setFormError("");
    setDraft({ id: kpi.id, departmentId: kpi.departmentId ?? ORGANIZATION, name: kpi.name, description: kpi.description ?? "", measure: kpi.measure, appliesTo: kpi.appliesTo, target: String(kpi.target), weight: String(kpi.weight) });
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!draft) return;
    setBusy(true);
    setFormError("");
    const body = JSON.stringify({
      departmentId: draft.departmentId === ORGANIZATION ? null : draft.departmentId,
      name: draft.name,
      description: draft.description,
      measure: draft.measure,
      appliesTo: draft.appliesTo,
      target: Number(draft.target),
      weight: Number(draft.weight),
    });
    try {
      await api(draft.id ? `/api/kpis/${draft.id}` : "/api/kpis", { method: draft.id ? "PUT" : "POST", body });
      toast(draft.id ? "KPI updated" : "KPI added");
      setDraft(null);
      await load();
    } catch (err) {
      setFormError(errorText(err));
    } finally {
      setBusy(false);
    }
  }

  async function remove() {
    if (!removing) return;
    setBusy(true);
    try {
      await api(`/api/kpis/${removing.id}`, { method: "DELETE" });
      toast("KPI removed");
      setRemoving(null);
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  async function starter() {
    setBusy(true);
    try {
      await api("/api/kpis/starter-set", { method: "POST" });
      toast("Starter KPIs added. Change them to suit your teams.");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  const rating = draft?.measure === "Rating";
  const hasOrganizationKpis = setup.kpis.some((kpi) => kpi.departmentId === null);

  return (
    <div className="space-y-4">
      <PageHeader title="KPI setup" subtitle="What each person is measured on, the target, and how much it counts. Organization-wide KPIs apply to every department; a department can add its own on top." actions={
        <>
          {setup.canManageOrganization && !hasOrganizationKpis ? <Button variant="ghost" disabled={busy} onClick={starter}>Add starter set</Button> : null}
          {canAdd ? <Button onClick={openNew}><Plus size={16} /> Add KPI</Button> : null}
        </>
      } />
      {groups.length === 0 ? (
        <Empty title="No KPIs yet" body={setup.canManageOrganization ? "Add the starter set (plan completion, on-time delivery, daily updates, quality and teamwork ratings) and adjust it, or add your own KPIs." : "Add KPIs for your department, or ask the Admin to set organization-wide ones."} />
      ) : groups.map(([key, group]) => {
        const total = group.kpis.reduce((sum, kpi) => sum + kpi.weight, 0);
        return (
          <Panel key={key} title={group.name} action={<span className="text-xs text-muted">Total weight {total}</span>}>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[720px] text-left text-sm">
                <thead className="text-xs tracking-wide text-muted uppercase"><tr>{["KPI", "Measures", "Applies to", "Target", "Weight", ""].map((heading) => <th key={heading} className="py-2 pr-3">{heading}</th>)}</tr></thead>
                <tbody>
                  {group.kpis.map((kpi) => (
                    <tr key={kpi.id} className="border-t border-line align-top">
                      <td className="py-2 pr-3"><div className="font-semibold">{kpi.name}</div>{kpi.description ? <div className="text-xs text-muted">{kpi.description}</div> : null}</td>
                      <td className="py-2 pr-3">{measureLabel(kpi.measure)}</td>
                      <td className="py-2 pr-3">{APPLIES_TO.find((item) => item.value === kpi.appliesTo)?.label}</td>
                      <td className="py-2 pr-3 tabular-nums">{formatTarget(kpi.target, kpi.unit)}</td>
                      <td className="py-2 pr-3 tabular-nums">{kpi.weight}</td>
                      <td className="py-2 text-right whitespace-nowrap">
                        {kpi.canEdit ? <>
                          <button className="rounded-lg p-1.5 text-muted hover:bg-slate-100 hover:text-ink" aria-label={`Edit ${kpi.name}`} onClick={() => openEdit(kpi)}><Pencil size={16} /></button>
                          <button className="rounded-lg p-1.5 text-muted hover:bg-rose-50 hover:text-rose-600" aria-label={`Remove ${kpi.name}`} onClick={() => setRemoving(kpi)}><Trash2 size={16} /></button>
                        </> : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </Panel>
        );
      })}
      <p className="text-xs text-muted">Weights don't have to add up to 100; each person's score is scaled by the weights of the KPIs that apply to them. Removing a KPI keeps the ratings already given.</p>

      <Modal open={draft !== null} title={draft?.id ? "Edit KPI" : "Add KPI"} onClose={() => setDraft(null)}>
        {draft ? (
          <form className="space-y-3" onSubmit={save}>
            {formError ? <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-800">{formError}</div> : null}
            <Field label="Name" required><input className={inputClass} value={draft.name} maxLength={120} onChange={(event) => setDraft({ ...draft, name: event.target.value })} placeholder="e.g. Design quality" /></Field>
            <Field label="Description" hint="What good looks like, so everyone reads it the same way."><textarea className={inputClass} rows={2} maxLength={500} value={draft.description} onChange={(event) => setDraft({ ...draft, description: event.target.value })} /></Field>
            {!draft.id ? (
              <Field label="Department" required>
                <select className={inputClass} value={draft.departmentId} onChange={(event) => setDraft({ ...draft, departmentId: event.target.value })}>
                  {setup.canManageOrganization ? <option value={ORGANIZATION}>All departments</option> : null}
                  {setup.departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
                </select>
              </Field>
            ) : null}
            <Field label="Measures" required hint={KPI_MEASURES.find((item) => item.value === draft.measure)?.hint}>
              <select className={inputClass} value={draft.measure} onChange={(event) => {
                const measure = event.target.value as KpiMeasure;
                const toRating = measure === "Rating";
                setDraft({ ...draft, measure, target: toRating !== (draft.measure === "Rating") ? (toRating ? "4" : "85") : draft.target });
              }}>
                {KPI_MEASURES.map((item) => <option key={item.value} value={item.value}>{item.label}</option>)}
              </select>
            </Field>
            <Field label="Applies to" required>
              <select className={inputClass} value={draft.appliesTo} onChange={(event) => setDraft({ ...draft, appliesTo: event.target.value as KpiAppliesTo })}>
                {APPLIES_TO.map((item) => <option key={item.value} value={item.value}>{item.label}</option>)}
              </select>
            </Field>
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label={rating ? "Target rating (1–5)" : "Target (%)"} required><input className={inputClass} type="number" min={1} max={rating ? 5 : 100} step={rating ? 0.5 : 1} value={draft.target} onChange={(event) => setDraft({ ...draft, target: event.target.value })} /></Field>
              <Field label="Weight (1–100)" required hint="How much it counts in the overall score."><input className={inputClass} type="number" min={1} max={100} step={1} value={draft.weight} onChange={(event) => setDraft({ ...draft, weight: event.target.value })} /></Field>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="ghost" onClick={() => setDraft(null)}>Cancel</Button>
              <Button type="submit" disabled={busy || !draft.name.trim()}>{busy ? "Saving…" : draft.id ? "Save" : "Add KPI"}</Button>
            </div>
          </form>
        ) : null}
      </Modal>
      <ConfirmDialog open={removing !== null} title="Remove KPI" body={`Remove "${removing?.name}"? It stops counting in scorecards. Ratings already given are kept.`} confirmLabel="Remove" busy={busy} onConfirm={remove} onClose={() => setRemoving(null)} />
    </div>
  );
}
