using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Server;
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
    /// so the host is told to finish the current Mech's turn.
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
        static readonly HashSet<string> RejoinTold = new HashSet<string>();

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
            foreach (FieldInfo f in new[] { RejoinQueue, RejoinWaiting })
                if (f?.GetValue(host) is IList list)
                    foreach (object entry in list)
                        if (AccessTools.Field(entry.GetType(), "Player")?.GetValue(entry) is string id && !ids.Contains(id)) ids.Add(id);
            foreach (string id in new List<string>(RejoinSince.Keys))
                if (!ids.Contains(id)) { RejoinSince.Remove(id); RejoinTold.Remove(id); }
            foreach (string id in ids)
            {
                string name = CoopMenu.NameOf(id);
                names.Add(name);
                if (!RejoinSince.ContainsKey(id)) RejoinSince[id] = Time.unscaledTime;
                if (Time.unscaledTime - RejoinSince[id] > 3f && RejoinTold.Add(id))
                {
                    Log.Info("rejoin waits on a turn boundary: " + name);
                    // On screen too, the LOG being off by default (owner, 2026-12-12, MOD7-T57): over the host's first Mech.
                    try
                    {
                        AbstractActor mine = game.Combat.LocalPlayerTeam?.units?.FirstOrDefault(u => u != null && !u.IsDead);
                        if (mine != null) MechOwnership.Tell(game.Combat, mine, CoopRules.RejoiningText(name));
                    }
                    catch (Exception e) { Log.Error("could not show the joining notice", e); }
                }
            }
            if (ids.Count > 0) LogRejoinGates(host, game.Combat);
            return names;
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
                    GuestWait.Started(id);
                else if (Port.GetValue(__instance) is int port && port != 0)
                    GuestWait.StartedAddress(typed);
            }
            catch (Exception e) { Log.Error("direct address: could not remember the host to wait for", e); }
        }
    }
}
