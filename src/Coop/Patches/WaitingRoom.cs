using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using BattleTech.Save.Core;
using HarmonyLib;
using Steamworks;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The waiting room (owner, 2026-12-12: "setup a party under the PLAYERS menu on the main screen by inviting people via
    /// steam or direct address"; the owner chose a waiting room). UCU hosts only with a save loaded
    /// (CampaignSessionHost.Open needs a SimGameState), so at the main menu the mod opens the Steam lobby early
    /// (Invite.MainMenuLobby) and a friend who accepts stays a member of it while their game waits (StayInHostLobbyPatch).
    /// The host's PLAYERS lists those members as waiting; they join by themselves when the host loads a save (AutoHost,
    /// GuestWait's retries). Also, on the host in battle, who is rejoining: UCU lets them in only at a turn boundary,
    /// so every player is told and the lance braces (MOD7-T75).
    /// </summary>
    internal static class WaitingRoom
    {
        static readonly FieldInfo HostLobby = AccessTools.Field(typeof(SteamLobby), "_hostLobby");
        static readonly FieldInfo RejoinQueue = AccessTools.Field(typeof(CampaignSessionHost), "rejoinQueue");
        static readonly FieldInfo RejoinWaiting = AccessTools.Field(typeof(CampaignSessionHost), "rejoinWaiting");

        /// <summary>Friends waiting in the host's Steam lobby (names), refreshed once a second.</summary>
        internal static List<string> Waiting = new List<string>();

        /// <summary>Players UCU is letting back into the battle (names).</summary>
        internal static List<string> Rejoining = new List<string>();

        static float _at;
        static bool _lobbyBroken, _rejoinBroken;
        static readonly Dictionary<string, float> RejoinSince = new Dictionary<string, float>();
        static readonly Dictionary<string, float> RejoinTold = new Dictionary<string, float>(); // id -> when last told
        static readonly System.Collections.Concurrent.ConcurrentQueue<string> JoiningInbox = new System.Collections.Concurrent.ConcurrentQueue<string>();

        /// <summary>Every frame on the main thread (Invite.Tick).</summary>
        internal static void Tick(GameInstance game)
        {
            if (Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 1f;
            if (!_lobbyBroken)
            {
                try { Waiting = ReadLobby(); }
                catch (Exception e) { _lobbyBroken = true; Waiting = new List<string>(); Log.Error("waiting room: could not read the Steam lobby; PLAYERS shows only who is connected", e); }
            }
            if (!_rejoinBroken)
            {
                try { Rejoining = ReadRejoins(game); }
                catch (Exception e) { _rejoinBroken = true; Rejoining = new List<string>(); Log.Error("could not read UCU's rejoin queue", e); }
            }
        }

        static List<string> ReadLobby()
        {
            if (CampaignPermissions.IsClient || !SteamLobby.Enabled || HostLobby == null) return new List<string>();
            var lobby = (CSteamID)HostLobby.GetValue(null);
            if (lobby == CSteamID.Nil) return new List<string>();
            var connected = new HashSet<ulong>();
            if (CampaignSessionHost.Active != null)
                foreach (CoopRules.SessionPlayer p in CoopMenu.Players())
                    if (ulong.TryParse(SteamIds.Of(p.Id), out ulong id)) connected.Add(id);
            var members = new List<KeyValuePair<ulong, string>>();
            ulong self;
            lock (SteamAsyncFile.DispatchLock)
            {
                self = SteamUser.GetSteamID().m_SteamID;
                int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
                for (int i = 0; i < n; i++)
                {
                    CSteamID m = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                    members.Add(new KeyValuePair<ulong, string>(m.m_SteamID, SteamFriends.GetFriendPersonaName(m)));
                }
            }
            List<string> names = CoopRules.WaitingNames(members, self, connected);
            if (string.Join(",", names.ToArray()) != string.Join(",", Waiting.ToArray()))
                Log.Info(names.Count == 0 ? "waiting room: nobody waiting" : "waiting room: " + string.Join(", ", names.ToArray()) + " waiting for a save to load");
            return names;
        }

        static List<string> ReadRejoins(GameInstance game)
        {
            var names = new List<string>();
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host == null || game?.Combat == null) { RejoinSince.Clear(); RejoinTold.Clear(); return names; }
            var ids = new List<string>();
            var queued = new List<string>(); // waiting for the turn boundary; the rest have the battle and are loading
            foreach (FieldInfo f in new[] { RejoinQueue, RejoinWaiting })
                if (f?.GetValue(host) is IList list)
                    foreach (object entry in list)
                        // A resync (UCU's TryBeginResync after a stats mismatch) queues a player already in the battle:
                        // nobody is joining, so no line and no bracing (that cost everyone their turn).
                        if (!(AccessTools.Field(entry.GetType(), "Resync")?.GetValue(entry) is bool resync && resync)
                            && AccessTools.Field(entry.GetType(), "Player")?.GetValue(entry) is string id && !ids.Contains(id))
                        {
                            ids.Add(id);
                            if (f == RejoinQueue) queued.Add(id);
                        }
            foreach (string id in new List<string>(RejoinSince.Keys))
                if (!ids.Contains(id)) { RejoinSince.Remove(id); RejoinTold.Remove(id); }
            foreach (string id in ids)
            {
                string name = CoopMenu.NameOf(id);
                names.Add(name);
                if (!RejoinSince.ContainsKey(id)) RejoinSince[id] = Time.unscaledTime;
                // UCU sends a joiner the battle only when the turn passes to another team (NOTES: MOD7-T58, MOD7-T72): every
                // player is told, every 15 s while they wait (MOD7-T70), and the lance braces (MOD7-T75).
                bool due = !RejoinTold.TryGetValue(id, out float told) || Time.unscaledTime - told > 15f;
                if (queued.Contains(id) && Time.unscaledTime - RejoinSince[id] > 3f && due)
                {
                    RejoinTold[id] = Time.unscaledTime;
                    Log.Info("rejoin waits on a turn boundary: " + name);
                    ShowJoining(game.Combat, name);
                    string payload = CoopRules.EncodeJoining(name);
                    foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, payload);
                }
            }
            if (queued.Count > 0) BraceForJoiner(game.Combat, queued.Max(id => Time.unscaledTime - RejoinSince[id]));
            if (ids.Count > 0) LogRejoinGates(host, game.Combat);
            if (queued.Count == 0 && _bannerHost) _banner = null; // nobody waits on a turn any more: the line goes
            return names;
        }

        /// <summary>Guest (any thread): the host says a player is waiting for the lance's turn to end.</summary>
        internal static bool ReceiveJoining(string payload)
        {
            string name = CoopRules.DecodeJoining(payload);
            if (name == null) return false;
            JoiningInbox.Enqueue(name);
            return true;
        }

        /// <summary>Every frame: shows the host's joining notices (guest).</summary>
        internal static void TickJoining(GameInstance game)
        {
            while (JoiningInbox.TryDequeue(out string name))
                if (game?.Combat != null) ShowJoining(game.Combat, name);
        }

        static string _banner;
        static float _bannerUntil;
        static bool _bannerHost;

        /// <summary>
        /// The joining notice as a steady line at the top of the battle screen, for every player while the join waits (the
        /// floating text over a Mech lasts seconds, and at a round's start nobody is acting, so it was easy to miss). The
        /// host clears it once nobody waits on a turn; on a guest it lapses 20 s after the host's last notice.
        /// </summary>
        internal static string ShownBanner(GameInstance game) =>
            game?.Combat != null && _banner != null && Time.unscaledTime <= _bannerUntil ? _banner : null;

        /// <summary>The notice over the Mech acting now (the one whose turn the joiner waits for), else over this player's
        /// first Mech, and on the steady line at the top (ShownBanner).</summary>
        static void ShowJoining(CombatGameState combat, string name)
        {
            _banner = CoopRules.RejoiningText(name);
            _bannerUntil = Time.unscaledTime + 20f;
            _bannerHost = CampaignSessionHost.Active != null;
            try
            {
                AbstractActor acting = combat.AllActors?.FirstOrDefault(a => a != null && !a.IsDead && a.HasBegunActivation && !a.HasActivatedThisRound)
                                       ?? combat.LocalPlayerTeam?.units?.FirstOrDefault(u => u != null && !u.IsDead);
                if (acting != null) MechOwnership.Tell(combat, acting, CoopRules.RejoiningText(name));
            }
            catch (Exception e) { Log.Error("could not show the joining notice", e); }
        }

        static bool _braceBroken;

        /// <summary>Host, once a second while a friend waits: the next Mech of the players' turn braces, the game's own DONE
        /// for one Mech (as the HUD's BRACE), the one already acting first; so the turn passes and UCU lets the friend in
        /// (MOD7-T75).</summary>
        static void BraceForJoiner(CombatGameState combat, float waited)
        {
            if (_braceBroken) return;
            try
            {
                TurnDirector td = combat.TurnDirector;
                Team team = combat.LocalPlayerTeam;
                if (td == null || team == null || td.IsMissionOver) return;
                bool order = combat.StackManager != null && combat.StackManager.IsAnyOrderActive;
                bool ours = ReferenceEquals(td.ActiveTurnActor, team);
                AbstractActor next = !ours ? null
                    : team.units.FirstOrDefault(u => u != null && !u.IsDead && u.HasBegunActivation && !u.HasActivatedThisRound)
                      ?? (team.GetUnusedUnitsForCurrentPhase() ?? new List<AbstractActor>()).FirstOrDefault(u => u != null && !u.IsDead);
                if (!CoopRules.BraceForJoiner(waited, ours, next != null, order)) return;
                Log.Info("a friend is joining: " + next.DisplayName + " braces (round " + td.CurrentRound + ")");
                combat.MessageCenter.PublishMessage(new ReserveActorInvocation(next, ReserveActorAction.DONE, td.CurrentRound));
            }
            catch (Exception e) { _braceBroken = true; Log.Error("could not brace the lance for a joiner; they come in when the turn ends", e); }
        }

        static float _gatesLogged = -10f;

        /// <summary>
        /// While a player waits to come in, every 2 s: what UCU's PumpRejoins checks before it sends them the battle
        /// (MOD7-T58: a mid-battle join sat on "RECEIVING THE CAMPAIGN..." with no sign of which check held it), and who owns
        /// each lance slot. Read only.
        /// </summary>
        static void LogRejoinGates(CampaignSessionHost host, CombatGameState combat)
        {
            if (Time.unscaledTime - _gatesLogged < 2f) return;
            _gatesLogged = Time.unscaledTime;
            try
            {
                TurnDirector td = combat.TurnDirector;
                bool transition = combat.BattleTechGame?.Simulation?.IsTransitionAnimating() ?? false;
                bool order = combat.StackManager != null && combat.StackManager.IsAnyOrderActive;
                object clean = AccessTools.Method(typeof(CampaignSessionHost), "RejoinStackClean")?.Invoke(host, new object[] { combat });
                CoopUnitMap map = combat.NetworkGameInstance?.CoopUnitMap;
                string owners = map == null ? "none" : string.Join(",", map.SlotOwners.Select((o, i) => "M" + (i + 1) + "=" + (o ?? "-")).ToArray());
                Log.Info("rejoin gates: transition=" + transition + " orderActive=" + order + " deferred=" + td?.HasDeferredActivation +
                    " pendingActivate=" + td?.HasPendingTurnActorActivateMessage + " actor=" + td?.ActiveTurnActorIndex + " round=" + td?.CurrentRound +
                    " phase=" + td?.CurrentPhase + " stackClean=" + (clean ?? "?") + " holdForRejoin=" + CampaignSessionHost.RejoinHold + " owners " + owners);
            }
            catch (Exception e) { Log.Error("could not read the rejoin gates", e); _gatesLogged = float.MaxValue; }
        }

        /// <summary>
        /// Host: invite a Steam friend by their name into this game's Steam lobby, as Steam's Invite to Game does (they get
        /// the invite in Steam and join as the next player). For a scripted test, where the Steam overlay can't be
        /// clicked (the AutoPlay bridge's InviteFriend, MOD7-T61). Returns what happened.
        /// </summary>
        internal static string InviteByName(string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return "no name";
                if (CampaignPermissions.IsClient || !SteamLobby.Enabled || HostLobby == null) return "not hosting a Steam lobby";
                var lobby = (CSteamID)HostLobby.GetValue(null);
                if (lobby == CSteamID.Nil) return "the Steam lobby isn't open yet";
                lock (SteamAsyncFile.DispatchLock)
                {
                    int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
                    for (int i = 0; i < n; i++)
                    {
                        CSteamID f = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                        if (!string.Equals(SteamFriends.GetFriendPersonaName(f), name, StringComparison.OrdinalIgnoreCase)) continue;
                        bool sent = SteamMatchmaking.InviteUserToLobby(lobby, f);
                        Log.Info("invite by name: " + name + (sent ? " invited" : " could not be invited"));
                        return sent ? "invited " + name : "Steam refused the invite";
                    }
                }
                return "no Steam friend named " + name;
            }
            catch (Exception e) { Log.Error("invite by name failed", e); return "failed: " + e.Message; }
        }

        /// <summary>This game's Steam id, for YOUR ADDRESS (UCU's DIRECT ADDRESS takes a SteamID).</summary>
        internal static string MySteamId()
        {
            try { lock (SteamAsyncFile.DispatchLock) return SteamManager.Initialized ? SteamUser.GetSteamID().m_SteamID.ToString() : null; }
            catch (Exception e) { Log.Error("could not read this game's Steam id", e); return null; }
        }

        /// <summary>A Steam friend's name, or their id.</summary>
        internal static string NameOfSteamId(ulong id)
        {
            try { lock (SteamAsyncFile.DispatchLock) return SteamFriends.GetFriendPersonaName(new CSteamID(id)); }
            catch { return id.ToString(); }
        }
    }

    /// <summary>
    /// Guest: UCU enters the host's Steam lobby only to read the host's id, then leaves it (SteamLobby.HandleLobbyEntered).
    /// While the guest waits for the host to load a save, enter it again and stay, so the host's PLAYERS lists them as
    /// waiting (WaitingRoom). GuestWait leaves it once connected or on STOP WAITING. UCU's own CallResult isn't used, so
    /// UCU never sees this second entry.
    /// </summary>
    [HarmonyPatch(typeof(SteamLobby), "HandleLobbyEntered")]
    internal static class StayInHostLobbyPatch
    {
        static readonly FieldInfo PendingHost = AccessTools.Field(typeof(SteamLobby), "_pendingHost");

        static void Postfix(LobbyEnter_t entered, bool ioFailure)
        {
            try
            {
                if (ioFailure || entered.m_EChatRoomEnterResponse != 1) return;
                if (!(PendingHost?.GetValue(null) is ulong host) || host == 0) return; // not a usable host lobby
                GuestWait.StayIn(new CSteamID(entered.m_ulSteamIDLobby));
            }
            catch (Exception e) { Log.Error("waiting room: could not stay in the host's lobby (the host won't see you waiting)", e); }
        }
    }

    /// <summary>
    /// Guest: the host answered but refused the join (UCU's popup: WRONG PASSWORD, CAMPAIGN FULL, a ban, REQUEST DENIED,
    /// WRONG GAME VERSION OR CONTENT). Trying again won't change that, so the wait ends and the host's Steam lobby is left;
    /// before, the guest stayed listed as waiting in the host's PARTY for good (CoopRules.RefusalEndsWait).
    /// </summary>
    [HarmonyPatch(typeof(BattleTech.Network.Client.CampaignSessionClient), nameof(BattleTech.Network.Client.CampaignSessionClient.JoinFailed))]
    internal static class RefusedJoinEndsWaitPatch
    {
        static void Postfix(string message)
        {
            try
            {
                if (!GuestWait.Waiting) return;
                string english;
                try { english = BattleTech.Network.CampaignWireText.English(message ?? ""); } catch (Exception) { english = message ?? ""; }
                if (!CoopRules.RefusalEndsWait(english)) return;
                Log.Info("the host refused the join (" + english + "): stopped waiting");
                GuestWait.Joined();
            }
            catch (Exception e) { Log.Error("could not stop waiting after the host refused the join", e); }
        }
    }

    /// <summary>
    /// Guest: DIRECT ADDRESS waits too. UCU's StartProbe (the address popup) probes a SteamID or an address once and
    /// gives up after 5 s; the mod remembers what was typed, so GuestWait keeps trying until the host loads a save.
    /// </summary>
    [HarmonyPatch]
    internal static class DirectAddressWaitPatch
    {
        static readonly FieldInfo Target = AccessTools.Field(GuestWaitStartPatch.Browser, "_probeSteamTarget");
        static readonly FieldInfo Port = AccessTools.Field(GuestWaitStartPatch.Browser, "_probePort");
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), "StartProbe"); // by name, so PatchTargetTests can check it

        static void Postfix(object __instance, string typed)
        {
            try
            {
                string target = Target.GetValue(__instance) as string;
                if (target != null && target.StartsWith("steam:", StringComparison.Ordinal) && ulong.TryParse(target.Substring("steam:".Length), out ulong id))
                {
                    // Steam won't connect a game to its own account (UCU logs "probe not sent"): say so, don't wait.
                    if (CoopRules.IsOwnSteamId(id, WaitingRoom.MySteamId()))
                    {
                        Log.Info("direct address: " + id + " is this player's own Steam id; not waiting");
                        CoopMenu.Show(CoopRules.OwnSteamIdTitle, CoopRules.OwnSteamIdText, ("OK", null));
                    }
                    else GuestWait.Started(id);
                }
                else if (Port.GetValue(__instance) is int port && port != 0)
                    GuestWait.StartedAddress(typed);
            }
            catch (Exception e) { Log.Error("direct address: could not remember the host to wait for", e); }
        }
    }
}
