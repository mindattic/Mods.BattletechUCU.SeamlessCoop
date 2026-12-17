using System;
using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;
using Row = Mods.BattletechUCU.Coop.CoopRules.RosterRow;

public class WinAndLeaveTests
{
    [Test] public void SinglePlayerCanWin() => Assert.That(CoopRules.CanWinMission(coopBattle: false, isHost: false));
    [Test] public void TheHostCanWinACoopBattle() => Assert.That(CoopRules.CanWinMission(true, true));
    [Test] public void TheGuestCannotItWouldBreakLockstep() => Assert.That(CoopRules.CanWinMission(true, false), Is.False);

    [Test] public void WhoLeftIsFound() => Assert.That(CoopRules.Left(new[] { "a", "b" }, new[] { "b" }), Is.EqualTo(new[] { "a" }));
    [Test] public void NobodyLeft() => Assert.That(CoopRules.Left(new[] { "a" }, new[] { "a", "c" }), Is.Empty);
    [Test] public void EveryoneLeftWhenTheListIsEmpty() => Assert.That(CoopRules.Left(new[] { "a", "b" }, null), Is.EqualTo(new[] { "a", "b" }));
    [Test] public void NothingBefore() => Assert.That(CoopRules.Left(null, new[] { "a" }), Is.Empty);
    [Test] public void LeaverTextSaysWhoHasTheirMechs()
    {
        Assert.That(CoopRules.LeftText("GunGreenEyes", true), Does.StartWith("GunGreenEyes has left.").And.Contain("You control their Mechs"));
        Assert.That(CoopRules.LeftText(null, false), Is.EqualTo("A player has left."));
    }
    [Test] public void WaitingTextInMinutes() => Assert.That(CoopRules.WaitingText(300), Does.Contain("5 minutes").And.Contain("Leave Join Campaign to stop"));
    [Test] public void WaitingTextInSeconds() => Assert.That(CoopRules.WaitingText(60), Does.Contain("60 seconds"));
    [Test] public void AnAddressThatDoesNotAnswerMayBeBlocked() =>
        Assert.That(CoopRules.WaitingText(300, address: true), Does.Contain("port isn't open").And.Contain("address is wrong").And.Contain("5 minutes"));

    /// <summary>MOD7-T81: a Mech another player edits shows as theirs, in short upper case.</summary>
    [Test] public void AMechAnotherPlayerEditsIsShownAsTheirs()
    {
        Assert.That(CoopRules.ShowsLock("p2", "p1"), Is.True);
        Assert.That(CoopRules.ShowsLock("p1", "p1"), Is.False);
        Assert.That(CoopRules.ShowsLock(null, "p1"), Is.False);
        Assert.That(CoopRules.LockText(2, "Gideon"), Is.EqualTo("P2 EDITING"));
        Assert.That(CoopRules.LockText(0, "Gideon"), Is.EqualTo("GIDEON"));
        Assert.That(CoopRules.LockText(0, "AVeryLongCallsign"), Is.EqualTo("AVERYLONG…"));
        Assert.That(CoopRules.LockText(0, null), Is.EqualTo("IN USE"));
    }

    /// <summary>MOD7-T81: a part in someone's build can't be scrapped; a spare can.</summary>
    [Test] public void APartInABuildCantBeScrapped()
    {
        Assert.That(CoopRules.MayScrap(1, 1), Is.False);
        Assert.That(CoopRules.MayScrap(2, 1), Is.True);
        Assert.That(CoopRules.MayScrap(1, 0), Is.True);
        Assert.That(CoopRules.ScrapRefusal("Medium Laser", "Player 2"), Is.EqualTo("Medium Laser is in a build in an open Mech Lab (Player 2): it can't be scrapped until it is put back."));
    }

    [Test]
    public void AMessageStillInUcusNetworkFormIsPutIntoWords()
    {
        Assert.That(CoopRules.IsWireText("{0} is editing this 'Mech.\u001fPlayer 2\u001fRepair"), Is.True);
        Assert.That(CoopRules.IsWireText("Player 2 is editing this 'Mech."), Is.False);
        Assert.That(CoopRules.IsWireText(null), Is.False);
    }

    [Test]
    public void APickGoesOverTheWireAndBackAgain()
    {
        string wire = CoopRules.EncodePick("second-player-player-2", "event", 1, "Tell them | no");
        Assert.That(CoopRules.DecodePick(wire, out string player, out string kind, out int index, out string label), Is.True);
        Assert.That(player, Is.EqualTo("second-player-player-2"));
        Assert.That(kind, Is.EqualTo("event"));
        Assert.That(index, Is.EqualTo(1));
        Assert.That(label, Is.EqualTo("Tell them | no"));
        Assert.That(CoopRules.DecodePick(CoopRules.EncodePick("p", "chat", 0, ""), out _, out _, out _, out _), Is.False);
        Assert.That(CoopRules.DecodePick("ccoop|where|v1|p|Store", out _, out _, out _, out _), Is.False);
    }

