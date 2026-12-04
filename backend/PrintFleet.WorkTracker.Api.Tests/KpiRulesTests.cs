using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class KpiRulesTests
{
    private static readonly Guid Design = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid Lifestyle = Guid.Parse("30000000-0000-0000-0000-000000000002");

    [Fact]
    public void Achievement_is_capped_at_the_target_and_empty_without_data()
    {
        Assert.Equal(50m, KpiRules.Achievement(40, 80));
        Assert.Equal(100m, KpiRules.Achievement(95, 80));
        Assert.Equal(75m, KpiRules.Achievement(3, 4));
        Assert.Null(KpiRules.Achievement(null, 80));
        Assert.Equal(0m, KpiRules.Achievement(0, 80));
    }

    [Fact]
    public void Lower_is_better_scores_full_marks_within_the_target_and_less_when_slower()
    {
        Assert.True(KpiRules.LowerIsBetter(KpiMeasures.ClosureDays));
        Assert.False(KpiRules.LowerIsBetter(KpiMeasures.ClosureRatio));
        Assert.Equal(100m, KpiRules.Achievement(1.5m, 2, lowerIsBetter: true));
        Assert.Equal(100m, KpiRules.Achievement(2, 2, lowerIsBetter: true));
        Assert.Equal(50m, KpiRules.Achievement(4, 2, lowerIsBetter: true));
        Assert.Equal(0m, KpiRules.Achievement(3, 0, lowerIsBetter: true));
        Assert.Null(KpiRules.Achievement(null, 2, lowerIsBetter: true));
        Assert.Equal("Days", KpiRules.Unit(KpiMeasures.ClosureDays));
    }

    [Fact]
    public void Schedule_adherence_follows_the_hmi_format()
    {
        var asOf = new DateOnly(2026, 12, 20);
        var goals = new (string, DateOnly, DateOnly, DateOnly?)[]
        {
            // Planned 10 days (1–10), finished on the 12th: took 12, 2 days late.
            (TaskStatuses.Completed, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12)),
            // Planned 10 days, finished on the 8th: took 8, 2 days early.
            (TaskStatuses.Completed, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 8)),
            (TaskStatuses.InProgress, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 25), null),  // not due yet
            (TaskStatuses.Cancelled, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), null),     // not counted
        };
        var (percent, planned, taken) = KpiRules.ScheduleAdherence(goals, asOf);
        Assert.Equal(20, planned);
        Assert.Equal(20, taken);
        Assert.Equal(100m, percent);

        // A = 10, B = 15, C = 5 → (10 − 5) ÷ 10 = 50%. Open and overdue: counted up to today.
        var overdue = new (string, DateOnly, DateOnly, DateOnly?)[]
        {
            (TaskStatuses.InProgress, new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 15), null),
        };
        Assert.Equal(50m, KpiRules.ScheduleAdherence(overdue, asOf).Percent);

        // Very late: never below zero.
        var veryLate = new (string, DateOnly, DateOnly, DateOnly?)[]
        {
            (TaskStatuses.Completed, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 10)),
        };
        Assert.Equal(0m, KpiRules.ScheduleAdherence(veryLate, asOf).Percent);
        Assert.Null(KpiRules.ScheduleAdherence([], asOf).Percent);
    }

    [Fact]
    public void Closure_days_average_from_received_to_closed()
    {
        var goals = new (string, DateOnly, DateOnly?)[]
        {
            (TaskStatuses.Completed, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1)),  // same day: 0
            (TaskStatuses.Completed, new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 5)),  // 3 days
            (TaskStatuses.InProgress, new DateOnly(2026, 12, 3), null),                      // still open
        };
        var (average, closed) = KpiRules.ClosureDays(goals);
        Assert.Equal(1.5m, average);
        Assert.Equal(2, closed);
        Assert.Null(KpiRules.ClosureDays([]).Average);
    }

    [Fact]
    public void Task_progress_averages_each_planned_task_once()
    {
        var goals = new (string, int)[]
        {
            (TaskStatuses.Completed, 80),   // completed counts 100
            (TaskStatuses.Completed, 100),
            (TaskStatuses.InProgress, 50),
            (TaskStatuses.Planned, 0),
            (TaskStatuses.Cancelled, 0),    // not counted
        };
        var (percent, completed, planned) = KpiRules.TaskProgress(goals);
        Assert.Equal(62.5m, percent);
        Assert.Equal(2, completed);
        Assert.Equal(4, planned);
        Assert.Null(KpiRules.TaskProgress([]).Percent);
    }

    [Fact]
    public void Scores_turn_into_a_one_to_five_rating()
    {
        Assert.Equal(5, KpiRules.StarRating(100));
        Assert.Equal(5, KpiRules.StarRating(90));
        Assert.Equal(4, KpiRules.StarRating(89.9m));
        Assert.Equal(4, KpiRules.StarRating(75));
        Assert.Equal(3, KpiRules.StarRating(60));
        Assert.Equal(2, KpiRules.StarRating(40));
        Assert.Equal(1, KpiRules.StarRating(39.9m));
        Assert.Equal(1, KpiRules.StarRating(0));
        Assert.Null(KpiRules.StarRating(null));
    }

    [Fact]
    public void Closure_measures_need_a_category()
    {
        Assert.True(KpiRules.NeedsCategory(KpiMeasures.ClosureRatio));
        Assert.True(KpiRules.NeedsCategory(KpiMeasures.ClosureDays));
        Assert.False(KpiRules.NeedsCategory(KpiMeasures.TaskCompletion));
        Assert.True(KpiRules.IsGoalBased(KpiMeasures.TaskCompletion));
        Assert.False(KpiRules.IsGoalBased(KpiMeasures.Utilization));
    }

    [Fact]
    public void The_score_is_a_weighted_average_that_skips_kpis_without_data()
    {
        Assert.Equal(80m, KpiRules.Score([(30, 100m), (20, 50m), (50, null)]));
        Assert.Equal(70m, KpiRules.Score([(1, 100m), (1, 40m)]));
        Assert.Null(KpiRules.Score([(30, null)]));
        Assert.Null(KpiRules.Score([]));
    }

    [Fact]
    public void Bands_follow_the_score()
    {
        Assert.Equal("Outstanding", KpiRules.Band(90));
        Assert.Equal("Meets expectations", KpiRules.Band(75));
        Assert.Equal("Needs improvement", KpiRules.Band(60));
        Assert.Equal("Below expectations", KpiRules.Band(59.9m));
        Assert.Null(KpiRules.Band(null));
    }

    [Fact]
    public void On_time_counts_goals_due_so_far_and_completed_goals()
    {
        var asOf = new DateOnly(2026, 12, 15);
        var goals = new (string, DateOnly, DateOnly?)[]
        {
            (TaskStatuses.Completed, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 9)),   // on time
            (TaskStatuses.Completed, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12)),  // late
            (TaskStatuses.InProgress, new DateOnly(2026, 12, 12), null),                       // overdue
            (TaskStatuses.InProgress, new DateOnly(2026, 12, 20), null),                       // not due yet
            (TaskStatuses.Completed, new DateOnly(2026, 12, 28), new DateOnly(2026, 12, 14)),  // early
            (TaskStatuses.Cancelled, new DateOnly(2026, 12, 5), null),                         // not counted
        };
        var (percent, onTime, due) = KpiRules.OnTime(goals, asOf);
        Assert.Equal(4, due);
        Assert.Equal(2, onTime);
        Assert.Equal(50m, percent);
        Assert.Null(KpiRules.OnTime([], asOf).Percent);
    }

    [Fact]
    public void Kpis_apply_by_role_and_department()
    {
        var everyone = new KpiDefinition { AppliesTo = KpiAppliesTo.Everyone, IsActive = true };
        var leadsInDesign = new KpiDefinition { AppliesTo = KpiAppliesTo.TeamLead, DepartmentId = Design, IsActive = true };
        Assert.True(KpiRules.AppliesTo(everyone, Roles.TeamMember, Lifestyle));
        Assert.False(KpiRules.AppliesTo(everyone, Roles.Admin, null));
        Assert.False(KpiRules.AppliesTo(everyone, Roles.Ceo, null));
        Assert.True(KpiRules.AppliesTo(leadsInDesign, Roles.TeamLead, Design));
        Assert.False(KpiRules.AppliesTo(leadsInDesign, Roles.TeamMember, Design));
        Assert.False(KpiRules.AppliesTo(leadsInDesign, Roles.TeamLead, Lifestyle));
        Assert.False(KpiRules.AppliesTo(new KpiDefinition { AppliesTo = KpiAppliesTo.Everyone, IsActive = false }, Roles.TeamMember, Design));
    }

    [Fact]
    public void Only_the_admin_sets_organization_kpis_and_leads_set_their_own_department()
    {
        Assert.True(KpiRules.CanManage(Roles.Admin, null, null));
        Assert.True(KpiRules.CanManage(Roles.Admin, null, Lifestyle));
        Assert.True(KpiRules.CanManage(Roles.TeamLead, Design, Design));
        Assert.False(KpiRules.CanManage(Roles.TeamLead, Design, null));
        Assert.False(KpiRules.CanManage(Roles.TeamLead, Design, Lifestyle));
        Assert.False(KpiRules.CanManage(Roles.TeamMember, Design, Design));
        Assert.False(KpiRules.CanManage(Roles.Ceo, null, null));
    }

    [Fact]
    public void Scorecards_are_seen_by_the_person_their_lead_and_the_organization()
    {
        var me = Guid.NewGuid();
        var other = Guid.NewGuid();
        Assert.True(KpiRules.CanView(me, Roles.TeamMember, Design, false, me, Design));
        Assert.False(KpiRules.CanView(me, Roles.TeamMember, Design, false, other, Design));
        Assert.True(KpiRules.CanView(me, Roles.TeamLead, Design, false, other, Design));
        Assert.False(KpiRules.CanView(me, Roles.TeamLead, Design, false, other, Lifestyle));
        Assert.True(KpiRules.CanView(me, Roles.Ceo, null, false, other, Lifestyle));
        Assert.True(KpiRules.CanView(me, Roles.TeamMember, Design, true, other, Lifestyle));
    }

    [Fact]
    public void Leads_rate_their_own_employees_and_the_admin_rates_leads_and_nobody_rates_themselves()
    {
        var actor = Guid.NewGuid();
        var other = Guid.NewGuid();
        Assert.True(KpiRules.CanRate(actor, Roles.TeamLead, Design, other, Roles.TeamMember, Design));
        Assert.False(KpiRules.CanRate(actor, Roles.TeamLead, Design, other, Roles.TeamMember, Lifestyle));
        Assert.False(KpiRules.CanRate(actor, Roles.TeamLead, Design, other, Roles.TeamLead, Design));
        Assert.False(KpiRules.CanRate(actor, Roles.TeamLead, Design, actor, Roles.TeamLead, Design));
        Assert.True(KpiRules.CanRate(actor, Roles.Admin, null, other, Roles.TeamLead, Design));
        Assert.False(KpiRules.CanRate(actor, Roles.Admin, null, other, Roles.Ceo, null));
        Assert.False(KpiRules.CanRate(actor, Roles.Ceo, null, other, Roles.TeamMember, Design));
        Assert.False(KpiRules.CanRate(actor, Roles.TeamMember, Design, other, Roles.TeamMember, Design));
    }
}
