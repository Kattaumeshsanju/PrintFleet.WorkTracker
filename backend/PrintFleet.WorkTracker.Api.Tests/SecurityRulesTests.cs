using PrintFleet.WorkTracker.Api.Authentication;
using PrintFleet.WorkTracker.Api.Models;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class SecurityRulesTests
{
    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Five_wrong_passwords_pause_sign_in_for_that_email()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero));
        var throttle = new LoginThrottle(clock);

        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++) throttle.Failed("anita@company.com");
        Assert.Null(throttle.LockedFor("anita@company.com"));

        throttle.Failed("ANITA@company.com ");
        Assert.NotNull(throttle.LockedFor("anita@company.com"));
        Assert.Null(throttle.LockedFor("john@company.com"));

        clock.Now += LoginThrottle.Lockout + TimeSpan.FromSeconds(1);
        Assert.Null(throttle.LockedFor("anita@company.com"));
    }

    [Fact]
    public void Old_failures_outside_the_window_do_not_add_up()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero));
        var throttle = new LoginThrottle(clock);

        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++) throttle.Failed("rahul@company.com");
        clock.Now += LoginThrottle.Window + TimeSpan.FromMinutes(1);
        throttle.Failed("rahul@company.com");

        Assert.Null(throttle.LockedFor("rahul@company.com"));
    }

    [Fact]
    public void A_successful_sign_in_clears_the_count()
    {
        var throttle = new LoginThrottle(TimeProvider.System);
        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++) throttle.Failed("meera@company.com");
        throttle.Succeeded("meera@company.com");
        throttle.Failed("meera@company.com");

        Assert.Null(throttle.LockedFor("meera@company.com"));
    }

    [Theory]
    [InlineData(true, true, Roles.TeamMember, Roles.TeamMember, true)]
    [InlineData(true, false, Roles.TeamMember, Roles.TeamMember, false)] // deactivated
    [InlineData(false, false, null, Roles.TeamMember, false)]            // deleted
    [InlineData(true, true, Roles.TeamMember, Roles.TeamLead, false)]    // demoted from lead
    [InlineData(true, true, Roles.Ceo, Roles.TeamMember, false)]         // moved to CEO
    [InlineData(true, true, Roles.Admin, null, false)]                   // token without a role
    public void A_token_works_only_while_the_account_is_unchanged(bool exists, bool active, string? currentRole, string? tokenRole, bool expected)
        => Assert.Equal(expected, SessionRules.IsStillValid(exists, active, currentRole, tokenRole));

    [Fact]
    public void Development_without_a_key_gets_a_temporary_one()
    {
        var key = JwtSigningKey.Resolve("", isDevelopment: true);
        Assert.True(key.Generated);
        Assert.True(key.Value.Length >= JwtSigningKey.MinimumLength);
    }

    [Fact]
    public void Production_requires_a_strong_key_and_refuses_the_published_one()
    {
        Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve(null, isDevelopment: false));
        Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve("short", isDevelopment: false));
        Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve("DEV_ONLY_worktracker_jwt_signing_key_change_me_32", isDevelopment: false));
        Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve("DEV_ONLY_worktracker_jwt_signing_key_change_me_32", isDevelopment: true));

        var key = JwtSigningKey.Resolve("0123456789abcdef0123456789abcdef-production", isDevelopment: false);
        Assert.False(key.Generated);
    }
}