    [Test]
    public void APickMarksTheAnswerWithItsWordsElseItsPlace()
    {
        var shown = new[] { "<color=#88f>[Tactics 3]</color> Flank them.", "Hold the line.", "Retreat." };
        Assert.That(CoopRules.PickedAnswer(shown, 0, "Hold  the LINE."), Is.EqualTo(1));
        Assert.That(CoopRules.PickedAnswer(shown, 2, "Something reworded"), Is.EqualTo(2));
        Assert.That(CoopRules.PickedAnswer(shown, 5, "Gone"), Is.EqualTo(-1));
        Assert.That(CoopRules.PickedAnswer(shown, -1, "Retreat."), Is.EqualTo(-1));
        Assert.That(CoopRules.PlainAnswer("<b>Flank</b>  them."), Is.EqualTo("flank them."));
    }

    /// <summary>A pick that arrives after its question moved on here never marks the next question (MOD7-T103): it fits
    /// only answers that carry its words; one without words fits any question shown.</summary>
    [Test]
    public void ALatePickNeverMarksTheNextQuestion()
    {
        var next = new[] { "Pay them.", "Walk away." };
        Assert.That(CoopRules.PickFitsShown(next, "Hold the line."), Is.False, "the last question's answer");
        Assert.That(CoopRules.PickFitsShown(next, "walk  AWAY."), Is.True);
        Assert.That(CoopRules.PickFitsShown(next, ""), Is.True, "no words: its place decides");
        Assert.That(CoopRules.PickFitsShown(new string[0], "Pay them."), Is.False, "nothing shown yet");
    }

    [Test]
    public void AVideoSkipsOnlyWhenEveryoneWatchingSkips()
    {
        string wire = CoopRules.EncodeSkip("second-player-player-2", "Video/intro_cinematic", "skip");
        Assert.That(CoopRules.DecodeSkip(wire, out string player, out string video, out string state), Is.True);
        Assert.That((player, video, state), Is.EqualTo(("second-player-player-2", "Video/intro_cinematic", "skip")));
        Assert.That(CoopRules.DecodeSkip(CoopRules.EncodeSkip("p", "v", "maybe"), out _, out _, out _), Is.False);

        Assert.That(CoopRules.SkipNow(new[] { "host" }, new[] { "host" }), Is.True, "one watcher alone skips at once");
        Assert.That(CoopRules.SkipNow(new[] { "host", "p2" }, new[] { "host" }), Is.False);
        Assert.That(CoopRules.SkipNow(new[] { "host", "p2" }, new[] { "p2", "host" }), Is.True);
        Assert.That(CoopRules.SkipNow(new string[0], new string[0]), Is.False);

        Assert.That(CoopRules.SkipText(new[] { 2 }, new[] { 3, 1 }), Is.EqualTo("SKIP (ESC): P2 READY · WAITING FOR P1, P3"));
        Assert.That(CoopRules.SkipText(new[] { 1, 2 }, new int[0]), Is.EqualTo("SKIP (ESC): P1, P2 READY"));
    }

    /// <summary>MOD7-T83: a camera position the room lacks is skipped (it threw and left a guest's Mech Lab on screen).</summary>
    [Test] public void ACameraPositionTheRoomLacksIsSkipped()
    {
        Assert.That(CoopRules.HasCameraPosition(1, 1, false, 0, 0), Is.False);
        Assert.That(CoopRules.HasCameraPosition(1, 3, false, 0, 0), Is.True);
        Assert.That(CoopRules.HasCameraPosition(1, 3, true, 3, 1), Is.False);
        Assert.That(CoopRules.HasCameraPosition(-1, 3, false, 0, 0), Is.False);
    }

