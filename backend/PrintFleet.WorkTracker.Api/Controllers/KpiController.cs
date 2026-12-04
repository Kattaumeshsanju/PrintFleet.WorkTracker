using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Services;

namespace PrintFleet.WorkTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/kpis")]
public class KpiController : ControllerBase
{
    private readonly IKpiService _kpis;

    public KpiController(IKpiService kpis) => _kpis = kpis;

    [HttpGet]
    public async Task<ActionResult<KpiSetupDto>> Setup(CancellationToken ct)
        => Ok(await _kpis.SetupAsync(ct));

    [HttpPost]
    public async Task<ActionResult<KpiDefinitionDto>> Create(SaveKpiRequest request, CancellationToken ct)
        => Ok(await _kpis.CreateAsync(request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<KpiDefinitionDto>> Update(Guid id, SaveKpiRequest request, CancellationToken ct)
        => Ok(await _kpis.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await _kpis.RemoveAsync(id, ct);
        return NoContent();
    }

    [HttpPost("starter-set")]
    public async Task<IActionResult> StarterSet(CancellationToken ct)
        => Ok(new { added = await _kpis.AddStarterSetAsync(ct) });

    [HttpPost("hmi-set")]
    public async Task<IActionResult> HmiSet([FromBody] AddKpiSetRequest request, CancellationToken ct)
        => Ok(new { added = await _kpis.AddHmiSetAsync(request, ct) });

    [HttpGet("scorecards/me")]
    public async Task<ActionResult<KpiScorecardDto>> Mine([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => Ok(await _kpis.ScorecardAsync(null, year, month, ct));

    [HttpGet("scorecards/{userId:guid}")]
    public async Task<ActionResult<KpiScorecardDto>> Person(Guid userId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => Ok(await _kpis.ScorecardAsync(userId, year, month, ct));

    [HttpGet("scorecards")]
    public async Task<ActionResult<KpiTeamDto>> Team([FromQuery] int year, [FromQuery] int month, [FromQuery] Guid? departmentId, CancellationToken ct)
        => Ok(await _kpis.TeamAsync(year, month, departmentId, ct));

    [HttpPut("ratings")]
    public async Task<ActionResult<KpiScorecardDto>> Rate(SaveKpiRatingRequest request, CancellationToken ct)
        => Ok(await _kpis.RateAsync(request, ct));
}
