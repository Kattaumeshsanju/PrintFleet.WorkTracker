using System.Security.Claims;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class MicrosoftLoginRulesTests
{
    [Fact]
    public void Sign_in_is_ready_only_when_enabled_with_a_tenant_and_client()
    {
        Assert.False(MicrosoftLoginRules.IsReady(new MicrosoftLoginOptions()));
        Assert.False(MicrosoftLoginRules.IsReady(new MicrosoftLoginOptions
        {
            Enabled = true,
            TenantId = "not-a-guid",
            ClientId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"
        }));
        Assert.True(MicrosoftLoginRules.IsReady(new MicrosoftLoginOptions
        {
            Enabled = true,
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222"
        }));
    }

    [Fact]
    public void Work_email_comes_from_the_microsoft_account_claims()
    {
        var claims = new[]
        {
            new Claim("preferred_username", "Sanju.K@IntechAdditive.com"),
            new Claim("email", "other@example.com"),
            new Claim("upn", "not-an-email")
        };
        var emails = MicrosoftLoginRules.AccountEmails(claims);
        Assert.Equal(new[] { "sanju.k@intechadditive.com", "other@example.com" }, emails);
    }
}
