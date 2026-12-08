using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Services;

namespace PrintFleet.WorkTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/change-notes")]
public class ChangeNoteController : ControllerBase
{
    private readonly IChangeNoteService _notes;

    public ChangeNoteController(IChangeNoteService notes) => _notes = notes;

    [HttpGet]
    public async Task<ActionResult<ChangeNotesDto>> List([FromQuery] int year, [FromQuery] int month, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var today = DateTime.Today;
        return Ok(await _notes.ListAsync(year == 0 ? today.Year : year, month == 0 ? today.Month : month, departmentId, ct));
    }

    [HttpPost]
    public async Task<ActionResult<ChangeNoteDto>> Add(AddChangeNoteRequest request, CancellationToken ct)
        => Ok(await _notes.AddAsync(request, ct));

    [HttpPost("{taskId:guid}/verify")]
    public async Task<ActionResult<ChangeNoteDto>> Verify(Guid taskId, CancellationToken ct)
        => Ok(await _notes.VerifyAsync(taskId, ct));

    [HttpPost("{taskId:guid}/reopen")]
    public async Task<ActionResult<ChangeNoteDto>> Reopen(Guid taskId, ReopenChangeNoteRequest request, CancellationToken ct)
        => Ok(await _notes.ReopenAsync(taskId, request, ct));

    [HttpDelete("{taskId:guid}")]
    public async Task<IActionResult> Delete(Guid taskId, CancellationToken ct)
    {
        await _notes.DeleteAsync(taskId, ct);
        return NoContent();
    }

    [HttpPut("testers/{userId:guid}")]
    public async Task<IActionResult> SetTester(Guid userId, SetTesterRequest request, CancellationToken ct)
    {
        await _notes.SetTesterAsync(userId, request.Granted, ct);
        return NoContent();
    }
}
