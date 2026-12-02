using System.Collections.Concurrent;

namespace PrintFleet.WorkTracker.Api.Authentication;

/// <summary>
/// Slows down password guessing for one account. After <see cref="MaxFailures"/> wrong
/// passwords inside <see cref="Window"/>, sign-in for that email pauses for <see cref="Lockout"/>.
/// The count lives in memory, so it resets when the service restarts.
/// </summary>
public sealed class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _clock;

    public LoginThrottle(TimeProvider clock) => _clock = clock;

    /// <summary>How long sign-in stays paused for this email, or null when it is open.</summary>
    public TimeSpan? LockedFor(string email)
    {
        if (!_entries.TryGetValue(Key(email), out var entry) || entry.LockedUntil is null) return null;
        var left = entry.LockedUntil.Value - _clock.GetUtcNow();
        return left > TimeSpan.Zero ? left : null;
    }

    public void Failed(string email)
    {
        var now = _clock.GetUtcNow();
        _entries.AddOrUpdate(
            Key(email),
            _ => new Entry(1, now, null),
            (_, entry) =>
            {
                if (entry.LockedUntil is { } until && until > now) return entry;
                var fresh = now - entry.FirstFailure > Window;
                var count = fresh ? 1 : entry.Count + 1;
                var first = fresh ? now : entry.FirstFailure;
                return new Entry(count, first, count >= MaxFailures ? now + Lockout : null);
            });
        Prune(now);
    }

    public void Succeeded(string email) => _entries.TryRemove(Key(email), out _);

    private static string Key(string email) => email.Trim().ToLowerInvariant();

    private void Prune(DateTimeOffset now)
    {
        if (_entries.Count < 10_000) return;
        foreach (var pair in _entries)
            if (now - pair.Value.FirstFailure > Window + Lockout) _entries.TryRemove(pair.Key, out _);
    }

    private sealed record Entry(int Count, DateTimeOffset FirstFailure, DateTimeOffset? LockedUntil);
}
