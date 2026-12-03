import { Suspense, useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Bell, CheckCheck, ChevronRight, ChevronsUpDown, LogOut, Menu, PanelLeftClose, PanelLeftOpen, Plus, Search, X } from "lucide-react";
import { Link, Outlet, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { api } from "../services/api";
import type { Notice } from "../types";
import { Loading } from "../components/ui";
import { label, longDate, todayInput } from "../utils/format";
import { activeNav, navigationFor, type NavTab, type VisibleNavItem } from "./navigation";
import { CommandPalette, useCommands } from "./CommandPalette";

const collapsedKey = "wt_sidebar_collapsed";

function readCollapsed() {
  try {
    return localStorage.getItem(collapsedKey) === "1";
  } catch {
    return false;
  }
}

export function AppLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const [open, setOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(readCollapsed);
  const [menuOpen, setMenuOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [notices, setNotices] = useState<Notice[]>([]);
  const [showNotes, setShowNotes] = useState(false);
  const profileRef = useRef<HTMLDivElement>(null);
  const notesRef = useRef<HTMLDivElement>(null);
  const acknowledged = useRef(new Set<string>());
  const onNoticesPage = isNoticesPath(pathname);
  const unread = notices.filter((notice) => notice.unread).length;
  const canLog = user?.role === "Admin" || user?.role === "TeamLead" || user?.role === "TeamMember";

  function present(items: Notice[], reading: boolean) {
    return items.map((item) => (item.id && (reading || acknowledged.current.has(item.id)) ? { ...item, unread: false } : item));
  }

  async function openNotice(notice: Notice) {
    setShowNotes(false);
    if (notice.id) {
      try {
        await api(`/api/notifications/${notice.id}/read`, { method: "POST" });
        acknowledged.current.add(notice.id);
        setNotices((current) => present(current, onNoticesPage));
      } catch {
        // Keep the unread count when the server did not accept the update.
      }
    }
    if (notice.href && notice.href.startsWith("/") && !notice.href.startsWith("//")) navigate(notice.href);
  }

  async function markAll() {
    try {
      await api("/api/notifications/read-all", { method: "POST" });
      setNotices((current) => {
        for (const item of current) if (item.id) acknowledged.current.add(item.id);
        return present(current, true);
      });
    } catch {
      // Keep the unread count when the server did not accept the update.
    }
  }

  const sections = useMemo(() => navigationFor(user), [user]);
  const visible = useMemo(() => sections.flatMap((section) => section.items), [sections]);
  const current = activeNav(pathname, visible);
  const currentSection = current ? sections.find((section) => section.items.includes(current.item)) : undefined;

  const signOut = useCallback(() => {
    logout();
    navigate("/login");
  }, [logout, navigate]);

  const commands = useCommands(sections, { canLog, signOut });

  useEffect(() => {
    try {
      localStorage.setItem(collapsedKey, collapsed ? "1" : "0");
    } catch {
      // Storage can be blocked; the sidebar still works.
    }
  }, [collapsed]);

  // Close the mobile drawer and pop-ups after moving to another page.
  useEffect(() => {
    setOpen(false);
    setMenuOpen(false);
  }, [pathname]);

  // Ctrl K (or Cmd K) opens the quick search from anywhere.
  useEffect(() => {
    function onKey(event: KeyboardEvent) {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setPaletteOpen((value) => !value);
      }
    }
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, []);

  useEffect(() => {
    if (!user) {
      setNotices([]);
      return;
    }
    let alive = true;
    const load = () => api<Notice[]>("/api/notifications").then((items) => { if (alive) setNotices(present(items, false)); }).catch(() => undefined);
    load();
    const timer = window.setInterval(load, 60000);
    return () => { alive = false; window.clearInterval(timer); };
  }, [user?.id]);

  useEffect(() => {
    if (!user || !onNoticesPage || unread === 0) return;
    const ids = notices.flatMap((notice) => (notice.id && notice.unread ? [notice.id] : []));
    for (const id of ids) acknowledged.current.add(id);
    setNotices((current) => present(current, true));
    api("/api/notifications/read-all", { method: "POST" }).catch(() => {
      for (const id of ids) acknowledged.current.delete(id);
      setNotices((current) => current.map((item) => (item.id && ids.includes(item.id) ? { ...item, unread: true } : item)));
    });
  }, [user?.id, onNoticesPage, unread]);

  useEffect(() => {
    function close(event: MouseEvent) {
      if (!profileRef.current?.contains(event.target as Node)) setMenuOpen(false);
      if (!notesRef.current?.contains(event.target as Node)) setShowNotes(false);
    }
    document.addEventListener("mousedown", close);
    return () => document.removeEventListener("mousedown", close);
  }, []);

  const mobileItems = visible.slice(0, 4);

  return (
    <div className="min-h-screen bg-paper text-ink lg:flex">
      {open ? <button className="fixed inset-0 z-30 animate-fade-in bg-slate-900/40 backdrop-blur-[2px] lg:hidden" onClick={() => setOpen(false)} aria-label="Close menu" /> : null}

      <aside className={`fixed inset-y-0 left-0 z-40 flex w-[272px] flex-col border-r border-line bg-white transition-[width,transform] duration-200 lg:sticky lg:top-0 lg:h-screen lg:translate-x-0 ${collapsed ? "lg:w-[76px]" : "lg:w-[264px]"} ${open ? "translate-x-0 shadow-2xl" : "-translate-x-full"}`}>
        <div className={`flex h-16 shrink-0 items-center gap-2.5 px-4 ${collapsed ? "lg:justify-center lg:px-0" : ""}`}>
          <Link to="/" className="flex min-w-0 items-center gap-2.5" aria-label="WorkTracker home">
            <LogoMark />
            <span className={`min-w-0 ${collapsed ? "lg:hidden" : ""}`}>
              <span className="block font-display text-[17px] leading-none font-extrabold tracking-tight">WorkTracker</span>
              <span className="mt-1 block text-[11px] font-medium text-muted">Engineering workspace</span>
            </span>
          </Link>
          <button className="ml-auto grid h-8 w-8 place-items-center rounded-lg text-muted hover:bg-slate-100 lg:hidden" onClick={() => setOpen(false)} aria-label="Close menu"><X size={18} /></button>
        </div>

        <div className={`px-3 pb-2 ${collapsed ? "lg:px-3" : ""}`}>
          <button
            className={`flex h-10 w-full items-center gap-2 rounded-xl border border-line bg-slate-50/80 px-3 text-sm text-muted transition hover:border-slate-300 hover:bg-white ${collapsed ? "lg:justify-center lg:px-0" : ""}`}
            onClick={() => { setOpen(false); setPaletteOpen(true); }}
            aria-label="Search pages and actions"
            title={collapsed ? "Search (Ctrl K)" : undefined}
          >
            <Search size={16} className="shrink-0" />
            <span className={`flex-1 text-left ${collapsed ? "lg:hidden" : ""}`}>Search…</span>
            <kbd className={`rounded-md border border-line bg-white px-1.5 text-[10px] font-semibold text-slate-500 ${collapsed ? "lg:hidden" : ""}`}>Ctrl K</kbd>
          </button>
        </div>

        <nav className="flex flex-1 flex-col overflow-y-auto px-3 py-2" aria-label="Main">
          {sections.map((section) => (
            <div key={section.id} className="mb-4" role="group" aria-label={section.label}>
              <div className={`px-3 pb-1.5 text-[11px] font-semibold tracking-wider text-slate-400 uppercase ${collapsed ? "lg:sr-only" : ""}`}>{section.label}</div>
              <div className="flex flex-col gap-0.5">
                {section.items.map((item) => (
                  <SidebarItem
                    key={`${section.id}-${item.id}`}
                    item={item}
                    active={current?.item.id === item.id}
                    activeTab={current?.item.id === item.id ? current.tab : null}
                    collapsed={collapsed}
                    unread={hasNoticesTab(item) ? unread : 0}
                  />
                ))}
              </div>
            </div>
          ))}
        </nav>

        <div className="hidden shrink-0 border-t border-line px-3 pt-2 lg:block">
          <button
            className={`flex h-9 w-full items-center gap-2 rounded-lg px-3 text-xs font-medium text-muted hover:bg-slate-100 hover:text-ink ${collapsed ? "justify-center px-0" : ""}`}
            aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"}
            aria-expanded={!collapsed}
            onClick={() => setCollapsed((value) => !value)}
          >
            {collapsed ? <PanelLeftOpen size={16} /> : <><PanelLeftClose size={16} /> Collapse</>}
          </button>
        </div>

        <div ref={profileRef} className="relative shrink-0 p-3">
          {menuOpen ? (
            <div className={`absolute right-3 bottom-full left-3 z-50 mb-1 animate-pop-in rounded-2xl border border-line bg-white p-2 text-sm shadow-[var(--shadow-raised)] ${collapsed ? "lg:right-auto lg:bottom-3 lg:left-full lg:mb-0 lg:ml-2 lg:w-64" : ""}`} role="menu">
              <div className="flex items-center gap-3 rounded-xl bg-slate-50 p-3">
                <Avatar name={user?.name} size="lg" />
                <div className="min-w-0">
                  <div className="truncate font-semibold">{user?.name}</div>
                  <div className="truncate text-xs text-muted">{user?.email}</div>
                </div>
              </div>
              <div className="px-3 py-2 text-xs text-muted">{label(user?.role ?? "")}{user?.departmentName ? ` · ${user.departmentName}` : ""}</div>
              <Link to="/settings" role="menuitem" className="flex h-9 items-center gap-2 rounded-lg px-3 text-ink hover:bg-slate-100">My account</Link>
              <button className="flex h-9 w-full items-center gap-2 rounded-lg px-3 text-left text-rose-600 hover:bg-rose-50" role="menuitem" onClick={signOut}>
                <LogOut size={16} /> Sign out
              </button>
            </div>
          ) : null}
          <button
            className={`flex w-full items-center gap-3 rounded-xl border border-line p-2 text-left transition hover:bg-slate-50 ${collapsed ? "lg:justify-center lg:border-transparent lg:p-1" : ""}`}
            aria-haspopup="menu"
            aria-expanded={menuOpen}
            aria-label="Account menu"
            onClick={() => setMenuOpen((value) => !value)}
            onKeyDown={(event) => { if (event.key === "Escape") setMenuOpen(false); }}
          >
            <Avatar name={user?.name} />
            <span className={`min-w-0 flex-1 ${collapsed ? "lg:hidden" : ""}`}>
              <span className="block truncate text-sm font-semibold">{user?.name}</span>
              <span className="block truncate text-xs text-muted">{label(user?.role ?? "")}</span>
            </span>
            <ChevronsUpDown size={15} className={`text-slate-400 ${collapsed ? "lg:hidden" : ""}`} />
          </button>
        </div>
      </aside>

      <div className="min-w-0 flex-1 overflow-x-clip">
        <header className="sticky top-0 z-20 flex h-16 items-center gap-3 border-b border-line/80 bg-white/80 px-4 backdrop-blur-xl lg:px-8">
          <button className="grid h-9 w-9 place-items-center rounded-xl border border-line bg-white lg:hidden" onClick={() => setOpen(true)} aria-label="Open menu"><Menu size={18} /></button>
          <Breadcrumbs section={currentSection?.label} item={current?.item} tab={current?.tab} />
          <div className="ml-auto flex items-center gap-2">
            <span className="mr-2 hidden text-sm text-muted xl:block">{longDate(todayInput())}</span>
            <button className="grid h-9 w-9 place-items-center rounded-xl border border-line bg-white text-slate-600 hover:bg-slate-50 lg:hidden" onClick={() => setPaletteOpen(true)} aria-label="Search pages and actions"><Search size={17} /></button>
            {canLog ? (
              <Link to="/daily?new=1" className="hidden h-9 items-center gap-1.5 rounded-xl bg-brass px-3 text-sm font-semibold text-white shadow-[0_1px_2px_rgb(79_70_229/0.3)] transition hover:bg-brass-strong sm:inline-flex">
                <Plus size={16} /> Log work
              </Link>
            ) : null}
            <div ref={notesRef} className="relative">
              <button className={`relative grid h-9 w-9 place-items-center rounded-xl border bg-white transition hover:bg-slate-50 ${showNotes ? "border-brass text-brass" : "border-line text-slate-600"}`} onClick={() => setShowNotes((value) => !value)} aria-label={unreadLabel(unread)} aria-expanded={showNotes}>
                <Bell size={17} />
                {unread > 0 ? <span className="absolute -top-1.5 -right-1.5 grid h-5 min-w-5 place-items-center rounded-full bg-rose-500 px-1 text-[10px] font-bold text-white ring-2 ring-white">{cap(unread)}</span> : null}
              </button>
              {showNotes ? (
                <div className="absolute right-0 mt-2 w-[min(22rem,calc(100vw-2rem))] animate-pop-in overflow-hidden rounded-2xl border border-line bg-white shadow-[var(--shadow-raised)]">
                  <div className="flex items-center justify-between gap-2 border-b border-line px-4 py-3">
                    <div className="font-display font-bold">Notifications</div>
                    <div className="flex items-center gap-1">
                      {unread > 0 ? <button className="flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-semibold text-brass hover:bg-brass-soft" onClick={() => markAll()}><CheckCheck size={14} /> Mark all read</button> : null}
                      <button className="grid h-7 w-7 place-items-center rounded-lg text-muted hover:bg-slate-100" onClick={() => setShowNotes(false)} aria-label="Close notifications"><X size={16} /></button>
                    </div>
                  </div>
                  {notices.length === 0 ? (
                    <div className="px-4 py-10 text-center">
                      <span className="mx-auto grid h-11 w-11 place-items-center rounded-2xl bg-emerald-50 text-emerald-600"><CheckCheck size={20} /></span>
                      <div className="mt-2 text-sm font-semibold">You're all caught up</div>
                      <div className="text-xs text-muted">Nothing needs attention.</div>
                    </div>
                  ) : (
                    <div className="max-h-96 divide-y divide-line overflow-y-auto">
                      {notices.map((notice, index) => (
                        <button key={notice.id ?? `${notice.title}-${index}`} className="flex w-full gap-3 px-4 py-3 text-left transition hover:bg-slate-50" onClick={() => openNotice(notice)}>
                          <span className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${notice.unread ? "bg-brass" : "bg-transparent"}`} aria-hidden="true" />
                          <span className="min-w-0">
                            <span className="block text-sm font-semibold">{notice.title}</span>
                            {notice.senderName ? <span className="block text-xs text-muted">From {notice.senderName}</span> : null}
                            <span className="block text-xs text-muted">{notice.message}</span>
                          </span>
                        </button>
                      ))}
                    </div>
                  )}
                </div>
              ) : null}
            </div>
          </div>
        </header>
        <main className="mx-auto max-w-[1440px] animate-fade-in px-4 pt-6 pb-28 lg:px-8 lg:pb-10" key={pathname}>
          {current && current.item.tabs.length > 1 ? (
            <SectionTabs label={current.item.label} tabs={current.item.tabs} active={current.tab} unread={unread} />
          ) : null}
          <Suspense fallback={<Loading label="Loading the page" />}>
            <Outlet />
          </Suspense>
        </main>
      </div>

      <nav className="fixed inset-x-0 bottom-0 z-20 border-t border-line bg-white/90 pb-[env(safe-area-inset-bottom)] backdrop-blur-xl lg:hidden" aria-label="Quick">
        <div className="mx-auto flex max-w-md items-stretch justify-around px-2">
          {mobileItems.map((item) => {
            const active = current?.item.id === item.id;
            return (
              <Link key={item.id} to={item.to} aria-current={active ? "page" : undefined} className={`flex flex-1 flex-col items-center gap-1 py-2 text-[11px] font-semibold ${active ? "text-brass" : "text-slate-500"}`}>
                <span className={`grid h-8 w-12 place-items-center rounded-full transition ${active ? "bg-brass-soft" : ""}`}><item.icon size={19} /></span>
                <span className="max-w-[5rem] truncate">{shortLabel(item.label)}</span>
              </Link>
            );
          })}
          <button className="flex flex-1 flex-col items-center gap-1 py-2 text-[11px] font-semibold text-slate-500" onClick={() => setOpen(true)} aria-label="More pages">
            <span className="grid h-8 w-12 place-items-center rounded-full"><Menu size={19} /></span>
            More
          </button>
        </div>
      </nav>

      {canLog ? (
        <Link to="/daily?new=1" className="fixed right-4 bottom-20 z-20 grid h-14 w-14 place-items-center rounded-2xl bg-gradient-to-br from-indigo-500 to-violet-600 text-white shadow-lg shadow-indigo-500/30 sm:hidden" aria-label="Log work">
          <Plus size={24} />
        </Link>
      ) : null}

      <CommandPalette open={paletteOpen} commands={commands} onClose={() => setPaletteOpen(false)} />
    </div>
  );
}

function LogoMark() {
  return (
    <span className="relative grid h-9 w-9 shrink-0 place-items-center overflow-hidden rounded-xl bg-gradient-to-br from-indigo-500 via-indigo-600 to-violet-600 text-white shadow-md shadow-indigo-500/25">
      <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="M4 7l3.5 10L12 9l4.5 8L20 7" />
      </svg>
    </span>
  );
}

function Avatar({ name, size = "md" }: { name?: string; size?: "md" | "lg" }) {
  const palette = ["from-indigo-500 to-violet-500", "from-sky-500 to-indigo-500", "from-emerald-500 to-teal-500", "from-amber-500 to-orange-500", "from-rose-500 to-pink-500"];
  const pick = palette[(name ?? "").split("").reduce((sum, char) => sum + char.charCodeAt(0), 0) % palette.length];
  return <span className={`grid shrink-0 place-items-center rounded-full bg-gradient-to-br ${pick} font-semibold text-white ${size === "lg" ? "h-10 w-10 text-sm" : "h-8 w-8 text-xs"}`}>{initials(name)}</span>;
}

function SidebarItem({ item, active, activeTab, collapsed, unread }: { item: VisibleNavItem; active: boolean; activeTab: NavTab | null; collapsed: boolean; unread: number }) {
  const name = unread > 0 ? `${item.label}, ${unreadLabel(unread)}` : item.label;
  const showTabs = active && item.tabs.length > 1;
  return (
    <div>
      <Link
        to={item.to}
        title={collapsed ? name : undefined}
        aria-label={name}
        aria-current={active ? "page" : undefined}
        className={`group relative flex h-10 items-center gap-3 rounded-xl px-3 text-sm font-medium transition ${collapsed ? "lg:justify-center lg:px-0" : ""} ${active ? "bg-brass-soft font-semibold text-brass-strong" : "text-slate-600 hover:bg-slate-100 hover:text-ink"}`}
      >
        <item.icon size={18} className={`shrink-0 ${active ? "text-brass" : "text-slate-400 group-hover:text-slate-600"}`} />
        <span className={collapsed ? "lg:sr-only" : "truncate"}>{item.label}</span>
        {unread > 0 ? (
          <>
            <span className={`ml-auto grid h-5 min-w-5 place-items-center rounded-full bg-rose-500 px-1 text-[10px] font-bold text-white ${collapsed ? "lg:hidden" : ""}`}>{cap(unread)}</span>
            <span className={`absolute top-2 right-2 hidden h-2 w-2 rounded-full bg-rose-500 ring-2 ring-white ${collapsed ? "lg:block" : ""}`} aria-hidden="true" />
          </>
        ) : item.tabs.length > 1 && !collapsed ? (
          <ChevronRight size={14} className={`ml-auto text-slate-300 transition ${active ? "rotate-90 text-brass/60" : ""}`} />
        ) : null}
        {collapsed ? <span className="pointer-events-none absolute top-1/2 left-full z-50 ml-3 hidden -translate-y-1/2 rounded-lg bg-ink px-2.5 py-1.5 text-xs font-medium whitespace-nowrap text-white shadow-lg lg:group-hover:block lg:group-focus-visible:block">{name}</span> : null}
      </Link>
      {showTabs ? (
        <div className={`relative mt-0.5 mb-1 ml-[1.35rem] flex flex-col gap-0.5 border-l border-line pl-3 ${collapsed ? "lg:hidden" : ""}`}>
          {item.tabs.map((tab) => {
            const selected = tab === activeTab;
            return (
              <Link
                key={`${tab.to}-${tab.label}`}
                to={tab.to}
                aria-current={selected ? "page" : undefined}
                className={`relative flex h-8 items-center rounded-lg px-2.5 text-[13px] transition ${selected ? "font-semibold text-brass-strong" : "text-slate-500 hover:bg-slate-100 hover:text-ink"}`}
              >
                {selected ? <span className="absolute top-1.5 bottom-1.5 -left-[13px] w-[2px] rounded-full bg-brass" aria-hidden="true" /> : null}
                {tab.label}
              </Link>
            );
          })}
        </div>
      ) : null}
    </div>
  );
}

function Breadcrumbs({ section, item, tab }: { section?: string; item?: VisibleNavItem; tab?: NavTab }) {
  if (!item) return <div className="min-w-0 font-display text-base font-bold">WorkTracker</div>;
  const parts = [section !== item.label ? section : null, item.label, item.tabs.length > 1 && tab && tab.label !== item.label ? tab.label : null].filter(Boolean) as string[];
  return (
    <nav aria-label="Breadcrumb" className="flex min-w-0 items-center gap-1.5 text-sm">
      <item.icon size={17} className="hidden shrink-0 text-brass sm:block" />
      {parts.map((part, index) => (
        <span key={`${part}-${index}`} className="flex min-w-0 items-center gap-1.5">
          {index > 0 ? <ChevronRight size={14} className={`shrink-0 text-slate-300 ${index === 1 ? "hidden sm:block" : ""}`} /> : null}
          <span className={`truncate ${index === parts.length - 1 ? "font-semibold text-ink" : `text-muted ${index === 0 ? "hidden sm:inline" : ""}`}`}>{part}</span>
        </span>
      ))}
    </nav>
  );
}

function isNoticesPath(pathname: string) {
  return pathname === "/my-team/history" || pathname === "/team-notices";
}

function hasNoticesTab(item: VisibleNavItem) {
  return item.tabs.some((tab) => isNoticesPath(tab.to));
}

/** The pages that share one sidebar entry, as pills across the top of the page. */
function SectionTabs({ label, tabs, active, unread }: { label: string; tabs: NavTab[]; active: NavTab; unread: number }) {
  const stripRef = useRef<HTMLElement>(null);
  const activeRef = useRef<HTMLAnchorElement>(null);

  // On narrow screens the strip scrolls sideways. Bring the open tab into view without moving the page.
  useEffect(() => {
    const strip = stripRef.current;
    const tab = activeRef.current;
    if (!strip || !tab) return;
    const left = tab.offsetLeft - strip.offsetLeft;
    const right = left + tab.offsetWidth;
    if (left < strip.scrollLeft) strip.scrollLeft = left - 16;
    else if (right > strip.scrollLeft + strip.clientWidth) strip.scrollLeft = right - strip.clientWidth + 16;
  }, [active]);

  return (
    <nav ref={stripRef} aria-label={`${label} pages`} className="-mx-4 mb-6 overflow-x-auto overflow-y-hidden px-4 [scrollbar-width:none] lg:mx-0 lg:px-0 [&::-webkit-scrollbar]:hidden">
      <div className="inline-flex min-w-max gap-1 rounded-2xl border border-line bg-white p-1 shadow-[var(--shadow-card)]">
        {tabs.map((tab) => {
          const selected = tab === active;
          const showUnread = isNoticesPath(tab.to) && unread > 0;
          return (
            <Link
              key={`${tab.to}-${tab.label}`}
              ref={selected ? activeRef : undefined}
              to={tab.to}
              aria-current={selected ? "page" : undefined}
              className={`flex h-9 items-center gap-2 rounded-xl px-3.5 text-sm font-semibold whitespace-nowrap transition ${selected ? "bg-brass text-white shadow-sm" : "text-slate-500 hover:bg-slate-100 hover:text-ink"}`}
            >
              {tab.label}
              {showUnread ? <span className={`grid h-5 min-w-5 place-items-center rounded-full px-1 text-[10px] font-bold ${selected ? "bg-white text-brass" : "bg-rose-500 text-white"}`} aria-label={unreadLabel(unread)}>{cap(unread)}</span> : null}
            </Link>
          );
        })}
      </div>
    </nav>
  );
}

function shortLabel(text: string) {
  return text.replace(/^My /, "");
}

function cap(count: number) {
  return count > 99 ? "99+" : String(count);
}

function unreadLabel(count: number) {
  if (count <= 0) return "Notifications";
  return count === 1 ? "1 unread notification" : `${cap(count)} unread notifications`;
}

function initials(name?: string) {
  const parts = (name ?? "").trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "•";
  return parts.slice(0, 2).map((part) => part[0]?.toUpperCase() ?? "").join("");
}
