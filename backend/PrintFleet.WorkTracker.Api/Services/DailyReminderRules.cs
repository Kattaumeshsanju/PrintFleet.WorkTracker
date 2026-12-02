using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

public readonly record struct DailyReminderCandidate(
    Guid UserId,
    string Email,
    string Role,
    bool UserActive,
    bool DepartmentActive,
    bool DepartmentEnabled,
    Guid? DepartmentId = null);

public static class DailyReminderRules
{
    /// <summary>
    /// Attendance statuses that mean the person is not expected to log work that day.
    /// Outstation duty (OD) and Present are working days, so they still get the reminder.
    /// </summary>
    public static bool IsAwayInAttendance(string? attendanceStatus)
        => attendanceStatus is AttendanceStatuses.Leave
            or AttendanceStatuses.CompOff
            or AttendanceStatuses.Absent
            or AttendanceStatuses.WeeklyOff
            or AttendanceStatuses.Holiday;

    public static bool ShouldReceive(
        DailyReminderCandidate person,
        string? submissionStatus,
        string? dayType,
        string? attendanceStatus = null,
        bool workingDay = true)
    {
        if (!person.UserActive || !person.DepartmentActive || !person.DepartmentEnabled) return false;
        if (person.Role is not (Roles.TeamLead or Roles.TeamMember)) return false;
        if (!PlanReminderRules.IsValidEmail(person.Email)) return false;
        if (!workingDay) return false;
        if (submissionStatus == SubmissionStatuses.Submitted) return false;
        if (IsAwayInAttendance(attendanceStatus)) return false;
        return dayType is not (DayTypes.Holiday or DayTypes.Leave or DayTypes.WeekOff);
    }

    public static IReadOnlyList<DailyReminderCandidate> Select(
        IEnumerable<DailyReminderCandidate> people,
        Func<Guid, string?> submissionStatus,
        Func<Guid, string?> dayType,
        Func<Guid, string?>? attendanceStatus = null,
        Func<DailyReminderCandidate, bool>? workingDay = null)
    {
        return people
            .Where(person => ShouldReceive(
                person,
                submissionStatus(person.UserId),
                dayType(person.UserId),
                attendanceStatus?.Invoke(person.UserId),
                workingDay?.Invoke(person) ?? true))
            .GroupBy(person => person.UserId)
            .Select(group => group.First())
            .OrderBy(person => person.Email, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
