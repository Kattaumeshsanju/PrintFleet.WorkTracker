using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class DayMarksTests
{
    [Theory]
    [InlineData(AttendanceStatuses.Leave, DayTypes.Leave)]
    [InlineData(AttendanceStatuses.CompOff, DayTypes.Leave)]
    [InlineData(AttendanceStatuses.Absent, DayTypes.Leave)]
    [InlineData(AttendanceStatuses.Holiday, DayTypes.Holiday)]
    [InlineData(AttendanceStatuses.WeeklyOff, DayTypes.Holiday)]
    [InlineData(AttendanceStatuses.Present, null)]
    [InlineData(AttendanceStatuses.Od, null)]
    [InlineData(null, null)]
    public void Attendance_status_maps_to_the_daily_day_type(string? status, string? expected)
        => Assert.Equal(expected, DayMarks.FromAttendance(status));

    [Fact]
    public void The_persons_own_mark_wins_over_attendance()
    {
        Assert.Equal(DayTypes.Holiday, DayMarks.Effective(DayTypes.Holiday, AttendanceStatuses.Leave));
        Assert.Equal(DayTypes.Leave, DayMarks.Effective(null, AttendanceStatuses.Leave));
        Assert.Null(DayMarks.Effective(null, AttendanceStatuses.Present));
    }
}
