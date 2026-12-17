using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// MULTIPLAYER > Local Network shows each host once (owner, 2026-12-12, MOD7-T56: "why was there 5 active games?";
    /// "can you fix it to just list it on the one correct one?"). A host's LAN announcement arrives once per network adapter
    /// (Ethernet, a VPN, Tailscale, Hyper-V and WSL switches: five rows on the owner's PC), and UCU's own duplicate check
    /// (GameBrowser.IsListed: port + first local address) lets them all through because each copy lists its addresses
    /// differently. The same game has the same host player id, port and creation time on every copy
    /// (CoopRules.SameLanGame): a copy already listed is dropped. A reply to a DIRECT ADDRESS probe always goes through,
    /// because UCU joins from it (IsProbeReply).
    /// </summary>
    [HarmonyPatch]
    internal static class LanListPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.UI.GameBrowser"), "LocalServerDiscovered");

        static FieldInfo _list;
        static MethodInfo _isProbeReply;

        static (string host, int port, DateTime created) Key(object game)
        {
            var t = Traverse.Create(game);
            return (t.Property("HostPlayerId").GetValue() as string, Convert.ToInt32(t.Property("Port").GetValue() ?? 0),
                t.Property("CreationTime").GetValue() is DateTime d ? d : DateTime.MinValue);
        }

        static bool Prefix(object __instance, object message)
        {
            try
            {
                object info = Traverse.Create(message).Property("GameInfo").GetValue(); // a NetworkGameInfo (BattleTech.Common, not referenced: read by name)
                if (info == null) return true;
                Type browser = __instance.GetType();
                // Campaign mode only: outside it (Skirmish) UCU lists every announcement, and Skirmish is left as UCU has it.
                if (!(AccessTools.Field(browser, "_campaignMode")?.GetValue(__instance) is bool campaign) || !campaign) return true;
                _isProbeReply = _isProbeReply ?? AccessTools.Method(browser, "IsProbeReply");
                if (_isProbeReply != null && _isProbeReply.Invoke(__instance, new object[] { info }) is bool probe && probe) return true;
                _list = _list ?? AccessTools.Field(browser, "_gameListView");
                object view = _list?.GetValue(__instance);
                var listed = view == null ? null : Traverse.Create(view).Property("DataSource").GetValue() as IEnumerable;
                if (listed == null) return true;
                var (host, port, created) = Key(info);
                bool dup = listed.Cast<object>().Any(g => { var k = Key(g); return CoopRules.SameLanGame(k.host, k.port, k.created, host, port, created); });
                return !dup;
            }
            catch (Exception e) { Log.Error("Local Network list: could not check for a duplicate; UCU lists it", e); return true; }
        }
    }
}
