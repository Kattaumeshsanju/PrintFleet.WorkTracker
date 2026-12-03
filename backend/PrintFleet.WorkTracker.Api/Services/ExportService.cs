using System.Globalization;
using ClosedXML.Excel;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IExportService
{
    byte[] MonthlyExcel(MonthlyReportDto report);
    byte[] MonthlyPdf(MonthlyReportDto report);
    byte[] TeamExcel(TeamReportDto report);
    byte[] TeamPdf(TeamReportDto report);
    byte[] DailyExcel(DayViewDto day);
    byte[] DailyPdf(DayViewDto day);
    byte[] MonthTimelinePdf(MonthTimelineDto timeline);
    byte[] RangeExcel(RangeReportDto report);
    byte[] RangePdf(RangeReportDto report);
    byte[] InitiativesExcel(IReadOnlyList<InitiativeDto> rows);
}

public class ExportService : IExportService
{
    public byte[] InitiativesExcel(IReadOnlyList<InitiativeDto> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Initiatives");
        var headers = new[] { "Number", "Title", "Department", "Work category", "Project", "Status", "Priority", "Research stage", "Owner", "Target start", "Target completion", "Remarks" };
        for (var column = 0; column < headers.Length; column++) sheet.Cell(1, column + 1).Value = headers[column];
        var row = 2;
        foreach (var item in rows)
        {
            sheet.Cell(row, 1).Value = item.Number;
            sheet.Cell(row, 2).Value = item.Title;
            sheet.Cell(row, 3).Value = item.DepartmentName;
            sheet.Cell(row, 4).Value = item.WorkCategoryName ?? "";
            sheet.Cell(row, 5).Value = item.ProjectName ?? "";
            sheet.Cell(row, 6).Value = StatusText.Of(item.Status);
            sheet.Cell(row, 7).Value = item.Priority;
            sheet.Cell(row, 8).Value = item.ResearchStage ?? "";
            sheet.Cell(row, 9).Value = item.OwnerName ?? "";
            sheet.Cell(row, 10).Value = item.TargetStart?.ToString("yyyy-MM-dd") ?? "";
            sheet.Cell(row, 11).Value = item.TargetEnd?.ToString("yyyy-MM-dd") ?? "";
            sheet.Cell(row, 12).Value = item.Remarks ?? "";
            row++;
        }
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public byte[] MonthlyExcel(MonthlyReportDto report)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Monthly Report");
        var row = 1;
        sheet.Cell(row, 1).Value = "Employee";
        sheet.Cell(row, 2).Value = report.Employee.Name;
        sheet.Cell(row, 3).Value = "Month";
        sheet.Cell(row++, 4).Value = ReportService.MonthName(report.Year, report.Month);
        sheet.Cell(row, 1).Value = "Planned tasks";
        sheet.Cell(row, 2).Value = report.PlannedTasks;
        sheet.Cell(row, 3).Value = "Completed";
        sheet.Cell(row++, 4).Value = report.Completed;
        sheet.Cell(row, 1).Value = "Planned hours";
        sheet.Cell(row, 2).Value = report.PlannedHours;
        sheet.Cell(row, 3).Value = "Actual hours";
        sheet.Cell(row++, 4).Value = report.ActualHours;
        sheet.Cell(row, 1).Value = "Completion %";
        sheet.Cell(row, 2).Value = report.CompletionPercent;
        sheet.Cell(row, 3).Value = "Average daily hours";
        sheet.Cell(row++, 4).Value = report.AverageDailyHours;
        row++;
        WriteHeader(sheet, row, "Task", "Project", "Priority", "Status", "Planned start", "Planned end", "Estimated hours", "Actual hours", "Remarks");
        foreach (var task in report.Tasks)
        {
            row++;
            sheet.Cell(row, 1).Value = task.Title;
            sheet.Cell(row, 2).Value = task.ProjectName ?? "";
            sheet.Cell(row, 3).Value = task.Priority;
            sheet.Cell(row, 4).Value = StatusText.Of(task.Status);
            sheet.Cell(row, 5).Value = task.PlannedStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            sheet.Cell(row, 6).Value = task.PlannedEndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            sheet.Cell(row, 7).Value = task.EstimatedHours;
            sheet.Cell(row, 8).Value = task.ActualHours;
            sheet.Cell(row, 9).Value = task.Remarks ?? "";
        }

        var hours = workbook.AddWorksheet("Daily Hours");
        WriteHeader(hours, 1, "Date", "Hours", "Minutes", "Submitted", "Week off");
        var hourRow = 1;
        foreach (var point in report.DailyHours)
        {
            hourRow++;
            hours.Cell(hourRow, 1).Value = point.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            hours.Cell(hourRow, 2).Value = WorkMetrics.Hours(point.Minutes);
            hours.Cell(hourRow, 3).Value = point.Minutes;
            hours.Cell(hourRow, 4).Value = point.Submitted ? "Yes" : "No";
            hours.Cell(hourRow, 5).Value = point.IsWeekend ? "Yes" : "No";
        }

        sheet.Columns().AdjustToContents();
        hours.Columns().AdjustToContents();
        return Save(workbook);
    }

