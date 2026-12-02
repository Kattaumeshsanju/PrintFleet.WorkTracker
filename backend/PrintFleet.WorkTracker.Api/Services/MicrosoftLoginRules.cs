using System.Security.Claims;

namespace PrintFleet.WorkTracker.Api.Services;

public static class MicrosoftLoginRules
{
    public static bool IsReady(MicrosoftLoginOptions options)
        => options.Enabled
           && Guid.TryParse(options.TenantId, out _)
           && Guid.TryParse(options.ClientId, out _);

    public static IReadOnlyList<string> AccountEmails(IEnumerable<Claim> claims)
    {
        var names = new[] { "preferred_username", "email", "upn" };
        return names
            .Select(name => claims.FirstOrDefault(claim => claim.Type == name)?.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value) && value.Contains('@'))
            .Select(value => value!.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
