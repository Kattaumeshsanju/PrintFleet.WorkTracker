using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>How KPIs are scored and who may see, set and rate them.</summary>
public static class KpiRules
{
    public const decimal MinRating = 1m;
    public const decimal MaxRating = 5m;

    /// <summary>The role shown on a whole-team combined scorecard.</summary>
    public const string TeamRole = "Team";

    /// <summary>Only employees and team leads get a scorecard; the Admin and the CEO are not scored.</summary>
    public static bool IsScored(string role) => role is Roles.TeamMember or Roles.TeamLead;

    public static bool AppliesTo(string appliesTo, string role)
        => IsScored(role) && (appliesTo == KpiAppliesTo.Everyone || appliesTo == role);

    public static bool AppliesTo(KpiDefinition kpi, string role, Guid? departmentId)
        => kpi.IsActive && AppliesTo(kpi.AppliesTo, role) && (kpi.DepartmentId is null || kpi.DepartmentId == departmentId);

    public static bool IsRating(string measure) => measure == KpiMeasures.Rating;

    /// <summary>Closure days are better when lower; every other measure is better when higher.</summary>
    public static bool LowerIsBetter(string measure) => measure == KpiMeasures.ClosureDays;

    public static bool NeedsCategory(string measure) => KpiMeasures.NeedCategory.Contains(measure);

    public static bool IsGoalBased(string measure) => KpiMeasures.GoalBased.Contains(measure);

    /// <summary>
    /// How much of the target was reached, from 0 to 100. Going past the target does not earn extra,
    /// so one strong KPI cannot hide a weak one. Null when there is nothing to measure yet.
    /// When lower is better (days to close), meeting the target or beating it scores 100 and
    /// taking longer scores target ÷ actual, so twice the target scores 50.
    /// </summary>
    public static decimal? Achievement(decimal? actual, decimal target, bool lowerIsBetter = false)
    {
        if (actual is null) return null;
        decimal raw;
        if (lowerIsBetter)
        {
            if (actual.Value <= target) return 100;
            raw = target <= 0 ? 0 : target * 100m / actual.Value;
        }
        else
        {
            if (target <= 0) return 100;
            raw = actual.Value * 100m / target;
        }
        return Math.Round(Math.Clamp(raw, 0, 100), 1, MidpointRounding.AwayFromZero);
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

    /// <summary>
    /// A 1–5 rating for a score or a KPI's achievement: 90+ = 5, 75+ = 4, 60+ = 3, 40+ = 2, below 40 = 1.
    /// Null when there is nothing to rate yet.
    /// </summary>
    public static int? StarRating(decimal? score) => score switch
    {
        null => null,
        >= 90 => 5,
        >= 75 => 4,
        >= 60 => 3,
        >= 40 => 2,
        _ => 1
    };

    /// <summary>
    /// Average progress of the planned goals, each counted once whatever its hours: a completed goal counts 100%,
    /// an unfinished one its progress %. Cancelled goals are not counted. Null without goals.
    /// </summary>
    public static (decimal? Percent, int Completed, int Planned) TaskProgress(IEnumerable<(string Status, int ProgressPercent)> goals)
    {
        var progress = goals.Where(x => ExecutiveMetrics.CountsTowardPlan(x.Status))
            .Select(x => x.Status == TaskStatuses.Completed ? 100 : Math.Clamp(x.ProgressPercent, 0, 100))
            .ToList();
        if (progress.Count == 0) return (null, 0, 0);
        return (Math.Round((decimal)progress.Average(), 1, MidpointRounding.AwayFromZero), progress.Count(x => x == 100), progress.Count);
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

    /// <summary>
    /// Schedule adherence in days, as in the HMI KPI format: A = planned days, B = days taken, C = B − A (delay),
    /// result = (A − C) ÷ A × 100. Days taken run from the planned start to the actual finish, so starting late counts
    /// as delay (actual start dates are often entered late, so they are not used). Goals still open past their planned
    /// end count up to <paramref name="asOf"/>. Finishing early goes above 100. Cancelled goals and goals not yet due
    /// are not counted. Null when nothing can be measured yet.
    /// </summary>
    public static (decimal? Percent, int PlannedDays, int ActualDays) ScheduleAdherence(
        IEnumerable<(string Status, DateOnly PlannedStart, DateOnly PlannedEnd, DateOnly? ActualEnd)> goals, DateOnly asOf)
    {
        var planned = 0;
        var taken = 0;
        foreach (var goal in goals)
        {
            if (!ExecutiveMetrics.CountsTowardPlan(goal.Status)) continue;
            var completed = goal.Status == TaskStatuses.Completed;
            if (!completed && goal.PlannedEnd >= asOf) continue;
            var plannedDays = Days(goal.PlannedStart, goal.PlannedEnd);
            var finish = completed ? goal.ActualEnd ?? goal.PlannedEnd : asOf;
            planned += plannedDays;
            taken += Days(goal.PlannedStart, finish);
        }
        if (planned == 0) return (null, 0, 0);
        var delay = taken - planned;
        var percent = Math.Max(0m, (planned - delay) * 100m / planned);
        return (Math.Round(percent, 1, MidpointRounding.AwayFromZero), planned, taken);
    }

    /// <summary>
    /// Average days from receiving to closing, for completed goals. The planned start date is the day it was received;
    /// closing the same day counts as 0 days. Null when nothing was closed yet.
    /// </summary>
    public static (decimal? Average, int Closed) ClosureDays(IEnumerable<(string Status, DateOnly PlannedStart, DateOnly? ActualEnd)> goals)
    {
        var days = goals.Where(x => x.Status == TaskStatuses.Completed && x.ActualEnd is not null)
            .Select(x => Math.Max(0, x.ActualEnd!.Value.DayNumber - x.PlannedStart.DayNumber))
            .ToList();
        if (days.Count == 0) return (null, 0);
        return (Math.Round((decimal)days.Average(), 1, MidpointRounding.AwayFromZero), days.Count);
    }

    private static int Days(DateOnly from, DateOnly to) => Math.Max(1, to.DayNumber - from.DayNumber + 1);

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

    public static string Unit(string measure) => IsRating(measure) ? "Rating" : LowerIsBetter(measure) ? "Days" : "Percent";

    public static (decimal Min, decimal Max) TargetRange(string measure)
        => IsRating(measure) ? (MinRating, MaxRating) : LowerIsBetter(measure) ? (0m, 60m) : (1m, 100m);
}
