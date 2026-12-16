using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Models.Messages;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using BattleTech.Rendering;
using BattleTech.UI;
using HarmonyLib;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// What each player is preparing, shown to the others (owner, 2026-12-15, MOD7-T71): when a player picks an action for a
    /// Mech they control (move, sprint, jump, fire, brace, Precision Strike...), every other player sees a label in that
    /// player's colour just above the Mech's pilot portrait: "Prep: Move", "Prep: Strike" (CoopRules.IntentText;
    /// MOD7-T73: the game's portrait font, black outline, PortraitNames). Only changes are sent,
    /// refreshed every 20 s while one stands; a label not refreshed for 60 s, or whose Mech changed hands or died, goes.
    /// Guests send theirs to the host (UCU's campaign request channel, "ccoop|intent|"), the host to everyone.
    /// The local player's own movement circles take their seat colour (TintReticles).
    /// </summary>
    internal static class PlayerIntents
    {
        sealed class Intent { public string Owner, Text; public float Seen; }

        static readonly Dictionary<string, Intent> ByActor = new Dictionary<string, Intent>(); // main thread only
        static readonly ConcurrentQueue<string[]> Inbox = new ConcurrentQueue<string[]>();
        static readonly PropertyInfo ClientNetwork = AccessTools.Property(typeof(CampaignSessionClient), "Network");

        internal static CombatSelectionHandler Selection; // set by IntentSelectionPatch
        static string _sentActor, _sentText;
        static float _sentAt;
        const float Refresh = 20f, Expire = 60f;

        /// <summary>Any thread: an intent message from the network (the host's relay on a guest, a guest's on the host).</summary>
        internal static bool Receive(string payload)
        {
            string[] f = CoopRules.DecodeIntent(payload);
            if (f == null) return false;
            Inbox.Enqueue(f);
            return true;
        }

        /// <summary>Every frame (main thread).</summary>
        internal static void Tick(GameInstance game)
        {
            CombatGameState combat = game?.Combat;
            NetworkGameInstance net = combat?.NetworkGameInstance;
            if (combat == null || net == null || !net.IsCoopCombat)
            {
                if (ByActor.Count > 0 || _sentActor != null) { ByActor.Clear(); _sentActor = _sentText = null; }
                while (Inbox.TryDequeue(out _)) { }
                Selection = null;
                return;
            }
            bool hosting = CampaignSessionHost.Active != null;
            while (Inbox.TryDequeue(out string[] f))
            {
                Apply(f[0], f[1], f[2]);
                if (hosting) Relay(f[0], f[1], f[2]);
            }
            SendMine(combat, hosting);
            TintReticles(combat);
        }

        static void Apply(string owner, string actor, string text)
        {
            if (string.IsNullOrEmpty(text)) ByActor.Remove(actor);
            else ByActor[actor] = new Intent { Owner = owner, Text = text, Seen = Time.unscaledTime };
        }

        static void Relay(string owner, string actor, string text)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            string payload = CoopRules.EncodeIntent(owner, actor, text);
            if (host == null || payload == null) return;
            foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) CoopSync.Send(s, payload);
        }

        /// <summary>This player's selected Mech and action; sent when it changes and every 20 s while it stands.</summary>
        static void SendMine(CombatGameState combat, bool hosting)
        {
            string me = combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId;
            if (string.IsNullOrEmpty(me)) return;
            SelectionState state = Selection?.ActiveState;
            AbstractActor actor = state?.SelectedActor;
            string text = actor != null && MechOwnership.OwnerIdOf(combat, actor) == me ? CoopRules.IntentText(state.GetType().Name, ActionName(state)) : null;
            string guid = text != null ? actor.GUID : null;
            bool changed = guid != _sentActor || text != _sentText;
            if (!changed && (text == null || Time.unscaledTime - _sentAt < Refresh)) return;
            if (_sentActor != null && guid != _sentActor) Send(me, _sentActor, "", hosting); // the last Mech's label goes
            if (guid != null) Send(me, guid, text, hosting);
            _sentActor = guid; _sentText = text; _sentAt = Time.unscaledTime;
        }

        /// <summary>The game's own name for the ability behind a state (an artillery strike); null for the plain and morale
        /// buttons (move, fire, Precision Strike...), which have their own short words.</summary>
        static string ActionName(SelectionState state)
        {
            try
            {
                CombatHUDActionButton button = state.FromButton;
                if (button == null) return null;
                return button.Ability?.Def?.Description?.Name;
            }
            catch { return null; } // the fixed text stands
        }

        static void Send(string me, string actor, string text, bool hosting)
        {
            if (hosting) { Relay(me, actor, text); return; }
            string payload = CoopRules.EncodeIntent(me, actor, text);
            CampaignSessionClient client = CampaignSessionClient.Current;
            if (payload == null || client == null) return;
            ConnectionController link = (ClientNetwork?.GetValue(client, null) as NetworkGameInstance)?.ConnectionController;
            if (link == null || !link.IsConnected()) return;
            // As UCU's own guest requests go (CampaignSessionClient.SendRequest): the host's IntentHostPatch takes it.
            GameCommandNetworkMessage m = link.CreateMessage<GameCommandNetworkMessage>();
            m.MessageType = NetworkMessageType.CampaignSnapshotRequest;
            m.CommandRequest = NetworkCommand.RequestSettings;
            m.Payload = payload;
            link.SendMessage(m);
        }

        /// <summary>The label shown over an actor's portrait: another player's current intent, or null.</summary>
        internal static string LabelFor(CombatGameState combat, AbstractActor actor, out string owner)
        {
            owner = null;
            if (actor == null || !ByActor.TryGetValue(actor.GUID, out Intent i)) return null;
            string me = combat?.NetworkGameInstance?.CoopUnitMap?.LocalPlayerId;
            if (Time.unscaledTime - i.Seen > Expire || actor.IsDead || MechOwnership.OwnerIdOf(combat, actor) != i.Owner) { ByActor.Remove(actor.GUID); return null; }
            if (i.Owner == me) return null; // the others' plans only
            owner = i.Owner;
            return i.Text;
        }

        // ---- the local player's movement circles in their colour

        static readonly Dictionary<BTDecal, Material> Tinted = new Dictionary<BTDecal, Material>(); // decal -> our material
        static int _tintColour = -1;
        static CombatMovementReticle _tintedReticle;
        static bool _tintFailed;
        static bool _reported;
        static readonly Dictionary<MeshRenderer, Material> TintedMeshes = new Dictionary<MeshRenderer, Material>();

        /// <summary>The colour on m's tint property, keeping its alpha; 1 when it has one. report names what each part is.</summary>
        static int Tint(Material m, float[] rgb, string part, List<string> report)
        {
            foreach (string prop in new[] { "_Color", "_TintColor" })
                if (m.HasProperty(prop))
                {
                    Color was = m.GetColor(prop);
                    m.SetColor(prop, new Color(rgb[0], rgb[1], rgb[2], was.a));
                    if (!_reported) report.Add(part + " " + m.shader?.name + " " + prop);
                    return 1;
                }
            if (!_reported) report.Add(part + " " + m.shader?.name + " no tint");
            return 0;
        }

        static void TintReticles(CombatGameState combat)
        {
            if (_tintFailed) return;
            try
            {
                CombatMovementReticle reticle = CombatMovementReticle.Instance;
                if (reticle == null) return;
                string me = combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId;
                int colour = CoopMenu.ColourOf(me, Math.Max(0, Seats.NumberOf(me) - 1));
                if (reticle != _tintedReticle)
                {
                    foreach (Material old in Tinted.Values) if (old != null) UnityEngine.Object.Destroy(old);
                    foreach (Material old in TintedMeshes.Values) if (old != null) UnityEngine.Object.Destroy(old);
                    Tinted.Clear(); TintedMeshes.Clear(); _tintedReticle = reticle; _tintColour = -1;
                }
                if (colour == _tintColour) return;
                _tintColour = colour;
                float[] rgb = CoopRules.Rgb(colour);
                int tinted = 0;
                var report = new List<string>();
                foreach (GameObject part in new[] { reticle.StartReticle, reticle.EndReticle, reticle.HeightPreviewCircle })
                {
                    if (part == null) continue;
                    foreach (BTDecal decal in part.GetComponentsInChildren<BTDecal>(true))
                    {
                        if (!Tinted.TryGetValue(decal, out Material m) || m == null)
                        {
                            if (decal.DecalMaterial == null) continue;
                            m = new Material(decal.DecalMaterial) { name = decal.DecalMaterial.name + " (SeamlessCoop)" };
                            Tinted[decal] = m;
                            decal.DecalMaterial = m; // this reticle's own copy: nothing else shares it
                        }
                        tinted += Tint(m, rgb, decal.name, report);
                    }
                    // The circles drawn as meshes (the end circle's fill): their own material instance; the game only
                    // sets _RadialFill on them through a property block, which leaves the colour alone.
                    foreach (MeshRenderer mesh in part.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mesh == null || mesh.sharedMaterial == null) continue;
                        if (!TintedMeshes.TryGetValue(mesh, out Material m) || m == null) { m = mesh.material; TintedMeshes[mesh] = m; }
                        tinted += Tint(m, rgb, mesh.name, report);
                    }
                }
                if (!_reported) { _reported = true; Log.Info("movement circles: " + tinted + " parts take the player's colour (" + string.Join("; ", report.ToArray()) + ")"); }
            }
            catch (Exception e) { _tintFailed = true; Log.Error("movement circles keep the game's colour", e); }
        }
    }

    /// <summary>Keeps the battle's selection handler, so PlayerIntents can read what this player has picked.</summary>
    [HarmonyPatch(typeof(CombatSelectionHandler), "Init")]
    internal static class IntentSelectionPatch
    {
        static void Postfix(CombatSelectionHandler __instance) => PlayerIntents.Selection = __instance;
    }

    /// <summary>Host: a guest's "ccoop|" message (their intent) arrives on UCU's campaign request channel; UCU would treat
    /// it as a snapshot request.</summary>
    [HarmonyPatch(typeof(CampaignSnapshotRequestMessageHandler), nameof(CampaignSnapshotRequestMessageHandler.HandleMessage))]
    internal static class IntentHostPatch
    {
        static bool Prefix(NetworkMessage message)
        {
            try
            {
                string payload = (message as GameCommandNetworkMessage)?.Payload;
                if (payload == null || !payload.StartsWith(CoopRules.SyncPrefix, StringComparison.Ordinal)) return true;
                PlayerIntents.Receive(payload);
                return false; // ours (anything else under the prefix is from a newer mod: dropped, never a snapshot)
            }
            catch (Exception e) { Log.Error("guest co-op message check failed; UCU handles it", e); return true; }
        }
    }
}
