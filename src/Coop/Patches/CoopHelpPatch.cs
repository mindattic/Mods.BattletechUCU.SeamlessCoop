using System;
using BattleTech;
using BattleTech.Network.Server;
using BattleTech.UI;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The game's own popup (GenericPopupBuilder) for the mod's notices (CoopHelp.Show), and once per co-op battle, when the
    /// first Mech activates, the slot plan as a line in UCU's chat (ShowCoopHelp). Only this player's screen changes.
    /// </summary>
    internal static class CoopHelp
    {
        static readonly WeakReference _shownFor = new WeakReference(null); // weak: the battle ended is never kept in memory
        static readonly System.Reflection.MethodInfo AddButton = AccessTools.Method(typeof(GenericPopupBuilder), "AddButton");

        internal static void Show(string title, string body)
        {
            try
            {
                GenericPopupBuilder popup = GenericPopupBuilder.Create(title, CoopRules.LeftAligned(body));
                // AddButton(content, onPress, closeOnPress, hotkey): its last parameter is an InControl type, so by reflection.
                AddButton?.Invoke(popup, new object[] { "OK", null, true, null });
                popup.CancelOnEscape().AddFader().Render();
            }
            catch (Exception e)
            {
                Log.Error("could not show the co-op popup: " + title, e);
            }
        }

        internal static void OnActivate(MessageCenterMessage message)
        {
            try
            {
                CombatGameState combat = UnityGameInstance.BattleTechGame?.Combat;
                if (combat == null || ReferenceEquals(combat, _shownFor.Target)) return;
                int role;
                if (combat.NetworkGameInstance != null && combat.NetworkGameInstance.IsCoopCombat)
                    role = CampaignSessionHost.Active != null ? 1 : Math.Max(2, Seats.NumberOf(CoopMenu.LocalId));
                else return;
                _shownFor.Target = combat;
                bool waiting = role == 1 && Player2Seat.IsOpen(CampaignSessionHost.Active) && FixedLanceSplitPatch.ClientCount(CampaignSessionHost.Active) == 0;
                if (waiting)
                {
                    // Hosting alone (every battle is joinable now): no popup in a single-player-feeling game, one chat line.
                    combat.MessageCenter.PublishMessage(new ChatMessage("Co-op", CoopRules.JoinableLine(CoopCore.Settings.SplitByPlayers), localOrigin: false) { LocalOnly = true, SystemMessage = true });
                    Log.Info("co-op battle alone: joinable line posted");
                    return;
                }
                // A popup pauses the battle for everyone, and on a drop-in it opens mid-battle (played 2026-12-12: the host's
                // game sat at timeScale 0 behind it after Player 2 rejoined): one chat line; the rest is in the MANUAL tab.
                combat.MessageCenter.PublishMessage(new ChatMessage("Co-op", CoopRules.PlanText(), localOrigin: false) { LocalOnly = true, SystemMessage = true });
                Log.Info("co-op battle: the plan posted as a chat line");
            }
            catch (Exception e)
            {
                Log.Error("co-op help failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(CombatSelectionHandler), "Init")]
    internal static class CoopHelpPatch
    {
        static void Postfix(CombatGameState Combat)
        {
            if (!CoopCore.Settings.ShowCoopHelp || Combat?.MessageCenter == null) return;
            Combat.MessageCenter.RemoveSubscriber(MessageCenterMessageType.OnTurnActorActivate, CoopHelp.OnActivate);
            Combat.MessageCenter.AddSubscriber(MessageCenterMessageType.OnTurnActorActivate, CoopHelp.OnActivate);
        }
    }
}
