using System.Collections.Generic;
using NUnit.Framework;

using Mods.BattletechUCU.Coop;

namespace Mods.BattletechUCU.Coop.Tests;

/// <summary>The waiting room (owner, 2026-12-12, MOD7-T25): a party set up in PLAYERS at the main menu, before UCU can host.</summary>
public class WaitingRoomTests
{
    [TestCase("This lobby is full.", true)]
    [TestCase("You are currently banned from this lobby.", true)]
    [TestCase("Game data mismatch (def hash)", true)]
    [TestCase("Password authentication failed.", true)]
    [TestCase("Your join request expired. Ask the host to open the lobby again.", false)]
    [TestCase("Connection timed out.", false)]
    [TestCase(null, false)]
    public void ARefusalThatWontChangeEndsTheWait(string english, bool ends) =>
        Assert.That(CoopRules.RefusalEndsWait(english), Is.EqualTo(ends));

    static KeyValuePair<ulong, string> M(ulong id, string name) => new KeyValuePair<ulong, string>(id, name);

    [TestCase(3f, true, true, false, true, TestName = "AFriendWaitingOnThePlayersTurnBracesTheLance")]
    [TestCase(1f, true, true, false, false, TestName = "NotBeforeEveryoneHasSeenTheLine")]
    [TestCase(9f, false, true, false, false, TestName = "NotOnTheEnemyTurn")]
    [TestCase(9f, true, false, false, false, TestName = "NotWithNoMechLeftToAct")]
    [TestCase(9f, true, true, true, false, TestName = "NotWhileSomethingMovesOrFires")]
    public void TheLanceBracesForAJoiner(float waited, bool playersTurn, bool mechToBrace, bool orderActive, bool expected) =>
        Assert.That(CoopRules.BraceForJoiner(waited, playersTurn, mechToBrace, orderActive), Is.EqualTo(expected));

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
        Assert.That(CoopRules.RejoiningText("Ana"), Does.Contain("the lance braces"));
        Assert.That(CoopRules.DecodeJoining(CoopRules.EncodeJoining("Ana")), Is.EqualTo("Ana"), "every player is told (MOD7-T70)");
        Assert.That(CoopRules.DecodeJoining(CoopRules.EncodeJoining("")), Is.Null);
        Assert.That(CoopRules.DecodeJoining(CoopRules.EncodeJoining(new string('x', 80))), Is.EqualTo(new string('x', 64)), "a long name still reaches the guests");
        Assert.That(CoopRules.DecodeJoining("ccoop|plan|x"), Is.Null);
        Assert.That(CoopRules.AddressCopiedText("765"), Does.Contain("DIRECT ADDRESS"));
    }

    [Test]
    public void TheManualExplainsMakingAParty()
    {
        string all = string.Join("\n", System.Linq.Enumerable.Select(CoopRules.InfoPages("1"), p => p.title + " " + p.text));
        Assert.That(all, Does.Contain("MAKE A PARTY").And.Contain("YOUR ADDRESS").And.Contain("The chat is the game's own"));
    }
}
