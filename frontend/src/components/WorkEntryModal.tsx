import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { api, errorText } from "../services/api";
import type { DailyEntry, MonthlyTask } from "../types";
import { ENTRY_STATUSES, rangesOverlap } from "../utils/format";
import { Button, Field, Modal, inputClass, useToast } from "./ui";
import { label } from "../utils/format";

type FormProps = {
  date: string;
  tasks: MonthlyTask[];
  entries: DailyEntry[];
  editing: DailyEntry | null;
  cancelLabel?: string;
  onCancel: () => void;
  onSaved: (submitted: boolean) => void | Promise<void>;
};

type Props = Omit<FormProps, "cancelLabel" | "onCancel" | "onSaved"> & {
  open: boolean;
  onClose: () => void;
  onSaved: () => void;
};

export function WorkEntryModal({ open, onClose, onSaved, ...form }: Props) {
  return (
    <Modal open={open} title={form.editing ? "Edit work entry" : "What did you work on?"} onClose={onClose}>
      <WorkEntryForm {...form} onCancel={onClose} onSaved={() => { onSaved(); onClose(); }} />
    </Modal>
  );
}

/** A new entry starts where the day's last one ended. */
function nextSlot(entries: DailyEntry[]) {
  const last = entries.map((entry) => entry.endTime.slice(0, 5)).sort().at(-1);
  if (!last || last >= "23:00") return { start: "09:00", end: "10:00" };
  return { start: last, end: `${String(Number(last.slice(0, 2)) + 1).padStart(2, "0")}${last.slice(2)}` };
}

export function WorkEntryForm({ date, tasks, entries, editing, cancelLabel = "Cancel", onCancel, onSaved }: FormProps) {
  const toast = useToast();
  const [taskId, setTaskId] = useState("");
  const [startTime, setStartTime] = useState("09:00");
  const [endTime, setEndTime] = useState("10:00");
  const [description, setDescription] = useState("");
  const [status, setStatus] = useState("InProgress");
  const [remarks, setRemarks] = useState("");
  const [allowOverlap, setAllowOverlap] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    const slot = nextSlot(entries);
    setTaskId(editing?.monthlyTaskId ?? tasks[0]?.id ?? "");
    setStartTime(editing?.startTime ?? slot.start);
    setEndTime(editing?.endTime ?? slot.end);
    setDescription(editing?.description ?? "");
    setStatus(editing?.status ?? "InProgress");
    setRemarks(editing?.remarks ?? "");
    setAllowOverlap(false);
  }, [editing, tasks]);

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const andSubmit = (event.nativeEvent as SubmitEvent).submitter?.getAttribute("value") === "submit";
    if (!taskId) {
      toast("Add a monthly task before recording work.", "error");
      return;
    }
    if (endTime <= startTime) {
      toast("End time must be after start time.", "error");
      return;
    }
    const clash = entries.some((entry) => entry.id !== editing?.id && rangesOverlap(startTime, endTime, entry.startTime, entry.endTime));
    if (clash && !allowOverlap) {
      toast("Time entries overlap. Please correct the timeline.", "error");
      return;
    }
    setSaving(true);
    const body = JSON.stringify({ workDate: date, monthlyTaskId: taskId, startTime, endTime, description, status, remarks, allowOverlap });
    try {
      if (editing) await api(`/api/daily-work/${editing.id}`, { method: "PUT", body });
      else await api("/api/daily-work", { method: "POST", body });
      let submitted = false;
      if (andSubmit) {
        try {
          await api("/api/daily-work/submit", { method: "POST", body: JSON.stringify({ workDate: date }) });
          submitted = true;
        } catch (error) {
          toast(`Work entry saved, but the day was not submitted. ${errorText(error)}`, "error");
        }
      }
      if (submitted) toast("Work saved and daily update submitted.");
      else if (!andSubmit) toast(editing ? "Work entry updated." : "Work entry saved.");
      await onSaved(submitted);
    } catch (error) {
      toast(errorText(error), "error");
    } finally {
      setSaving(false);
    }
  }

  return (
      <form className="grid gap-3" onSubmit={save}>
        <Field label="Date"><input className={inputClass} value={date} readOnly /></Field>
        <Field label="Monthly task">
          <select className={inputClass} value={taskId} onChange={(event) => setTaskId(event.target.value)} required>
            {tasks.length === 0 ? <option value="">No tasks this month</option> : null}
            {tasks.map((task) => <option key={task.id} value={task.id}>{task.title}</option>)}
          </select>
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Start time"><input className={inputClass} type="time" value={startTime} onChange={(event) => setStartTime(event.target.value)} required /></Field>
          <Field label="End time"><input className={inputClass} type="time" value={endTime} onChange={(event) => setEndTime(event.target.value)} required /></Field>
        </div>
        <Field label="What did you do?">
          <textarea className={`${inputClass} min-h-24`} value={description} onChange={(event) => setDescription(event.target.value)} required />
        </Field>
        <Field label="Status">
          <select className={inputClass} value={status} onChange={(event) => setStatus(event.target.value)}>
            {ENTRY_STATUSES.map((item) => <option key={item} value={item}>{label(item)}</option>)}
          </select>
        </Field>
        <Field label="Remarks">
          <textarea className={`${inputClass} min-h-16`} value={remarks} onChange={(event) => setRemarks(event.target.value)} />
        </Field>
        <label className="flex items-center gap-2 text-sm text-muted">
          <input type="checkbox" checked={allowOverlap} onChange={(event) => setAllowOverlap(event.target.checked)} />
          Allow this entry to overlap another time range
        </label>
        {tasks.length === 0 ? <p className="text-sm text-amber-800">Add a goal to this month's plan first, under My Monthly Plan.</p> : null}
        <p className="text-xs text-muted">Save keeps the day open for more work. Once submitted, only the Admin can reopen it.</p>
        <div className="flex flex-wrap justify-end gap-2">
          <Button type="button" variant="ghost" onClick={onCancel}>{cancelLabel}</Button>
          <Button type="submit" variant="secondary" value="save" disabled={saving || tasks.length === 0}>{saving ? "Saving…" : "Save"}</Button>
          <Button type="submit" value="submit" disabled={saving || tasks.length === 0}>Save and submit</Button>
        </div>
      </form>
  );
}
