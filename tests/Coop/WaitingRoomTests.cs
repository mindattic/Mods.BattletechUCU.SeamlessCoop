using System.Collections.Generic;
using NUnit.Framework;

using Mods.BattletechUCU.Coop;

namespace Mods.BattletechUCU.Coop.Tests;

/// <summary>The waiting room (owner, 2026-12-12, MOD7-T25): a party set up in PLAYERS at the main menu, before UCU can host.</summary>
public class WaitingRoomTests
{
    static KeyValuePair<ulong, string> M(ulong id, string name) => new KeyValuePair<ulong, string>(id, name);

    [Test]
    public void TheHostAndConnectedPlayersAreNotWaiting()
    {
        var members = new[] { M(1, "Host"), M(2, "Ana"), M(3, "Ben"), M(4, "Cy") };
        Assert.That(CoopRules.WaitingNames(members, 1, new HashSet<ulong> { 3 }), Is.EqualTo(new[] { "Ana", "Cy" }));
    }

    [Test]
    public void AtMostThreeFriendsWaitAndEachOnce()
    {
        var members = new[] { M(2, "Ana"), M(2, "Ana"), M(3, "Ben"), M(4, "Cy"), M(5, "Di") };
        Assert.That(CoopRules.WaitingNames(members, 1, null), Is.EqualTo(new[] { "Ana", "Ben", "Cy" }));
    }

    [Test]
    public void ANamelessMemberShowsTheirSteamId()
    {
        Assert.That(CoopRules.WaitingNames(new[] { M(76561198000000001, "") }, 1, null), Is.EqualTo(new[] { "76561198000000001" }));
        Assert.That(CoopRules.WaitingNames(null, 1, null), Is.Empty);
        Assert.That(CoopRules.WaitingNames(new[] { M(0, "nobody") }, 1, null), Is.Empty);
    }

    [Test]
    public void TheWordsTellWhatToDo()
    {
        Assert.That(CoopRules.WaitingFriendLine("Ana"), Does.Contain("Ana").And.Contain("load a save"));
        Assert.That(CoopRules.GuestWaitingLine("Hawke"), Is.EqualTo("Waiting for Hawke to load a save"));
        Assert.That(CoopRules.GuestWaitingLine(null), Is.EqualTo("Waiting for the host to load a save"));
        Assert.That(CoopRules.RejoiningText("Ana"), Does.Contain("every Mech in the lance has had its turn"));
        Assert.That(CoopRules.DecodeJoining(CoopRules.EncodeJoining("Ana")), Is.EqualTo("Ana"), "every player is told (MOD7-T70)");
        Assert.That(CoopRules.DecodeJoining(CoopRules.EncodeJoining("")), Is.Null);
        Assert.That(CoopRules.DecodeJoining("ccoop|plan|x"), Is.Null);
        Assert.That(CoopRules.AddressCopiedText("765"), Does.Contain("DIRECT ADDRESS"));
    }

    [Test]
    public void TheManualExplainsMakingAParty()
    {
        string all = string.Join("\n", System.Linq.Enumerable.Select(CoopRules.InfoPages("1"), p => p.title + " " + p.text));
        Assert.That(all, Does.Contain("MAKE A PARTY").And.Contain("YOUR ADDRESS").And.Contain("only chat"));
    }
}
