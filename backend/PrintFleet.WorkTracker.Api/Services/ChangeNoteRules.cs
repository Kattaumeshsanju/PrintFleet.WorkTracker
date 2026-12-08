using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>Who may raise change notes (HMICN/HMICR) into other people's monthly plans, and who makes someone a tester.</summary>
public static class ChangeNoteRules
{
    public const int MaxTitle = 200;
    public const int MaxDescription = 2000;

    /// <summary>Change notes go to employees and team leads; the Admin and the CEO have no monthly plan.</summary>
    public static bool CanReceive(string role) => role is Roles.TeamMember or Roles.TeamLead;

    /// <summary>
    /// The Admin raises change notes for anyone. A team lead, and an employee made a tester, raise them for people
    /// in their own department.
    /// </summary>
    public static bool CanRaise(string actorRole, Guid? actorDepartmentId, bool isTester, string targetRole, Guid? targetDepartmentId)
    {
        if (!CanReceive(targetRole) || targetDepartmentId is null) return false;
        if (actorRole == Roles.Admin) return true;
        var sameDepartment = actorDepartmentId is not null && actorDepartmentId == targetDepartmentId;
        return sameDepartment && (actorRole == Roles.TeamLead || (actorRole == Roles.TeamMember && isTester));
    }

    /// <summary>Who can open the change notes page for a department.</summary>
    public static bool CanOpen(string actorRole, Guid? actorDepartmentId, bool isTester, Guid departmentId)
        => actorRole == Roles.Admin
           || (actorDepartmentId == departmentId && (actorRole == Roles.TeamLead || (actorRole == Roles.TeamMember && isTester)));

    /// <summary>The Admin makes any employee a tester; a team lead makes employees of their own department testers.</summary>
    public static bool CanManageTesters(string actorRole, Guid? actorDepartmentId, string targetRole, Guid? targetDepartmentId)
    {
        if (targetRole != Roles.TeamMember) return false;
        if (actorRole == Roles.Admin) return true;
        return actorRole == Roles.TeamLead && actorDepartmentId is not null && actorDepartmentId == targetDepartmentId;
    }

    /// <summary>Received and due dates must be in order and in the same month, the month of the plan it goes to.</summary>
    public static string? CheckDates(DateOnly received, DateOnly due)
    {
        if (due < received) return "The due date cannot be before the date it was received.";
        if (due.Year != received.Year || due.Month != received.Month)
            return "The due date must be in the same month as the received date. Use the last day of the month if it runs on.";
        return null;
    }

    public const int MaxReopenReason = 1000;
    /// <summary>A reopened change note goes back in progress, at most this far along.</summary>
    public const int ReopenProgressCap = 90;

    /// <summary>The person a change note was raised for cannot delete it or change what the KPIs count.</summary>
    public static bool IsProtectedFromOwner(bool isChangeNote, Guid ownerId, Guid createdBy, Guid actorId)
        => isChangeNote && actorId == ownerId && createdBy != ownerId;

    /// <summary>
    /// What the owner of a raised change note may not change: title, category, received and due dates, or cancel it
    /// (a cancelled note drops out of the closure KPIs). Returns the problem, or null when the change is fine.
    /// </summary>
    public static string? CheckOwnerUpdate(string oldTitle, string newTitle, Guid? oldCategory, Guid? newCategory,
        DateOnly oldStart, DateOnly newStart, DateOnly oldEnd, DateOnly newEnd, string oldStatus, string newStatus)
    {
        if (!string.Equals(oldTitle.Trim(), newTitle.Trim(), StringComparison.Ordinal) || oldCategory != newCategory)
            return "This change note was raised for you, so its title and category stay as raised. Ask the tester or your team lead to change them.";
        if (oldStart != newStart || oldEnd != newEnd)
            return "This change note was raised for you, so its received and due dates stay as raised. Ask the tester or your team lead to change them.";
        if (newStatus == TaskStatuses.Cancelled && oldStatus != TaskStatuses.Cancelled)
            return "This change note was raised for you, so only the tester or your team lead can cancel it.";
        return null;
    }

    /// <summary>A closed change note that is not verified yet can be verified.</summary>
    public static bool CanVerify(string status, DateTime? verifiedAt) => status == TaskStatuses.Completed && verifiedAt is null;

    /// <summary>A closed change note (verified or not) can be reopened when the retest fails.</summary>
    public static bool CanReopen(string status) => status == TaskStatuses.Completed;

    /// <summary>
    /// "Awaiting verification" once closed, "Verified" once verified, otherwise "Open" (or "Cancelled").
    /// </summary>
    public static string Verification(string status, DateTime? verifiedAt) => status switch
    {
        TaskStatuses.Completed => verifiedAt is null ? "AwaitingVerification" : "Verified",
        TaskStatuses.Cancelled => "Cancelled",
        _ => "Open"
    };

    /// <summary>First-time right: verified change notes that were never reopened, of all verified ones.</summary>
    public static (decimal? Percent, int Verified, int FirstTime) FirstTimeRight(IEnumerable<(DateTime? VerifiedAt, int ReopenCount)> notes)
    {
        var verified = notes.Where(x => x.VerifiedAt is not null).ToList();
        if (verified.Count == 0) return (null, 0, 0);
        var firstTime = verified.Count(x => x.ReopenCount == 0);
        return (Math.Round(firstTime * 100m / verified.Count, 1, MidpointRounding.AwayFromZero), verified.Count, firstTime);
    }

    /// <summary>The default due date: 2 days after it was received, kept within the month.</summary>
    public static DateOnly DefaultDue(DateOnly received)
    {
        var monthEnd = new DateOnly(received.Year, received.Month, 1).AddMonths(1).AddDays(-1);
        var due = received.AddDays(2);
        return due > monthEnd ? monthEnd : due;
    }
}
