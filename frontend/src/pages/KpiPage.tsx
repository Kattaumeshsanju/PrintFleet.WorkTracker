import { Fragment, useCallback, useEffect, useMemo, useState } from "react";
import type { FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import { Download, Pencil, Plus, Star, Target, Trash2 } from "lucide-react";
import { useAuth } from "../auth/AuthContext";
import { Button, ConfirmDialog, Empty, Field, inputClass, Loading, Modal, PageHeader, Panel, Stat, useToast } from "../components/ui";
import { api, downloadFile, errorText } from "../services/api";
import type { KpiAppliesTo, KpiDefinition, KpiDepartmentScore, KpiMeasure, KpiOrganization, KpiScorecard, KpiScoreItem, KpiSetup, KpiTeam, KpiUnit } from "../types";
import { canViewOrganization, currentMonthValue, monthLabel, parseMonth } from "../utils/format";

// goals: reads the month's goals, so it can count one work category. category: must count one work category.
const KPI_MEASURES: { value: KpiMeasure; label: string; hint: string; goals?: boolean; category?: boolean; unit: KpiUnit; defaultTarget: string }[] = [
  { value: "PlanCompletion", label: "Plan completion (by hours)", hint: "How much of the month's plan was completed, weighted by estimated hours.", goals: true, unit: "Percent", defaultTarget: "85" },
  { value: "TaskCompletion", label: "Planned tasks progress (average %)", hint: "Average progress % of the month's planned goals, each goal counted once: a completed goal counts 100%, one at 60% counts 60%.", goals: true, unit: "Percent", defaultTarget: "95" },
  { value: "ScheduleAdherence", label: "On-time completion (days)", hint: "A = planned days, B = days taken, C = B − A. Score = (A − C) ÷ A. Finished and overdue goals count.", goals: true, unit: "Percent", defaultTarget: "95" },
  { value: "OnTimeDelivery", label: "On-time delivery (goals)", hint: "Goals due so far that were completed on or before their planned end date.", goals: true, unit: "Percent", defaultTarget: "80" },
  { value: "ClosureRatio", label: "Closure ratio (closed ÷ received)", hint: "Goals of the chosen work category (e.g. HMICN/HMICR) closed ÷ received in the month.", goals: true, category: true, unit: "Percent", defaultTarget: "95" },
  { value: "ClosureDays", label: "Closure time (days, lower is better)", hint: "Average days from received (planned start) to closed, for the chosen work category. Within the target scores 100%; twice the target scores 50%.", goals: true, category: true, unit: "Days", defaultTarget: "2" },
  { value: "HoursAttainment", label: "Hours against plan", hint: "Logged hours against the planned hours of the month's goals.", unit: "Percent", defaultTarget: "90" },
  { value: "Utilization", label: "Man-days deployed (utilisation)", hint: "Man-days deployed (hours logged ÷ 8) ÷ man-days available (working days, leave excluded).", unit: "Percent", defaultTarget: "90" },
  { value: "UpdateCompliance", label: "Daily updates on time", hint: "Working days that were submitted.", unit: "Percent", defaultTarget: "95" },
  { value: "Rating", label: "Lead's rating (1–5)", hint: "The team lead (or Admin, for team leads) rates it each month.", unit: "Rating", defaultTarget: "4" },
];

const APPLIES_TO: { value: KpiAppliesTo; label: string }[] = [
  { value: "Everyone", label: "Employees and team leads" },
  { value: "TeamMember", label: "Employees only" },
  { value: "TeamLead", label: "Team leads only" },
];

function measureLabel(measure: KpiMeasure) {
  return KPI_MEASURES.find((item) => item.value === measure)?.label ?? measure;
}

function measureInfo(measure: KpiMeasure) {
  return KPI_MEASURES.find((item) => item.value === measure) ?? KPI_MEASURES[0];
}

function days(value: number) {
  return `${value} ${value === 1 ? "day" : "days"}`;
}

function formatValue(value: number | null, unit: KpiUnit) {
  if (value === null) return "—";
  if (unit === "Rating") return `${value} / 5`;
  return unit === "Days" ? days(value) : `${value}%`;
}

function formatTarget(target: number, unit: KpiUnit) {
  if (unit === "Rating") return `${target} / 5`;
  return unit === "Days" ? `≤ ${days(target)}` : `${target}%`;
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

const RATING_HELP = "Rating 1–5: 90%+ = 5, 75%+ = 4, 60%+ = 3, 40%+ = 2, below 40% = 1.";

function StarRating({ value, size = 14 }: { value: number | null; size?: number }) {
  if (value === null) return <span className="text-muted">—</span>;
  return (
    <span className="inline-flex items-center gap-1 whitespace-nowrap" title={RATING_HELP} aria-label={`Rating ${value} of 5`}>
      <span className="inline-flex" aria-hidden="true">
        {[1, 2, 3, 4, 5].map((n) => <Star key={n} size={size} className={n <= value ? "fill-amber-400 text-amber-400" : "text-slate-300"} />)}
      </span>
      <span className="text-xs font-semibold tabular-nums">{value}/5</span>
    </span>
  );
}

function PdfButton({ path, filename, label = "PDF", disabled }: { path: string; filename: string; label?: string; disabled?: boolean }) {
  const toast = useToast();
  const [busy, setBusy] = useState(false);
  async function download() {
    setBusy(true);
    try {
      await downloadFile(path, filename);
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }
  return <Button variant="ghost" disabled={busy || disabled} onClick={download}><Download size={16} /> {busy ? "Preparing…" : label}</Button>;
}

function fileSlug(value: string) {
  return value.trim().toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
}

function BandBadge({ score, band }: { score: number | null; band: string | null }) {
  return <span className={`inline-flex rounded-full px-2 py-0.5 text-xs font-semibold whitespace-nowrap ring-1 ring-inset ${bandTone(score)}`}>{band ?? "No data yet"}</span>;
}

function MonthInput({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  return <input aria-label="Month" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" type="month" value={value} onChange={(event) => onChange(event.target.value)} />;
}

const scoreHelp = "Each KPI scores how much of its target was reached (0–100%, going past the target does not add extra; for closure time, lower is better). The overall score is the weighted average. KPIs with nothing to measure yet are left out. " + RATING_HELP;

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
    return <Empty title="No KPIs yet" body={`No KPIs apply to this ${card.role === "Team" ? "team" : "person"} yet. The Admin sets organization-wide KPIs and team leads set their department's under KPIs → Setup.`} />;

  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Stat label="Overall score" value={card.score === null ? "—" : `${card.score}`} hint="Out of 100" icon={Target} />
        <div className="rounded-2xl border border-line bg-card px-4 py-4 shadow-[var(--shadow-card)]">
          <div className="text-xs font-medium text-muted">Rating</div>
          <div className="mt-2"><StarRating value={card.starRating} size={18} /></div>
          <div className="mt-2 text-xs text-muted">90+ = 5 · 75+ = 4 · 60+ = 3 · 40+ = 2</div>
        </div>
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
                  <div className="font-semibold">{item.name} <span className="text-xs font-normal text-muted">· weight {item.weight}{item.organizationWide ? " · all departments" : ""}{item.workCategoryName ? ` · counts ${item.workCategoryName}` : ""}</span></div>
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
                <span className="w-24 text-right"><StarRating value={item.starRating} size={12} /></span>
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
      <PageHeader title="My KPIs" subtitle={`${monthLabel(year, monthNumber)} · your scorecard from your monthly plan, daily updates and your lead's ratings`} actions={<><MonthInput value={month} onChange={setMonth} /><PdfButton path={`/api/kpis/scorecards/me/pdf?year=${year}&month=${monthNumber}`} filename={`kpi-scorecard-${year}-${String(monthNumber).padStart(2, "0")}.pdf`} disabled={!card} /></>} />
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
        actions={<><MonthInput value={month} onChange={setMonth} />{card ? <PdfButton path={`/api/kpis/scorecards/${userId}/pdf?year=${card.year}&month=${card.month}`} filename={`kpi-scorecard-${fileSlug(card.name)}-${card.year}-${String(card.month).padStart(2, "0")}.pdf`} /> : null}<Link className="rounded-xl border border-line bg-white px-3 py-2 text-sm font-semibold" to={`/kpis/team?month=${month}`}>Back to team</Link></>}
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
  const [departmentId, setDepartmentId] = useState(() => new URLSearchParams(window.location.search).get("departmentId") ?? "");
  const [view, setView] = useState<"people" | "combined">(() => new URLSearchParams(window.location.search).get("view") === "combined" ? "combined" : "people");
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
          <PdfButton label="Whole-team report PDF" path={`/api/kpis/scorecards/combined/pdf?year=${year}&month=${monthNumber}${departmentId ? `&departmentId=${departmentId}` : ""}`} filename={`kpi-whole-team-${fileSlug(team?.combined?.departmentName ?? "team")}-${year}-${String(monthNumber).padStart(2, "0")}.pdf`} disabled={!team?.combined} />
          <PdfButton label="PDF (all scorecards)" path={`/api/kpis/scorecards/pdf?year=${year}&month=${monthNumber}${departmentId ? `&departmentId=${departmentId}` : ""}`} filename={`kpi-scorecards-${year}-${String(monthNumber).padStart(2, "0")}.pdf`} disabled={!team || team.rows.length === 0} />
          {organization ? <select aria-label="Department" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" value={departmentId} onChange={(event) => setDepartmentId(event.target.value)}><option value="">All departments</option>{departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}</select> : null}
        </>
      } />
      {team && (team.rows.length > 0 || team.combined) ? (
        <div className="flex flex-wrap items-center gap-2">
          <div className="inline-flex rounded-xl border border-line bg-white p-1 text-sm" role="tablist" aria-label="Team KPI view">
            {([["people", "People"], ["combined", "Whole team combined"]] as const).map(([key, text]) => (
              <button key={key} type="button" role="tab" aria-selected={view === key} className={`rounded-lg px-3 py-1.5 font-semibold ${view === key ? "bg-ink text-white" : "text-muted hover:text-ink"}`} onClick={() => setView(key)}>{text}</button>
            ))}
          </div>
          {view === "combined" && team.combined ? <span className="text-xs text-muted">{team.combined.name} · {team.combined.jobTitle}</span> : null}
        </div>
      ) : null}
      {error ? <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div> : !team ? <Loading /> : view === "combined" ? (
        team.combined ? (
          <div className="space-y-3">
            <p className="text-sm text-muted">Each KPI below is worked out once for the whole team, from everyone's data added together: all their goals, hours logged and working days (so man-days are person-days across the team). Rated KPIs use the average of the ratings given. This is different from the team's average score, which averages each person's overall score.</p>
            <ScorecardView card={team.combined} />
          </div>
        ) : (
          <Empty title="Choose a department" body="The whole-team view combines one department's data. Choose a department above to see it." />
        )
      ) : team.rows.length === 0 ? (
        <Empty title="Nobody to show" body="There are no active employees or team leads here." />
      ) : (
        <>
          <div className="grid gap-3 sm:grid-cols-3">
            <Stat label="Average score" value={team.averageScore === null ? "—" : String(team.averageScore)} hint={`${scored} of ${team.rows.length} people have a score${team.averageStarRating ? ` · rating ${team.averageStarRating}/5` : ""}`} icon={Target} />
            <Stat label="Meets or better" value={String(team.rows.filter((row) => (row.score ?? 0) >= 75).length)} hint="Score of 75 or more" tone="emerald" />
            <Stat label="Ratings to give" value={String(pending)} hint={pending === 0 ? "Nothing waiting on you" : "Open a person to rate them"} tone={pending ? "amber" : "sky"} />
          </div>
          <div className="overflow-x-auto rounded-2xl border border-line bg-card">
            <table className="w-full min-w-[720px] text-left text-sm">
              <thead className="bg-slate-50 text-xs tracking-wide text-muted uppercase">
                <tr>{["Person", "Department", "Score", "Rating", "Band", "Lead ratings", ""].map((heading) => <th key={heading} className="px-3 py-2">{heading}</th>)}</tr>
              </thead>
              <tbody>
                {team.rows.map((row) => (
                  <tr key={row.userId} className="border-t border-line">
                    <td className="px-3 py-2 font-semibold">{row.name}<div className="text-xs font-normal text-muted">{row.jobTitle ?? (row.role === "TeamLead" ? "Team lead" : "Employee")}</div></td>
                    <td className="px-3">{row.departmentName ?? "—"}</td>
                    <td className="px-3 font-display text-lg font-bold tabular-nums">{row.score ?? "—"}</td>
                    <td className="px-3"><StarRating value={row.starRating} /></td>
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

// ---------- Team-wise scoring (Admin and the organization) ----------

export function TeamsKpiPage() {
  const [month, setMonth] = useState(() => new URLSearchParams(window.location.search).get("month") ?? currentMonthValue());
  const [report, setReport] = useState<KpiOrganization | null>(null);
  const [error, setError] = useState("");
  const [open, setOpen] = useState<string | null>(null);

  useEffect(() => {
    const { year, month: monthNumber } = parseMonth(month);
    setReport(null);
    setError("");
    api<KpiOrganization>(`/api/kpis/departments?year=${year}&month=${monthNumber}`)
      .then(setReport)
      .catch((err) => setError(errorText(err)));
  }, [month]);

  const { year, month: monthNumber } = parseMonth(month);
  const ranked = report?.departments.filter((team) => team.averageScore !== null) ?? [];
  const best = ranked[0];
  const attention = report?.departments.reduce((sum, team) => sum + team.needAttention, 0) ?? 0;

  return (
    <div className="space-y-4">
      <PageHeader title="Team-wise scoring" subtitle={`${monthLabel(year, monthNumber)} · every team's KPI score side by side. Open a team to see its KPIs and people.`} actions={
        <>
          <MonthInput value={month} onChange={setMonth} />
          <PdfButton label="Team report PDF" path={`/api/kpis/departments/pdf?year=${year}&month=${monthNumber}`} filename={`kpi-team-report-${year}-${String(monthNumber).padStart(2, "0")}.pdf`} disabled={!report || report.departments.length === 0} />
        </>
      } />
      {error ? <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div> : !report ? <Loading /> : report.departments.length === 0 ? (
        <Empty title="Nobody to show" body="There are no active employees or team leads." />
      ) : (
        <>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Stat label="Organisation score" value={report.averageScore === null ? "—" : String(report.averageScore)} hint={`${report.band ?? "No data yet"}${report.averageStarRating ? ` · rating ${report.averageStarRating}/5` : ""}`} icon={Target} />
            <Stat label="Teams scored" value={`${ranked.length} of ${report.departments.length}`} hint={`${report.scored} of ${report.people} people have a score`} tone="sky" />
            <Stat label="Top team" value={best ? String(best.averageScore) : "—"} hint={best ? best.departmentName : "No scores yet"} tone="emerald" />
            <Stat label="People under 60" value={String(attention)} hint={attention ? "Across all teams" : "Nobody below 60"} tone={attention ? "amber" : "sky"} />
          </div>

          {ranked.length > 0 ? (
            <Panel title="Average score by team">
              <div className="space-y-2">
                {ranked.map((team) => (
                  <div key={team.departmentId} className="flex items-center gap-3 text-sm">
                    <span className="w-44 shrink-0 truncate font-semibold" title={team.departmentName}>{team.departmentName}</span>
                    <div className="h-3 flex-1 overflow-hidden rounded-full bg-slate-100"><div className={`h-full rounded-full ${barTone(team.averageScore)}`} style={{ width: `${Math.min(100, Math.max(0, team.averageScore ?? 0))}%` }} /></div>
                    <span className="w-10 text-right font-semibold tabular-nums">{team.averageScore}</span>
                  </div>
                ))}
              </div>
            </Panel>
          ) : null}

          <div className="overflow-x-auto rounded-2xl border border-line bg-card">
            <table className="w-full min-w-[880px] text-left text-sm">
              <thead className="bg-slate-50 text-xs tracking-wide text-muted uppercase">
                <tr>{["#", "Team", "People scored", "Score", "Rating", "Band", "Range", "75+", "Under 60", "Lead ratings", ""].map((heading, index) => <th key={`${heading}${index}`} className="px-3 py-2">{heading}</th>)}</tr>
              </thead>
              <tbody>
                {report.departments.map((team) => (
                  <Fragment key={team.departmentId}>
                    <tr className="border-t border-line">
                      <td className="px-3 py-2 tabular-nums text-muted">{team.rank ?? "—"}</td>
                      <td className="px-3 py-2 font-semibold">{team.departmentName}<div className="text-xs font-normal text-muted">{team.teamLeads.length ? `Lead: ${team.teamLeads.join(", ")}` : "No team lead"}</div></td>
                      <td className="px-3 tabular-nums">{team.scored} of {team.people}</td>
                      <td className="px-3 font-display text-lg font-bold tabular-nums">{team.averageScore ?? "—"}</td>
                      <td className="px-3"><StarRating value={team.starRating} /></td>
                      <td className="px-3"><BandBadge score={team.averageScore} band={team.band} /></td>
                      <td className="px-3 tabular-nums">{team.lowestScore === null ? "—" : `${team.lowestScore}–${team.highestScore}`}</td>
                      <td className="px-3 tabular-nums">{team.meetsOrBetter}</td>
                      <td className={`px-3 tabular-nums ${team.needAttention ? "font-semibold text-rose-700" : ""}`}>{team.needAttention}</td>
                      <td className="px-3 tabular-nums">{team.ratingsDue === 0 ? "—" : `${team.ratingsGiven} of ${team.ratingsDue}`}</td>
                      <td className="px-3 text-right whitespace-nowrap"><button type="button" className="font-semibold text-brass hover:underline" onClick={() => setOpen(open === team.departmentId ? null : team.departmentId)}>{open === team.departmentId ? "Hide" : "Details"}</button></td>
                    </tr>
                    {open === team.departmentId ? (
                      <tr className="bg-slate-50/60">
                        <td colSpan={11} className="px-3 py-3">
                          <TeamDetail team={team} month={month} />
                        </td>
                      </tr>
                    ) : null}
                  </Fragment>
                ))}
              </tbody>
            </table>
          </div>
          <p className="text-xs text-muted">A team's score is the average overall KPI score of its people who have data. Range is the lowest to highest person score. {RATING_HELP}</p>
        </>
      )}
    </div>
  );
}

const NO_DEPARTMENT = "00000000-0000-0000-0000-000000000000";

function TeamDetail({ team, month }: { team: KpiDepartmentScore; month: string }) {
  const teamLink = team.departmentId === NO_DEPARTMENT ? `/kpis/team?month=${month}` : `/kpis/team?month=${month}&departmentId=${team.departmentId}`;
  return (
    <div className="grid gap-4 lg:grid-cols-2">
      <div>
        <div className="mb-2 flex items-center justify-between">
          <span className="text-xs font-semibold tracking-wide text-muted uppercase">KPIs · whole team combined{team.combined?.score != null ? ` · score ${team.combined.score}` : ""}</span>
          {team.combined && team.departmentId !== NO_DEPARTMENT ? <Link className="text-xs font-semibold text-brass hover:underline" to={`${teamLink}&view=combined`}>Open whole-team KPIs</Link> : null}
        </div>
        {!team.combined || team.combined.items.length === 0 ? <p className="text-sm text-muted">No KPIs apply to this team yet.</p> : (
          <div className="space-y-2">
            {team.combined.items.map((kpi) => (
              <div key={kpi.kpiId} className="text-sm">
                <div className="flex items-baseline justify-between gap-2">
                  <span className="font-semibold">{kpi.name}{kpi.organizationWide ? <span className="ml-1 text-xs font-normal text-muted">· org-wide</span> : null}</span>
                  <span className="text-xs whitespace-nowrap text-muted tabular-nums">{formatValue(kpi.actual, kpi.unit)} of {formatTarget(kpi.target, kpi.unit)}</span>
                </div>
                <div className="mt-1 flex items-center gap-2">
                  <div className="h-2 flex-1 overflow-hidden rounded-full bg-slate-200"><div className={`h-full rounded-full ${barTone(kpi.achievement)}`} style={{ width: `${kpi.achievement ?? 0}%` }} /></div>
                  <span className="w-12 text-right text-xs font-semibold tabular-nums">{kpi.achievement === null ? "—" : `${kpi.achievement}%`}</span>
                </div>
                {kpi.basis ? <div className="mt-0.5 text-xs text-muted">{kpi.basis}</div> : null}
              </div>
            ))}
          </div>
        )}
      </div>
      <div>
        <div className="mb-2 flex items-center justify-between">
          <span className="text-xs font-semibold tracking-wide text-muted uppercase">People</span>
          <Link className="text-xs font-semibold text-brass hover:underline" to={teamLink}>Open team scorecards</Link>
        </div>
        <table className="w-full text-sm">
          <tbody>
            {team.members.map((person) => (
              <tr key={person.userId} className="border-t border-line first:border-t-0">
                <td className="py-1.5 pr-2"><Link className="font-semibold hover:underline" to={`/kpis/team/${person.userId}?month=${month}`}>{person.name}</Link><div className="text-xs text-muted">{person.jobTitle ?? (person.role === "TeamLead" ? "Team lead" : "Employee")}</div></td>
                <td className="pr-2 font-semibold tabular-nums">{person.score ?? "—"}</td>
                <td className="pr-2"><StarRating value={person.starRating} size={12} /></td>
                <td><BandBadge score={person.score} band={person.band} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

// ---------- Setup ----------

type Draft = { id?: string; departmentId: string; workCategoryId: string; name: string; description: string; measure: KpiMeasure; appliesTo: KpiAppliesTo; target: string; weight: string };

const ORGANIZATION = "organization";

export function KpiSetupPage() {
  const toast = useToast();
  const [setup, setSetup] = useState<KpiSetup | null>(null);
  const [error, setError] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [formError, setFormError] = useState("");
  const [busy, setBusy] = useState(false);
  const [removing, setRemoving] = useState<KpiDefinition | null>(null);
  const [hmiDepartment, setHmiDepartment] = useState<string | null>(null);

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
    setDraft({ departmentId: defaultDepartment, workCategoryId: "", name: "", description: "", measure: "PlanCompletion", appliesTo: "Everyone", target: "85", weight: "20" });
  }

  function openEdit(kpi: KpiDefinition) {
    setFormError("");
    setDraft({ id: kpi.id, departmentId: kpi.departmentId ?? ORGANIZATION, workCategoryId: kpi.workCategoryId ?? "", name: kpi.name, description: kpi.description ?? "", measure: kpi.measure, appliesTo: kpi.appliesTo, target: String(kpi.target), weight: String(kpi.weight) });
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!draft) return;
    setBusy(true);
    setFormError("");
    const body = JSON.stringify({
      departmentId: draft.departmentId === ORGANIZATION ? null : draft.departmentId,
      workCategoryId: measureInfo(draft.measure).goals && draft.workCategoryId ? draft.workCategoryId : null,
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

  async function addHmi() {
    if (!hmiDepartment) return;
    setBusy(true);
    try {
      await api("/api/kpis/hmi-set", { method: "POST", body: JSON.stringify({ departmentId: hmiDepartment }) });
      toast("HMI KPIs added, with the HMICN/HMICR work category.");
      setHmiDepartment(null);
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  const info = draft ? measureInfo(draft.measure) : null;
  const draftCategories = draft && draft.departmentId !== ORGANIZATION ? setup.departments.find((department) => department.id === draft.departmentId)?.categories ?? [] : [];
  const keptCategory = draft?.id && draft.workCategoryId && !draftCategories.some((category) => category.id === draft.workCategoryId)
    ? setup.kpis.find((kpi) => kpi.id === draft.id)?.workCategoryName : null;
  const hasOrganizationKpis = setup.kpis.some((kpi) => kpi.departmentId === null);

  return (
    <div className="space-y-4">
      <PageHeader title="KPI setup" subtitle="What each person is measured on, the target, and how much it counts. Organization-wide KPIs apply to every department; a department can add its own on top." actions={
        <>
          {setup.canManageOrganization && !hasOrganizationKpis ? <Button variant="ghost" disabled={busy} onClick={starter}>Add starter set</Button> : null}
          {setup.departments.length > 0 ? <Button variant="ghost" disabled={busy} onClick={() => setHmiDepartment(setup.departments[0].id)}>Add HMI KPI set</Button> : null}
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
                      <td className="py-2 pr-3">{measureLabel(kpi.measure)}{kpi.workCategoryName ? <div className="text-xs text-muted">Counts: {kpi.workCategoryName}</div> : null}</td>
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
                <select className={inputClass} value={draft.departmentId} onChange={(event) => setDraft({ ...draft, departmentId: event.target.value, workCategoryId: "" })}>
                  {setup.canManageOrganization ? <option value={ORGANIZATION}>All departments</option> : null}
                  {setup.departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
                </select>
              </Field>
            ) : null}
            <Field label="Measures" required hint={info?.hint}>
              <select className={inputClass} value={draft.measure} onChange={(event) => {
                const next = measureInfo(event.target.value as KpiMeasure);
                setDraft({ ...draft, measure: next.value, target: next.unit !== info?.unit ? next.defaultTarget : draft.target });
              }}>
                {KPI_MEASURES.map((item) => <option key={item.value} value={item.value}>{item.label}</option>)}
              </select>
            </Field>
            {info?.goals ? (
              draft.departmentId === ORGANIZATION ? (
                info.category ? <p className="rounded-xl bg-amber-50 px-3 py-2 text-sm text-amber-800">This measure counts one work category, and work categories belong to a department. Choose a department above.</p> : null
              ) : (
                <Field label="Work category" required={info.category} hint={info.category ? "Only goals in this category count, e.g. HMICN/HMICR design changes." : "Optional: count only goals in this category."}>
                  <select className={inputClass} value={draft.workCategoryId} onChange={(event) => setDraft({ ...draft, workCategoryId: event.target.value })}>
                    <option value="">{info.category ? "Choose a category…" : "All goals"}</option>
                    {keptCategory ? <option value={draft.workCategoryId}>{keptCategory} (inactive)</option> : null}
                    {draftCategories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}
                  </select>
                </Field>
              )
            ) : null}
            <Field label="Applies to" required>
              <select className={inputClass} value={draft.appliesTo} onChange={(event) => setDraft({ ...draft, appliesTo: event.target.value as KpiAppliesTo })}>
                {APPLIES_TO.map((item) => <option key={item.value} value={item.value}>{item.label}</option>)}
              </select>
            </Field>
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label={info?.unit === "Rating" ? "Target rating (1–5)" : info?.unit === "Days" ? "Target (days, at most)" : "Target (%)"} required>
                <input className={inputClass} type="number" min={info?.unit === "Days" ? 0 : 1} max={info?.unit === "Rating" ? 5 : info?.unit === "Days" ? 60 : 100} step={info?.unit === "Percent" ? 1 : 0.5} value={draft.target} onChange={(event) => setDraft({ ...draft, target: event.target.value })} />
              </Field>
              <Field label="Weight (1–100)" required hint="How much it counts in the overall score."><input className={inputClass} type="number" min={1} max={100} step={1} value={draft.weight} onChange={(event) => setDraft({ ...draft, weight: event.target.value })} /></Field>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="ghost" onClick={() => setDraft(null)}>Cancel</Button>
              <Button type="submit" disabled={busy || !draft.name.trim()}>{busy ? "Saving…" : draft.id ? "Save" : "Add KPI"}</Button>
            </div>
          </form>
        ) : null}
      </Modal>
      <Modal open={hmiDepartment !== null} title="Add HMI KPI set" onClose={() => setHmiDepartment(null)}>
        <div className="space-y-3 text-sm">
          <p>Adds the five KPIs from the Intech HMI design and development KPI format, weight 20 each:</p>
          <ul className="list-disc space-y-1 pl-5">
            <li>On-time HMI feature/release completion: (A − C) ÷ A ≥ 95%</li>
            <li>HMICN/HMICR closure ratio: closed ÷ received ≥ 95%</li>
            <li>HMICN/HMICR closure time: ≤ 2 days on average</li>
            <li>Planned HMI tasks completed ÷ planned ≥ 95%</li>
            <li>Man-days deployment: deployed ÷ available ≥ 90%</li>
          </ul>
          <p className="text-muted">It also adds the work category “HMICN/HMICR (design change)”. Log each change note or request as a goal in that category, with the day it was received as the planned start, and mark it Completed when closed.</p>
          {setup.departments.length > 1 ? (
            <Field label="Department" required>
              <select className={inputClass} value={hmiDepartment ?? ""} onChange={(event) => setHmiDepartment(event.target.value)}>
                {setup.departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
              </select>
            </Field>
          ) : <p>Department: <strong>{setup.departments[0]?.name}</strong></p>}
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="ghost" onClick={() => setHmiDepartment(null)}>Cancel</Button>
            <Button type="button" disabled={busy} onClick={addHmi}>{busy ? "Adding…" : "Add KPIs"}</Button>
          </div>
        </div>
      </Modal>
      <ConfirmDialog open={removing !== null} title="Remove KPI" body={`Remove "${removing?.name}"? It stops counting in scorecards. Ratings already given are kept.`} confirmLabel="Remove" busy={busy} onConfirm={remove} onClose={() => setRemoving(null)} />
    </div>
  );
}
