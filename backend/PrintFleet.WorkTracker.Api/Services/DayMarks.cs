using Microsoft.EntityFrameworkCore;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>
/// Leave and holidays can be recorded in two places: the person's own daily mark (DailySubmission.DayType)
/// and the department attendance register. These rules make both count the same everywhere.
/// </summary>
public static class DayMarks
{
    /// <summary>The daily day type that an attendance status stands for, or null for a working day.</summary>
    public static string? FromAttendance(string? attendanceStatus) => attendanceStatus switch
    {
        AttendanceStatuses.Leave or AttendanceStatuses.CompOff or AttendanceStatuses.Absent => DayTypes.Leave,
        AttendanceStatuses.Holiday => DayTypes.Holiday,
        AttendanceStatuses.WeeklyOff => DayTypes.WeekOff,
        _ => null
    };

    /// <summary>The person's own mark wins; otherwise the attendance register decides.</summary>
    public static string? Effective(string? dayType, string? attendanceStatus)
        => dayType ?? FromAttendance(attendanceStatus);

    /// <summary>Leave and holiday days from attendance for these people between start (inclusive) and end (exclusive).</summary>
    public static async Task<Dictionary<(Guid UserId, DateOnly Date), string>> FromAttendanceAsync(
        AppDbContext db, IReadOnlyCollection<Guid> userIds, DateOnly start, DateOnly end, CancellationToken ct)
    {
        if (userIds.Count == 0) return [];
        var rows = await db.AttendanceDays.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.AttendanceDate >= start && x.AttendanceDate < end
                && x.Status != AttendanceStatuses.Present && x.Status != AttendanceStatuses.Od)
            .Select(x => new { x.UserId, x.AttendanceDate, x.Status })
            .ToListAsync(ct);
        var marks = new Dictionary<(Guid, DateOnly), string>();
        foreach (var row in rows)
        {
            var type = FromAttendance(row.Status);
            if (type is not null) marks[(row.UserId, row.AttendanceDate)] = type;
        }
        return marks;
    }
}
