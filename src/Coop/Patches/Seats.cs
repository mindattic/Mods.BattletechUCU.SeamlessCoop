using System;
using System.Collections.Generic;
using System.Linq;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Players 1-4. Player 1 is the host; Players 2-4 sit in the seats CoopRules.SeatBook gives them the first time
    /// they connect, and keep them for as long as this game runs (through loads, missions and the main menu), so the
    /// lance plan, colours and Mechs follow the same person. The host's book goes to every guest ("ccoop|seats|").
    /// </summary>
    internal static class Seats
    {
        internal static readonly CoopRules.SeatBook Book = new CoopRules.SeatBook();

        static readonly System.Reflection.PropertyInfo HostIdProp = HarmonyLib.AccessTools.Property(typeof(CampaignSessionHost), "CMP11HostId");

        /// <summary>The id UCU's session uses for the host (CampaignSessionHost.CMP11HostId, internal: read by name).</summary>
        internal static string HostSessionId(CampaignSessionHost host) => host == null ? null : HostIdProp?.GetValue(host, null) as string;
        static string _lastSent;

        /// <summary>Host: seat whoever is connected now (or the pretend players when alone); tells the guests when it changed.</summary>
        internal static string[] Current(CampaignSessionHost host)
        {
            List<string> ids = host == null ? new List<string>() : FixedLanceSplitPatch.Clients(host).Select(c => c?.PlayerID).Where(id => !string.IsNullOrEmpty(id) && id != CoopMenu.LocalId).ToList();
            string[] seats = CoopRules.SplitSeats(Book, ids, false, null);
            if (host != null && ids.Count > 0) Broadcast(host);
            return seats;
        }

        /// <summary>Host: send the seat book to every guest if it changed since last time (or to everyone when forced).</summary>
        internal static void Broadcast(CampaignSessionHost host, bool force = false)
        {
            try
            {
                string payload = CoopRules.EncodeSeats(Book.All());
                if (!force && payload == _lastSent) return;
                _lastSent = payload;
                foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, payload);
                CoopMenu.PlayersChanged();
                Log.Info("players: " + Describe());
            }
            catch (Exception e) { Log.Error("could not send the seats", e); }
        }

        static string _countKey;

        /// <summary>
        /// Host, once a second (Invite.Tick): when the party's seats change (a new player takes a seat, or the host moves one),
        /// the lance plan (who controls slots M1-M4) is dealt by how many seats there are (CoopRules.CountPlan). Seats are
        /// kept through drops, so a drop or rejoin keeps the host's own arrangement. Setting SplitByPlayers.
        /// </summary>
        internal static void TickCountPlan()
        {
            try
            {
                ForgetOnNewRole();
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (!CoopCore.Settings.SplitByPlayers) { _countKey = null; return; }
                // The session closing (the host's MAIN MENU ends it) keeps the key: hosting again with the same seats deals
                // nothing, so the host's arrangement survives the guests rejoining (MOD7-T91). A new role forgets it.
                if (host == null) return;
                var here = new List<int> { 1 };
                // The seats the party has, kept through drops (played 2026-12-12: P2 dropped mid-battle, the lance was dealt
                // to P1, and on rejoin dealt again, losing the host's own arrangement). A drop or a rejoin deals nothing;
                // a new player taking a seat (or a seat move) deals again. An away player's Mechs wait for them.
                foreach (var kv in Book.All()) if (kv.Value >= 2 && kv.Key != CoopMenu.LocalId) here.Add(kv.Value);
                string key = string.Join(",", here.Distinct().OrderBy(n => n).Select(n => n.ToString()).ToArray());
                if (key == _countKey) return;
                bool first = _countKey == null;
                _countKey = key;
                if (first && here.Count == 1) return; // hosting alone at the start: every Mech is P1's
                // Owner, 2026-12-12: the PLAYERS slot plan decides who controls which Mech; it is dealt by count.
                CoopMenu.SetPlan(CoopRules.CountPlan(here), "seats: P" + key.Replace(",", ", P"));
            }
            catch (Exception e) { Log.Error("could not deal the lance by the players here", e); }
        }

        static int _lastRole; // 1 host, 2 guest: the last session role this game had

        /// <summary>
        /// A game that was a guest and now hosts (or the other way) starts with no seats and the default plan: the old
        /// host's seat book (with this game's own id in seat 2) dealt a phantom P2 and pushed the first friend to P3.
        /// Seats still survive drops and the party following the host through loads and the main menu (same role).
        /// </summary>
        static void ForgetOnNewRole()
        {
            int role = CampaignSessionHost.Active != null ? 1 : CampaignPermissions.IsClient ? 2 : 0;
            if (role == 0 || role == _lastRole) return;
            if (_lastRole != 0)
            {
                Book.Clear();
                _countKey = null;
                _lastSent = null;
                LanceSplit.UseDefaults(CoopCore.Settings.NewPlayersSpectate);
                CoopMenu.ForgetColours();
                Log.Info("seats forgotten: this game is now " + (role == 1 ? "the host" : "a guest"));
            }
            _lastRole = role;
        }

        /// <summary>Host: the player ids connected now (the host not included).</summary>
        internal static List<string> ConnectedIds()
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            return host == null ? new List<string>()
                : FixedLanceSplitPatch.Clients(host).Select(c => c?.PlayerID).Where(id => !string.IsNullOrEmpty(id) && id != CoopMenu.LocalId).Distinct().ToList();
        }

        static bool _handOffLogged;
        static readonly System.Reflection.MethodInfo HandOffInProgressMethod =
            HarmonyLib.AccessTools.Method(typeof(CampaignSessionHost), "HandOffInProgress");

        /// <summary>
        /// Host, in battle: the players connected and in the battle now, without those UCU is still bringing in (a mid-battle
        /// join or rejoin, queued or loading: CampaignSessionHost.HandOffInProgress). UCU gives a rejoiner their Mechs itself
        /// when they arrive (RestoreRejoinSlots); handing one over earlier deadlocks the battle (played 2026-12-12: the next
        /// Mech was the loading player's, so no turn could end and UCU's rejoin, which waits for a turn to end, never came).
        /// </summary>
        internal static List<string> InBattleIds()
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host == null) return new List<string>();
            var ids = new List<string>();
            foreach (var c in FixedLanceSplitPatch.Clients(host))
            {
                string id = c?.PlayerID;
                if (string.IsNullOrEmpty(id) || id == CoopMenu.LocalId || ids.Contains(id)) continue;
                bool arriving;
                try { arriving = HandOffInProgressMethod != null && (bool)HandOffInProgressMethod.Invoke(host, new object[] { c }); }
                catch (Exception e)
                {
                    arriving = true; // unknown: never hand a Mech to a player who may still be loading (the deadlock above)
                    if (!_handOffLogged) { _handOffLogged = true; Log.Error("could not ask UCU whether a player is still arriving", e); }
                }
                if (!arriving) ids.Add(id);
            }
            return ids;
        }

        /// <summary>
        /// Host, PLAYERS: put a friend in seat 2-4 (swapping with whoever is connected there). They take that
        /// seat's colour and Mechs at once: the lance screen re-applies the plan every push, and in battle BattleSeats
        /// hands the Mechs over between Mech turns. Everyone is sent the new seats.
        /// </summary>
        internal static bool Move(string id, int seat)
        {
            try
            {
                CampaignSessionHost host = CampaignSessionHost.Active;
                if (host == null || CampaignPermissions.IsClient) return false;
                if (!Book.Move(id, seat, ConnectedIds())) return false;
                Log.Info("seats: " + CoopMenu.NameOf(id) + " moved to Player " + seat + " (" + Describe() + ")");
                Broadcast(host, force: true);
                return true;
            }
            catch (Exception e) { Log.Error("could not move a player to another seat", e); return false; }
        }

        /// <summary>A player's number, 1-4 (1 = the host), or 0 if they have no seat (a 5th player, or unknown).</summary>
        internal static int NumberOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            bool p1IsMe = CampaignSessionHost.Active != null || !CampaignPermissions.IsClient; // as IdOf: at the main menu too
            if (p1IsMe ? id == CoopMenu.LocalId : id == CoopMenu.KnownHostId) return 1;
            return Book.SeatOf(id);
        }

        /// <summary>The player id in seat n (1-4), or null.</summary>
        internal static string IdOf(int number)
        {
            if (number == 1) return CampaignSessionHost.Active != null || !CampaignPermissions.IsClient ? CoopMenu.LocalId : CoopMenu.KnownHostId;
            return Book.All().Where(kv => kv.Value == number).Select(kv => kv.Key).FirstOrDefault();
        }

        static string Describe() =>
            string.Join(", ", Book.All().OrderBy(kv => kv.Value).Select(kv => "Player " + kv.Value + " = " + kv.Key).ToArray());
    }
}
