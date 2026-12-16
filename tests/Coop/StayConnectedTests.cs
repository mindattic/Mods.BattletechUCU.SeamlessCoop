using Mods.BattletechUCU.Coop;
using NUnit.Framework;

/// <summary>Staying in the party: a dropped guest rejoins by itself, and anyone may save.</summary>
public class StayConnectedTests
{
    [TestCase("steam:76561198000000001", 76561198000000001UL)] // a Steam host: a drop rejoins them
    [TestCase("STEAM:42", 42UL)]
    [TestCase("192.168.1.20:16052", 0UL)]                      // a LAN or DIRECT ADDRESS host: no Steam host to rejoin
    [TestCase("steam:", 0UL)]
    [TestCase(null, 0UL)]
    public void JoiningRemembersOnlyASteamHost(string address, ulong expected) =>
        Assert.That(CoopRules.SteamHostOf(address), Is.EqualTo(expected));

    [TestCase(true, false, true)]   // a conversation is playing: the joiner watches it (UCU)
    [TestCase(true, true, false)]   // it ended before they joined: not replayed (MOD7-T92)
    [TestCase(false, false, false)] // none yet
    public void AJoinerSeesOnlyAConversationStillPlaying(bool has, bool ended, bool expected) =>
        Assert.That(CoopRules.SendStoryToJoiner(has, ended), Is.EqualTo(expected));

    [TestCase(true, true, "", true)]           // the host's crew chat, replayed: the guest keeps their view (MOD7-T89)
    [TestCase(true, true, null, true)]
    [TestCase(true, true, "ARRIVED", false)]   // a story conversation with its title card: the game's own rooms and cameras
    [TestCase(false, false, "", false)]        // the host's own one-on-one chat
    [TestCase(false, true, "", false)]
    public void AGuestKeepsTheirViewDuringAReplayedCrewChat(bool replay, bool group, string header, bool expected) =>
        Assert.That(CoopRules.KeepViewDuringReplay(replay, group, header), Is.EqualTo(expected));

    [TestCase(true, true)]   // on the ship: a MechWarrior stays out while their page is open
    [TestCase(false, false)] // in battle (or anywhere off the ship): every MechWarrior is checked in (MOD7-T93)
    public void MechWarriorsAreCheckedInWhenABattleStarts(bool onShip, bool expected) =>
        Assert.That(CoopRules.MechWarriorsStayCheckedOut(onShip), Is.EqualTo(expected));

    [TestCase("CONNECTION LOST", 7UL, true, false, true)]       // the link failed or the host's game closed
    [TestCase("REJOIN FAILED", 7UL, true, false, true)]
    [TestCase("REMOVED FROM CAMPAIGN", 7UL, true, false, false)] // kicked or banned
    [TestCase("CAMPAIGN CLOSED", 7UL, true, false, true)]       // the host ended the session: back when they host again (MOD7-T91)
    [TestCase("COULDN'T LOAD THE CAMPAIGN", 7UL, true, false, false)]
    [TestCase("CONNECTION LOST", 0UL, true, false, false)]      // joined by address, not Steam: no host to rejoin
    [TestCase("CONNECTION LOST", 7UL, false, false, false)]     // AutoRejoin off
    [TestCase("CONNECTION LOST", 7UL, true, true, false)]       // the player chose to leave
    public void DroppedGuestRejoins(string title, ulong host, bool enabled, bool leaving, bool expected) =>
        Assert.That(CoopRules.ShouldAutoRejoin(title, host, enabled, leaving), Is.EqualTo(expected));

    [TestCase(true, true, true, false, true)]   // guest, joining, dropped or hosting in co-op: a campaign is loaded
    [TestCase(true, true, false, false, false)] // multiplayer skirmish: no campaign, no save (as in UCU)
    [TestCase(true, false, true, false, false)] // single player: UCU refused for the game's own reasons
    [TestCase(true, true, true, true, false)]   // already saving
    [TestCase(false, true, true, false, false)] // GuestCanSave off
    public void SavingWorksInCoop(bool enabled, bool multiplayer, bool campaign, bool saving, bool expected) =>
        Assert.That(CoopRules.MaySaveLocally(enabled, multiplayer, campaign, saving), Is.EqualTo(expected));

    [Test]
    public void RejoiningSaysForHowLongAndHowToStop()
    {
        string text = CoopRules.RejoiningText(300);
        Assert.That(text, Does.Contain("5 minutes"));
        Assert.That(text, Does.Contain("leave it to stop"));
    }

    [TestCase(true, false, true, 1, CoopRules.ShipReturn.Send)]  // the host is on the ship with a friend: send them home
    [TestCase(true, false, false, 1, CoopRules.ShipReturn.Wait)] // still loading the ship
    [TestCase(true, true, false, 1, CoopRules.ShipReturn.Drop)]  // another battle loaded: UCU's rejoin brings them
    [TestCase(true, false, true, 0, CoopRules.ShipReturn.Drop)]  // nobody to send
    [TestCase(false, false, true, 1, CoopRules.ShipReturn.Drop)] // the session closed (main menu)
    public void FriendsFollowTheHostOutOfABattleLeftByLoad(bool hosting, bool inBattle, bool shipReady, int friends, CoopRules.ShipReturn expected) =>
        Assert.That(CoopRules.GuestsHomeAfterUnresolvedBattle(hosting, inBattle, shipReady, friends), Is.EqualTo(expected));
}
