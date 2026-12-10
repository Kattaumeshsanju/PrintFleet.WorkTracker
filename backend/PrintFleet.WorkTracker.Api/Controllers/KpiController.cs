using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;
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

    [HttpGet("scorecards/me/pdf")]
    public async Task<IActionResult> MinePdf([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => PersonPdf(await _kpis.ScorecardAsync(null, year, month, ct));

    [HttpGet("scorecards/{userId:guid}/pdf")]
    public async Task<IActionResult> PersonPdf(Guid userId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => PersonPdf(await _kpis.ScorecardAsync(userId, year, month, ct));

    [HttpGet("scorecards/pdf")]
    public async Task<IActionResult> TeamPdf([FromQuery] int year, [FromQuery] int month, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var team = await _kpis.TeamAsync(year, month, departmentId, ct);
        var departments = team.Rows.Select(x => x.DepartmentName).Distinct().ToList();
        var department = team.Combined?.DepartmentName ?? (departmentId is not null && departments.Count == 1 ? departments[0] : null);
        var name = $"kpi-scorecards-{(department is null ? "team" : Slug(department))}-{year}-{month:00}";
        return File(KpiPdf.Team(team, department), "application/pdf", $"{name}.pdf");
    }

    [HttpGet("scorecards/combined/pdf")]
    public async Task<IActionResult> CombinedPdf([FromQuery] int year, [FromQuery] int month, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var team = await _kpis.TeamAsync(year, month, departmentId, ct);
        if (team.Combined is null)
            throw new AppException("Choose a department to make a whole-team report.");
        var name = $"kpi-whole-team-{Slug(team.Combined.DepartmentName ?? "team")}-{year}-{month:00}";
        return File(KpiPdf.TeamCombined(team), "application/pdf", $"{name}.pdf");
    }

    [HttpGet("departments")]
    public async Task<ActionResult<KpiOrganizationDto>> Departments([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => Ok(await _kpis.DepartmentsAsync(year, month, ct));

    [HttpGet("departments/pdf")]
    public async Task<IActionResult> DepartmentsPdf([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => File(KpiPdf.Departments(await _kpis.DepartmentsAsync(year, month, ct)), "application/pdf", $"kpi-team-report-{year}-{month:00}.pdf");

    private FileContentResult PersonPdf(KpiScorecardDto card)
        => File(KpiPdf.Scorecard(card), "application/pdf", $"kpi-scorecard-{Slug(card.Name)}-{card.Year}-{card.Month:00}.pdf");

    private static string Slug(string value)
    {
        var chars = value.Trim().ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
        return new string(chars).Trim('-');
    }

    [HttpPut("ratings")]
    public async Task<ActionResult<KpiScorecardDto>> Rate(SaveKpiRatingRequest request, CancellationToken ct)
        => Ok(await _kpis.RateAsync(request, ct));
}
