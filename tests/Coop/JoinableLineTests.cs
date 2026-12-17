using System;
using System.Collections.Generic;
using System.Linq;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using NUnit.Framework;
using Row = Mods.BattletechUCU.Coop.CoopRules.RosterRow;

public class JoinableLineTests
{
    [Test] public void TheAloneHostIsToldTheBattleIsJoinable() => Assert.That(CoopRules.JoinableLine(), Does.Contain("Invite to Game").And.Contain("3-4"));

    /// <summary>The shipped settings (SplitByPlayers, new players spectate): the plan is all P1 while the host is alone, yet
    /// the first friend is dealt Mechs 3-4 on joining; the line says so instead of "they watch".</summary>
    [Test] public void WithSplitByPlayersTheLineNamesTheFirstJoinersMechs()
    {
        LanceSplit.UseDefaults(true);
        try { Assert.That(CoopRules.JoinableLine(dealtByCount: true), Does.Contain("Mechs 3-4").And.Not.Contain("watch")); }
        finally { LanceSplit.UseDefaults(false); }
    }
}
