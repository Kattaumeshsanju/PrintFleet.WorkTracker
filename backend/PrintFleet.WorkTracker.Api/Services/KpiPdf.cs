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
                column.Item().Text(team.Combined is null
                    ? "Each person's KPIs follow, one page each."
                    : "The whole team's KPIs combined follow, then each person's KPIs, one page each.").FontSize(8).FontColor(Muted);
            });
            Footer(page, team.Year, team.Month);
        });

        if (team.Combined is { } combined) CombinedPage(container, combined);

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

    /// <summary>The team report: every department side by side, then one page per department with its KPIs and people.</summary>
    public static byte[] Departments(KpiOrganizationDto report) => Document.Create(container =>
    {
        var month = ReportService.MonthName(report.Year, report.Month);
        container.Page(page =>
        {
            Setup(page);
            page.Header().Column(column =>
            {
                column.Item().Text($"KPI team report  ·  {month}").FontSize(18).SemiBold().FontColor(Ink);
                column.Item().Text("Team-wise scoring across all departments").FontSize(10).FontColor(Muted);
            });
            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(10);
                var scoredTeams = report.Departments.Count(x => x.AverageScore is not null);
                column.Item().Row(row =>
                {
                    row.Spacing(6);
                    row.RelativeItem().Element(cell => Metric(cell, "Organisation score", Score(report.AverageScore), report.Band ?? "No data yet"));
                    row.RelativeItem().Element(cell => Metric(cell, "Organisation rating", Rating(report.AverageStarRating), "Average of everyone scored"));
                    row.RelativeItem().Element(cell => Metric(cell, "Teams scored", $"{scoredTeams} of {report.Departments.Count}", "Departments with a score"));
                    row.RelativeItem().Element(cell => Metric(cell, "People scored", $"{report.Scored} of {report.People}", "Employees and team leads"));
                });

                if (report.Departments.Count == 0)
                {
                    column.Item().Text("There are no active employees or team leads.").FontColor(Muted);
                    return;
                }

                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(28);
                        columns.RelativeColumn(2.6f);
                        columns.RelativeColumn(2.2f);
                        columns.RelativeColumn(0.9f);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1.4f);
                        columns.RelativeColumn(0.8f);
                        columns.RelativeColumn(0.8f);
                    });
                    table.Header(header =>
                    {
                        foreach (var heading in new[] { "#", "Team", "Team lead", "People", "Score", "Rating", "Band", "Range", "75+", "<60" })
                            HeaderCell(header.Cell(), heading);
                    });
                    foreach (var team in report.Departments)
                    {
                        BodyCell(table.Cell(), team.Rank?.ToString(CultureInfo.InvariantCulture) ?? "—");
                        BodyCell(table.Cell(), team.DepartmentName, bold: true);
                        BodyCell(table.Cell(), team.TeamLeads.Count == 0 ? "—" : string.Join(", ", team.TeamLeads));
                        BodyCell(table.Cell(), $"{team.Scored}/{team.People}");
                        BodyCell(table.Cell(), Score(team.AverageScore), bold: true);
                        BodyCell(table.Cell(), Rating(team.StarRating));
                        BodyCell(table.Cell(), team.Band ?? "No data yet");
                        BodyCell(table.Cell(), team.LowestScore is null ? "—" : $"{Number(team.LowestScore.Value)}–{Number(team.HighestScore!.Value)}");
                        BodyCell(table.Cell(), team.MeetsOrBetter.ToString(CultureInfo.InvariantCulture));
                        BodyCell(table.Cell(), team.NeedAttention.ToString(CultureInfo.InvariantCulture));
                    }
                });

                var scored = report.Departments.Where(x => x.AverageScore is not null).ToList();
                if (scored.Count > 0)
                {
                    column.Item().PaddingTop(4).Text("Average score by team").SemiBold();
                    column.Item().Column(bars =>
                    {
                        bars.Spacing(4);
                        foreach (var team in scored)
                        {
                            var value = (float)Math.Clamp(team.AverageScore!.Value, 0, 100);
                            bars.Item().Row(row =>
                            {
                                row.ConstantItem(130).AlignMiddle().Text(team.DepartmentName).FontSize(8.5f);
                                row.RelativeItem().AlignMiddle().Height(11).Row(bar =>
                                {
                                    if (value > 0) bar.RelativeItem(value).Background(BarColor(team.AverageScore));
                                    if (value < 100) bar.RelativeItem(100 - value).Background("#F1EFE9");
                                });
                                row.ConstantItem(40).AlignMiddle().AlignRight().Text(Number(team.AverageScore.Value)).FontSize(8.5f).SemiBold();
                            });
                        }
                    });
                }

                column.Item().Text(text =>
                {
                    text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Muted));
                    text.Line("A team's score is the average overall KPI score of its people who have data. Range is the lowest to highest person score.");
                    text.Line($"Bands: 90+ Outstanding · 75+ Meets expectations · 60+ Needs improvement · below 60 Below expectations. {RatingScale}.");
                    text.Line("Each team's KPIs and people follow, one page per team.");
                });
            });
            Footer(page, report.Year, report.Month, "KPI team report");
        });

        foreach (var team in report.Departments)
        {
            container.Page(page =>
            {
                Setup(page);
                page.Header().Column(column =>
                {
                    column.Item().Text($"{team.DepartmentName}  ·  {month}").FontSize(18).SemiBold();
                    var lead = team.TeamLeads.Count == 0 ? "No team lead" : $"Team lead: {string.Join(", ", team.TeamLeads)}";
                    var rank = team.Rank is null ? "Not ranked yet" : $"Rank {team.Rank} of {report.Departments.Count(x => x.Rank is not null)}";
                    column.Item().Text($"KPI team report  ·  {lead}  ·  {rank}").FontSize(10).FontColor(Muted);
                });
                page.Content().PaddingVertical(10).Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Row(row =>
                    {
                        row.Spacing(6);
                        row.RelativeItem().Element(cell => Metric(cell, "Team score", Score(team.AverageScore), team.Band ?? "No data yet"));
                        row.RelativeItem().Element(cell => Metric(cell, "Team rating", Rating(team.StarRating), $"{team.Scored} of {team.People} people scored"));
                        row.RelativeItem().Element(cell => Metric(cell, "Meets or better", $"{team.MeetsOrBetter}", team.NeedAttention == 0 ? "Nobody under 60" : $"{team.NeedAttention} under 60"));
                        row.RelativeItem().Element(cell => Metric(cell, "Lead ratings", team.RatingsDue == 0 ? "None" : $"{team.RatingsGiven} of {team.RatingsDue}", team.RatingsDue > team.RatingsGiven ? "Some ratings are still to come" : "All rated"));
                    });

                    column.Item().PaddingTop(2).Text("KPIs (team average)").SemiBold();
                    if (team.Kpis.Count == 0)
                        column.Item().Text("No KPIs apply to this team yet.").FontColor(Muted);
                    else
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(4);
                                columns.RelativeColumn(0.9f);
                                columns.RelativeColumn(1.5f);
                                columns.RelativeColumn(1.4f);
                                columns.RelativeColumn(1.3f);
                                columns.RelativeColumn(1);
                                columns.RelativeColumn(1.1f);
                            });
                            table.Header(header =>
                            {
                                foreach (var heading in new[] { "KPI", "Weight", "Target", "Average", "Achieved", "Rating", "Data" })
                                    HeaderCell(header.Cell(), heading);
                            });
                            foreach (var kpi in team.Kpis)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(Line).Padding(4).Column(stack =>
                                {
                                    stack.Item().Text(kpi.Name).SemiBold();
                                    if (kpi.OrganizationWide) stack.Item().Text("Organization-wide").FontSize(7.5f).FontColor(Muted);
                                });
                                BodyCell(table.Cell(), kpi.Weight.ToString(CultureInfo.InvariantCulture));
                                BodyCell(table.Cell(), Target(kpi.Target, kpi.Unit));
                                BodyCell(table.Cell(), Value(kpi.AverageActual, kpi.Unit), bold: true);
                                BodyCell(table.Cell(), kpi.AverageAchievement is null ? "—" : Number(kpi.AverageAchievement.Value) + "%");
                                BodyCell(table.Cell(), Rating(kpi.StarRating));
                                BodyCell(table.Cell(), $"{kpi.WithData} of {kpi.AppliesTo}");
                            }
                        });

                    column.Item().PaddingTop(4).Text("People").SemiBold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(2.4f);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(1.3f);
                        });
                        table.Header(header =>
                        {
                            foreach (var heading in new[] { "Person", "Role", "Score", "Rating", "Band", "Lead ratings" })
                                HeaderCell(header.Cell(), heading);
                        });
                        foreach (var person in team.Members)
                        {
                            BodyCell(table.Cell(), person.Name, bold: true);
                            BodyCell(table.Cell(), person.JobTitle ?? (person.Role == Roles.TeamLead ? "Team lead" : "Employee"));
                            BodyCell(table.Cell(), Score(person.Score), bold: true);
                            BodyCell(table.Cell(), Rating(person.StarRating));
                            BodyCell(table.Cell(), person.Band ?? "No data yet");
                            BodyCell(table.Cell(), person.RatingsDue == 0 ? "—" : $"{person.RatingsGiven} of {person.RatingsDue}");
                        }
                    });

                    column.Item().Text("Average: the KPI's average result over the people with data. Achieved: the average share of the target reached, 0–100%. Data: people with a result, of those the KPI applies to.")
                        .FontSize(7.5f).FontColor(Muted);
                });
                Footer(page, report.Year, report.Month, "KPI team report");
            });

            if (team.Combined is { } combined) CombinedPage(container, combined, "KPI team report");
        }
    }).GeneratePdf();

    /// <summary>
    /// The whole-team report: the team's KPIs worked out from everyone's data added together, then each person's
    /// overall score for context.
    /// </summary>
    public static byte[] TeamCombined(KpiTeamDto team) => Document.Create(container =>
    {
        var card = team.Combined ?? throw new InvalidOperationException("No combined scorecard.");
        var month = ReportService.MonthName(team.Year, team.Month);
        var leads = team.CombinedMembers.Where(x => x.Role == Roles.TeamLead).Select(x => x.Name).ToList();
        var scored = team.CombinedMembers.Where(x => x.Score is not null).Select(x => x.Score!.Value).ToList();
        decimal? average = scored.Count == 0 ? null : Math.Round(scored.Average(), 1, MidpointRounding.AwayFromZero);
        container.Page(page =>
        {
            Setup(page);
            page.Header().Column(column =>
            {
                column.Item().Text($"{card.DepartmentName ?? card.Name}  ·  {month}").FontSize(18).SemiBold();
                var lead = leads.Count == 0 ? "No team lead" : $"Team lead: {string.Join(", ", leads)}";
                column.Item().Text($"Whole-team KPI report  ·  {lead}  ·  {team.CombinedMembers.Count} {(team.CombinedMembers.Count == 1 ? "person" : "people")}").FontSize(10).FontColor(Muted);
            });
            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(8);
                column.Item().Text("Every KPI is worked out once from the whole team's data added together: all goals, hours logged and working days of the people it applies to. Rated KPIs use the average of the ratings given.")
                    .FontSize(8).FontColor(Muted);
                column.Item().Element(content => ScorecardBody(content, card));

                column.Item().PaddingTop(6).Text("People").SemiBold();
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2.4f);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(1);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1.3f);
                    });
                    table.Header(header =>
                    {
                        foreach (var heading in new[] { "Person", "Role", "Score", "Rating", "Band", "Lead ratings" })
                            HeaderCell(header.Cell(), heading);
                    });
                    foreach (var person in team.CombinedMembers)
                    {
                        BodyCell(table.Cell(), person.Name, bold: true);
                        BodyCell(table.Cell(), person.JobTitle ?? (person.Role == Roles.TeamLead ? "Team lead" : "Employee"));
                        BodyCell(table.Cell(), Score(person.Score), bold: true);
                        BodyCell(table.Cell(), Rating(person.StarRating));
                        BodyCell(table.Cell(), person.Band ?? "No data yet");
                        BodyCell(table.Cell(), person.RatingsDue == 0 ? "—" : $"{person.RatingsGiven} of {person.RatingsDue}");
                    }
                });
                column.Item().Text($"Average of people's overall scores: {Score(average)} ({scored.Count} of {team.CombinedMembers.Count} scored). This can differ from the whole-team score above, which works each KPI out from the team's data added together.")
                    .FontSize(7.5f).FontColor(Muted);
            });
            Footer(page, team.Year, team.Month, "Whole-team KPI report");
        });
    }).GeneratePdf();

    /// <summary>A whole team's KPIs from everyone's data added together, laid out like a person's scorecard.</summary>
    private static void CombinedPage(IDocumentContainer container, KpiScorecardDto card, string footer = "KPI scorecard") => container.Page(page =>
    {
        Setup(page);
        page.Header().Element(header => PersonHeader(header, card));
        page.Content().PaddingVertical(10).Column(column =>
        {
            column.Spacing(6);
            column.Item().Text("Every KPI is worked out once from the whole team's data added together: all goals, hours logged and working days of the people it applies to. Rated KPIs use the average of the ratings given.")
                .FontSize(8).FontColor(Muted);
            column.Item().Element(content => ScorecardBody(content, card));
        });
        Footer(page, card.Year, card.Month, footer);
    });

    private static string Score(decimal? value) => value is null ? "—" : Number(value.Value);

    private static string BarColor(decimal? score) => score switch
    {
        >= 90 => "#2F855A",
        >= 75 => "#3B7DD8",
        >= 60 => "#D69E2E",
        _ => "#C53030"
    };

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
        if (card.Role == KpiRules.TeamRole)
        {
            column.Item().Text($"KPI scorecard  ·  {role}").FontSize(10).FontColor(Muted);
            return;
        }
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
            column.Item().Text(card.Role == KpiRules.TeamRole ? "No KPIs apply to this team yet." : "No KPIs apply to this person yet.").FontColor(Muted);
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

    private static void Footer(PageDescriptor page, int year, int month, string title = "KPI scorecard")
        => page.Footer().Row(row =>
        {
            row.RelativeItem().Text($"WorkTracker {title}  ·{ReportService.MonthName(year, month)}  ·  printed {DateTime.Now:d MMM yyyy}").FontSize(7.5f).FontColor(Muted);
            row.AutoItem().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Muted));
                text.Span("Page ");
                text.CurrentPageNumber();
            });
        });
}
