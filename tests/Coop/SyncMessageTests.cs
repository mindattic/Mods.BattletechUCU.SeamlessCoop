using System;
using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;
using Row = Mods.BattletechUCU.Coop.CoopRules.RosterRow;

/// <summary>The host-to-guest messages: colours and hello.</summary>
public class SyncMessageTests
{
    [Test]
    public void ColoursRoundTrip()
    {
        var colours = new Dictionary<string, int> { ["765611981"] = 2, ["host-guid"] = 0 };
        string payload = CoopRules.EncodeColours(colours);
        Assert.That(payload, Does.StartWith(CoopRules.SyncPrefix));
        Assert.That(CoopRules.DecodeColours(payload), Is.EquivalentTo(colours));
    }
    [Test] public void NoColoursIsAnEmptyMap() => Assert.That(CoopRules.DecodeColours(CoopRules.EncodeColours(new Dictionary<string, int>())), Is.Empty);
    [Test] public void UnsafeIdsAreNotSent() => Assert.That(CoopRules.EncodeColours(new Dictionary<string, int> { ["a:b"] = 1, ["c,d"] = 1, ["ok"] = 1 }), Does.EndWith("|ok:1"));
    [Test] public void BadEntriesAreSkipped() => Assert.That(CoopRules.DecodeColours("ccoop|colours|v1|a:1,b:x,c:99,:2,d:-1"), Is.EquivalentTo(new Dictionary<string, int> { ["a"] = 1 }));
    [Test]
    public void TwentyColoursAndTheFirstTenKeepTheirPlaces()
    {
        Assert.That(CoopRules.ColourHex, Has.Length.EqualTo(20));
        Assert.That(CoopRules.ColourNames, Has.Length.EqualTo(CoopRules.ColourHex.Length));
        Assert.That(CoopRules.ColourHex.Take(4), Is.EqualTo(new[] { "409FFF", "FF9F40", "9F40FF", "40FF40" }), "P1 blue, P2 orange, P3 purple, P4 green");
        Assert.That(CoopRules.ColourHex.Distinct().Count(), Is.EqualTo(20));
        Assert.That(CoopRules.DecodeColours("ccoop|colours|v1|a:19"), Is.EquivalentTo(new Dictionary<string, int> { ["a"] = 19 }));
    }
    [Test]
    public void AColourPickTravelsToTheHost()
    {
        Assert.That(CoopRules.DecodeColourPick(CoopRules.EncodeColourPick("p2", 13), out string id, out int c), Is.True);
        Assert.That((id, c), Is.EqualTo(("p2", 13)));
        Assert.That(CoopRules.EncodeColourPick("p2", 20), Is.Null);
        Assert.That(CoopRules.EncodeColourPick("a|b", 1), Is.Null);
        Assert.That(CoopRules.DecodeColourPick("ccoop|colour|p2|-1", out _, out _), Is.False);
        Assert.That(CoopRules.DecodeColourPick("ccoop|colours|v1|a:1", out _, out _), Is.False);
    }
    [Test] public void OtherMessagesAreNotColours() => Assert.That(CoopRules.DecodeColours("cmp8|setup|..."), Is.Null);
    [Test] public void NullIsNotColours() => Assert.That(CoopRules.DecodeColours(null), Is.Null);

    [Test] public void HelloCarriesVersionAndHostId() => Assert.That(CoopRules.DecodeHello(CoopRules.EncodeHello("v2", "abc")), Is.EqualTo(new[] { "v2", "abc" }));
    [Test] public void AnOlderHelloWithoutIdStillReads() => Assert.That(CoopRules.DecodeHello("ccoop|hello|v1|v1"), Is.EqualTo(new[] { "v1", "" }));
    [Test] public void NotAHello() => Assert.That(CoopRules.DecodeHello(CoopRules.EncodeColours(new Dictionary<string, int>())), Is.Null);

    [Test] public void SameVersionNoWarning() => Assert.That(CoopRules.VersionMismatchText("v2", "v2"), Is.Null);
    [Test] public void DifferentVersionWarns() => Assert.That(CoopRules.VersionMismatchText("v2", "v1"), Does.Contain("v2").And.Contain("v1").And.Contain("same version"));
    [Test] public void UnknownHostVersionNoWarning() => Assert.That(CoopRules.VersionMismatchText("", "v2"), Is.Null);

    [Test]
    public void UcuDropsMessagesItDoesNotKnow()
    {
        // The prefix must not collide with any UCU payload (cmp…, snapshot "v3|…"): a guest without the mod ignores it.
        Assert.That(CoopRules.SyncPrefix, Does.Not.StartWith("cmp"));
        Assert.That(CoopRules.SyncPrefix, Does.EndWith("|"));
    }
}
