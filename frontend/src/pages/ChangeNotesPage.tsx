import { useCallback, useEffect, useMemo, useState } from "react";
import type { FormEvent } from "react";
import { CheckCircle2, FileWarning, Plus, RotateCcw, Trash2 } from "lucide-react";
import { Badge, Button, ConfirmDialog, Empty, Field, inputClass, Loading, Modal, PageHeader, Panel, Stat, useToast } from "../components/ui";
import { api, errorText } from "../services/api";
import type { ChangeNote, ChangeNotes } from "../types";
import { currentMonthValue, monthLabel, parseMonth, shortDate, todayInput } from "../utils/format";

type Draft = { userId: string; workCategoryId: string; title: string; description: string; priority: string; receivedDate: string; dueDate: string; estimatedHours: string };

function addDays(value: string, days: number) {
  const [y, m, d] = value.split("-").map(Number);
  const date = new Date(y, m - 1, d + days);
  const monthEnd = new Date(y, m, 0);
  const capped = date > monthEnd ? monthEnd : date;
  return `${capped.getFullYear()}-${String(capped.getMonth() + 1).padStart(2, "0")}-${String(capped.getDate()).padStart(2, "0")}`;
}

function monthEndOf(value: string) {
  const [y, m] = value.split("-").map(Number);
  return `${y}-${String(m).padStart(2, "0")}-${String(new Date(y, m, 0).getDate()).padStart(2, "0")}`;
}

function NoteStatus({ note }: { note: ChangeNote }) {
  if (note.verification === "Verified") return <span className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2 py-0.5 text-xs font-semibold whitespace-nowrap text-emerald-700 ring-1 ring-emerald-200 ring-inset"><CheckCircle2 size={12} /> Verified</span>;
  if (note.verification === "AwaitingVerification") return <span className="inline-flex rounded-full bg-sky-50 px-2 py-0.5 text-xs font-semibold whitespace-nowrap text-sky-700 ring-1 ring-sky-200 ring-inset">Closed · to verify</span>;
  if (note.overdue) return <Badge value="Overdue" />;
  return <Badge value={note.status} />;
}

