using System;
using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

/// <summary>NewPlayersSpectate: a new player has no Mechs until the host gives them one.</summary>
[NonParallelizable]
public class SpectatorTests
{
    [SetUp] public void Spectate() => LanceSplit.UseDefaults(true);
    [TearDown] public void Classic() => LanceSplit.UseDefaults(false);

    [Test]
    public void TheHostStartsWithEveryMech()
    {
        for (int slot = 0; slot < 12; slot++)
            Assert.That(LanceSplit.OwnerOf(slot, slotHasMech: true, guestConnected: true), Is.EqualTo(SlotOwner.Host));
        Assert.That(LanceSplit.Spectates(SlotOwner.Guest, 4), Is.True);
    }

    [Test]
    public void TheTextsSayTheyAreSpectating()
    {
        // Reworded with PLAYERS (MOD7-T31): a joiner with no slot "watches".
        Assert.That(CoopRules.ConnectedText("Gun", true), Does.Contain("watch"));
        Assert.That(CoopRules.JoinableLine(), Does.Contain("Invite to Game"));
        Assert.That(CoopRules.LanceText(2), Does.Contain("watch"));
    }

    [Test]
    public void ThePlanTheGuestReceivesKeepsSpectating()
    {
        LanceSplit.SetPlan(null);
        Assert.That(LanceSplit.Plan, Has.All.EqualTo(SlotOwner.Host));
    }

}