    public byte[] TeamExcel(TeamReportDto report)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Team Report");
        sheet.Cell(1, 1).Value = "Month";
        sheet.Cell(1, 2).Value = ReportService.MonthName(report.Year, report.Month);
        sheet.Cell(2, 1).Value = "Includes team lead";
        sheet.Cell(2, 2).Value = report.IncludesSelf ? "Yes" : "No";
        sheet.Cell(3, 1).Value = "Completion %";
        sheet.Cell(3, 2).Value = report.CompletionPercent;
        WriteHeader(sheet, 5, "Employee", "Role", "Planned", "Completed", "In progress", "On hold", "Cancelled", "Planned hours", "Actual hours", "Completion %");
        var row = 5;
        foreach (var item in report.Rows)
        {
            row++;
            sheet.Cell(row, 1).Value = item.Name;
            sheet.Cell(row, 2).Value = item.Role;
            sheet.Cell(row, 3).Value = item.Planned;
            sheet.Cell(row, 4).Value = item.Completed;
            sheet.Cell(row, 5).Value = item.InProgress;
            sheet.Cell(row, 6).Value = item.Blocked;
            sheet.Cell(row, 7).Value = item.Cancelled;
            sheet.Cell(row, 8).Value = item.PlannedHours;
            sheet.Cell(row, 9).Value = item.ActualHours;
            sheet.Cell(row, 10).Value = item.CompletionPercent;
        }
        sheet.Columns().AdjustToContents();

