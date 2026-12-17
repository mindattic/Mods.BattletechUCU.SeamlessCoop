using Mods.BattletechUCU.Coop;
using NUnit.Framework;

/// <summary>The host tells its guests its name and Steam id (MOD7-T6, played 2026-12-12: a guest that joined by address
/// showed P1 as "Host", Steam unknown).</summary>
public class HostInfoTests
{
    [Test]
    public void TheHostsNameAndSteamIdSurviveTheTrip()
    {
        string[] back = CoopRules.DecodeHost(CoopRules.EncodeHost("GideonKain", "76561198022398620"));
        Assert.That(back, Is.EqualTo(new[] { "GideonKain", "76561198022398620" }));
    }

    [Test]
    public void UnknownPartsComeBackNullAndBarsCantBreakIt()
    {
        Assert.That(CoopRules.DecodeHost(CoopRules.EncodeHost(null, null)), Is.EqualTo(new string[] { null, null }));
        Assert.That(CoopRules.DecodeHost(CoopRules.EncodeHost("a|b", null))[0], Is.EqualTo("a/b"));
    }

    [Test]
    public void ItIsNotAHelloAndAHelloIsNotIt()
    {
        string host = CoopRules.EncodeHost("X", "1");
        Assert.That(CoopRules.DecodeHello(host), Is.Null);
        Assert.That(CoopRules.DecodeHost(CoopRules.EncodeHello("v2.4.7-5B", "id")), Is.Null);
        Assert.That(host, Does.StartWith(CoopRules.SyncPrefix), "an older guest drops what it doesn't know");
    }

    [Test]
    public void GuestsAreMadeReadyOnlyWhenGuestsAlwaysReadyIsOn()
    {
        // MOD7-T12: on, every connected guest counts as ready; off (the default, owner 2026-12-12) UCU's own ready check.
        var ready = new System.Collections.Generic.HashSet<string> { "a" };
        Assert.That(CoopRules.ReadyToAdd(ready, new[] { "a", "b", "", null, "b" }, true), Is.EqualTo(new[] { "b" }));
        Assert.That(CoopRules.ReadyToAdd(ready, new[] { "b" }, false), Is.Empty, "off: UCU's own ready check");
    }
}
