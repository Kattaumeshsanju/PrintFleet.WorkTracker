export type Role = "Admin" | "CEO" | "TeamLead" | "TeamMember";

export type Department = {
  id: string;
  name: string;
  isActive: boolean;
  teamLeadId: string | null;
  teamLeadName: string | null;
  memberCount: number;
  activeProjectCount: number;
};

export type User = {
  id: string;
  departmentId: string | null;
  departmentName: string | null;
  name: string;
  email: string;
  role: Role;
  jobTitle: string | null;
  isActive: boolean;
  createdAt: string;
  organizationOverview?: boolean;
  organizationReports?: boolean;
  changeNotes?: boolean;
};

export type OrganizationPerson = {
  id: string;
  name: string;
  email: string;
  departmentName: string | null;
  role: Role;
  jobTitle: string | null;
  isActive: boolean;
  overview: boolean;
  reports: boolean;
  grantsEditable: boolean;
  statusEditable: boolean;
};

export type CeoInvitation = {
  id: string;
  name: string;
  email: string;
  jobTitle: string | null;
  activateOnAccept: boolean;
  expiresAt: string;
};

export type OrganizationAccess = {
  people: OrganizationPerson[];
  invitations: CeoInvitation[];
};

export type Project = {
  id: string;
  name: string;
  code: string;
  description: string | null;
  startDate: string | null;
  endDate: string | null;
  status: string;
  priority: string;
  ownerId: string | null;
  ownerName: string | null;
  departmentId: string | null;
  departmentName: string | null;
  workCategoryId: string | null;
  workCategoryName: string | null;
  createdAt: string;
};

export type MonthlyTask = {
  id: string;
  monthlyWorkSheetId: string;
  projectId: string | null;
  projectName: string | null;
  projectCode: string | null;
  workCategoryId: string | null;
  workCategoryName: string | null;
  initiativeId: string | null;
  initiativeNumber: string | null;
  initiativeTitle: string | null;
  title: string;
  description: string | null;
  priority: string;
  plannedStartDate: string;
  plannedEndDate: string;
  actualStartDate: string | null;
  actualEndDate: string | null;
  estimatedHours: number;
  actualHours: number;
  progressPercent: number;
  status: string;
  remarks: string | null;
  overdue: boolean;
  isChangeNote: boolean;
  createdBy: string;
  verified: boolean;
  reopenCount: number;
  reopenReason?: string | null;
  createdAt: string;
  updatedAt: string;
};

export type MonthlySheet = {
  id: string;
  userId: string;
  userName: string;
  jobTitle: string | null;
  departmentName: string | null;
  year: number;
  month: number;
  status: string;
  lockedAt: string | null;
  plannedTasks: number;
  completed: number;
  inProgress: number;
  blocked: number;
  cancelled: number;
  planned: number;
  plannedHours: number;
  actualHours: number;
  completionPercent: number;
  tasks: MonthlyTask[];
};

export type DailyEntry = {
  id: string;
  userId: string;
  userName: string;
  monthlyTaskId: string;
  monthlyTaskTitle: string;
  projectId: string | null;
  projectName: string | null;
  workDate: string;
  startTime: string;
  endTime: string;
  durationMinutes: number;
  description: string;
  status: string;
  remarks: string | null;
};

export type DayView = {
  date: string;
  userId: string;
  userName: string;
  jobTitle: string | null;
  totalMinutes: number;
  submissionStatus: string;
  submittedAt: string | null;
  monthLocked: boolean;
  canEdit: boolean;
  dayType: string | null;
  entries: DailyEntry[];
};

export type MonthProgress = {
  plannedTasks: number;
  completed: number;
  inProgress: number;
  blocked: number;
  cancelled: number;
  planned: number;
  plannedHours: number;
  actualHours: number;
  completionPercent: number;
};

export type Notice = {
  id?: string | null;
  severity: "info" | "warning" | "critical" | string;
  title: string;
  message: string;
  href: string | null;
  unread?: boolean;
  senderName?: string | null;
  createdAt?: string | null;
};

export type MyDashboard = {
  date: string;
  todayMinutes: number;
  tasksCompleted: number;
  tasksInProgress: number;
  dailyUpdateStatus: string;
  monthLocked: boolean;
  today: DayView;
  month: MonthProgress;
  upcomingTasks: MonthlyTask[];
  notifications: Notice[];
};

export type TeamMemberDay = {
  userId: string;
  name: string;
  jobTitle: string | null;
  role: Role;
  updateStatus: string;
  totalMinutes: number;
  currentActivity: string | null;
  currentTask: string | null;
  currentStart: string | null;
  currentEnd: string | null;
  currentStatus: string | null;
  entries: DailyEntry[];
};

