using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The mod's own host-to-guest messages, over UCU's campaign channel (CampaignSessionHost.TrySendProtocolPayload;
    /// the guest's CampaignSessionClient.HandleMessage). Each starts "ccoop|" (CoopRules.SyncPrefix): a guest whose UCU
    /// doesn't know them drops them. Sent: the host's player colours and lance plan (so both screens agree), and a hello with the mod
    /// version (the guest is warned if theirs differs). Nothing here touches the battle.
    /// </summary>
    internal static class CoopSync
    {
        static readonly MethodInfo SendPayload = AccessTools.Method(typeof(CampaignSessionHost), "TrySendProtocolPayload");
        internal static string Version => _version ?? (_version = CoopRules.CoopVersionLabel(string.IsNullOrEmpty(UcuLine.Release) ? CoopCore.ModVersion : UcuLine.Release, CoopCore.BuildLine())); // "v118 (2.4.10-5B)"
        static string _version;
        internal static readonly ConcurrentQueue<string> Notices = new ConcurrentQueue<string>();

        internal static void Send(NetworkSession session, string payload)
        {
            if (session == null || SendPayload == null) return;
            SendPayload.Invoke(null, new object[] { session, payload });
        }

        static void To(NetworkSession session, string payload) => Send(session, payload);

        /// <summary>Host: a guest connected; give them a seat, say hello, and send the seats, colours and plan (to everyone: the seats changed).</summary>
        internal static void Welcome(NetworkSession session)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                Seats.Current(host);
                // Deal the slots for the players here now, before the plan goes out: a deal from the next tick could
                // arrive before this welcome's plan and be overwritten by it (played 2026-12-12: P2 kept "P1 Mechs 1-4").
                Seats.TickCountPlan();
                if (host != null) Seats.Broadcast(host, force: true);
                To(session, CoopRules.EncodeHello(Version, CoopMenu.LocalId));
                To(session, CoopRules.EncodeHost(CoopMenu.NameOf(CoopMenu.LocalId), SteamIds.Of(CoopMenu.LocalId)));
                To(session, CoopRules.EncodeModSet(ModSet.Mine));
                To(session, CoopRules.EncodeColours(CoopMenu.ChosenColours));
                To(session, CoopRules.EncodePlan(LanceSplit.Plan));
                if (KillOnHit.On) KillOnHit.SendState(session);
            }
            catch (Exception e) { Log.Error("could not send the co-op hello", e); }
        }

        /// <summary>Host: the lance plan (who controls M1-M4) changed; tell every guest so their PLAYERS agrees.</summary>
        internal static void SendPlan()
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (host == null) return;
                string payload = CoopRules.EncodePlan(LanceSplit.Plan);
                foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) To(s, payload);
            }
            catch (Exception e) { Log.Error("could not send the lance plan", e); }
        }

        /// <summary>Host: colours changed; tell every guest.</summary>
        internal static void SendColours()
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (host == null) return;
                string payload = CoopRules.EncodeColours(CoopMenu.ChosenColours);
                foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) To(s, payload);
            }
            catch (Exception e) { Log.Error("could not send colours", e); }
        }

        static bool _toldMenu;

        /// <summary>Host, each frame: at the main menu with the team still connected, tell them once to stay put.</summary>
        internal static void TickHostMenu(BattleTech.GameInstance game)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                bool loaded = game?.Simulation != null || game?.Combat != null;
                if (loaded || host == null) { _toldMenu = false; return; }
                if (!CoopRules.ShouldTellHostAtMenu(true, FixedLanceSplitPatch.ClientCount(host), loaded, Unity.LoadingCurtainUp(), _toldMenu)) return;
                _toldMenu = true;
                foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) To(s, CoopRules.HostAtMenuMessage);
                Log.Info("at the main menu with the team connected: they wait in the session for the next save");
            }
            catch (Exception e) { _toldMenu = true; Log.Error("could not tell the team you're at the main menu", e); }
        }

        /// <summary>Guest (any thread): true if the payload was ours and has been handled.</summary>
        internal static bool Receive(string payload)
        {
            if (payload == null || !payload.StartsWith(CoopRules.SyncPrefix, StringComparison.Ordinal)) return false;
            if (KillOnHit.Receive(payload) || RestockAmmo.Receive(payload) || PlayerIntents.Receive(payload) || WaitingRoom.ReceiveJoining(payload) || PilotLocks.Receive(payload) || PartnerChanges.Receive(payload)) return true;
            Dictionary<string, int> colours = CoopRules.DecodeColours(payload);
            if (colours != null)
            {
                CoopMenu.ReplaceColours(colours);
                Log.Info("colours from the host: " + colours.Count);
                return true;
            }
            if (payload == CoopRules.HostAtMenuMessage)
            {
                Notices.Enqueue(CoopRules.HostAtMenuText);
                Log.Info("the host is at the main menu; waiting in the session");
                return true;
            }
            Dictionary<string, int> seats = CoopRules.DecodeSeats(payload);
            if (seats != null)
            {
                Seats.Book.Replace(seats);
                CoopMenu.PlayersChanged();
                Log.Info("players from the host: " + string.Join(", ", seats.OrderBy(kv => kv.Value).Select(kv => "Player " + kv.Value + " = " + kv.Key).ToArray()));
                return true;
            }
            SlotOwner[] plan = CoopRules.DecodePlan(payload);
            if (plan != null)
            {
                LanceSplit.SetPlan(plan);
                CoopMenu.PlayersChanged();
                Log.Info("lance plan from the host: " + CoopRules.PlanText());
                return true;
            }
            List<CoopRules.ModEntry> hostMods = CoopRules.DecodeModSet(payload);
            if (hostMods != null)
            {
                string mismatch = CoopRules.ModSetMismatchText(hostMods, ModSet.Mine);
                Log.Info("host's mods: " + hostMods.Count + (mismatch == null ? ", the same as this game's" : ", different: " + mismatch.Replace("\n", " ")));
                if (mismatch != null) Notices.Enqueue(mismatch);
                return true;
            }
            string[] hostInfo = CoopRules.DecodeHost(payload);
            if (hostInfo != null)
            {
                CoopMenu.KnownHostName = hostInfo[0];
                SteamIds.Remember(CoopMenu.KnownHostId, hostInfo[1]);
                CoopMenu.PlayersChanged();
                Log.Info("the host is " + (hostInfo[0] ?? "unnamed") + (hostInfo[1] != null ? " (Steam id known)" : ""));
                return true;
            }
            string[] hello = CoopRules.DecodeHello(payload);
            if (hello != null)
            {
                string hostVersion = hello[0];
                if (!string.IsNullOrEmpty(hello[1])) CoopMenu.KnownHostId = hello[1];
                CoopMenu.PlayersChanged();
                Log.Info("host's co-op is " + hostVersion + ", this game " + Version);
                string warning = CoopRules.VersionMismatchText(hostVersion, Version);
                if (warning != null) Notices.Enqueue(warning);
                return true;
            }
            Log.Info("unknown co-op message ignored (newer mod on the host?): " + payload.Substring(0, Math.Min(40, payload.Length)));
            return true;
        }
    }

    [HarmonyPatch(typeof(CampaignSessionClient), nameof(CampaignSessionClient.HandleMessage))]
    internal static class SyncReceivePatch
    {
        static readonly PropertyInfo PayloadOf = AccessTools.Property(AccessTools.TypeByName("BattleTech.Network.Models.Messages.GameCommandNetworkMessage"), "Payload");

        static bool Prefix(object message)
        {
            try
            {
                if (message == null || PayloadOf == null || !PayloadOf.DeclaringType.IsInstanceOfType(message)) return true;
                return !CoopSync.Receive(PayloadOf.GetValue(message, null) as string);
            }
            catch (Exception e)
            {
                Log.Error("co-op message check failed; UCU handles the message", e);
                return true;
            }
        }
    }
}
