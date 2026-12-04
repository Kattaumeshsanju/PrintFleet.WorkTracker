namespace PrintFleet.WorkTracker.Api.DTOs;

public class ChangeNotesDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    /// <summary>Departments the Admin can switch between. Empty for everyone else.</summary>
    public List<DepartmentOptionDto> Departments { get; set; } = [];
    public bool CanManageTesters { get; set; }
    /// <summary>Work categories that KPIs count as change notes (closure ratio or closure time).</summary>
    public List<CategoryOptionDto> Categories { get; set; } = [];
    public List<ChangeNoteMemberDto> Members { get; set; } = [];
    public List<ChangeNoteDto> Notes { get; set; } = [];
}

public class ChangeNoteMemberDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string? JobTitle { get; set; }
    public bool IsTester { get; set; }
    public bool CanSetTester { get; set; }
}

public class ChangeNoteDto
{
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Priority { get; set; } = "";
    public DateOnly ReceivedDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public string Status { get; set; } = "";
    public int ProgressPercent { get; set; }
    /// <summary>Days from received to closed; null while open.</summary>
    public int? DaysToClose { get; set; }
    public bool Overdue { get; set; }
    public string? RaisedByName { get; set; }
    public DateTime RaisedAt { get; set; }
}

public class AddChangeNoteRequest
{
    public Guid UserId { get; set; }
    public Guid WorkCategoryId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Priority { get; set; } = "Medium";
    public DateOnly ReceivedDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public decimal EstimatedHours { get; set; }
}

public class SetTesterRequest
{
    public bool Granted { get; set; }
}
