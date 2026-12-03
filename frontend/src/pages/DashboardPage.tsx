import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { WorkEntryModal } from "../components/WorkEntryModal";
import { Alert, Badge, Button, Loading, Panel, ProgressMeter, Segmented, Stat } from "../components/ui";
import type { LucideIcon } from "lucide-react";
import { ArrowUpRight, Bell, Building2, CalendarClock, ChartColumn, CheckCircle2, ClipboardList, Clock3, FolderKanban, Lightbulb, OctagonAlert, Plus, ShieldCheck, Sparkles, Target, Trophy, Users } from "lucide-react";
import { DayTimeline, EntryList } from "../timeline/DayTimeline";
import { api, errorText } from "../services/api";
import { useToast } from "../components/ui";
import type { MonthlySheet, MyDashboard, TeamDashboard } from "../types";
import { canManage, hasOverview, currentMonthValue, formatMinutes, greeting, label, longDate, parseMonth } from "../utils/format";

type View = "mine" | "team" | "combined";

export function DashboardPage() {
  const { user } = useAuth();
  const toast = useToast();
  const admin = user?.role === "Admin";
  const lead = canManage(user?.role);
  const [mine, setMine] = useState<MyDashboard | null>(null);
  const [team, setTeam] = useState<TeamDashboard | null>(null);
  const [sheet, setSheet] = useState<MonthlySheet | null>(null);
  const [view, setView] = useState<View>("combined");
  const [open, setOpen] = useState(false);
  const [error, setError] = useState("");

  async function load() {
    const month = parseMonth(currentMonthValue());
    const [myData, plan] = await Promise.all([
      api<MyDashboard>("/api/dashboard/my"),
      api<MonthlySheet>("/api/monthly-work", { method: "POST", body: JSON.stringify(month) }),
    ]);
    setMine(myData);
    setSheet(plan);
    if (lead) setTeam(await api<TeamDashboard>("/api/dashboard/team"));
  }

  useEffect(() => {
    load().catch((err) => setError(errorText(err)));
  }, [lead]);

  async function submitDay() {
    if (!mine) return;
    try {
      await api("/api/daily-work/submit", { method: "POST", body: JSON.stringify({ workDate: mine.date }) });
      toast("Daily update submitted.");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    }
  }

  if (error) return <Alert>{error}</Alert>;
  if (!mine || !user) return <Loading label="Loading the dashboard" />;

  const others = team?.members.filter((member) => member.userId !== user.id) ?? [];
  const combined = (team?.members ?? [])
    .flatMap((member) => member.entries.map((entry) => ({ entry, name: member.userId === user.id ? "You" : member.name })))
    .sort((a, b) => a.entry.startTime.localeCompare(b.entry.startTime) || a.name.localeCompare(b.name));

  const quick = ((admin
    ? [["/departments", "Departments", Building2, "Structure and leads"], ["/projects", "Projects", FolderKanban, "Every active project"], ["/plans", "Monthly plans", ClipboardList, "Goals across teams"], ["/organization-access", "Access", ShieldCheck, "Who sees what"], ["/reports/team", "Reports", ChartColumn, "Organization report"], ["/executive", "Overview", Sparkles, "Executive summary"]]
    : lead
      ? [["/my-team", "Team members", Users, "People and roles"], ["/projects", "Projects", FolderKanban, "Department work"], ["/plans", "Monthly plan", ClipboardList, "This month's goals"], ["/initiatives", "Initiatives", Lightbulb, "R&D ideas"], ["/my-team/history", "Team notices", Bell, "Sent and pending"]]
      : [["/daily", "Daily work", CalendarClock, "Log today's time"], ["/monthly-plan", "Monthly plan", ClipboardList, "Your goals"], ["/projects", "Projects", FolderKanban, "Assigned to you"], ["/reports/me", "My reports", ChartColumn, "Hours and progress"]]
  ) as [string, string, LucideIcon, string][]).concat(hasOverview(user) && !admin ? [["/executive", "Organization", Sparkles, "Overview"]] : []);
  const submitted = mine.dailyUpdateStatus === "Submitted";

  return (
    <div className="space-y-6">
      <section className="relative overflow-hidden rounded-3xl bg-gradient-to-br from-indigo-600 via-indigo-600 to-violet-600 px-6 py-7 text-white shadow-lg shadow-indigo-500/20 sm:px-8">
        <div className="pointer-events-none absolute -top-24 -right-16 h-64 w-64 rounded-full bg-white/10 blur-2xl" aria-hidden="true" />
        <div className="pointer-events-none absolute -bottom-28 left-1/3 h-56 w-56 rounded-full bg-fuchsia-400/20 blur-3xl" aria-hidden="true" />
        <div className="relative flex flex-wrap items-end justify-between gap-5">
          <div className="min-w-0">
            <div className="text-sm font-medium text-indigo-100">{longDate(mine.date)}</div>
            <h1 className="mt-1 font-display text-2xl font-extrabold tracking-tight sm:text-3xl">{greeting(user.name)}</h1>
            <p className="mt-1 text-sm text-indigo-100">{user.jobTitle ?? label(user.role)}{user.departmentName ? ` · ${user.departmentName}` : ""}</p>
          </div>
          <div className="flex flex-wrap items-center gap-3">
            <div className="rounded-2xl bg-white/10 px-4 py-2.5 ring-1 ring-white/20 backdrop-blur">
              <div className="text-[11px] font-medium tracking-wide text-indigo-100 uppercase">Today</div>
              <div className="font-display text-xl font-bold tabular-nums">{formatMinutes(mine.todayMinutes)}</div>
            </div>
            <div className="rounded-2xl bg-white/10 px-4 py-2.5 ring-1 ring-white/20 backdrop-blur">
              <div className="text-[11px] font-medium tracking-wide text-indigo-100 uppercase">Daily update</div>
              <div className="flex items-center gap-1.5 font-display text-xl font-bold">{submitted ? <CheckCircle2 size={18} className="text-emerald-300" /> : <Clock3 size={18} className="text-amber-200" />}{submitted ? "Submitted" : "Pending"}</div>
            </div>
            {mine.today.canEdit ? <button className="inline-flex h-11 items-center gap-2 rounded-xl bg-white px-4 text-sm font-semibold text-indigo-700 shadow-sm transition hover:bg-indigo-50" onClick={() => setOpen(true)}><Plus size={16} /> Log work</button> : null}
          </div>
        </div>
      </section>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
        {quick.map(([to, text, Icon, hint]) => (
          <Link key={to} to={to} className="group flex flex-col gap-3 rounded-2xl border border-line bg-card p-4 shadow-[var(--shadow-card)] transition hover:-translate-y-0.5 hover:border-indigo-200 hover:shadow-md">
            <span className="grid h-10 w-10 place-items-center rounded-xl bg-brass-soft text-brass transition group-hover:bg-brass group-hover:text-white"><Icon size={19} /></span>
            <span className="min-w-0">
              <span className="flex items-center gap-1 text-sm font-semibold text-ink">{text}<ArrowUpRight size={14} className="text-slate-300 transition group-hover:text-brass" /></span>
              <span className="block truncate text-xs text-muted">{hint}</span>
            </span>
          </Link>
        ))}
      </div>

      {admin && team ? (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-6">
          <Stat label="People" value={String(team.memberCount)} icon={Users} tone="indigo" />
          <Stat label="Updated today" value={`${team.updatedToday} / ${team.memberCount}`} icon={CheckCircle2} tone="emerald" />
          <Stat label="Hours today" value={formatMinutes(team.totalMinutesToday)} icon={Clock3} tone="sky" />
          <Stat label="Open goals" value={String(team.openTasks)} icon={Target} tone="violet" />
          <Stat label="Completed this month" value={String(team.completedThisMonth)} icon={Trophy} tone="emerald" />
          <Stat label="Blocked goals" value={String(team.blockedTasks)} icon={OctagonAlert} tone="rose" />
        </div>
      ) : lead && team ? (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <Stat label="Department members" value={String(team.memberCount)} icon={Users} tone="indigo" />
          <Stat label="Open goals" value={String(team.openTasks)} icon={Target} tone="violet" />
          <Stat label="Completed this month" value={String(team.completedThisMonth)} icon={Trophy} tone="emerald" />
          <Stat label="Blocked goals" value={String(team.blockedTasks)} icon={OctagonAlert} tone="rose" />
        </div>
      ) : (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <Stat label="Today's hours" value={formatMinutes(mine.todayMinutes)} icon={Clock3} tone="sky" />
          <Stat label="Tasks completed" value={String(mine.tasksCompleted)} icon={Trophy} tone="emerald" />
          <Stat label="Tasks in progress" value={String(mine.tasksInProgress)} icon={Target} tone="violet" />
          <Stat label="Daily update" value={submitted ? "Submitted" : "Pending"} icon={submitted ? CheckCircle2 : Clock3} tone={submitted ? "emerald" : "amber"} />
        </div>
      )}

      {admin ? (
        <Segmented label="Dashboard view" value={view} onChange={setView} options={[["mine", "My work"], ["team", "Team work"], ["combined", "Combined"]] as const} />
      ) : null}

      {(view === "mine" || !admin) && (
        <Panel title="What did you work on today?" action={<Button onClick={() => setOpen(true)} disabled={!mine.today.canEdit}><Plus size={16} /> Add work</Button>}>
          <DayTimeline entries={mine.today.entries} />
          <div className="mt-3"><EntryList entries={mine.today.entries} /></div>
          <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-xl bg-slate-50 px-4 py-3">
            <div className="text-sm text-muted">Total today <span className="ml-1 font-display text-lg font-bold text-ink tabular-nums">{formatMinutes(mine.todayMinutes)}</span></div>
            {mine.today.canEdit ? <Button variant="secondary" onClick={submitDay} disabled={mine.today.entries.length === 0}>Submit Daily Update</Button> : <Badge value={mine.today.submissionStatus} />}
          </div>
        </Panel>
      )}

      {admin && view === "team" && team ? (
        <Panel title="Team activity today">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[720px] text-left text-sm">
              <thead className="text-xs tracking-wide text-muted uppercase"><tr><th className="py-2">Employee</th><th>Current activity</th><th>Start</th><th>End</th><th>Status</th><th>Hours</th><th>Update</th></tr></thead>
              <tbody>
                {others.map((member) => (
                  <tr key={member.userId} className="border-t border-line">
                    <td className="py-2 font-semibold"><Link to={`/team/${member.userId}`}>{member.name}</Link><div className="text-xs text-muted">{member.jobTitle}</div></td>
                    <td>{member.currentActivity ?? "—"}<div className="text-xs text-muted">{member.currentTask}</div></td>
                    <td className="font-mono">{member.currentStart ?? "—"}</td>
                    <td className="font-mono">{member.currentEnd ?? "—"}</td>
                    <td>{member.currentStatus ? <Badge value={member.currentStatus} /> : "—"}</td>
                    <td className="font-mono">{formatMinutes(member.totalMinutes)}</td>
                    <td><Badge value={member.updateStatus} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
      ) : null}

      {lead && !admin && team ? (
        <Panel title="Department monthly plans" action={<Link className="text-sm font-semibold text-pine" to="/plans">Open overview</Link>}>
          <div className="divide-y divide-line">
            {team.members.filter((member) => member.userId !== user.id).map((member) => (
              <Link key={member.userId} className="flex items-center justify-between py-2 text-sm" to={`/monthly-plan?userId=${member.userId}`}>
                <span className="font-semibold">{member.name}</span>
                <span className="text-muted">{member.jobTitle ?? label(member.role)}</span>
              </Link>
            ))}
          </div>
        </Panel>
      ) : null}

      {admin && view === "combined" ? (
        <Panel title="Combined timeline">
          {combined.length === 0 ? <p className="py-6 text-center text-sm text-muted">No one has logged work today yet.</p> : null}
          <div className="divide-y divide-line">
            {combined.map(({ entry, name }) => (
              <div key={entry.id} className="grid grid-cols-[5.5rem_8rem_1fr] gap-3 py-3 text-sm">
                <div className="font-mono">{entry.startTime}</div>
                <div className="font-semibold">{name}</div>
                <div><span className="font-medium">{entry.monthlyTaskTitle}</span> <span className="text-muted">→ {entry.description}</span></div>
              </div>
            ))}
          </div>
        </Panel>
      ) : null}

      <div className="grid gap-4 lg:grid-cols-2">
        <Panel title="My monthly progress">
          <ProgressMeter value={mine.month.plannedTasks === 0 ? null : mine.month.completionPercent} label="Share of planned hours marked done" />
          <div className="mt-4 grid grid-cols-3 gap-2">
            {([["Planned tasks", mine.month.plannedTasks], ["Completed", mine.month.completed], ["In progress", mine.month.inProgress], ["Planned hours", mine.month.plannedHours], ["Actual hours", mine.month.actualHours], ["Blocked", mine.month.blocked]] as const).map(([text, value]) => (
              <div key={text} className="rounded-xl bg-slate-50 px-3 py-2.5">
                <div className="text-[11px] font-medium text-muted">{text}</div>
                <div className="font-display text-lg font-bold tabular-nums">{value}</div>
              </div>
            ))}
          </div>
          <Link className="mt-4 inline-flex items-center gap-1 text-sm font-semibold text-pine hover:underline" to="/monthly-plan">Open monthly plan <ArrowUpRight size={14} /></Link>
        </Panel>
        <Panel title="Upcoming deadlines">
          {mine.upcomingTasks.length === 0 ? <div className="text-sm text-muted">No open goals this month.</div> : (
            <div className="space-y-2">
              {mine.upcomingTasks.map((task) => (
                <div key={task.id} className="flex items-center justify-between gap-3 rounded-xl border border-line px-3 py-2.5 transition hover:border-indigo-200 hover:bg-indigo-50/30">
                  <div>
                    <div className="font-semibold">{task.title}</div>
                    <div className="text-xs text-muted">{task.projectName ?? "No project"} · due {task.plannedEndDate}</div>
                  </div>
                  <Badge value={task.overdue ? "Overdue" : task.status} />
                </div>
              ))}
            </div>
          )}
        </Panel>
      </div>

      <Panel title="Recent notifications">
        {mine.notifications.length === 0 ? <p className="text-sm text-muted">Nothing needs attention.</p> : (
          <div className="space-y-2">
            {mine.notifications.slice(0, 5).map((notice, index) => (
              <div key={notice.id ?? index} className="rounded-xl border border-line border-l-4 border-l-brass px-3 py-2.5 text-sm">
                <div className="font-semibold">{notice.title}</div>
                <div className="text-muted">{notice.message}</div>
              </div>
            ))}
          </div>
        )}
      </Panel>

      <WorkEntryModal open={open} date={mine.date} tasks={sheet?.tasks ?? []} entries={mine.today.entries} editing={null} onClose={() => setOpen(false)} onSaved={() => { load().catch((err) => toast(errorText(err), "error")); }} />
    </div>
  );
}
