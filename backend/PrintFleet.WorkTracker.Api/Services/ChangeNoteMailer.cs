using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PrintFleet.WorkTracker.Api.Data;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IChangeNoteMailer
{
    /// <summary>Tells the person a change note was raised for them.</summary>
    Task RaisedAsync(Guid taskId, CancellationToken ct);
    /// <summary>Tells whoever raised it that the person closed it and it is ready to retest.</summary>
    Task ReadyToVerifyAsync(Guid taskId, CancellationToken ct);
    /// <summary>Tells the person the tester verified it.</summary>
    Task VerifiedAsync(Guid taskId, CancellationToken ct);
    /// <summary>Tells the person the tester reopened it, and why.</summary>
    Task ReopenedAsync(Guid taskId, CancellationToken ct);
}

/// <summary>What a change note email says about the note. ActorName is who verified or reopened it.</summary>
public sealed record ChangeNoteMail(string OwnerName, string RaiserName, string? ActorName, string Title, string? Description,
    string Category, string Priority, DateOnly Received, DateOnly Due, DateOnly? Closed, string? ReopenReason);

/// <summary>The wording of the change note emails.</summary>
public static class ChangeNoteMails
{
    public static (string Subject, string Text) Raised(ChangeNoteMail note, string siteUrl)
    {
        var lines = new List<string>
        {
            $"Hello {note.OwnerName},",
            "",
            $"{note.RaiserName} raised a change note for you in WorkTracker:",
            "",
            note.Title,
            $"Category: {note.Category}",
            $"Priority: {note.Priority}",
            $"Received: {Day(note.Received)}",
            $"Due: {Day(note.Due)}"
        };
        if (!string.IsNullOrWhiteSpace(note.Description)) lines.AddRange(["", note.Description!]);
        lines.AddRange(["", $"It is in your {note.Received.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} plan. Mark it Completed there when it is done, and {note.RaiserName} will retest it."]);
        AddLink(lines, siteUrl, "/monthly-plan");
        return ($"Change note for you: {note.Title}", string.Join("\n", lines));
    }

    public static (string Subject, string Text) ReadyToVerify(ChangeNoteMail note, string siteUrl)
    {
        var lines = new List<string>
        {
            $"Hello {note.RaiserName},",
            "",
            $"{note.OwnerName} closed the change note \"{note.Title}\"{(note.Closed is null ? "" : $" on {Day(note.Closed.Value)}")}.",
            "",
            "Please retest it, then verify it, or reopen it with the reason."
        };
        AddLink(lines, siteUrl, "/change-notes");
        return ($"Ready to verify: {note.Title}", string.Join("\n", lines));
    }

    public static (string Subject, string Text) Verified(ChangeNoteMail note)
        => ($"Verified: {note.Title}",
            $"Hello {note.OwnerName},\n\n{note.ActorName ?? note.RaiserName} retested the change note \"{note.Title}\" and verified it. Nothing more to do on it.");

    public static (string Subject, string Text) Reopened(ChangeNoteMail note, string siteUrl)
    {
        var lines = new List<string>
        {
            $"Hello {note.OwnerName},",
            "",
            $"{note.ActorName ?? note.RaiserName} retested the change note \"{note.Title}\" and reopened it.",
            "",
            $"Reason: {note.ReopenReason}",
            "",
            $"It is back in progress in your plan, due {Day(note.Due)}. Mark it Completed again once it is fixed."
        };
        AddLink(lines, siteUrl, "/monthly-plan");
        return ($"Reopened: {note.Title}", string.Join("\n", lines));
    }

    private static void AddLink(List<string> lines, string siteUrl, string path)
    {
        if (!string.IsNullOrWhiteSpace(siteUrl)) lines.Add($"{siteUrl.Trim().TrimEnd('/')}{path}");
    }

    private static string Day(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}

/// <summary>
/// Sends the change note emails. Sending is best effort: when email is off or a send fails, the change itself still
/// stands and the failure is only logged, so a mail problem never blocks raising, closing, verifying or reopening.
/// </summary>
public class ChangeNoteMailer : IChangeNoteMailer
{
    private readonly AppDbContext _db;
    private readonly IEmailSender _email;
    private readonly EmailOptions _options;
    private readonly ILogger<ChangeNoteMailer> _logger;

    public ChangeNoteMailer(AppDbContext db, IEmailSender email, IOptions<EmailOptions> options, ILogger<ChangeNoteMailer> logger)
    {
        _db = db;
        _email = email;
        _options = options.Value;
        _logger = logger;
    }

    public Task RaisedAsync(Guid taskId, CancellationToken ct) => SendAsync(taskId, toOwner: true, note => ChangeNoteMails.Raised(note, _options.SiteUrl), ct);

    public Task ReadyToVerifyAsync(Guid taskId, CancellationToken ct) => SendAsync(taskId, toOwner: false, note => ChangeNoteMails.ReadyToVerify(note, _options.SiteUrl), ct);

    public Task VerifiedAsync(Guid taskId, CancellationToken ct) => SendAsync(taskId, toOwner: true, ChangeNoteMails.Verified, ct);

    public Task ReopenedAsync(Guid taskId, CancellationToken ct) => SendAsync(taskId, toOwner: true, note => ChangeNoteMails.Reopened(note, _options.SiteUrl), ct);

    private async Task SendAsync(Guid taskId, bool toOwner, Func<ChangeNoteMail, (string Subject, string Text)> build, CancellationToken ct)
    {
        if (!_email.CanSend) return;
        try
        {
            var row = await _db.MonthlyTasks.AsNoTracking().Where(x => x.Id == taskId)
                .Select(x => new
                {
                    OwnerName = x.Sheet.User.Name, OwnerEmail = x.Sheet.User.Email, OwnerActive = x.Sheet.User.IsActive,
                    x.CreatedBy, x.VerifiedById, x.UpdatedBy, x.Title, x.Description, Category = x.WorkCategory == null ? "" : x.WorkCategory.Name,
                    x.Priority, x.PlannedStartDate, x.PlannedEndDate, x.ActualEndDate, x.ReopenReason
                })
                .FirstOrDefaultAsync(ct);
            if (row is null) return;
            var ids = new[] { row.CreatedBy, row.VerifiedById ?? Guid.Empty, row.UpdatedBy ?? Guid.Empty };
            var people = await _db.Users.AsNoTracking().Where(x => ids.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => new { x.Name, x.Email, x.IsActive }, ct);
            var raiser = people.GetValueOrDefault(row.CreatedBy);
            // Who verified or reopened it: the verifier, else whoever changed it last.
            var actorId = row.VerifiedById ?? row.UpdatedBy;
            var actor = actorId is Guid a ? people.GetValueOrDefault(a) : null;

            var to = toOwner ? (row.OwnerActive ? row.OwnerEmail : null) : (raiser is { IsActive: true } ? raiser.Email : null);
            if (string.IsNullOrWhiteSpace(to)) return;

            var note = new ChangeNoteMail(row.OwnerName, raiser?.Name ?? "The tester", actor?.Name, row.Title, row.Description, row.Category,
                row.Priority, row.PlannedStartDate, row.PlannedEndDate, row.ActualEndDate, row.ReopenReason);
            var (subject, text) = build(note);
            var (replyTo, replyName) = toOwner ? ((actor ?? raiser)?.Email, (actor ?? raiser)?.Name) : (row.OwnerEmail, row.OwnerName);
            await _email.SendRichAsync(to, subject, text, TeamNoticeRules.Html(text), replyTo, replyName, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Change note mail for {TaskId} failed with {ErrorType}", taskId, ex.GetType().Name);
        }
    }
}
