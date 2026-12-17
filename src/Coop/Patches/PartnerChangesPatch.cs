using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Each player sees what the others changed on the ship (ShowPartnerChanges): "GunGreenEyes refit Blackjack.",
    /// "Gideonkain hired Medusa.", "GunGreenEyes took from storage: 1x Medium Laser."
    ///
    /// UCU already keeps the games' company in step (a guest's actions are requests the host applies; the host's state
    /// reaches the guests in snapshots), but tells only of refits and contracts. Once a second, on the ship, each game looks
    /// at its company (Mechs and loadouts, pilots and skills, storage: CoopRules.ShipState) and compares it with the last
    /// look (CoopRules.DescribeChanges). Who did it (CoopRules.ChangedBy, MOD7-T103): the host looks right before and right
    /// after it handles each guest's request (UCU applies a request inside CampaignRequestRouter.Handle), so what changed
    /// in between is that guest's, and anything else the host's own; after a request that changed something it tells every
    /// guest whose it was ("ccoop|by|", CoopRules.EncodeChangedBy). A guest credits the next change it sees to the players
    /// the host named since its last look, or the host when none was named. Your own changes aren't announced.
    /// Shown as the ship's event toasts. Nothing runs in battle.
    /// </summary>
    internal static class PartnerChanges
    {
        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static readonly Stopwatch OwnRequest = new Stopwatch();
        static CoopRules.ShipState _last;
        static SimGameState _lastSim;
        static long _nextLook;
        static bool _failed;
        static readonly MethodInfo RosterClient = AccessTools.Method(typeof(CampaignSessionHost), "TryGetRosterClient");
        static readonly string[] CompanyKinds = { "MechBay", "Mechwarriors", "Store", "Engineering" };
        /// <summary>Guest: credits from the host (any thread), and those waiting for their change (main thread, with when they came).</summary>
        static readonly ConcurrentQueue<KeyValuePair<string, string>> Inbox = new ConcurrentQueue<KeyValuePair<string, string>>();
        static readonly List<KeyValuePair<KeyValuePair<string, string>, double>> Pending = new List<KeyValuePair<KeyValuePair<string, string>, double>>();

        /// <summary>Host: a guest's request is about to be handled. Catches up on the host's own changes (not announced) and
        /// returns who asked (player id, name), or null when the request isn't watched.</summary>
        internal static string[] BeforeRequest(object sender, string kind)
        {
            if (_failed || !CompanyKinds.Contains(kind)) return null;
            SimGameState sim = HostShip();
            if (sim == null) return null;
            string id = "";
            try
            {
                var args = new object[] { sender, null, null };
                if (RosterClient != null && (bool)RosterClient.Invoke(CampaignSessionHost.Active, args) && args[1] is NetworkSession s)
                    id = s.PlayerID ?? "";
            }
            catch (Exception e) { Log.Error("could not name the player behind a request", e); }
            if (id.Length == 0) return null;
            _last = Look(sim);
            _lastSim = sim;
            return new[] { id, CoopMenu.NameOf(id) };
        }

        /// <summary>Host: the request was handled. What changed since BeforeRequest is the requester's: shown here, and
        /// every guest is told whose it was.</summary>
        internal static void AfterRequest(string[] requester)
        {
            if (requester == null || _last == null) return;
            SimGameState sim = HostShip();
            if (sim == null || !ReferenceEquals(sim, _lastSim)) return;
            CoopRules.ShipState now = Look(sim);
            string who = CoopRules.ChangedBy(new[] { new KeyValuePair<string, string>(requester[0], requester[1]) }, CoopMenu.LocalId, null);
            List<string> lines = CoopRules.DescribeChanges(_last, now, who);
            _last = now;
            if (lines.Count == 0) return;
            if (who != null && CoopCore.Settings.ShowPartnerChanges)
                foreach (string line in lines) Toast(sim, line);
            string payload = CoopRules.EncodeChangedBy(requester[0], requester[1]);
            foreach (NetworkSession s in FixedLanceSplitPatch.Clients(CampaignSessionHost.Active)) CoopSync.Send(s, payload);
        }

        static SimGameState HostShip()
        {
            if (CampaignSessionHost.Active == null) return null;
            GameInstance game = UnityGameInstance.BattleTechGame;
            SimGameState sim = game?.Simulation;
            return sim != null && game.Combat == null && sim.UXAttached && sim.HasSimShipBeenSet ? sim : null;
        }

        /// <summary>Guest (any thread): true if the payload was the host's word on who made a change.</summary>
        internal static bool Receive(string payload)
        {
            if (!CoopRules.DecodeChangedBy(payload, out string id, out string name)) return false;
            Inbox.Enqueue(new KeyValuePair<string, string>(id, name));
            return true;
        }

        /// <summary>Guest: this game sent a request.</summary>
        internal static void OwnRequested(string kind)
        {
            if (CompanyKinds.Contains(kind)) OwnRequest.Restart();
        }

        internal static void Tick(GameInstance game)
        {
            double at = Clock.Elapsed.TotalSeconds;
            while (Inbox.TryDequeue(out var credit)) Pending.Add(new KeyValuePair<KeyValuePair<string, string>, double>(credit, at));
            Pending.RemoveAll(p => at - p.Value > CoopRules.ChangeCreditSeconds);
            if (_failed || !CoopCore.Settings.ShowPartnerChanges) return;
            SimGameState sim = game?.Simulation;
            bool host = CampaignSessionHost.Active != null, guest = CampaignPermissions.IsClient;
            bool onShip = sim != null && game.Combat == null && sim.UXAttached && sim.HasSimShipBeenSet;
            if (!onShip || (!host && !guest)) { _last = null; Pending.Clear(); return; } // look afresh after a battle or a load
            if (Clock.ElapsedMilliseconds < _nextLook) return;
            _nextLook = Clock.ElapsedMilliseconds + 1000;
            try
            {
                CoopRules.ShipState now = Look(sim);
                if (_last != null && ReferenceEquals(sim, _lastSim) && CoopRules.DescribeChanges(_last, now, "").Count > 0)
                {
                    // Host: a change outside a guest's request is the host's own (no credits: nothing said).
                    string who = host ? CoopRules.ChangedBy(null, CoopMenu.LocalId, null)
                        : CoopRules.ChangedBy(Pending.Select(p => p.Key), CoopMenu.LocalId,
                            Pending.Count == 0 ? CoopRules.GuestFallback(Seconds(OwnRequest), CoopMenu.NameOf(CoopMenu.KnownHostId ?? "")) : null);
                    Pending.Clear();
                    if (who != null)
                        foreach (string line in CoopRules.DescribeChanges(_last, now, who)) Toast(sim, line);
                }
                _last = now;
                _lastSim = sim;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("partner-change notices stopped (the games still stay in step)", e);
            }
        }

        static double Seconds(Stopwatch w) => w.IsRunning ? w.Elapsed.TotalSeconds : -1;

        static CoopRules.ShipState Look(SimGameState sim)
        {
            var state = new CoopRules.ShipState();
            foreach (MechDef m in sim.ActiveMechs.Values.Concat(sim.ReadyingMechs.Values))
            {
                if (m == null || string.IsNullOrEmpty(m.GUID)) continue;
                string loadout = string.Join(",", (m.Inventory ?? new MechComponentRef[0])
                    .Select(c => c.ComponentDefID + "@" + c.MountedLocation).OrderBy(x => x, StringComparer.Ordinal).ToArray());
                state.Mechs[m.GUID] = (m.Name, loadout);
            }
            foreach (Pilot p in sim.PilotRoster)
            {
                if (p == null || string.IsNullOrEmpty(p.GUID)) continue;
                state.Pilots[p.GUID] = (p.Callsign, p.Gunnery + "/" + p.Piloting + "/" + p.Guts + "/" + p.Tactics);
            }
            foreach (string key in sim.GetAllInventoryStrings())
            {
                int count = sim.CompanyStats.GetValue<int>(key);
                if (count <= 0) continue;
                string name = ItemName(key);
                state.Items[name] = (state.Items.TryGetValue(name, out int c) ? c : 0) + count;
            }
            return state;
        }

        /// <summary>"Item.WeaponDef.Weapon_Laser_MediumLaser_0-STOCK" (or with ".DAMAGED") to "Laser MediumLaser".</summary>
        static string ItemName(string key)
        {
            string[] parts = key.Split('.');
            string id = parts.Length > 2 ? parts[2] : key;
            string[] bits = id.Split('_');
            return bits.Length >= 3 ? bits[1] + " " + bits[2] : id;
        }

        static void Toast(SimGameState sim, string line)
        {
            Log.Info("partner change: " + line);
            object room = Unity.Get(Unity.Get(sim, "RoomManager"), "ShipRoom");
            if (room != null) Unity.Call(room, "AddEventToast", new Localize.Text("{0}", line));
        }
    }

    [HarmonyPatch(typeof(CampaignRequestRouter), nameof(CampaignRequestRouter.Handle))]
    internal static class PartnerRequestPatch
    {
        static void Prefix(object sender, string payload, out string[] __state)
        {
            __state = null;
            try
            {
                string[] parts = payload?.Split('|');
                if (parts != null && parts.Length == 4 && parts[0] == "cmp5q") __state = PartnerChanges.BeforeRequest(sender, parts[2]);
            }
            catch (Exception e) { Log.Error("request watch failed", e); }
        }

        static void Postfix(string[] __state)
        {
            try { PartnerChanges.AfterRequest(__state); }
            catch (Exception e) { Log.Error("could not tell who changed the company", e); }
        }
    }

    [HarmonyPatch(typeof(CampaignSessionClient), nameof(CampaignSessionClient.SendRequest))]
    internal static class OwnRequestPatch
    {
        static void Prefix(string kind) => PartnerChanges.OwnRequested(kind);
    }
}
