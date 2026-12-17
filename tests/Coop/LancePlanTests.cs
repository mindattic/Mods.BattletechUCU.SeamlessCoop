using System.Linq;
using System.Collections.Generic;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

/// <summary>The lance plan (who controls slots M1-M4, set in the SKULL MENU) and what follows it.</summary>
[TestFixture, NonParallelizable]
public class LancePlanTests
{
    [SetUp, TearDown]
    public void DefaultPlan() => LanceSplit.SetPlan(null);

    /// <summary>Hands a slot to the other of P1/P2 through the live setter (SetPlanned, as a drag in PLAYERS does).</summary>
    static SlotOwner Toggle(int slot)
    {
        SlotOwner to = LanceSplit.Planned(slot) == SlotOwner.Host ? SlotOwner.Guest : SlotOwner.Host;
        return LanceSplit.SetPlanned(slot, to) ? to : SlotOwner.None;
    }

    [Test]
    public void DefaultIsHostOneTwoGuestThreeFour()
    {
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("1-2"));
        Assert.That(CoopRules.SlotsText(SlotOwner.Guest), Is.EqualTo("3-4"));
    }

    [Test]
    public void ToggleGivesTheSlotToTheOtherPlayer()
    {
        Assert.That(Toggle(1), Is.EqualTo(SlotOwner.Guest));
        Assert.That(LanceSplit.OwnerOf(1, slotHasMech: true, guestConnected: true), Is.EqualTo(SlotOwner.Guest));
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("1"));
        Assert.That(CoopRules.SlotsText(SlotOwner.Guest), Is.EqualTo("2-4"));
        Assert.That(Toggle(1), Is.EqualTo(SlotOwner.Host));
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("1-2"));
    }

    [Test]
    public void SplitTextWithGaps()
    {
        Toggle(1); // host 1, guest 2
        Toggle(2); // host 3
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("1, 3"));
        Assert.That(CoopRules.SlotsText(SlotOwner.Guest), Is.EqualTo("2, 4"));
    }

    [Test]
    public void EverythingToOnePlayer()
    {
        for (int i = 0; i < 2; i++) Toggle(i);
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("none"));
        Assert.That(CoopRules.SlotsText(SlotOwner.Guest), Is.EqualTo("1-4"));
    }

    [Test]
    public void HostAloneStillControlsEverything()
    {
        Toggle(0);
        Assert.That(LanceSplit.OwnerOf(0, slotHasMech: true, guestConnected: false), Is.EqualTo(SlotOwner.Host));
    }

    [Test]
    public void OutOfRangeTogglesAreIgnored()
    {
        Assert.That(Toggle(-1), Is.EqualTo(SlotOwner.None));
        Assert.That(Toggle(LanceSplit.PlanSlots), Is.EqualTo(SlotOwner.None));
        Assert.That(LanceSplit.Planned(20), Is.EqualTo(SlotOwner.Guest));
    }

    [Test]
    public void PlanIsACopy()
    {
        SlotOwner[] plan = LanceSplit.Plan;
        plan[0] = SlotOwner.Guest;
        Assert.That(LanceSplit.Planned(0), Is.EqualTo(SlotOwner.Host));
    }

    [Test]
    public void UcuSlotOwnersFollowThePlan()
    {
        Toggle(1);
        Toggle(3);
        var owners = new List<string> { "", "", "G", "G" };
        List<string> unready = CoopRules.ApplySplit(owners, 4, "G");
        Assert.That(owners, Is.EqualTo(new[] { "", "G", "G", "" }));
        Assert.That(unready, Is.Not.Empty);
    }

    [Test]
    public void SoloTestFollowsThePlan()
    {
        Toggle(0);
        Assert.That(CoopRules.PretendPlayerOf(0), Is.EqualTo(2));
        Assert.That(CoopRules.PretendPlayerOf(1), Is.EqualTo(1));
    }

    [Test]
    public void PlanRoundTripsOverTheWire()
    {
        Toggle(0);
        Toggle(3);
        string payload = CoopRules.EncodePlan(LanceSplit.Plan);
        Assert.That(payload, Does.StartWith(CoopRules.SyncPrefix));
        Assert.That(payload, Is.EqualTo("ccoop|plan|v1|GHGHGGGG"));
        LanceSplit.SetPlan(null);
        LanceSplit.SetPlan(CoopRules.DecodePlan(payload));
        Assert.That(CoopRules.SlotsText(SlotOwner.Host), Is.EqualTo("2, 4"));
    }

    [Test]
    public void OtherMessagesAreNotPlans()
    {
        Assert.That(CoopRules.DecodePlan("ccoop|colours|v1|a:1"), Is.Null);
        Assert.That(CoopRules.DecodePlan(null), Is.Null);
        Assert.That(CoopRules.DecodeColours(CoopRules.EncodePlan(LanceSplit.Plan)), Is.Null);
        Assert.That(CoopRules.DecodeHello(CoopRules.EncodePlan(LanceSplit.Plan)), Is.Null);
    }

    [Test]
    public void ShortOrBadPlanKeepsTheDefaultsForTheRest()
    {
        SlotOwner[] plan = CoopRules.DecodePlan("ccoop|plan|v1|GX");
        Assert.That(plan[0], Is.EqualTo(SlotOwner.Guest));
        Assert.That(plan[1], Is.EqualTo(SlotOwner.Host));
        Assert.That(plan[2], Is.EqualTo(SlotOwner.Guest));
    }

    [Test]
    public void LanceTextFollowsThePlan()
    {
        Toggle(1);
        string help = CoopRules.LanceText(2);
        Assert.That(help, Does.Contain("Player 1 has Mechs 1; Player 2 has Mechs 2-4"));
    }

    [Test]
    public void TheLanceIsDealtByHowManyPlayersAreHere()
    {
        // MOD7-T13, owner 2026-12-12: two players P1 Mechs 1-2, P2 3-4; four players one each.
        Assert.That(CoopRules.CountPlan(new[] { 1, 2 }).Take(4), Is.EqualTo(new[] { SlotOwner.Host, SlotOwner.Host, SlotOwner.Guest, SlotOwner.Guest }));
        Assert.That(CoopRules.CountPlan(new[] { 1, 2, 3, 4 }).Take(4), Is.EqualTo(new[] { SlotOwner.Host, SlotOwner.Guest, SlotOwner.Player3, SlotOwner.Player4 }));
        Assert.That(CoopRules.CountPlan(new[] { 1, 2, 4 }).Take(4), Is.EqualTo(new[] { SlotOwner.Host, SlotOwner.Host, SlotOwner.Guest, SlotOwner.Player4 }), "three: the lower seat gets the extra Mech");
        Assert.That(CoopRules.CountPlan(new[] { 1 }).Take(4).All(o => o == SlotOwner.Host), Is.True, "alone: all the host's");
    }
}
