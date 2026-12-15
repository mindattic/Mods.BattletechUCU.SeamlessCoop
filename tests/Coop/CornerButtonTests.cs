using NUnit.Framework;

using Mods.BattletechUCU.Coop;

namespace Mods.BattletechUCU.Coop.Tests;

/// <summary>The corner button: its icon, where it goes, and the window's tabs (MOD7-T68).</summary>
public class CornerButtonTests
{
    [Test]
    public void TheIconHasARingAndFourPipsAndClearCorners()
    {
        const int n = 64;
        Assert.That(CoopRules.CoopMarkCoverage(0, 0, n), Is.EqualTo(0f), "corner clear");
        Assert.That(CoopRules.CoopMarkCoverage(n / 2, n / 2, n), Is.EqualTo(0f), "centre clear");
        Assert.That(CoopRules.CoopMarkCoverage(n / 2, 2, n), Is.EqualTo(1f), "ring at the top point");
        int pip = (int)((0.27 + 1) / 2 * n);
        foreach (var (x, y) in new[] { (pip, pip), (n - 1 - pip, pip), (pip, n - 1 - pip), (n - 1 - pip, n - 1 - pip) })
            Assert.That(CoopRules.CoopMarkCoverage(x, y, n), Is.EqualTo(1f), "pip " + x + "," + y);
        Assert.That(CoopRules.CoopMarkCoverage(-1, 0, n), Is.EqualTo(0f));
        Assert.That(CoopRules.CoopMarkCoverage(0, 0, 0), Is.EqualTo(0f));
    }

    [Test]
    public void TheButtonGoesLeftOfTheGamesCornerRowAtItsSmallestButtonsSize()
    {
        var buttons = new[]
        {
            new CoopRules.Box(1700, 10, 120, 40), // RETREAT
            new CoopRules.Box(1830, 10, 40, 40),  // menu
            new CoopRules.Box(1880, 10, 40, 40),  // menu
            new CoopRules.Box(900, 10, 40, 40),   // not the corner
            new CoopRules.Box(1880, 600, 40, 40), // not the top
        };
        var row = CoopRules.CornerRow(buttons, 1920, 1080);
        Assert.That(row.Count, Is.EqualTo(3));
        Assert.That(row[0].X, Is.EqualTo(1700));
        var b = CoopRules.LeftOfRow(row);
        Assert.That((b.X, b.Y, b.W, b.H), Is.EqualTo((1700f - 10 - 40, 10f, 40f, 40f)));
    }

    [Test]
    public void NoCornerButtonsMeansNoRow()
    {
        Assert.That(CoopRules.CornerRow(null, 1920, 1080), Is.Empty);
        Assert.That(CoopRules.CornerRow(new[] { new CoopRules.Box(10, 10, 40, 40) }, 1920, 1080), Is.Empty);
        Assert.That(CoopRules.LeftOfRow(null).W, Is.EqualTo(0));
        var f = CoopRules.CornerFallback(1920, 1080);
        Assert.That(f.Right, Is.LessThan(1920));
        Assert.That(f.W, Is.EqualTo(39));
    }

    [Test]
    public void OneButtonGetsASixthOfItsWidthAsTheGap()
    {
        var b = CoopRules.LeftOfRow(new[] { new CoopRules.Box(1860, 0, 60, 60) });
        Assert.That(b.X, Is.EqualTo(1860f - 10 - 60));
    }

    [Test]
    public void CheatsAreTheHostsInGame()
    {
        Assert.That(CoopRules.MenuTabs(true, true), Is.EqualTo(new[] { "PARTY", "OPTIONS", "CHEATS" }));
        Assert.That(CoopRules.MenuTabs(false, true), Is.EqualTo(new[] { "PARTY", "OPTIONS" }));
        Assert.That(CoopRules.MenuTabs(true, false), Is.EqualTo(new[] { "PARTY", "OPTIONS" }));
        Assert.That(CoopRules.ShownTab("CHEATS", CoopRules.MenuTabs(false, true)), Is.EqualTo("PARTY"));
        Assert.That(CoopRules.ShownTab("OPTIONS", CoopRules.MenuTabs(false, true)), Is.EqualTo("OPTIONS"));
    }
}

/// <summary>What each player is preparing, over their portraits (MOD7-T71).</summary>
public class IntentTests
{
    [TestCase("SelectionStateMove", "Preparing to Move")]
    [TestCase("SelectionStateSprint", "Preparing to Sprint")]
    [TestCase("SelectionStateJump", "Preparing to Jump")]
    [TestCase("SelectionStateFire", "Preparing to Fire")]
    [TestCase("SelectionStateDoneWithMech", "Bracing")]
    [TestCase("SelectionStateNoActionAvailable", null)]
    [TestCase(null, null)]
    public void ASelectionStateNamesItsPlan(string state, string text) => Assert.That(CoopRules.IntentText(state), Is.EqualTo(text));

    [Test]
    public void AnIntentRoundTripsAndAClearIsEmpty()
    {
        Assert.That(CoopRules.DecodeIntent(CoopRules.EncodeIntent("p2", "guid-1", "Bracing")), Is.EqualTo(new[] { "p2", "guid-1", "Bracing" }));
        Assert.That(CoopRules.DecodeIntent(CoopRules.EncodeIntent("p2", "guid-1", "")), Is.EqualTo(new[] { "p2", "guid-1", "" }));
    }

    [Test]
    public void AMalformedIntentIsRefused()
    {
        Assert.That(CoopRules.EncodeIntent("p|2", "g", "x"), Is.Null);
        Assert.That(CoopRules.EncodeIntent("", "g", "x"), Is.Null);
        Assert.That(CoopRules.DecodeIntent("ccoop|intent|a|b"), Is.Null);
        Assert.That(CoopRules.DecodeIntent("ccoop|intent|a|b|c|d"), Is.Null);
        Assert.That(CoopRules.DecodeIntent("ccoop|plan|x"), Is.Null);
        Assert.That(CoopRules.DecodeIntent(null), Is.Null);
    }
}
