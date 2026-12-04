import type { LucideIcon } from "lucide-react";
import { Building2, CalendarCheck, CalendarClock, ChartColumn, ClipboardList, FolderKanban, LayoutDashboard, Settings, Target, Users } from "lucide-react";
import type { Role } from "../types";
import { hasOverview, hasReports } from "../utils/format";

export type Access = {
  role?: Role | null;
  organizationOverview?: boolean;
  organizationReports?: boolean;
  changeNotes?: boolean;
};

type Gate = {
  /** Roles that see this entry. Ignored when `allow` is set. */
  roles: Role[];
  /** Custom rule, used instead of `roles` (for example organization grants). */
  allow?: (access: Access) => boolean;
};

/** One page inside a sidebar entry. Shown as a tab at the top of the page when an entry has two or more. */
export type NavTab = Gate & {
  to: string;
  label: string;
  /** Also active on deeper paths, such as /team/123 under /team. */
  nest?: boolean;
};

/** One sidebar entry. It opens its first visible tab. */
export type NavItem = Gate & {
  id: string;
  label: string;
  icon: LucideIcon;
  tabs: NavTab[];
};

export type NavSection = {
  id: string;
  label: string;
  items: NavItem[];
};

/** A sidebar entry with only the tabs this person can open. */
export type VisibleNavItem = Omit<NavItem, "tabs"> & { to: string; tabs: NavTab[] };

export type VisibleNavSection = Omit<NavSection, "items"> & { items: VisibleNavItem[] };

const people: Role[] = ["Admin", "TeamLead", "TeamMember"];
const orgOnly = (access: Access) => hasOverview(access) && access.role !== "Admin";
// Attendance outside your own department is open to Admin and CEO only (see AttendanceRules.EnsureDepartment).
const ceoOverview = (access: Access) => access.role === "CEO" && hasOverview(access);

