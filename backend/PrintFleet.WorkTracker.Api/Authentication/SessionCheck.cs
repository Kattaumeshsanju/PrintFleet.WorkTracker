using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PrintFleet.WorkTracker.Api.Data;

namespace PrintFleet.WorkTracker.Api.Authentication;

public static class SessionRules
{
    /// <summary>
    /// A sign-in token keeps working only while the account exists, is active,
    /// and still has the role the token was issued with.
    /// </summary>
    public static bool IsStillValid(bool exists, bool isActive, string? currentRole, string? tokenRole)
        => exists && isActive && !string.IsNullOrEmpty(tokenRole) && string.Equals(currentRole, tokenRole, StringComparison.Ordinal);
}

/// <summary>
/// Runs after the token signature is checked. Rejects tokens for accounts that were
/// deactivated or moved to another role since sign-in. Results are cached briefly,
/// so a change takes effect within <see cref="CacheFor"/>.
/// </summary>
public static class SessionCheck
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public static async Task OnTokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal;
        if (!Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            context.Fail("The sign-in token has no user.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var cache = services.GetRequiredService<IMemoryCache>();
        var state = await cache.GetOrCreateAsync($"session:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            var db = services.GetRequiredService<AppDbContext>();
            var row = await db.Users.AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new { x.IsActive, x.Role })
                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
            return row is null ? new State(false, false, null) : new State(true, row.IsActive, row.Role);
        });

        var tokenRole = principal!.FindFirstValue(ClaimTypes.Role);
        if (state is null || !SessionRules.IsStillValid(state.Exists, state.IsActive, state.Role, tokenRole))
            context.Fail("This account was changed or turned off. Sign in again.");
    }

    private sealed record State(bool Exists, bool IsActive, string? Role);
}
