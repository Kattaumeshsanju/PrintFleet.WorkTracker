using System.Globalization;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PrintFleet.WorkTracker.Api.Services;

/// <summary>KPI scorecards as PDF: one person's scorecard, or a team summary followed by each person's scorecard.</summary>
public static class KpiPdf
{
    private const string Ink = "#1C2433";
    private const string Muted = "#6B675E";
    private const string Line = "#E6E2D8";

    public static byte[] Scorecard(KpiScorecardDto card) => Document.Create(container =>
    {
        container.Page(page =>
        {
            Setup(page);
            page.Header().Element(header => PersonHeader(header, card));
            page.Content().PaddingVertical(10).Element(content => ScorecardBody(content, card));
            Footer(page, card.Year, card.Month);
        });
    }).GeneratePdf();

    public static byte[] Team(KpiTeamDto team, string? departmentName) => Document.Create(container =>
    {
        var month = ReportService.MonthName(team.Year, team.Month);
        container.Page(page =>
        {
            Setup(page);
            page.Header().Column(column =>
            {
                column.Item().Text($"KPI scorecards  ·  {month}").FontSize(18).SemiBold().FontColor(Ink);
                column.Item().Text(departmentName ?? "All departments").FontSize(10).FontColor(Muted);
            });
            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(8);
                var scored = team.Rows.Count(x => x.Score is not null);
                column.Item().Row(row =>
                {
                    row.Spacing(6);
                    row.RelativeItem().Element(cell => Metric(cell, "Average score", team.AverageScore is null ? "—" : Number(team.AverageScore.Value), $"{scored} of {team.Rows.Count} people have a score"));
                    row.RelativeItem().Element(cell => Metric(cell, "Average rating", Rating(team.AverageStarRating), RatingScale));
                    row.RelativeItem().Element(cell => Metric(cell, "Meets or better", team.Rows.Count(x => x.Score >= 75).ToString(CultureInfo.InvariantCulture), "Score of 75 or more"));
                });
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1.3f);
                    });
                    table.Header(header =>
                    {
                        foreach (var heading in new[] { "Person", "Department", "Score", "Rating", "Band", "Lead ratings" })
                            HeaderCell(header.Cell(), heading);
                    });
                    foreach (var card in team.Rows)
                    {
                        BodyCell(table.Cell(), card.Name);
                        BodyCell(table.Cell(), card.DepartmentName ?? "—");
                        BodyCell(table.Cell(), card.Score is null ? "—" : Number(card.Score.Value), bold: true);
                        BodyCell(table.Cell(), Rating(card.StarRating));
                        BodyCell(table.Cell(), card.Band ?? "No data yet");
                        BodyCell(table.Cell(), card.RatingsDue == 0 ? "—" : $"{card.RatingsGiven} of {card.RatingsDue}");
                    }
                });
                column.Item().Text("Each person's KPIs follow, one page each.").FontSize(8).FontColor(Muted);
            });
            Footer(page, team.Year, team.Month);
        });

        foreach (var card in team.Rows)
        {
            container.Page(page =>
            {
                Setup(page);
                page.Header().Element(header => PersonHeader(header, card));
                page.Content().PaddingVertical(10).Element(content => ScorecardBody(content, card));
                Footer(page, team.Year, team.Month);
            });
        }
    }).GeneratePdf();

    private static void Setup(PageDescriptor page)
    {
        page.Size(PageSizes.A4);
        page.Margin(32);
        page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(Ink));
    }

    private static void PersonHeader(IContainer container, KpiScorecardDto card) => container.Column(column =>
    {
        column.Item().Text($"{card.Name}  ·  {ReportService.MonthName(card.Year, card.Month)}").FontSize(18).SemiBold();
        var role = card.JobTitle ?? (card.Role == Roles.TeamLead ? "Team lead" : "Employee");
        column.Item().Text(card.DepartmentName is null ? $"KPI scorecard  ·  {role}" : $"KPI scorecard  ·  {role}  ·  {card.DepartmentName}").FontSize(10).FontColor(Muted);
    });

    private static void ScorecardBody(IContainer container, KpiScorecardDto card) => container.Column(column =>
    {
        column.Spacing(8);
        column.Item().Row(row =>
        {
            row.Spacing(6);
            row.RelativeItem().Element(cell => Metric(cell, "Overall score", card.Score is null ? "—" : Number(card.Score.Value), "Out of 100"));
            row.RelativeItem().Element(cell => Metric(cell, "Rating", Rating(card.StarRating), RatingScale));
            row.RelativeItem().Element(cell => Metric(cell, "Band", card.Band ?? "No data yet", "90+ Outstanding · 75+ Meets · 60+ Needs improvement"));
            row.RelativeItem().Element(cell => Metric(cell, "Lead ratings", card.RatingsDue == 0 ? "None" : $"{card.RatingsGiven} of {card.RatingsDue}", card.RatingsDue > card.RatingsGiven ? "Some ratings are still to come" : "All rated"));
        });

        if (card.Items.Count == 0)
        {
            column.Item().Text("No KPIs apply to this person yet.").FontColor(Muted);
            return;
        }

        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4.2f);
                columns.RelativeColumn(0.9f);
                columns.RelativeColumn(1.4f);
                columns.RelativeColumn(1.4f);
                columns.RelativeColumn(1.4f);
                columns.RelativeColumn(1.1f);
            });
            table.Header(header =>
            {
                foreach (var heading in new[] { "KPI", "Weight", "Target", "Actual", "Achieved", "Rating" })
                    HeaderCell(header.Cell(), heading);
            });
            foreach (var item in card.Items)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Line).Padding(4).Column(stack =>
                {
                    stack.Item().Text(item.Name).SemiBold();
                    var detail = new List<string>();
                    if (!string.IsNullOrWhiteSpace(item.Description)) detail.Add(item.Description!);
                    if (!string.IsNullOrWhiteSpace(item.Basis)) detail.Add(item.Basis!);
                    if (item.RatedByName is not null) detail.Add(item.Comment is null ? $"Rated by {item.RatedByName}" : $"Rated by {item.RatedByName}: \"{item.Comment}\"");
                    foreach (var line in detail) stack.Item().Text(line).FontSize(7.5f).FontColor(Muted);
                });
                BodyCell(table.Cell(), item.Weight.ToString(CultureInfo.InvariantCulture));
                BodyCell(table.Cell(), Target(item.Target, item.Unit));
                BodyCell(table.Cell(), Value(item.Actual, item.Unit), bold: true);
                BodyCell(table.Cell(), item.Achievement is null ? "—" : Number(item.Achievement.Value) + "%");
                BodyCell(table.Cell(), Rating(item.StarRating));
            }
        });

        column.Item().Text(text =>
        {
            text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Muted));
            text.Line("How it is scored: each KPI scores how much of its target was reached, 0–100% (going past the target adds nothing; for closure time, lower is better).");
            text.Line($"The overall score is the weighted average of the KPIs that have data{(card.WeightTotal != 100 ? $" (weights add up to {card.WeightTotal}, scaled to 100)" : "")}. {RatingScale}.");
        });
    });

    private const string RatingScale = "Rating 1–5: 90%+ = 5, 75%+ = 4, 60%+ = 3, 40%+ = 2, below = 1";

    private static string Rating(int? value) => value is null ? "—" : $"{value} / 5";

    private static string Number(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Value(decimal? value, string unit) => value is null ? "—" : unit switch
    {
        "Rating" => $"{Number(value.Value)} / 5",
        "Days" => $"{Number(value.Value)} days",
        _ => $"{Number(value.Value)}%"
    };

    private static string Target(decimal target, string unit) => unit switch
    {
        "Rating" => $"{Number(target)} / 5",
        "Days" => $"at most {Number(target)} days",
        _ => $"{Number(target)}%"
    };

    private static void Metric(IContainer cell, string label, string value, string hint)
        => cell.Border(0.5f).BorderColor(Line).Padding(6).Column(stack =>
        {
            stack.Item().Text(label).FontSize(8).FontColor(Muted);
            stack.Item().PaddingTop(2).Text(value).FontSize(13).SemiBold();
            stack.Item().PaddingTop(2).Text(hint).FontSize(7).FontColor(Muted);
        });

    private static void HeaderCell(IContainer cell, string text)
        => cell.Background(Ink).Padding(4).AlignMiddle().Text(text).FontSize(9).FontColor(Colors.White).SemiBold();

    private static void BodyCell(IContainer cell, string text, bool bold = false)
    {
        var span = cell.BorderBottom(0.5f).BorderColor(Line).Padding(4).AlignMiddle().Text(text);
        if (bold) span.SemiBold();
    }

    private static void Footer(PageDescriptor page, int year, int month)
        => page.Footer().Row(row =>
        {
            row.RelativeItem().Text($"WorkTracker KPI scorecard  ·  {ReportService.MonthName(year, month)}  ·  printed {DateTime.Now:d MMM yyyy}").FontSize(7.5f).FontColor(Muted);
            row.AutoItem().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Muted));
                text.Span("Page ");
                text.CurrentPageNumber();
            });
        });
}
