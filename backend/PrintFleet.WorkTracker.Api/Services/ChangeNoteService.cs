using Microsoft.EntityFrameworkCore;
using PrintFleet.WorkTracker.Api.Authentication;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IChangeNoteService
{
    Task<ChangeNotesDto> ListAsync(int year, int month, Guid? departmentId, CancellationToken ct);
    Task<ChangeNoteDto> AddAsync(AddChangeNoteRequest request, CancellationToken ct);
    Task SetTesterAsync(Guid userId, bool granted, CancellationToken ct);
    Task<ChangeNoteDto> VerifyAsync(Guid taskId, CancellationToken ct);
    Task<ChangeNoteDto> ReopenAsync(Guid taskId, ReopenChangeNoteRequest request, CancellationToken ct);
    Task DeleteAsync(Guid taskId, CancellationToken ct);
}

/// <summary>
/// Change notes (HMICN/HMICR): a tester, team lead or the Admin raises one into a member's monthly plan as a goal in
/// the department's change category, which the closure KPIs then count.
/// </summary>
public class ChangeNoteService : IChangeNoteService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly IMonthlyWorkService _monthly;
    private readonly IAuditService _audit;
    private readonly IChangeNoteMailer _mailer;
    private readonly IEmailSender _email;

    public ChangeNoteService(AppDbContext db, ICurrentUser current, IMonthlyWorkService monthly, IAuditService audit, IChangeNoteMailer mailer, IEmailSender email)
    {
        _mailer = mailer;
        _email = email;
        _db = db;
        _current = current;
        _monthly = monthly;
        _audit = audit;
    }

    public async Task<ChangeNotesDto> ListAsync(int year, int month, Guid? departmentId, CancellationToken ct)
    {
        if (month is < 1 or > 12 || year is < 2000 or > 2100) throw new AppException("Choose a valid month.");
        var me = await MeAsync(ct);

        var departments = new List<DepartmentOptionDto>();
        Guid department;
        if (me.Role == Roles.Admin)
        {
            departments = await _db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new DepartmentOptionDto { Id = x.Id, Name = x.Name }).ToListAsync(ct);
            var chosen = departmentId is Guid id && id != Guid.Empty ? id : (Guid?)null;
            if (chosen is null)
            {
                // Open the first department that counts change notes, else the first department.
                var withChanges = await ChangeCategoryQuery(null).Select(x => x.DepartmentId).Distinct().ToListAsync(ct);
                chosen = departments.Select(x => (Guid?)x.Id).FirstOrDefault(x => withChanges.Contains(x!.Value)) ?? departments.FirstOrDefault()?.Id;
            }
            department = chosen ?? throw new AppException("There are no departments yet.");
        }
        else
        {
            department = me.DepartmentId ?? throw new AppException("You are not in a department.", StatusCodes.Status403Forbidden);
        }
        if (!ChangeNoteRules.CanOpen(me.Role, me.DepartmentId, me.IsTester, department))
            throw new AppException("Only team leads, testers and the Admin can raise change notes.", StatusCodes.Status403Forbidden);

        var departmentName = await _db.Departments.AsNoTracking().Where(x => x.Id == department).Select(x => x.Name).FirstOrDefaultAsync(ct)
            ?? throw new AppException("Department was not found.", StatusCodes.Status404NotFound);
        var categories = await ChangeCategoryQuery(department).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name)
            .Select(x => new CategoryOptionDto { Id = x.Id, Name = x.Name }).ToListAsync(ct);
        var categoryIds = categories.Select(x => x.Id).ToList();

        var people = await _db.Users.AsNoTracking()
            .Where(x => x.IsActive && x.DepartmentId == department && (x.Role == Roles.TeamMember || x.Role == Roles.TeamLead))
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.Role, x.JobTitle, x.DepartmentId })
            .ToListAsync(ct);
        var peopleIds = people.Select(x => x.Id).ToList();
        var testers = await _db.UserPermissions.AsNoTracking()
            .Where(x => x.Permission == TeamPermissions.ChangeNotes && peopleIds.Contains(x.UserId))
            .Select(x => x.UserId).ToListAsync(ct);

        var start = new DateOnly(year, month, 1);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var rows = await _db.MonthlyTasks.AsNoTracking()
            .Where(x => x.WorkCategoryId != null && categoryIds.Contains(x.WorkCategoryId.Value)
                        && x.Sheet.Year == year && x.Sheet.Month == month && x.Sheet.User.DepartmentId == department)
            .OrderByDescending(x => x.PlannedStartDate).ThenByDescending(x => x.CreatedAt)
            .Select(x => new
            {
                x.Id, x.Sheet.UserId, UserName = x.Sheet.User.Name, CategoryName = x.WorkCategory!.Name, x.Title, x.Description,
                x.Priority, x.PlannedStartDate, x.PlannedEndDate, x.ActualEndDate, x.Status, x.ProgressPercent, x.CreatedBy, x.CreatedAt,
                x.VerifiedById, x.VerifiedAt, x.ReopenCount, x.ReopenReason, x.ReopenedAt, OwnerRole = x.Sheet.User.Role,
                HasEntries = x.DailyEntries.Any()
            })
            .ToListAsync(ct);
        var raiserIds = rows.Select(x => x.CreatedBy).Concat(rows.Where(x => x.VerifiedById != null).Select(x => x.VerifiedById!.Value)).Distinct().ToList();
        var firstTimeRight = ChangeNoteRules.FirstTimeRight(rows.Where(x => x.Status == TaskStatuses.Completed).Select(x => (x.VerifiedAt, x.ReopenCount)));
        var raisers = await _db.Users.AsNoTracking().Where(x => raiserIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);

        return new ChangeNotesDto
        {
            Year = year,
            Month = month,
            DepartmentId = department,
            DepartmentName = departmentName,
            Departments = departments,
            CanManageTesters = me.Role is Roles.Admin or Roles.TeamLead,
            FirstTimeRightPercent = firstTimeRight.Percent,
            VerifiedCount = firstTimeRight.Verified,
            FirstTimeRightCount = firstTimeRight.FirstTime,
            AwaitingVerificationCount = rows.Count(x => ChangeNoteRules.CanVerify(x.Status, x.VerifiedAt)),
            EmailOn = _email.CanSend,
            Categories = categories,
            Members = people.Select(x => new ChangeNoteMemberDto
            {
                Id = x.Id,
                Name = x.Name,
                Role = x.Role,
                JobTitle = x.JobTitle,
                IsTester = x.Role == Roles.TeamMember && testers.Contains(x.Id),
                CanSetTester = ChangeNoteRules.CanManageTesters(me.Role, me.DepartmentId, x.Role, x.DepartmentId) && x.Id != _current.UserId
            }).ToList(),
            Notes = rows.Select(x =>
            {
                var closed = x.Status == TaskStatuses.Completed ? x.ActualEndDate : null;
                var open = x.Status is not (TaskStatuses.Completed or TaskStatuses.Cancelled);
                var mayAct = x.UserId != _current.UserId && ChangeNoteRules.CanRaise(me.Role, me.DepartmentId, me.IsTester, x.OwnerRole, department);
                return new ChangeNoteDto
                {
                    TaskId = x.Id,
                    UserId = x.UserId,
                    UserName = x.UserName,
                    CategoryName = x.CategoryName,
                    Title = x.Title,
                    Description = x.Description,
                    Priority = x.Priority,
                    ReceivedDate = x.PlannedStartDate,
                    DueDate = x.PlannedEndDate,
                    ClosedDate = closed,
                    Status = x.Status,
                    ProgressPercent = x.Status == TaskStatuses.Completed ? 100 : x.ProgressPercent,
                    DaysToClose = closed is null ? null : Math.Max(0, closed.Value.DayNumber - x.PlannedStartDate.DayNumber),
                    Overdue = open && x.PlannedEndDate < today,
                    RaisedByName = raisers.GetValueOrDefault(x.CreatedBy),
                    RaisedAt = x.CreatedAt,
                    Verification = ChangeNoteRules.Verification(x.Status, x.VerifiedAt),
                    VerifiedByName = x.VerifiedById is Guid verifier ? raisers.GetValueOrDefault(verifier) : null,
                    VerifiedAt = x.VerifiedAt,
                    ReopenCount = x.ReopenCount,
                    ReopenReason = x.ReopenReason,
                    ReopenedAt = x.ReopenedAt,
                    CanVerify = mayAct && ChangeNoteRules.CanVerify(x.Status, x.VerifiedAt),
                    CanReopen = mayAct && ChangeNoteRules.CanReopen(x.Status),
                    CanDelete = mayAct && !x.HasEntries
                };
            }).ToList()
        };
    }

    public async Task<ChangeNoteDto> AddAsync(AddChangeNoteRequest request, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var person = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.UserId && x.IsActive, ct)
            ?? throw new AppException("Choose the person the change note is for.", StatusCodes.Status404NotFound);
        if (!ChangeNoteRules.CanRaise(me.Role, me.DepartmentId, me.IsTester, person.Role, person.DepartmentId))
            throw new AppException(ChangeNoteRules.CanReceive(person.Role)
                ? "You can raise change notes only for people in your own department."
                : "Change notes go to employees and team leads.", StatusCodes.Status403Forbidden);

        var title = request.Title?.Trim() ?? "";
        if (title.Length == 0) throw new AppException("Enter the change note number and title, e.g. HMICN-042 Alarm banner text.");
        if (title.Length > ChangeNoteRules.MaxTitle) throw new AppException($"Keep the title under {ChangeNoteRules.MaxTitle} characters.");
        var description = WorkMetrics.Clean(request.Description);
        if (description?.Length > ChangeNoteRules.MaxDescription) throw new AppException($"Keep the details under {ChangeNoteRules.MaxDescription} characters.");
        WorkMetrics.RequireOneOf(request.Priority, Priorities.All, "Choose a priority.");
        if (request.EstimatedHours is < 0 or > 200) throw new AppException("Set the estimated hours from 0 to 200.");
        if (request.ReceivedDate == default) throw new AppException("Enter the date the change note was received.");
        var due = request.DueDate ?? ChangeNoteRules.DefaultDue(request.ReceivedDate);
        if (ChangeNoteRules.CheckDates(request.ReceivedDate, due) is string problem) throw new AppException(problem);

        var category = await ChangeCategoryQuery(person.DepartmentId).FirstOrDefaultAsync(x => x.Id == request.WorkCategoryId, ct)
            ?? throw new AppException("Choose a change note category of this department. The team lead adds one with KPIs → Setup → Add HMI KPI set.");

        var taskId = await _monthly.AddChangeNoteGoalAsync(person.Id, category.Id, title, description, request.Priority, request.ReceivedDate, due, Math.Round(request.EstimatedHours, 2), ct);

        var list = await ListAsync(request.ReceivedDate.Year, request.ReceivedDate.Month, person.DepartmentId, ct);
        return list.Notes.First(x => x.TaskId == taskId);
    }

    public async Task SetTesterAsync(Guid userId, bool granted, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var person = await _db.Users.FirstOrDefaultAsync(x => x.Id == userId, ct)
            ?? throw new AppException("That person was not found.", StatusCodes.Status404NotFound);
        if (person.Id == _current.UserId || !ChangeNoteRules.CanManageTesters(me.Role, me.DepartmentId, person.Role, person.DepartmentId))
            throw new AppException("Team leads choose the testers in their own department; team leads and the Admin can already raise change notes.", StatusCodes.Status403Forbidden);

        var row = await _db.UserPermissions.FirstOrDefaultAsync(x => x.UserId == userId && x.Permission == TeamPermissions.ChangeNotes, ct);
        if (granted && row is null)
        {
            _db.UserPermissions.Add(new UserPermission { UserId = userId, Permission = TeamPermissions.ChangeNotes, GrantedById = _current.UserId, GrantedAt = DateTime.UtcNow });
            _audit.Stage(AuditActions.Updated, "User", person.Id, $"Made {person.Name} a tester (can raise change notes)");
        }
        else if (!granted && row is not null)
        {
            _db.UserPermissions.Remove(row);
            _audit.Stage(AuditActions.Updated, "User", person.Id, $"{person.Name} is no longer a tester");
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ChangeNoteDto> VerifyAsync(Guid taskId, CancellationToken ct)
    {
        var (task, me) = await LoadForActionAsync(taskId, ct);
        if (!ChangeNoteRules.CanVerify(task.Status, task.VerifiedAt))
            throw new AppException(task.VerifiedAt is not null ? "This change note is already verified." : "Only a closed change note can be verified. It is still open.");
        var now = DateTime.UtcNow;
        task.VerifiedById = _current.UserId;
        task.VerifiedAt = now;
        task.UpdatedBy = _current.UserId;
        task.UpdatedAt = now;
        _audit.Stage(AuditActions.Updated, "MonthlyTask", task.Id, $"Verified change note '{task.Title}'");
        await _db.SaveChangesAsync(ct);
        await _mailer.VerifiedAsync(task.Id, ct);
        return await OneAsync(task, me, ct);
    }

    public async Task<ChangeNoteDto> ReopenAsync(Guid taskId, ReopenChangeNoteRequest request, CancellationToken ct)
    {
        var (task, me) = await LoadForActionAsync(taskId, ct);
        if (!ChangeNoteRules.CanReopen(task.Status)) throw new AppException("Only a closed change note can be reopened. It is still open.");
        var reason = WorkMetrics.Clean(request.Reason);
        if (reason is null) throw new AppException("Say why it is reopened, e.g. what failed in the retest.");
        if (reason.Length > ChangeNoteRules.MaxReopenReason) throw new AppException($"Keep the reason under {ChangeNoteRules.MaxReopenReason} characters.");

        var now = DateTime.UtcNow;
        task.Status = TaskStatuses.InProgress;
        task.ProgressPercent = Math.Min(task.ProgressPercent, ChangeNoteRules.ReopenProgressCap);
        task.ActualEndDate = null;
        task.VerifiedById = null;
        task.VerifiedAt = null;
        task.ReopenCount++;
        task.ReopenReason = reason;
        task.ReopenedAt = now;
        task.UpdatedBy = _current.UserId;
        task.UpdatedAt = now;
        _audit.Stage(AuditActions.Updated, "MonthlyTask", task.Id, $"Reopened change note '{task.Title}' (reopen {task.ReopenCount}): {reason}");
        await _db.SaveChangesAsync(ct);
        await _mailer.ReopenedAsync(task.Id, ct);
        return await OneAsync(task, me, ct);
    }

    public async Task DeleteAsync(Guid taskId, CancellationToken ct)
    {
        var (task, _) = await LoadForActionAsync(taskId, ct);
        if (await _db.DailyWorkEntries.AnyAsync(x => x.MonthlyTaskId == taskId, ct))
            throw new AppException("Work has been logged against this change note, so it cannot be removed. Ask the person or the team lead to cancel it instead.");
        _db.MonthlyTasks.Remove(task);
        _audit.Stage(AuditActions.Deleted, "MonthlyTask", task.Id, $"Removed change note '{task.Title}'");
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Loads a change note the current user may verify, reopen or remove: a tester, team lead or the Admin, never its owner.</summary>
    private async Task<(MonthlyTask Task, Viewer Me)> LoadForActionAsync(Guid taskId, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        var task = await _db.MonthlyTasks.Include(x => x.Sheet).ThenInclude(x => x.User).FirstOrDefaultAsync(x => x.Id == taskId, ct)
            ?? throw new AppException("Change note was not found.", StatusCodes.Status404NotFound);
        var owner = task.Sheet.User;
        var isChangeCategory = task.WorkCategoryId is Guid category && await ChangeCategoryQuery(owner.DepartmentId).AnyAsync(x => x.Id == category, ct);
        if (!task.IsChangeNote && !isChangeCategory) throw new AppException("That goal is not a change note.", StatusCodes.Status404NotFound);
        if (owner.Id == _current.UserId) throw new AppException("A change note in your own plan is verified by the tester or your team lead.", StatusCodes.Status403Forbidden);
        if (!ChangeNoteRules.CanRaise(me.Role, me.DepartmentId, me.IsTester, owner.Role, owner.DepartmentId))
            throw new AppException("Only the department's testers, its team lead and the Admin can verify, reopen or remove change notes.", StatusCodes.Status403Forbidden);
        return (task, me);
    }

    private async Task<ChangeNoteDto> OneAsync(MonthlyTask task, Viewer me, CancellationToken ct)
    {
        var list = await ListAsync(task.Sheet.Year, task.Sheet.Month, me.Role == Roles.Admin ? task.Sheet.User.DepartmentId : null, ct);
        return list.Notes.First(x => x.TaskId == task.Id);
    }

    /// <summary>Active work categories that an active closure KPI counts: these are the change note categories.</summary>
    private IQueryable<WorkCategory> ChangeCategoryQuery(Guid? departmentId)
    {
        var closure = new[] { KpiMeasures.ClosureRatio, KpiMeasures.ClosureDays };
        var counted = _db.KpiDefinitions.Where(k => k.IsActive && k.WorkCategoryId != null && closure.Contains(k.Measure)).Select(k => k.WorkCategoryId!.Value);
        var query = _db.WorkCategories.AsNoTracking().Where(x => x.IsActive && counted.Contains(x.Id));
        return departmentId is Guid id ? query.Where(x => x.DepartmentId == id) : query;
    }

    private sealed record Viewer(string Role, Guid? DepartmentId, bool IsTester);

    private async Task<Viewer> MeAsync(CancellationToken ct)
    {
        var me = await _db.Users.AsNoTracking().Where(x => x.Id == _current.UserId && x.IsActive).Select(x => new { x.Role, x.DepartmentId }).FirstOrDefaultAsync(ct)
            ?? throw new AppException("Your account was not found.", StatusCodes.Status401Unauthorized);
        var tester = await _db.UserPermissions.AsNoTracking().AnyAsync(x => x.UserId == _current.UserId && x.Permission == TeamPermissions.ChangeNotes, ct);
        return new Viewer(me.Role, me.DepartmentId, tester);
    }
}
