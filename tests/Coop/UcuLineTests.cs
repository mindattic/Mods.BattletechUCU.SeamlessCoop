using Mods.BattletechUCU.Coop;
using NUnit.Framework;

/// <summary>One DLL for UCU 2.x (Mono) and 3.x (CoreCLR): which line is running, and which patches it takes (MOD7-T96, MOD7-T99).</summary>
public class UcuLineTests
{
    [Test]
    public void TheStartUpLineNamesTheLineAndTheRelease()
    {
        Assert.That(CoopRules.UcuLineText(true, "2.4.10-5B"), Is.EqualTo("UcuLine: 2.x (2.4.10-5B, Mono)"));
        Assert.That(CoopRules.UcuLineText(false, "3.0.5-1B"), Is.EqualTo("UcuLine: 3.x (3.0.5-1B, CoreCLR)"));
        Assert.That(CoopRules.UcuLineText(false, ""), Does.Contain("release unknown"));
    }

    [Test]
    public void TheReleaseIsTheBuildLabelsFirstLine()
    {
        Assert.That(CoopRules.ReleaseFromLabel("3.0.5-1B\r\n"), Is.EqualTo("3.0.5-1B"));
        Assert.That(CoopRules.ReleaseFromLabel(" 2.4.10-5B "), Is.EqualTo("2.4.10-5B"));
        Assert.That(CoopRules.ReleaseFromLabel(null), Is.EqualTo(""));
    }

    [Test]
    public void APatchMarkedForOneLineIsLeftOutOnTheOther()
    {
        Assert.That(CoopRules.PatchFitsLine(0, true) && CoopRules.PatchFitsLine(0, false), Is.True, "unmarked: both lines");
        Assert.That(CoopRules.PatchFitsLine(2, true), Is.True);
        Assert.That(CoopRules.PatchFitsLine(2, false), Is.False);
        Assert.That(CoopRules.PatchFitsLine(3, false), Is.True);
        Assert.That(CoopRules.PatchFitsLine(3, true), Is.False);
    }
}
