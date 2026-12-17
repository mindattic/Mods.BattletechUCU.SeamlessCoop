using System;
using BattleTech;
using BattleTech.Network.Client;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// Skirmish is left as UCU ships it (owner, 2026-12-12: "disable the skirmish mode from the whole plan, leave that
    /// completely untouched"; SeamlessCoop is Campaign and Career only). One guard stays: the mod keeps the party's
    /// campaign session up at the main menu, and UCU's NetworkGameInstance.OnReportContractAccepted would turn a
    /// skirmish started then into a co-op battle that pulls the connected friends in. So for a skirmish contract that
    /// handler is skipped and the skirmish plays alone, as it does without the mod. Campaign and Career are untouched.
    /// </summary>
    [HarmonyPatch(typeof(NetworkGameInstance), "OnReportContractAccepted")]
    internal static class SkirmishGatePatch
    {
        static bool Prefix(MessageCenterMessage message)
        {
            try
            {
                var contract = (message as ReportContractAcceptedMessage)?.acceptedContract;
                if (contract == null || !contract.ContractTypeValue.IsSkirmish) return true;
                // Only while the party's campaign session is up; otherwise the skirmish (UCU's own skirmish co-op too) is UCU's.
                if (BattleTech.Network.Server.CampaignSessionHost.Active == null && !BattleTech.Network.CampaignPermissions.IsClient) return true;
                Log.Info("skirmish accepted: played alone (SeamlessCoop leaves Skirmish to UCU)");
                return false;
            }
            catch (Exception e)
            {
                Log.Error("skirmish gate failed; UCU decides", e);
                return true;
            }
        }
    }
}
