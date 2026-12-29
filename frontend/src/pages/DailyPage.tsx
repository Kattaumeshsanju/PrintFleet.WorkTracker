import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { MonthCalendar } from "../calendar/MonthCalendar";
import { useAuth } from "../auth/AuthContext";
import { DayModal } from "../components/DayModal";
import { WorkEntryModal } from "../components/WorkEntryModal";
import { Badge, Button, inputClass, Loading, PageHeader, Panel, useToast } from "../components/ui";
import { CheckCircle2, ChevronLeft, ChevronRight, Coffee, Palmtree, Plane, Plus, Send } from "lucide-react";
import { DayTimeline } from "../timeline/DayTimeline";
import { api, downloadFile, errorText } from "../services/api";
import type { CalendarMonth, DailyEntry, DayView, MonthlySheet, User } from "../types";
import { canViewOrganization, formatMinutes, label, monthLabel, parseMonth, todayInput, toInputDate } from "../utils/format";

export function DailyPage() {
  const { user } = useAuth();
  const toast = useToast();
  const [params, setParams] = useSearchParams();
  const [date, setDate] = useState(params.get("date") ?? todayInput());
  const [calendarMonth, setCalendarMonth] = useState((params.get("date") ?? todayInput()).slice(0, 7));
  const [userId, setUserId] = useState(params.get("userId") ?? "");
  const [day, setDay] = useState<DayView | null>(null);
  const [sheet, setSheet] = useState<MonthlySheet | null>(null);
  const [calendar, setCalendar] = useState<CalendarMonth | null>(null);
  const [people, setPeople] = useState<User[]>([]);
  const [editing, setEditing] = useState<DailyEntry | null>(null);
  const [open, setOpen] = useState(false);
  const [dayOpen, setDayOpen] = useState(false);
  const latestLoad = useRef(0);
  const [selected, setSelected] = useState<DailyEntry | null>(null);
  const [error, setError] = useState("");
  const admin = user?.role === "Admin";
  const reviewer = canViewOrganization(user?.role);
  const target = userId || user?.id || "";

  async function load(nextDate = date, nextUser = userId) {
    const request = ++latestLoad.current;
    const owner = reviewer && nextUser ? nextUser : undefined;
    const query = new URLSearchParams({ date: nextDate });
    if (owner) query.set("userId", owner);
    const [planYear, planMonth] = nextDate.slice(0, 7).split("-").map(Number);
    const [year, monthNumber] = (calendarMonth || nextDate.slice(0, 7)).split("-").map(Number);
    const calendarQuery = new URLSearchParams({ year: String(year), month: String(monthNumber) });
    if (owner) calendarQuery.set("userId", owner);
    const [dayData, plan, monthData] = await Promise.all([
      api<DayView>(`/api/daily-work/day?${query}`),
      api<MonthlySheet>("/api/monthly-work", { method: "POST", body: JSON.stringify({ year: planYear, month: planMonth, userId: owner ?? null }) }),
      api<CalendarMonth>(`/api/daily-work/calendar?${calendarQuery}`),
    ]);
    if (request !== latestLoad.current) return; // a newer date was picked meanwhile
    setDay(dayData);
    setSheet(plan);
    setCalendar(monthData);
    setSelected((current) => dayData.entries.find((entry) => entry.id === current?.id) ?? null);
  }

  useEffect(() => {
    if (reviewer) api<User[]>("/api/users").then(setPeople).catch(() => undefined);
  }, [reviewer]);

  useEffect(() => {
    load().catch((err) => setError(errorText(err)));
  }, [date, userId, calendarMonth]);

  // "Log work" from the top bar or the quick search opens /daily?new=1: open the add dialog once the day can be edited.
  useEffect(() => {
    if (params.get("new") !== "1" || !day) return;
    if (day.canEdit) {
      setEditing(null);
      setOpen(true);
    }
    const next = new URLSearchParams(params);
    next.delete("new");
    setParams(next, { replace: true });
  }, [day, params]);

  function shiftCalendar(delta: number) {
    const { year, month } = parseMonth(calendarMonth);
    const next = new Date(year, month - 1 + delta, 1);
    setCalendarMonth(`${next.getFullYear()}-${String(next.getMonth() + 1).padStart(2, "0")}`);
  }

  function changeDate(value: string) {
    setDate(value);
    setCalendarMonth(value.slice(0, 7));
    const next = new URLSearchParams(params);
    next.set("date", value);
    if (userId) next.set("userId", userId);
    setParams(next);
  }

  async function remove(entry: DailyEntry) {
    if (!window.confirm("Delete this work entry?")) return;
    try {
      await api(`/api/daily-work/${entry.id}`, { method: "DELETE" });
      toast("Work entry deleted.");
      setSelected(null);
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    }
  }

  async function mark(dayType: string | null) {
    try {
      await api("/api/daily-work/day-mark", { method: "POST", body: JSON.stringify({ workDate: date, dayType }) });
      toast(dayType ? `Marked as ${label(dayType).toLowerCase()}.` : "Mark cleared.");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    }
  }

  async function submit() {
    try {
      await api("/api/daily-work/submit", { method: "POST", body: JSON.stringify({ workDate: date }) });
      toast("Daily update submitted.");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    }
  }

  async function reopen() {
    if (!day) return;
    try {
      await api("/api/daily-work/reopen", { method: "POST", body: JSON.stringify({ workDate: date, userId: day.userId }) });
      toast("Daily update reopened.");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    }
  }

  if (error) return <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div>;
  if (!day) return <Loading />;

  return (
    <div>
      <PageHeader title={day.userId === user?.id ? "My Daily Work" : `${day.userName}'s daily work`} subtitle="Record what you actually did today. Logging time does not complete a monthly goal. This timeline stays private." actions={
        <>
          <Button variant="ghost" onClick={() => downloadFile(`/api/reports/daily/export?date=${date}${target ? `&userId=${target}` : ""}&format=xlsx`, `${day.userName}-${date}.xlsx`).catch((err) => toast(errorText(err), "error"))}>Excel</Button>
          <Button variant="ghost" onClick={() => downloadFile(`/api/reports/daily/export?date=${date}${target ? `&userId=${target}` : ""}&format=pdf`, `${day.userName}-${date}.pdf`).catch((err) => toast(errorText(err), "error"))}>PDF</Button>
          <Button variant="ghost" onClick={() => {
            const [year, monthNumber] = date.slice(0, 7).split("-");
            const owner = reviewer && userId ? `&userId=${userId}` : "";
            downloadFile(`/api/reports/daily/month-export?year=${year}&month=${Number(monthNumber)}${owner}`, `${day.userName}-${year}-${monthNumber}-timeline.pdf`).catch((err) => toast(errorText(err), "error"));
          }}>Month PDF</Button>
        </>
      } />
      <section className="mb-5 rounded-2xl border border-line bg-card p-4 shadow-[var(--shadow-card)] sm:p-5">
        <div className="flex flex-wrap items-end gap-3">
          <div>
            <div className="mb-1.5 text-xs font-medium text-muted">Date</div>
            <div className="flex items-center gap-1">
              <button type="button" className="grid h-10 w-10 place-items-center rounded-xl border border-line bg-white text-slate-600 hover:bg-slate-50" onClick={() => changeDate(shiftDate(date, -1))} aria-label="Previous day"><ChevronLeft size={18} /></button>
              <input className={`${inputClass} h-10 w-auto`} type="date" value={date} onChange={(event) => changeDate(event.target.value)} aria-label="Date" />
              <button type="button" className="grid h-10 w-10 place-items-center rounded-xl border border-line bg-white text-slate-600 hover:bg-slate-50" onClick={() => changeDate(shiftDate(date, 1))} aria-label="Next day"><ChevronRight size={18} /></button>
              {date !== todayInput() ? <button type="button" className="ml-1 h-10 rounded-xl px-3 text-sm font-semibold text-brass hover:bg-brass-soft" onClick={() => changeDate(todayInput())}>Today</button> : null}
            </div>
          </div>
          {reviewer ? (
            <label className="block">
              <span className="mb-1.5 block text-xs font-medium text-muted">Employee</span>
              <select className={`${inputClass} h-10 w-auto min-w-44`} value={userId} onChange={(event) => setUserId(event.target.value)}>
                <option value="">Myself</option>
                {people.filter((person) => person.id !== user?.id).map((person) => <option key={person.id} value={person.id}>{person.name}</option>)}
              </select>
            </label>
          ) : null}
          <div className="flex items-center gap-2 pb-2">
            <Badge value={day.dayType ?? day.submissionStatus} />
            {day.monthLocked ? <Badge value="Locked" /> : null}
          </div>
          <div className="ml-auto text-right">
            <div className="text-xs font-medium text-muted">Daily total</div>
            <div className="font-display text-3xl font-extrabold tracking-tight tabular-nums">{formatMinutes(day.totalMinutes)}</div>
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center gap-2 border-t border-line pt-4">
          {day.canEdit ? <Button onClick={() => { setEditing(null); setOpen(true); }}><Plus size={16} /> Add work entry</Button> : null}
          {day.canEdit ? <Button variant="secondary" onClick={submit} disabled={day.entries.length === 0}><Send size={15} /> Submit daily update</Button> : null}
          {admin && day.submissionStatus === "Submitted" ? <Button variant="ghost" onClick={reopen}>Reopen update</Button> : null}
          {day.submissionStatus === "Submitted"
            ? <span className="inline-flex items-center gap-1.5 text-sm font-medium text-emerald-700"><CheckCircle2 size={16} /> Submitted {day.submittedAt ? new Date(day.submittedAt).toLocaleString() : ""}</span>
            : null}
          {day.canEdit ? (
            <div className="ml-auto flex flex-wrap items-center gap-2">
              <span className="text-xs font-medium text-muted">Mark this date</span>
              <div className="inline-flex rounded-xl border border-line bg-slate-50 p-1">
                {([["Holiday", "Holiday", Palmtree], ["Leave", "Leave", Plane], ["WeekOff", "Week off", Coffee]] as const).map(([value, text, Icon]) => {
                  const on = day.dayType === value;
                  return (
                    <button key={value} type="button" aria-pressed={on} className={`inline-flex h-8 items-center gap-1.5 rounded-lg px-3 text-sm font-semibold transition ${on ? "bg-white text-brass shadow-sm ring-1 ring-line" : "text-slate-500 hover:text-ink"}`} onClick={() => mark(on ? null : value)}>
                      <Icon size={14} /> {text}
                    </button>
                  );
                })}
              </div>
            </div>
          ) : null}
        </div>
        {day.canEdit ? <p className="mt-3 text-xs text-muted">No day is off by default. Mark your own week off, or log and submit work on any day you work.</p> : null}
      </section>
      {day.dayType ? <div className={`mb-4 rounded-2xl border px-4 py-3 text-sm ${day.dayType === "Holiday" ? "border-amber-200 bg-amber-50 text-amber-900" : day.dayType === "WeekOff" ? "border-slate-200 bg-slate-100 text-slate-700" : "border-sky-200 bg-sky-50 text-sky-900"}`}>This date is marked as {label(day.dayType).toLowerCase()}. {day.dayType === "WeekOff" && day.canEdit ? "If you worked today, clear the mark and log your work." : ""}</div> : null}
      <div className="mb-4 space-y-4">
        <Panel title="Timeline"><DayTimeline entries={day.entries} dayType={day.dayType} onSelect={setSelected} /></Panel>
        <div className="overflow-x-auto rounded-2xl border border-line bg-card">
          <table className="w-full min-w-[860px] text-left text-sm">
            <thead className="bg-slate-50 text-xs tracking-wide text-muted uppercase"><tr>{["Start", "End", "Duration", "Monthly task", "Activity", "Status", "Remarks", ""].map((heading) => <th key={heading} className="px-3 py-2">{heading}</th>)}</tr></thead>
            <tbody>
              {day.entries.map((entry) => (
                <tr key={entry.id} className="border-t border-line">
                  <td className="px-3 py-2 font-mono">{entry.startTime}</td>
                  <td className="font-mono">{entry.endTime}</td>
                  <td className="font-mono">{formatMinutes(entry.durationMinutes)}</td>
                  <td>{entry.monthlyTaskTitle}</td>
                  <td>{entry.description}</td>
                  <td><Badge value={entry.status} /></td>
                  <td className="text-muted">{entry.remarks}</td>
                  <td className="px-3">{day.canEdit ? <button className="text-sm font-semibold text-pine" onClick={() => { setEditing(entry); setOpen(true); }}>Edit</button> : null}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
      {selected ? (
        <div className="mb-4">
          <Panel title="Activity">
            <div className="grid gap-2 text-sm sm:grid-cols-2">
              <div><span className="text-muted">Task</span><div className="font-semibold">{selected.monthlyTaskTitle}</div></div>
              <div><span className="text-muted">Project</span><div>{selected.projectName ?? "—"}</div></div>
              <div><span className="text-muted">Time</span><div className="font-mono">{selected.startTime}–{selected.endTime} · {formatMinutes(selected.durationMinutes)}</div></div>
              <div><span className="text-muted">Status</span><div><Badge value={selected.status} /></div></div>
              <div className="sm:col-span-2"><span className="text-muted">Description</span><div>{selected.description}</div></div>
              <div className="sm:col-span-2"><span className="text-muted">Remarks</span><div>{selected.remarks || "—"}</div></div>
            </div>
            {day.canEdit ? (
              <div className="mt-3 flex gap-2">
                <Button variant="ghost" onClick={() => { setEditing(selected); setOpen(true); }}>Edit</Button>
                <Button variant="danger" onClick={() => remove(selected)}>Delete</Button>
              </div>
            ) : null}
          </Panel>
        </div>
      ) : null}
      <div className="mb-4">
        <Panel
          title={`Submitted dates · ${calendar?.userName ?? day.userName}`}
          action={
            <div className="flex items-center gap-2 text-sm font-semibold">
              <button type="button" className="rounded-lg border border-line px-2 py-1" onClick={() => shiftCalendar(-1)} aria-label="Previous month">←</button>
              <span>{monthLabel(calendar?.year ?? parseMonth(calendarMonth).year, calendar?.month ?? parseMonth(calendarMonth).month)}</span>
              <button type="button" className="rounded-lg border border-line px-2 py-1" onClick={() => shiftCalendar(1)} aria-label="Next month">→</button>
            </div>
          }
        >
          {calendar ? <MonthCalendar days={calendar.days} userName={calendar.userName} selected={date} canSubmit={calendar.userId === user?.id && !calendar.monthLocked} onPick={(value) => { changeDate(value); setDayOpen(true); }} /> : <Loading />}
        </Panel>
      </div>

      {dayOpen ? <DayModal key={date} date={date} day={day} tasks={sheet?.tasks ?? []} onClose={() => setDayOpen(false)} onChanged={() => load()} /> : null}
      <WorkEntryModal open={open} date={date} tasks={sheet?.tasks ?? []} entries={day.entries} editing={editing} onClose={() => setOpen(false)} onSaved={() => { load().catch((err) => toast(errorText(err), "error")); }} />
    </div>
  );
}

function shiftDate(value: string, days: number) {
  const next = new Date(`${value}T00:00:00`);
  next.setDate(next.getDate() + days);
  return toInputDate(next);
}
