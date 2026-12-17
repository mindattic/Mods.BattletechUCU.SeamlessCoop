using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

/// <summary>v6: popups the same size, partner-change notices.</summary>
/// <summary>Merged from v6: notices of what another player changed on the ship, crew chats for the guests.</summary>
public class PartnerChangesTests
{
    static CoopRules.ShipState State() => new CoopRules.ShipState();

    [Test]
    public void ChangesAreDescribed()
    {
        var a = State();
        a.Mechs["m1"] = ("Blackjack", "AC5@LA");
        a.Mechs["m2"] = ("Spider", "ML@CT");
        a.Pilots["p1"] = ("Medusa", "3/3/3/3");
        a.Pilots["p2"] = ("Glitch", "4/4/4/4");
        var b = State();
        b.Mechs["m1"] = ("Blackjack", "AC5@LA,ML@RA");
        b.Mechs["m3"] = ("Griffin", "LRM@LT");
        b.Pilots["p1"] = ("Medusa", "4/3/3/3");
        b.Pilots["p3"] = ("Behemoth", "2/2/2/2");
        var lines = CoopRules.DescribeChanges(a, b, "Gun");
        Assert.That(lines, Does.Contain("Gun refit Blackjack."));
        Assert.That(lines, Does.Contain("Gun added Griffin to the Mech bay."));
        Assert.That(lines, Does.Contain("Gun removed Spider from the Mech bay."));
        Assert.That(lines, Does.Contain("Gun trained Medusa."));
        Assert.That(lines, Does.Contain("Gun hired Behemoth."));
        Assert.That(lines, Does.Contain("Gun dismissed Glitch."));
    }

    [Test]
    public void StorageChangesAreNamedUnlessARefitMovedThem()
    {
        var a = State(); a.Items["Laser MediumLaser"] = 2;
        var b = State(); b.Items["Laser MediumLaser"] = 1; b.Items["Ballistic AC5"] = 1;
        var lines = CoopRules.DescribeChanges(a, b, "Gun");
        Assert.That(lines, Does.Contain("Gun added to storage: 1x Ballistic AC5."));
        Assert.That(lines, Does.Contain("Gun took from storage: 1x Laser MediumLaser."));
        a.Mechs["m"] = ("X", "1"); b.Mechs["m"] = ("X", "2");
        Assert.That(CoopRules.DescribeChanges(a, b, "Gun"), Is.EqualTo(new[] { "Gun refit X." }));
    }

    [Test]
    public void NoChangeNoLines() => Assert.That(CoopRules.DescribeChanges(State(), State(), "Gun"), Is.Empty);

    static KeyValuePair<string, string> By(string id, string name) => new KeyValuePair<string, string>(id, name);

    [Test]
    public void HostCreditsTheGuestWhoseRequestItHandled()
    {
        // Host "H": a change inside P3's request is P3's, even with P2 asking just before.
        Assert.That(CoopRules.ChangedBy(new[] { By("p3", "Medusa") }, "H", null), Is.EqualTo("Medusa"));
        // Any other change is the host's own: not told to themselves.
        Assert.That(CoopRules.ChangedBy(null, "H", null), Is.Null);
        Assert.That(CoopRules.ChangedBy(new KeyValuePair<string, string>[0], "H", null), Is.Null);
    }

    [Test]
    public void GuestCreditsWhomTheHostNamed()
    {
        // Three players: host "Boss", P2 "Gun" (this game, id g2), P3 "Medusa" (p3).
        Assert.That(CoopRules.ChangedBy(new[] { By("p3", "Medusa") }, "g2", null), Is.EqualTo("Medusa"), "P3's change is P3's, not the host's");
        Assert.That(CoopRules.ChangedBy(new[] { By("g2", "Gun") }, "g2", null), Is.Null, "your own change isn't announced");
        Assert.That(CoopRules.ChangedBy(new KeyValuePair<string, string>[0], "g2", CoopRules.GuestFallback(-1, "Boss")), Is.EqualTo("Boss"), "no credit: the host did it");
        Assert.That(CoopRules.ChangedBy(new[] { By("g2", "Gun"), By("p3", "Medusa"), By("p3", "Medusa"), By("p4", "Glitch") }, "g2", null),
            Is.EqualTo("Medusa and Glitch"), "several players in one snapshot, yourself left out");
        Assert.That(CoopRules.ChangedBy(new[] { By("p3", "") }, "g2", null), Is.EqualTo("p3"), "no name: the id");
    }

    [TestCase(-1, "Boss", "Boss")]
    [TestCase(9, "Boss", "Boss")]
    [TestCase(1, "Boss", null)]   // an older host sends no credits: your own fresh request made it
    [TestCase(-1, null, "The host")]
    public void GuestFallsBackToTheHost(double sinceOwn, string hostName, string expected) =>
        Assert.That(CoopRules.GuestFallback(sinceOwn, hostName), Is.EqualTo(expected));

    [Test]
    public void ChangedByRoundTrips()
    {
        string payload = CoopRules.EncodeChangedBy("id|1", "Gun|Green Eyes");
        Assert.That(payload, Does.StartWith(CoopRules.SyncPrefix + "by|v1|"));
        Assert.That(payload.Split('|').Length, Is.EqualTo(5), "'|' in a part is escaped");
        Assert.That(CoopRules.DecodeChangedBy(payload, out string id, out string name), Is.True);
        Assert.That(id, Is.EqualTo("id|1"));
        Assert.That(name, Is.EqualTo("Gun|Green Eyes"));
        Assert.That(CoopRules.DecodeChangedBy(CoopRules.SyncPrefix + "where|v1|a|b", out _, out _), Is.False);
        Assert.That(CoopRules.DecodeChangedBy(CoopRules.SyncPrefix + "by|v1|a", out _, out _), Is.False);
        Assert.That(CoopRules.DecodeChangedBy(null, out _, out _), Is.False);
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    public void CrewChatsReachTheGuests(bool isGroup, bool setting) =>
        Assert.That(CoopRules.MirrorAsStory(isGroup, setting), Is.EqualTo(isGroup || setting));
}
