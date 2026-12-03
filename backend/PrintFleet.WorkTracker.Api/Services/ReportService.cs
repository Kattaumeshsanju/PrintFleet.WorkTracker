using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PrintFleet.WorkTracker.Api.Authentication;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IReportService
{
    Task<MonthlyReportDto> MonthlyAsync(int year, int month, Guid? userId, CancellationToken ct);
    Task<RangeReportDto> RangeAsync(DateOnly from, DateOnly to, Guid? userId, CancellationToken ct);
    Task<TeamReportDto> TeamAsync(int year, int month, bool includeSelf, Guid? departmentId, bool organizationWide, CancellationToken ct);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly IMonthlyWorkService _monthly;
    private readonly IDailyWorkService _daily;
    private readonly IDepartmentAccess _access;

    public ReportService(AppDbContext db, ICurrentUser current, IMonthlyWorkService monthly, IDailyWorkService daily, IDepartmentAccess access)
    {
        _db = db;
        _current = current;
        _monthly = monthly;
        _daily = daily;
        _access = access;
    }

    public async Task<MonthlyReportDto> MonthlyAsync(int year, int month, Guid? userId, CancellationToken ct)
    {
        if (month is < 1 or > 12) throw new AppException("Month must be between 1 and 12.");
        var target = userId is null || userId == Guid.Empty || userId == _current.UserId ? _current.UserId : userId.Value;
        if (target != _current.UserId) await _access.EnsureCanViewDailyAsync(target, ct);

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == target, ct)
            ?? throw new AppException("Employee was not found.", StatusCodes.Status404NotFound);
        var sheet = await _monthly.FindSheetAsync(target, year, month, ct);
        var calendar = await _daily.GetCalendarAsync(year, month, target, ct);
        var tasks = sheet?.Tasks ?? [];
        var counts = UserService.CountTasks(tasks);
        var loggedDays = calendar.Days.Count(x => x.Minutes > 0);
        var actualHours = sheet?.ActualHours ?? 0;

        return new MonthlyReportDto
        {
            Employee = UserMapper.ToDto(user),
            Year = year,
            Month = month,
            SheetStatus = sheet?.Status ?? SheetStatuses.Open,
            PlannedTasks = counts.Total,
            Completed = counts.Completed,
            InProgress = counts.InProgress,
            Blocked = counts.Blocked,
            Cancelled = counts.Cancelled,
            Planned = counts.Planned,
            PlannedHours = counts.PlannedHours,
            ActualHours = actualHours,
            AverageDailyHours = loggedDays == 0 ? 0 : Math.Round(actualHours / loggedDays, 1, MidpointRounding.AwayFromZero),
            CompletionPercent = counts.Completion,
            DaysLogged = loggedDays,
            StatusDistribution = TaskStatuses.All.Select(status => new StatusCountDto
            {
                Status = status,
                Count = tasks.Count(x => x.Status == status)
            }).Where(x => x.Count > 0).ToList(),
            DailyHours = calendar.Days.Select(x => new DailyHoursPointDto
            {
                Date = x.Date,
                Minutes = x.Minutes,
                Submitted = x.Submitted,
                IsWeekend = x.IsWeekend
            }).ToList(),
            Tasks = tasks
        };
    }

    public async Task<RangeReportDto> RangeAsync(DateOnly from, DateOnly to, Guid? userId, CancellationToken ct)
    {
        if (from == default || to == default)
            throw new AppException("Choose a start date and an end date.");
        if (from > to)
            throw new AppException("Start date must be on or before the end date.");

        var target = userId is null || userId == Guid.Empty || userId == _current.UserId ? _current.UserId : userId.Value;
        if (target != _current.UserId) await _access.EnsureCanViewDailyAsync(target, ct);

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == target, ct)
            ?? throw new AppException("Employee was not found.", StatusCodes.Status404NotFound);
        var activities = await ActivitiesInRangeAsync(target, from, to, ct);
        var projects = activities
            .GroupBy(x => string.IsNullOrWhiteSpace(x.ProjectName) ? "No project" : x.ProjectName)
            .Select(group =>
            {
                var minutes = group.Sum(x => x.DurationMinutes);
                return new ProjectSummaryDto
                {
                    ProjectName = group.Key,
                    ActivityCount = group.Count(),
                    TotalMinutes = minutes,
                    TotalHours = WorkMetrics.Hours(minutes)
                };
            })
            .OrderBy(x => x.ProjectName)
            .ToList();
        var totalMinutes = activities.Sum(x => x.DurationMinutes);

        return new RangeReportDto
        {
            Employee = UserMapper.ToDto(user),
            From = from,
            To = to,
            ActivityCount = activities.Count,
            TotalMinutes = totalMinutes,
            TotalHours = WorkMetrics.Hours(totalMinutes),
            Projects = projects,
            Activities = activities
        };
    }

    private async Task<List<DailyEntryDto>> ActivitiesInRangeAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var entries = await _db.DailyWorkEntries.AsNoTracking()
            .Include(x => x.User)
            .Include(x => x.MonthlyTask).ThenInclude(x => x.Project)
            .Where(x => x.UserId == userId && x.WorkDate >= from && x.WorkDate <= to)
            .OrderBy(x => x.WorkDate).ThenBy(x => x.StartTime)
            .ToListAsync(ct);
        return entries.Select(DailyWorkService.MapEntry).ToList();
    }

    public async Task<TeamReportDto> TeamAsync(int year, int month, bool includeSelf, Guid? departmentId, bool organizationWide, CancellationToken ct)
    {
        var viewer = await _access.IsOrganizationViewerAsync(ct);
        var organizationReports = await _access.CanViewOrganizationReportsAsync(ct);
        if (organizationWide)
        {
            if (!organizationReports)
                throw new AppException("You do not have access to organization reports.", StatusCodes.Status403Forbidden);
        }
        else if (!viewer)
            _current.EnsureLead();
        if (month is < 1 or > 12) throw new AppException("Month must be between 1 and 12.");

        var plans = await _monthly.TeamAsync(year, month, null, null, null, null, null, departmentId, ct, organizationWide);
        var rowsSource = plans.Employees.Where(x => includeSelf || x.User.Id != _current.UserId).ToList();
        var showDaily = viewer;
        var userIds = rowsSource.Select(x => x.User.Id).ToArray();
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1);
        var elapsed = showDaily ? ElapsedDays(year, month) : new List<DateOnly>();
        var workCalendar = showDaily ? await WorkCalendarSet.LoadAsync(_db, start, end, ct) : WorkCalendarSet.NoHolidays;
        var loggedMinutes = userIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await _db.DailyWorkEntries.AsNoTracking()
                .Where(x => userIds.Contains(x.UserId) && x.WorkDate >= start && x.WorkDate < end)
                .GroupBy(x => x.UserId)
                .Select(g => new { g.Key, Minutes = g.Sum(x => x.DurationMinutes) })
                .ToDictionaryAsync(x => x.Key, x => x.Minutes, ct);
        var daily = showDaily ? await _db.DailyWorkEntries.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.WorkDate >= start && x.WorkDate < end)
            .GroupBy(x => new { x.UserId, x.WorkDate })
            .Select(g => new { g.Key.UserId, g.Key.WorkDate, Minutes = g.Sum(x => x.DurationMinutes) })
            .ToListAsync(ct) : [];
        var submissions = showDaily ? await _db.DailySubmissions.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.WorkDate >= start && x.WorkDate < end)
            .Select(x => new { x.UserId, x.WorkDate, x.Status, x.DayType })
            .ToListAsync(ct) : [];
        var minutesByUser = daily.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.WorkDate, x => x.Minutes));
        var marksByUser = submissions.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.WorkDate, x => new DayMark(x.Status, x.DayType)));
        var away = showDaily ? await DayMarks.FromAttendanceAsync(_db, userIds, start, end, ct) : [];
        foreach (var ((userId, date), type) in away)
        {
            if (!marksByUser.TryGetValue(userId, out var userMarks)) marksByUser[userId] = userMarks = [];
            userMarks[date] = userMarks.TryGetValue(date, out var found)
                ? found with { DayType = found.DayType ?? type }
                : new DayMark(SubmissionStatuses.Pending, type);
        }

        var rows = rowsSource.Select(x =>
        {
            minutesByUser.TryGetValue(x.User.Id, out var minutes);
            marksByUser.TryGetValue(x.User.Id, out var marks);
            var kpi = ScoreDays(elapsed, minutes, marks, workCalendar, x.User.DepartmentId);
            var actualHours = WorkMetrics.Hours(loggedMinutes.GetValueOrDefault(x.User.Id));
            return new TeamReportRowDto
            {
                UserId = x.User.Id,
                Name = x.User.Name,
                JobTitle = x.User.JobTitle,
                Role = x.User.Role,
                Planned = x.PlannedTasks,
                Completed = x.Completed,
                InProgress = x.InProgress,
                Blocked = x.Blocked,
                Cancelled = x.Cancelled,
                PlannedHours = x.PlannedHours,
                ActualHours = actualHours,
                CompletionPercent = x.CompletionPercent,
                AvailableDays = kpi.Available,
                DaysLogged = kpi.Logged,
                DaysSubmitted = kpi.Submitted,
                MissingDays = kpi.Missing,
                LowHourDays = kpi.Low,
                LeaveDays = kpi.Leave,
                HolidayDays = kpi.Holiday,
                HoursAttainment = Rate(actualHours, x.PlannedHours),
                UtilizationPercent = Rate(actualHours, kpi.Available * ExpectedHoursPerDay),
                UpdateCompliance = Rate(kpi.Submitted, kpi.Available)
            };
        }).OrderBy(x => x.Name).ToList();

        var allTasks = rowsSource.SelectMany(x => x.Tasks).ToList();
        var completed = rows.Sum(x => x.Completed);
        var planned = rows.Sum(x => x.Planned);
        var plannedHours = rows.Sum(x => x.PlannedHours);
        var actualHours = rows.Sum(x => x.ActualHours);
        var availableDays = rows.Sum(x => x.AvailableDays);
        var blocked = rows.Sum(x => x.Blocked);
        return new TeamReportDto
        {
            Year = year,
            Month = month,
            IncludesSelf = includeSelf,
            IncludesDailyMetrics = showDaily,
            PlannedTasks = planned,
            CompletedTasks = completed,
            PlannedHours = plannedHours,
            ActualHours = actualHours,
            CompletionPercent = WorkRecords.PlanCompletion(allTasks.Select(x => (x.Status, x.ProgressPercent, x.EstimatedHours))) ?? 0,
            AvailableDays = availableDays,
            DaysLogged = rows.Sum(x => x.DaysLogged),
            MissingDays = rows.Sum(x => x.MissingDays),
            LowHourDays = rows.Sum(x => x.LowHourDays),
            LeaveDays = rows.Sum(x => x.LeaveDays),
            HolidayDays = rows.Sum(x => x.HolidayDays),
            BlockedTasks = blocked,
            HoursAttainment = Rate(actualHours, plannedHours),
            UtilizationPercent = Rate(actualHours, availableDays * ExpectedHoursPerDay),
            UpdateCompliance = Rate(rows.Sum(x => x.DaysSubmitted), availableDays),
            BlockedPercent = Rate(blocked, planned),
            ExpectedHoursPerDay = ExpectedHoursPerDay,
            Rows = rows,
            StatusDistribution = TaskStatuses.All.Select(status => new StatusCountDto
            {
                Status = status,
                Count = allTasks.Count(x => x.Status == status)
            }).Where(x => x.Count > 0).ToList()
        };
    }

    public static string MonthName(int year, int month)
        => new DateOnly(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    internal const decimal ExpectedHoursPerDay = 8m;
    private const int LowHoursMinutes = 360;

    internal static List<DateOnly> ElapsedDays(int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        var last = start.AddMonths(1).AddDays(-1);
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (start > today) return [];
        if (today < last) last = today;
        var days = new List<DateOnly>();
        for (var date = start; date <= last; date = date.AddDays(1)) days.Add(date);
        return days;
    }

    internal readonly record struct DayScore(int Available, int Logged, int Submitted, int Missing, int Low, int Leave, int Holiday);

    /// <summary>
    /// Scores the elapsed days of a month for one person. Every day is expected unless the person marked it
    /// Week off, Leave or Holiday, or it is on the Holiday Calendar.
    /// </summary>
    internal static DayScore ScoreDays(IReadOnlyList<DateOnly> days, IReadOnlyDictionary<DateOnly, int>? minutes, IReadOnlyDictionary<DateOnly, DayMark>? marks,
        WorkCalendarSet calendar, Guid? departmentId)
    {
        var available = 0;
        var logged = 0;
        var submitted = 0;
        var missing = 0;
        var low = 0;
        var leave = 0;
        var holiday = 0;
        foreach (var date in days)
        {
            DayMark? mark = null;
            if (marks is not null && marks.TryGetValue(date, out var found)) mark = found;
            var dayType = mark?.DayType ?? (calendar.IsHoliday(departmentId, date) ? DayTypes.Holiday : null);
            if (dayType == DayTypes.WeekOff) continue;
            if (dayType == DayTypes.Holiday) { holiday++; continue; }
            if (dayType == DayTypes.Leave) { leave++; continue; }
            available++;
            var worked = minutes is not null && minutes.TryGetValue(date, out var value) ? value : 0;
            if (worked == 0) missing++;
            else
            {
                logged++;
                if (worked < LowHoursMinutes) low++;
            }
            if (mark?.Status == SubmissionStatuses.Submitted) submitted++;
        }
        return new DayScore(available, logged, submitted, missing, low, leave, holiday);
    }

    internal sealed record DayMark(string Status, string? DayType);

    private static decimal Rate(decimal part, decimal whole)
        => whole == 0 ? 0 : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

    private static decimal Rate(int part, int whole) => Rate(part, (decimal)whole);
}