const navigation: NavSection[] = [
  {
    id: "workspace",
    label: "My work",
    items: [
      { id: "dashboard", label: "Dashboard", icon: LayoutDashboard, roles: people, tabs: [{ to: "/", label: "Dashboard", roles: people }] },
      { id: "daily", label: "My Daily Work", icon: CalendarClock, roles: people, tabs: [{ to: "/daily", label: "My Daily Work", roles: people }] },
      { id: "monthly", label: "My Monthly Plan", icon: ClipboardList, roles: people, tabs: [{ to: "/monthly-plan", label: "My Monthly Plan", roles: people }] },
      { id: "my-attendance", label: "My Attendance", icon: CalendarCheck, roles: ["TeamMember"], tabs: [{ to: "/attendance", label: "My Attendance", roles: ["TeamMember"] }] },
    ],
  },
  {
    id: "team",
    label: "Team & reports",
    items: [
      {
        id: "team",
        label: "Team",
        icon: Users,
        roles: people,
        tabs: [
          { to: "/team", label: "Members", nest: true, roles: ["Admin", "TeamLead"] },
          { to: "/my-team", label: "My Team", roles: ["TeamMember"] },
          { to: "/my-team", label: "Manage team", roles: ["TeamLead"] },
          { to: "/team-today", label: "Today", roles: ["Admin"] },
          { to: "/plans", label: "Monthly plan", roles: people },
          { to: "/change-notes", label: "Change notes", roles: people, allow: (access) => access.role === "Admin" || access.role === "TeamLead" || Boolean(access.changeNotes) },
          { to: "/my-team/history", label: "Notices", roles: ["TeamLead"] },
          { to: "/team-notices", label: "Notices", roles: ["Admin"] },
        ],
      },
      {
        id: "projects",
        label: "Projects",
        icon: FolderKanban,
        roles: people,
        tabs: [
          { to: "/projects", label: "Projects", roles: people },
          { to: "/initiatives", label: "R&D initiatives", roles: people },
          { to: "/executive/research", label: "Research portfolio", roles: ["Admin"] },
        ],
      },
      {
        id: "attendance",
        label: "Attendance",
        icon: CalendarCheck,
        roles: ["Admin", "TeamLead", "CEO"],
        allow: (access) => access.role === "Admin" || access.role === "TeamLead" || ceoOverview(access),
        tabs: [
          { to: "/attendance", label: "Register", roles: ["Admin", "TeamLead"] },
          { to: "/attendance", label: "Overview", roles: ["CEO"], allow: ceoOverview },
          { to: "/attendance/reports", label: "Reports", roles: ["Admin", "TeamLead"] },
          { to: "/attendance/reports", label: "Department reports", roles: ["CEO"], allow: ceoOverview },
          { to: "/attendance/holidays", label: "Holiday calendar", roles: ["Admin"] },
          { to: "/attendance/settings", label: "Settings", roles: ["Admin"] },
        ],
      },
      {
        id: "reports",
        label: "Reports",
        icon: ChartColumn,
        roles: ["Admin", "TeamLead", "TeamMember", "CEO"],
        tabs: [
          { to: "/reports/me", label: "My report", roles: people },
          { to: "/reports/team", label: "Department", roles: ["TeamLead"] },
          { to: "/reports/team", label: "Organization", roles: ["Admin"] },
          { to: "/executive/reports", label: "Organization", roles: ["CEO"], allow: (access) => hasReports(access) && access.role !== "Admin" },
        ],
      },
      {
        id: "kpis",
        label: "KPIs",
        icon: Target,
        roles: ["Admin", "TeamLead", "TeamMember", "CEO"],
        tabs: [
          { to: "/kpis", label: "My scorecard", roles: ["TeamLead", "TeamMember"] },
          { to: "/kpis/team", label: "Team scorecards", nest: true, roles: ["TeamLead", "Admin", "CEO"] },
          { to: "/kpis/teams", label: "Team-wise scoring", roles: ["Admin", "CEO"], allow: hasReports },
          { to: "/kpis/setup", label: "Setup", roles: ["TeamLead", "Admin", "CEO"] },
        ],
      },
    ],
  },
  {
    id: "organization",
    label: "Organization",
    items: [
      {
        id: "organization",
        label: "Organization",
        icon: Building2,
        roles: ["Admin", "CEO"],
        allow: hasOverview,
        tabs: [
          { to: "/executive", label: "Overview", roles: ["Admin", "CEO"], allow: hasOverview },
          { to: "/departments", label: "Departments", roles: ["Admin"] },
          { to: "/executive/departments", label: "Departments", nest: true, roles: ["CEO"], allow: orgOnly },
          { to: "/executive/projects", label: "Projects", nest: true, roles: ["CEO"], allow: orgOnly },
          { to: "/executive/plans", label: "Monthly plans", roles: ["CEO"], allow: orgOnly },
          { to: "/executive/risks", label: "Risks and delays", roles: ["Admin", "CEO"], allow: hasOverview },
          { to: "/executive/research", label: "Research portfolio", roles: ["CEO"] },
          { to: "/organization-access", label: "Access", roles: ["Admin"] },
        ],
      },
    ],
  },
  {
    id: "system",
    label: "System",
    items: [
      {
        id: "settings",
        label: "Settings",
        icon: Settings,
        roles: ["Admin", "CEO", "TeamLead", "TeamMember"],
        tabs: [
          { to: "/settings", label: "My account", roles: ["Admin", "CEO", "TeamLead", "TeamMember"] },
          { to: "/settings/reminders", label: "Email reminders", roles: ["Admin"] },
        ],
      },
    ],
  },
];

function sees(gate: Gate, access: Access) {
  return gate.allow ? gate.allow(access) : gate.roles.includes(access.role as Role);
}

export function isNavTabActive(pathname: string, tab: Pick<NavTab, "to" | "nest">) {
  if (pathname === tab.to) return true;
  return Boolean(tab.nest && tab.to !== "/" && pathname.startsWith(`${tab.to}/`));
}

/** The sidebar entry and tab for this address. The longest matching path wins. */
export function activeNav(pathname: string, items: VisibleNavItem[]) {
  let best: { item: VisibleNavItem; tab: NavTab } | null = null;
  for (const item of items) {
    for (const tab of item.tabs) {
      if (!isNavTabActive(pathname, tab)) continue;
      if (!best || tab.to.length > best.tab.to.length) best = { item, tab };
    }
  }
  return best;
}

export function navigationFor(access?: Access | Role | null): VisibleNavSection[] {
  const value: Access = typeof access === "string" || access == null ? { role: access ?? null } : access;
  if (!value.role) return [];
  // The CEO's home is the organization overview, so that section leads.
  const ordered = value.role === "CEO"
    ? [...navigation].sort((a, b) => Number(b.id === "organization") - Number(a.id === "organization"))
    : navigation;
  return ordered
    .map((section) => ({
      ...section,
      items: section.items
        .filter((item) => sees(item, value))
        .map((item) => {
          const tabs = item.tabs.filter((tab) => sees(tab, value));
          return { ...item, tabs, to: tabs[0]?.to ?? "/" };
        })
        .filter((item) => item.tabs.length > 0),
    }))
    .filter((section) => section.items.length > 0);
}
