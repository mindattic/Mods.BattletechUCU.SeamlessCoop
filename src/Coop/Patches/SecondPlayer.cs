using System;
using System.IO;
using BattleTech.Save;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop.Patches
{
    /// <summary>
    /// A real second player on one PC (owner, 2026-12-12, MOD7-T5: "none of this is worth anything unless we can test it";
    /// no second PC, no VM, no port forwarding). A second copy of the game (tools\second-player.ps1: its own folder, the
    /// game data linked, its own Mods, so ModTek's one-game-per-folder lock lets it run) holds coop-second-player.txt in
    /// its game folder. Only there this switch is on: the profile both copies read from the shared profiles.dat becomes
    /// another player in memory (its own id and callsign: the first line of the file), so the host's UCU session sees a
    /// second player; it joins by Direct Address 127.0.0.1 (never leaves the PC), and the party seats it like a Steam
    /// friend. It never writes profiles.dat and never saves a game: both copies share the save folder, and the host's
    /// saves and profile must stay the host's. Without the file nothing changes.
    /// </summary>
    internal static class SecondPlayer
    {
        internal const string FileName = "coop-second-player.txt";
        internal static bool On { get; private set; }
        internal static string Name { get; private set; }

        /// <summary>At start (CoopCore.Start): the file in the game folder (two folders above the mod's).</summary>
        internal static void Init(string modDirectory)
        {
            try
            {
                string file = Path.Combine(Path.GetFullPath(Path.Combine(modDirectory, "..", "..")), FileName);
                if (!File.Exists(file)) return;
                string[] lines = File.ReadAllLines(file);
                Name = CoopRules.SecondPlayerName(lines.Length > 0 ? lines[0] : null);
                On = true;
                Log.Info("SECOND PLAYER copy (" + file + "): plays as \"" + Name + "\" (id " + CoopRules.SecondPlayerId(Name) + "); never saves the profile or a game");
            }
            catch (Exception e) { Log.Error("could not read " + FileName + "; this copy plays as the normal profile", e); }
        }
    }

    /// <summary>
    /// UCU's own network log, for a join that doesn't connect (MOD7-T74): UCU writes each step of a connection (its "[R4]"
    /// lines: transport, Steam socket started, probe, Steam connect, closed and why) to the logger Network.Core, which the
    /// game's logger profile leaves at errors only. A file coop-network-log.txt in the game folder (beside
    /// coop-second-player.txt) turns it up to its normal lines, in ModTek's battletech_log.txt; the profile is applied again
    /// as the game loads, so the level is checked on every game tick. Without the file nothing changes.
    /// </summary>
    internal static class NetworkLog
    {
        internal const string FileName = "coop-network-log.txt";
        internal static bool On { get; private set; }
        static HBS.Logging.ILog _network;

        internal static void Init(string modDirectory)
        {
            try
            {
                string file = Path.Combine(Path.GetFullPath(Path.Combine(modDirectory, "..", "..")), FileName);
                if (!File.Exists(file)) return;
                On = true;
                Log.Info("UCU's network log is on (" + file + "): its [R4] lines go to Mods\\.modtek\\battletech_log.txt");
                Tick();
            }
            catch (Exception e) { Log.Error("could not read " + FileName, e); }
        }

        internal static void Tick()
        {
            if (!On) return;
            try
            {
                if (_network == null) _network = HBS.Logging.Logger.GetLogger("Network.Core");
                if (!_network.IsLogEnabled) HBS.Logging.Logger.SetLoggerLevel("Network.Core", HBS.Logging.LogLevel.Log);
            }
            catch (Exception e) { On = false; Log.Error("UCU's network log could not be turned on", e); }
        }
    }

    /// <summary>The profile read from the shared profiles.dat becomes the second player, in memory only.</summary>
    [HarmonyPatch(typeof(ProfileManager), nameof(ProfileManager.LoadSaveData))]
    internal static class SecondPlayerProfilePatch
    {
        static void Postfix(ProfileManager __instance)
        {
            if (!SecondPlayer.On || __instance.ActiveSession == null) return;
            __instance.ActiveSession.ID = CoopRules.SecondPlayerId(SecondPlayer.Name);
            __instance.ActiveSession.Callsign = SecondPlayer.Name;
            Log.Info("second player: profile is \"" + SecondPlayer.Name + "\" (" + __instance.ActiveSession.ID + ")");
        }
    }

    /// <summary>Never write the shared profiles.dat from the second copy (it would give the host this player's id).</summary>
    [HarmonyPatch(typeof(ProfileManager), nameof(ProfileManager.Save))]
    internal static class SecondPlayerProfileSavePatch
    {
        static bool Prefix() => !SecondPlayer.On;
    }
}
