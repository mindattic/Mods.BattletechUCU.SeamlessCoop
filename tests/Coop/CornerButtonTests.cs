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
    [TestCase("SelectionStateMove", "Prep: Move")]
    [TestCase("SelectionStateSprint", "Prep: Sprint")]
    [TestCase("SelectionStateJump", "Prep: Jump")]
    [TestCase("SelectionStateFire", "Prep: Attack")]
    [TestCase("SelectionStateDoneWithMech", "Prep: Brace")]
    [TestCase("SelectionStateMoraleAttack", "Prep: Strike")]
    [TestCase("SelectionStateConfirmMorale", "Prep: Vigil")]
    [TestCase("SelectionStateSensorLock", "Prep: Lock")]
    [TestCase("SelectionStateNoActionAvailable", null)]
    [TestCase(null, null)]
    public void ASelectionStateNamesItsPlan(string state, string text) => Assert.That(CoopRules.IntentText(state), Is.EqualTo(text));

    [TestCase("SelectionStateMoraleAttack", "Called Shot", "Prep: Strike")]
    [TestCase("SelectionStateMWTargetSingleEnemy", "<b>Artillery</b> Strike", "Prep: Strike")]
    [TestCase("SelectionStateCommandTargetTwoPoints", "Strafe|Run", "Prep: StrafeRun")]
    [TestCase("SelectionStateAbilityInstant", "Supercalifragilistic", "Prep: Supercalifra")]
    [TestCase("SelectionStateAbilityInstant", "", null)]
    [TestCase("SelectionStateMove", "Anything", "Prep: Move")]
    public void TheGamesOwnButtonNameNamesAnAbility(string state, string action, string text) =>
        Assert.That(CoopRules.IntentText(state, action), Is.EqualTo(text));

    [TestCase("SelectionStateMove", true)]
    [TestCase("SelectionStateSprint", true)]
    [TestCase("SelectionStateJump", true)]
    [TestCase("SelectionStateMoveBackward", true)]
    [TestCase("SelectionStateFire", false)]
    [TestCase("SelectionStateDoneWithMech", false)]
    public void MovingStatesShareTheirSpot(string state, bool picks) => Assert.That(CoopRules.PicksASpot(state), Is.EqualTo(picks));

    [Test]
    public void ASpotTravelsAndClears()
    {
        Assert.That(CoopRules.DecodeAim(CoopRules.EncodeAim("p2", "guid-1", new[] { 12.345f, -3f, 400.5f, 271f }), out string p, out string a, out float[] spot), Is.True);
        Assert.That((p, a), Is.EqualTo(("p2", "guid-1")));
        Assert.That(spot, Is.EqualTo(new[] { 12.35f, -3f, 400.5f, 271f }).Within(0.01f));
        Assert.That(CoopRules.DecodeAim(CoopRules.EncodeAim("p2", "guid-1", null), out _, out _, out float[] cleared), Is.True);
        Assert.That(cleared, Is.Null);
        Assert.That(CoopRules.EncodeAim("p2", "guid-1", new[] { float.NaN, 0f, 0f, 0f }), Is.Null);
        Assert.That(CoopRules.DecodeAim("ccoop|aim|p2|guid-1|1|2", out _, out _, out _), Is.False);
        Assert.That(CoopRules.DecodeAim("ccoop|aim|p2|guid-1|1|2|x|4", out _, out _, out _), Is.False);
        Assert.That(CoopRules.DecodeAim("ccoop|intent|p2|guid-1|Prep: Move", out _, out _, out _), Is.False);
    }

    [TestCase(0.6f, 0f, 0.2f, true, TestName = "AMovedSpotIsSent")]
    [TestCase(0f, 12f, 0.2f, true, TestName = "ATurnedFacingIsSent")]
    [TestCase(0.6f, 0f, 0.05f, false, TestName = "NotFasterThanAboutSevenASecond")]
    [TestCase(0.1f, 2f, 1f, false, TestName = "NotForAJitter")]
    [TestCase(0f, 0f, 5f, true, TestName = "AStandingSpotIsRefreshed")]
    public void SpotsAreSentOnChange(float moved, float turned, float since, bool send) =>
        Assert.That(CoopRules.ShouldSendAim(moved, turned, since), Is.EqualTo(send));

    [Test]
    public void AnIntentRoundTripsAndAClearIsEmpty()
    {
        Assert.That(CoopRules.DecodeIntent(CoopRules.EncodeIntent("p2", "guid-1", "Prep: Brace")), Is.EqualTo(new[] { "p2", "guid-1", "Prep: Brace" }));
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
    [Test]
    public void OnTheShipTheButtonSitsLeftOfFunds()
    {
        // menu button at 1560, FUNDS panel 1380-1550 on the same line, the button wanted at 1530 (left of the menu, gutter 6)
        var target = new CoopRules.Box(1530, 52, 24, 24);
        var funds = new CoopRules.Box(1380, 54, 170, 22);
        var placed = CoopRules.PastObstacles(target, 6, new[] { funds });
        Assert.That(placed.Right, Is.EqualTo(1374).Within(0.01));
        Assert.That(placed.Y, Is.EqualTo(52));
    }

    [Test]
    public void SomethingBelowTheLineDoesNotMoveIt()
    {
        var target = new CoopRules.Box(1530, 52, 24, 24);
        var timeline = new CoopRules.Box(1400, 110, 200, 20);
        Assert.That(CoopRules.PastObstacles(target, 6, new[] { timeline }).X, Is.EqualTo(1530));
    }

    [Test]
    public void AtTheMainMenuItSitsLeftOfTheProfile()
    {
        var profile = new CoopRules.Box(1300, 72, 50, 50);
        var b = CoopRules.LeftOfPanel(profile, 939);
        Assert.That(b.Right, Is.LessThan(1300));
        Assert.That(b.CentreY, Is.EqualTo(profile.CentreY).Within(0.01));
    }
}
