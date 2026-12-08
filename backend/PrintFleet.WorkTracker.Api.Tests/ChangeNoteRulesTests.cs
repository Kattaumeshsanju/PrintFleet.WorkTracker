using PrintFleet.WorkTracker.Api.Models;
using PrintFleet.WorkTracker.Api.Services;
using Xunit;

namespace PrintFleet.WorkTracker.Api.Tests;

public class ChangeNoteRulesTests
{
    private static readonly Guid Machine = Guid.Parse("30000000-0000-0000-0000-000000000011");
    private static readonly Guid Optics = Guid.Parse("30000000-0000-0000-0000-000000000012");

    [Fact]
    public void Testers_leads_and_the_admin_raise_change_notes_in_their_department()
    {
        Assert.True(ChangeNoteRules.CanRaise(Roles.TeamMember, Machine, true, Roles.TeamMember, Machine));
        Assert.True(ChangeNoteRules.CanRaise(Roles.TeamMember, Machine, true, Roles.TeamLead, Machine));
        Assert.False(ChangeNoteRules.CanRaise(Roles.TeamMember, Machine, false, Roles.TeamMember, Machine));
        Assert.False(ChangeNoteRules.CanRaise(Roles.TeamMember, Machine, true, Roles.TeamMember, Optics));
        Assert.True(ChangeNoteRules.CanRaise(Roles.TeamLead, Machine, false, Roles.TeamMember, Machine));
        Assert.False(ChangeNoteRules.CanRaise(Roles.TeamLead, Machine, false, Roles.TeamMember, Optics));
        Assert.True(ChangeNoteRules.CanRaise(Roles.Admin, null, false, Roles.TeamMember, Optics));
        Assert.False(ChangeNoteRules.CanRaise(Roles.Admin, null, false, Roles.Ceo, null));
        Assert.False(ChangeNoteRules.CanRaise(Roles.Ceo, null, true, Roles.TeamMember, Machine));
        Assert.False(ChangeNoteRules.CanRaise(Roles.Admin, null, false, Roles.TeamMember, null));
    }

    [Fact]
    public void Leads_choose_testers_in_their_own_department()
    {
        Assert.True(ChangeNoteRules.CanManageTesters(Roles.TeamLead, Machine, Roles.TeamMember, Machine));
        Assert.False(ChangeNoteRules.CanManageTesters(Roles.TeamLead, Machine, Roles.TeamMember, Optics));
        Assert.False(ChangeNoteRules.CanManageTesters(Roles.TeamLead, Machine, Roles.TeamLead, Machine));
        Assert.True(ChangeNoteRules.CanManageTesters(Roles.Admin, null, Roles.TeamMember, Optics));
        Assert.False(ChangeNoteRules.CanManageTesters(Roles.TeamMember, Machine, Roles.TeamMember, Machine));
        Assert.True(ChangeNoteRules.CanOpen(Roles.TeamMember, Machine, true, Machine));
        Assert.False(ChangeNoteRules.CanOpen(Roles.TeamMember, Machine, false, Machine));
        Assert.False(ChangeNoteRules.CanOpen(Roles.TeamLead, Machine, false, Optics));
    }

