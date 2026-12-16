using System;
using System.Reflection;
using BattleTech;
using BattleTech.UI;
using HarmonyLib;
using HBS;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A guest's Mech Lab, played 2026-12-16 (MOD7-T83): while a guest has a Mech open, UCU applies the host's campaign
    /// snapshot (SimGameSnapshotApply), whose RebindViews calls SGRoomManager.RefreshDisplay: the ship's side panel and
    /// the timeline come back over the open Mech Lab. Opening the lab hides them (MechBayPanel.CMP11OpenLab); after a
    /// snapshot they are hidden again the same way, while a Mech Lab is open.
    /// </summary>
    [HarmonyPatch]
    internal static class GuestLabViewAfterSnapshotPatch
    {
        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("BattleTech.SimGameSnapshotApply"), "RebindViews");

        static void Postfix(SimGameState sim, MechLabPanel lab)
        {
            try
            {
                UIManager ui = LazySingletonBehavior<UIManager>.HasInstance ? LazySingletonBehavior<UIManager>.Instance : null;
                MechLabPanel open = lab != null ? lab : ui?.GetFirstModule<MechLabPanel>();
                if (open == null || !open.gameObject.activeInHierarchy || sim?.RoomManager == null) return;
                sim.RoomManager.SetAllUIButCurrencyWidgetVisibility(false);
                sim.RoomManager.SetWorkQueueVisible(false);
                MechBayPanel bay = ui?.GetFirstModule<MechBayPanel>();
                if (bay != null && bay.gameObject.activeSelf) bay.gameObject.SetActive(false);
            }
            catch (Exception e) { Log.Error("Mech Lab: couldn't hide the ship's panels again after the host's update", e); }
        }
    }

    /// <summary>
    /// Leaving a guest's Mech Lab (played 2026-12-16, MOD7-T83): MechBayPanel.OnMechLabClosed moves the ship camera to
    /// position 1 of the current room; on a guest the camera's room had only one position by then and TransitionCamera
    /// threw IndexOutOfRangeException, so the exit stopped halfway and the Mech Lab stayed drawn over the bay. A camera
    /// position the current room doesn't have is now skipped (the camera stays put), so every screen still closes.
    /// </summary>
    [HarmonyPatch(typeof(SimGameCameraController), nameof(SimGameCameraController.TransitionCamera), new[] { typeof(int), typeof(bool), typeof(bool) })]
    internal static class CameraPositionGuardPatch
    {
        static bool _told;

        static bool Prefix(SimGameCameraController __instance, int camPosition)
        {
            try
            {
                SimGameRoom room = __instance.CurrentRoomProps;
                if (room == null) return true; // the game returns at once itself
                if (CoopRules.HasCameraPosition(camPosition, Count(room.cameraPositions), room.isFlashpoint, Count(room.cameraPositions1), Count(room.cameraPositions2)))
                    return true;
                if (!_told)
                {
                    _told = true;
                    Log.Info("ship camera: room " + room.name + " has no camera position " + camPosition + "; the move is skipped so the screen still closes");
                }
                return false;
            }
            catch (Exception e) { Log.Error("ship camera: couldn't check a camera move; the game's goes ahead", e); return true; }
        }

        static int Count(UnityEngine.Transform[] positions) => positions == null ? 0 : positions.Length;
    }
}