    /// <summary>MOD7-T81: the MechWarrior check-out table travels; UCU's Barracks requests name the MechWarrior.</summary>
    [Test] public void MechWarriorCheckOuts()
    {
        var table = new System.Collections.Generic.Dictionary<string, string> { ["pilot_sim_starter_medusa"] = "p2", ["pilot,odd;id"] = "host id" };
        string payload = CoopRules.EncodePilotLocks(table);
        Assert.That(payload, Does.StartWith("ccoop|pilots|v1|"));
        Assert.That(CoopRules.DecodePilotLocks(payload), Is.EquivalentTo(table));
        Assert.That(CoopRules.DecodePilotLocks("ccoop|pilots|v1|"), Is.Empty);
        Assert.That(CoopRules.DecodePilotLocks("ccoop|intent|x"), Is.Null);

        Assert.That(CoopRules.TryReadPilotRequest("v1;levelup;3;pilot_sim_starter_medusa;9;1,2,3,4;x", out string op, out string id), Is.True);
        Assert.That(op, Is.EqualTo("levelup"));
        Assert.That(id, Is.EqualTo("pilot_sim_starter_medusa"));
        Assert.That(CoopRules.TryReadPilotRequest("v1;hire;3;pilot_x", out _, out _), Is.False);
        Assert.That(CoopRules.TryReadPilotRequest("v1;dismiss;3", out _, out _), Is.False);
        Assert.That(CoopRules.IsPilotLockOp("pilot-out") && CoopRules.IsPilotLockOp("pilot-in") && !CoopRules.IsPilotLockOp("colour"), Is.True);
        Assert.That(CoopRules.PilotLockText("Player 2", "Medusa"), Does.StartWith("Player 2 is working with Medusa in the Barracks."));
    }

    /// <summary>MOD7-T77: a host joined by address is rejoined after a drop, as a Steam host is.</summary>
    [Test] public void AHostJoinedByAddressIsRejoined()
    {
        Assert.That(CoopRules.ShouldAutoRejoin("CONNECTION LOST", 0, "192.168.1.5:16052", true, false), Is.True);
        Assert.That(CoopRules.ShouldAutoRejoin("CONNECTION LOST", 0, null, true, false), Is.False);
        Assert.That(CoopRules.ShouldAutoRejoin("REMOVED FROM CAMPAIGN", 0, "192.168.1.5:16052", true, false), Is.False);
        Assert.That(CoopRules.RejoinAddress("", "192.168.1.5", 16052), Is.EqualTo("192.168.1.5:16052"));
        Assert.That(CoopRules.RejoinAddress("8.8.4.4", "10.0.0.2", 16052), Is.EqualTo("10.0.0.2:16052"));
        Assert.That(CoopRules.RejoinAddress("8.8.4.4", null, 16052), Is.EqualTo("8.8.4.4:16052"));
        Assert.That(CoopRules.RejoinAddress(null, null, 16052), Is.Null);
        Assert.That(CoopRules.RejoinAddress("::1", null, 16052), Is.EqualTo("::1"));
        Assert.That(CoopRules.RejoinAddress("::1", null, 16053), Is.Null);
    }

    /// <summary>MOD7-T82: where each player is on the ship.</summary>
    [Test] public void WhereEachPlayerIs()
    {
        Assert.That(CoopRules.WhereText("MECH_BAY", true, "Blackjack"), Is.EqualTo("Mech Lab: Blackjack"));
        Assert.That(CoopRules.WhereText("BARRACKS", false, "Hawke"), Is.EqualTo("Barracks: Hawke"));
        Assert.That(CoopRules.WhereText("SHOP", false, null), Is.EqualTo("Store"));
        Assert.That(CoopRules.WhereText("SHIP", false, null), Is.EqualTo(""));
        Assert.That(CoopRules.DecodeWhere(CoopRules.EncodeWhere("id|1", "Barracks: A|B"), out string who, out string text), Is.True);
        Assert.That(who, Is.EqualTo("id|1"));
        Assert.That(text, Is.EqualTo("Barracks: A|B"));
        Assert.That(CoopRules.DecodeWhere("ccoop|intent|x", out _, out _), Is.False);
    }

    /// <summary>MOD7-T83: the host's campaign, as a guest was sent it, is never hosted from the guest's game.</summary>
    [Test] public void AGuestsCopyIsNeverHosted()
    {
        Assert.That(CoopRules.ShouldAutoHost(true, false, true, false, false, false, false, guestsCopy: true), Is.False);
        Assert.That(CoopRules.ShouldAutoHost(true, false, true, false, false, false, false, guestsCopy: false), Is.True);
    }

    /// <summary>MOD7-T74: Steam never connects an account to itself.</summary>
    [Test] public void YourOwnSteamIdIsNotAHost()
    {
        Assert.That(CoopRules.IsOwnSteamId(76561198022398620UL, "76561198022398620"), Is.True);
        Assert.That(CoopRules.IsOwnSteamId(76561198022398621UL, "76561198022398620"), Is.False);
        Assert.That(CoopRules.IsOwnSteamId(76561198022398620UL, null), Is.False); // Steam not running: let UCU try
        Assert.That(CoopRules.IsOwnSteamId(0, "0"), Is.False);
    }
}
