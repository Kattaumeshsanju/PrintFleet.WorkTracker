using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class DailyReminderRulesTests
{
    [Fact]
    public void Active_members_of_enabled_departments_are_included_and_finished_days_are_not()
    {
        DailyReminderCandidate[] people =
        [
            new(Guid.NewGuid(), "sanju.k@intechadditive.com", Roles.TeamLead, true, true, true),
            new(Guid.NewGuid(), "manjusha.d@intechadditive.com", Roles.TeamMember, true, true, true),
            new(Guid.NewGuid(), "shilpesh.r@intechadditive.com", Roles.TeamLead, true, true, true),
            new(Guid.NewGuid(), "saipavan.k@intechadditive.com", Roles.TeamMember, true, true, false),
            new(Guid.NewGuid(), "admin@intechadditive.com", Roles.Admin, true, true, true),
            new(Guid.NewGuid(), "away@intechadditive.com", Roles.TeamMember, true, true, true),
            new(Guid.NewGuid(), "done@intechadditive.com", Roles.TeamMember, true, true, true),
            new(Guid.NewGuid(), "old@intechadditive.com", Roles.TeamMember, false, true, true),
            new(Guid.NewGuid(), "not-an-email", Roles.TeamMember, true, true, true)
        ];
        var submitted = people[6].UserId;
        var leave = people[5].UserId;
        var selected = DailyReminderRules.Select(
            people,
            id => id == submitted ? SubmissionStatuses.Submitted : SubmissionStatuses.Pending,
            id => id == leave ? DayTypes.Leave : null);

        Assert.Equal(
            ["manjusha.d@intechadditive.com", "sanju.k@intechadditive.com", "shilpesh.r@intechadditive.com"],
            selected.Select(person => person.Email).ToArray());
    }

    [Fact]
    public void Holiday_and_leave_are_both_skipped()
    {
        var person = new DailyReminderCandidate(Guid.NewGuid(), "sanju.k@intechadditive.com", Roles.TeamMember, true, true, true);
        Assert.False(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, DayTypes.Holiday));
        Assert.False(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, DayTypes.Leave));
        Assert.True(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, null));
    }

    [Theory]
    [InlineData(AttendanceStatuses.Leave)]
    [InlineData(AttendanceStatuses.CompOff)]
    [InlineData(AttendanceStatuses.Absent)]
    [InlineData(AttendanceStatuses.WeeklyOff)]
    [InlineData(AttendanceStatuses.Holiday)]
    public void People_marked_away_in_attendance_are_skipped(string status)
    {
        var person = new DailyReminderCandidate(Guid.NewGuid(), "sanju.k@intechadditive.com", Roles.TeamMember, true, true, true);
        Assert.False(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, null, status));
    }

    [Theory]
    [InlineData(AttendanceStatuses.Present)]
    [InlineData(AttendanceStatuses.Od)]
    [InlineData(null)]
    public void Present_outstation_or_unmarked_people_still_get_the_reminder(string? status)
    {
        var person = new DailyReminderCandidate(Guid.NewGuid(), "sanju.k@intechadditive.com", Roles.TeamMember, true, true, true);
        Assert.True(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, null, status));
    }

    [Fact]
    public void Nobody_is_reminded_on_a_department_day_off()
    {
        var working = Guid.NewGuid();
        var closed = Guid.NewGuid();
        DailyReminderCandidate[] people =
        [
            new(Guid.NewGuid(), "open@intechadditive.com", Roles.TeamMember, true, true, true, working),
            new(Guid.NewGuid(), "closed@intechadditive.com", Roles.TeamMember, true, true, true, closed)
        ];

        var selected = DailyReminderRules.Select(
            people,
            _ => null,
            _ => null,
            _ => null,
            person => person.DepartmentId == working);

        Assert.Equal(["open@intechadditive.com"], selected.Select(person => person.Email).ToArray());
    }

    [Theory]
    [InlineData("2026-12-05", true)]  // 1st Saturday: working under the default calendar
    [InlineData("2026-12-12", false)] // 2nd Saturday: off
    [InlineData("2026-12-19", true)]  // 3rd Saturday: working
    [InlineData("2026-12-26", false)] // 4th Saturday: off
    [InlineData("2026-12-06", false)] // Sunday: weekly off
    [InlineData("2026-12-07", true)]  // Monday
    public void Default_calendar_decides_which_saturdays_get_a_reminder(string date, bool expected)
    {
        var day = DateOnly.Parse(date);
        Assert.Equal(expected, AttendanceRules.IsWorkingDay(day, AttendanceRules.Default, new HashSet<DateOnly>()));
    }

    [Fact]
    public void A_company_holiday_is_not_a_reminder_day()
    {
        var christmas = new DateOnly(2026, 12, 25);
        Assert.True(AttendanceRules.IsWorkingDay(christmas, AttendanceRules.Default, new HashSet<DateOnly>()));
        Assert.False(AttendanceRules.IsWorkingDay(christmas, AttendanceRules.Default, new HashSet<DateOnly> { christmas }));
    }

    [Fact]
    public void Plan_mail_uses_smtp_only_when_graph_is_not_configured()
    {
        Assert.Equal("Graph", PlanReminderRules.MailTransport(true, true));
        Assert.Equal("Smtp", PlanReminderRules.MailTransport(false, true));
        Assert.Null(PlanReminderRules.MailTransport(false, false));
        Assert.Equal("Accepted by SMTP", PlanReminderRules.AcceptanceLabel("Smtp"));
        Assert.Equal("Accepted by Microsoft Graph", PlanReminderRules.AcceptanceLabel("Graph"));
    }
}