export type TeamDashboard = {
  date: string;
  memberCount: number;
  updatedToday: number;
  totalMinutesToday: number;
  openTasks: number;
  completedThisMonth: number;
  blockedTasks: number;
  members: TeamMemberDay[];
  notifications: Notice[];
};

export type CalendarDay = {
  date: string;
  minutes: number;
  entryCount: number;
  submitted: boolean;
  isWeekend: boolean;
  missing: boolean;
  lowHours: boolean;
  dayType: string | null;
};

export type CalendarMonth = {
  year: number;
  month: number;
  userId: string;
  userName: string;
  monthLocked: boolean;
  days: CalendarDay[];
};

export type StatusCount = { status: string; count: number };
export type DailyHoursPoint = { date: string; minutes: number; submitted: boolean; isWeekend: boolean };

export type MonthlyReport = {
  employee: User;
  year: number;
  month: number;
  sheetStatus: string;
  plannedTasks: number;
  completed: number;
  inProgress: number;
  blocked: number;
  cancelled: number;
  planned: number;
  plannedHours: number;
  actualHours: number;
  averageDailyHours: number;
  completionPercent: number;
  daysLogged: number;
  statusDistribution: StatusCount[];
  dailyHours: DailyHoursPoint[];
  tasks: MonthlyTask[];
};

export type TeamReportRow = {
  userId: string;
  name: string;
  jobTitle: string | null;
  role: Role;
  planned: number;
  completed: number;
  inProgress: number;
  blocked: number;
  cancelled: number;
  plannedHours: number;
  actualHours: number;
  completionPercent: number;
  availableDays: number;
  daysLogged: number;
  daysSubmitted: number;
  missingDays: number;
  lowHourDays: number;
  leaveDays: number;
  holidayDays: number;
  hoursAttainment: number;
  utilizationPercent: number;
  updateCompliance: number;
};

export type TeamReport = {
  year: number;
  month: number;
  includesSelf: boolean;
  includesDailyMetrics: boolean;
  plannedTasks: number;
  completedTasks: number;
  plannedHours: number;
  actualHours: number;
  completionPercent: number;
  availableDays: number;
  daysLogged: number;
  missingDays: number;
  lowHourDays: number;
  leaveDays: number;
  holidayDays: number;
  blockedTasks: number;
  hoursAttainment: number;
  utilizationPercent: number;
  updateCompliance: number;
  blockedPercent: number;
  expectedHoursPerDay: number;
  rows: TeamReportRow[];
  statusDistribution: StatusCount[];
};

export type EmployeeOverview = {
  user: User;
  year: number;
  month: number;
  sheetStatus: string;
  sheetId: string | null;
  plannedTasks: number;
  completed: number;
  inProgress: number;
  blocked: number;
  cancelled: number;
  planned: number;
  plannedHours: number;
  actualHours: number;
  completionPercent: number;
  tasks: MonthlyTask[];
  recentEntries: DailyEntry[];
  hoursByDay: CalendarDay[];
  completedWork: MonthlyTask[];
  blockedWork: MonthlyTask[];
  remarks: string[];
};

export type DepartmentPlan = {
  id: string;
  departmentId: string;
  departmentName: string;
  year: number;
  month: number;
  status: string;
  summary: string | null;
  risks: string | null;
  comments: string | null;
};

export type TeamPlans = {
  year: number;
  month: number;
  departmentPlans: DepartmentPlan[];
  employees: EmployeeOverview[];
};

export type GoalAlert = {
  taskId: string;
  title: string;
  userId: string;
  employee: string;
  departmentId: string | null;
  department: string;
  projectId: string | null;
  project: string | null;
  due: string;
  status: string;
  remarks: string | null;
};

export type OrganizationDashboard = {
  year: number;
  month: number;
  departmentCount: number;
  activeProjectCount: number;
  plannedGoals: number;
  completedGoals: number;
  completionPercent: number;
  overdueGoals: number;
  blockedGoals: number;
  inProgressGoals: number;
  cancelledGoals: number;
  projectsAtRisk: number;
  hasGoals: boolean;
  previousCompletionPercent: number | null;
  completionChange: number | null;
  staleProgressDays: number;
  generatedAt: string;
  progressRule: string;
  departments: {
    departmentId: string;
    name: string;
    isActive: boolean;
    teamLeadName: string | null;
    activeProjects: number;
    plannedGoals: number;
    completedGoals: number;
    inProgressGoals: number;
    cancelledGoals: number;
    blockedGoals: number;
    overdueGoals: number;
    hasGoals: boolean;
    hasMonthlyPlan: boolean;
    completionPercent: number;
  }[];
  projects: {
    projectId: string;
    name: string;
    departmentId: string | null;
    departmentName: string | null;
    ownerName: string | null;
    status: string;
    priority: string;
    startDate: string | null;
    endDate: string | null;
    progressPercent: number;
    hasGoals: boolean;
    atRisk: boolean;
    riskSummary: string | null;
    plannedGoals: number;
    completedGoals: number;
    inProgressGoals: number;
    blockedGoals: number;
    overdueGoals: number;
  }[];
  overdue: GoalAlert[];
  upcoming: GoalAlert[];
  blockers: GoalAlert[];
  workload: { userId: string; name: string; department: string | null; goals: number; completed: number; blocked: number }[];
  trend: { year: number; month: number; plannedGoals: number; completedGoals: number; completionPercent: number }[];
  plans: DepartmentPlan[];
  risks: ExecutiveRisk[];
};

