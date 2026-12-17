using System.Linq;
using System.Collections.Generic;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

public class HelpTextTests
{
    [Test]
    public void HostHelpExplainsSplitColoursAndJoining()
    {
        string t = CoopRules.HelpText(1, true);
        Assert.That(t, Does.Contain("Mechs 1-2")); Assert.That(t, Does.Contain("Mechs 3-4")); Assert.That(t, Does.Contain("You are Player 1"));
        Assert.That(t, Does.Contain("blue = P1")); Assert.That(t, Does.Contain("orange"));
        Assert.That(t, Does.Contain("can join this battle now"));
        Assert.That(t, Does.Contain("drag a slot onto a player")); // PLAYERS (MOD7-T31)
    }

    [Test]
    public void GuestIsNotOfferedTheHostOnlyHandOver()
    {
        string t = CoopRules.HelpText(2, false);
        Assert.That(t, Does.Contain("You are Player 2"));
        Assert.That(t, Does.Not.Contain("give Mechs"));
        Assert.That(t, Does.Not.Contain("can join"));
    }

    [Test]
    public void NoHelpNamesAKey()
    {
        foreach (int role in new[] { 1, 2 })
            Assert.That(CoopRules.HelpText(role, true), Does.Not.Contain("F1").And.Not.Contain("F5").And.Not.Contain("Ctrl").And.Not.Contain("PageUp").And.Not.Contain("Press"));
    }

    [Test]
    public void AWaitingHostIsToldToInviteFromSteam()
    {
        string t = CoopRules.HelpText(1, true);
        Assert.That(t, Does.Contain("Invite to Game"));
        Assert.That(t, Does.Not.Contain("isn't listed on Steam"), "v1.3 wrongly said a reopened battle has no Steam lobby");
    }

    [Test]
    public void EveryonesHelpPointsToTheSkullMenu()
    {
        foreach (int role in new[] { 1, 2 }) Assert.That(CoopRules.HelpText(role, false), Does.Contain("PARTY").And.Contain("SEAMLESS COOP").And.Not.Contain("LOG"));
    }
}
