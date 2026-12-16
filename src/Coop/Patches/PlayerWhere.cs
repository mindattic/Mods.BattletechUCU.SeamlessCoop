using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BattleTech;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.UI;
using HBS;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Where everyone is on the ship (MOD7-T82; owner, 2026-12-16: "as much information as possible passing between the
    /// players so they can see what each other are doing"): each player's game sends the room it shows (the room manager's
    /// own location), the Mech it has open in the Mech Lab or the MechWarrior on its Barracks page, as ccoop|where|v1|
    /// (guests to the host, the host to everyone) when it changes and every 20 s; PARTY shows it under each player
    /// ("Mech Lab: Blackjack", "Barracks: Hawke", "Store"). Not in battle (PARTY shows the slots there).
    /// </summary>
    internal static class PlayerWhere
    {
        const float Refresh = 20f, Expire = 60f;
        static readonly ConcurrentQueue<KeyValuePair<string, string>> Inbox = new ConcurrentQueue<KeyValuePair<string, string>>();
        static readonly Dictionary<string, KeyValuePair<string, float>> Known = new Dictionary<string, KeyValuePair<string, float>>(StringComparer.Ordinal);
        static string _sent;
        static float _sentAt, _nextLook;
        static object _session;
        static bool _failed;

        /// <summary>Where a player is, or null (unknown, too old, or in battle).</summary>
        internal static string Of(string playerId)
        {
            if (playerId == null || !Known.TryGetValue(playerId, out var w)) return null;
            return Time.unscaledTime - w.Value > Expire ? null : w.Key;
        }

        /// <summary>Any thread: someone's location from the network.</summary>
        internal static bool Receive(string payload)
        {
            if (!CoopRules.DecodeWhere(payload, out string player, out string text)) return false;
            Inbox.Enqueue(new KeyValuePair<string, string>(player, text));
            return true;
        }

        /// <summary>Every frame (Invite.Tick).</summary>
        internal static void Tick(GameInstance game)
        {
            if (_failed) return;
            try
            {
                bool hosting = CampaignSessionHost.Active != null;
                object session = hosting ? (object)CampaignSessionHost.Active : CampaignSessionClient.Current;
                if (!ReferenceEquals(session, _session)) { Known.Clear(); _session = session; _sent = null; }
                while (Inbox.TryDequeue(out var w))
                {
                    Known[w.Key] = new KeyValuePair<string, float>(w.Value, Time.unscaledTime);
                    if (hosting) PlayerIntents.SendToEveryone(CoopRules.EncodeWhere(w.Key, w.Value)); // relay to the others
                }
                if (session == null || Time.unscaledTime < _nextLook) return;
                _nextLook = Time.unscaledTime + 0.5f;
                string me = CoopMenu.LocalId;
                string text = game?.Combat == null && game?.Simulation != null ? Describe(game.Simulation) : "";
                Known[me] = new KeyValuePair<string, float>(text, Time.unscaledTime);
                if (text == _sent && Time.unscaledTime - _sentAt < Refresh) return;
                PlayerIntents.SendToEveryone(CoopRules.EncodeWhere(me, text));
                _sent = text; _sentAt = Time.unscaledTime;
            }
            catch (Exception e) { _failed = true; Log.Error("where-players-are failed and is off for this session", e); }
        }

        /// <summary>This game's screen on the ship: the open Mech Lab's Mech, the Barracks page's MechWarrior, or the room.</summary>
        static string Describe(SimGameState sim)
        {
            UIManager ui = LazySingletonBehavior<UIManager>.HasInstance ? LazySingletonBehavior<UIManager>.Instance : null;
            MechLabPanel lab = ui?.GetFirstModule<MechLabPanel>();
            if (lab != null && lab.gameObject.activeInHierarchy)
                return CoopRules.WhereText("MECH_BAY", true, lab.activeMechDef?.Description?.UIName ?? lab.activeMechDef?.Description?.Name);
            string room = sim.CurRoomState.ToString();
            return CoopRules.WhereText(room, false, room == "BARRACKS" ? PilotLocks.ViewingCallsign(sim) : null);
        }
    }
}
