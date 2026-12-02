using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class WorkCalendarTests
{
    private static readonly Guid Software = Guid.NewGuid();
    private static readonly Guid Optics = Guid.NewGuid();
    private static readonly DateOnly Sunday = new(2026, 11, 1);
    private static readonly DateOnly Saturday = new(2026, 11, 14); // second Saturday
    private static readonly DateOnly Diwali = new(2026, 11, 9);
    private static readonly DateOnly SoftwareOffsite = new(2026, 11, 20);

    private static WorkCalendarSet Calendar() => new([(Diwali, null), (SoftwareOffsite, Software)]);

    [Fact]
    public void Weekends_are_working_days_because_week_offs_are_personal()
    {
        var calendar = Calendar();
        Assert.True(calendar.IsWorkingDay(Software, Sunday));
        Assert.True(calendar.IsWorkingDay(Software, Saturday));
        Assert.True(calendar.IsWorkingDay(null, Sunday));
    }

    [Fact]
    public void Company_holidays_apply_to_everyone_and_department_holidays_only_to_that_department()
    {
        var calendar = Calendar();
        Assert.False(calendar.IsWorkingDay(Software, Diwali));
        Assert.False(calendar.IsWorkingDay(null, Diwali));
        Assert.False(calendar.IsWorkingDay(Software, SoftwareOffsite));
        Assert.True(calendar.IsWorkingDay(Optics, SoftwareOffsite));
        Assert.True(calendar.IsWorkingDay(null, SoftwareOffsite));
    }

    [Fact]
    public void Previous_working_day_skips_holidays_only()
    {
        var calendar = Calendar();
        Assert.Equal(Diwali.AddDays(-1), calendar.PreviousWorkingDay(Software, Diwali.AddDays(1)));
        Assert.Equal(Sunday, calendar.PreviousWorkingDay(Software, Sunday.AddDays(1)));
    }

    [Fact]
    public void Report_expects_every_day_except_week_off_leave_and_holiday()
    {
        var days = Enumerable.Range(0, 10).Select(offset => Sunday.AddDays(offset)).ToList(); // 1-10 Nov, Diwali on the 9th
        var minutes = new Dictionary<DateOnly, int>
        {
            [Sunday] = 480,                // worked on a Sunday: counted as a logged day
            [Sunday.AddDays(1)] = 300,     // low hours
            [Sunday.AddDays(2)] = 480
        };
        var marks = new Dictionary<DateOnly, ReportService.DayMark>
        {
            [Sunday] = new(SubmissionStatuses.Submitted, null),
            [Sunday.AddDays(6)] = new(SubmissionStatuses.Pending, DayTypes.WeekOff),
            [Sunday.AddDays(5)] = new(SubmissionStatuses.Pending, DayTypes.Leave)
        };

        var score = ReportService.ScoreDays(days, minutes, marks, Calendar(), Software);

        Assert.Equal(7, score.Available);  // 10 days - week off - leave - Diwali
        Assert.Equal(3, score.Logged);
        Assert.Equal(1, score.Submitted);
        Assert.Equal(4, score.Missing);
        Assert.Equal(1, score.Low);
        Assert.Equal(1, score.Leave);
        Assert.Equal(1, score.Holiday);
    }

    [Fact]
    public void Week_off_mark_skips_the_daily_reminder()
    {
        var person = new DailyReminderCandidate(Guid.NewGuid(), "member@example.test", Roles.TeamMember, true, true, true);
        Assert.False(DailyReminderRules.ShouldReceive(person, SubmissionStatuses.Pending, DayTypes.WeekOff));
    }
}