export function ChangeNotesPage() {
  const toast = useToast();
  const [month, setMonth] = useState(currentMonthValue());
  const [departmentId, setDepartmentId] = useState("");
  const [data, setData] = useState<ChangeNotes | null>(null);
  const [error, setError] = useState("");
  const [draft, setDraft] = useState<Draft | null>(null);
  const [formError, setFormError] = useState("");
  const [busy, setBusy] = useState(false);
  const [filter, setFilter] = useState<"all" | "open" | "verify" | "closed">("all");
  const [reopening, setReopening] = useState<ChangeNote | null>(null);
  const [reason, setReason] = useState("");
  const [removing, setRemoving] = useState<ChangeNote | null>(null);

  const { year, month: monthNumber } = parseMonth(month);
  const load = useCallback(() => {
    setError("");
    return api<ChangeNotes>(`/api/change-notes?year=${year}&month=${monthNumber}${departmentId ? `&departmentId=${departmentId}` : ""}`)
      .then(setData)
      .catch((err) => setError(errorText(err)));
  }, [year, monthNumber, departmentId]);
  useEffect(() => { load(); }, [load]);

  const notes = useMemo(() => (data?.notes ?? []).filter((note) => {
    const open = note.status !== "Completed" && note.status !== "Cancelled";
    if (filter === "verify") return note.verification === "AwaitingVerification";
    return filter === "all" || (filter === "open" ? open : !open);
  }), [data, filter]);

  if (error && !data) return <div className="rounded-2xl bg-rose-50 px-4 py-3 text-rose-800">{error}</div>;
  if (!data) return <Loading />;

  const counted = data.notes.filter((note) => note.status !== "Cancelled");
  const closed = counted.filter((note) => note.status === "Completed");
  const closedDays = closed.map((note) => note.daysToClose ?? 0);
  const averageDays = closedDays.length ? Math.round((closedDays.reduce((sum, value) => sum + value, 0) / closedDays.length) * 10) / 10 : null;
  const ratio = counted.length ? Math.round((closed.length / counted.length) * 1000) / 10 : null;
  const overdue = data.notes.filter((note) => note.overdue).length;
  const testers = data.members.filter((member) => member.isTester);

  function openNew() {
    if (!data) return;
    const today = todayInput();
    const inMonth = today.startsWith(month) ? today : `${month}-01`;
    setFormError("");
    setDraft({
      userId: "",
      workCategoryId: data.categories.length === 1 ? data.categories[0].id : "",
      title: "",
      description: "",
      priority: "Medium",
      receivedDate: inMonth,
      dueDate: addDays(inMonth, 2),
      estimatedHours: "4",
    });
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!draft) return;
    setBusy(true);
    setFormError("");
    try {
      const note = await api<ChangeNote>("/api/change-notes", {
        method: "POST",
        body: JSON.stringify({ ...draft, estimatedHours: Number(draft.estimatedHours || 0), dueDate: draft.dueDate || null }),
      });
      toast(`Added "${note.title}" to ${note.userName}'s monthly plan`);
      setDraft(null);
      if (!draft.receivedDate.startsWith(month)) setMonth(draft.receivedDate.slice(0, 7));
      else await load();
    } catch (err) {
      setFormError(errorText(err));
    } finally {
      setBusy(false);
    }
  }

  async function setTester(userId: string, granted: boolean) {
    setBusy(true);
    try {
      await api(`/api/change-notes/testers/${userId}`, { method: "PUT", body: JSON.stringify({ granted }) });
      toast(granted ? "Tester added" : "Tester removed");
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  async function verify(note: ChangeNote) {
    setBusy(true);
    try {
      await api(`/api/change-notes/${note.taskId}/verify`, { method: "POST" });
      toast(`Verified "${note.title}"`);
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  async function reopen(event: FormEvent) {
    event.preventDefault();
    if (!reopening) return;
    setBusy(true);
    setFormError("");
    try {
      await api(`/api/change-notes/${reopening.taskId}/reopen`, { method: "POST", body: JSON.stringify({ reason }) });
      toast(`Reopened "${reopening.title}"`);
      setReopening(null);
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
      await api(`/api/change-notes/${removing.taskId}`, { method: "DELETE" });
      toast(`Removed "${removing.title}"`);
      setRemoving(null);
      await load();
    } catch (err) {
      toast(errorText(err), "error");
    } finally {
      setBusy(false);
    }
  }

  const noCategory = data.categories.length === 0;

  return (
    <div className="space-y-4">
      <PageHeader
        title="Change notes"
        subtitle={`${data.departmentName} · ${monthLabel(year, monthNumber)} · HMICN/HMICR raised by testers go straight into the member's monthly plan and count towards the closure KPIs.`}
        actions={
          <>
            <input aria-label="Month" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" type="month" value={month} onChange={(event) => setMonth(event.target.value)} />
            {data.departments.length > 0 ? (
              <select aria-label="Department" className="rounded-xl border border-line bg-white px-3 py-2 text-sm" value={departmentId || data.departmentId} onChange={(event) => setDepartmentId(event.target.value)}>
                {data.departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
              </select>
            ) : null}
            <Button onClick={openNew} disabled={noCategory}><Plus size={16} /> Raise change note</Button>
          </>
        }
      />

      {noCategory ? (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          This department has no change note category yet. The team lead adds it with <strong>KPIs → Setup → Add HMI KPI set</strong> (or a KPI that measures closure ratio or closure time for a work category).
        </div>
      ) : null}

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
        <Stat label="Received" value={String(counted.length)} hint="This month, not counting cancelled" icon={FileWarning} />
        <Stat label="Closed" value={ratio === null ? "—" : `${ratio}%`} hint={`${closed.length} of ${counted.length} closed`} tone="emerald" />
        <Stat label="Average days to close" value={averageDays === null ? "—" : String(averageDays)} hint="From received to closed" tone="sky" />
        <Stat label="Overdue" value={String(overdue)} hint="Open past their due date" tone={overdue ? "amber" : "sky"} />
        <Stat label="To verify" value={String(data.awaitingVerificationCount)} hint="Closed, waiting for the retest" tone={data.awaitingVerificationCount ? "amber" : "sky"} />
        <Stat label="First-time right" value={data.firstTimeRightPercent === null ? "—" : `${data.firstTimeRightPercent}%`} hint={data.verifiedCount ? `${data.firstTimeRightCount} of ${data.verifiedCount} verified without a reopen` : "None verified yet"} tone="emerald" />
      </div>

      <Panel title="Change notes this month" action={
        <select aria-label="Show" className="rounded-lg border border-line bg-white px-2 py-1 text-sm" value={filter} onChange={(event) => setFilter(event.target.value as typeof filter)}>
          <option value="all">All</option>
          <option value="open">Open</option>
          <option value="verify">To verify</option>
          <option value="closed">Closed or cancelled</option>
        </select>
      }>
        {notes.length === 0 ? (
          <Empty title="No change notes" body={noCategory ? "Add the change note category first." : "Raise a change note to add it to a member's monthly plan."} />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] text-left text-sm">
              <thead className="text-xs tracking-wide text-muted uppercase">
                <tr>{["Change note", "Assigned to", "Received", "Due", "Status", "Closed", "Raised by", ""].map((heading, index) => <th key={`${heading}${index}`} className="py-2 pr-3">{heading}</th>)}</tr>
              </thead>
              <tbody>
                {notes.map((note) => (
                  <tr key={note.taskId} className="border-t border-line align-top">
                    <td className="py-2 pr-3">
                      <div className="font-semibold">{note.title}</div>
                      {note.description ? <div className="max-w-md text-xs text-muted">{note.description}</div> : null}
                      <div className="mt-1"><Badge value={note.priority} /></div>
                    </td>
                    <td className="py-2 pr-3">{note.userName}</td>
                    <td className="py-2 pr-3 whitespace-nowrap">{shortDate(note.receivedDate)}</td>
                    <td className="py-2 pr-3 whitespace-nowrap">{shortDate(note.dueDate)}</td>
                    <td className="py-2 pr-3">
                      <NoteStatus note={note} />
                      {note.status !== "Completed" && note.status !== "Cancelled" && note.progressPercent > 0 ? <div className="mt-1 text-xs text-muted">{note.progressPercent}% done</div> : null}
                      {note.verifiedByName ? <div className="mt-1 text-xs text-muted">by {note.verifiedByName}</div> : null}
                      {note.reopenCount > 0 ? <div className="mt-1 max-w-[14rem] text-xs text-amber-800" title={note.reopenReason ?? undefined}>Reopened {note.reopenCount}×{note.reopenReason ? `: ${note.reopenReason}` : ""}</div> : null}
                    </td>
                    <td className="py-2 pr-3 whitespace-nowrap">{note.closedDate ? <>{shortDate(note.closedDate)}<div className="text-xs text-muted">{note.daysToClose} {note.daysToClose === 1 ? "day" : "days"}</div></> : "—"}</td>
                    <td className="py-2 pr-3 text-xs text-muted">{note.raisedByName ?? "—"}</td>
                    <td className="py-2 text-right whitespace-nowrap">
                      <div className="inline-flex gap-1">
                        {note.canVerify ? <Button variant="secondary" className="!px-2 !py-1 text-xs" disabled={busy} onClick={() => verify(note)}><CheckCircle2 size={14} /> Verify</Button> : null}
                        {note.canReopen ? <Button variant="ghost" className="!px-2 !py-1 text-xs" disabled={busy} onClick={() => { setFormError(""); setReason(""); setReopening(note); }}><RotateCcw size={14} /> Reopen</Button> : null}
                        {note.canDelete ? <Button variant="ghost" className="!px-2 !py-1 text-xs" aria-label={`Remove ${note.title}`} title="Remove" disabled={busy} onClick={() => setRemoving(note)}><Trash2 size={14} /></Button> : null}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <p className="mt-3 text-xs text-muted">The member closes a change note by marking the goal <strong>Completed</strong> in their monthly plan. Whoever raised it then retests it and either <strong>verifies</strong> it or <strong>reopens</strong> it with the reason, which puts it back in progress. Closure time counts days from received to closed. The member cannot remove a change note raised for them, or change its title, category or dates.{data.emailOn ? " The member is emailed when one is raised, verified or reopened, and whoever raised it is emailed when it is closed." : ""}</p>
      </Panel>

      {data.canManageTesters ? (
        <Panel title="Testers" action={<span className="text-xs text-muted">{testers.length} {testers.length === 1 ? "tester" : "testers"}</span>}>
          <p className="mb-3 text-sm text-muted">Testers can raise change notes into the monthly plans of everyone in {data.departmentName}. Team leads and the Admin can always raise them.</p>
          <ul className="divide-y divide-line">
            {data.members.filter((member) => member.role === "TeamMember").map((member) => (
              <li key={member.id} className="flex items-center justify-between gap-3 py-2">
                <div>
                  <div className="font-semibold">{member.name}</div>
                  <div className="text-xs text-muted">{member.jobTitle ?? "Employee"}</div>
                </div>
                <label className="inline-flex items-center gap-2 text-sm">
                  <input type="checkbox" className="h-4 w-4 accent-[var(--color-brass)]" checked={member.isTester} disabled={busy || !member.canSetTester} onChange={(event) => setTester(member.id, event.target.checked)} />
                  Tester
                </label>
              </li>
            ))}
          </ul>
        </Panel>
      ) : null}

      <Modal open={reopening !== null} title="Reopen change note" onClose={() => setReopening(null)}>
        {reopening ? (
          <form className="space-y-3" onSubmit={reopen}>
            {formError ? <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-800">{formError}</div> : null}
            <p className="text-sm"><strong>{reopening.title}</strong> goes back in progress in {reopening.userName}'s plan{data.emailOn ? `, and ${reopening.userName} is emailed the reason` : ""}.</p>
            <Field label="What failed in the retest?" required>
              <textarea className={inputClass} rows={3} maxLength={1000} value={reason} onChange={(event) => setReason(event.target.value)} autoFocus />
            </Field>
            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="ghost" onClick={() => setReopening(null)}>Cancel</Button>
              <Button type="submit" disabled={busy || !reason.trim()}>{busy ? "Reopening…" : "Reopen"}</Button>
            </div>
          </form>
        ) : null}
      </Modal>

      <ConfirmDialog
        open={removing !== null}
        title="Remove change note"
        body={removing ? `Remove "${removing.title}" from ${removing.userName}'s monthly plan? It will no longer count in the closure KPIs.` : ""}
        confirmLabel="Remove"
        busy={busy}
        onConfirm={remove}
        onClose={() => setRemoving(null)}
      />

      <Modal open={draft !== null} title="Raise change note" onClose={() => setDraft(null)}>
        {draft ? (
          <form className="space-y-3" onSubmit={save}>
            {formError ? <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-800">{formError}</div> : null}
            <Field label="Assign to" required>
              <select className={inputClass} value={draft.userId} onChange={(event) => setDraft({ ...draft, userId: event.target.value })}>
                <option value="">Choose a member…</option>
                {data.members.map((member) => <option key={member.id} value={member.id}>{member.name}{member.role === "TeamLead" ? " (team lead)" : ""}</option>)}
              </select>
            </Field>
            {data.categories.length > 1 ? (
              <Field label="Category" required>
                <select className={inputClass} value={draft.workCategoryId} onChange={(event) => setDraft({ ...draft, workCategoryId: event.target.value })}>
                  <option value="">Choose…</option>
                  {data.categories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}
                </select>
              </Field>
            ) : <p className="text-xs text-muted">Category: <strong>{data.categories[0]?.name}</strong></p>}
            <Field label="Change note" required hint="Number and short title, e.g. HMICN-042 Alarm banner text">
              <input className={inputClass} value={draft.title} maxLength={200} onChange={(event) => setDraft({ ...draft, title: event.target.value })} />
            </Field>
            <Field label="Details" hint="What has to change, where it was found, steps to check.">
              <textarea className={inputClass} rows={3} maxLength={2000} value={draft.description} onChange={(event) => setDraft({ ...draft, description: event.target.value })} />
            </Field>
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label="Received on" required>
                <input className={inputClass} type="date" value={draft.receivedDate} onChange={(event) => {
                  const receivedDate = event.target.value;
                  setDraft({ ...draft, receivedDate, dueDate: receivedDate ? addDays(receivedDate, 2) : draft.dueDate });
                }} />
              </Field>
              <Field label="Due by" hint="Target: closed within 2 days">
                <input className={inputClass} type="date" min={draft.receivedDate} max={draft.receivedDate ? monthEndOf(draft.receivedDate) : undefined} value={draft.dueDate} onChange={(event) => setDraft({ ...draft, dueDate: event.target.value })} />
              </Field>
              <Field label="Priority">
                <select className={inputClass} value={draft.priority} onChange={(event) => setDraft({ ...draft, priority: event.target.value })}>
                  {["Low", "Medium", "High", "Critical"].map((value) => <option key={value} value={value}>{value}</option>)}
                </select>
              </Field>
              <Field label="Estimated hours">
                <input className={inputClass} type="number" min={0} max={200} step={0.5} value={draft.estimatedHours} onChange={(event) => setDraft({ ...draft, estimatedHours: event.target.value })} />
              </Field>
            </div>
            <p className="text-xs text-muted">It is added to the member's monthly plan for the month it was received, even if that plan is locked.{data.emailOn ? " The member is emailed about it." : ""}</p>
            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="ghost" onClick={() => setDraft(null)}>Cancel</Button>
              <Button type="submit" disabled={busy || !draft.userId || !draft.title.trim() || !draft.receivedDate || (!draft.workCategoryId && data.categories.length > 1)}>{busy ? "Adding…" : "Add to plan"}</Button>
            </div>
          </form>
        ) : null}
      </Modal>
    </div>
  );
}
