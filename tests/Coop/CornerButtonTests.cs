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
        Assert.That(CoopRules.MenuTabs(true, true), Is.EqualTo(new[] { "PARTY", "OPTIONS", "MANUAL", "CHEATS" }));
        Assert.That(CoopRules.MenuTabs(false, true), Is.EqualTo(new[] { "PARTY", "OPTIONS", "MANUAL" }));
        Assert.That(CoopRules.MenuTabs(true, false), Is.EqualTo(new[] { "PARTY", "OPTIONS", "MANUAL" }));
        Assert.That(CoopRules.ShownTab("CHEATS", CoopRules.MenuTabs(false, true)), Is.EqualTo("PARTY"));
        Assert.That(CoopRules.ShownTab("OPTIONS", CoopRules.MenuTabs(false, true)), Is.EqualTo("OPTIONS"));
    }

    /// <summary>MOD7-T100: the MANUAL tab pages with BACK and NEXT, and starts at page 1 whenever it is picked from another tab.</summary>
    [Test]
    public void TheManualTabPagesAndStartsOverWhenPickedAgain()
    {
        Assert.That(CoopRules.ManualStep(0, -1, 8), Is.EqualTo(0));
        Assert.That(CoopRules.ManualStep(0, 1, 8), Is.EqualTo(1));
        Assert.That(CoopRules.ManualStep(7, 1, 8), Is.EqualTo(7));
        Assert.That(CoopRules.ManualStep(3, 0, 0), Is.EqualTo(0));
        Assert.That(CoopRules.ManualPageAfterTab("PARTY", "MANUAL", 5), Is.EqualTo(0));
        Assert.That(CoopRules.ManualPageAfterTab("MANUAL", "MANUAL", 5), Is.EqualTo(5));
        Assert.That(CoopRules.ManualPageAfterTab("MANUAL", "OPTIONS", 5), Is.EqualTo(5), "left alone while away; reset on the way back");
    }
}

/// <summary>What each player is preparing, over their portraits (MOD7-T71).</summary>
public class IntentTests
{
    [TestCase("SelectionStateMove", "MOVE")]
    [TestCase("SelectionStateSprint", "SPRINT")]
    [TestCase("SelectionStateJump", "JUMP")]
    [TestCase("SelectionStateFire", "ATTACK")]
    [TestCase("SelectionStateDoneWithMech", "BRACE")]
    [TestCase("SelectionStateMoraleAttack", "PRECISION STRIKE")]
    [TestCase("SelectionStateConfirmMorale", "VIGILANCE")]
    [TestCase("SelectionStateSensorLock", "SENSOR LOCK")]
    [TestCase("SelectionStateNoActionAvailable", null)]
    [TestCase(null, null)]
    public void ASelectionStateNamesItsPlan(string state, string text) => Assert.That(CoopRules.IntentText(state), Is.EqualTo(text));

    [TestCase("SelectionStateMoraleAttack", "Called Shot", "PRECISION STRIKE")]
    [TestCase("SelectionStateMWTargetSingleEnemy", "<b>Artillery</b> Strike", "ARTILLERY STRIKE")]
    [TestCase("SelectionStateCommandTargetTwoPoints", "Strafe|Run", "STRAFERUN")]
    [TestCase("SelectionStateAbilityInstant", "Supercalifragilisticexpialidocious", "SUPERCALIFRAGILISTICEXPI")]
    [TestCase("SelectionStateAbilityInstant", "", null)]
    [TestCase("SelectionStateMove", "Anything", "MOVE")]
    public void TheGamesOwnButtonNameNamesAnAbility(string state, string action, string text) =>
        Assert.That(CoopRules.IntentText(state, action), Is.EqualTo(text));

    [TestCase(true, false, true, true)]
    [TestCase(true, true, true, false)]
    [TestCase(true, false, false, false)]
    [TestCase(false, false, true, false)]
    public void OnlyAMechThatCanStillActShowsAPlan(bool mine, bool activated, bool available, bool plans) =>
        Assert.That(CoopRules.CanPlanWith(mine, activated, available), Is.EqualTo(plans));

    [TestCase("SelectionStateFire", "target")]
    [TestCase("SelectionStateMoraleAttack", "target")]
    [TestCase("SelectionStateDoneWithMech", "self")]
    [TestCase("SelectionStateConfirmMorale", "self")]
    [TestCase("SelectionStateCoolantVent", "self")]
    [TestCase("SelectionStateMove", null)]
    [TestCase("SelectionStateCommandTargetSinglePoint", null)]
    [TestCase(null, null)]
    public void AnActionLandsOnItsTargetOrOnTheMechItself(string state, string kind) => Assert.That(CoopRules.TargetOf(state), Is.EqualTo(kind));

    [Test]
    public void ATargetGoesOverTheWireAndClears()
    {
        Assert.That(CoopRules.DecodeTarget(CoopRules.EncodeTarget("p2", "guid-1", "enemy-7")), Is.EqualTo(new[] { "p2", "guid-1", "enemy-7" }));
        Assert.That(CoopRules.DecodeTarget(CoopRules.EncodeTarget("p2", "guid-1", "")), Is.EqualTo(new[] { "p2", "guid-1", "" }));
        Assert.That(CoopRules.EncodeTarget("p2", "guid-1", "a|b"), Is.Null);
        Assert.That(CoopRules.DecodeTarget("ccoop|intent|p2|guid-1|MOVE"), Is.Null);
    }

    [Test]
    public void TheAimMarkerHasARingTicksAndAnEdgeAndAnEmptyCentre()
    {
        CoopRules.AimMarkCoverage(48, 48, 96, out float centre, out float centreEdge);
        CoopRules.AimMarkCoverage(48 + 31, 48, 96, out float ring, out _);
        CoopRules.AimMarkCoverage(48, 48 - 40, 96, out float tick, out _);
        CoopRules.AimMarkCoverage(48 + 25, 48 + 25, 96, out float between, out float betweenEdge);
        Assert.That(centre + centreEdge, Is.Zero);
        Assert.That(ring, Is.EqualTo(1f));
        Assert.That(tick, Is.EqualTo(1f));
        Assert.That(between, Is.LessThan(1f));
        Assert.That(betweenEdge, Is.GreaterThanOrEqualTo(between));
    }

    [TestCase("SelectionStateMove", true)]
    [TestCase("SelectionStateShadowMove", true)]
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
