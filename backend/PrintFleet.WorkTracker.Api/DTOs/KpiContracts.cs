namespace PrintFleet.WorkTracker.Api.DTOs;

public class KpiDefinitionDto
{
    public Guid Id { get; set; }
    public Guid? DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public Guid? WorkCategoryId { get; set; }
    public string? WorkCategoryName { get; set; }
    public bool LowerIsBetter { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Measure { get; set; } = "";
    public string Unit { get; set; } = "";
    public string AppliesTo { get; set; } = "";
    public decimal Target { get; set; }
    public int Weight { get; set; }
    public int DisplayOrder { get; set; }
    public bool CanEdit { get; set; }
}

public class KpiSetupDto
{
    public List<KpiDefinitionDto> Kpis { get; set; } = [];
    /// <summary>Departments this person can add KPIs to. Empty for read-only viewers.</summary>
    public List<DepartmentOptionDto> Departments { get; set; } = [];
    /// <summary>True when this person may add organization-wide KPIs (the Admin).</summary>
    public bool CanManageOrganization { get; set; }
}

public class DepartmentOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Active work categories of this department, for KPIs that count one kind of goal.</summary>
    public List<CategoryOptionDto> Categories { get; set; } = [];
}

public class CategoryOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}

public class AddKpiSetRequest
{
    public Guid DepartmentId { get; set; }
}

public class SaveKpiRequest
{
    public Guid? DepartmentId { get; set; }
    public Guid? WorkCategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Measure { get; set; } = "";
    public string AppliesTo { get; set; } = "";
    public decimal Target { get; set; }
    public int Weight { get; set; }
}

public class SaveKpiRatingRequest
{
    public Guid UserId { get; set; }
    public Guid KpiId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Score { get; set; }
    public string? Comment { get; set; }
}

public class KpiScoreItemDto
{
    public Guid KpiId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Measure { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool OrganizationWide { get; set; }
    public bool LowerIsBetter { get; set; }
    public string? WorkCategoryName { get; set; }
    public decimal Target { get; set; }
    public int Weight { get; set; }
    /// <summary>The measured value: a percentage, days, or the 1–5 rating. Null when there is nothing to measure yet.</summary>
    public decimal? Actual { get; set; }
    /// <summary>How much of the target was reached, 0–100.</summary>
    public decimal? Achievement { get; set; }
    /// <summary>The achievement as a 1–5 rating.</summary>
    public int? StarRating { get; set; }
    /// <summary>What the number is based on, such as "8 of 10 goals due".</summary>
    public string? Basis { get; set; }
    public string? Comment { get; set; }
    public string? RatedByName { get; set; }
    public DateTime? RatedAt { get; set; }
}

public class KpiScorecardDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public string? JobTitle { get; set; }
    public string Role { get; set; } = "";
    public string? DepartmentName { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal? Score { get; set; }
    public string? Band { get; set; }
    /// <summary>The overall score as a 1–5 rating.</summary>
    public int? StarRating { get; set; }
    public int WeightTotal { get; set; }
    public int RatingsDue { get; set; }
    public int RatingsGiven { get; set; }
    public bool CanRate { get; set; }
    public List<KpiScoreItemDto> Items { get; set; } = [];
}

public class KpiTeamDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal? AverageScore { get; set; }
    public int? AverageStarRating { get; set; }
    public List<KpiScorecardDto> Rows { get; set; } = [];
    /// <summary>
    /// The whole team's KPIs worked out from everyone's data added together (all goals, hours and working days),
    /// when one department is shown. Null for several departments at once.
    /// </summary>
    public KpiScorecardDto? Combined { get; set; }
    /// <summary>Everyone counted in <see cref="Combined"/> (the person looking included), best score first.</summary>
    public List<KpiPersonScoreDto> CombinedMembers { get; set; } = [];
}

/// <summary>Every department's KPI scoring side by side, for the Admin and the organization.</summary>
public class KpiOrganizationDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    /// <summary>The average score of everyone scored, across all departments.</summary>
    public decimal? AverageScore { get; set; }
    public int? AverageStarRating { get; set; }
    public string? Band { get; set; }
    public int People { get; set; }
    public int Scored { get; set; }
    /// <summary>Departments, best average score first; departments with no scores last.</summary>
    public List<KpiDepartmentScoreDto> Departments { get; set; } = [];
}

public class KpiDepartmentScoreDto
{
    /// <summary>Empty for people who have no department.</summary>
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    /// <summary>1 for the best average score; null when the department has no score yet.</summary>
    public int? Rank { get; set; }
    public List<string> TeamLeads { get; set; } = [];
    public int People { get; set; }
    public int Scored { get; set; }
    public decimal? AverageScore { get; set; }
    public int? StarRating { get; set; }
    public string? Band { get; set; }
    public decimal? HighestScore { get; set; }
    public decimal? LowestScore { get; set; }
    /// <summary>People scoring 75 or more.</summary>
    public int MeetsOrBetter { get; set; }
    /// <summary>People scoring under 60.</summary>
    public int NeedAttention { get; set; }
    public int RatingsDue { get; set; }
    public int RatingsGiven { get; set; }
    public List<KpiDepartmentItemDto> Kpis { get; set; } = [];
    public List<KpiPersonScoreDto> Members { get; set; } = [];
    /// <summary>The whole team's KPIs from everyone's data added together.</summary>
    public KpiScorecardDto? Combined { get; set; }
}

/// <summary>One KPI averaged over the people of a department it applies to.</summary>
public class KpiDepartmentItemDto
{
    public Guid KpiId { get; set; }
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool OrganizationWide { get; set; }
    public decimal Target { get; set; }
    public int Weight { get; set; }
    public decimal? AverageActual { get; set; }
    public decimal? AverageAchievement { get; set; }
    public int? StarRating { get; set; }
    /// <summary>People with data for this KPI, out of the people it applies to.</summary>
    public int WithData { get; set; }
    public int AppliesTo { get; set; }
}

public class KpiPersonScoreDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public string? JobTitle { get; set; }
    public string Role { get; set; } = "";
    public decimal? Score { get; set; }
    public int? StarRating { get; set; }
    public string? Band { get; set; }
    public int RatingsDue { get; set; }
    public int RatingsGiven { get; set; }
}
