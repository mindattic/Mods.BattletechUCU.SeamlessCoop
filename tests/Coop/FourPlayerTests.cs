using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

/// <summary>Up to four players (the host and three others): seats, the lance plan, the split, reloads and texts.</summary>
[NonParallelizable]
public class FourPlayerTests
{
    [SetUp] public void Spectate() => LanceSplit.UseDefaults(true);
    [TearDown] public void Classic() => LanceSplit.UseDefaults(false);

    [Test]
    public void SeatsGoInJoinOrder()
    {
        var book = new CoopRules.SeatBook();
        Assert.That(book.Seat(new[] { "a", "b", "c" }), Is.EqualTo(new[] { "", "a", "b", "c" }));
        Assert.That(book.SeatOf("c"), Is.EqualTo(4));
    }

    [Test]
    public void APlayerWhoLeavesAndComesBackKeepsTheirSeat()
    {
        var book = new CoopRules.SeatBook();
        book.Seat(new[] { "a", "b", "c" });
        Assert.That(book.Seat(new[] { "a", "c" }), Is.EqualTo(new[] { "", "a", null, "c" }));
        Assert.That(book.Seat(new[] { "c", "b", "a" }), Is.EqualTo(new[] { "", "a", "b", "c" }));
    }

    [Test]
    public void ANewPlayerPrefersASeatNobodyHasHeld()
    {
        var book = new CoopRules.SeatBook();
        book.Seat(new[] { "a", "b" });
        Assert.That(book.Seat(new[] { "a", "d" }), Is.EqualTo(new[] { "", "a", null, "d" }), "b may come back to seat 3");
    }

    [Test]
    public void WhenTheSeatsAreFullAGoneSeatIsReused()
    {
        var book = new CoopRules.SeatBook();
        book.Seat(new[] { "a", "b", "c" });
        Assert.That(book.Seat(new[] { "a", "c", "e" }), Is.EqualTo(new[] { "", "a", "e", "c" }));
        Assert.That(book.SeatOf("b"), Is.EqualTo(0));
    }

    [Test]
    public void AFifthPlayerHasNoSeat()
    {
        var book = new CoopRules.SeatBook();
        string[] seats = book.Seat(new[] { "a", "b", "c", "d" });
        Assert.That(seats, Does.Not.Contain("d"));
        Assert.That(book.SeatOf("d"), Is.EqualTo(0));
    }

    [Test]
    public void ImpersonatingAloneSeatsThePretendPlayers()
    {
        string[] seats = CoopRules.SplitSeats(new CoopRules.SeatBook(), new string[0], true, new[] { "P2", "P3", "P4" });
        Assert.That(seats, Is.EqualTo(new[] { "", "P2", "P3", "P4" }));
        Assert.That(CoopRules.SplitSeats(new CoopRules.SeatBook(), new[] { "real" }, true, new[] { "P2", "P3" }), Is.EqualTo(new[] { "", "real", null, null }),
            "a real friend replaces the pretend players");
    }

    [Test]
    public void EveryoneStartsAsASpectator()
    {
        var owners = new List<string>();
        CoopRules.ApplySplit(owners, 4, new[] { "", "a", "b", "c" });
        Assert.That(owners, Is.EqualTo(new[] { "", "", "", "" }));
        for (int p = 2; p <= 4; p++) Assert.That(LanceSplit.Spectates(LanceSplit.Seat(p), 4), Is.True);
    }

    [Test]
    public void EachSlotGoesToItsPlannedSeat()
    {
        LanceSplit.SetPlanned(1, SlotOwner.Guest);
        LanceSplit.SetPlanned(2, SlotOwner.Player3);
        LanceSplit.SetPlanned(3, SlotOwner.Player4);
        var owners = new List<string>();
        var unready = CoopRules.ApplySplit(owners, 4, new[] { "", "a", "b", "c" });
        Assert.That(owners, Is.EqualTo(new[] { "", "a", "b", "c" }));
        Assert.That(unready, Does.Contain("b"));
    }

    [Test]
    public void TheTwoPlayerSplitStillWorks()
    {
        LanceSplit.UseDefaults(false);
        var owners = new List<string>();
        CoopRules.ApplySplit(owners, 4, "g");
        Assert.That(owners, Is.EqualTo(new[] { "", "", "g", "g" }));
    }

    [Test]
    public void TheSplitIsLeftAloneWithNobodyElse()
    {
        var owners = new List<string> { "x" };
        Assert.That(CoopRules.ApplySplit(owners, 4, new[] { "", null, null, null }), Is.Empty);
        Assert.That(owners, Is.EqualTo(new[] { "x" }));
    }

