using Microsoft.EntityFrameworkCore;
using PrintFleet.WorkTracker.Api.Authentication;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IKpiService
{
    Task<KpiSetupDto> SetupAsync(CancellationToken ct);
    Task<KpiDefinitionDto> CreateAsync(SaveKpiRequest request, CancellationToken ct);
    Task<KpiDefinitionDto> UpdateAsync(Guid id, SaveKpiRequest request, CancellationToken ct);
    Task RemoveAsync(Guid id, CancellationToken ct);
    Task<int> AddStarterSetAsync(CancellationToken ct);
    Task<int> AddHmiSetAsync(AddKpiSetRequest request, CancellationToken ct);
    Task<KpiScorecardDto> ScorecardAsync(Guid? userId, int year, int month, CancellationToken ct);
    Task<KpiTeamDto> TeamAsync(int year, int month, Guid? departmentId, CancellationToken ct);
    Task<KpiOrganizationDto> DepartmentsAsync(int year, int month, CancellationToken ct);
    Task<KpiScorecardDto> RateAsync(SaveKpiRatingRequest request, CancellationToken ct);
}

public class KpiService : IKpiService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly IDepartmentAccess _access;
    private readonly IAuditService _audit;

    public KpiService(AppDbContext db, ICurrentUser current, IDepartmentAccess access, IAuditService audit)
    {
        _db = db;
        _current = current;
        _access = access;
        _audit = audit;
    }

    // ---- KPI setup ----

    public async Task<KpiSetupDto> SetupAsync(CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var query = _db.KpiDefinitions.AsNoTracking().Include(x => x.Department).Include(x => x.WorkCategory).Where(x => x.IsActive);
        if (me.Role is not (Roles.Admin or Roles.Ceo) && !me.OrganizationReports)
            query = query.Where(x => x.DepartmentId == null || x.DepartmentId == me.DepartmentId);
        var rows = await query.ToListAsync(ct);

        var departments = new List<DepartmentOptionDto>();
        if (me.Role == Roles.Admin)
            departments = await _db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new DepartmentOptionDto { Id = x.Id, Name = x.Name }).ToListAsync(ct);
        else if (me.Role == Roles.TeamLead && me.DepartmentId is Guid mine)
            departments = await _db.Departments.AsNoTracking().Where(x => x.Id == mine)
                .Select(x => new DepartmentOptionDto { Id = x.Id, Name = x.Name }).ToListAsync(ct);

        var departmentIds = departments.Select(x => x.Id).ToList();
        var categories = await _db.WorkCategories.AsNoTracking()
            .Where(x => x.IsActive && departmentIds.Contains(x.DepartmentId))
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name)
            .Select(x => new { x.DepartmentId, x.Id, x.Name })
            .ToListAsync(ct);
        foreach (var department in departments)
            department.Categories = categories.Where(x => x.DepartmentId == department.Id)
                .Select(x => new CategoryOptionDto { Id = x.Id, Name = x.Name }).ToList();

        return new KpiSetupDto
        {
            Kpis = Order(rows).Select(x => Map(x, me)).ToList(),
            Departments = departments,
            CanManageOrganization = me.Role == Roles.Admin
        };
    }

    public async Task<KpiDefinitionDto> CreateAsync(SaveKpiRequest request, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var departmentId = request.DepartmentId == Guid.Empty ? null : request.DepartmentId;
        await EnsureCanManageAsync(me, departmentId, ct);
        var values = Validate(request);
        var categoryId = await CategoryAsync(request.WorkCategoryId, values.Measure, departmentId, null, ct);
        var order = await _db.KpiDefinitions.Where(x => x.DepartmentId == departmentId).Select(x => (int?)x.DisplayOrder).MaxAsync(ct) ?? 0;
        var now = DateTime.UtcNow;
        var kpi = new KpiDefinition
        {
            Id = Guid.NewGuid(),
            DepartmentId = departmentId,
            WorkCategoryId = categoryId,
            Name = values.Name,
            Description = values.Description,
            Measure = values.Measure,
            AppliesTo = values.AppliesTo,
            Target = values.Target,
            Weight = values.Weight,
            IsActive = true,
            DisplayOrder = order + 1,
            CreatedById = _current.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.KpiDefinitions.Add(kpi);
        _audit.Stage(AuditActions.Created, "Kpi", kpi.Id, $"Created KPI {kpi.Name}");
        await _db.SaveChangesAsync(ct);
        if (departmentId is Guid id) kpi.Department = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (categoryId is Guid category) kpi.WorkCategory = await _db.WorkCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == category, ct);
        return Map(kpi, me);
    }

    public async Task<KpiDefinitionDto> UpdateAsync(Guid id, SaveKpiRequest request, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var kpi = await FindAsync(id, ct);
        await EnsureCanManageAsync(me, kpi.DepartmentId, ct);
        var values = Validate(request);
        var categoryId = await CategoryAsync(request.WorkCategoryId, values.Measure, kpi.DepartmentId, kpi.WorkCategoryId, ct);
        if (kpi.Measure != values.Measure && KpiRules.IsRating(kpi.Measure) != KpiRules.IsRating(values.Measure)
            && await _db.KpiRatings.AnyAsync(x => x.KpiDefinitionId == id, ct))
            throw new AppException("This KPI already has ratings, so it cannot switch between a rating and a measured value. Remove it and add a new one instead.", StatusCodes.Status409Conflict);
        kpi.Name = values.Name;
        kpi.Description = values.Description;
        kpi.Measure = values.Measure;
        kpi.AppliesTo = values.AppliesTo;
        kpi.Target = values.Target;
        kpi.Weight = values.Weight;
        kpi.WorkCategoryId = categoryId;
        kpi.UpdatedAt = DateTime.UtcNow;
        _audit.Stage(AuditActions.Updated, "Kpi", kpi.Id, $"Updated KPI {kpi.Name}");
        await _db.SaveChangesAsync(ct);
        kpi.WorkCategory = categoryId is Guid category ? await _db.WorkCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == category, ct) : null;
        return Map(kpi, me);
    }

    public async Task RemoveAsync(Guid id, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var kpi = await FindAsync(id, ct);
        await EnsureCanManageAsync(me, kpi.DepartmentId, ct);
        // Kept (inactive) so past ratings keep their KPI.
        kpi.IsActive = false;
        kpi.UpdatedAt = DateTime.UtcNow;
        _audit.Stage(AuditActions.Updated, "Kpi", kpi.Id, $"Removed KPI {kpi.Name}");
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Adds a starting set of organization-wide KPIs. Admin only, and only while there are none.</summary>
    public async Task<int> AddStarterSetAsync(CancellationToken ct)
    {
        var me = await MeAsync(ct);
        if (me.Role != Roles.Admin)
            throw new AppException("Only the Admin can add organization-wide KPIs.", StatusCodes.Status403Forbidden);
        if (await _db.KpiDefinitions.AnyAsync(x => x.IsActive && x.DepartmentId == null, ct))
            throw new AppException("Organization-wide KPIs already exist.", StatusCodes.Status409Conflict);

        var now = DateTime.UtcNow;
        var order = 0;
        KpiDefinition Make(string name, string description, string measure, decimal target, int weight) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            Measure = measure,
            AppliesTo = KpiAppliesTo.Everyone,
            Target = target,
            Weight = weight,
            IsActive = true,
            DisplayOrder = ++order,
            CreatedById = _current.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        var set = new[]
        {
            Make("Plan completion", "How much of the month's plan was completed, weighted by estimated hours.", KpiMeasures.PlanCompletion, 85, 30),
            Make("On-time delivery", "Goals finished on or before their planned end date.", KpiMeasures.OnTimeDelivery, 80, 20),
            Make("Daily updates on time", "Working days that were submitted.", KpiMeasures.UpdateCompliance, 95, 10),
            Make("Quality of work", "Team lead's rating: accuracy, first-time-right work, little rework.", KpiMeasures.Rating, 4, 25),
            Make("Teamwork and initiative", "Team lead's rating: helps others, raises ideas, takes ownership.", KpiMeasures.Rating, 4, 15),
        };
        _db.KpiDefinitions.AddRange(set);
        _audit.Stage(AuditActions.Created, "Kpi", null, "Added the starter KPI set");
        await _db.SaveChangesAsync(ct);
        return set.Length;
    }

    public const string HmiChangeCategory = "HMICN/HMICR (design change)";

    /// <summary>
    /// Adds the HMI design and development KPIs (Intech KPI format) to a department, and the work category used to log
    /// HMICN/HMICR design changes as goals. Refused when the department already has these KPIs.
    /// </summary>
    public async Task<int> AddHmiSetAsync(AddKpiSetRequest request, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        if (request.DepartmentId == Guid.Empty) throw new AppException("Choose the department.");
        await EnsureCanManageAsync(me, request.DepartmentId, ct);
        var departmentId = request.DepartmentId;

        var names = new[] { "On-time HMI feature/release completion", "HMICN/HMICR closure ratio", "HMICN/HMICR closure time", "Planned HMI tasks completed", "Man-days deployment" };
        if (await _db.KpiDefinitions.AnyAsync(x => x.IsActive && x.DepartmentId == departmentId && names.Contains(x.Name), ct))
            throw new AppException("This department already has the HMI KPIs.", StatusCodes.Status409Conflict);

        var now = DateTime.UtcNow;
        var key = CategoryRules.Key(HmiChangeCategory);
        var category = await _db.WorkCategories.FirstOrDefaultAsync(x => x.DepartmentId == departmentId && x.IsActive && x.NameKey == key, ct);
        if (category is null)
        {
            var categoryOrder = await _db.WorkCategories.Where(x => x.DepartmentId == departmentId).Select(x => (int?)x.DisplayOrder).MaxAsync(ct) ?? 0;
            category = new WorkCategory
            {
                Id = Guid.NewGuid(),
                DepartmentId = departmentId,
                Name = HmiChangeCategory,
                NameKey = key,
                Description = "HMI change notes and change requests. Log each one as a goal: planned start = the day it was received; mark it Completed when closed.",
                IsActive = true,
                DisplayOrder = categoryOrder + 1,
                CreatedById = _current.UserId,
                CreatedAt = now
            };
            _db.WorkCategories.Add(category);
            _audit.Stage(AuditActions.Created, "WorkCategory", category.Id, $"Created category {category.Name}");
        }

        var order = await _db.KpiDefinitions.Where(x => x.DepartmentId == departmentId).Select(x => (int?)x.DisplayOrder).MaxAsync(ct) ?? 0;
        KpiDefinition Make(string name, string description, string measure, decimal target, Guid? categoryId = null) => new()
        {
            Id = Guid.NewGuid(),
            DepartmentId = departmentId,
            WorkCategoryId = categoryId,
            Name = name,
            Description = description,
            Measure = measure,
            AppliesTo = KpiAppliesTo.Everyone,
            Target = target,
            Weight = 20,
            IsActive = true,
            DisplayOrder = ++order,
            CreatedById = _current.UserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        var set = new[]
        {
            Make(names[0], "A = planned days, B = days taken, C = B − A. Score = (A − C) ÷ A. Target 95% or more.", KpiMeasures.ScheduleAdherence, 95),
            Make(names[1], "HMICN/HMICR closed ÷ received in the month. Target 95% or more.", KpiMeasures.ClosureRatio, 95, category.Id),
            Make(names[2], "Average days from receiving an HMICN/HMICR to closing it. Target 2 days or less.", KpiMeasures.ClosureDays, 2, category.Id),
            Make(names[3], "Average progress % of the month's planned HMI features (tasks); a completed task counts 100%. Target 95% or more.", KpiMeasures.TaskCompletion, 95),
            Make(names[4], "Man-days deployed (hours logged ÷ 8) ÷ man-days available (working days, leave excluded). Target 90% or more.", KpiMeasures.Utilization, 90),
        };
        _db.KpiDefinitions.AddRange(set);
        _audit.Stage(AuditActions.Created, "Kpi", null, "Added the HMI KPI set");
        await _db.SaveChangesAsync(ct);
        return set.Length;
    }

    // ---- Scorecards ----

    public async Task<KpiScorecardDto> ScorecardAsync(Guid? userId, int year, int month, CancellationToken ct)
    {
        EnsureMonth(year, month);
        var me = await MeAsync(ct);
        var targetId = userId is Guid id && id != Guid.Empty ? id : _current.UserId;
        var person = await _db.Users.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == targetId, ct)
            ?? throw new AppException("Employee was not found.", StatusCodes.Status404NotFound);
        if (!KpiRules.CanView(_current.UserId, me.Role, me.DepartmentId, me.OrganizationReports, person.Id, person.DepartmentId))
            throw new AppException("You cannot see this person's scorecard.", StatusCodes.Status403Forbidden);
        if (!KpiRules.IsScored(person.Role))
            throw new AppException("Scorecards are for employees and team leads.");
        return (await BuildAsync([person], year, month, me, ct)).Single();
    }

    public async Task<KpiTeamDto> TeamAsync(int year, int month, Guid? departmentId, CancellationToken ct)
    {
        EnsureMonth(year, month);
        var me = await MeAsync(ct);
        var query = _db.Users.AsNoTracking().Include(x => x.Department)
            .Where(x => x.IsActive && (x.Role == Roles.TeamMember || x.Role == Roles.TeamLead));
        Guid? scope = null;
        if (me.Role is Roles.Admin or Roles.Ceo || me.OrganizationReports)
        {
            if (departmentId is Guid id && id != Guid.Empty)
            {
                query = query.Where(x => x.DepartmentId == id);
                scope = id;
            }
        }
        else if (me.Role == Roles.TeamLead && me.DepartmentId is Guid mine)
        {
            query = query.Where(x => x.DepartmentId == mine);
            scope = mine;
        }
        else
            throw new AppException("Only team leads and the organization can see team scorecards.", StatusCodes.Status403Forbidden);

        // Everyone in the team counts toward the combined view; the person looking is left out of the list of rows.
        var everyone = await query.OrderBy(x => x.Name).ToListAsync(ct);
        if (scope is null) everyone = everyone.Where(x => x.Id != _current.UserId).ToList();
        var batch = await LoadAsync(everyone, year, month, me, ct);
        var rows = batch.Cards.Where(x => x.UserId != _current.UserId).ToList();
        var scored = rows.Where(x => x.Score is not null).Select(x => x.Score!.Value).ToList();
        decimal? average = scored.Count == 0 ? null : Math.Round(scored.Average(), 1, MidpointRounding.AwayFromZero);
        KpiScorecardDto? combined = null;
        if (scope is Guid teamId)
        {
            var name = everyone.FirstOrDefault()?.Department?.Name
                ?? await _db.Departments.AsNoTracking().Where(x => x.Id == teamId).Select(x => x.Name).FirstOrDefaultAsync(ct)
                ?? "Team";
            combined = Combined(batch, everyone.Select(x => x.Id), $"{name} team", name);
        }
        var combinedMembers = combined is null ? [] : batch.Cards
            .OrderByDescending(x => x.Score ?? -1).ThenBy(x => x.Name)
            .Select(PersonScore).ToList();
        return new KpiTeamDto
        {
            Year = year,
            Month = month,
            AverageScore = average,
            AverageStarRating = KpiRules.StarRating(average),
            Rows = rows,
            Combined = combined,
            CombinedMembers = combinedMembers
        };
    }

    public async Task<KpiOrganizationDto> DepartmentsAsync(int year, int month, CancellationToken ct)
    {
        EnsureMonth(year, month);
        var me = await MeAsync(ct);
        if (!(me.Role is Roles.Admin or Roles.Ceo || me.OrganizationReports))
            throw new AppException("Only the Admin and the organization can compare departments.", StatusCodes.Status403Forbidden);

        var people = await _db.Users.AsNoTracking().Include(x => x.Department)
            .Where(x => x.IsActive && (x.Role == Roles.TeamMember || x.Role == Roles.TeamLead) && x.Id != _current.UserId)
            .OrderBy(x => x.Name).ToListAsync(ct);
        var batch = await LoadAsync(people, year, month, me, ct);
        var cards = batch.Cards;

        var departments = people.Zip(cards)
            .GroupBy(x => x.First.DepartmentId ?? Guid.Empty)
            .Select(group =>
            {
                var name = group.First().First.Department?.Name ?? "No department";
                var team = DepartmentScore(group.Key, name,
                    group.Where(x => x.First.Role == Roles.TeamLead).Select(x => x.First.Name).ToList(),
                    group.Select(x => x.Second).ToList());
                team.Combined = Combined(batch, group.Select(x => x.First.Id), group.Key == Guid.Empty ? name : $"{name} team", group.Key == Guid.Empty ? null : name);
                return team;
            })
            .OrderBy(x => x.AverageScore is null).ThenByDescending(x => x.AverageScore).ThenBy(x => x.DepartmentName)
            .ToList();
        var rank = 0;
        foreach (var department in departments.Where(x => x.AverageScore is not null)) department.Rank = ++rank;

        var scores = cards.Where(x => x.Score is not null).Select(x => x.Score!.Value).ToList();
        var overall = Average(scores);
        return new KpiOrganizationDto
        {
            Year = year,
            Month = month,
            AverageScore = overall,
            AverageStarRating = KpiRules.StarRating(overall),
            Band = KpiRules.Band(overall),
            People = cards.Count,
            Scored = scores.Count,
            Departments = departments
        };
    }

    private static KpiDepartmentScoreDto DepartmentScore(Guid id, string name, List<string> leads, List<KpiScorecardDto> cards)
    {
        var scores = cards.Where(x => x.Score is not null).Select(x => x.Score!.Value).ToList();
        var average = Average(scores);
        var kpis = cards.SelectMany(x => x.Items)
            .GroupBy(x => x.KpiId)
            .Select(items =>
            {
                var first = items.First();
                var achieved = items.Where(x => x.Achievement is not null).Select(x => x.Achievement!.Value).ToList();
                var achievement = Average(achieved);
                return new KpiDepartmentItemDto
                {
                    KpiId = first.KpiId,
                    Name = first.Name,
                    Unit = first.Unit,
                    OrganizationWide = first.OrganizationWide,
                    Target = first.Target,
                    Weight = first.Weight,
                    AverageActual = Average(items.Where(x => x.Actual is not null).Select(x => x.Actual!.Value).ToList()),
                    AverageAchievement = achievement,
                    StarRating = KpiRules.StarRating(achievement),
                    WithData = achieved.Count,
                    AppliesTo = items.Count()
                };
            })
            .OrderBy(x => x.OrganizationWide).ThenByDescending(x => x.Weight).ThenBy(x => x.Name)
            .ToList();
        return new KpiDepartmentScoreDto
        {
            DepartmentId = id,
            DepartmentName = name,
            TeamLeads = leads,
            People = cards.Count,
            Scored = scores.Count,
            AverageScore = average,
            StarRating = KpiRules.StarRating(average),
            Band = KpiRules.Band(average),
            HighestScore = scores.Count == 0 ? null : scores.Max(),
            LowestScore = scores.Count == 0 ? null : scores.Min(),
            MeetsOrBetter = scores.Count(x => x >= 75),
            NeedAttention = scores.Count(x => x < 60),
            RatingsDue = cards.Sum(x => x.RatingsDue),
            RatingsGiven = cards.Sum(x => x.RatingsGiven),
            Kpis = kpis,
            Members = cards
                .OrderByDescending(x => x.Score ?? -1).ThenBy(x => x.Name)
                .Select(PersonScore).ToList()
        };
    }

    private static KpiPersonScoreDto PersonScore(KpiScorecardDto card) => new()
    {
        UserId = card.UserId,
        Name = card.Name,
        JobTitle = card.JobTitle,
        Role = card.Role,
        Score = card.Score,
        StarRating = card.StarRating,
        Band = card.Band,
        RatingsDue = card.RatingsDue,
        RatingsGiven = card.RatingsGiven
    };

    private static decimal? Average(IReadOnlyCollection<decimal> values)
        => values.Count == 0 ? null : Math.Round(values.Average(), 1, MidpointRounding.AwayFromZero);

    public async Task<KpiScorecardDto> RateAsync(SaveKpiRatingRequest request, CancellationToken ct)
    {
        EnsureMonth(request.Year, request.Month);
        if (new DateOnly(request.Year, request.Month, 1) > DateOnly.FromDateTime(DateTime.Today))
            throw new AppException("You can rate a month once it has started.");
        if (request.Score < KpiRules.MinRating || request.Score > KpiRules.MaxRating)
            throw new AppException("Give a rating from 1 to 5.");
        var comment = WorkMetrics.Clean(request.Comment);
        if (comment?.Length > 1000) throw new AppException("Keep the comment under 1000 characters.");

        var me = await MeAsync(ct);
        var person = await _db.Users.AsNoTracking().Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == request.UserId, ct)
            ?? throw new AppException("Employee was not found.", StatusCodes.Status404NotFound);
        if (!KpiRules.CanRate(_current.UserId, me.Role, me.DepartmentId, person.Id, person.Role, person.DepartmentId))
            throw new AppException(person.Id == _current.UserId
                ? "You cannot rate yourself."
                : "Team leads rate the employees in their own department; the Admin rates team leads.", StatusCodes.Status403Forbidden);
        var kpi = await FindAsync(request.KpiId, ct);
        if (!KpiRules.IsRating(kpi.Measure) || !KpiRules.AppliesTo(kpi, person.Role, person.DepartmentId))
            throw new AppException("That KPI is not rated for this person.");

        var rating = await _db.KpiRatings.FirstOrDefaultAsync(x => x.KpiDefinitionId == kpi.Id && x.UserId == person.Id && x.Year == request.Year && x.Month == request.Month, ct);
        if (rating is null)
        {
            rating = new KpiRating { Id = Guid.NewGuid(), KpiDefinitionId = kpi.Id, UserId = person.Id, Year = request.Year, Month = request.Month };
            _db.KpiRatings.Add(rating);
        }
        rating.Score = Math.Round(request.Score, 1, MidpointRounding.AwayFromZero);
        rating.Comment = comment;
        rating.RatedById = _current.UserId;
        rating.RatedAt = DateTime.UtcNow;
        _audit.Stage(AuditActions.Updated, "KpiRating", rating.Id, $"Rated {person.Name} {rating.Score}/5 on {kpi.Name} for {ReportService.MonthName(request.Year, request.Month)}");
        await _db.SaveChangesAsync(ct);
        return (await BuildAsync([person], request.Year, request.Month, me, ct)).Single();
    }

    private async Task<List<KpiScorecardDto>> BuildAsync(IReadOnlyList<User> people, int year, int month, Viewer me, CancellationToken ct)
        => (await LoadAsync(people, year, month, me, ct)).Cards;

    private async Task<KpiBatch> LoadAsync(IReadOnlyList<User> people, int year, int month, Viewer me, CancellationToken ct)
    {
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var asOf = end.AddDays(-1) < today ? end.AddDays(-1) : today;
        var started = start <= today;
        if (people.Count == 0)
            return new KpiBatch { Year = year, Month = month, Kpis = [], Ratings = [], Raters = [], Started = started, AsOf = asOf };

        var userIds = people.Select(x => x.Id).ToArray();
        var departmentIds = people.Select(x => x.DepartmentId).Distinct().ToList();
        var kpis = Order(await _db.KpiDefinitions.AsNoTracking().Include(x => x.WorkCategory)
            .Where(x => x.IsActive && (x.DepartmentId == null || departmentIds.Contains(x.DepartmentId)))
            .ToListAsync(ct)).ToList();

        var goals = await _db.MonthlyTasks.AsNoTracking()
            .Where(x => userIds.Contains(x.Sheet.UserId) && x.Sheet.Year == year && x.Sheet.Month == month)
            .Select(x => new KpiGoal(x.Sheet.UserId, x.WorkCategoryId, x.Status, x.ProgressPercent, x.EstimatedHours, x.PlannedStartDate, x.PlannedEndDate, x.ActualEndDate))
            .ToListAsync(ct);
        var goalsByUser = goals.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList());

        var minutes = await _db.DailyWorkEntries.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.WorkDate >= start && x.WorkDate < end)
            .GroupBy(x => new { x.UserId, x.WorkDate })
            .Select(g => new { g.Key.UserId, g.Key.WorkDate, Minutes = g.Sum(x => x.DurationMinutes) })
            .ToListAsync(ct);
        var minutesByUser = minutes.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.WorkDate, x => x.Minutes));

        var submissions = await _db.DailySubmissions.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.WorkDate >= start && x.WorkDate < end)
            .Select(x => new { x.UserId, x.WorkDate, x.Status, x.DayType })
            .ToListAsync(ct);
        var marksByUser = submissions.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.WorkDate, x => new ReportService.DayMark(x.Status, x.DayType)));
        var away = await DayMarks.FromAttendanceAsync(_db, userIds, start, end, ct);
        foreach (var ((userId, date), type) in away)
        {
            if (!marksByUser.TryGetValue(userId, out var userMarks)) marksByUser[userId] = userMarks = [];
            userMarks[date] = userMarks.TryGetValue(date, out var found)
                ? found with { DayType = found.DayType ?? type }
                : new ReportService.DayMark(SubmissionStatuses.Pending, type);
        }
        var calendar = await WorkCalendarSet.LoadAsync(_db, start, end, ct);
        var elapsed = ReportService.ElapsedDays(year, month);

        var ratings = await _db.KpiRatings.AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && x.Year == year && x.Month == month)
            .ToListAsync(ct);
        var raterIds = ratings.Select(x => x.RatedById).Distinct().ToList();
        var raters = await _db.Users.AsNoTracking().Where(x => raterIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);

        var batch = new KpiBatch { Year = year, Month = month, Kpis = kpis, Ratings = ratings, Raters = raters, Started = started, AsOf = asOf };
        foreach (var person in people)
        {
            minutesByUser.TryGetValue(person.Id, out var dayMinutes);
            marksByUser.TryGetValue(person.Id, out var marks);
            var days = ReportService.ScoreDays(elapsed, dayMinutes, marks, calendar, person.DepartmentId);
            var input = new KpiInputs(person.Id, person.Role, person.DepartmentId,
                goalsByUser.GetValueOrDefault(person.Id) ?? [], dayMinutes?.Values.Sum() ?? 0, days.Available, days.Submitted);
            batch.Inputs[person.Id] = input;

            var items = kpis.Where(x => KpiRules.AppliesTo(x, person.Role, person.DepartmentId))
                .Select(kpi => ScoreItem(kpi, [input], batch, combined: false))
                .ToList();
            batch.Cards.Add(Card(batch, person.Id, person.Name, person.JobTitle, person.Role, person.Department?.Name, items,
                started && KpiRules.CanRate(_current.UserId, me.Role, me.DepartmentId, person.Id, person.Role, person.DepartmentId)));
        }
        return batch;
    }

    /// <summary>
    /// The whole team's scorecard: each KPI is worked out once from the data of everyone it applies to, added together
    /// (all their goals, hours logged and working days), so it reads exactly like a person's scorecard.
    /// Rated KPIs use the average of the ratings given.
    /// </summary>
    internal static KpiScorecardDto? Combined(KpiBatch batch, IEnumerable<Guid> people, string teamName, string? departmentName)
    {
        var inputs = people.Select(id => batch.Inputs.GetValueOrDefault(id)).OfType<KpiInputs>().ToList();
        if (inputs.Count == 0) return null;
        var items = new List<ScoredItem>();
        foreach (var kpi in batch.Kpis)
        {
            var applies = inputs.Where(x => KpiRules.AppliesTo(kpi, x.Role, x.DepartmentId)).ToList();
            if (applies.Count > 0) items.Add(ScoreItem(kpi, applies, batch, combined: true));
        }
        var title = $"Whole team combined · {inputs.Count} {(inputs.Count == 1 ? "person" : "people")}";
        return Card(batch, Guid.Empty, teamName, title, KpiRules.TeamRole, departmentName, items, canRate: false);
    }

    private static KpiScorecardDto Card(KpiBatch batch, Guid id, string name, string? jobTitle, string role, string? departmentName, List<ScoredItem> items, bool canRate)
    {
        var score = KpiRules.Score(items.Select(x => (x.Weight, x.Achievement)));
        var ratingItems = items.Where(x => x.Measure == KpiMeasures.Rating).ToList();
        return new KpiScorecardDto
        {
            UserId = id,
            Name = name,
            JobTitle = jobTitle,
            Role = role,
            DepartmentName = departmentName,
            Year = batch.Year,
            Month = batch.Month,
            Score = score,
            Band = KpiRules.Band(score),
            StarRating = KpiRules.StarRating(score),
            WeightTotal = items.Sum(x => x.Weight),
            RatingsDue = ratingItems.Sum(x => x.RatingsDue),
            RatingsGiven = ratingItems.Sum(x => x.RatingsGiven),
            CanRate = canRate,
            Items = items.Select(x => x.Item).ToList()
        };
    }

    internal sealed record ScoredItem(KpiScoreItemDto Item, int RatingsDue, int RatingsGiven)
    {
        public int Weight => Item.Weight;
        public decimal? Achievement => Item.Achievement;
        public string Measure => Item.Measure;
    }

    /// <summary>Scores one KPI from one person's data, or from several people's data added together.</summary>
    internal static ScoredItem ScoreItem(KpiDefinition kpi, IReadOnlyList<KpiInputs> inputs, KpiBatch batch, bool combined)
    {
        decimal? actual = null;
        string? basis = null;
        KpiRating? rating = null;
        var started = batch.Started;
        var goals = inputs.SelectMany(x => x.Goals).ToList();
        var kpiGoals = kpi.WorkCategoryId is Guid categoryId && KpiRules.IsGoalBased(kpi.Measure)
            ? goals.Where(x => x.WorkCategoryId == categoryId).ToList()
            : goals;
        var counted = kpiGoals.Where(x => ExecutiveMetrics.CountsTowardPlan(x.Status)).ToList();
        var completed = counted.Count(x => x.Status == TaskStatuses.Completed);
        var noun = kpi.WorkCategory is null ? "goals" : kpi.WorkCategory.Name;
        var loggedHours = WorkMetrics.Hours(inputs.Sum(x => x.LoggedMinutes));
        var plannedHours = goals.Where(x => ExecutiveMetrics.CountsTowardPlan(x.Status)).Sum(x => x.EstimatedHours);
        var available = inputs.Sum(x => x.AvailableDays);
        var submitted = inputs.Sum(x => x.SubmittedDays);
        var dayWord = combined ? "person-days" : "working days";
        var ratingsDue = 0;
        var ratingsGiven = 0;
        switch (kpi.Measure)
        {
            case KpiMeasures.PlanCompletion:
                actual = started ? WorkRecords.PlanCompletion(kpiGoals.Select(x => (x.Status, x.ProgressPercent, x.EstimatedHours))) : null;
                basis = counted.Count == 0 ? "No goals in the plan" : $"{completed} of {counted.Count} {noun} completed";
                break;
            case KpiMeasures.TaskCompletion:
            {
                var progress = KpiRules.TaskProgress(kpiGoals.Select(x => (x.Status, x.ProgressPercent)));
                actual = started ? progress.Percent : null;
                basis = progress.Planned == 0 ? "No goals in the plan" : $"Average progress of {progress.Planned} planned {noun} ({progress.Completed} completed)";
                break;
            }
            case KpiMeasures.ClosureRatio:
                actual = started ? KpiRules.Rate(completed, counted.Count) : null;
                basis = counted.Count == 0 ? $"No {noun} received" : $"{completed} of {counted.Count} closed";
                break;
            case KpiMeasures.ScheduleAdherence:
            {
                var schedule = KpiRules.ScheduleAdherence(kpiGoals.Select(x => (x.Status, x.PlannedStartDate, x.PlannedEndDate, x.ActualEndDate)), batch.AsOf);
                actual = started ? schedule.Percent : null;
                var delay = schedule.ActualDays - schedule.PlannedDays;
                var verdict = delay > 0 ? $"{delay} days late" : delay < 0 ? $"{-delay} days early" : "on plan";
                basis = schedule.PlannedDays == 0 ? "No goals finished or overdue yet" : $"Planned {schedule.PlannedDays} days, took {schedule.ActualDays} ({verdict})";
                break;
            }
            case KpiMeasures.ClosureDays:
            {
                var closure = KpiRules.ClosureDays(counted.Select(x => (x.Status, x.PlannedStartDate, x.ActualEndDate)));
                actual = started ? closure.Average : null;
                basis = closure.Closed == 0 ? $"No {noun} closed yet" : $"Average over {closure.Closed} closed";
                break;
            }
            case KpiMeasures.OnTimeDelivery:
            {
                var onTime = KpiRules.OnTime(kpiGoals.Select(x => (x.Status, x.PlannedEndDate, x.ActualEndDate)), batch.AsOf);
                actual = started ? onTime.Percent : null;
                basis = onTime.Due == 0 ? "No goals due yet" : $"{onTime.OnTime} of {onTime.Due} {noun} on time";
                break;
            }
            case KpiMeasures.HoursAttainment:
                actual = started ? KpiRules.Rate(loggedHours, plannedHours) : null;
                basis = plannedHours == 0 ? "No planned hours" : $"{loggedHours:0.#}h logged of {plannedHours:0.#}h planned";
                break;
            case KpiMeasures.Utilization:
                actual = KpiRules.Rate(loggedHours, available * ReportService.ExpectedHoursPerDay);
                basis = available == 0 ? "No working days yet" : $"{loggedHours:0.#}h logged over {available} {dayWord}";
                break;
            case KpiMeasures.UpdateCompliance:
                actual = KpiRules.Rate(submitted, available);
                basis = available == 0 ? "No working days yet" : $"{submitted} of {available} {dayWord} submitted";
                break;
            case KpiMeasures.Rating:
            {
                var ids = inputs.Select(x => x.UserId).ToHashSet();
                var given = batch.Ratings.Where(x => x.KpiDefinitionId == kpi.Id && ids.Contains(x.UserId)).ToList();
                ratingsDue = inputs.Count;
                ratingsGiven = given.Count;
                if (combined)
                {
                    actual = given.Count == 0 ? null : Math.Round(given.Average(x => x.Score), 1, MidpointRounding.AwayFromZero);
                    basis = given.Count == 0 ? "Nobody rated yet"
                        : $"Average of {given.Count} rating{(given.Count == 1 ? "" : "s")}{(inputs.Count > given.Count ? $" ({inputs.Count - given.Count} not rated yet)" : "")}";
                }
                else
                {
                    rating = given.FirstOrDefault();
                    actual = rating?.Score;
                    basis = rating is null ? "Not rated yet" : null;
                }
                break;
            }
        }
        var achievement = KpiRules.Achievement(actual, kpi.Target, KpiRules.LowerIsBetter(kpi.Measure));
        var item = new KpiScoreItemDto
        {
            KpiId = kpi.Id,
            Name = kpi.Name,
            Description = kpi.Description,
            Measure = kpi.Measure,
            Unit = KpiRules.Unit(kpi.Measure),
            OrganizationWide = kpi.DepartmentId is null,
            LowerIsBetter = KpiRules.LowerIsBetter(kpi.Measure),
            WorkCategoryName = KpiRules.IsGoalBased(kpi.Measure) ? kpi.WorkCategory?.Name : null,
            Target = kpi.Target,
            Weight = kpi.Weight,
            Actual = actual,
            Achievement = achievement,
            StarRating = KpiRules.StarRating(achievement),
            Basis = basis,
            Comment = rating?.Comment,
            RatedByName = rating is null ? null : batch.Raters.GetValueOrDefault(rating.RatedById),
            RatedAt = rating?.RatedAt
        };
        return new ScoredItem(item, ratingsDue, ratingsGiven);
    }

    internal sealed record KpiGoal(Guid UserId, Guid? WorkCategoryId, string Status, int ProgressPercent, decimal EstimatedHours,
        DateOnly PlannedStartDate, DateOnly PlannedEndDate, DateOnly? ActualEndDate);

    /// <summary>What one person's KPIs are worked out from.</summary>
    internal sealed record KpiInputs(Guid UserId, string Role, Guid? DepartmentId, List<KpiGoal> Goals, int LoggedMinutes, int AvailableDays, int SubmittedDays);

    internal sealed class KpiBatch
    {
        public required int Year { get; init; }
        public required int Month { get; init; }
        public required List<KpiDefinition> Kpis { get; init; }
        public required List<KpiRating> Ratings { get; init; }
        public required Dictionary<Guid, string> Raters { get; init; }
        public required bool Started { get; init; }
        public required DateOnly AsOf { get; init; }
        public Dictionary<Guid, KpiInputs> Inputs { get; } = [];
        public List<KpiScorecardDto> Cards { get; } = [];
    }

    // ---- Helpers ----

    private sealed record Viewer(string Role, Guid? DepartmentId, bool OrganizationReports);

    private async Task<Viewer> MeAsync(CancellationToken ct)
    {
        var role = await _db.Users.AsNoTracking().Where(x => x.Id == _current.UserId).Select(x => x.Role).FirstOrDefaultAsync(ct)
            ?? throw new AppException("Your account was not found.", StatusCodes.Status401Unauthorized);
        return new Viewer(role, await _access.MyDepartmentAsync(ct), await _access.CanViewOrganizationReportsAsync(ct));
    }

    private async Task EnsureCanManageAsync(Viewer me, Guid? departmentId, CancellationToken ct)
    {
        if (!KpiRules.CanManage(me.Role, me.DepartmentId, departmentId))
            throw new AppException(me.Role == Roles.TeamLead
                ? "Team leads set KPIs for their own department. Organization-wide KPIs are set by the Admin."
                : "Only the Admin and team leads can set KPIs.", StatusCodes.Status403Forbidden);
        if (departmentId is Guid id && !await _db.Departments.AnyAsync(x => x.Id == id, ct))
            throw new AppException("Department was not found.", StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Checks the work category a KPI counts. Closure measures need one; measures that do not read goals never keep one.
    /// It must be an active category of the KPI's own department (an inactive one may stay if it was already set).
    /// </summary>
    private async Task<Guid?> CategoryAsync(Guid? requested, string measure, Guid? departmentId, Guid? current, CancellationToken ct)
    {
        var categoryId = requested == Guid.Empty ? null : requested;
        if (!KpiRules.IsGoalBased(measure)) return null;
        if (categoryId is null)
        {
            if (KpiRules.NeedsCategory(measure))
                throw new AppException(departmentId is null
                    ? "This measure counts one kind of goal, so add it to a department and choose that department's work category."
                    : "Choose the work category to count, such as HMICN/HMICR.");
            return null;
        }
        if (departmentId is null)
            throw new AppException("Work categories belong to a department. Add this KPI to a department to count one category.");
        var category = await _db.WorkCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == categoryId, ct)
            ?? throw new AppException("Work category was not found.", StatusCodes.Status404NotFound);
        if (category.DepartmentId != departmentId || (!category.IsActive && category.Id != current))
            throw new AppException("Choose an active work category of this KPI's department.");
        return category.Id;
    }

    private async Task<KpiDefinition> FindAsync(Guid id, CancellationToken ct)
        => await _db.KpiDefinitions.Include(x => x.Department).Include(x => x.WorkCategory).FirstOrDefaultAsync(x => x.Id == id && x.IsActive, ct)
           ?? throw new AppException("KPI was not found.", StatusCodes.Status404NotFound);

    private static (string Name, string? Description, string Measure, string AppliesTo, decimal Target, int Weight) Validate(SaveKpiRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0) throw new AppException("Enter a KPI name.");
        if (name.Length > 120) throw new AppException("Keep the KPI name under 120 characters.");
        var description = WorkMetrics.Clean(request.Description);
        if (description?.Length > 500) throw new AppException("Keep the description under 500 characters.");
        WorkMetrics.RequireOneOf(request.Measure, KpiMeasures.All, "Choose what this KPI measures.");
        WorkMetrics.RequireOneOf(request.AppliesTo, KpiAppliesTo.All, "Choose who this KPI applies to.");
        var (min, max) = KpiRules.TargetRange(request.Measure);
        if (request.Target < min || request.Target > max)
            throw new AppException(KpiRules.IsRating(request.Measure) ? "Set a target rating from 1 to 5."
                : KpiRules.LowerIsBetter(request.Measure) ? "Set a target from 0 to 60 days." : "Set a target from 1% to 100%.");
        if (request.Weight is < 1 or > 100) throw new AppException("Set a weight from 1 to 100.");
        return (name, description, request.Measure, request.AppliesTo, Math.Round(request.Target, 1, MidpointRounding.AwayFromZero), request.Weight);
    }

    private static void EnsureMonth(int year, int month)
    {
        if (month is < 1 or > 12) throw new AppException("Month must be between 1 and 12.");
        if (year is < 2000 or > 2100) throw new AppException("Choose a valid year.");
    }

    private static IEnumerable<KpiDefinition> Order(IEnumerable<KpiDefinition> rows)
        => rows.OrderBy(x => x.DepartmentId is null ? 0 : 1).ThenBy(x => x.Department?.Name).ThenBy(x => x.DisplayOrder).ThenBy(x => x.Name);

    private static KpiDefinitionDto Map(KpiDefinition kpi, Viewer me) => new()
    {
        Id = kpi.Id,
        DepartmentId = kpi.DepartmentId,
        DepartmentName = kpi.DepartmentId is null ? "All departments" : kpi.Department?.Name ?? "",
        WorkCategoryId = kpi.WorkCategoryId,
        WorkCategoryName = kpi.WorkCategory?.Name,
        LowerIsBetter = KpiRules.LowerIsBetter(kpi.Measure),
        Name = kpi.Name,
        Description = kpi.Description,
        Measure = kpi.Measure,
        Unit = KpiRules.Unit(kpi.Measure),
        AppliesTo = kpi.AppliesTo,
        Target = kpi.Target,
        Weight = kpi.Weight,
        DisplayOrder = kpi.DisplayOrder,
        CanEdit = KpiRules.CanManage(me.Role, me.DepartmentId, kpi.DepartmentId)
    };
}
