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

    /// <summary>The default due date: 2 days after it was received, kept within the month.</summary>
    public static DateOnly DefaultDue(DateOnly received)
    {
        var monthEnd = new DateOnly(received.Year, received.Month, 1).AddMonths(1).AddDays(-1);
        var due = received.AddDays(2);
        return due > monthEnd ? monthEnd : due;
    }
}
