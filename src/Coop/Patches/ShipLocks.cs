using System;
using System.Collections.Generic;
using System.Reflection;
using BattleTech;
using BattleTech.Network;
using BattleTech.Network.Client;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Ship check-out shown (MOD7-T81; owner, 2026-12-16: "see that a mech is locked and being worked on similar to how a
    /// mech is being repaired"). UCU already checks a Mech out to the player who opens it in the Mech Lab (its lock table:
    /// the host's CampaignSessionHost.MechLabLocks, Mech GUID to player id; every guest's CampaignMechLabClient.Locks, sent
    /// as cmp11|lab|), the second player sees it read-only, and closing it checks it back in. What it never did is show it:
    /// here every Mech Bay slot of a Mech another player holds carries "EDITING: name" in that player's colour, on a copy of
    /// the game's own maintenance overlay (the one a Mech under repair shows), so it looks like the game's.
    /// </summary>
    internal static class ShipLocks
    {
        static readonly FieldInfo Maintenance = AccessTools.Field(typeof(MechBayMechUnitElement), "maintenanceOverlayObj");
        static readonly FieldInfo Nickname = AccessTools.Field(typeof(MechBayMechUnitElement), "mechNickname");
        static readonly PropertyInfo HostLocks = AccessTools.Property(typeof(CampaignSessionHost), "MechLabLocks");
        static readonly PropertyInfo HostId = AccessTools.Property(typeof(CampaignSessionHost), "CMP11HostId");
        static readonly List<MechBayMechUnitElement> Slots = new List<MechBayMechUnitElement>();
        static readonly Dictionary<MechBayMechUnitElement, GameObject> Overlays = new Dictionary<MechBayMechUnitElement, GameObject>();
        static readonly Dictionary<MechBayMechUnitElement, TMP_Text> Labels = new Dictionary<MechBayMechUnitElement, TMP_Text>();
        static readonly Dictionary<GameObject, List<KeyValuePair<UnityEngine.UI.Graphic, Color>>> Tints = new Dictionary<GameObject, List<KeyValuePair<UnityEngine.UI.Graphic, Color>>>();
        static float _next;
        static bool _failed, _reported;

        /// <summary>A Mech Bay slot was filled (MechBayLockRowPatch): it is watched while it lives.</summary>
        internal static void Saw(MechBayMechUnitElement slot)
        {
            if (slot != null && !Slots.Contains(slot)) Slots.Add(slot);
            _next = 0f; // show at once
        }

        /// <summary>On the ship, a few times a second: each watched slot shows who holds its Mech, if anyone else does.</summary>
        internal static void Tick(GameInstance game)
        {
            if (_failed || game?.Simulation == null || game.Combat != null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.3f;
            Slots.RemoveAll(s => s == null);
            if (Overlays.Count > Slots.Count) Forget();
            if (Slots.Count == 0) return;
            try
            {
                Dictionary<string, string> locks = Current(out string me);
                foreach (MechBayMechUnitElement slot in Slots)
                {
                    string guid = slot.MechDef?.GUID, holder = null;
                    if (guid != null && locks != null) locks.TryGetValue(guid, out holder);
                    Show(slot, CoopRules.ShowsLock(holder, me) ? holder : null);
                }
            }
            catch (Exception e) { _failed = true; Log.Error("ship locks turned off: the Mech Bay won't show who is editing a Mech", e); }
        }

        /// <summary>Slots the game destroyed (a new ship visit) take their overlays and labels with them.</summary>
        static void Forget()
        {
            var gone = new List<MechBayMechUnitElement>();
            foreach (var slot in Overlays.Keys) if (slot == null) gone.Add(slot);
            foreach (var slot in gone)
            {
                if (Overlays[slot] != null) Tints.Remove(Overlays[slot]);
                Overlays.Remove(slot);
                Labels.Remove(slot);
            }
            var stale = new List<GameObject>();
            foreach (var o in Tints.Keys) if (o == null) stale.Add(o);
            foreach (var o in stale) Tints.Remove(o);
        }

        /// <summary>UCU's lock table as this game knows it (Mech GUID to holder id), and this player's own id in it.</summary>
        internal static Dictionary<string, string> Current(out string me)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host != null)
            {
                me = HostId?.GetValue(host, null) as string;
                return HostLocks?.GetValue(host, null) as Dictionary<string, string>;
            }
            if (CampaignPermissions.IsClient)
            {
                me = CoopMenu.LocalId;
                var locks = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var row in CampaignMechLabClient.Locks) locks[row.Key] = row.Value.Holder;
                return locks;
            }
            me = null;
            return null;
        }

        /// <summary>"P2 EDITING" across the slot's foot, in the slot's own name font (its mechNickname), outlined black.</summary>
        static TMP_Text MakeLabel(MechBayMechUnitElement slot, GameObject overlay)
        {
            var name = Nickname?.GetValue(slot) as TMP_Text;
            var host = overlay.transform as RectTransform;
            if (name == null || host == null) return null;
            var go = new GameObject("SeamlessCoopLockLabel", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(host, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            float size = name.fontSize;
            rt.sizeDelta = new Vector2(0f, size * 1.4f);
            rt.anchoredPosition = new Vector2(0f, size * 0.2f);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.font = name.font;
            label.fontSharedMaterial = name.fontSharedMaterial;
            label.fontStyle = name.fontStyle;
            label.characterSpacing = name.characterSpacing;
            label.richText = false;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis; // shrinks to 60%, then "…" (never scrolls)
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * 0.6f;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Bottom;
            Material m = label.fontMaterial;
            if (m != null && m.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                label.outlineWidth = 0.3f;
                label.outlineColor = new Color32(0, 0, 0, 255);
            }
            return label;
        }

        static void Show(MechBayMechUnitElement slot, string holder)
        {
            Overlays.TryGetValue(slot, out GameObject overlay);
            var repair = Maintenance?.GetValue(slot) as GameObject;
            if (holder == null || repair == null || repair.activeSelf) // a Mech under repair can't be checked out (UCU's TryLock)
            {
                if (overlay != null && overlay.activeSelf) overlay.SetActive(false);
                return;
            }
            if (overlay == null)
            {
                overlay = UnityEngine.Object.Instantiate(repair, repair.transform.parent, false);
                overlay.name = "SeamlessCoopLock";
                overlay.transform.SetSiblingIndex(repair.transform.GetSiblingIndex() + 1);
                Overlays[slot] = overlay;
                Labels[slot] = MakeLabel(slot, overlay);
                if (!_reported)
                {
                    _reported = true;
                    Log.Info("ship locks: the Mech Bay shows who is editing a Mech (the repair overlay, " + overlay.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length + " parts, and a label)");
                }
            }
            int seat = Seats.NumberOf(holder);
            string text = CoopRules.LockText(seat, CoopMenu.NameOf(holder));
            float[] rgb = CoopRules.Rgb(CoopMenu.ColourOf(holder, Math.Max(0, seat - 1)));
            var colour = new Color(rgb[0], rgb[1], rgb[2], 1f);
            // The repair overlay takes the holder's colour over its own shading (each part's first colour times the
            // player's: dark panels stay dark, the clock and frame take the hue); the label says who.
            if (!Tints.TryGetValue(overlay, out var parts))
            {
                parts = new List<KeyValuePair<UnityEngine.UI.Graphic, Color>>();
                foreach (UnityEngine.UI.Graphic part in overlay.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    if (!(part is TMP_Text)) parts.Add(new KeyValuePair<UnityEngine.UI.Graphic, Color>(part, part.color));
                Tints[overlay] = parts;
            }
            foreach (var part in parts)
                if (part.Key != null) part.Key.color = new Color(part.Value.r * colour.r, part.Value.g * colour.g, part.Value.b * colour.b, part.Value.a);
            if (Labels.TryGetValue(slot, out TMP_Text label) && label != null)
            {
                if (label.text != text) label.SetText(text);
                label.color = colour;
            }
            if (!overlay.activeSelf) overlay.SetActive(true);
        }
    }

    /// <summary>Every filled Mech Bay slot is watched by ShipLocks (both of the game's SetData forms).</summary>
    [HarmonyPatch]
    internal static class MechBayLockRowPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodInfo m in typeof(MechBayMechUnitElement).GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == "SetData") yield return m;
        }

        static void Postfix(MechBayMechUnitElement __instance)
        {
            try { ShipLocks.Saw(__instance); }
            catch (Exception e) { Log.Error("ship locks: a Mech Bay slot couldn't be watched", e); }
        }
    }
}

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A stored part another player has put into a build can't be scrapped from under them (MOD7-T81; owner: two players
    /// can't take the same Medium Laser off the shelf). UCU's Mech Lab claims each storage part a build takes
    /// (CampaignMechLabHost.SetClaim) and refuses selling a claimed one (SellBlocked), but its scrap paths, the host's
    /// MechBayPanel.OnScrapItem and a guest's "scrapitem" request (CampaignMechBayRequests.ScrapItem), never asked. Both now
    /// ask with UCU's own helpers, by the same rule as its sell check: what is left after the claims must cover one.
    /// </summary>
    internal static class ScrapClaims
    {
        static readonly Type LabHost = AccessTools.TypeByName("BattleTech.Network.Server.CampaignMechLabHost");
        static readonly MethodInfo ClaimedByOthers = AccessTools.Method(LabHost, "ClaimedByOthers");
        static readonly MethodInfo StorageCount = AccessTools.Method(LabHost, "StorageCount");
        static readonly MethodInfo ClaimantNames = AccessTools.Method(LabHost, "ClaimantNames");
        static readonly MethodInfo ItemName = AccessTools.Method(LabHost, "ItemName");
        static readonly MethodInfo ValidStorageType = AccessTools.Method(LabHost, "ValidStorageType");

        /// <summary>Why this part can't be scrapped now, or null when it can (or nobody claims anything).</summary>
        internal static string Refusal(SimGameState sim, ComponentType type, string defId, bool damaged)
        {
            CampaignSessionHost host = CampaignSessionHost.Active;
            if (host == null || sim == null || string.IsNullOrEmpty(defId)) return null;
            if (!(bool)ValidStorageType.Invoke(null, new object[] { type })) return null;
            string key = CampaignMechLabClient.Key(type, defId, damaged);
            int claimed = (int)ClaimedByOthers.Invoke(null, new object[] { host, "", key }); // "": everyone's claims
            if (claimed <= 0) return null;
            int stored = (int)StorageCount.Invoke(null, new object[] { sim, type, defId, damaged });
            if (CoopRules.MayScrap(stored, claimed)) return null;
            return CoopRules.ScrapRefusal(ItemName.Invoke(null, new object[] { sim, type, defId }) as string ?? defId,
                ClaimantNames.Invoke(null, new object[] { host, "", key }) as string);
        }
    }

    /// <summary>The host's own SCRAP in the Mech Bay's storage list.</summary>
    [HarmonyPatch(typeof(MechBayPanel), nameof(MechBayPanel.OnScrapItem))]
    internal static class HostScrapClaimPatch
    {
        static bool Prefix(InventoryItemElement itemElement)
        {
            try
            {
                if (CampaignPermissions.IsClient) return true; // a guest's goes to the host as a request (GuestScrapClaimPatch)
                MechComponentRef part = itemElement?.ComponentRef;
                if (part == null) return true;
                string refusal = ScrapClaims.Refusal(UnityGameInstance.BattleTechGame?.Simulation, part.ComponentDefType, part.ComponentDefID,
                    part.DamageLevel != ComponentDamageLevel.Functional);
                if (refusal == null) return true;
                Log.Info("scrap refused: " + refusal);
                CoopMenu.Show("SCRAP REFUSED", refusal, ("OK", null));
                return false;
            }
            catch (Exception e) { Log.Error("scrap: couldn't check the Mech Lab claims; the game's scrap goes ahead", e); return true; }
        }
    }

    /// <summary>A guest's "scrapitem" request, on the host: refused with the reason UCU shows the guest.</summary>
    [HarmonyPatch]
    internal static class GuestScrapClaimPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Server.CampaignMechBayRequests"), "ScrapItem");

        static bool Prefix(SimGameState sim, string defId, string typeName, bool damaged, ref string text, ref string reason, ref bool __result)
        {
            try
            {
                if (!Enum.TryParse(typeName, out ComponentType type)) return true;
                string refusal = ScrapClaims.Refusal(sim, type, defId, damaged);
                if (refusal == null) return true;
                Log.Info("a guest's scrap refused: " + refusal);
                text = "";
                reason = refusal;
                __result = false;
                return false;
            }
            catch (Exception e) { Log.Error("scrap: couldn't check the Mech Lab claims; the guest's scrap goes ahead", e); return true; }
        }
    }
}
