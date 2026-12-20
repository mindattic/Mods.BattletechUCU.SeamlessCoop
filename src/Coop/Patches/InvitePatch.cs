using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using BattleTech.Save.Core;
using BattleTech.UI;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Steam "Invite to Game" from anywhere: in Steam, right-click a friend > Invite to Game, at the main menu, on the
    /// Argo/Leopard or in battle. Steam's invite carries the host's lobby (UCU sets it in Steam rich presence when a
    /// lobby is open). UCU opens that lobby only with a co-op session, so:
    ///  - On the ship and in battle the session is already open (AutoHost / a reopened battle save).
    ///  - At the main menu (InviteFromMainMenu) the mod opens the Steam lobby early, with no session yet. The friend's game
    ///    (at its main menu) accepts, opens Join Campaign and probes the host; UCU gives up after 5 seconds, so the mod on
    ///    the friend's side keeps retrying (WaitForHostSeconds) until the host has loaded a save and is hosting.
    ///  - When the friend connects, the host sees "{name} has connected" (a popup on the ship, a chat line in battle).
    /// Both players need the mod for the main-menu case; on the ship or in battle only the host does.
    /// </summary>
    internal static class Invite
    {
        static readonly ConcurrentQueue<string> Connected = new ConcurrentQueue<string>();
        static bool _menuLobby;

        internal static void OnConnected(string name) { CoopMenu.PlayersChanged(); Connected.Enqueue(name); }

        /// <summary>
        /// What runs every frame, each on its own: one that throws is stopped for the session and logged, and the rest go
        /// on (MOD7-T63). Before, any throw stopped all of them, hosting, hand-overs and the held mission-start launch
        /// (HostBeforeRestartedContractPatch) included, which would leave the loading screen up for good.
        /// </summary>
        static readonly (string name, Action<GameInstance> run)[] Steps =
        {
            ("main menu lobby", MainMenuLobby),
            ("waiting room", WaitingRoom.Tick),
            ("held contract launch", g => HostBeforeRestartedContractPatch.Tick()),
            ("held contract start", g => HostBeforeContractPatch.Tick()),
            ("auto-host", g => { if (g.Simulation != null && g.Combat == null) AutoHost.Tick(g.Simulation); }),
            ("guest wait", g => GuestWait.Tick()),
            ("address rejoin", g => GuestWait.PumpAddressRejoin()),
            ("join from game", JoinFromGame.Tick),
            ("players overlay", g => PlayersOverlay.Ensure()),
            ("host menu sync", CoopSync.TickHostMenu),
            ("seat plan", g => Seats.TickCountPlan()),
            ("battle seats", BattleSeats.Tick),
            ("kill on hit", g => KillOnHit.Tick(g.Combat)),
            ("restock ammo", g => RestockAmmo.Tick(g.Combat)),
            ("player intents", PlayerIntents.Tick),
            ("ship locks", ShipLocks.Tick),
            ("MechWarrior locks", PilotLocks.Tick),
            ("where players are", PlayerWhere.Tick),
            ("conversation picks", ConversationPicks.Tick),
            ("video skip", VideoSkip.Tick),
            ("joining notices", WaitingRoom.TickJoining),
            ("screen lines", ScreenLine.Tick),
            ("connected notices", g => { while (Connected.TryDequeue(out string name)) Announce(g, CoopRules.ConnectedText(name, g.Combat != null)); }),
            ("leavers", WatchLeavers),
            ("co-op notices", g => { while (CoopSync.Notices.TryDequeue(out string notice)) CoopHelp.Show("CO-OP", notice); }),
            ("partner changes", PartnerChanges.Tick),
            ("corner button", g => CornerButton.Ensure()),
        };

        static readonly bool[] Stopped = new bool[Steps.Length];

        /// <summary>Every frame, on the main thread (GameInstance.Update).</summary>
        internal static void Tick(GameInstance game)
        {
            for (int i = 0; i < Steps.Length; i++)
            {
                if (Stopped[i]) continue;
                try { Steps[i].run(game); }
                catch (Exception e)
                {
                    Stopped[i] = true;
                    Log.Error("co-op " + Steps[i].name + " failed; stopped it for this session, the rest of co-op goes on", e);
                }
            }
        }

        static HashSet<string> _here = new HashSet<string>();
        static readonly Dictionary<string, string> _names = new Dictionary<string, string>();
        static readonly System.Diagnostics.Stopwatch _leftCheck = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Once a second on the host: anyone who was connected and isn't any more is announced.</summary>
        static void WatchLeavers(GameInstance game)
        {
            if (_leftCheck.ElapsedMilliseconds < 1000) return;
            _leftCheck.Restart();
            CampaignSessionHost host = CampaignSessionHost.Active;
            var now = new HashSet<string>();
            if (host != null)
                foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host))
                    if (!string.IsNullOrEmpty(s?.PlayerID) && s.PlayerID != CoopMenu.LocalId) { now.Add(s.PlayerID); if (!_names.ContainsKey(s.PlayerID)) _names[s.PlayerID] = CoopMenu.NameOf(s.PlayerID); }
            List<string> left = CoopRules.Left(_here, now);
            _here = now;
            if (host == null) return; // the session closed: nothing to say
            foreach (string id in left)
            {
                CoopMenu.PlayersChanged();
                Announce(game, CoopRules.LeftText(_names.TryGetValue(id, out string n) ? n : id, game.Combat != null));
            }
        }

        static void MainMenuLobby(GameInstance game)
        {
            if (!CoopCore.Settings.InviteFromMainMenu || !SteamLobby.Enabled) return;
            switch (CoopRules.MenuLobby(_menuLobby, game.Simulation != null, game.Combat != null, CampaignSessionHost.Active != null,
                        CampaignPermissions.IsClient, CoopCore.Settings.AutoHost))
            {
                case CoopRules.LobbyStep.Open:
                    _menuLobby = true;
                    SteamLobby.HostOpened(CoopRules.SessionSize(CoopCore.Settings.MaxPlayers)); // the same friends-only lobby UCU opens; the session that follows keeps it
                    Log.Info("main menu: Steam lobby open, so Invite to Game works now; the friend waits until you load a save");
                    break;
                case CoopRules.LobbyStep.HandOver:
                    _menuLobby = false; // the co-op session has it now (same lobby, so invites already sent still work)
                    break;
                case CoopRules.LobbyStep.Close:
                    _menuLobby = false;
                    if (CampaignSessionHost.Active == null) SteamLobby.HostClosed();
                    Log.Info("main menu lobby closed (no campaign being hosted)");
                    break;
            }
        }

        /// <summary>
        /// Who connected or left: a system line in UCU's chat, in battle and on the ship (UCU's chat module listens to the
        /// game's MessageCenter in both: CombatChatModule.Init), so nobody's screen is stopped by a popup (played
        /// 2026-12-16, MOD7-T82: the host's "has connected" popup stopped them mid-Barracks and drew under the roster the
        /// rejoin rebuilt). A popup only where there's no chat (no co-op session).
        /// </summary>
        static void Announce(GameInstance game, string text)
        {
            Log.Info(text);
            MessageCenter center = game.Combat?.MessageCenter ?? game.MessageCenter;
            if (center != null && (game.Combat != null || CampaignChat.InSession))
                center.PublishMessage(new ChatMessage("Co-op", text, localOrigin: false) { LocalOnly = true, SystemMessage = true });
            else
                CoopHelp.Show("CO-OP", text);
        }
    }

    [HarmonyPatch(typeof(GameInstance), nameof(GameInstance.Update))]
    internal static class InviteTickPatch
    {
        static void Postfix(GameInstance __instance)
        {
            NetworkLog.Tick(); // catches its own failure
            if (__instance != null) Invite.Tick(__instance); // each step catches its own failure
        }
    }

    [HarmonyPatch(typeof(CampaignSessionHost), nameof(CampaignSessionHost.OnClientConnected))]
    internal static class AnnounceConnectedPatch
    {
        static void Postfix(NetworkSession session)
        {
            try
            {
                string id = session?.PlayerID;
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (string.IsNullOrEmpty(id) || id == CoopMenu.LocalId || host == null || !FixedLanceSplitPatch.Clients(host).Contains(session)) return; // only a player UCU took in
                Invite.OnConnected(CoopMenu.NameOf(id)); // UCU's own name for them (their handle)
                CoopSync.Welcome(session);
            }
            catch (Exception e) { Log.Error("could not announce a connected player", e); }
        }
    }

    /// <summary>Guest side: keep probing a Steam host who isn't hosting yet, instead of "can't reach".</summary>
    internal static class GuestWait
    {
        static readonly FieldInfo PendingHost = AccessTools.Field(typeof(SteamLobby), "_pendingHost");
        static readonly FieldInfo BrowserOpened = AccessTools.Field(typeof(SteamLobby), "_browserOpened");
        internal static ulong Host;
        /// <summary>A DIRECT ADDRESS (host:port) being waited for, as typed; null when waiting for a Steam host.</summary>
        internal static string Address;
        internal static DateTime Since;
        static Steamworks.CSteamID _lobby = Steamworks.CSteamID.Nil;
        static readonly MethodInfo StartProbe = AccessTools.Method(GuestWaitStartPatch.Browser, "StartProbe");

        /// <summary>Waiting for a host to load a save (a Steam invite or DIRECT ADDRESS).</summary>
        internal static bool Waiting => Host != 0 || Address != null;

        /// <summary>Who is being waited for, for PLAYERS.</summary>
        internal static string WaitingFor => Host != 0 ? WaitingRoom.NameOfSteamId(Host) : Address;

        internal static void StartedAddress(string typed)
        {
            if (string.IsNullOrEmpty(typed) || typed == Address) return;
            Host = 0; LastHost = 0; Address = typed; LastAddress = typed; Since = DateTime.UtcNow; // a drop rejoins this address's host, never an earlier Steam host
            Log.Info("joining " + typed + " by DIRECT ADDRESS; will wait up to " + CoopCore.Settings.WaitForHostSeconds + "s for them to load a save");
        }

        /// <summary>Stay in the host's Steam lobby while waiting, so the host sees this player waiting.</summary>
        internal static void StayIn(Steamworks.CSteamID lobby)
        {
            // The same lobby again (a second accepted invite): UCU's HandleLobbyEntered has just left it, so enter it again.
            if (_lobby == lobby) _lobby = Steamworks.CSteamID.Nil;
            LeaveLobby();
            lock (SteamAsyncFile.DispatchLock) Steamworks.SteamMatchmaking.JoinLobby(lobby);
            _lobby = lobby;
            Log.Info("waiting room: in the host's Steam lobby, so they see you waiting");
        }

        static void LeaveLobby()
        {
            if (_lobby == Steamworks.CSteamID.Nil) return;
            try { lock (SteamAsyncFile.DispatchLock) Steamworks.SteamMatchmaking.LeaveLobby(_lobby); Log.Info("waiting room: left the host's Steam lobby"); }
            catch (Exception e) { Log.Error("could not leave the host's Steam lobby", e); }
            _lobby = Steamworks.CSteamID.Nil;
        }
        static DateTime _retryAt;

        /// <summary>The Steam host this game last joined (kept after joining), for AutoRejoin.</summary>
        internal static ulong LastHost;
        /// <summary>The host's address when this game joined by DIRECT ADDRESS or the Local Network list (MOD7-T77).</summary>
        internal static string LastAddress;
        static string _rejoinAddress;
        static bool _rejoinBrowserOpened;

        /// <summary>A drop from a host joined by address: open Join Campaign at the main menu and probe it again (as UCU's
        /// SteamLobby.PumpJoin does for a Steam host); the probe's own wait (DirectAddressWaitPatch) retries after that.</summary>
        internal static void RejoinAddress(string address)
        {
            Joined();
            _rejoinAddress = address;
            _rejoinBrowserOpened = false;
            Log.Info("connection to the host lost: rejoining " + address + " from the main menu");
        }

        /// <summary>Every frame: the address rejoin's steps.</summary>
        internal static void PumpAddressRejoin()
        {
            if (_rejoinAddress == null || !HBS.LazySingletonBehavior<UIManager>.HasInstance) return;
            UIManager ui = HBS.LazySingletonBehavior<UIManager>.Instance;
            GameBrowser browser = ui.GetFirstModule<GameBrowser>();
            if (browser != null && browser.Visible)
            {
                if (!BrowserReady(browser)) return;
                string address = _rejoinAddress;
                _rejoinAddress = null;
                StartProbe?.Invoke(browser, new object[] { address });
                return;
            }
            MainMenu menu = ui.GetFirstModule<MainMenu>();
            if (_rejoinBrowserOpened || menu == null || !menu.Visible) return;
            _rejoinBrowserOpened = true;
            CampaignProfile.Ensure(() =>
            {
                GameBrowser.EnableCampaignDirect();
                menu.Pool();
                HBS.LazySingletonBehavior<UIManager>.Instance.GetOrCreateUIModule<GameBrowser>().EnterCampaignMode();
            });
        }

        static readonly FieldInfo BrowserCampaign = AccessTools.Field(typeof(GameBrowser), "_campaignMode");
        static readonly FieldInfo BrowserChannels = AccessTools.Field(typeof(GameBrowser), "_channelCache");
        static readonly FieldInfo BrowserConnecting = AccessTools.Field(typeof(GameBrowser), "connecting");
        static readonly FieldInfo BrowserJoining = AccessTools.Field(typeof(GameBrowser), "_joiningGameInfo");
        static readonly FieldInfo BrowserProbePort = AccessTools.Field(typeof(GameBrowser), "_probePort");
        static readonly FieldInfo BrowserProbeTarget = AccessTools.Field(typeof(GameBrowser), "_probeSteamTarget");

        /// <summary>The browser can take a probe now (GameBrowser.ProbeSteamHost's own test).</summary>
        static bool BrowserReady(GameBrowser b) =>
            BrowserCampaign.GetValue(b) is bool c && c && BrowserChannels.GetValue(b) is System.Collections.ICollection ch && ch.Count > 0
            && !(BrowserConnecting.GetValue(b) is bool k && k) && BrowserJoining.GetValue(b) == null
            && BrowserProbePort.GetValue(b) is int p && p == 0 && BrowserProbeTarget.GetValue(b) == null;

        internal static void Started(ulong host)
        {
            if (host != 0) { LastHost = host; LastAddress = null; }
            Address = null; // a Steam host now: an earlier DIRECT ADDRESS wait would otherwise be probed instead (Tick)
            if (host != Host) { Host = host; Since = DateTime.UtcNow; Log.Info("joining Steam host " + host + "; will wait up to " + CoopCore.Settings.WaitForHostSeconds + "s for them to load a save"); }
        }

        /// <summary>
        /// AutoRejoin: the connection to the host dropped. Queue UCU's own Steam join to the same host again, exactly as an
        /// accepted invite does (SteamLobby._pendingHost; PumpJoin opens Join Campaign once the main menu is up and probes
        /// the host), and keep retrying while the host's game comes back (WaitForHostSeconds, STOP WAITING cancels).
        /// </summary>
        internal static void Rejoin(ulong host)
        {
            Joined();
            Started(host);
            BrowserOpened?.SetValue(null, false); // UCU opens Join Campaign once per accepted invite: let it open again
            PendingHost.SetValue(null, host);
            Log.Info("connection to the host lost: rejoining Steam host " + host + " from the main menu");
        }

        internal static bool KeepWaiting(DateTime now) => Waiting && CoopRules.KeepWaitingForHost(Since, now, CoopCore.Settings.WaitForHostSeconds);

        static bool _told;

        internal static void RetryLater(DateTime now)
        {
            _retryAt = now.AddSeconds(3);
            if (_told) return;
            _told = true; // once per wait: the popup has STOP WAITING
            CoopMenu.Show("WAITING FOR THE HOST", CoopRules.WaitingText(CoopCore.Settings.WaitForHostSeconds, Address != null), ("OK", null), ("STOP WAITING", Stop));
        }

        internal static void Tick()
        {
            // Connected as a guest: the wait is over (the host's Steam lobby left, the wait forgotten). GuestWaitDonePatch
            // can't do it: UCU calls CampaignSessionClient.Attach once, at boot, not per connection.
            if (CampaignPermissions.IsClient && Waiting) { Log.Info("connected to the host: stopped waiting"); Joined(); return; }
            if (_retryAt == default(DateTime) || DateTime.UtcNow < _retryAt) return;
            _retryAt = default(DateTime);
            if (CampaignPermissions.IsClient || !Waiting) return;
            if (Address != null)
            {
                // DIRECT ADDRESS: probe the typed address again in UCU's Join Campaign, if it is still open.
                UnityEngine.Object browser = UnityEngine.Object.FindObjectOfType(GuestWaitStartPatch.Browser);
                if (browser is UnityEngine.Behaviour b && b.isActiveAndEnabled) StartProbe?.Invoke(browser, new object[] { Address });
                else { Log.Info("Join Campaign closed: stopped waiting for " + Address); Joined(); }
                return;
            }
            // Steam: probe again through Join Campaign. Closed after UCU opened it (no probe would run, so the wait never
            // timed out and the next Join Campaign probed this old host): stop, as the DIRECT ADDRESS branch does.
            UnityEngine.Object open = UnityEngine.Object.FindObjectOfType(GuestWaitStartPatch.Browser);
            bool browserUp = open is UnityEngine.Behaviour ob && ob.isActiveAndEnabled;
            if (!browserUp && BrowserOpened?.GetValue(null) is bool opened && opened) { Log.Info("Join Campaign closed: stopped waiting for the Steam host"); Joined(); return; }
            PendingHost.SetValue(null, Host); // SteamLobby.PumpJoin probes it again on the next frame
        }

        internal static void Joined()
        {
            Host = 0; Address = null; _retryAt = default(DateTime); _told = false;
            _rejoinAddress = null; _rejoinBrowserOpened = false; // a pending address rejoin ends too: never probed later by itself
            LeaveLobby();
        }

        /// <summary>STOP WAITING: forget the host, including a probe SteamLobby has queued.</summary>
        internal static void Stop()
        {
            Joined();
            try { PendingHost.SetValue(null, 0UL); } catch (Exception e) { Log.Error("could not clear the queued join", e); }
            Log.Info("stopped waiting for the host");
        }
    }

    [HarmonyPatch]
    internal static class GuestWaitStartPatch
    {
        internal static readonly Type Browser = AccessTools.TypeByName("BattleTech.UI.GameBrowser"); // a Unity type: by name
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), "ProbeSteamHost");

        static void Postfix(ulong steamId, bool __result)
        {
            if (__result) GuestWait.Started(steamId);
        }
    }

    /// <summary>
    /// Every Join Campaign connection (a Local Network list pick, a DIRECT ADDRESS, a Steam probe's reply) goes through
    /// GameBrowser.JoinGame(NetworkGameInfo): remember that host for AutoRejoin, or forget the last Steam host when it is
    /// a LAN or address host (NetworkGameInfo is in BattleTech.Common, not referenced: RemoteAddress is read by name).
    /// </summary>
    [HarmonyPatch]
    internal static class JoinedHostPatch
    {
        // GameBrowser has a public JoinGame(NetworkGameInfo) and a private three-argument one: the public one, named
        // with its argument type so PatchTargetTests can check it (NetworkGameInfo is in BattleTech.Common: by name).
        static MethodBase TargetMethod() =>
            AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), "JoinGame", new[] { AccessTools.TypeByName("BattleTech.Common.Models.NetworkGameInfo") })
            ?? AccessTools.GetDeclaredMethods(GuestWaitStartPatch.Browser).FirstOrDefault(m => m.Name == "JoinGame" && m.IsPublic && m.GetParameters().Length == 1);

        static void Prefix(object gameInfo)
        {
            try
            {
                if (gameInfo == null) return;
                string address = Traverse.Create(gameInfo).Property("RemoteAddress").GetValue() as string
                    ?? Traverse.Create(gameInfo).Field("RemoteAddress").GetValue() as string;
                ulong host = CoopRules.SteamHostOf(address);
                if (host != GuestWait.LastHost) Log.Info(host != 0 ? "joining Steam host " + host : "joining a LAN or address host: a drop won't rejoin the last Steam host");
                GuestWait.LastHost = host;
            }
            catch (Exception e) { Log.Error("could not note which host this game joins", e); }
        }
    }

    [HarmonyPatch]
    internal static class GuestWaitRetryPatch
    {
        static readonly FieldInfo Target = AccessTools.Field(GuestWaitStartPatch.Browser, "_probeSteamTarget");
        static readonly FieldInfo Port = AccessTools.Field(GuestWaitStartPatch.Browser, "_probePort");
        static readonly FieldInfo Addresses = AccessTools.Field(GuestWaitStartPatch.Browser, "_probeAddresses");
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), "OnProbeTimeout");

        static bool Prefix(object __instance)
        {
            try
            {
                string target = Target.GetValue(__instance) as string;
                bool steam = target != null && target.StartsWith("steam:", StringComparison.Ordinal);
                bool address = GuestWait.Address != null && Port.GetValue(__instance) is int port && port != 0;
                if (!(steam || address) || !GuestWait.KeepWaiting(DateTime.UtcNow))
                {
                    GuestWait.Joined();
                    return true; // UCU's "can't reach"
                }
                Target.SetValue(__instance, null);
                Port.SetValue(__instance, 0);
                Addresses.SetValue(__instance, null);
                // UCU's "Looking for the host..." would stay up: hide it, so leaving Join Campaign stops the wait.
                AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.LoadingCurtain"), "Hide")?.Invoke(null, new object[] { true }); // Hide(bool clearFader = true)
                GuestWait.RetryLater(DateTime.UtcNow);
                Log.Info("host isn't hosting yet (still at their main menu?): trying again in 3s");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("waiting for the host failed; showing UCU's message", e);
                return true;
            }
        }
    }

    /// <summary>
    /// A friend who accepts an invite while in a game of their own (their campaign, which the mod hosts, or someone
    /// else's co-op game) is ignored by UCU ("already in a co-op session"). Instead the mod asks once, then takes them
    /// to the main menu and joins the invite from there by itself (JoinFromGame).
    /// </summary>
    [HarmonyPatch(typeof(SteamLobby), "RequestJoin")]
    internal static class InviteWhileHostingPatch
    {
        static void Prefix(string lobbyText, string source)
        {
            try
            {
                if (CampaignSessionHost.Active == null && !CampaignPermissions.IsClient) return;
                Log.Info("invite accepted (" + source + ") while in a game: asking to go to the main menu and join");
                JoinFromGame.Offer(lobbyText, source);
            }
            catch (Exception e) { Log.Error("invite while in a game failed", e); }
        }
    }

    /// <summary>
    /// Joining a Steam invite from inside a game: after the player agrees, close their own session (or leave the host's),
    /// replay UCU's own RequestJoin (it joins the lobby, then opens Join Campaign once the main menu is up) and go to
    /// the main menu. Steam callbacks may arrive off the main thread, so the popup waits for Tick.
    /// </summary>
    internal static class JoinFromGame
    {
        static readonly MethodInfo RequestJoin = AccessTools.Method(typeof(SteamLobby), "RequestJoin");
        static volatile string _lobby;
        static volatile string _source;
        static volatile bool _offer;

        internal static void Offer(string lobby, string source) { _lobby = lobby; _source = source; _offer = true; }

        /// <summary>Every frame, on the main thread.</summary>
        internal static void Tick(GameInstance game)
        {
            if (!_offer) return;
            _offer = false;
            bool guest = CampaignPermissions.IsClient;
            if (CampaignSessionHost.Active == null && !guest) return; // left on their own meanwhile: UCU took the invite
            CoopMenu.Show(CoopRules.JoinInviteTitle, CoopRules.JoinInviteText(guest, game.Combat != null),
                ("JOIN", Join), ("NOT NOW", null));
        }

        static void Join()
        {
            string lobby = _lobby, source = _source;
            try
            {
                if (CampaignPermissions.IsClient)
                {
                    CampaignSessionClient.LeaveRequested = true; // as UCU's LEAVE CAMPAIGN
                    UnityGameInstance.BattleTechGame.NetworkGameInstance.Reset();
                }
                else CampaignMultiplayerPanel.CloseHostSession(); // as UCU's MULTIPLAYER panel's Close
                RequestJoin.Invoke(null, new object[] { lobby, source + " (after leaving a game)" });
                Log.Info("invite: left the game, joining lobby " + lobby + " from the main menu");
                BattleTech.Save.LoadTransitioning.Instance.GoToMainMenu();
            }
            catch (Exception e)
            {
                Log.Error("could not go to the main menu to join the invite", e);
                CoopHelp.Show("CO-OP", CoopRules.InviteIgnoredText(CampaignPermissions.IsClient));
            }
        }
    }

    /// <summary>
    /// Guest, AutoRejoin: UCU ends a dropped co-op game with a popup and the main menu (CampaignSessionClient.GoToMainMenu,
    /// title "CONNECTION LOST", "REJOIN FAILED" or, when the host ended the session, "CAMPAIGN CLOSED"). The mod then joins
    /// the same host again by itself, so a dropped friend comes back without a new invite (CoopRules.ShouldAutoRejoin).
    /// </summary>
    [HarmonyPatch(typeof(CampaignSessionClient), "GoToMainMenu", new[] { typeof(string), typeof(string) })]
    internal static class AutoRejoinPatch
    {
        static readonly AccessTools.FieldRef<CampaignSessionClient, bool> MainMenuTaken =
            AccessTools.FieldRefAccess<CampaignSessionClient, bool>("mainMenuTaken");

        static void Prefix(CampaignSessionClient __instance, string title, ref string body)
        {
            try
            {
                if (MainMenuTaken(__instance)) return; // UCU already handled this drop
                if (!CoopRules.ShouldAutoRejoin(title, GuestWait.LastHost, GuestWait.LastAddress, CoopCore.Settings.AutoRejoin, CampaignSessionClient.LeaveRequested)) return;
                if (GuestWait.LastHost != 0) GuestWait.Rejoin(GuestWait.LastHost);
                else GuestWait.RejoinAddress(GuestWait.LastAddress);
                body = (body ?? "") + "\n\n" + CoopRules.RejoiningText(CoopCore.Settings.WaitForHostSeconds); // UCU's own popup says it
            }
            catch (Exception e) { Log.Error("could not rejoin the host by itself; accept their invite again", e); }
        }
    }

    /// <summary>
    /// Guest: a host picked from UCU's Local Network list is remembered by its address, so a drop rejoins it (MOD7-T77). A
    /// probe's join (DIRECT ADDRESS: StartProbe remembered what was typed; Steam: GuestWait.Host) is left as it is.
    /// </summary>
    [HarmonyPatch(typeof(GameBrowser), nameof(GameBrowser.ConnectToServer))]
    internal static class RememberListHostPatch
    {
        static void Prefix(object server)
        {
            try
            {
                if (server == null || GuestWait.Host != 0 || GuestWait.Address != null) return;
                var t = Traverse.Create(server);
                string remote = t.Property("RemoteAddress").GetValue<object>()?.ToString() ?? t.Field("RemoteAddress").GetValue<object>()?.ToString();
                object locals = t.Property("LocalAddresses").GetValue<object>() ?? t.Field("LocalAddresses").GetValue<object>();
                string local = null;
                if (locals is System.Collections.IEnumerable list) foreach (object a in list) { if (a != null) { local = a.ToString(); break; } }
                object portValue = t.Property("Port").GetValue<object>() ?? t.Field("Port").GetValue<object>();
                int port = portValue != null ? Convert.ToInt32(portValue) : 0;
                string address = CoopRules.RejoinAddress(remote, local, port);
                if (address == null) return;
                GuestWait.LastAddress = address;
                GuestWait.LastHost = 0;
                Log.Info("joining a host from the list: a drop rejoins " + address);
            }
            catch (Exception e) { Log.Error("could not remember the host's address; a drop won't rejoin by itself", e); }
        }
    }

    /// <summary>Guest: once connected, stop waiting. UCU calls Attach only at boot, so the real check is in GuestWait.Tick.</summary>
    [HarmonyPatch(typeof(CampaignSessionClient), nameof(CampaignSessionClient.Attach))]
    internal static class GuestWaitDonePatch
    {
        static void Postfix() => GuestWait.Joined();
    }
}
