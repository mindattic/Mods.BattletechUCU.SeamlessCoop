using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Save;
using BattleTech.UI;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The party's helpers (MOD7-T17, owner 2026-12-12: the COOP window is gone; UCU's MULTIPLAYER panel invites, kicks,
    /// bans and grants permissions; PLAYERS shows the party): who is here, their names and seat colours, a game
    /// popup, Steam's invite list and a kick.
    /// </summary>
    internal static class CoopMenu
    {
        static readonly MethodInfo HostNameOf = AccessTools.Method(typeof(CampaignSessionHost), "CMP11NameOf");
        static readonly MethodInfo AddButtonMethod = AccessTools.Method(typeof(GenericPopupBuilder), "AddButton");
        // Colours chosen in the menu, by player id. The host's are sent to the guest (CoopSync); replaced whole, never edited
        // in place, because the guest's copy arrives on the network thread.
        static volatile Dictionary<string, int> Colours = new Dictionary<string, int>(StringComparer.Ordinal);

        internal static IDictionary<string, int> ChosenColours => Colours;

        /// <summary>Guest: the host's player id, from the host's hello.</summary>
        internal static volatile string KnownHostId;
        /// <summary>Guest: the host's name, from the host (CoopRules.EncodeHost); UCU's roster has everyone but the host.</summary>
        internal static volatile string KnownHostName;

        internal static void ReplaceColours(Dictionary<string, int> colours) => Colours = new Dictionary<string, int>(colours, StringComparer.Ordinal);

        /// <summary>This game became host or guest (Seats.ForgetOnNewRole): the other host's colours go, and a host reads its
        /// own saved picks again, so it never hands out, or saves over its own, the colours of the host it last joined.</summary>
        internal static void ForgetColours()
        {
            Colours = new Dictionary<string, int>(StringComparer.Ordinal);
            _coloursLoaded = false;
        }

        internal static string LocalId => UnityGameInstance.BattleTechGame?.ProfileManager?.ActiveSession?.ID ?? "LOCAL";

        static List<CoopRules.SessionPlayer> _players;
        static readonly System.Diagnostics.Stopwatch _playersAge = new System.Diagnostics.Stopwatch();

        /// <summary>
        /// Everyone connected, host first (CoopRules.SessionPlayers over UCU's roster). Alone: just you (plus the simulated
        /// Player 2 when impersonating). Kept for a second: portrait borders ask every frame.
        /// </summary>
        internal static List<CoopRules.SessionPlayer> Players()
        {
            // A local: PlayersChanged may null the field from the network thread (CoopSync.Receive) between the two reads.
            List<CoopRules.SessionPlayer> players = _players;
            if (players == null || !_playersAge.IsRunning || _playersAge.ElapsedMilliseconds > 1000)
            {
                _players = players = BuildPlayers();
                _playersAge.Restart();
            }
            return players;
        }

        /// <summary>Someone joined or left, or Impersonate Player changed: list again now.</summary>
        internal static void PlayersChanged() => _players = null;

        static List<CoopRules.SessionPlayer> BuildPlayers()
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (CampaignPermissions.IsClient && host == null)
            {
                // Guest: UCU's roster has everyone but the host; the host's id is the owner in the battle map that isn't in the roster.
                var roster = CampaignSessionClient.Roster.Where(r => r != null).Select(r => new CoopRules.RosterRow(r.playerId, r.handle, r.connected)).ToList();
                string hostId = KnownHostId; // from the host's hello (CoopSync)
                var map = UnityGameInstance.BattleTechGame?.NetworkGameInstance?.CoopUnitMap;
                if (hostId == null && map != null) hostId = map.SlotOwners.FirstOrDefault(o => !string.IsNullOrEmpty(o) && roster.All(r => r.Id != o));
                // The host's own name first (CoopRules.EncodeHost): UCU's roster has everyone but the host (played 2026-12-12: "Host").
                return CoopRules.InSeatOrder(CoopRules.SessionPlayers(hostId, KnownHostName ?? CampaignSessionClient.NameOfPlayer(hostId ?? ""), roster), Seats.Book.SeatOf);
            }
            var rows = host == null ? new List<CoopRules.RosterRow>()
                : host.GetRoster().Where(r => r != null).Select(r => new CoopRules.RosterRow(r.playerId, r.handle, r.connected)).ToList();
            return CoopRules.InSeatOrder(CoopRules.SessionPlayers(LocalId, NameOf(LocalId), rows, null), Seats.NumberOf);
        }

        internal static string NameOf(string id)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (host != null && HostNameOf != null) return HostNameOf.Invoke(host, new object[] { id }) as string ?? id;
                if (CampaignPermissions.IsClient) return (id == KnownHostId ? KnownHostName : null) ?? CampaignSessionClient.NameOfPlayer(id) ?? id;
                return UnityGameInstance.BattleTechGame?.ProfileManager?.ActiveSession?.Callsign ?? "Player 1";
            }
            catch { return id; }
        }

        /// <summary>A player's colour: their seat's (picked, else P1 blue, P2 orange, P3 purple, P4 green), else their place in the list.</summary>
        internal static int ColourOf(string id, int fallback)
        {
            if (id == null) return SeatColour(fallback + 1);
            int seat = Seats.NumberOf(id);
            if (seat > 0) return SeatColour(seat);
            int index = Players().FindIndex(p => p.Id == id);
            return CoopRules.DefaultColour(index >= 0 ? index : fallback);
        }

        // .v2: the palette was reordered (owner, 2026-12-12, MOD7-T60: P1 the LOG's sky blue, P2 its orange, P3 purple,
        // P4 green); a pick saved under the old order named another colour (P2 came out cyan), so it is forgotten.
        const string ColourPrefs = "Mods.BattletechUCU.Coop.SeatColours.v2";
        static bool _coloursLoaded;

        /// <summary>A seat's colour (1-4). The host's picks are kept in Unity PlayerPrefs, never in a save.</summary>
        internal static int SeatColour(int seat)
        {
            LoadColours();
            return seat >= 1 && seat <= LanceSplit.MaxPlayers ? CoopRules.SeatColour(Colours, seat) : CoopRules.DefaultColour(seat - 1);
        }

        static void LoadColours()
        {
            if (_coloursLoaded || CampaignPermissions.IsClient) return;
            _coloursLoaded = true;
            try
            {
                string saved = UnityEngine.PlayerPrefs.GetString(ColourPrefs, "");
                var picked = CoopRules.DecodeColours(CoopRules.SyncPrefix + "colours|v1|" + saved);
                if (picked != null && picked.Count > 0) Colours = picked;
            }
            catch (Exception e) { Log.Error("could not read the seat colours; the defaults stay", e); }
        }

        /// <summary>Host: sets a seat's colour if no other seat has it; saves it, tells the guests, redraws. False if taken.</summary>
        internal static bool SetSeatColour(int seat, int colour, string who)
        {
            LoadColours();
            if (seat < 1 || seat > LanceSplit.MaxPlayers || colour < 0 || colour >= CoopRules.ColourHex.Length) return false;
            if (CoopRules.OtherSeatColours(Colours, seat).Contains(colour)) return false;
            var picked = new Dictionary<string, int>(Colours, StringComparer.Ordinal) { [CoopRules.SeatColourKey(seat)] = colour };
            Colours = picked;
            try
            {
                string all = CoopRules.EncodeColours(picked);
                UnityEngine.PlayerPrefs.SetString(ColourPrefs, all.Substring(all.IndexOf("v1|", StringComparison.Ordinal) + 3));
                UnityEngine.PlayerPrefs.Save();
            }
            catch (Exception e) { Log.Error("could not keep the seat colours", e); }
            Log.Info("P" + seat + " colour: " + CoopRules.ColourNames[colour] + " (" + who + ")");
            CoopSync.SendColours();
            PlayersChanged();
            return true;
        }

        static GenericPopupBuilder Button(GenericPopupBuilder popup, string text, Action onPress, bool close = true)
        {
            AddButtonMethod.Invoke(popup, new object[] { text, onPress, close, null }); // last parameter is an InControl type
            return popup;
        }

        internal static void Show(string title, string body, params (string text, Action onPress)[] buttons)
        {
            try
            {
                GenericPopupBuilder popup = GenericPopupBuilder.Create(title, CoopRules.LeftAligned(body));
                foreach (var b in buttons) Button(popup, b.text, b.onPress);
                object shown = popup.AddFader().Render();
                InOrder(shown);
            }
            catch (Exception e)
            {
                Log.Error("Cooperative menu: could not show " + title, e);
            }
        }

        static readonly FieldInfo PopupButtons = AccessTools.Field(AccessTools.TypeByName("BattleTech.UI.GenericPopup"), "buttons");

        /// <summary>
        /// The game's popup fills its three ready-made buttons first, and they sit 1st, 3rd, 2nd in the row (more buttons
        /// go after them), so five buttons showed as 1, 3, 2, 4, 5. Put them back in the order they were added.
        /// </summary>
        static void InOrder(object popup)
        {
            try
            {
                if (popup == null || !(PopupButtons?.GetValue(popup) is System.Collections.IList list) || list.Count < 3) return;
                var transforms = list.Cast<object>().Select(b => Unity.Get(b, "transform")).ToList();
                object parent = Unity.Get(transforms[0], "parent");
                if (transforms.Any(t => !Equals(Unity.Get(t, "parent"), parent))) return; // not one row: leave it
                var slots = transforms.Select(t => (int)Unity.Call(t, "GetSiblingIndex")).OrderBy(i => i).ToList();
                for (int i = 0; i < transforms.Count; i++) Unity.Call(transforms[i], "SetSiblingIndex", slots[i]);
            }
            catch (Exception e) { Log.Error("could not order the popup's buttons; they show in the game's order", e); }
        }

        /// <summary>
        /// Host: who controls lance slot M(slot+1) (owner, 2026-12-12: PLAYERS decides which player controls which
        /// Mech, whoever fields the Mechs). The guests are sent the plan; the lance screen and battle follow it.
        /// </summary>
        internal static void SetPlanned(int slot, SlotOwner who)
        {
            if (CampaignPermissions.IsClient && CampaignSessionHost.Active == null) return; // the host decides
            if (!LanceSplit.SetPlanned(slot, who)) return;
            Log.Info("lance plan: M" + (slot + 1) + " goes to P" + (int)who + " (" + CoopRules.PlanText() + ")");
            CoopSync.SendPlan();
            PlayersChanged();
        }

        /// <summary>Host: replace the whole plan (the deal by player count). Same follow-up as SetPlanned.</summary>
        internal static void SetPlan(SlotOwner[] plan, string why)
        {
            string before = CoopRules.PlanLetters(LanceSplit.Plan);
            LanceSplit.SetPlan(plan);
            if (CoopRules.PlanLetters(LanceSplit.Plan) == before) return;
            Log.Info("lance plan (" + why + "): " + CoopRules.PlanText());
            CoopSync.SendPlan();
            PlayersChanged();
        }


        internal static int LanceSize(CombatGameState combat) => Math.Min(combat?.LocalPlayerTeam?.units.Count ?? 0, 8);


        /// <summary>Steam's in-game overlay is up (SteamUtils.IsOverlayEnabled, by reflection: the build has no Steamworks
        /// reference). Unknown counts as on, so UCU's own invite list is tried.</summary>
        static bool SteamOverlayOn()
        {
            try
            {
                var utils = Type.GetType("Steamworks.SteamUtils, com.rlabrecque.steamworks.net");
                var on = utils?.GetMethod("IsOverlayEnabled", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                return on == null || (bool)on.Invoke(null, null);
            }
            catch { return true; }
        }

        internal static void InviteFriend()
        {
            try
            {
                GameInstance game = UnityGameInstance.BattleTechGame;
                bool atMenu = game?.Simulation == null && game?.Combat == null; // the waiting room: Steam's lobby, no session yet
                if (!atMenu && CampaignSessionHost.Active == null && !AutoHost.TryHost("invite button") && !SteamLobby.HostLobbyReady)
                {
                    Show("COOP", "Hosting couldn't start here. Try again on the Argo/Leopard once it has stopped moving.", ("OK", null));
                    return;
                }
                if (!SteamLobby.HostLobbyReady)
                {
                    Show("COOP", "Steam is still setting up the lobby. Try again in a moment, or in Steam right-click a friend > Invite to Game.", ("OK", null));
                    return;
                }
                if (!SteamOverlayOn())
                {
                    // Steam draws its invite list in the game's overlay, which exists only when the game was started
                    // through Steam (or the overlay is switched off). Open the friends list in Steam itself instead.
                    UnityEngine.Application.OpenURL("steam://open/friends");
                    Log.Info("invite: Steam overlay unavailable; opened the friends list in Steam");
                    Show("COOP", CoopRules.InviteWithoutOverlayText, ("OK", null));
                    return;
                }
                SteamLobby.OpenInviteDialog();
                Log.Info("invite: Steam invite list opened");
            }
            catch (Exception e)
            {
                Log.Error("invite failed", e);
            }
        }

        /// <summary>UCU 2.4.4-5B's Blocked Players window (public static MultiplayerSettingsModule.Open).</summary>
        internal static readonly MethodInfo BlockedPlayersOpen =
            AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.MultiplayerSettingsModule"), "Open", Type.EmptyTypes);

        /// <summary>
        /// Host, PLAYERS: kick a friend out of the party (they may come back on a new invite), or ban them (UCU's
        /// ban: they can't rejoin this campaign; unban in UCU's list). UCU's own CampaignJoinGate.Kick / Ban, which its
        /// MULTIPLAYER panel calls and this mod hides. A kicked or banned friend doesn't rejoin by themselves (AutoRejoin
        /// skips a kick); their seat waits, AWAY, like anyone who left.
        /// </summary>
        internal static bool Kick(string id, bool ban)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (host == null || CampaignPermissions.IsClient || string.IsNullOrEmpty(id) || id == LocalId) return false;
                var gate = Player2Seat.ServerRef(host)?.JoinGate;
                if (gate == null) { Log.Info("kick: no join gate; nothing done"); return false; }
                string name = NameOf(id);
                bool done = ban ? gate.Ban(id) : gate.Kick(id);
                Log.Info((ban ? "banned " : "kicked ") + name + " (" + id + "): " + (done ? "done" : "UCU refused (not connected, or the host)"));
                PlayersChanged();
                return done;
            }
            catch (Exception e)
            {
                Log.Error("could not " + (ban ? "ban" : "kick") + " a player", e);
                return false;
            }
        }

    }

    /// <summary>
    /// Hides UCU's MULTIPLAYER button in the options menu (Esc) in the campaign (HideMultiplayerButton): friends join from
    /// PLAYERS. Nothing is added (owner, 2026-12-12: no extra co-op buttons; the mod's settings are the cog, upper right).
    /// </summary>
    [HarmonyPatch(typeof(SimGameOptionsMenu), "RefreshCampaignButtons")]
    internal static class CoopMenuButtonPatch
    {
        static readonly FieldInfo MultiplayerField = AccessTools.Field(typeof(SimGameOptionsMenu), "multiplayer");

        /// <summary>UCU's MULTIPLAYER button was hidden at least once.</summary>
        internal static bool HidMultiplayer;
        static bool _failed;

        static void Postfix(SimGameOptionsMenu __instance, GameInstance game)
        {
            if (!CoopCore.Settings.HideMultiplayerButton || _failed || game?.Simulation == null || !CoopModes.On(game.Simulation.IsCareerMode())) return;
            try
            {
                // UCU shows its MULTIPLAYER again on every refresh (RefreshCampaignButtons), so hide it after each one:
                // friends join from PLAYERS. Nothing is added to the Esc menu (its Settings has SEAMLESS COOP).
                object mp = MultiplayerField?.GetValue(__instance);
                if (Unity.Alive(mp)) { Unity.Call(Unity.Get(mp, "gameObject"), "SetActive", false); HidMultiplayer = true; }
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("could not hide UCU's MULTIPLAYER button in the Esc menu", e);
            }
        }
    }

    /// <summary>
    /// Load a save and you're hosting (AutoHost): on the ship, once a campaign is loaded, the mod opens the co-op
    /// session exactly as the MULTIPLAYER panel's Open would (a friends-only Steam lobby, so "Invite to Game" in
    /// Steam works). Once per loaded campaign; closing the session yourself isn't undone. A battle save reopens it
    /// by itself (AnyBattleSavePatch).
    /// </summary>
    internal static class AutoHost
    {
        static SimGameState _triedFor;

        /// <param name="noWait">A contract is starting (HostBeforeContractPatch): host now or never. No callsign
        /// popup (the Steam name is used, as UCU suggests) and no waiting for the ship to stop moving.</param>
        internal static bool TryHost(string why, bool noWait = false)
        {
            GameInstance game = UnityGameInstance.BattleTechGame;
            SimGameState sim = game?.Simulation;
            if (sim == null || game.Combat != null || CampaignSessionHost.Active != null || CampaignPermissions.IsClient) return CampaignSessionHost.Active != null;
            if (!CoopModes.On(sim.IsCareerMode())) return false; // that mode's co-op is off (mod.json)
            // The host's campaign left on screen after a kick or drop is never hosted from here, by any path (MOD7-T83):
            // STEAM INVITE, a contract starting, a callsign chosen.
            if (ReferenceEquals(sim, _guestsCopy)) { Log.Info("not hosting (" + why + "): this campaign is the host's copy from the last session"); return false; }
            if (!noWait && (sim.TravelState == SimGameTravelStatus.TRANSITION_ANIMATING || sim.IsTransitionAnimating())) return false;
            if (!ProfileReady(why, noWait)) return false;
            try
            {
                // As CampaignMultiplayerPanel.OpenSession: a local-only (Steam/direct) server, up to MaxPlayers (4), join requests gated.
                object factory = GameServerConfigurationFactory.Create(sim.CompanyName, Guid.NewGuid().ToString(), ProfileManager.Instance.ActiveSession);
                factory = Unity.Call(factory, "SetLocalOnly", true);
                factory = Unity.Call(factory, "SetMaxPlayers", CoopRules.SessionSize(CoopCore.Settings.MaxPlayers));
                factory = Unity.Call(factory, "SetJoinGate", true);
                object config = Unity.Call(factory, "ToConfiguration");
                CampaignDirect("EnableCampaignDirect");
                Unity.CallStatic(typeof(CampaignSessionHost), "Open", config);
                Log.Info("hosting started (" + why + "): friends can be invited from Steam or join by Direct Address");
                return true;
            }
            catch (Exception e)
            {
                CampaignDirect("ReleaseCampaignDirect");
                Log.Error("could not start hosting (" + why + ")", e);
                return false;
            }
        }

        static readonly Type CampaignProfileType = AccessTools.TypeByName("BattleTech.UI.CampaignProfile");
        static bool _askedForCallsign;

        /// <summary>
        /// UCU's server needs a multiplayer profile (a callsign), which UCU only asks for when its MULTIPLAYER panel opens,
        /// and COOP replaces that panel: with no profile yet, hosting failed (found by the unattended self test,
        /// 2026-12-11). So ask the way UCU does (CampaignProfile.Ensure: its CHOOSE A CALLSIGN popup), once, and host as
        /// soon as it is chosen. The unattended self test takes UCU's default callsign instead of waiting for a click.
        /// </summary>
        static bool ProfileReady(string why, bool noWait = false)
        {
            if (CampaignProfileType == null) return true; // an older UCU: let it try
            if ((bool)AccessTools.Property(CampaignProfileType, "Ready").GetValue(null, null)) return true;
            if (noWait)
            {
                string callsign = AccessTools.Method(CampaignProfileType, "DefaultCallsign")?.Invoke(null, null) as string;
                ProfileManager.Instance.CreateLocalProfile(string.IsNullOrEmpty(callsign) ? "Commander" : callsign);
                Log.Info("no multiplayer profile: made one with UCU's default callsign (your Steam name) " + (noWait ? "so the starting battle is joinable" : "for the unattended self test"));
                return (bool)AccessTools.Property(CampaignProfileType, "Ready").GetValue(null, null);
            }
            // Asked already: wait while the popup is up. Cancel or ESC there never calls back, so once no popup is up the
            // next try (a save loaded, STEAM INVITE) asks again; before, hosting stayed off until the game restarted.
            if (_askedForCallsign && SeamlessCoopScreen.GamePopupUp()) return false;
            _askedForCallsign = true;
            Log.Info("no multiplayer profile yet: asking for a callsign (UCU's own popup), then hosting");
            Action after = () => { _askedForCallsign = false; TryHost(why + ", callsign chosen"); };
            AccessTools.Method(CampaignProfileType, "Ensure").Invoke(null, new object[] { after });
            return false;
        }

        // BattleTech.UI.GameBrowser is a Unity type: its static calls go by name.
        static void CampaignDirect(string method) => AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), method).Invoke(null, null);

        static SimGameState _sentFor;
        static SimGameState _guestsCopy; // the campaign this game was last sent as a guest

        internal static void Tick(SimGameState sim)
        {
            GameInstance game = UnityGameInstance.BattleTechGame;
            bool moving = sim.TravelState == SimGameTravelStatus.TRANSITION_ANIMATING || sim.IsTransitionAnimating();
            KeepTeamOnLoad(sim, moving);
            if (CampaignPermissions.IsClient) _guestsCopy = sim;
            if (!CoopModes.On(sim.IsCareerMode())) return;
            if (!CoopRules.ShouldAutoHost(CoopCore.Settings.AutoHost, ReferenceEquals(sim, _triedFor), sim.UXAttached, game?.Combat != null,
                    CampaignPermissions.IsClient, CampaignSessionHost.Active != null, moving, ReferenceEquals(sim, _guestsCopy))) return;
            _triedFor = sim;
            TryHost("campaign loaded");
        }

        /// <summary>
        /// The host loaded another save while the friend is connected: UCU keeps the session (loading never closes it)
        /// but only sends the guest the campaign when something on the ship changes. Send it as soon as the new
        /// campaign is up, so the friend follows the load at once.
        /// </summary>
        static void KeepTeamOnLoad(SimGameState sim, bool moving)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                bool connected = host != null && host.GetRoster().Any(r => r != null && r.connected);
                if (!CoopRules.ShouldResendCampaign(host != null, connected, _sentFor != null, ReferenceEquals(sim, _sentFor), sim.UXAttached, moving))
                {
                    if (host != null && sim.UXAttached && !moving) _sentFor = sim;
                    return;
                }
                _sentFor = sim;
                host.MarkDirty();
                Log.Info("another save was loaded with a friend connected: sending them the new campaign");
            }
            catch (Exception e)
            {
                _sentFor = sim;
                Log.Error("could not send the newly loaded campaign to the guest", e);
            }
        }
    }

    /// <summary>
    /// Friends you invite are let in without the MULTIPLAYER panel's approval (AutoAcceptJoins): any join request that
    /// isn't from a banned player is accepted. UCU still refuses joins mid-battle unless the player may rejoin or take
    /// the Player 2 seat (AnyBattleSavePatch).
    /// </summary>
    [HarmonyPatch(typeof(CampaignSessionHost), "OnRequestArrived")]
    internal static class AutoAcceptJoinPatch
    {
        static void Postfix(CampaignSessionHost __instance, CampaignJoinGate.PendingJoin pending)
        {
            if (pending == null) return;
            try
            {
                CampaignSidecar sidecar = Player2Seat.SidecarRef(__instance);
                if (!CoopRules.ShouldAutoAccept(CoopCore.Settings.AutoAcceptJoins, pending.PlayerID, sidecar != null && sidecar.Banned(pending.PlayerID))) return;
                IGameServer server = Player2Seat.ServerRef(__instance);
                if (server?.JoinGate == null) return;
                server.JoinGate.Accept(pending.PlayerID);
                Log.Info("join accepted: " + pending.PlayerHandle + " (" + pending.PlayerID + ")");
            }
            catch (Exception e)
            {
                Log.Error("could not accept a join request", e);
            }
        }
    }
}
