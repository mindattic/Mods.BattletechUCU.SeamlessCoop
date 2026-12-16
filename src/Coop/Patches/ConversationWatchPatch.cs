using System;
using System.Linq;
using System.Reflection;
using BattleTech.Network;
using BattleTech.UI;
using BattleTech.Network.Server;
using BattleTech.Network.Server.Sessions;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Player 2 watches conversations (GuestWatchesConversations). UCU plays the host's conversations and videos on the
    /// friend's screen and, with the full grant this mod gives, lets the friend pick answers too. Now the friend's answer
    /// clicks do nothing (a short note says why) and the scene follows the host's choices; the host's game also refuses a
    /// choice sent by an older or unpatched friend. Videos and the host's choices play for both as before.
    /// </summary>
    [HarmonyPatch]
    internal static class GuestConversationClickPatch
    {
        static readonly FieldInfo Replaying = AccessTools.Field(AccessTools.TypeByName("BattleTech.Network.Client.CampaignStoryClient"), "replaying");
        static readonly FieldInfo ApplyingTape = AccessTools.Field(AccessTools.TypeByName("BattleTech.Network.Client.CampaignStoryClient"), "applyingTape");
        internal static readonly MethodInfo Toast = AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Client.CampaignStoryClient"), "Toast");
        static DateTime _toldAt = DateTime.MinValue;

        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Client.CampaignStoryClient"), "InterceptOptionClick");

        static bool Prefix(int branch, ref bool __result)
        {
            try
            {
                if (!CoopCore.Settings.GuestWatchesConversations || !CampaignPermissions.IsClient) return true;
                if (Replaying == null || !(bool)Replaying.GetValue(null)) return true; // not the host's conversation
                // UCU plays the host's choice on this screen by clicking that answer itself (CampaignStoryClient.DriveReplay,
                // applyingTape set): that click must go through, or the friend's conversation stops at the first choice.
                if (ApplyingTape == null || (bool)ApplyingTape.GetValue(null)) return true;
                __result = true; // the click is taken: the host's answer plays on the friend's screen
                // ...and it is the friend's pick, a square in their colour by that answer on every screen (MOD7-T87).
                SGDialogOption picked = UnityEngine.Object.FindObjectsByType<SGDialogOption>(UnityEngine.FindObjectsInactive.Exclude, UnityEngine.FindObjectsSortMode.None)
                    .FirstOrDefault(o => o.Index == branch);
                ConversationPicks.Mine("talk", branch, picked?.CMP1ResponseLabel);
                DateTime now = DateTime.UtcNow;
                if ((now - _toldAt).TotalSeconds > 4)
                {
                    _toldAt = now;
                    Toast?.Invoke(null, new object[] { CoopRules.PickMarkedText, new object[0] });
                }
                return false;
            }
            catch (Exception e) { Log.Error("conversation watch failed; UCU handles the click", e); return true; }
        }
    }

    /// <summary>
    /// Ship events (the staff briefings and other "what do we do?" pop-ups) are the host's decisions too
    /// (GuestWatchesConversations, owner 2026-12-11: everyone watches the host's discussions). Host: a friend's choice is
    /// refused with the same note; closing the result stays free. UCU shows the event and its result on every screen.
    /// </summary>
    [HarmonyPatch]
    internal static class GuestEventChoicePatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Server.CampaignEventRequests"), "Apply");

        static bool Prefix(NetworkSession session, string args, ref string text, ref string reason, ref bool dirty, ref bool __result)
        {
            try
            {
                if (!CoopRules.RefuseGuestEventOp(CoopCore.Settings.GuestWatchesConversations, args)) return true;
                text = ""; dirty = false; reason = CoopRules.WatchConversationText; __result = false;
                Log.Info("refused " + CoopMenu.NameOf(session?.PlayerID) + "'s ship event choice: the host chooses");
                return false;
            }
            catch (Exception e) { Log.Error("event watch failed on the host; UCU takes the choice", e); return true; }
        }
    }

    /// <summary>Host: a conversation choice from the friend is refused (the host chooses).</summary>
    [HarmonyPatch]
    internal static class GuestConversationChoicePatch
    {
        static readonly MethodInfo Refuse = AccessTools.Method(typeof(CampaignSessionHost), "RefuseRequest");

        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.Network.Server.CampaignStoryMirror"), "HandleChoose");

        static bool Prefix(CampaignSessionHost host, NetworkSession session, string id)
        {
            try
            {
                if (!CoopCore.Settings.GuestWatchesConversations || host == null) return true;
                Refuse.Invoke(host, new object[] { session, id, CoopRules.WatchConversationText });
                Log.Info("refused " + CoopMenu.NameOf(session?.PlayerID) + "'s conversation choice: the host chooses");
                return false;
            }
            catch (Exception e) { Log.Error("conversation watch failed on the host; UCU takes the choice", e); return true; }
        }
    }
}
