using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>How KPIs are scored and who may see, set and rate them.</summary>
public static class KpiRules
{
    public const decimal MinRating = 1m;
    public const decimal MaxRating = 5m;

    /// <summary>Only employees and team leads get a scorecard; the Admin and the CEO are not scored.</summary>
    public static bool IsScored(string role) => role is Roles.TeamMember or Roles.TeamLead;

    public static bool AppliesTo(string appliesTo, string role)
        => IsScored(role) && (appliesTo == KpiAppliesTo.Everyone || appliesTo == role);

    public static bool AppliesTo(KpiDefinition kpi, string role, Guid? departmentId)
        => kpi.IsActive && AppliesTo(kpi.AppliesTo, role) && (kpi.DepartmentId is null || kpi.DepartmentId == departmentId);

    public static bool IsRating(string measure) => measure == KpiMeasures.Rating;

    /// <summary>
    /// How much of the target was reached, from 0 to 100. Going past the target does not earn extra,
    /// so one strong KPI cannot hide a weak one. Null when there is nothing to measure yet.
    /// </summary>
    public static decimal? Achievement(decimal? actual, decimal target)
    {
        if (actual is null) return null;
        if (target <= 0) return 100;
        return Math.Round(Math.Clamp(actual.Value * 100m / target, 0, 100), 1, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The overall score from 0 to 100: the weighted average of achievements. KPIs with nothing to measure yet
    /// (no goals, not rated) are left out and the remaining weights count in full.
    /// </summary>
    public static decimal? Score(IEnumerable<(int Weight, decimal? Achievement)> items)
    {
        var counted = items.Where(x => x.Achievement is not null && x.Weight > 0).ToList();
        var weights = counted.Sum(x => x.Weight);
        if (weights == 0) return null;
        return Math.Round(counted.Sum(x => x.Weight * x.Achievement!.Value) / weights, 1, MidpointRounding.AwayFromZero);
    }

    public static string? Band(decimal? score) => score switch
    {
        null => null,
        >= 90 => "Outstanding",
        >= 75 => "Meets expectations",
        >= 60 => "Needs improvement",
        _ => "Below expectations"
    };

    /// <summary>
    /// Goals that were due by <paramref name="asOf"/> (or already completed) and were completed on or before their
    /// planned end date. Cancelled goals are not counted. Null when no goal was due yet.
    /// </summary>
    public static (decimal? Percent, int OnTime, int Due) OnTime(IEnumerable<(string Status, DateOnly PlannedEnd, DateOnly? ActualEnd)> goals, DateOnly asOf)
    {
        var due = 0;
        var onTime = 0;
        foreach (var goal in goals)
        {
            if (!ExecutiveMetrics.CountsTowardPlan(goal.Status)) continue;
            var completed = goal.Status == TaskStatuses.Completed;
            if (!completed && goal.PlannedEnd > asOf) continue;
            due++;
            if (completed && (goal.ActualEnd ?? goal.PlannedEnd) <= goal.PlannedEnd) onTime++;
        }
        return (Rate(onTime, due), onTime, due);
    }

    public static decimal? Rate(decimal part, decimal whole)
        => whole <= 0 ? null : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

    /// <summary>Only the Admin sets organization-wide KPIs; a team lead sets KPIs for their own department.</summary>
    public static bool CanManage(string actorRole, Guid? actorDepartmentId, Guid? kpiDepartmentId)
        => actorRole == Roles.Admin
           || (actorRole == Roles.TeamLead && kpiDepartmentId is not null && kpiDepartmentId == actorDepartmentId);

    /// <summary>
    /// A person sees their own scorecard. Team leads see their department's; the Admin, the CEO and people with the
    /// organization reports grant see everyone's.
    /// </summary>
    public static bool CanView(Guid actorId, string actorRole, Guid? actorDepartmentId, bool organizationReports, Guid targetId, Guid? targetDepartmentId)
        => actorId == targetId
           || actorRole is Roles.Admin or Roles.Ceo
           || organizationReports
           || (actorRole == Roles.TeamLead && actorDepartmentId is not null && actorDepartmentId == targetDepartmentId);

    /// <summary>
    /// The Admin rates anyone who is scored. A team lead rates the employees in their own department.
    /// Nobody rates themselves.
    /// </summary>
    public static bool CanRate(Guid actorId, string actorRole, Guid? actorDepartmentId, Guid targetId, string targetRole, Guid? targetDepartmentId)
    {
        if (actorId == targetId || !IsScored(targetRole)) return false;
        if (actorRole == Roles.Admin) return true;
        return actorRole == Roles.TeamLead
               && targetRole == Roles.TeamMember
               && actorDepartmentId is not null
               && actorDepartmentId == targetDepartmentId;
    }

    public static string Unit(string measure) => IsRating(measure) ? "Rating" : "Percent";

    public static (decimal Min, decimal Max) TargetRange(string measure)
        => IsRating(measure) ? (MinRating, MaxRating) : (1m, 100m);
}
