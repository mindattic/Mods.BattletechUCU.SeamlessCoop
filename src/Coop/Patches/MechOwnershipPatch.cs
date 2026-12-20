using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using BattleTech.UI;
using HarmonyLib;

using Mods.BattletechUCU.Shared;
using UnityEngine;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// In battle, PLAYERS hands a Mech to a player (the host drags its slot onto them; BattleSeats does it between Mech
    /// turns when the plan changes).
    ///  - Co-op battle: the host drags. The host changes UCU's co-op map and sends it to the guest the same way
    ///    UCU does when a player rejoins (the guest's game adopts any map the host sends), so both games agree.
    ///    Refused while a move is resolving or while that Mech is part-way through its turn.
    ///  - Solo test (ImpersonatePlayer): hands the Mech to the other pretend player.
    /// A loaded save starts from the usual split again (Mechs 1-2 host, 3-4 guest).
    /// </summary>
    internal static class MechOwnership
    {
        static readonly MethodInfo SendCoopState = AccessTools.Method(typeof(CampaignSessionHost), "SendRejoinCoopState");

        /// <summary>The Mech in a lance slot (0-based): UCU's slot binding in co-op.</summary>
        internal static AbstractActor ActorInSlot(CombatGameState combat, int slot)
        {
            CoopUnitMap map = combat?.NetworkGameInstance?.CoopUnitMap;
            return map != null && map.GuidBySlot.TryGetValue(slot, out string guid) ? combat.FindActorByGUID(guid) : null;
        }

        /// <summary>The player id that controls a lance Mech, or null.</summary>
        internal static string OwnerIdOf(CombatGameState combat, AbstractActor actor)
        {
            if (combat == null || actor == null) return null;
            CoopUnitMap map = combat.NetworkGameInstance?.CoopUnitMap;
            if (map == null || !combat.NetworkGameInstance.IsCoopCombat) return null;
            return map.OwnersByUnitGuid.TryGetValue(actor.GUID, out string owner) ? owner : null;
        }

        /// <summary>
        /// Gives a lance Mech to a player. Co-op: host only, between moves; the new map goes to every guest the way UCU
        /// sends it to a rejoining player, so both games agree.
        /// </summary>
        internal static bool Assign(CombatGameState combat, AbstractActor actor, string playerId)
        {
            Team team = combat?.LocalPlayerTeam;
            if (actor == null || team == null || actor.team != team || string.IsNullOrEmpty(playerId)) return false;
            string name = CoopMenu.NameOf(playerId);

            NetworkGameInstance net = combat.NetworkGameInstance;
            CoopUnitMap map = net?.CoopUnitMap;
            if (net == null || !net.IsCoopCombat || map == null) return false;
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host == null) { Tell(combat, actor, "Only the host can assign Mechs"); return false; }
            if (combat.StackManager != null && combat.StackManager.IsAnyOrderActive) { Tell(combat, actor, "Wait for the current move to finish"); return false; }
            if (actor.HasBegunActivation && !actor.HasActivatedThisRound) { Tell(combat, actor, "Finish this Mech's turn first"); return false; }
            int slot = map.GuidBySlot.Where(b => b.Value == actor.GUID).Select(b => b.Key).DefaultIfEmpty(-1).First();
            if (slot < 0 || slot >= map.SlotOwners.Count) { Tell(combat, actor, "This Mech isn't in the co-op lance"); return false; }
            if (map.SlotOwners[slot] == playerId) { Tell(combat, actor, name + " already controls this Mech"); return true; }

            map.SlotOwners[slot] = playerId;
            map.OwnersByUnitGuid[actor.GUID] = playerId;
            host.RecordLaunchSlots(map.SlotOwners.ToArray()); // a reconnecting player gets the Mechs they have now
            Player2Seat.UpdateRecord(r => { if (slot < r.LaunchOwners.Count) r.LaunchOwners[slot] = playerId; });
            foreach (NetworkSession s in FixedLanceSplitPatch.Clients(host)) SendCoopState.Invoke(host, new object[] { s, map });
            Tell(combat, actor, name + " controls this Mech");
            Log.Info("Mech " + (slot + 1) + " (" + actor.DisplayName + ") given to " + name + " (" + playerId + ")");
            return true;
        }

        internal static void Tell(CombatGameState combat, AbstractActor actor, string text)
        {
            combat.MessageCenter.PublishMessage(new FloatieMessage(actor.GUID, actor.GUID, text, FloatieMessage.MessageNature.Neutral));
            combat.MessageCenter.PublishMessage(new RefreshPortraitsMessage());
        }

        /// <summary>1 = Player 1 (host), 2-4 = Players 2-4 by seat, 0 = not a co-op/test Mech. Same answer on every game.</summary>
        internal static int PlayerOf(CombatGameState combat, AbstractActor actor)
        {
            if (combat == null || actor == null) return 0;
            NetworkGameInstance net = combat.NetworkGameInstance;
            CoopUnitMap map = net?.CoopUnitMap;
            if (net == null || !net.IsCoopCombat || map == null || map.SlotOwners.Count == 0) return 0;
            if (!map.OwnersByUnitGuid.TryGetValue(actor.GUID, out string owner)) return 0;
            int seat = Seats.NumberOf(owner);
            if (seat != 0) return seat;
            // Not seated yet (the seats message hasn't come): the host is Player 1, anyone else Player 2.
            bool mine = string.Equals(owner, map.LocalPlayerId, StringComparison.Ordinal);
            bool hostSide = CampaignSessionHost.Active != null;
            return mine == hostSide ? 1 : 2;
        }
    }

    /// <summary>
    /// Over each lance portrait, what its player is preparing (owner, 2026-12-15, MOD7-T71: "aligned to the mech without
    /// overlapping it"; "don't put player name above mech portraits"; MOD7-T73: "the same font but player color with some
    /// black outline saying 'Prep: Move'"): another player's intent from PlayerIntents, just above the portrait (below it
    /// are the pilot's name and the quick slot bar). A TextMeshPro label of the game's own, in the font, size and style of
    /// the portrait's pilot name, in the planner's colour with a black outline; made once per portrait, under its frame,
    /// so it moves, hides and goes with it. Set from CombatHUDPortrait.LateUpdate (PortraitIntentPatch).
    /// </summary>
    internal static class PortraitNames
    {
        static readonly Dictionary<CombatHUDPortrait, TMPro.TextMeshProUGUI> Labels = new Dictionary<CombatHUDPortrait, TMPro.TextMeshProUGUI>();
        static readonly FieldInfo FrameField = AccessTools.Field(typeof(CombatHUDPortrait), "Frame");
        static bool _failed;

        /// <summary>Out of a co-op battle: the labels of its portraits (and through them its actors) aren't held into the
        /// next session. UCU pools the combat HUD (UIManager.PoolAllModules), so the portraits come back next battle: their
        /// labels are destroyed here, or each battle added another (and one still showing kept its old text).</summary>
        internal static void Forget()
        {
            if (Labels.Count == 0) return;
            foreach (TMPro.TextMeshProUGUI label in Labels.Values)
                try { if (label != null) UnityEngine.Object.Destroy(label.gameObject); } catch (Exception e) { Log.Error("could not remove a portrait label", e); }
            Labels.Clear();
        }

        internal static void Show(CombatHUDPortrait portrait)
        {
            if (_failed || portrait == null) return;
            try
            {
                CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
                string owner = null;
                string text = combat != null ? PlayerIntents.LabelFor(combat, portrait.DisplayedActor, out owner) : null;
                Labels.TryGetValue(portrait, out TMPro.TextMeshProUGUI label);
                if (text == null)
                {
                    if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
                    return;
                }
                if (label == null) label = Make(portrait);
                if (label == null) return;
                float[] rgb = CoopRules.Rgb(CoopMenu.ColourOf(owner, Math.Max(0, MechOwnership.PlayerOf(combat, portrait.DisplayedActor) - 1)));
                var colour = new Color(rgb[0], rgb[1], rgb[2], 1f);
                if (label.text != text) label.text = text;
                if (label.color != colour) label.color = colour;
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            }
            catch (Exception e) { _failed = true; Log.Error("intent labels over portraits turned off", e); }
        }

        /// <summary>A label above the portrait's frame in its pilot name's look; null if the portrait lacks either.</summary>
        static TMPro.TextMeshProUGUI Make(CombatHUDPortrait portrait)
        {
            foreach (CombatHUDPortrait gone in Labels.Keys.Where(k => k == null).ToList()) Labels.Remove(gone);
            TMPro.TMP_Text name = portrait.PilotName;
            var frame = (FrameField?.GetValue(portrait) as Component)?.transform as RectTransform; // an SVGImage (a DLL the mod doesn't reference)
            if (name == null || frame == null || name.font == null || frame.rect.width < 1f) return null; // laid out next frame

            var go = new GameObject("SeamlessCoopIntent", typeof(RectTransform));
            go.layer = frame.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(frame, false);
            float width = frame.rect.width;
            float scale = frame.lossyScale.y > 0f ? name.transform.lossyScale.y / frame.lossyScale.y : 1f;
            float size = name.fontSize * scale;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width, size * 1.3f); // never wider than the portrait: neighbours' labels never overlap (MOD7-T85)
            rt.anchoredPosition = new Vector2(0f, size * 0.25f);

            var label = go.AddComponent<TMPro.TextMeshProUGUI>();
            label.font = name.font;
            label.fontSharedMaterial = name.fontSharedMaterial;
            label.fontStyle = name.fontStyle;
            label.characterSpacing = name.characterSpacing;
            label.richText = false;
            label.raycastTarget = false;
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            label.overflowMode = TMPro.TextOverflowModes.Ellipsis; // too long: shrunk to fit the portrait ("PRECISION STRIKE"), then "…" (never scrolls)
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * 0.35f;
            label.fontSize = size;
            label.alignment = TMPro.TextAlignmentOptions.Bottom;
            // The black outline: on this label's own copy of the font material, so the game's text keeps its look.
            Material m = label.fontMaterial;
            if (m != null && m.HasProperty(TMPro.ShaderUtilities.ID_OutlineWidth))
            {
                label.outlineWidth = 0.3f;
                label.outlineColor = new Color32(0, 0, 0, 255);
            }
            if (m != null && m.HasProperty(TMPro.ShaderUtilities.ID_UnderlayColor)) // a soft dark edge keeps it readable over sand
            {
                m.EnableKeyword(TMPro.ShaderUtilities.Keyword_Underlay);
                m.SetColor(TMPro.ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.8f));
                m.SetFloat(TMPro.ShaderUtilities.ID_UnderlayDilate, 0.6f);
                m.SetFloat(TMPro.ShaderUtilities.ID_UnderlaySoftness, 0.4f);
            }
            go.SetActive(false);
            Labels[portrait] = label;
            Log.Info("intent label made over a portrait: font " + name.font.name + ", size " + size.ToString("0.#") + ", outline " + (m != null && m.HasProperty(TMPro.ShaderUtilities.ID_OutlineWidth)));
            return label;
        }
    }

    /// <summary>Sets each lance portrait's intent label (PortraitNames) after the game has drawn the portrait.</summary>
    [HarmonyPatch(typeof(CombatHUDPortrait), "LateUpdate")]
    internal static class PortraitIntentPatch
    {
        static void Postfix(CombatHUDPortrait __instance) => PortraitNames.Show(__instance);
    }

    /// <summary>Colours each lance portrait's border in its owner's colour (ShowOwnerColors; the seat's colour: P1 blue, P2 orange, P3 purple, P4 green unless picked otherwise).</summary>
    [HarmonyPatch(typeof(CombatHUDPortrait), "LateUpdate")]
    internal static class OwnerColorPatch
    {
        static object[] _colours; // UnityEngine.Color per palette entry, made from the border's own colour type
        static readonly FieldInfo FrameField = AccessTools.Field(typeof(CombatHUDPortrait), "Frame");
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CombatHUDPortrait, object> Original =
            new System.Runtime.CompilerServices.ConditionalWeakTable<CombatHUDPortrait, object>();
        static bool _failed;

        static void Postfix(CombatHUDPortrait __instance)
        {
            if (!CoopCore.Settings.ShowOwnerColors || _failed || !CoopModes.OnForCurrentGame()) return; // co-op paused here: this mode's co-op mod isn't installed (CoopModes)
            try
            {
                object frame = FrameField?.GetValue(__instance);
                PropertyInfo color = frame?.GetType().GetProperty("color");
                if (color == null) return;
                CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
                string owner = MechOwnership.OwnerIdOf(combat, __instance.DisplayedActor);
                if (owner == null)
                {
                    if (Original.TryGetValue(__instance, out object was)) { color.SetValue(frame, was, null); Original.Remove(__instance); }
                    return;
                }
                if (!Original.TryGetValue(__instance, out _)) Original.Add(__instance, color.GetValue(frame, null));
                if (_colours == null)
                    _colours = Enumerable.Range(0, CoopRules.ColourHex.Length).Select(i =>
                    {
                        float[] rgb = CoopRules.Rgb(i);
                        return Activator.CreateInstance(color.PropertyType, rgb[0], rgb[1], rgb[2], 1f);
                    }).ToArray();
                int c = CoopMenu.ColourOf(owner, Math.Max(0, MechOwnership.PlayerOf(combat, __instance.DisplayedActor) - 1));
                color.SetValue(frame, _colours[c], null);
            }
            catch (Exception e)
            {
                _failed = true; // never spam: colours just stay off
                Log.Error("owner colours turned off", e);
            }
        }
    }
}
