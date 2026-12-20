using System;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Server;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A battle the host launches with nobody connected can still be joined (HostedBattlesAreCoop).
    ///
    /// UCU starts a co-op battle only when a guest is connected at launch (BattleTechServerInstance.HasCoopUnitMapSource
    /// = HasJoinedClients); otherwise the battle is single player and anyone who tries to join is refused ("The host is
    /// on a contract") until it ends. With the mod hosting every loaded campaign (AutoHost), that would block the
    /// common case: start a mission, then invite a friend.
    ///
    /// So while hosting, the battle starts as a co-op battle even alone: UCU's BeginCoopContract needs only the host's
    /// session, gives every slot to the host (ResolveSlotOwners), and writes its co-op record once the lance is bound
    /// (PumpCoopRecord). The battle's join seat (AnyBattleSavePatch) is opened for it, exactly as for a loaded battle
    /// save: whoever joins is sent the battle and takes the Mechs planned for their seat between two Mech turns.
    /// Not while Impersonate Player is on: the solo test runs on a single-player battle.
    /// </summary>
    [HarmonyPatch(typeof(BattleTechServerInstance), nameof(BattleTechServerInstance.HasCoopUnitMapSource))]
    internal static class HostedBattleIsCoopPatch
    {
        static void Postfix(ref bool __result)
        {
            if (__result || !CoopModes.OnForCurrentGame()) return; // co-op paused here: this mode's co-op mod isn't installed (CoopModes)
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (!CoopRules.HostedBattleIsCoop(CoopCore.Settings.HostedBattlesAreCoop, host != null,
                        host == null ? 0 : FixedLanceSplitPatch.ClientCount(host), false)) return;
                // UCU marks the battle co-op before BeginCoopContract, which throws "CMP-8 needs the host session" while the
                // host's own session is still connecting (a contract started the moment hosting began): that left a co-op
                // battle with no unit map. Not in yet: single player, as in UCU.
                if (!HostBeforeRestartedContractPatch.HostSessionIn(UnityGameInstance.BattleTechGame))
                {
                    Log.Info("contract launched before the host's session came in: this battle is single player as in UCU");
                    return;
                }
                __result = true;
                Log.Info("contract launched while hosting with nobody connected: it starts as a co-op battle, so a friend can join mid-battle");
            }
            catch (Exception e)
            {
                Log.Error("hosted-battle check failed; this battle is single player as in UCU", e);
            }
        }
    }

    /// <summary>
    /// Opens the battle's join seat for every hosted co-op battle, with or without friends connected at launch. UCU's
    /// contract roster is the host and whoever was connected at launch (RecordContractRoster), and its join gate refuses
    /// anyone else until the contract ends ("The host is on a contract"). With the seat open, a friend invited after
    /// launch (the second or third one too) gets in, up to four players, and takes their seat's Mechs.
    /// </summary>
    [HarmonyPatch(typeof(BattleTechServerInstance), nameof(BattleTechServerInstance.BeginCoopContract))]
    internal static class HostedBattleSeatPatch
    {
        static void Postfix(Contract contract)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                Player2Seat.Player2 = null;
                Player2Seat.ContractGuid = null;
                if (host == null || contract == null) return;
                Player2Seat.ContractGuid = contract.GUID;
                int here = FixedLanceSplitPatch.ClientCount(host);
                Log.Info("battle open to join: " + here + " friend(s) at launch; anyone joining later takes their seat's Mechs between two Mech turns (up to " + LanceSplit.MaxPlayers + " players)");
            }
            catch (Exception e)
            {
                Player2Seat.ContractGuid = null;
                Log.Error("could not open the battle to joining players; friends not here at launch can join after this battle", e);
            }
        }
    }

    /// <summary>
    /// Drop in, drop out at any time (owner, 2026-12-11): every Campaign and Career contract starts through
    /// SimGameState.StartContract, whose Contract.Accept tells UCU to make the battle co-op if a session is hosted. A
    /// contract can start without the ship ever showing (CONTINUE on the game's pre-mission save), so the ship's auto-host
    /// never ran: host here first (CoopRules.ShouldHostBeforeContract), so the battle is co-op and anyone can join it.
    /// </summary>
    ///
    /// The start is held until the host's own session is in (as the restarted contract's launch is): UCU's
    /// Contract.Accept reports the contract accepted in the same frame, and the session connects about half a second
    /// after hosting opens. Started at once, UCU marked the contract running (friends refused: "The host is on a
    /// contract") while HostedBattleIsCoopPatch still saw no host session, so the battle was single player and nobody
    /// could join it. After 10 s it starts anyway, single player as in UCU.
    [HarmonyPatch(typeof(SimGameState), nameof(SimGameState.StartContract))]
    internal static class HostBeforeContractPatch
    {
        static SimGameState _sim;
        static Contract _contract;
        static float _since;
        static bool _releasing; // Tick's own call: let it through, held or not, or the start was held again every 10 s

        static bool Prefix(SimGameState __instance, Contract contract)
        {
            if (_releasing) return true;
            if (_contract != null) return false; // already holding this start
            try
            {
                if (__instance == null || contract == null || CampaignPermissions.IsClient || !CoopModes.On(__instance.IsCareerMode())) return true;
                // Hosting already (the ship's auto-host a moment ago) but its session not in yet: held as well, or UCU marks
                // the contract running while the battle stays single player, the same failure.
                if (CampaignSessionHost.Active == null)
                {
                    if (!CoopRules.ShouldHostBeforeContract(CoopCore.Settings.AutoHost, true, false, false)) return true;
                    if (!AutoHost.TryHost("contract starting", noWait: true) || CampaignSessionHost.Active == null) return true;
                }
                if (HostBeforeRestartedContractPatch.HostSessionIn(UnityGameInstance.BattleTechGame)) return true;
                _sim = __instance; _contract = contract; _since = UnityEngine.Time.unscaledTime;
                Log.Info("contract start held until the host's session is in, so the battle is co-op and friends can join it");
                // The loading screen meanwhile (owner, 2026-12-17, MOD7-T103), as the launch itself shows it: the ship isn't
                // left clickable with nothing happening. It closes only when every condition on it holds, so once released
                // the contract's own condition (the level loaded, added by StartContract in the same frame) keeps it up.
                try { BattleTech.UI.LoadingCurtain.ShowUntil(() => _contract == null); }
                catch (Exception e) { Log.Error("could not show the loading screen while the contract start is held", e); }
                return false;
            }
            catch (Exception e)
            {
                Log.Error("could not host before the contract; this battle is single player as in UCU", e);
                return true;
            }
        }

        /// <summary>Every frame (InvitePatch's tick): start the held contract once the host's session is in, or after 10 s.</summary>
        internal static void Tick()
        {
            if (_contract == null) return;
            bool ready = HostBeforeRestartedContractPatch.HostSessionIn(UnityGameInstance.BattleTechGame), late = UnityEngine.Time.unscaledTime - _since > 10f;
            if (!ready && !late) return;
            SimGameState sim = _sim; Contract contract = _contract;
            _sim = null; _contract = null;
            GameInstance game = UnityGameInstance.BattleTechGame;
            // Another save loaded, the main menu, or a battle meanwhile: this start belongs to a game that is gone.
            if (game?.Simulation != sim || game.Combat != null) { Log.Info("held contract start dropped: the game moved on"); return; }
            if (!ready) Log.Info("the host's session didn't come in 10 s: this battle starts single player as in UCU");
            _releasing = true;
            try { sim.StartContract(contract); }
            catch (Exception e) { Log.Error("the held contract start failed", e); }
            finally { _releasing = false; }
        }
    }

    /// <summary>
    /// A save made at a mission's start (UCU's "Auto: <mission>" save, the deploy screen with BEGIN MISSION) loads through
    /// UCU's contract restart (LoadTransitioning.BeginCombatRestart -> GameInstance.LaunchContract), which skips both
    /// SimGameState.StartContract (HostBeforeContractPatch) and the battle-save resume (AnyBattleSaveOpensCoopPatch).
    /// Played 2026-12-12 (MOD7-T58/T61, "Three Years Later"): the host sat in the battle not hosting, so no one could drop
    /// in. Host here first, by the same rule: Campaign or Career with co-op on, not a guest, nobody hosting yet; then report
    /// the contract accepted, as Contract.Accept does, so UCU makes it a co-op battle open to joining. A skirmish has no
    /// SimGameState and is left alone.
    /// </summary>
    [HarmonyPatch(typeof(GameInstance), nameof(GameInstance.LaunchContract), new[] { typeof(Contract), typeof(string) })]
    internal static class HostBeforeRestartedContractPatch
    {
        static GameInstance _game;
        static Contract _contract;
        static string _playerGuid;
        static float _since;

        /// <summary>
        /// The launch waits (the loading screen stays up) until the host's own player session is in: UCU's
        /// BeginCoopContract throws "CMP-8 needs the host session" without it (played 2026-12-12: hosting had started
        /// half a second before the session connected). Then the contract is reported accepted and launched. After
        /// 10 s it launches anyway, single player as in UCU.
        /// </summary>
        static bool Prefix(GameInstance __instance, Contract contract, string playerGUID)
        {
            if (_contract != null) return false; // already waiting for this launch
            try
            {
                SimGameState sim = __instance?.Simulation;
                if (sim == null || contract == null || __instance.Combat != null || !CoopRules.ShouldHostBeforeContract(CoopCore.Settings.AutoHost, CoopModes.On(sim.IsCareerMode()),
                        CampaignPermissions.IsClient, CampaignSessionHost.Active != null)) return true;
                Log.Info("contract launching with nobody hosting (a save from the mission's start): hosting first, so friends can drop in");
                if (!AutoHost.TryHost("contract launching", noWait: true) || CampaignSessionHost.Active == null) return true;
                _game = __instance; _contract = contract; _playerGuid = playerGUID; _since = UnityEngine.Time.unscaledTime;
                return false;
            }
            catch (Exception e)
            {
                Log.Error("could not host before the contract launched; this battle is single player as in UCU", e);
                return true;
            }
        }

        /// <summary>Every frame (InvitePatch's tick): launch the held contract once the host's session is in.</summary>
        internal static void Tick()
        {
            if (_contract == null) return;
            GameInstance game = _game; Contract contract = _contract; string guid = _playerGuid;
            bool ready = HostSessionIn(game), late = UnityEngine.Time.unscaledTime - _since > 10f;
            if (!ready && !late) return;
            _game = null; _contract = null; _playerGuid = null;
            try
            {
                if (ready)
                {
                    // The restart never accepts the contract, so UCU's NetworkGameInstance.OnReportContractAccepted
                    // (contract running; co-op battle via BeginCoopContract, HostedBattleIsCoopPatch, HostedBattleSeatPatch)
                    // never ran and the listing wasn't joinable (Join Game stayed grey). Tell it, as Contract.Accept does.
                    game.MessageCenter.PublishMessage(new ReportContractAcceptedMessage(contract));
                    Log.Info("restarted contract made a co-op battle: friends can join it");
                }
                else Log.Info("the host's session didn't come in 10 s: this battle launches single player as in UCU");
            }
            catch (Exception e) { Log.Error("could not make the restarted contract co-op; it launches single player", e); }
            // Caught here: a throw would stop this per-frame step for the rest of the game, and the next held launch would
            // then never be released (the loading screen up for good).
            try { game.LaunchContract(contract, guid); }
            catch (Exception e) { Log.Error("the held contract launch failed", e); }
        }

        internal static bool HostSessionIn(GameInstance game)
        {
            try
            {
                var net = game?.NetworkGameInstance;
                string me = CoopMenu.LocalId;
                var sessions = (net?.GameServer as BattleTechServerInstance)?.SessionManager?.GetSessions();
                if (me == null || sessions == null) return false;
                foreach (var sess in sessions) if (sess != null && sess.PlayerID == me) return true;
                return false;
            }
            catch { return false; }
        }
    }
}
