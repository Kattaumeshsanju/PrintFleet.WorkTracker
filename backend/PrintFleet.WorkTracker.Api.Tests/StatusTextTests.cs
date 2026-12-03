using PrintFleet.WorkTracker.Api.Models;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class StatusTextTests
{
    [Theory]
    [InlineData(TaskStatuses.Blocked, "On hold")]
    [InlineData(TaskStatuses.InProgress, "In progress")]
    [InlineData("OnHold", "On hold")]
    [InlineData(TaskStatuses.Completed, "Completed")]
    [InlineData(TaskStatuses.Planned, "Planned")]
    [InlineData(null, "")]
    public void Stored_status_is_shown_in_plain_words(string? status, string expected)
        => Assert.Equal(expected, StatusText.Of(status));
}
