import { useState } from "react";
import { Briefcase, CheckCircle2, Coffee, Palmtree, Plane, Plus, Send } from "lucide-react";
import { api, errorText } from "../services/api";
import type { DailyEntry, DayView, MonthlyTask } from "../types";
import { formatMinutes, label } from "../utils/format";
import { Badge, Button, Loading, Modal, useToast } from "./ui";
import { WorkEntryForm } from "./WorkEntryModal";

type Props = {
  date: string;
  /** The day's data; while another date's data is still shown, the window waits. */
  day: DayView;
  tasks: MonthlyTask[];
  onClose: () => void;
  /** Reloads the page's day and calendar. */
  onChanged: () => Promise<void>;
};

const MARKS = [["WeekOff", "Week off", Coffee], ["Holiday", "Holiday", Palmtree], ["Leave", "Leave", Plane]] as const;

/** Opens when a calendar date is clicked: fill in work, mark the day off, or submit what is saved. */
export function DayModal({ date, day, tasks, onClose, onChanged }: Props) {
  const toast = useToast();
  const [form, setForm] = useState<{ editing: DailyEntry | null } | null>(null);
  const [busy, setBusy] = useState(false);
  const title = new Date(`${date}T00:00:00`).toLocaleDateString(undefined, { weekday: "long", day: "numeric", month: "long", year: "numeric" });

  async function mark(dayType: string | null) {
    setBusy(true);
    try {
      await api("/api/daily-work/day-mark", { method: "POST", body: JSON.stringify({ workDate: date, dayType }) });
      toast(dayType ? `Marked as ${label(dayType).toLowerCase()}.` : "Mark cleared.");
      await onChanged();
      if (dayType) onClose();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  async function submit() {
    setBusy(true);
    try {
      await api("/api/daily-work/submit", { method: "POST", body: JSON.stringify({ workDate: date }) });
      toast("Daily update submitted.");
      await onChanged();
      onClose();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  async function saved(submitted: boolean) {
    await onChanged();
    if (submitted) onClose();
    else setForm(null);
  }

  if (day.date !== date) return <Modal open title={title} onClose={onClose}><Loading /></Modal>;

  if (form && day.canEdit) {
    return (
      <Modal open title={`${form.editing ? "Edit work" : "Work update"} · ${title}`} onClose={onClose}>
        <WorkEntryForm date={date} tasks={tasks} entries={day.entries} editing={form.editing} cancelLabel="Back" onCancel={() => setForm(null)} onSaved={saved} />
      </Modal>
    );
  }

  const submitted = day.submissionStatus === "Submitted";
  const hasEntries = day.entries.length > 0;

  return (
    <Modal open title={title} onClose={onClose}>
      <div className="grid gap-4">
        {submitted ? (
          <p className="inline-flex items-center gap-1.5 text-sm font-medium text-emerald-700"><CheckCircle2 size={16} /> Submitted {day.submittedAt ? new Date(day.submittedAt).toLocaleString() : ""}</p>
        ) : day.monthLocked ? (
          <p className="text-sm text-muted">This month is locked, so this day can't be changed.</p>
        ) : null}

        {day.canEdit ? (
          <div>
            <p className="mb-2 text-sm text-muted">{hasEntries ? "Add more work or change this day." : "What was this day?"}</p>
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
              <button type="button" disabled={busy} className={choice(false)} onClick={() => setForm({ editing: null })}>
                {hasEntries ? <Plus size={18} /> : <Briefcase size={18} />} {hasEntries ? "Add work" : "Work update"}
              </button>
              {MARKS.map(([value, text, Icon]) => (
                <button key={value} type="button" disabled={busy} aria-pressed={day.dayType === value} className={choice(day.dayType === value)} onClick={() => mark(day.dayType === value ? null : value)}>
                  <Icon size={18} /> {text}
                </button>
              ))}
            </div>
          </div>
        ) : null}

        {day.dayType ? <p className="rounded-xl bg-slate-100 px-3 py-2 text-sm text-slate-700">This date is marked as {label(day.dayType).toLowerCase()}.{day.canEdit ? " If you marked it yourself, click the mark again to clear it." : ""}</p> : null}

        {hasEntries ? (
          <div>
            <div className="mb-1 flex items-center justify-between text-sm font-semibold"><span>Work logged</span><span className="tabular-nums">{formatMinutes(day.totalMinutes)}</span></div>
            <ul className="divide-y divide-line rounded-xl border border-line">
              {day.entries.map((entry) => (
                <li key={entry.id} className="flex items-start justify-between gap-3 px-3 py-2 text-sm">
                  <div className="min-w-0">
                    <div className="font-mono text-xs text-muted">{entry.startTime}–{entry.endTime} · {formatMinutes(entry.durationMinutes)}</div>
                    <div className="font-semibold">{entry.monthlyTaskTitle}</div>
                    <div className="break-words text-muted">{entry.description}</div>
                  </div>
                  <div className="flex shrink-0 flex-col items-end gap-1">
                    <Badge value={entry.status} />
                    {day.canEdit ? <button type="button" className="font-semibold text-pine" onClick={() => setForm({ editing: entry })}>Edit</button> : null}
                  </div>
                </li>
              ))}
            </ul>
          </div>
        ) : !day.canEdit ? <p className="text-sm text-muted">No work is logged on this day.</p> : null}

        {day.canEdit && hasEntries ? (
          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-line pt-4">
            <span className="text-xs text-muted">Saved, not submitted yet. Once submitted, only the Admin can reopen it.</span>
            <Button type="button" onClick={submit} disabled={busy}><Send size={15} /> Submit</Button>
          </div>
        ) : null}
      </div>
    </Modal>
  );
}

function choice(on: boolean) {
  return `flex flex-col items-center justify-center gap-1.5 rounded-xl border px-2 py-3 text-sm font-semibold transition disabled:opacity-50 ${on ? "border-brass bg-brass-soft text-brass" : "border-line bg-white text-slate-700 hover:border-brass hover:text-brass"}`;
}
