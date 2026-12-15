using System;
using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;

/// <summary>The players listed in the top-right corner during co-op.</summary>
public class PlayersOverlayTests
{
    [Test]
    public void ShownInACoopSessionWithTwoPlayers() =>
        Assert.That(CoopRules.ShowPlayersOverlay(true, true, true, false, 2), Is.True);

    [Test]
    public void ShownAtTheMainMenuWhileThePartyWaits() =>
        Assert.That(CoopRules.ShowPlayersOverlay(true, true, false, false, 2), Is.True);

    [TestCase(true, false, true, false, 1, TestName = "alone, not hosting yet")]
    [TestCase(true, true, true, false, 1, TestName = "hosting alone")]
    public void AlwaysShown(bool enabled, bool session, bool inGame, bool loading, int players) =>
        Assert.That(CoopRules.ShowPlayersOverlay(enabled, session, inGame, loading, players), Is.True);

    [TestCase(false, true, true, false, 2, TestName = "setting off")]
    [TestCase(true, true, true, true, 2, TestName = "loading screen")]
    public void Hidden(bool enabled, bool session, bool inGame, bool loading, int players) =>
        Assert.That(CoopRules.ShowPlayersOverlay(enabled, session, inGame, loading, players), Is.False);

    [Test]
    public void EachKindOfScreenHasItsOwnPanelPlace()
    {
        Assert.That(CoopRules.OverlayScreenKey(false, true, lanceScreen: true), Is.EqualTo("Lance"));
        Assert.That(CoopRules.OverlayScreenKey(false, true), Is.EqualTo("Ship"));
        Assert.That(CoopRules.OverlayScreenKey(true, true, lanceScreen: true), Is.EqualTo("Battle"), "battle wins");
        Assert.That(CoopRules.OverlayScreenKey(false, false), Is.EqualTo("Menu"));
    }

    [Test]
    public void TheTextSizeHasStepsAroundTheGamesOwn()
    {
        // Owner, 2026-12-12: SETTINGS > TEXT SIZE.
        Assert.That(CoopRules.TextSizeSteps, Does.Contain(100));
        Assert.That(CoopRules.TextSizeSteps[CoopRules.NearestTextSizeStep(100)], Is.EqualTo(100));
        Assert.That(CoopRules.TextSizeSteps[CoopRules.NearestTextSizeStep(10)], Is.EqualTo(CoopRules.TextSizeSteps.Min()));
    }

}