export type ExecutiveRisk = {
  kind: string;
  severity: string;
  title: string;
  departmentId: string | null;
  department: string | null;
  projectId: string | null;
  project: string | null;
  userId: string | null;
  due: string | null;
  status: string | null;
  summary: string | null;
};

export type AuditLog = {
  id: number;
  userId: string | null;
  userName: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  details: string | null;
  createdAt: string;
};

export type Paged<T> = { items: T[]; total: number; page: number; pageSize: number };

export type WorkCategory = {
  id: string;
  departmentId: string;
  departmentName: string;
  name: string;
  description: string | null;
  isActive: boolean;
  displayOrder: number;
  createdByName: string | null;
  createdAt: string;
};

export type Initiative = {
  id: string;
  number: string;
  title: string;
  description: string | null;
  departmentId: string;
  departmentName: string;
  workCategoryId: string | null;
  workCategoryName: string | null;
  projectId: string | null;
  projectName: string | null;
  status: string;
  priority: string;
  ownerId: string | null;
  ownerName: string | null;
  collaborators: { id: string; name: string }[];
  targetStart: string | null;
  targetEnd: string | null;
  remarks: string | null;
  researchObjective: string | null;
  hypothesis: string | null;
  researchStage: string | null;
  successCriteria: string | null;
  experimentPlan: string | null;
  conclusion: string | null;
  canEdit: boolean;
  canRecord: boolean;
  updatedAt: string;
  milestones: Milestone[];
  records: ResearchRecord[];
};

export type Milestone = {
  id: string;
  title: string;
  description: string | null;
  ownerId: string | null;
  ownerName: string | null;
  targetDate: string | null;
  status: string;
  completedOn: string | null;
};

export type ResearchRecord = {
  id: string;
  title: string;
  recordedOn: string;
  objective: string | null;
  method: string | null;
  findings: string | null;
  outcome: string | null;
  evidenceLinks: string | null;
  nextSteps: string | null;
  createdByName: string | null;
  createdAt: string;
};

export type ResearchPortfolio = {
  activeInitiatives: number;
  onHold: number;
  completedInPeriod: number;
  milestonesDue: number;
  milestonesOverdue: number;
  progressRule: string;
  byStatus: { name: string; count: number }[];
  byStage: { name: string; count: number }[];
  byPriority: { name: string; count: number }[];
  categories: { departmentId: string; departmentName: string; categoryId: string; categoryName: string; counted: number; completed: number; completionPercent: number | null }[];
  deadlines: Initiative[];
  outcomes: ResearchRecord[];
};

export type LoginResponse = { token: string; expiresAt: string; user: User };

export type TeamPerson = {
  id: string;
  name: string;
  email: string;
  jobTitle: string | null;
  role: Role;
  isActive: boolean;
  departmentName: string | null;
  departmentId: string | null;
};

export type TeamInvite = {
  id: string;
  name: string;
  email: string;
  jobTitle: string | null;
  status: string;
  expiresAt: string;
};

export type MyTeam = {
  departmentId: string;
  departmentName: string;
  teamLeadName: string | null;
  activeMembers: number;
  pendingInvitations: number;
  activeProjects: number;
  canManage: boolean;
  members: TeamPerson[];
  invitations: TeamInvite[];
  projects: { id: string; name: string }[];
};

export type TeamNotice = {
  id: string;
  title: string;
  body: string;
  category: string;
  senderName: string;
  createdAt: string;
  recipientCount: number;
  channel: string;
  status: string;
  failedRecipients: string[];
  canRetry: boolean;
};

export type KpiMeasure = "PlanCompletion" | "ScheduleAdherence" | "TaskCompletion" | "OnTimeDelivery" | "ClosureRatio" | "ClosureDays" | "HoursAttainment" | "Utilization" | "UpdateCompliance" | "Rating";
export type KpiUnit = "Percent" | "Rating" | "Days";
export type KpiAppliesTo = "Everyone" | "TeamMember" | "TeamLead";

