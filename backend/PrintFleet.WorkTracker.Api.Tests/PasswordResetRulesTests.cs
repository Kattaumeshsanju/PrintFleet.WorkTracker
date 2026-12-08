using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class PasswordResetRulesTests
{
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly Guid Member = Guid.NewGuid();

    [Fact]
    public void Admin_can_reset_someone_elses_password()
        => Assert.Null(PasswordResetRules.Check(true, Admin, Member, "NewPass123"));

    [Fact]
    public void Non_admin_is_refused()
    {
        var refusal = PasswordResetRules.Check(false, Member, Admin, "NewPass123");
        Assert.Equal(403, refusal?.Status);
    }

    [Fact]
    public void Admin_cannot_reset_own_password_here()
    {
        var refusal = PasswordResetRules.Check(true, Admin, Admin, "NewPass123");
        Assert.Equal(400, refusal?.Status);
        Assert.Contains("Settings", refusal?.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short7c")]
    public void Too_short_password_is_refused(string? password)
        => Assert.Equal(400, PasswordResetRules.Check(true, Admin, Member, password)?.Status);

    [Fact]
    public void Too_long_password_is_refused()
        => Assert.Equal(400, PasswordResetRules.Check(true, Admin, Member, new string('a', 201))?.Status);

    [Fact]
    public void Eight_characters_is_enough()
        => Assert.Null(PasswordResetRules.Check(true, Admin, Member, "abcd1234"));
}
