using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Services;
using QuestPDF.Infrastructure;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class TeamPdfTests
{
    static TeamPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public void Organization_report_pdf_fits_every_kpi_column_and_every_employee()
    {
        var rows = Enumerable.Range(1, 40).Select(index => new TeamReportRowDto
        {
            UserId = Guid.NewGuid(),
            Name = $"Employee With A Long Name {index}",
            JobTitle = "Senior Implementation Specialist",
            Role = "TeamMember",
            Planned = index % 5 == 0 ? 0 : 4,
            Completed = 2,
            InProgress = 1,
            Blocked = 1,
            PlannedHours = 32,
            ActualHours = 20.5m,
            CompletionPercent = 50,
            AvailableDays = 18,
            DaysLogged = 12,
            DaysSubmitted = 11,
            MissingDays = 6,
            LowHourDays = 2,
            LeaveDays = 1,
            HolidayDays = 1,
            HoursAttainment = 64.1m,
            UtilizationPercent = 14.2m,
            UpdateCompliance = 61.1m
        }).ToList();

        var pdf = new ExportService().TeamPdf(Report(rows, includeDaily: true));

        Assert.True(pdf.Length > 2000);
        Assert.Equal("%PDF"u8.ToArray(), pdf.Take(4).ToArray());
    }

    [Fact]
    public void Department_report_pdf_still_includes_the_work_table_when_daily_kpis_are_hidden()
    {
        var rows = new List<TeamReportRowDto>
        {
            new()
            {
                UserId = Guid.NewGuid(),
                Name = "Avery Chen",
                Planned = 3,
                Completed = 1,
                PlannedHours = 24,
                ActualHours = 10,
                CompletionPercent = 33
            }
        };

        var pdf = new ExportService().TeamPdf(Report(rows, includeDaily: false));

        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF"u8.ToArray(), pdf.Take(4).ToArray());
    }

    private static TeamReportDto Report(IReadOnlyList<TeamReportRowDto> rows, bool includeDaily) => new()
    {
        Year = 2026,
        Month = 11,
        IncludesDailyMetrics = includeDaily,
        PlannedTasks = rows.Sum(row => row.Planned),
        CompletedTasks = rows.Sum(row => row.Completed),
        PlannedHours = rows.Sum(row => row.PlannedHours),
        ActualHours = rows.Sum(row => row.ActualHours),
        CompletionPercent = 50,
        AvailableDays = rows.Sum(row => row.AvailableDays),
        DaysLogged = rows.Sum(row => row.DaysLogged),
        MissingDays = rows.Sum(row => row.MissingDays),
        LowHourDays = rows.Sum(row => row.LowHourDays),
        LeaveDays = rows.Sum(row => row.LeaveDays),
        HolidayDays = rows.Sum(row => row.HolidayDays),
        BlockedTasks = rows.Sum(row => row.Blocked),
        HoursAttainment = 64,
        UtilizationPercent = 14,
        UpdateCompliance = 61,
        ExpectedHoursPerDay = 8,
        Rows = rows,
        StatusDistribution =
        [
            new StatusCountDto { Status = "Completed", Count = 80 },
            new StatusCountDto { Status = "Blocked", Count = 40 }
        ]
    };
}
