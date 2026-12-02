using Microsoft.EntityFrameworkCore;
using PrintFleet.WorkTracker.Api.Data;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>
/// The company work calendar. Every day is a working day except Holiday Calendar dates (for everyone, or for one
/// department). There is no department-wide weekly off: each person marks their own week off as a day type
/// (DayTypes.WeekOff on My Daily Work, or WeeklyOff in attendance). The daily reminder, calendar, reports,
/// exports, notifications and attendance all ask this one place.
/// </summary>
public sealed class WorkCalendarSet
{
    private readonly HashSet<DateOnly> _companyHolidays = [];
    private readonly HashSet<(Guid DepartmentId, DateOnly Date)> _departmentHolidays = [];

    public WorkCalendarSet(IEnumerable<(DateOnly Date, Guid? DepartmentId)> holidays)
    {
        foreach (var (date, departmentId) in holidays)
        {
            if (departmentId is Guid id) _departmentHolidays.Add((id, date));
            else _companyHolidays.Add(date);
        }
    }

    public static WorkCalendarSet NoHolidays { get; } = new([]);

    /// <summary>A date on the Holiday Calendar for everyone or for this department.</summary>
    public bool IsHoliday(Guid? departmentId, DateOnly date)
        => _companyHolidays.Contains(date) || (departmentId is Guid id && _departmentHolidays.Contains((id, date)));

    public bool IsWorkingDay(Guid? departmentId, DateOnly date) => !IsHoliday(departmentId, date);

    /// <summary>The last day before this date that is not a holiday, looking back at most 31 days.</summary>
    public DateOnly PreviousWorkingDay(Guid? departmentId, DateOnly date)
    {
        var day = date.AddDays(-1);
        for (var i = 0; i < 31 && IsHoliday(departmentId, day); i++) day = day.AddDays(-1);
        return day;
    }

    /// <summary>Loads the holidays between start (inclusive) and end (exclusive).</summary>
    public static async Task<WorkCalendarSet> LoadAsync(AppDbContext db, DateOnly start, DateOnly end, CancellationToken ct)
    {
        var holidays = await db.CompanyHolidays.AsNoTracking()
            .Where(x => x.HolidayDate >= start && x.HolidayDate < end)
            .Select(x => new { x.HolidayDate, x.DepartmentId })
            .ToListAsync(ct);
        return new WorkCalendarSet(holidays.Select(x => (x.HolidayDate, x.DepartmentId)));
    }
}
