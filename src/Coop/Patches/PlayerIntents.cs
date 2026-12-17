using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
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
    /// The local player's own movement circles take their seat colour (TintReticles). While a player picks a spot to move
    /// to, the others see one copy of the game's movement dot there, in that player's colour, pulsing (MOD7-T78, "ccoop|aim|").
    /// While a player aims an action at a combatant (Attack, Precision Strike, Sensor Lock, a single-target ability), or at
    /// their own Mech (Brace, Vigilance, Coolant Vent, an instant ability), the others see a pulsing aim marker on it in that
    /// player's colour (MOD7-T85, "ccoop|target|", DrawTargets).
    /// </summary>
    internal static class PlayerIntents
    {
        sealed class Intent { public string Owner, Text; public float Seen; }

        static readonly Dictionary<string, Intent> ByActor = new Dictionary<string, Intent>(); // main thread only
        static readonly ConcurrentQueue<string[]> Inbox = new ConcurrentQueue<string[]>();
        static readonly ConcurrentQueue<KeyValuePair<string, int>> ColourInbox = new ConcurrentQueue<KeyValuePair<string, int>>();
        static readonly PropertyInfo ClientNetwork = AccessTools.Property(typeof(CampaignSessionClient), "Network");

        internal static CombatSelectionHandler Selection; // set by IntentSelectionPatch
        static string _sentActor, _sentText;
        static float _sentAt;
        const float Refresh = 20f, Expire = 60f;

        /// <summary>Any thread: an intent message from the network (the host's relay on a guest, a guest's on the host).</summary>
        internal static bool Receive(string payload)
        {
            if (PlayerWhere.Receive(payload)) return true;
            if (ConversationPicks.Receive(payload)) return true;
            if (VideoSkip.Receive(payload)) return true;
            if (CoopRules.DecodeColourPick(payload, out string picker, out int colour))
            {
                ColourInbox.Enqueue(new KeyValuePair<string, int>(picker, colour));
                return true;
            }
            string[] target = CoopRules.DecodeTarget(payload);
            if (target != null) { TargetInbox.Enqueue(target); return true; }
            if (CoopRules.DecodeAim(payload, out string player, out string actor, out float[] spot))
            {
                AimInbox.Enqueue(new Aim { Owner = player, Actor = actor, Spot = spot });
                return true;
            }
            string[] f = CoopRules.DecodeIntent(payload);
            if (f == null) return false;
            Inbox.Enqueue(f);
            return true;
        }

        /// <summary>Every frame (main thread).</summary>
        internal static void Tick(GameInstance game)
        {
            // A guest's colour pick (OPTIONS > YOUR COLOUR), on the ship or in battle: the host keeps it and tells everyone.
            while (ColourInbox.TryDequeue(out KeyValuePair<string, int> pick))
                if (CampaignSessionHost.Active != null && Seats.NumberOf(pick.Key) > 0 && !CoopMenu.SetSeatColour(Seats.NumberOf(pick.Key), pick.Value, CoopMenu.NameOf(pick.Key)))
                    Log.Info(CoopMenu.NameOf(pick.Key) + " asked for a colour another player has");
            CombatGameState combat = game?.Combat;
            NetworkGameInstance net = combat?.NetworkGameInstance;
            if (combat == null || net == null || !net.IsCoopCombat)
            {
                if (ByActor.Count > 0 || _sentActor != null) { ByActor.Clear(); _sentActor = _sentText = null; }
                while (Inbox.TryDequeue(out _)) { }
                while (AimInbox.TryDequeue(out _)) { }
                while (TargetInbox.TryDequeue(out _)) { }
                Targets.Clear(); _targetActor = _targetSent = null;
                ClearMarks();
                _aimActor = null;
                Selection = null;
                ForgetTints();
                PortraitNames.Forget();
                return;
            }
            bool hosting = CampaignSessionHost.Active != null;
            while (Inbox.TryDequeue(out string[] f))
            {
                Apply(f[0], f[1], f[2]);
                if (hosting) Relay(f[0], f[1], f[2]);
            }
            while (AimInbox.TryDequeue(out Aim a))
            {
                ShowMark(combat, a);
                if (hosting) Forward(CoopRules.EncodeAim(a.Owner, a.Actor, a.Spot));
            }
            while (TargetInbox.TryDequeue(out string[] t))
            {
                ShowTarget(combat, t[0], t[1], t[2]);
                if (hosting) Forward(CoopRules.EncodeTarget(t[0], t[1], t[2]));
            }
            SendMine(combat, hosting);
            SendMyAim(combat, hosting);
            SendMyTarget(combat, hosting);
            KeepMarks(combat);
            TintReticles(combat);
        }

        static void Apply(string owner, string actor, string text)
        {
            if (string.IsNullOrEmpty(text)) ByActor.Remove(actor);
            else ByActor[actor] = new Intent { Owner = owner, Text = text, Seen = Time.unscaledTime };
        }

        static void Relay(string owner, string actor, string text) => Forward(CoopRules.EncodeIntent(owner, actor, text));

        /// <summary>Host: a co-op message to every guest.</summary>
        static void Forward(string payload)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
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
            string text = CanPlan(combat, actor, me) ? CoopRules.IntentText(state.GetType().Name, ActionName(state)) : null;
            string guid = text != null ? actor.GUID : null;
            bool changed = guid != _sentActor || text != _sentText;
            if (!changed && (text == null || Time.unscaledTime - _sentAt < Refresh)) return;
            if (_sentActor != null && guid != _sentActor) Send(me, _sentActor, "", hosting); // the last Mech's label goes
            if (guid != null) Send(me, guid, text, hosting);
            _sentActor = guid; _sentText = text; _sentAt = Time.unscaledTime;
        }

        /// <summary>This player's Mech that can still act this phase (CoopRules.CanPlanWith).</summary>
        internal static bool CanPlan(CombatGameState combat, AbstractActor actor, string me) =>
            actor != null && !string.IsNullOrEmpty(me) &&
            CoopRules.CanPlanWith(MechOwnership.OwnerIdOf(combat, actor) == me, actor.HasActivatedThisRound, actor.IsAvailableThisPhase);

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

        static void Send(string me, string actor, string text, bool hosting) => SendPayload(CoopRules.EncodeIntent(me, actor, text), hosting);

        /// <summary>A guest's message to the host, or the host's to every guest.</summary>
        internal static void SendToEveryone(string payload) => SendPayload(payload, CampaignSessionHost.Active != null);

        /// <summary>This player's message to everyone: the host sends it to every guest; a guest to the host, who relays it.</summary>
        static void SendPayload(string payload, bool hosting)
        {
            if (hosting) { Forward(payload); return; }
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

        // ---- where each other player is about to move (MOD7-T78; owner, 2026-12-15: "instead of shapes just draw a 'move'
        // icon like all the dots, but just one for each player and show it in their color so you see it movign around but you
        // dont see all the lines or other dots"; "same with sprint and jump"; "have it 'pulse' a little to draw attention"):
        // one copy of the game's own movement dot at their chosen spot, in their colour, gently pulsing

        sealed class Aim { public string Owner, Actor; public float[] Spot; }
        sealed class Mark { public Vector3 At; public string Owner; public int Colour = -1; public float Seen; public bool Shown; }

        static readonly ConcurrentQueue<Aim> AimInbox = new ConcurrentQueue<Aim>();
        static readonly Dictionary<string, Mark> Marks = new Dictionary<string, Mark>(); // actor guid -> mark
        static readonly Dictionary<int, KeyValuePair<Mesh, Material>> DotLooks = new Dictionary<int, KeyValuePair<Mesh, Material>>(); // colour -> the dot in it
        static string _aimActor;
        static Vector3 _aimPos;
        static float _aimFacing, _aimAt;
        static bool _marksFailed;
        static GameObject _dotSource;
        const float DotScale = 1.6f, Pulse = 0.25f, PulseSeconds = 1.1f;

        /// <summary>While this player picks a spot (move, sprint, jump, reverse) for a Mech they control: where the game's
        /// end reticle stands, sent on change; cleared when they stop picking.</summary>
        static void SendMyAim(CombatGameState combat, bool hosting)
        {
            string me = combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId;
            if (string.IsNullOrEmpty(me)) return;
            SelectionState state = Selection?.ActiveState;
            AbstractActor actor = state?.SelectedActor;
            GameObject end = CombatMovementReticle.Instance?.EndReticle;
            // Only from the game in front: an unfocused game's reticle follows a mouse meant for another window (two copies on
            // one PC: the host's blue dot trailed the orange player's own pick, owner 2026-12-16, MOD7-T85).
            bool picking = Application.isFocused && end != null && end.activeInHierarchy && CanPlan(combat, actor, me) && CoopRules.PicksASpot(state.GetType().Name);
            if (!picking)
            {
                if (_aimActor != null) { SendPayload(CoopRules.EncodeAim(me, _aimActor, null), hosting); _aimActor = null; }
                return;
            }
            Vector3 pos = end.transform.position;
            float facing = end.transform.eulerAngles.y;
            if (_aimActor != null && _aimActor != actor.GUID) SendPayload(CoopRules.EncodeAim(me, _aimActor, null), hosting);
            bool fresh = _aimActor != actor.GUID;
            if (!fresh && !CoopRules.ShouldSendAim(Vector3.Distance(pos, _aimPos), Mathf.DeltaAngle(_aimFacing, facing), Time.unscaledTime - _aimAt)) return;
            SendPayload(CoopRules.EncodeAim(me, actor.GUID, new[] { pos.x, pos.y, pos.z, facing }), hosting);
            _aimActor = actor.GUID; _aimPos = pos; _aimFacing = facing; _aimAt = Time.unscaledTime;
        }

        /// <summary>Another player's spot: their dot moves there, or goes when they stop picking.</summary>
        static void ShowMark(CombatGameState combat, Aim a)
        {
            string me = combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId;
            Marks.TryGetValue(a.Actor, out Mark mark);
            if (a.Spot == null || a.Owner == me)
            {
                if (mark != null) mark.Shown = false;
                return;
            }
            if (mark == null) { Marks[a.Actor] = mark = new Mark(); Log.Info("move dots: " + CoopMenu.NameOf(a.Owner) + " is picking a spot"); }
            mark.At = new Vector3(a.Spot[0], a.Spot[1], a.Spot[2]);
            mark.Owner = a.Owner;
            mark.Colour = CoopMenu.ColourOf(a.Owner, Math.Max(0, Seats.NumberOf(a.Owner) - 1));
            mark.Seen = Time.unscaledTime;
            mark.Shown = true;
        }

        /// <summary>A dot not refreshed for 12 s, or whose Mech died or changed hands, goes.</summary>
        static void KeepMarks(CombatGameState combat)
        {
            foreach (var kv in Marks)
            {
                Mark m = kv.Value;
                if (!m.Shown) continue;
                AbstractActor actor = combat.FindActorByGUID(kv.Key);
                if (Time.unscaledTime - m.Seen > 12f || actor == null || actor.IsDead || MechOwnership.OwnerIdOf(combat, actor) != m.Owner)
                    m.Shown = false;
            }
        }

        static void ClearMarks()
        {
            Marks.Clear();
            if (_dotSource != null) { UnityEngine.Object.Destroy(_dotSource); _dotSource = null; }
            foreach (KeyValuePair<Mesh, Material> look in DotLooks.Values)
            {
                if (look.Key != null) UnityEngine.Object.Destroy(look.Key);
                if (look.Value != null) UnityEngine.Object.Destroy(look.Value);
            }
            DotLooks.Clear();
        }

        /// <summary>
        /// Called inside the game's UI pass (MoveDotDrawPatch), right after it draws its own movement dots and before its
        /// outline filter: each shown dot, as the game's normal dot (its mesh and material, UIMovementDot index 0), in its
        /// player's colour (a copy of the mesh with that vertex colour, a copy of the material with that tint), laid flat as
        /// the game lays its dots, gently pulsing.
        /// </summary>
        internal static bool DotsDrawnThisPass;

        /// <summary>UCU 3.x: DrawDots once per UI pass (MoveDotDrawUcu3Patch).</summary>
        internal static void DrawDotsOncePerPass(UnityEngine.Rendering.CommandBuffer buffer)
        {
            if (DotsDrawnThisPass) return;
            DotsDrawnThisPass = true;
            DrawDots(buffer);
        }

        internal static void DrawDots(UnityEngine.Rendering.CommandBuffer buffer)
        {
            if (_marksFailed || buffer == null || Marks.Count == 0) return;
            try
            {
                // The normal dot's mesh and material: the game's cache (UIMovementDot fills it once this player's own path
                // dots have shown), else a hidden live copy of the reticle's dot (its SVG renderer builds the mesh only on a
                // live object; the template is inactive), kept out of the game's batch and not drawn itself.
                GameObject template = CombatMovementReticle.Instance?.movementDotTemplate;
                if (template == null) return;
                Mesh mesh = BattleTech.Rendering.UI.UIMovementDot.GetMesh(0);
                Material material = BattleTech.Rendering.UI.UIMovementDot.GetMaterial(0);
                if (mesh == null || material == null)
                {
                    if (_dotSource == null)
                    {
                        _dotSource = UnityEngine.Object.Instantiate(template);
                        _dotSource.name = "SeamlessCoopDotSource";
                        foreach (BattleTech.Rendering.UI.UIMovementDot batched in _dotSource.GetComponentsInChildren<BattleTech.Rendering.UI.UIMovementDot>(true))
                            UnityEngine.Object.DestroyImmediate(batched);
                        _dotSource.SetActive(true);
                    }
                    MeshRenderer r = _dotSource.GetComponent<MeshRenderer>();
                    if (r != null) r.enabled = false;
                    mesh = _dotSource.GetComponent<MeshFilter>()?.sharedMesh;
                    material = r != null ? r.sharedMaterial : null;
                    if (mesh == null || material == null) return; // built next frame
                }
                float pulse = 1f + Pulse * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / PulseSeconds);
                Vector3 size = template.transform.localScale * DotScale * pulse;
                Quaternion flat = Quaternion.Euler(90f, 0f, 0f); // as MovementDotMgr lays them
                foreach (Mark m in Marks.Values)
                {
                    if (!m.Shown) continue;
                    if (!DotLooks.TryGetValue(m.Colour, out KeyValuePair<Mesh, Material> look) || look.Key == null || look.Value == null)
                    {
                        float[] rgb = CoopRules.Rgb(m.Colour);
                        var tint = new Color(rgb[0], rgb[1], rgb[2], 1f);
                        Mesh copy = UnityEngine.Object.Instantiate(mesh);
                        Color[] was = copy.colors;
                        var now = new Color[copy.vertexCount];
                        for (int i = 0; i < now.Length; i++) now[i] = new Color(tint.r, tint.g, tint.b, i < was.Length ? was[i].a : 1f);
                        copy.colors = now;
                        var mat = new Material(material);
                        var report = new List<string>();
                        Tint(mat, rgb, "dot", report);
                        DotLooks[m.Colour] = look = new KeyValuePair<Mesh, Material>(copy, mat);
                        Log.Info("move dots: a dot in " + CoopRules.ColourNames[m.Colour] + " (shader " + material.shader?.name + ", vertex colours " + was.Length + ")");
                    }
                    buffer.DrawMesh(look.Key, Matrix4x4.TRS(m.At, flat, size), look.Value, 0, 0);
                }
            }
            catch (Exception e) { _marksFailed = true; Log.Error("move dots turned off: others' planned spots aren't shown", e); }
        }

        // ---- what each other player is aiming at (MOD7-T85; owner, 2026-12-16: "draw a pulsing aim icon at the enemy a player
        // is targeting in the Attack or Precision Strike phase"; "self targets should also be drawn on themselves ... other
        // players see these effects in their team color"): one marker on the combatant, in their colour, pulsing as the dot

        sealed class TargetMark { public string Owner, Target; public float Seen; }

        static readonly ConcurrentQueue<string[]> TargetInbox = new ConcurrentQueue<string[]>();
        static readonly Dictionary<string, TargetMark> Targets = new Dictionary<string, TargetMark>(); // actor guid -> its target
        static string _targetActor, _targetSent;
        static float _targetAt;
        static Texture2D _aimTexture;
        static bool _targetsFailed;

        /// <summary>This player's selected Mech's target (the picked combatant, or the Mech itself for a self action), sent on
        /// change and every 5 s while it stands; cleared when there is none.</summary>
        static void SendMyTarget(CombatGameState combat, bool hosting)
        {
            string me = combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId;
            if (string.IsNullOrEmpty(me)) return;
            SelectionState state = Selection?.ActiveState;
            AbstractActor actor = state?.SelectedActor;
            string target = null;
            if (CanPlan(combat, actor, me))
            {
                string kind = CoopRules.TargetOf(state.GetType().Name);
                if (kind == "self") target = actor.GUID;
                else if (kind == "target") target = state.TargetedCombatant?.GUID;
            }
            string guid = target != null ? actor.GUID : null;
            if (guid == _targetActor && target == _targetSent && (target == null || Time.unscaledTime - _targetAt < 5f)) return;
            if (_targetActor != null && guid != _targetActor) SendPayload(CoopRules.EncodeTarget(me, _targetActor, ""), hosting);
            if (guid != null) SendPayload(CoopRules.EncodeTarget(me, guid, target), hosting);
            _targetActor = guid; _targetSent = target; _targetAt = Time.unscaledTime;
        }

        static void ShowTarget(CombatGameState combat, string owner, string actor, string target)
        {
            if (string.IsNullOrEmpty(target)) { Targets.Remove(actor); return; }
            if (owner == combat.NetworkGameInstance.CoopUnitMap?.LocalPlayerId) return; // the others' plans only
            if (!Targets.ContainsKey(actor)) Log.Info("aim markers: " + CoopMenu.NameOf(owner) + " is aiming " + (actor == target ? "at their own Mech" : "at a target"));
            Targets[actor] = new TargetMark { Owner = owner, Target = target, Seen = Time.unscaledTime };
        }

        /// <summary>The marker: a white ring and four ticks on a black edge, tinted with the player's colour when drawn.</summary>
        static Texture2D AimTexture
        {
            get
            {
                if (_aimTexture != null) return _aimTexture;
                const int size = 96;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SeamlessCoopAim", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        CoopRules.AimMarkCoverage(x, y, size, out float fill, out float outline);
                        byte white = (byte)Mathf.RoundToInt(outline > 0f ? 255f * Mathf.Clamp01(fill / outline) : 0f);
                        px[(size - 1 - y) * size + x] = new Color32(white, white, white, (byte)Mathf.RoundToInt(outline * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return _aimTexture = tex;
            }
        }

        /// <summary>In the mod's OnGUI pass (CornerButton), on repaint: each other player's marker over its combatant, pulsing
        /// as the move dots do; two players on one combatant get nested markers, never one over the other.</summary>
        internal static void DrawTargets()
        {
            if (_targetsFailed || Targets.Count == 0 || Event.current.type != EventType.Repaint) return;
            try
            {
                CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
                Camera cam = CameraControl.Instance?.GetMainCamera() ?? Camera.main; // the battle camera isn't tagged MainCamera
                if (combat == null || cam == null) return;
                var onTarget = new Dictionary<string, int>();
                Matrix4x4 matrix = GUI.matrix;
                Color colour = GUI.color;
                GUI.matrix = Matrix4x4.identity;
                try
                {
                float pulse = 1f + Pulse * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / PulseSeconds);
                foreach (var kv in Targets.OrderBy(k => k.Value.Owner, StringComparer.Ordinal).ToList())
                {
                    TargetMark t = kv.Value;
                    AbstractActor actor = combat.FindActorByGUID(kv.Key);
                    ICombatant on = combat.FindCombatantByGUID(t.Target);
                    if (Time.unscaledTime - t.Seen > 12f || actor == null || actor.IsDead || MechOwnership.OwnerIdOf(combat, actor) != t.Owner || on == null || on.IsDead)
                    {
                        Targets.Remove(kv.Key);
                        continue;
                    }
                    Vector3 sp = cam.WorldToScreenPoint(on.TargetPosition);
                    if (sp.z <= 0f) continue; // behind the camera
                    onTarget.TryGetValue(t.Target, out int nth);
                    onTarget[t.Target] = nth + 1;
                    float side = Mathf.Clamp(Screen.height * 0.07f, 40f, 110f) * (1f + 0.4f * nth) * pulse;
                    float[] rgb = CoopRules.Rgb(CoopMenu.ColourOf(t.Owner, Math.Max(0, Seats.NumberOf(t.Owner) - 1)));
                    GUI.color = new Color(rgb[0], rgb[1], rgb[2], 1f);
                    GUI.DrawTexture(new Rect(sp.x - side / 2f, Screen.height - sp.y - side / 2f, side, side), AimTexture, ScaleMode.ScaleToFit, true);
                }
                }
                finally { GUI.color = colour; GUI.matrix = matrix; } // restored after an error too: the rest of the frame draws at its own scale
            }
            catch (Exception e) { _targetsFailed = true; Log.Error("aim markers turned off: others' targets aren't shown", e); }
        }

        // ---- the local player's movement circles in their colour

        static readonly Dictionary<BTDecal, Material> Tinted = new Dictionary<BTDecal, Material>(); // decal -> our material
        static int _tintColour = -1;
        static CombatMovementReticle _tintedReticle;

        /// <summary>Out of a co-op battle: the tinted materials go, and the battle's reticle and meshes aren't held into the
        /// next session (they were, until the next battle's reticle differed).</summary>
        static void ForgetTints()
        {
            if (_tintedReticle == null && Tinted.Count == 0 && TintedMeshes.Count == 0) return;
            foreach (Material old in Tinted.Values) if (old != null) UnityEngine.Object.Destroy(old);
            foreach (Material old in TintedMeshes.Values) if (old != null) UnityEngine.Object.Destroy(old);
            Tinted.Clear(); TintedMeshes.Clear(); _tintedReticle = null; _tintColour = -1;
        }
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

    /// <summary>
    /// The others' move dots go into the game's own UI pass (UCU 2.x: ElementManager.RefreshCommandBufferInt draws the
    /// movement dots into a temporary target, then its outline filter blits it to the screen): one call, PlayerIntents.DrawDots,
    /// right after the last of the game's dot draws (the last DrawMeshInstanced), so the dots are drawn and outlined as the
    /// game's own. UCU 3.x moved that pass into ElementManager.RecordCommands(cmd, ...), which draws into its cmd argument:
    /// MoveDotDrawUcu3Patch (MOD7-T99).
    /// </summary>
    [ForUcu(2)]
    [HarmonyPatch(typeof(BattleTech.Rendering.UI.ElementManager), "RefreshCommandBufferInt")]
    internal static class MoveDotDrawPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            AfterLastDotDraw(instructions, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(BattleTech.Rendering.UI.ElementManager), "_uiCommandBuffer")),
            });

        /// <summary>Inserts loadBuffer + PlayerIntents.DrawDots(buffer) after the last CommandBuffer.DrawMeshInstanced.</summary>
        internal static IEnumerable<CodeInstruction> AfterLastDotDraw(IEnumerable<CodeInstruction> instructions, CodeInstruction[] loadBuffer, string draw = nameof(PlayerIntents.DrawDots))
        {
            var codes = instructions.ToList();
            MethodInfo instanced = AccessTools.Method(typeof(UnityEngine.Rendering.CommandBuffer), "DrawMeshInstanced",
                new[] { typeof(Mesh), typeof(int), typeof(Material), typeof(int), typeof(Matrix4x4[]), typeof(int) });
            int last = codes.FindLastIndex(c => c.Calls(instanced));
            if (last < 0 || loadBuffer.Any(c => c.operand == null && c.opcode == OpCodes.Ldfld) || last + 1 >= codes.Count)
            {
                Log.Error("move dots: the game's UI pass has changed; others' planned spots aren't shown");
                return codes;
            }
            var call = new List<CodeInstruction>(loadBuffer)
            {
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlayerIntents), draw)),
            };
            // The game's "if (no dangerous dots)" jumps to the next instruction: it lands on the call instead.
            call[0].labels.AddRange(codes[last + 1].labels);
            codes[last + 1].labels.Clear();
            codes.InsertRange(last + 1, call);
            return codes;
        }
    }

    /// <summary>UCU 3.x (MOD7-T99): the same UI pass, now ElementManager.RecordCommands(CommandBuffer cmd, Camera camera,
    /// RenderTexture target, bool urpMode, List&lt;BTUIDecal&gt; fallbackUiDecals), drawing into cmd (argument 1).</summary>
    [ForUcu(3)]
    [HarmonyPatch(typeof(BattleTech.Rendering.UI.ElementManager), "RecordCommands")]
    internal static class MoveDotDrawUcu3Patch
    {
        // On 3.x the last DrawMeshInstanced is inside the loop over the 7 dot kinds, so the inserted call runs once per kind:
        // drawn once per pass (the prefix starts each pass), or the marks came out 7 times over, far more opaque than the game's.
        static void Prefix() => PlayerIntents.DotsDrawnThisPass = false;

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            MoveDotDrawPatch.AfterLastDotDraw(instructions, new[] { new CodeInstruction(OpCodes.Ldarg_1) }, nameof(PlayerIntents.DrawDotsOncePerPass));
    }

    /// <summary>
    /// In a co-op battle the movement reticle (the end circle and dot under the mouse, in the player's colour) shows only
    /// for a Mech this player can still move (owner, 2026-12-16, MOD7-T85: "when my mechs are used and I cant do anything
    /// the move icon in my color still appears ... there are no movement dots when a mechs turn is over"): for a finished
    /// Mech, or another player's, it is hidden instead of updated.
    /// </summary>
    [HarmonyPatch(typeof(CombatMovementReticle), nameof(CombatMovementReticle.UpdateReticle))]
    internal static class IdleReticlePatch
    {
        static bool Prefix(CombatMovementReticle __instance, AbstractActor actor)
        {
            try
            {
                CombatGameState combat = actor?.Combat;
                NetworkGameInstance net = combat?.NetworkGameInstance;
                if (net == null || !net.IsCoopCombat) return true;
                if (PlayerIntents.CanPlan(combat, actor, net.CoopUnitMap?.LocalPlayerId)) return true;
                __instance.HideReticle();
                return false;
            }
            catch (Exception e) { Log.Error("idle reticle check failed; the game shows it", e); return true; }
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