        var kpi = workbook.AddWorksheet("KPIs");
        kpi.Cell(1, 1).Value = "How these KPIs are calculated";
        kpi.Cell(2, 1).Value = "Plan completion";
        kpi.Cell(2, 2).Value = "Share of estimated hours marked done on goals that are not cancelled. A completed goal counts as 100%. Logged time does not change it.";
        kpi.Cell(3, 1).Value = "Hours attainment";
        kpi.Cell(3, 2).Value = "Logged hours divided by planned hours on the monthly tasks.";
        kpi.Cell(4, 1).Value = "Utilization";
        kpi.Cell(4, 2).Value = $"Logged hours divided by {report.ExpectedHoursPerDay:0} hours for each weekday that is not Holiday or Leave, up to today.";
        kpi.Cell(5, 1).Value = "Update compliance";
        kpi.Cell(5, 2).Value = "Weekdays with a submitted timeline, excluding Holiday and Leave, up to today.";
        kpi.Cell(6, 1).Value = "Low-hour day";
        kpi.Cell(6, 2).Value = "A weekday with some time logged, but under 6 hours, and not marked Holiday or Leave.";
        kpi.Cell(8, 1).Value = "Team plan completion";
        kpi.Cell(8, 2).Value = report.CompletionPercent;
        kpi.Cell(9, 1).Value = "Team hours attainment";
        kpi.Cell(9, 2).Value = report.HoursAttainment;
        kpi.Cell(10, 1).Value = "Team utilization";
        kpi.Cell(10, 2).Value = report.UtilizationPercent;
        kpi.Cell(11, 1).Value = "Team update compliance";
        kpi.Cell(11, 2).Value = report.UpdateCompliance;
        kpi.Cell(12, 1).Value = "Missing days";
        kpi.Cell(12, 2).Value = report.MissingDays;
        kpi.Cell(13, 1).Value = "Tasks on hold";
        kpi.Cell(13, 2).Value = report.BlockedTasks;
        WriteHeader(kpi, 15, "Employee", "Plan completion", "Hours attainment", "Utilization", "Update compliance", "Available days", "Days logged", "Missing", "Low hours", "Leave", "Holiday", "On hold");
        var kpiRow = 15;
        foreach (var item in report.Rows)
        {
            kpiRow++;
            kpi.Cell(kpiRow, 1).Value = item.Name;
            kpi.Cell(kpiRow, 2).Value = item.CompletionPercent;
            kpi.Cell(kpiRow, 3).Value = item.HoursAttainment;
            kpi.Cell(kpiRow, 4).Value = item.UtilizationPercent;
            kpi.Cell(kpiRow, 5).Value = item.UpdateCompliance;
            kpi.Cell(kpiRow, 6).Value = item.AvailableDays;
            kpi.Cell(kpiRow, 7).Value = item.DaysLogged;
            kpi.Cell(kpiRow, 8).Value = item.MissingDays;
            kpi.Cell(kpiRow, 9).Value = item.LowHourDays;
            kpi.Cell(kpiRow, 10).Value = item.LeaveDays;
            kpi.Cell(kpiRow, 11).Value = item.HolidayDays;
            kpi.Cell(kpiRow, 12).Value = item.Blocked;
        }
        kpi.Columns().AdjustToContents();
        return Save(workbook);
    }

    public byte[] DailyExcel(DayViewDto day)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Daily Report");
        sheet.Cell(1, 1).Value = "Employee";
        sheet.Cell(1, 2).Value = day.UserName;
        sheet.Cell(2, 1).Value = "Date";
        sheet.Cell(2, 2).Value = day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        sheet.Cell(3, 1).Value = "Total";
        sheet.Cell(3, 2).Value = WorkMetrics.FormatMinutes(day.TotalMinutes);
        sheet.Cell(4, 1).Value = "Submission";
        sheet.Cell(4, 2).Value = day.SubmissionStatus;
        WriteHeader(sheet, 6, "Start", "End", "Duration", "Monthly task", "Project", "Activity", "Status", "Remarks");
        var row = 6;
        foreach (var entry in day.Entries)
        {
            row++;
            sheet.Cell(row, 1).Value = entry.StartTime;
            sheet.Cell(row, 2).Value = entry.EndTime;
            sheet.Cell(row, 3).Value = WorkMetrics.FormatMinutes(entry.DurationMinutes);
            sheet.Cell(row, 4).Value = entry.MonthlyTaskTitle;
            sheet.Cell(row, 5).Value = entry.ProjectName ?? "";
            sheet.Cell(row, 6).Value = entry.Description;
            sheet.Cell(row, 7).Value = StatusText.Of(entry.Status);
            sheet.Cell(row, 8).Value = entry.Remarks ?? "";
        }
        sheet.Columns().AdjustToContents();
        return Save(workbook);
    }

    public byte[] MonthlyPdf(MonthlyReportDto report) => Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Text($"{report.Employee.Name}  ·  {ReportService.MonthName(report.Year, report.Month)}").FontSize(18).SemiBold();
            page.Content().PaddingVertical(12).Column(column =>
            {
                column.Spacing(4);
                column.Item().Text($"Planned tasks {report.PlannedTasks}    Completed {report.Completed}    In progress {report.InProgress}    On hold {report.Blocked}    Cancelled {report.Cancelled}");
                column.Item().Text($"Planned hours {report.PlannedHours:0.##}    Actual hours {report.ActualHours:0.##}    Average daily {report.AverageDailyHours:0.#}    Completion {report.CompletionPercent:0.#}%");
                column.Item().PaddingTop(8).Text("Tasks").FontSize(13).SemiBold();
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "Task");
                        HeaderCell(header.Cell(), "Project");
                        HeaderCell(header.Cell(), "Status");
                        HeaderCell(header.Cell(), "Hours");
                    });
                    foreach (var task in report.Tasks)
                    {
                        BodyCell(table.Cell(), task.Title);
                        BodyCell(table.Cell(), task.ProjectName ?? "—");
                        BodyCell(table.Cell(), StatusText.Of(task.Status));
                        BodyCell(table.Cell(), $"{task.ActualHours:0.##} / {task.EstimatedHours:0.##}");
                    }
                });
            });
            Footer(page);
        });
    }).GeneratePdf();

    public byte[] TeamPdf(TeamReportDto report) => Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(28);
            page.DefaultTextStyle(x => x.FontSize(9));
            page.Header().Column(header =>
            {
                header.Item().Text($"Work report  ·  {ReportService.MonthName(report.Year, report.Month)}").FontSize(16).SemiBold();
                header.Item().Text(report.IncludesSelf
                    ? "Includes the signed-in person's own work."
                    : "Team members only. The signed-in lead is excluded.").FontSize(8).FontColor("#6B675E");
            });
            page.Content().PaddingVertical(8).Column(column =>
            {
                column.Spacing(8);
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });
                    if (report.IncludesDailyMetrics)
                    {
                        MetricCell(table.Cell(), "Plan completion", PlanText(report.CompletionPercent, report.PlannedTasks), report.PlannedTasks == 0 ? "Cancelled goals are not counted." : $"{report.CompletedTasks} of {report.PlannedTasks} fully complete, weighted by estimated hours.");
                        MetricCell(table.Cell(), "Hours attainment", Pct(report.HoursAttainment), $"{Hours(report.ActualHours)} logged of {Hours(report.PlannedHours)} planned.");
                        MetricCell(table.Cell(), "Utilization", Pct(report.UtilizationPercent), $"{report.ExpectedHoursPerDay:0}h expected on {report.AvailableDays} available days.");
                        MetricCell(table.Cell(), "Update compliance", Pct(report.UpdateCompliance), $"{report.MissingDays} missing days · {report.LowHourDays} under 6h · {report.BlockedTasks} on hold.");
                    }
                    else
                    {
                        MetricCell(table.Cell(), "Plan completion", PlanText(report.CompletionPercent, report.PlannedTasks), report.PlannedTasks == 0 ? "Cancelled goals are not counted." : $"{report.CompletedTasks} of {report.PlannedTasks} fully complete, weighted by estimated hours.");
                        MetricCell(table.Cell(), "Planned hours", Hours(report.PlannedHours), "Estimated hours on goals that are not cancelled.");
                        MetricCell(table.Cell(), "Logged hours", Hours(report.ActualHours), report.PlannedHours == 0 ? "No planned hours this month." : $"{Pct(report.HoursAttainment)} of the plan.");
                        MetricCell(table.Cell(), "Goals on hold", report.BlockedTasks.ToString(CultureInfo.InvariantCulture), "Goals still marked on hold.");
                    }
                });

                if (report.IncludesDailyMetrics)
                {
                    column.Item().PaddingTop(4).Text("KPI by employee").FontSize(13).SemiBold();
                    column.Item().Text($"Counted through today. Every day is expected except days marked Week off, Leave or Holiday, and dates on the Holiday Calendar. Utilization is logged hours against {report.ExpectedHoursPerDay:0} hours a day. A low-hour day has some time logged, but under 6 hours.").FontSize(8).FontColor("#6B675E");
                    column.Item().Table(KpiTable);
                }

                column.Item().PaddingTop(4).Text("Work by employee").FontSize(13).SemiBold();
                column.Item().Table(WorkTable);

                column.Item().PaddingTop(4).Text("Tasks by status").FontSize(13).SemiBold();
                if (report.StatusDistribution.Count == 0)
                    column.Item().Text("No goals in this report.").FontSize(8).FontColor("#6B675E");
                else
                    column.Item().Table(StatusTable);
            });
            Footer(page);
        });

        void KpiTable(TableDescriptor table)
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(2.4f);
                for (var i = 0; i < 11; i++) columns.RelativeColumn();
            });
            table.Header(header =>
            {
                foreach (var title in new[] { "Employee", "Plan", "Attainment", "Utilization", "Updates", "Available", "Logged", "Missing", "Low", "Leave", "Holiday", "On hold" })
                    HeaderCell(header.Cell(), title, 7.5f);
            });
            foreach (var item in report.Rows)
            {
                BodyCell(table.Cell(), item.Name, 7.5f);
                BodyCell(table.Cell(), PlanText(item.CompletionPercent, item.Planned), 7.5f);
                BodyCell(table.Cell(), Pct(item.HoursAttainment), 7.5f);
                BodyCell(table.Cell(), Pct(item.UtilizationPercent), 7.5f);
                BodyCell(table.Cell(), Pct(item.UpdateCompliance), 7.5f);
                BodyCell(table.Cell(), item.AvailableDays.ToString(CultureInfo.InvariantCulture), 7.5f);
                BodyCell(table.Cell(), $"{item.DaysLogged}/{item.AvailableDays}", 7.5f);
                BodyCell(table.Cell(), item.MissingDays.ToString(CultureInfo.InvariantCulture), 7.5f);
                BodyCell(table.Cell(), item.LowHourDays.ToString(CultureInfo.InvariantCulture), 7.5f);
                BodyCell(table.Cell(), item.LeaveDays.ToString(CultureInfo.InvariantCulture), 7.5f);
                BodyCell(table.Cell(), item.HolidayDays.ToString(CultureInfo.InvariantCulture), 7.5f);
                BodyCell(table.Cell(), item.Blocked.ToString(CultureInfo.InvariantCulture), 7.5f);
            }
        }

        void WorkTable(TableDescriptor table)
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.RelativeColumn();
                columns.RelativeColumn();
                columns.RelativeColumn(1.3f);
                columns.RelativeColumn(1.2f);
                columns.RelativeColumn(1.2f);
            });
            table.Header(header =>
            {
                HeaderCell(header.Cell(), "Employee", 8);
                HeaderCell(header.Cell(), "Planned", 8);
                HeaderCell(header.Cell(), "Completed", 8);
                HeaderCell(header.Cell(), "Planned hours", 8);
                HeaderCell(header.Cell(), "Logged", 8);
                HeaderCell(header.Cell(), "Completion", 8);
            });
            foreach (var item in report.Rows)
            {
                table.Cell().BorderBottom(0.5f).BorderColor("#E6E2D8").Padding(3).Column(stack =>
                {
                    stack.Item().Text(item.Name).FontSize(8);
                    if (!string.IsNullOrWhiteSpace(item.JobTitle))
                        stack.Item().Text(item.JobTitle).FontSize(7).FontColor("#6B675E");
                });
                BodyCell(table.Cell(), item.Planned.ToString(CultureInfo.InvariantCulture), 8);
                BodyCell(table.Cell(), item.Completed.ToString(CultureInfo.InvariantCulture), 8);
                BodyCell(table.Cell(), Hours(item.PlannedHours), 8);
                BodyCell(table.Cell(), Hours(item.ActualHours), 8);
                BodyCell(table.Cell(), PlanText(item.CompletionPercent, item.Planned), 8);
            }
        }

        void StatusTable(TableDescriptor table)
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3);
                columns.ConstantColumn(80);
            });
            table.Header(header =>
            {
                HeaderCell(header.Cell(), "Status", 8);
                HeaderCell(header.Cell(), "Goals", 8);
            });
            foreach (var item in report.StatusDistribution)
            {
                BodyCell(table.Cell(), StatusText.Of(item.Status), 8);
                BodyCell(table.Cell(), item.Count.ToString(CultureInfo.InvariantCulture), 8);
            }
        }
    }).GeneratePdf();

    public byte[] DailyPdf(DayViewDto day) => Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Text($"{day.UserName}  ·  {day.Date:dd MMMM yyyy}").FontSize(18).SemiBold();
            page.Content().PaddingVertical(12).Column(column =>
            {
                column.Spacing(4);
                column.Item().Text($"Total {WorkMetrics.FormatMinutes(day.TotalMinutes)}    Status {day.SubmissionStatus}");
                column.Item().PaddingTop(8).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(70);
                        columns.ConstantColumn(55);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(3);
                        columns.RelativeColumn();
                    });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "Time");
                        HeaderCell(header.Cell(), "Duration");
                        HeaderCell(header.Cell(), "Task");
                        HeaderCell(header.Cell(), "Activity");
                        HeaderCell(header.Cell(), "Status");
                    });
                    foreach (var entry in day.Entries)
                    {
                        BodyCell(table.Cell(), $"{entry.StartTime}–{entry.EndTime}");
                        BodyCell(table.Cell(), WorkMetrics.FormatMinutes(entry.DurationMinutes));
                        BodyCell(table.Cell(), entry.MonthlyTaskTitle);
                        BodyCell(table.Cell(), entry.Description);
                        BodyCell(table.Cell(), StatusText.Of(entry.Status));
                    }
                });
            });
            Footer(page);
        });
    }).GeneratePdf();

    public byte[] MonthTimelinePdf(MonthTimelineDto timeline) => Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Text($"{timeline.UserName}  ·  {ReportService.MonthName(timeline.Year, timeline.Month)}").FontSize(18).SemiBold();
            page.Content().PaddingVertical(12).Column(column =>
            {
                column.Spacing(8);
                column.Item().Text($"Daily timeline from {timeline.Days[0].Date:dd MMM yyyy} to {timeline.Days[^1].Date:dd MMM yyyy}    Total {WorkMetrics.FormatMinutes(timeline.TotalMinutes)}");
                foreach (var day in timeline.Days)
                {
                    column.Item().Column(block =>
                    {
                        block.Spacing(2);
                        block.Item().Text(DayHeading(day)).SemiBold();
                        if (day.Entries.Count == 0)
                        {
                            block.Item().Text(day.DayType == DayTypes.WeekOff ? "Week off" : day.DayType ?? "No activities").FontColor("#6B675E");
                            return;
                        }

                        block.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(70);
                                columns.ConstantColumn(55);
                                columns.RelativeColumn(2);
                                columns.RelativeColumn(3);
                                columns.RelativeColumn();
                            });
                            table.Header(header =>
                            {
                                HeaderCell(header.Cell(), "Time");
                                HeaderCell(header.Cell(), "Duration");
                                HeaderCell(header.Cell(), "Task");
                                HeaderCell(header.Cell(), "Activity");
                                HeaderCell(header.Cell(), "Status");
                            });
                            foreach (var entry in day.Entries)
                            {
                                BodyCell(table.Cell(), $"{entry.StartTime}–{entry.EndTime}");
                                BodyCell(table.Cell(), WorkMetrics.FormatMinutes(entry.DurationMinutes));
                                BodyCell(table.Cell(), entry.MonthlyTaskTitle);
                                BodyCell(table.Cell(), entry.Description);
                                BodyCell(table.Cell(), StatusText.Of(entry.Status));
                            }
                        });
                    });
                }
            });
            Footer(page);
        });
    }).GeneratePdf();

    public byte[] RangeExcel(RangeReportDto report)
    {
        using var workbook = new XLWorkbook();
        var summary = workbook.AddWorksheet("Summary");
        summary.Cell(1, 1).Value = "Employee";
        summary.Cell(1, 2).Value = report.Employee.Name;
        summary.Cell(2, 1).Value = "Start date";
        summary.Cell(2, 2).Value = report.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        summary.Cell(3, 1).Value = "End date";
        summary.Cell(3, 2).Value = report.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        summary.Cell(4, 1).Value = "Activities";
        summary.Cell(4, 2).Value = report.ActivityCount;
        summary.Cell(5, 1).Value = "Total hours";
        summary.Cell(5, 2).Value = report.TotalHours;
        summary.Cell(6, 1).Value = "Total";
        summary.Cell(6, 2).Value = WorkMetrics.FormatMinutes(report.TotalMinutes);
        if (report.ActivityCount == 0)
            summary.Cell(8, 1).Value = "No activities in this date range.";
        else
        {
            WriteHeader(summary, 8, "Project", "Activities", "Hours", "Minutes");
            var row = 8;
            foreach (var project in report.Projects)
            {
                row++;
                summary.Cell(row, 1).Value = project.ProjectName;
                summary.Cell(row, 2).Value = project.ActivityCount;
                summary.Cell(row, 3).Value = project.TotalHours;
                summary.Cell(row, 4).Value = project.TotalMinutes;
            }
        }

        var activities = workbook.AddWorksheet("Activities");
        WriteHeader(activities, 1, "Date", "Start", "End", "Duration", "Project", "Monthly task", "Activity", "Status", "Remarks");
        if (report.ActivityCount == 0)
            activities.Cell(2, 1).Value = "No activities in this date range.";
        else
        {
            var row = 1;
            foreach (var entry in report.Activities)
            {
                row++;
                activities.Cell(row, 1).Value = entry.WorkDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                activities.Cell(row, 2).Value = entry.StartTime;
                activities.Cell(row, 3).Value = entry.EndTime;
                activities.Cell(row, 4).Value = WorkMetrics.FormatMinutes(entry.DurationMinutes);
                activities.Cell(row, 5).Value = entry.ProjectName ?? "No project";
                activities.Cell(row, 6).Value = entry.MonthlyTaskTitle;
                activities.Cell(row, 7).Value = entry.Description;
                activities.Cell(row, 8).Value = StatusText.Of(entry.Status);
                activities.Cell(row, 9).Value = entry.Remarks ?? "";
            }
        }

        summary.Columns().AdjustToContents();
        activities.Columns().AdjustToContents();
        return Save(workbook);
    }

    public byte[] RangePdf(RangeReportDto report) => Document.Create(container =>
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Text($"{report.Employee.Name}  ·  {report.From:dd MMM yyyy} to {report.To:dd MMM yyyy}").FontSize(16).SemiBold();
            page.Content().PaddingVertical(12).Column(column =>
            {
                column.Spacing(4);
                column.Item().Text($"Activities {report.ActivityCount}    Total {WorkMetrics.FormatMinutes(report.TotalMinutes)}    Hours {report.TotalHours:0.##}");
                column.Item().PaddingTop(8).Text("Projects").FontSize(13).SemiBold();
                if (report.Projects.Count == 0)
                    column.Item().Text("No activities in this date range.").FontColor("#6B675E");
                else
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });
                        table.Header(header =>
                        {
                            HeaderCell(header.Cell(), "Project");
                            HeaderCell(header.Cell(), "Activities");
                            HeaderCell(header.Cell(), "Hours");
                        });
                        foreach (var project in report.Projects)
                        {
                            BodyCell(table.Cell(), project.ProjectName);
                            BodyCell(table.Cell(), project.ActivityCount.ToString(CultureInfo.InvariantCulture));
                            BodyCell(table.Cell(), project.TotalHours.ToString("0.##", CultureInfo.InvariantCulture));
                        }
                    });
                }

                column.Item().PaddingTop(10).Text("Activities").FontSize(13).SemiBold();
                if (report.Activities.Count == 0)
                    column.Item().Text("No activities in this date range.").FontColor("#6B675E");
                else
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(58);
                            columns.ConstantColumn(68);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(3);
                            columns.ConstantColumn(48);
                        });
                        table.Header(header =>
                        {
                            HeaderCell(header.Cell(), "Date");
                            HeaderCell(header.Cell(), "Time");
                            HeaderCell(header.Cell(), "Project");
                            HeaderCell(header.Cell(), "Activity");
                            HeaderCell(header.Cell(), "Hours");
                        });
                        foreach (var entry in report.Activities)
                        {
                            BodyCell(table.Cell(), entry.WorkDate.ToString("dd MMM", CultureInfo.InvariantCulture));
                            BodyCell(table.Cell(), $"{entry.StartTime}–{entry.EndTime}");
                            BodyCell(table.Cell(), entry.ProjectName ?? "No project");
                            BodyCell(table.Cell(), entry.Description);
                            BodyCell(table.Cell(), WorkMetrics.FormatMinutes(entry.DurationMinutes));
                        }
                    });
                }
            });
            Footer(page);
        });
    }).GeneratePdf();

    private static string DayHeading(DayViewDto day)
    {
        var mark = day.DayType is null ? "" : $"    {day.DayType}";
        var status = day.SubmissionStatus == SubmissionStatuses.Submitted ? "    Submitted" : "";
        return $"{day.Date:ddd dd MMM}    {WorkMetrics.FormatMinutes(day.TotalMinutes)}{mark}{status}";
    }

    private static void WriteHeader(IXLWorksheet sheet, int row, params string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = sheet.Cell(row, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1C2433");
            cell.Style.Font.FontColor = XLColor.White;
        }
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void HeaderCell(IContainer cell, string text)
        => HeaderCell(cell, text, 10);

    private static void HeaderCell(IContainer cell, string text, float size)
        => cell.Background("#1C2433").Padding(3).AlignMiddle().Text(text).FontSize(size).FontColor(Colors.White).SemiBold();

    private static void BodyCell(IContainer cell, string text)
        => BodyCell(cell, text, 10);

    private static void BodyCell(IContainer cell, string text, float size)
        => cell.BorderBottom(0.5f).BorderColor("#E6E2D8").Padding(3).AlignMiddle().Text(text).FontSize(size);

    private static void MetricCell(IContainer cell, string label, string value, string hint)
        => cell.Border(0.5f).BorderColor("#E6E2D8").Padding(6).Column(stack =>
        {
            stack.Item().Text(label).FontSize(8).FontColor("#6B675E");
            stack.Item().PaddingTop(2).Text(value).FontSize(13).SemiBold();
            stack.Item().PaddingTop(2).Text(hint).FontSize(7.5f).FontColor("#6B675E");
        });

    private static string Pct(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string PlanText(decimal percent, int planned) => planned == 0 ? "No goals" : Pct(percent);

    private static string Hours(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "h";

    private static void Footer(PageDescriptor page)
        => page.Footer().AlignRight().Text(text =>
        {
            text.Span("WorkTracker  ·  Page ");
            text.CurrentPageNumber();
        });
}
