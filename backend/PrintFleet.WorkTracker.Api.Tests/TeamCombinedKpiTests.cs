using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;
using static PrintFleet.WorkTracker.Api.Services.KpiService;

namespace PrintFleet.WorkTracker.Api.Tests;

public class TeamCombinedKpiTests
{
    private static readonly Guid Team = Guid.NewGuid();
    private static readonly Guid OtherTeam = Guid.NewGuid();
    private static readonly Guid ChangeNotes = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 11, 3);

    private static KpiDefinition Kpi(string measure, decimal target, Guid? department = null, Guid? category = null, string appliesTo = KpiAppliesTo.Everyone)
        => new() { Id = Guid.NewGuid(), Name = measure, Measure = measure, Target = target, Weight = 20, DepartmentId = department, WorkCategoryId = category, AppliesTo = appliesTo, IsActive = true };

    private static KpiGoal Goal(Guid user, string status, int progress = 0, Guid? category = null)
        => new(user, category, status, progress, 8, Day, Day.AddDays(2), status == TaskStatuses.Completed ? Day.AddDays(2) : null);

    private static KpiInputs Person(Guid id, int loggedHours, int availableDays, int submittedDays, params KpiGoal[] goals)
        => new(id, Roles.TeamMember, Team, goals.ToList(), loggedHours * 60, availableDays, submittedDays);

    private static KpiBatch Batch(List<KpiDefinition> kpis, List<KpiRating>? ratings = null, params KpiInputs[] people)
    {
        var batch = new KpiBatch { Year = 2026, Month = 11, Kpis = kpis, Ratings = ratings ?? [], Raters = [], Started = true, AsOf = new DateOnly(2026, 11, 30) };
        foreach (var person in people) batch.Inputs[person.UserId] = person;
        return batch;
    }

    [Fact]
    public void Man_days_are_pooled_over_the_whole_team()
    {
        var kpi = Kpi(KpiMeasures.Utilization, 90);
        var a = Person(Guid.NewGuid(), 80, 10, 10);
        var b = Person(Guid.NewGuid(), 40, 10, 10);
        var card = Combined(Batch([kpi], null, a, b), [a.UserId, b.UserId], "Machine Software team", "Machine Software")!;

        var item = Assert.Single(card.Items);
        Assert.Equal(75m, item.Actual); // 120h ÷ (20 person-days × 8h)
        Assert.Equal("120h logged over 20 person-days", item.Basis);
        Assert.Equal(KpiRules.TeamRole, card.Role);
        Assert.Equal("Whole team combined · 2 people", card.JobTitle);
        Assert.False(card.CanRate);
    }

    [Fact]
    public void Closure_ratio_counts_every_change_note_received_by_the_team()
    {
        var kpi = Kpi(KpiMeasures.ClosureRatio, 95, Team, ChangeNotes);
        var a = Person(Guid.NewGuid(), 0, 0, 0, Goal(Guid.Empty, TaskStatuses.Completed, 100, ChangeNotes));
        var b = Person(Guid.NewGuid(), 0, 0, 0,
            Goal(Guid.Empty, TaskStatuses.InProgress, 50, ChangeNotes),
            Goal(Guid.Empty, TaskStatuses.Planned, 0, ChangeNotes),
            Goal(Guid.Empty, TaskStatuses.Planned, 0, ChangeNotes),
            Goal(Guid.Empty, TaskStatuses.Completed, 100)); // another category: not counted
        var card = Combined(Batch([kpi], null, a, b), [a.UserId, b.UserId], "Team", "Team")!;

        var item = Assert.Single(card.Items);
        Assert.Equal(25m, item.Actual); // 1 of 4, not the 50% average of 100% and 0%
        Assert.Equal("1 of 4 closed", item.Basis);
    }

    [Fact]
    public void Rated_kpis_use_the_average_rating_given()
    {
        var kpi = Kpi(KpiMeasures.Rating, 5);
        var a = Person(Guid.NewGuid(), 0, 0, 0);
        var b = Person(Guid.NewGuid(), 0, 0, 0);
        var c = Person(Guid.NewGuid(), 0, 0, 0);
        var ratings = new List<KpiRating>
        {
            new() { KpiDefinitionId = kpi.Id, UserId = a.UserId, Score = 4 },
            new() { KpiDefinitionId = kpi.Id, UserId = b.UserId, Score = 3 }
        };
        var card = Combined(Batch([kpi], ratings, a, b, c), [a.UserId, b.UserId, c.UserId], "Team", "Team")!;

        var item = Assert.Single(card.Items);
        Assert.Equal(3.5m, item.Actual);
        Assert.Equal("Average of 2 ratings (1 not rated yet)", item.Basis);
        Assert.Equal(3, card.RatingsDue);
        Assert.Equal(2, card.RatingsGiven);
    }

    [Fact]
    public void Only_kpis_that_apply_to_someone_in_the_team_are_shown()
    {
        var ours = Kpi(KpiMeasures.UpdateCompliance, 90, Team);
        var theirs = Kpi(KpiMeasures.UpdateCompliance, 90, OtherTeam);
        var leadsOnly = Kpi(KpiMeasures.UpdateCompliance, 90, appliesTo: KpiAppliesTo.TeamLead);
        var a = Person(Guid.NewGuid(), 0, 10, 9);
        var b = Person(Guid.NewGuid(), 0, 10, 7);
        var card = Combined(Batch([ours, theirs, leadsOnly], null, a, b), [a.UserId, b.UserId], "Team", "Team")!;

        var item = Assert.Single(card.Items);
        Assert.Equal(ours.Id, item.KpiId);
        Assert.Equal(80m, item.Actual);
        Assert.Equal("16 of 20 person-days submitted", item.Basis);
    }

    [Fact]
    public void A_team_with_nobody_has_no_combined_scorecard()
        => Assert.Null(Combined(Batch([Kpi(KpiMeasures.Utilization, 90)]), [], "Team", "Team"));

    [Fact]
    public void One_persons_scorecard_still_reads_in_working_days()
    {
        var kpi = Kpi(KpiMeasures.Utilization, 90);
        var a = Person(Guid.NewGuid(), 76, 10, 10);
        var item = ScoreItem(kpi, [a], Batch([kpi], null, a), combined: false).Item;
        Assert.Equal(95m, item.Actual);
        Assert.Equal("76h logged over 10 working days", item.Basis);
    }
}
