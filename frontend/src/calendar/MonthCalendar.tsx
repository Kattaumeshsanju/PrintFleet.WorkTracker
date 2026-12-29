import type { CalendarDay } from "../types";
import { formatMinutes, label } from "../utils/format";

const weekdays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

/** With canSubmit (your own, unlocked month), days with saved work that is not submitted yet show "Submit". */
export function MonthCalendar({ days, selected, userName, canSubmit = false, onPick }: { days: CalendarDay[]; selected?: string; userName?: string; canSubmit?: boolean; onPick: (date: string) => void }) {
  if (days.length === 0) return null;
  const first = new Date(`${days[0].date}T00:00:00`);
  const pad = (first.getDay() + 6) % 7;
  const cells: Array<CalendarDay | null> = [...Array(pad).fill(null), ...days];
  const submitted = days.filter((day) => day.submitted);
  const toSubmit = (day: CalendarDay) => canSubmit && !day.submitted && day.entryCount > 0;

  return (
    <div>
      <p className="mb-3 text-sm text-muted">
        {submitted.length === 0
          ? (userName ? `${userName} has no submitted dates this month.` : "No dates are submitted this month.")
          : `${userName ? `${userName} submitted` : "Submitted"} ${submitted.length} ${submitted.length === 1 ? "date" : "dates"}: ${submitted.map((day) => Number(day.date.slice(8, 10))).join(", ")}.`}
      </p>
      <div className="mb-3 flex flex-wrap gap-3 text-xs text-muted">
        <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-emerald-600" /> Submitted</span>
        {canSubmit ? <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-brass" /> Saved, to submit</span> : null}
        <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-amber-500" /> Missing</span>
        <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-orange-400" /> Under 6h</span>
        <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-amber-400" /> Holiday</span>
        <span className="inline-flex items-center gap-1"><span className="h-2 w-2 rounded-full bg-sky-600" /> Leave</span>
      </div>
      <div className="grid grid-cols-7 gap-2 text-center text-xs font-semibold tracking-wide text-muted uppercase">
        {weekdays.map((day) => <div key={day}>{day}</div>)}
      </div>
      <div className="mt-2 grid grid-cols-7 gap-2">
        {cells.map((day, index) => day ? (
          <button
            key={day.date}
            type="button"
            onClick={() => onPick(day.date)}
            className={`min-h-20 rounded-xl border p-2 text-left transition hover:-translate-y-0.5 hover:shadow-sm ${day.submitted ? "border-emerald-600 bg-gradient-to-br from-emerald-500 to-emerald-600 text-white" : toSubmit(day) ? "border-brass bg-brass-soft" : day.dayType === "Holiday" ? "border-amber-200 bg-amber-50/70" : day.dayType === "Leave" ? "border-sky-200 bg-sky-50" : day.dayType === "WeekOff" ? "border-slate-200 bg-slate-100" : "border-line bg-card"} ${day.date === selected ? "ring-2 ring-brass ring-offset-2" : ""}`}
          >
            <div className="flex items-center justify-between text-xs">
              <span className="font-semibold">{Number(day.date.slice(8, 10))}</span>
              <span className={`h-2.5 w-2.5 rounded-full ${day.submitted ? "bg-white" : toSubmit(day) ? "bg-brass" : day.dayType === "Holiday" ? "bg-amber-400" : day.dayType === "Leave" ? "bg-sky-600" : day.dayType === "WeekOff" ? "bg-slate-400" : day.missing ? "bg-amber-500" : day.lowHours ? "bg-orange-400" : "bg-slate-300"}`} />
            </div>
            <div className={`mt-3 font-mono text-sm ${day.submitted ? "text-white" : ""}`}>{day.dayType ? label(day.dayType) : day.minutes > 0 ? formatMinutes(day.minutes) : "—"}</div>
            {toSubmit(day) ? <span className="mt-0.5 inline-block rounded-md bg-brass px-1.5 py-0.5 text-[11px] font-semibold text-white">Submit</span> : <div className={`text-[11px] font-semibold ${day.submitted ? "text-white" : "font-normal text-muted"}`}>{day.submitted ? "Submitted" : day.dayType ? label(day.dayType) : day.missing ? "Missing" : "Open"}</div>}
          </button>
        ) : <div key={`pad-${index}`} />)}
      </div>
    </div>
  );
}
