using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using NUnit.Framework;

/// <summary>
/// The SKULL MENU decides who controls which Mech (owner, 2026-12-12: "whoever fields the Mechs doesn't matter, it
/// matters what is configured in the SKULL MENU"): lance slots M1-M4 by the plan, dealt by player count, rearranged by
/// the host in PLAYERS.
/// </summary>
public class SkullMenuTests
{
    static SlotOwner[] Plan(params int[] seats) => seats.Select(s => (SlotOwner)s).ToArray();

    [Test]
    public void AloneP1ControlsEverySlot() =>
        Assert.That(CoopRules.CountPlan(new[] { 1 }).Take(4), Is.EqualTo(Plan(1, 1, 1, 1)));

    [Test]
    public void TwoPlayersSplitTheLanceInHalves() =>
        Assert.That(CoopRules.CountPlan(new[] { 1, 2 }).Take(4), Is.EqualTo(Plan(1, 1, 2, 2)));

    [Test]
    public void ThreePlayersGiveP1TheSpare() =>
        Assert.That(CoopRules.CountPlan(new[] { 1, 2, 3 }).Take(4), Is.EqualTo(Plan(1, 1, 2, 3)));

    [Test]
    public void FourPlayersOneEach() =>
        Assert.That(CoopRules.CountPlan(new[] { 1, 2, 3, 4 }).Take(4), Is.EqualTo(Plan(1, 2, 3, 4)));

    [Test]
    public void ContactsListEachPlayersSlots()
    {
        var bySeat = CoopRules.ContactSlots(Plan(1, 1, 2, 2), 4, new[] { 1, 2 });
        Assert.That(bySeat[1], Is.EqualTo(new[] { 0, 1 }));
        Assert.That(bySeat[2], Is.EqualTo(new[] { 2, 3 }));
    }

    [Test]
    public void ASlotOfSomeoneWhoLeftIsListedUnderP1()
    {
        var bySeat = CoopRules.ContactSlots(Plan(1, 1, 2, 3), 4, new[] { 1, 2 });
        Assert.That(bySeat[1], Is.EqualTo(new[] { 0, 1, 3 }));
        Assert.That(bySeat.ContainsKey(3), Is.False, "only players here are listed");
    }

    [Test]
    public void APlayerWithNoSlotsIsStillListed()
    {
        var bySeat = CoopRules.ContactSlots(Plan(1, 1, 1, 1), 4, new[] { 1, 3 });
        Assert.That(bySeat[3], Is.Empty);
    }

    [Test]
    public void P1IsAlwaysListed() =>
        Assert.That(CoopRules.ContactSlots(Plan(2, 2, 2, 2), 4, new int[0]).Keys, Is.EqualTo(new[] { 1 }));

    [Test]
    public void OnlyTheHostDragsSlots()
    {
        Assert.That(CoopRules.MayDrag(true, 1, 2), Is.True);
        Assert.That(CoopRules.MayDrag(false, 1, 2), Is.False);
        Assert.That(CoopRules.MayDrag(true, 2, 2), Is.False, "onto the same player");
        Assert.That(CoopRules.MayDrag(true, 1, 5), Is.False);
    }

    [Test]
    public void ASlotLineNamesTheMechWhereKnown()
    {
        Assert.That(CoopRules.SlotLine(0, null, null), Is.EqualTo("M1"));
        Assert.That(CoopRules.SlotLine(2, "Blackjack", "Dekker"), Is.EqualTo("M3  Blackjack (Dekker)"));
        Assert.That(CoopRules.SlotLine(3, "Atlas", null), Is.EqualTo("M4  Atlas"));
    }

    [Test]
    public void TheManualExplainsTheSkullMenuAndSlots()
    {
        string all = string.Join("\n", CoopRules.InfoPages("x").Select(p => p.title + "\n" + p.text));
        Assert.That(all, Does.Contain("PARTY"));
        Assert.That(all, Does.Contain("M1"));
        Assert.That(all, Does.Contain("READY"));
        Assert.That(all, Does.Not.Contain("'Mech"));
        Assert.That(all, Does.Contain("SEAMLESS COOP"), "the MANUAL points to the settings screen");
    }
}