    [Fact]
    public void Due_dates_stay_in_the_month_and_default_to_two_days()
    {
        Assert.Equal(new DateOnly(2026, 12, 6), ChangeNoteRules.DefaultDue(new DateOnly(2026, 12, 4)));
        Assert.Equal(new DateOnly(2026, 12, 31), ChangeNoteRules.DefaultDue(new DateOnly(2026, 12, 30)));
        Assert.Null(ChangeNoteRules.CheckDates(new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 4)));
        Assert.NotNull(ChangeNoteRules.CheckDates(new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 3)));
        Assert.NotNull(ChangeNoteRules.CheckDates(new DateOnly(2026, 12, 30), new DateOnly(2027, 1, 2)));
    }

    [Fact]
    public void Only_the_owner_of_a_raised_change_note_is_held_to_it()
    {
        var owner = Guid.NewGuid();
        var tester = Guid.NewGuid();
        Assert.True(ChangeNoteRules.IsProtectedFromOwner(true, owner, tester, owner));
        Assert.False(ChangeNoteRules.IsProtectedFromOwner(true, owner, tester, tester));   // the tester or lead may change it
        Assert.False(ChangeNoteRules.IsProtectedFromOwner(true, owner, owner, owner));     // raised for themselves
        Assert.False(ChangeNoteRules.IsProtectedFromOwner(false, owner, tester, owner));   // an ordinary goal
    }

    [Fact]
    public void The_owner_may_work_on_a_change_note_but_not_change_what_is_counted()
    {
        var category = Guid.NewGuid();
        var start = new DateOnly(2026, 12, 4);
        var end = new DateOnly(2026, 12, 6);
        string? Check(string title = "HMICN-1 Banner", Guid? cat = null, DateOnly? s = null, DateOnly? e = null, string status = TaskStatuses.InProgress)
            => ChangeNoteRules.CheckOwnerUpdate("HMICN-1 Banner", title, category, cat ?? category, start, s ?? start, end, e ?? end, TaskStatuses.Planned, status);

        Assert.Null(Check());
        Assert.Null(Check(status: TaskStatuses.Completed));
        Assert.NotNull(Check(title: "HMICN-1 Banner text"));
        Assert.NotNull(Check(cat: Guid.NewGuid()));
        Assert.NotNull(Check(s: start.AddDays(1)));
        Assert.NotNull(Check(e: end.AddDays(3)));
        Assert.NotNull(Check(status: TaskStatuses.Cancelled));
    }

    [Fact]
    public void Verification_follows_the_status()
    {
        var at = DateTime.UtcNow;
        Assert.Equal("Open", ChangeNoteRules.Verification(TaskStatuses.InProgress, null));
        Assert.Equal("AwaitingVerification", ChangeNoteRules.Verification(TaskStatuses.Completed, null));
        Assert.Equal("Verified", ChangeNoteRules.Verification(TaskStatuses.Completed, at));
        Assert.True(ChangeNoteRules.CanVerify(TaskStatuses.Completed, null));
        Assert.False(ChangeNoteRules.CanVerify(TaskStatuses.Completed, at));
        Assert.False(ChangeNoteRules.CanVerify(TaskStatuses.InProgress, null));
        Assert.True(ChangeNoteRules.CanReopen(TaskStatuses.Completed));
        Assert.False(ChangeNoteRules.CanReopen(TaskStatuses.Planned));
    }

    [Fact]
    public void Change_note_emails_say_what_to_do_and_link_to_the_right_page()
    {
        var note = new ChangeNoteMail("Member A", "Tester B", "Lead C", "HMICN-042 Alarm banner text", "Banner text is cut off on the alarm screen.",
            "HMICN/HMICR (design change)", "High", new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 5), "Still cut off at 1024 px");
        const string site = "http://192.0.2.10:5174/";

        var raised = ChangeNoteMails.Raised(note, site);
        Assert.Equal("Change note for you: HMICN-042 Alarm banner text", raised.Subject);
        Assert.Contains("Hello Member A,", raised.Text);
        Assert.Contains("Tester B raised a change note for you", raised.Text);
        Assert.Contains("Received: 4 Dec 2026", raised.Text);
        Assert.Contains("Due: 6 Dec 2026", raised.Text);
        Assert.Contains("Banner text is cut off", raised.Text);
        Assert.Contains("December 2026 plan", raised.Text);
        Assert.EndsWith("http://192.0.2.10:5174/monthly-plan", raised.Text);

        var ready = ChangeNoteMails.ReadyToVerify(note, site);
        Assert.Equal("Ready to verify: HMICN-042 Alarm banner text", ready.Subject);
        Assert.Contains("Hello Tester B,", ready.Text);
        Assert.Contains("Member A closed the change note \"HMICN-042 Alarm banner text\" on 5 Dec 2026.", ready.Text);
        Assert.EndsWith("/change-notes", ready.Text);

        var verified = ChangeNoteMails.Verified(note);
        Assert.Contains("Lead C retested", verified.Text);

        var reopened = ChangeNoteMails.Reopened(note, "");
        Assert.Contains("Reason: Still cut off at 1024 px", reopened.Text);
        Assert.Contains("due 6 Dec 2026", reopened.Text);
        Assert.DoesNotContain("http", reopened.Text);   // no site address set, so no link
    }

    [Fact]
    public void First_time_right_counts_verified_notes_never_reopened()
    {
        var at = DateTime.UtcNow;
        Assert.Equal((null, 0, 0), ChangeNoteRules.FirstTimeRight([(null, 0)]));
        var result = ChangeNoteRules.FirstTimeRight([(at, 0), (at, 0), (at, 1), (null, 0)]);
        Assert.Equal(66.7m, result.Percent);
        Assert.Equal(3, result.Verified);
        Assert.Equal(2, result.FirstTime);
    }
}
