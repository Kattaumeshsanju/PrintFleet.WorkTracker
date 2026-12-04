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
}
