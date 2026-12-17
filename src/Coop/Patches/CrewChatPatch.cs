using System;
using System.Reflection;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// The host's one-on-one crew chats reach the guest too (MirrorCrewChats).
    ///
    /// UCU's CampaignStoryMirror.OnStart sends a conversation to the guest only when it is a group (story) conversation;
    /// for a one-on-one chat (SimGameConversationManager.BeginCharacterConversation) it only sets the host's activity.
    /// Telling it the chat is a group conversation makes UCU send it the same way: the guest replays it on their ship,
    /// clicks through at their own pace, and sees the host's replies. It plays there as a dialogue with no title card
    /// (the header is empty), without the camera move to the crew member. Only the host sends; the conversation itself
    /// still runs as a one-on-one chat on the host's screen (this changes only what the mirror is told).
    /// </summary>
    [HarmonyPatch]
    internal static class CrewChatMirrorPatch
    {
        // CampaignStoryMirror is internal to UCU: reached by name.
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Server.CampaignStoryMirror"), "OnStart");

        static void Prefix(ref bool isGroup)
        {
            try
            {
                if (isGroup || !CoopRules.MirrorAsStory(isGroup, CoopCore.Settings.MirrorCrewChats)) return;
                isGroup = true;
                Log.Info("crew chat started: sent to the guest like a story conversation");
            }
            catch (Exception e)
            {
                Log.Error("could not send the crew chat to the guest; UCU's behaviour applies", e);
            }
        }
    }
}

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Guest: while the host's crew chat replays, the guest keeps their own view (MOD7-T89). UCU replays it as a group
    /// conversation with no title card, so the room never changes, yet each line still turns the camera to the speaker
    /// (SimGameConversationManager.ShowNodeText): on a view whose room isn't drawn (the Leopard's) that left a white void
    /// behind the dialogue until it ended. Story conversations with a title card keep the game's rooms and cameras.
    /// </summary>
    internal static class CrewChatView
    {
        static bool _keeping;
        static object _during; // the campaign the replay started in: a kick or drop to the main menu skips EndConversation

        internal static bool Keeping
        {
            get
            {
                if (_keeping && !ReferenceEquals(_during, BattleTech.UnityGameInstance.BattleTechGame?.Simulation)) _keeping = false;
                return _keeping;
            }
            set { _keeping = value; _during = value ? BattleTech.UnityGameInstance.BattleTechGame?.Simulation : null; }
        }
    }

    [HarmonyPatch]
    internal static class CrewChatViewPatch
    {
        // StartConversation has two overloads (a ConversationEntry, or the Conversation with its header): by type and name
        // alone Harmony found the match ambiguous and this patch never applied. The one with isGroupConvo is meant; its
        // Conversation type is in ShadowrunDTO, which the mod doesn't reference, so it is picked by that parameter.
        static MethodBase TargetMethod()
        {
            foreach (MethodInfo m in typeof(BattleTech.SimGameConversationManager).GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == nameof(BattleTech.SimGameConversationManager.StartConversation))
                    foreach (ParameterInfo p in m.GetParameters())
                        if (p.Name == "isGroupConvo") return m;
            return null;
        }

        static void Prefix(BattleTech.SimGameConversationManager __instance, string groupConversationHeader, bool isGroupConvo)
        {
            try
            {
                CrewChatView.Keeping = CoopRules.KeepViewDuringReplay(__instance.IsReplay, isGroupConvo, groupConversationHeader);
                if (CrewChatView.Keeping) Log.Info("the host's crew chat replays here: this player keeps their own view");
            }
            catch (Exception e) { CrewChatView.Keeping = false; Log.Error("crew chat view: could not read the conversation; the game's cameras apply", e); }
        }
    }

    [HarmonyPatch(typeof(BattleTech.SimGameConversationManager), "EndConversation")]
    internal static class CrewChatViewEndPatch
    {
        static void Prefix() => CrewChatView.Keeping = false; // before the game puts the guest back in their room
    }

    [HarmonyPatch]
    internal static class CrewChatCameraPatch
    {
        static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BattleTech.SimGameCameraController), nameof(BattleTech.SimGameCameraController.TransitionCamera),
                new[] { typeof(BattleTech.SimGameState.SimGameCharacterType), typeof(bool) });
            yield return AccessTools.Method(typeof(BattleTech.SimGameCameraController), nameof(BattleTech.SimGameCameraController.TransitionCamera),
                new[] { typeof(int), typeof(bool), typeof(bool) });
        }

        static bool Prefix() => !CrewChatView.Keeping;
    }
}
