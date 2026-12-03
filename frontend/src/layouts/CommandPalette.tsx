import { useEffect, useMemo, useRef, useState } from "react";
import type { LucideIcon } from "lucide-react";
import { ArrowRight, CornerDownLeft, LogOut, Plus, Search } from "lucide-react";
import { useNavigate } from "react-router-dom";
import type { VisibleNavSection } from "./navigation";

export type Command = {
  id: string;
  label: string;
  group: string;
  icon: LucideIcon;
  hint?: string;
  keywords?: string;
  run: () => void;
};

/** Every page this person can open, plus a few actions, as one searchable list. */
export function useCommands(sections: VisibleNavSection[], options: { canLog: boolean; signOut: () => void }) {
  const navigate = useNavigate();
  return useMemo(() => {
    const seen = new Set<string>();
    const pages: Command[] = [];
    for (const section of sections) {
      for (const item of section.items) {
        for (const tab of item.tabs) {
          if (seen.has(tab.to)) continue;
          seen.add(tab.to);
          const name = item.tabs.length > 1 && tab.label !== item.label ? `${item.label} › ${tab.label}` : item.label;
          pages.push({ id: `page:${tab.to}`, label: name, group: "Go to", icon: item.icon, hint: section.label, keywords: `${section.label} ${item.label} ${tab.label} ${tab.to}`, run: () => navigate(tab.to) });
        }
      }
    }
    const actions: Command[] = [];
    if (options.canLog) {
      actions.push({ id: "action:log", label: "Log work for today", group: "Actions", icon: Plus, keywords: "add entry time daily new", run: () => navigate("/daily?new=1") });
    }
    actions.push({ id: "action:signout", label: "Sign out", group: "Actions", icon: LogOut, keywords: "logout exit", run: options.signOut });
    return [...actions, ...pages];
  }, [sections, options.canLog, options.signOut, navigate]);
}

function score(command: Command, query: string) {
  if (!query) return 1;
  const text = `${command.label} ${command.keywords ?? ""}`.toLowerCase();
  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  if (!words.every((word) => text.includes(word))) return 0;
  return command.label.toLowerCase().startsWith(words[0]) ? 3 : 2;
}

export function CommandPalette({ open, commands, onClose }: { open: boolean; commands: Command[]; onClose: () => void }) {
  const [query, setQuery] = useState("");
  const [index, setIndex] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);
  const listRef = useRef<HTMLDivElement>(null);

  const results = useMemo(() => commands
    .map((command) => ({ command, rank: score(command, query.trim()) }))
    .filter((row) => row.rank > 0)
    .sort((a, b) => b.rank - a.rank)
    .map((row) => row.command), [commands, query]);

  useEffect(() => {
    if (!open) return;
    setQuery("");
    setIndex(0);
    window.setTimeout(() => inputRef.current?.focus(), 0);
  }, [open]);

  useEffect(() => setIndex(0), [query]);

  useEffect(() => {
    listRef.current?.querySelector(`[data-index="${index}"]`)?.scrollIntoView({ block: "nearest" });
  }, [index]);

  if (!open) return null;

  function run(command: Command | undefined) {
    if (!command) return;
    onClose();
    command.run();
  }

  const groups = results.reduce<Record<string, Command[]>>((all, command) => {
    (all[command.group] ??= []).push(command);
    return all;
  }, {});
  let position = -1;

  return (
    <div className="fixed inset-0 z-[70] flex animate-fade-in items-start justify-center bg-slate-900/40 p-4 pt-[12vh] backdrop-blur-sm" onMouseDown={onClose}>
      <div className="w-full max-w-xl animate-pop-in overflow-hidden rounded-2xl border border-line bg-white shadow-[var(--shadow-raised)]" role="dialog" aria-modal="true" aria-label="Search pages and actions" onMouseDown={(event) => event.stopPropagation()}>
        <div className="flex items-center gap-3 border-b border-line px-4">
          <Search size={18} className="shrink-0 text-muted" />
          <input
            ref={inputRef}
            className="h-14 w-full bg-transparent text-[15px] outline-none focus-visible:outline-none placeholder:text-slate-400"
            placeholder="Search pages and actions…"
            value={query}
            role="combobox"
            aria-expanded="true"
            aria-controls="command-list"
            aria-activedescendant={results[index] ? `command-${index}` : undefined}
            onChange={(event) => setQuery(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === "ArrowDown") { event.preventDefault(); setIndex((value) => Math.min(results.length - 1, value + 1)); }
              else if (event.key === "ArrowUp") { event.preventDefault(); setIndex((value) => Math.max(0, value - 1)); }
              else if (event.key === "Enter") { event.preventDefault(); run(results[index]); }
              else if (event.key === "Escape") { event.preventDefault(); onClose(); }
            }}
          />
          <kbd className="hidden rounded-md border border-line px-1.5 py-0.5 text-[11px] font-medium text-muted sm:block">Esc</kbd>
        </div>
        <div ref={listRef} id="command-list" role="listbox" className="max-h-[50vh] overflow-y-auto p-2">
          {results.length === 0 ? <div className="px-3 py-10 text-center text-sm text-muted">No page or action matches “{query}”.</div> : null}
          {Object.entries(groups).map(([group, items]) => (
            <div key={group} className="mb-1">
              <div className="px-3 pt-2 pb-1 text-[11px] font-semibold tracking-wider text-muted uppercase">{group}</div>
              {items.map((command) => {
                position += 1;
                const at = position;
                const active = at === index;
                return (
                  <button
                    key={command.id}
                    id={`command-${at}`}
                    data-index={at}
                    role="option"
                    aria-selected={active}
                    className={`flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left text-sm transition ${active ? "bg-brass-soft text-brass-strong" : "text-ink hover:bg-slate-50"}`}
                    onMouseMove={() => setIndex(at)}
                    onClick={() => run(command)}
                  >
                    <span className={`grid h-8 w-8 shrink-0 place-items-center rounded-lg ${active ? "bg-white text-brass shadow-sm" : "bg-slate-100 text-slate-500"}`}><command.icon size={16} /></span>
                    <span className="min-w-0 flex-1 truncate font-medium">{command.label}</span>
                    {command.hint ? <span className="hidden text-xs text-muted sm:block">{command.hint}</span> : null}
                    {active ? <ArrowRight size={15} className="shrink-0" /> : null}
                  </button>
                );
              })}
            </div>
          ))}
        </div>
        <div className="flex items-center gap-4 border-t border-line bg-slate-50/70 px-4 py-2 text-[11px] text-muted">
          <span className="flex items-center gap-1"><kbd className="rounded border border-line bg-white px-1">↑</kbd><kbd className="rounded border border-line bg-white px-1">↓</kbd> move</span>
          <span className="flex items-center gap-1"><kbd className="grid place-items-center rounded border border-line bg-white px-1"><CornerDownLeft size={10} /></kbd> open</span>
          <span className="ml-auto">Tip: press Ctrl K anywhere</span>
        </div>
      </div>
    </div>
  );
}
