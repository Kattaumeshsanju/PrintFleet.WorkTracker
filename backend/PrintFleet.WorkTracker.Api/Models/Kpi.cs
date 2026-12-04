namespace PrintFleet.WorkTracker.Api.Models;

/// <summary>
/// One key performance indicator: what is measured, the target and how much it counts towards the overall score.
/// A KPI without a department applies to every department.
/// </summary>
public class KpiDefinition
{
    public Guid Id { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    /// <summary>Optional: only goals in this work category count (for example HMICN/HMICR design changes).</summary>
    public Guid? WorkCategoryId { get; set; }
    public WorkCategory? WorkCategory { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Measure { get; set; } = KpiMeasures.PlanCompletion;
    public string AppliesTo { get; set; } = KpiAppliesTo.Everyone;
    public decimal Target { get; set; }
    public int Weight { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public Guid CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<KpiRating> Ratings { get; set; } = new List<KpiRating>();
}

/// <summary>A reviewer's 1–5 rating of one person on one rated KPI for one month.</summary>
public class KpiRating
{
    public Guid Id { get; set; }
    public Guid KpiDefinitionId { get; set; }
    public KpiDefinition KpiDefinition { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Score { get; set; }
    public string? Comment { get; set; }
    public Guid RatedById { get; set; }
    public DateTime RatedAt { get; set; }
}

public static class KpiMeasures
{
    /// <summary>Monthly plan completion, weighted by estimated hours.</summary>
    public const string PlanCompletion = "PlanCompletion";
    /// <summary>Goals due so far that were completed on or before their planned end date.</summary>
    public const string OnTimeDelivery = "OnTimeDelivery";
    /// <summary>Logged hours against the planned hours of the month's goals.</summary>
    public const string HoursAttainment = "HoursAttainment";
    /// <summary>Logged hours against 8 hours on each available working day.</summary>
    public const string Utilization = "Utilization";
    /// <summary>Working days that were submitted.</summary>
    public const string UpdateCompliance = "UpdateCompliance";
    /// <summary>Schedule adherence in days: (planned days − days of delay) ÷ planned days.</summary>
    public const string ScheduleAdherence = "ScheduleAdherence";
    /// <summary>Average progress % of the month's planned goals, each goal counted once (completed = 100%).</summary>
    public const string TaskCompletion = "TaskCompletion";
    /// <summary>Goals in the KPI's work category (such as change notes) closed ÷ received.</summary>
    public const string ClosureRatio = "ClosureRatio";
    /// <summary>Average days from receiving to closing a goal in the KPI's work category. Lower is better.</summary>
    public const string ClosureDays = "ClosureDays";
    /// <summary>A 1–5 rating given by the team lead or Admin.</summary>
    public const string Rating = "Rating";

    public static readonly string[] All = [PlanCompletion, ScheduleAdherence, TaskCompletion, OnTimeDelivery, ClosureRatio, ClosureDays, HoursAttainment, Utilization, UpdateCompliance, Rating];

    /// <summary>Measures that need a work category to know which goals to count.</summary>
    public static readonly string[] NeedCategory = [ClosureRatio, ClosureDays];

    /// <summary>Measures that read goals, so a work category can narrow them down.</summary>
    public static readonly string[] GoalBased = [PlanCompletion, ScheduleAdherence, TaskCompletion, OnTimeDelivery, ClosureRatio, ClosureDays];
}

public static class KpiAppliesTo
{
    public const string Everyone = "Everyone";
    public const string TeamMember = Roles.TeamMember;
    public const string TeamLead = Roles.TeamLead;

    public static readonly string[] All = [Everyone, TeamMember, TeamLead];
}
