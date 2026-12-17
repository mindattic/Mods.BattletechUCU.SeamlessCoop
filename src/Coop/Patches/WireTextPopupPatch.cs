using System;
using BattleTech.Network;
using BattleTech.UI;
using HarmonyLib;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// UCU's own refusals on the host's screen read as words (MOD7-T86). UCU writes a co-op message as its network form
    /// (CampaignWireText.Format: the template, then each value after a U+001F), and turns it back into words with
    /// CampaignWireText.Localized wherever it reaches a guest; but three of the host's own popups get the network form
    /// as it is: 'MECH IN USE (CampaignMechLabHost.RefuseHostAction), TIME CAN'T PASS and TRAVEL UNAVAILABLE
    /// (RefusalPopup), so the host read "{0} is editing this 'Mech. {1} waits until they leave the Mech Lab.?Player 2?Repair"
    /// (played 2026-12-16). Any popup body still in that form is put into words with UCU's own Localized.
    /// </summary>
    [HarmonyPatch(typeof(GenericPopupBuilder), nameof(GenericPopupBuilder.Create), typeof(string), typeof(string))]
    internal static class WireTextPopupPatch
    {
        static void Prefix(ref string body) => body = Words(body);

        internal static string Words(string body)
        {
            if (!CoopRules.IsWireText(body)) return body;
            try { return CampaignWireText.Localized(body); }
            catch (Exception)
            {
                try { return CampaignWireText.English(body); }
                catch (Exception) { return body; } // never let a prefix stop the game's popup from showing
            }
        }
    }

    /// <summary>The same for the popup form that takes a popup type instead of a title.</summary>
    [HarmonyPatch(typeof(GenericPopupBuilder), nameof(GenericPopupBuilder.Create), typeof(GenericPopupType), typeof(string))]
    internal static class WireTextTypedPopupPatch
    {
        static void Prefix(ref string body) => body = WireTextPopupPatch.Words(body);
    }
}
