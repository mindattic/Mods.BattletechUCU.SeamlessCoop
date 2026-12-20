using System;
using System.Collections.Generic;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using BattleTech.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// MechWarrior check-out in the Barracks (MOD7-T81; owner, 2026-12-16: a Mech, "pilot" or part being worked on is
    /// locked to the player editing it, and "if they change nothing they check in"). UCU checks Mechs out in the Mech Lab
    /// but MechWarriors had nothing: two players could train the same one and the later confirm met "their skills changed:
    /// look again". Here, as UCU's Mech Lab lock:
    /// - opening a MechWarrior's page (SGBarracksMWDetailPanel.SetPilot) checks them out to this player; another
    ///   MechWarrior, closing the page or leaving the ship checks them back in, with or without a change;
    /// - the host's game keeps the table (pilot id to holder), sends it to every guest as ccoop|pilots|v1| when it changes
    ///   and every 10 s, and drops a holder who left the session; a guest checks out and in with the mod's ship requests
    ///   pilot-out / pilot-in (no snapshot follows them);
    /// - anyone else's skill clicks, confirm, dismiss and customise on that MechWarrior are refused (a popup), and the host
    ///   refuses a guest's UCU Barracks request for them (UCU's refusal popup);
    /// - every Barracks roster slot of a MechWarrior someone else has out shows "P2 EDITING" (LockBadge on the slot's
    ///   own unavailable shade).
    /// </summary>
    internal static class PilotLocks
    {
        static readonly Dictionary<string, string> Table = new Dictionary<string, string>(StringComparer.Ordinal); // host
        static volatile Dictionary<string, string> _fromHost = new Dictionary<string, string>(StringComparer.Ordinal); // guest
        static CampaignSessionHost _session;
        static string _sent = "";
        static float _nextSend, _nextPrune, _nextBadges, _nextRetake, _closedSince = -1f;

        static SGBarracksMWDetailPanel _panel;
        static string _viewing; // the MechWarrior this player has open

        static readonly FieldInfo SlotShade = AccessTools.Field(typeof(SGBarracksRosterSlot), "UnavailableOverlay");
        static readonly FieldInfo SlotCallsign = AccessTools.Field(typeof(SGBarracksRosterSlot), "callsign");
        static readonly FieldInfo CurPilot = AccessTools.Field(typeof(SGBarracksMWDetailPanel), "curPilot");
        static readonly FieldInfo BasePilot = AccessTools.Field(typeof(SGBarracksAdvancementPanel), "basePilot");
        static readonly MethodInfo Refuse = AccessTools.Method(typeof(CampaignSessionHost), "RefuseRequest");
        static readonly List<SGBarracksRosterSlot> Slots = new List<SGBarracksRosterSlot>();
        static readonly LockBadge Badges = new LockBadge("the Barracks", "the slot's unavailable shade");

        internal static string IdOf(Pilot p) => p?.pilotDef?.Description?.Id;

        /// <summary>The MechWarrior on this player's open Barracks page, or null.</summary>
        internal static string ViewingCallsign(SimGameState sim)
        {
            if (_viewing == null || _panel == null || !_panel.gameObject.activeInHierarchy) return null;
            return PilotOf(_panel)?.Callsign ?? sim?.GetPilot(_viewing)?.Callsign;
        }

        static Dictionary<string, string> Current() => CampaignSessionHost.Active != null ? Table : _fromHost;

        internal static string HolderOf(string pilotId)
        {
            if (string.IsNullOrEmpty(pilotId)) return null;
            return Current().TryGetValue(pilotId, out string holder) ? holder : null;
        }

        /// <summary>Someone other than `me` has this MechWarrior out: the refusal text, else null.</summary>
        internal static string Blocked(Pilot p, string me)
        {
            string holder = HolderOf(IdOf(p));
            return CoopRules.ShowsLock(holder, me) ? CoopRules.PilotLockText(CoopMenu.NameOf(holder), p?.Callsign) : null;
        }

        // ---- host: the table

        /// <summary>Host: checks a MechWarrior out to `who` (dropping any other they had); the holder in the way, or null.</summary>
        internal static string HostCheckOut(string pilotId, string who)
        {
            if (string.IsNullOrEmpty(pilotId) || string.IsNullOrEmpty(who)) return null;
            if (Table.TryGetValue(pilotId, out string holder) && holder != who) return holder;
            ReleaseAll(who, pilotId);
            Table[pilotId] = who;
            _nextSend = 0f;
            Log.Info("MechWarrior " + pilotId + " checked out to " + CoopMenu.NameOf(who));
            return null;
        }

        internal static void HostCheckIn(string pilotId, string who)
        {
            if (pilotId != null && Table.TryGetValue(pilotId, out string holder) && holder == who)
            {
                Table.Remove(pilotId);
                _nextSend = 0f;
                Log.Info("MechWarrior " + pilotId + " checked in by " + CoopMenu.NameOf(who));
            }
        }

        static void ReleaseAll(string who, string except = null)
        {
            var mine = new List<string>();
            foreach (var row in Table) if (row.Value == who && row.Key != except) mine.Add(row.Key);
            foreach (string id in mine) Table.Remove(id);
            if (mine.Count > 0) _nextSend = 0f;
        }

        /// <summary>Host: a guest's pilot-out / pilot-in ship request (GuestShip.Apply).</summary>
        internal static bool Request(string playerId, string op, string[] f, out string reason)
        {
            reason = "";
            if (f.Length < 1 || string.IsNullOrEmpty(f[0]) || string.IsNullOrEmpty(playerId)) { reason = "malformed request"; return false; }
            if (op == "pilot-in") { HostCheckIn(f[0], playerId); return true; }
            string holder = HostCheckOut(f[0], playerId);
            if (holder == null) return true;
            reason = CoopRules.PilotLockText(CoopMenu.NameOf(holder), UnityGameInstance.BattleTechGame?.Simulation?.GetPilot(f[0])?.Callsign);
            return false;
        }

        /// <summary>Host: a guest's UCU Barracks request (levelup, dismiss, customize) for someone else's MechWarrior is refused.</summary>
        internal static bool GuestRequestAllowed(CampaignSessionHost host, NetworkSession session, string id, string args)
        {
            if (!CoopRules.TryReadPilotRequest(args, out string op, out string pilotId)) return true;
            string holder = HolderOf(pilotId);
            if (!CoopRules.ShowsLock(holder, session?.PlayerID)) return true;
            string text = CoopRules.PilotLockText(CoopMenu.NameOf(holder), UnityGameInstance.BattleTechGame?.Simulation?.GetPilot(pilotId)?.Callsign);
            Refuse?.Invoke(host, new object[] { session, id, text });
            Log.Info("refused " + CoopMenu.NameOf(session?.PlayerID) + "'s Barracks " + op + ": " + text);
            return false;
        }

        // ---- guest: the table from the host

        /// <summary>Guest (any thread): the host's table.</summary>
        internal static bool Receive(string payload)
        {
            Dictionary<string, string> table = CoopRules.DecodePilotLocks(payload);
            if (table == null) return false;
            _fromHost = table;
            return true;
        }

        // ---- both: what this player has open

        /// <summary>This player opened a MechWarrior's page (SetPilot): check the last one in, this one out.</summary>
        internal static void Viewing(SGBarracksMWDetailPanel panel, Pilot p)
        {
            _panel = panel;
            _closedSince = -1f;
            string id = IdOf(p);
            if (id == _viewing) return;
            if (_viewing != null) CheckIn(_viewing);
            _viewing = id;
            if (id != null) CheckOut(id);
        }

        static void CheckOut(string id)
        {
            if (CampaignSessionHost.Active != null) { HostCheckOut(id, ShipLocks.MyId()); return; }
            if (CampaignPermissions.IsClient) GuestShip.SendQuiet("pilot-out", id);
        }

        static void CheckIn(string id)
        {
            if (CampaignSessionHost.Active != null) { HostCheckIn(id, ShipLocks.MyId()); return; }
            if (CampaignPermissions.IsClient) GuestShip.SendQuiet("pilot-in", id);
        }

        internal static void Saw(SGBarracksRosterSlot slot)
        {
            if (slot != null && !Slots.Contains(slot)) Slots.Add(slot);
            _nextBadges = 0f;
        }

        /// <summary>Every frame (Invite.Tick).</summary>
        internal static void Tick(GameInstance game)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (!ReferenceEquals(host, _session)) { Table.Clear(); _session = host; _sent = ""; }
            if (host == null && !CampaignPermissions.IsClient && _fromHost.Count > 0) _fromHost = new Dictionary<string, string>(StringComparer.Ordinal);
            float now = Time.unscaledTime;
            bool onShip = game?.Simulation != null && game.Combat == null;

            // The page closed (or the ship was left) for a second: check in.
            bool open = onShip && _panel != null && _panel.gameObject.activeInHierarchy;
            if (_viewing != null && !open)
            {
                if (_closedSince < 0f) _closedSince = now;
                else if (now - _closedSince > 1f) { CheckIn(_viewing); _viewing = null; _closedSince = -1f; }
            }
            else _closedSince = -1f;

            // The MechWarrior on the page was dismissed: UCU refreshes the Barracks without a SetPilot, so check them in
            // here, or they stayed checked out (and in PARTY's "Barracks:") until another page was opened.
            if (_viewing != null && onShip && game.Simulation.GetPilot(_viewing) == null) { CheckIn(_viewing); _viewing = null; }

            // The MechWarrior on this player's open page came free (their holder moved on or left): take them now, so
            // nobody else can open them while this player is on their page.
            if (_viewing != null && open && now >= _nextRetake && HolderOf(_viewing) == null)
            {
                _nextRetake = now + 2f;
                CheckOut(_viewing);
            }

            if (host != null)
            {
                // A battle closes every Barracks page, and a guest's check-in sent as it starts is refused (the host is no
                // longer on the ship): free them all here, or they stay out through the battle and after (MOD7-T93).
                if (!CoopRules.MechWarriorsStayCheckedOut(onShip) && Table.Count > 0)
                {
                    Log.Info("MechWarriors checked in: a battle started (" + Table.Count + " were out)");
                    Table.Clear();
                }
                if (now >= _nextPrune)
                {
                    _nextPrune = now + 2f;
                    var present = new HashSet<string>(StringComparer.Ordinal) { ShipLocks.MyId() ?? "" };
                    foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) if (s?.PlayerID != null) present.Add(s.PlayerID);
                    var gone = new List<string>();
                    foreach (var row in Table) if (!present.Contains(row.Value)) gone.Add(row.Key);
                    foreach (string id in gone) { Log.Info("MechWarrior " + id + " checked in: " + CoopMenu.NameOf(Table[id]) + " left"); Table.Remove(id); }
                }
                string payload = CoopRules.EncodePilotLocks(Table);
                if (payload != _sent || now >= _nextSend)
                {
                    if (FixedLanceSplitPatch.ClientCount(host) > 0) foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, payload);
                    _sent = payload;
                    _nextSend = now + 10f;
                }
            }

            if (!onShip || now < _nextBadges) return;
            _nextBadges = now + 0.3f;
            Slots.RemoveAll(s => s == null);
            Badges.Forget();
            string me = ShipLocks.MyId();
            foreach (SGBarracksRosterSlot slot in Slots)
            {
                string holder = HolderOf(IdOf(slot.Pilot));
                Badges.Show(slot, SlotShade?.GetValue(slot) as GameObject, SlotCallsign?.GetValue(slot) as TMP_Text, CoopRules.ShowsLock(holder, me) ? holder : null);
            }
        }

        /// <summary>A click on someone else's MechWarrior: the popup and false.</summary>
        internal static bool Allow(Pilot p, string what)
        {
            string text = Blocked(p, ShipLocks.MyId());
            if (text == null) return true;
            Log.Info(what + " refused: " + text);
            CoopMenu.Show("MECHWARRIOR IN USE", text, ("OK", null));
            return false;
        }

        internal static Pilot PilotOf(SGBarracksMWDetailPanel panel) => CurPilot?.GetValue(panel) as Pilot;
        internal static Pilot PilotOf(SGBarracksAdvancementPanel panel) => BasePilot?.GetValue(panel) as Pilot;
    }

    /// <summary>Opening a MechWarrior's page checks them out.</summary>
    [HarmonyPatch(typeof(SGBarracksMWDetailPanel), nameof(SGBarracksMWDetailPanel.SetPilot))]
    internal static class PilotPagePatch
    {
        static void Postfix(SGBarracksMWDetailPanel __instance, Pilot p)
        {
            try { PilotLocks.Viewing(__instance, p); }
            catch (Exception e) { Log.Error("MechWarrior check-out failed; the page works as the game's", e); }
        }
    }

    /// <summary>Skill clicks, confirm, dismiss and customise on someone else's MechWarrior are refused.</summary>
    [HarmonyPatch]
    internal static class PilotEditPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SGBarracksMWDetailPanel), "OnPilotConfirmAccepted");
            yield return AccessTools.Method(typeof(SGBarracksMWDetailPanel), nameof(SGBarracksMWDetailPanel.OnDismissPiot));
            yield return AccessTools.Method(typeof(SGBarracksMWDetailPanel), nameof(SGBarracksMWDetailPanel.CustomizePilot));
            yield return AccessTools.Method(typeof(SGBarracksAdvancementPanel), "OnValueClick");
        }

        static bool Prefix(object __instance, MethodBase __originalMethod)
        {
            try
            {
                Pilot p = __instance is SGBarracksMWDetailPanel detail ? PilotLocks.PilotOf(detail)
                        : __instance is SGBarracksAdvancementPanel adv ? PilotLocks.PilotOf(adv) : null;
                return p == null || PilotLocks.Allow(p, __originalMethod.Name);
            }
            catch (Exception e) { Log.Error("MechWarrior check-out: couldn't check a click; the game's goes ahead", e); return true; }
        }
    }

    /// <summary>The host refuses a guest's UCU Barracks request for a MechWarrior someone else has out.</summary>
    [HarmonyPatch]
    internal static class PilotRequestPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Server.CampaignMechwarriorRequests"), "Handle");

        static bool Prefix(CampaignSessionHost host, NetworkSession session, string id, string args)
        {
            try { return PilotLocks.GuestRequestAllowed(host, session, id, args); }
            catch (Exception e) { Log.Error("MechWarrior check-out: couldn't check a guest's request; UCU's goes ahead", e); return true; }
        }
    }

    /// <summary>Every Barracks roster slot is watched for the badge.</summary>
    [HarmonyPatch(typeof(SGBarracksRosterSlot), nameof(SGBarracksRosterSlot.Refresh))]
    internal static class PilotRosterBadgePatch
    {
        static void Postfix(SGBarracksRosterSlot __instance)
        {
            try { PilotLocks.Saw(__instance); }
            catch (Exception e) { Log.Error("MechWarrior check-out: a roster slot couldn't be watched", e); }
        }
    }
}