    [Test]
    public void ThePlanTravelsWithAllFourSeats()
    {
        LanceSplit.SetPlanned(0, SlotOwner.Player4);
        LanceSplit.SetPlanned(1, SlotOwner.Player3);
        LanceSplit.SetPlanned(2, SlotOwner.Guest);
        string payload = CoopRules.EncodePlan(LanceSplit.Plan);
        Assert.That(payload, Does.StartWith("ccoop|plan|v1|43GH"));
        SlotOwner[] plan = CoopRules.DecodePlan(payload);
        Assert.That(plan.Take(4), Is.EqualTo(new[] { SlotOwner.Player4, SlotOwner.Player3, SlotOwner.Guest, SlotOwner.Host }));
    }

    [Test]
    public void SeatsTravelToTheGuests()
    {
        string payload = CoopRules.EncodeSeats(new Dictionary<string, int> { ["b"] = 3, ["a"] = 2, ["bad:id"] = 4, ["x"] = 9 });
        Assert.That(payload, Is.EqualTo("ccoop|seats|v1|a:2,b:3"));
        Assert.That(CoopRules.DecodeSeats(payload), Is.EqualTo(new Dictionary<string, int> { ["a"] = 2, ["b"] = 3 }));
        Assert.That(CoopRules.DecodeSeats("ccoop|plan|v1|HH"), Is.Null);
        Assert.That(CoopRules.DecodePlan(payload), Is.Null);
    }

    [Test]
    public void TheMechButtonGoesToTheNextPlayerHere()
    {
        Assert.That(CoopRules.NextSeat(SlotOwner.Host, new[] { 1, 2, 4 }), Is.EqualTo(SlotOwner.Guest));
        Assert.That(CoopRules.NextSeat(SlotOwner.Guest, new[] { 1, 2, 4 }), Is.EqualTo(SlotOwner.Player4));
        Assert.That(CoopRules.NextSeat(SlotOwner.Player4, new[] { 1, 2, 4 }), Is.EqualTo(SlotOwner.Host));
    }

    [Test]
    public void PlayersAreListedBySeat()
    {
        var players = CoopRules.SessionPlayers("H", "Host", new[] { new CoopRules.RosterRow("c", "C", true), new CoopRules.RosterRow("a", "A", true) });
        var seats = new Dictionary<string, int> { ["a"] = 2, ["c"] = 3 };
        var ordered = CoopRules.InSeatOrder(players, id => seats.TryGetValue(id, out int s) ? s : 0);
        Assert.That(ordered.Select(p => p.Id + p.Seat), Is.EqualTo(new[] { "H1", "a2", "c3" }));
    }

    [Test]
    public void ThreePretendPlayersAreListed()
    {
        var list = CoopRules.SessionPlayers("H", "Host", new CoopRules.RosterRow[0], new[] { ("P2", "Player 2"), ("P3", "Player 3"), ("P4", "Player 4") });
        Assert.That(list.Count, Is.EqualTo(4));
    }

    [Test]
    public void SessionsTakeFourPlayers()
    {
        Assert.That(CoopRules.SessionSize(4), Is.EqualTo(4));
        Assert.That(CoopRules.SessionSize(9), Is.EqualTo(4));
        Assert.That(CoopRules.SessionSize(1), Is.EqualTo(2));
    }

    [Test]
    public void UpToThreeOthersMayJoinABattle()
    {
        Assert.That(CoopRules.CanJoinBattle("p", "H", false, false, 2), Is.True);
        Assert.That(CoopRules.CanJoinBattle("p", "H", false, false, 3), Is.False);
        Assert.That(CoopRules.CanJoinBattle("p", "H", false, true, 3), Is.True, "a rejoin");
        Assert.That(CoopRules.CanJoinBattle("p", "H", true, true, 0), Is.False, "banned");
        Assert.That(CoopRules.CanJoinBattle("H", "H", false, false, 0), Is.False, "the host");
    }

    [Test]
    public void TheTextsCountEveryone()
    {
        Assert.That(CoopRules.LanceText(4), Is.EqualTo("Player 1 has Mechs 1-4; Players 2-4 watch until given a slot (SEAMLESS COOP > PARTY)"));
        LanceSplit.SetPlanned(3, SlotOwner.Player3);
        Assert.That(CoopRules.LanceText(4), Is.EqualTo("Player 1 has Mechs 1-3; Player 3 has Mechs 4; Players 2, 4 watch until given a slot (SEAMLESS COOP > PARTY)"));
        Assert.That(CoopRules.GuestGetsText(true), Does.Contain("Player 3: 4").And.Contain("between Mech turns").And.Contain("spectates"));
        Assert.That(CoopRules.HelpText(1, false, 4), Does.Contain("purple = P3").And.Contain("green = P4"));
    }

    [Test]
    public void TheTeamFollowsTheHostToAnotherSave()
    {
        Assert.That(CoopRules.IsOtherCampaign("A", false, "A", false), Is.False);
        Assert.That(CoopRules.IsOtherCampaign("A", false, "B", false), Is.True, "another campaign");
        Assert.That(CoopRules.IsOtherCampaign("A", false, "A", true), Is.True, "Campaign to Career");
        Assert.That(CoopRules.IsOtherCampaign("", false, "B", true), Is.False);
    }

}
