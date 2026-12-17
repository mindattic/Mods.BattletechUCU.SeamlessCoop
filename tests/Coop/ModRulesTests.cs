using System.Linq;
using Mods.BattletechUCU.Coop;
using NUnit.Framework;

/// <summary>The MANUAL: one tutorial for the whole mod, a tab of SEAMLESS COOP (owner, 2026-12-16, MOD7-T100).</summary>
public class ModRulesTests
{
    [Test]
    public void OneTutorialTeachesTheModFromPageOne()
    {
        var pages = CoopRules.InfoPages("2.4.7-5B");
        Assert.That(pages.Count, Is.GreaterThanOrEqualTo(5));
        Assert.That(CoopRules.ManualTitle("2.4.7-5B"), Is.EqualTo("Seamless Coop v2.4.7-5B"), "every page's title: the mod and the UCU release");
        Assert.That(pages[0].text, Does.Contain("MANUAL is a tab of SEAMLESS COOP"), "page 1 says where the MANUAL is");
        string all = string.Join("\n", pages.Select(p => p.text));
        foreach (string must in new[] { "Invite to Game", "STEAM INVITE", "DIRECT ADDRESS", "PARTY", "M1", "READY", "DEPLOY", "nothing co-op goes into them", "WIN MISSION", "SEAMLESS COOP", "RESTOCK ALL AMMO", "KILL ON HIT" })
            Assert.That(all, Does.Contain(must), must);
        Assert.That(all, Does.Not.Contain("'Mech"));
    }

    [Test]
    public void EachSectionStaysShort()
    {
        foreach (var p in CoopRules.InfoPages("1"))
            Assert.That(p.text.Length, Is.LessThan(800), p.title);
    }

    [Test]
    public void ThePagesNameNoKeysButEnterAndEsc()
    {
        foreach (var p in CoopRules.InfoPages("1"))
            Assert.That(p.text, Does.Not.Match(@"\b(F\d+|Page ?Up|Page ?Down|Ctrl|Shift)\b"), p.title);
    }
}