export type KpiDefinition = {
  id: string;
  departmentId: string | null;
  departmentName: string;
  workCategoryId?: string | null;
  workCategoryName?: string | null;
  lowerIsBetter: boolean;
  name: string;
  description?: string | null;
  measure: KpiMeasure;
  unit: KpiUnit;
  appliesTo: KpiAppliesTo;
  target: number;
  weight: number;
  displayOrder: number;
  canEdit: boolean;
};

export type KpiSetup = {
  kpis: KpiDefinition[];
  departments: { id: string; name: string; categories: { id: string; name: string }[] }[];
  canManageOrganization: boolean;
};

export type KpiScoreItem = {
  kpiId: string;
  name: string;
  description?: string | null;
  measure: KpiMeasure;
  unit: KpiUnit;
  organizationWide: boolean;
  lowerIsBetter: boolean;
  workCategoryName?: string | null;
  target: number;
  weight: number;
  actual: number | null;
  achievement: number | null;
  starRating: number | null;
  basis?: string | null;
  comment?: string | null;
  ratedByName?: string | null;
  ratedAt?: string | null;
};

export type KpiScorecard = {
  userId: string;
  name: string;
  jobTitle?: string | null;
  /** "Team" on a whole-team combined scorecard. */
  role: Role | "Team";
  departmentName?: string | null;
  year: number;
  month: number;
  score: number | null;
  band: string | null;
  starRating: number | null;
  weightTotal: number;
  ratingsDue: number;
  ratingsGiven: number;
  canRate: boolean;
  items: KpiScoreItem[];
};

export type KpiTeam = {
  year: number;
  month: number;
  averageScore: number | null;
  averageStarRating: number | null;
  rows: KpiScorecard[];
  /** The whole team's KPIs from everyone's data added together; only when one department is shown. */
  combined: KpiScorecard | null;
  /** Everyone counted in the combined view, the person looking included. */
  combinedMembers: KpiPersonScore[];
};

export type KpiDepartmentItem = {
  kpiId: string;
  name: string;
  unit: KpiUnit;
  organizationWide: boolean;
  target: number;
  weight: number;
  averageActual: number | null;
  averageAchievement: number | null;
  starRating: number | null;
  withData: number;
  appliesTo: number;
};

export type KpiPersonScore = {
  userId: string;
  name: string;
  jobTitle: string | null;
  role: string;
  score: number | null;
  starRating: number | null;
  band: string | null;
  ratingsDue: number;
  ratingsGiven: number;
};

export type KpiDepartmentScore = {
  departmentId: string;
  departmentName: string;
  rank: number | null;
  teamLeads: string[];
  people: number;
  scored: number;
  averageScore: number | null;
  starRating: number | null;
  band: string | null;
  highestScore: number | null;
  lowestScore: number | null;
  meetsOrBetter: number;
  needAttention: number;
  ratingsDue: number;
  ratingsGiven: number;
  kpis: KpiDepartmentItem[];
  members: KpiPersonScore[];
  combined: KpiScorecard | null;
};

export type KpiOrganization = {
  year: number;
  month: number;
  averageScore: number | null;
  averageStarRating: number | null;
  band: string | null;
  people: number;
  scored: number;
  departments: KpiDepartmentScore[];
};

export type ChangeNote = {
  taskId: string;
  userId: string;
  userName: string;
  categoryName: string;
  title: string;
  description?: string | null;
  priority: string;
  receivedDate: string;
  dueDate: string;
  closedDate?: string | null;
  status: string;
  progressPercent: number;
  daysToClose?: number | null;
  overdue: boolean;
  raisedByName?: string | null;
  raisedAt: string;
  verification: "Open" | "AwaitingVerification" | "Verified" | "Cancelled";
  verifiedByName?: string | null;
  verifiedAt?: string | null;
  reopenCount: number;
  reopenReason?: string | null;
  reopenedAt?: string | null;
  canVerify: boolean;
  canReopen: boolean;
  canDelete: boolean;
};

export type ChangeNotes = {
  year: number;
  month: number;
  departmentId: string;
  departmentName: string;
  departments: { id: string; name: string }[];
  canManageTesters: boolean;
  categories: { id: string; name: string }[];
  members: { id: string; name: string; role: Role; jobTitle?: string | null; isTester: boolean; canSetTester: boolean }[];
  notes: ChangeNote[];
  firstTimeRightPercent: number | null;
  verifiedCount: number;
  firstTimeRightCount: number;
  awaitingVerificationCount: number;
  emailOn: boolean;
};
