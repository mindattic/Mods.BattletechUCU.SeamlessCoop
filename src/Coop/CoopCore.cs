using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop
{
    /// <summary>
    /// The co-op core of BattletechUCU SeamlessCoop (owner, 2026-12-11: CampaignCoop, CareerCoop and SkirmishCoop merged
    /// into it). Its Main.Init calls <see cref="Start"/>: it reads the settings, switches on the modes they name (Campaign,
    /// Career, Skirmish) and applies every Harmony patch. Should an older co-op mod
    /// (CampaignCoop or CareerCoop) still be installed and have started first, it runs the core and this only adds its
    /// modes (<see cref="CoopModes"/>), so the game is never patched twice.
    /// </summary>
    public static class CoopCore
    {
        public static string ModName { get; private set; } = "BattletechUCU Coop";
        public static string HarmonyId => "mindattic." + ModName;
        public static string ModDirectory { get; private set; }
        public static ModSettings Settings { get; private set; } = new ModSettings();
        static Assembly _assembly = typeof(CoopCore).Assembly;

        /// <summary>The mod's version: the UCU release it is built for ("2.4.4-5B", TARGET_VERSION.txt via the build).</summary>
        public static string ModVersion
        {
            get
            {
                var a = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(_assembly, typeof(AssemblyInformationalVersionAttribute));
                return a?.InformationalVersion ?? _assembly.GetName().Version.ToString();
            }
        }

        /// <summary>The build ("v118"): the SeamlessCoop column of the version.csv the package puts beside the DLL (a header
        /// row, then "v122,2.4.10-5B,3.0.5-1B"; MOD7-T106); "" when it isn't there.</summary>
        public static string BuildLine()
        {
            try
            {
                string file = ModDirectory == null ? null : Path.Combine(ModDirectory, "version.csv");
                if (file == null || !File.Exists(file)) return "";
                string row = File.ReadAllLines(file).Skip(1).FirstOrDefault(l => l.Trim().Length > 0) ?? "";
                return row.Split(',')[0].Trim();
            }
            catch (Exception e) { Log.Error("could not read version.csv", e); return ""; }
        }

        /// <summary>Called by SeamlessCoop's Main.Init. <paramref name="modName"/> is the mod's full name (its folder,
        /// DLL and log name).</summary>
        public static void Start(string modName, string modDirectory, string settingsJson)
        {
            Log.Open(Path.Combine(modDirectory, modName + ".log"));
            Patches.SecondPlayer.Init(modDirectory);
            Patches.NetworkLog.Init(modDirectory);
            ShopAmmo.Install();
            ModSettings read = new ModSettings();
            try
            {
                if (!string.IsNullOrEmpty(settingsJson))
                    foreach (string name in SettingsReader.Apply(read, SettingsReader.Parse(settingsJson)))
                        Log.Info("setting \"" + name + "\" is unknown or has the wrong type; ignored");
            }
            catch (Exception e)
            {
                Log.Error("settings could not be read, using defaults", e);
                read = new ModSettings();
            }
            // Each mode: mod.json's setting.
            // Every mode is always available (owner, 2026-12-12); mod.json's CampaignCoop, CareerCoop, SkirmishCoop remain.
            CoopModes.ForgetOldSwitches();
            bool campaign = read.CampaignCoop, career = read.CareerCoop;
            // How to use the mod is SEAMLESS COOP's MANUAL tab (CoopRules.InfoPages), not a NEWS page (owner, 2026-12-12; MOD7-T100).
            string runner;
            if (!CoopModes.Join(campaign, career, modName, out runner))
            {
                Log.Error(modName + " loaded v" + ModVersion + ": an older co-op mod, " + runner + ", already runs the co-op core"
                          + " (remove it from the Mods folder: SeamlessCoop replaces it)", null);
                return;
            }
            ModName = modName;
            ModDirectory = modDirectory;
            Settings = read;

            LanceSplit.UseDefaults(Settings.NewPlayersSpectate);
            Log.Info(modName + " loaded v" + ModVersion + " | Campaign=" + campaign + " Career=" + career + " (Skirmish: UCU's own)"
                     + " | NewPlayersSpectate=" + Settings.NewPlayersSpectate
                     + " | FixedLanceSplit=" + Settings.FixedLanceSplit
                     + " BattleSavesAreCoop=" + Settings.BattleSavesAreCoop
                     + " GuestCanSave=" + Settings.GuestCanSave
                     + " ShowOwnerColors=" + Settings.ShowOwnerColors
                     + " ShowCoopHelp=" + Settings.ShowCoopHelp
                     + " GuestFullAccess=" + Settings.GuestFullAccess
                     + " SplitByPlayers=" + Settings.SplitByPlayers);
            Log.Info(UcuLine.Describe());

            try
            {
                // One class at a time (2026-12-12: one bad target in PatchAll left the whole mod unpatched): a patch that
                // fails is logged and only its own change is missing.
                var harmony = new Harmony(HarmonyId);
                int applied = 0, failed = 0;
                foreach (Type t in AccessTools.GetTypesFromAssembly(_assembly))
                {
                    if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                    // A patch for the other UCU line (ForUcu: 2.x and 3.x differ there) is left out.
                    var only = (ForUcuAttribute)Attribute.GetCustomAttribute(t, typeof(ForUcuAttribute));
                    if (!CoopRules.PatchFitsLine(only?.Line ?? 0, UcuLine.Is2x)) continue;
                    try { harmony.CreateClassProcessor(t).Patch(); applied++; }
                    catch (Exception pe) { failed++; Log.Error("patch " + t.Name + " failed; the game runs without that one change", pe); }
                }
                Log.Info("patches applied: " + applied + (failed > 0 ? ", " + failed + " failed (see above)" : ""));
                Patches.GuestShip.OpenHostOnlyButtons();
            }
            catch (Exception e)
            {
                // A failed patch must never stop the game from starting: log it and play on unmodded.
                Log.Error("patching failed; the game runs without " + modName + "'s changes", e);
            }
        }

    }

    public enum CoopMode { Campaign, Career }

    /// <summary>
    /// Which co-op modes are switched on in this game (SeamlessCoop's settings). The list lives in the
    /// AppDomain (a plain List of strings, a type every mod shares), as the older CampaignCoop and CareerCoop kept it, so
    /// one of those still installed beside SeamlessCoop finds the running core instead of patching the game again.
    /// </summary>
    public static class CoopModes
    {
        const string ModesKey = "BattletechUCU.Coop.Modes", RunnerKey = "BattletechUCU.Coop.Runner";

        static List<string> Modes
        {
            get
            {
                try { return AppDomain.CurrentDomain.GetData(ModesKey) as List<string>; }
                catch { return null; }
            }
        }

        /// <summary>Switches on the modes named. True when the caller is the first and must run the core.</summary>
        internal static bool Join(bool campaign, bool career, string modName, out string runner)
        {
            AppDomain domain = AppDomain.CurrentDomain;
            var wanted = new List<string>();
            if (campaign) wanted.Add(CoopMode.Campaign.ToString());
            if (career) wanted.Add(CoopMode.Career.ToString());
            lock (typeof(object))
            {
                var modes = domain.GetData(ModesKey) as List<string>;
                if (modes != null)
                {
                    lock (modes) foreach (string m in wanted) if (!modes.Contains(m)) modes.Add(m);
                    runner = domain.GetData(RunnerKey) as string ?? "another co-op mod";
                    return false;
                }
                domain.SetData(ModesKey, wanted);
                domain.SetData(RunnerKey, modName);
                runner = modName;
                return true;
            }
        }


        const string PrefKey = "Mods.BattletechUCU.Coop.Mode.";

        /// <summary>Every mode is always available (owner, 2026-12-12: the MODES switches are gone): a switch an older
        /// version kept in PlayerPrefs is forgotten so it can't keep a mode off.</summary>
        internal static void ForgetOldSwitches()
        {
            try
            {
                foreach (string mode in new[] { "Campaign", "Career", "Skirmish" }) // Skirmish: an old switch is forgotten too
                    if (UnityEngine.PlayerPrefs.HasKey(PrefKey + mode)) { UnityEngine.PlayerPrefs.DeleteKey(PrefKey + mode); Log.Info(mode + " co-op: an old OFF switch was forgotten (every mode is always on)"); }
                UnityEngine.PlayerPrefs.Save();
            }
            catch (Exception e) { Log.Error("could not forget the old co-op mode switches", e); }
        }

        /// <summary>Co-op is on for this mode in this game.</summary>
        public static bool On(CoopMode mode)
        {
            List<string> modes = Modes;
            if (modes == null) return false;
            lock (modes) return modes.Contains(mode.ToString());
        }

        public static bool On(bool career) => On(career ? CoopMode.Career : CoopMode.Campaign);

        /// <summary>The game loaded now is a mode with co-op on (Campaign or Career by the save; any mode at the main menu).</summary>
        public static bool OnForCurrentGame()
        {
            try
            {
                BattleTech.SimGameState sim = BattleTech.UnityGameInstance.BattleTechGame?.Simulation;
                if (sim != null) return On(sim.IsCareerMode());
            }
            catch { }
            return On(CoopMode.Campaign) || On(CoopMode.Career);
        }
    }

    /// <summary>The "Settings" object of mod.json.</summary>
    public sealed class ModSettings
    {
        /// <summary>Campaign co-op (was the CampaignCoop mod).</summary>
        public bool CampaignCoop = true;

        /// <summary>Career co-op (was the CareerCoop mod).</summary>
        public bool CareerCoop = true;


        /// <summary>E3: in co-op the lance is split by the host's plan (PLAYERS) with no clicks on the lance screen.</summary>
        public bool FixedLanceSplit = true;

        /// <summary>A player who joins is a spectator (no Mechs) until the host gives them one. False: the classic split, host Mechs 1-2, friend 3-4.</summary>
        public bool NewPlayersSpectate = true;

        /// <summary>Any battle save (single player, co-op or the guest's) reopens co-op when loaded: you play every Mech
        /// at once, and whoever joins becomes Player 2 and takes Mechs 3-4 at the next activation.</summary>
        public bool BattleSavesAreCoop = true;

        /// <summary>The guest may save on the ship into their own save folder (UCU allows only the host to save).</summary>
        public bool GuestCanSave = true;

        /// <summary>The most players in a session, the host included (2-4; UCU's limit is 4).</summary>
        public int MaxPlayers = 4;

        /// <summary>One-on-one crew chats on the host's ship are sent to every guest like story conversations.</summary>
        public bool MirrorCrewChats = true;

        /// <summary>Ship toasts telling each player what another player changed ("GunGreenEyes refit Blackjack.").</summary>
        public bool ShowPartnerChanges = true;

        /// <summary>WIN MISSION first takes out every enemy pilot, so every enemy Mech is fully salvageable.</summary>
        public bool WinTakesAllSalvage = true;

        /// <summary>In battle: colour each lance portrait's border by who controls the Mech (its seat's colour: P1 blue, P2 orange, P3 purple, P4 green unless picked otherwise).</summary>
        public bool ShowOwnerColors = true;

        /// <summary>A popup explaining co-op (who controls what, colours, where things are) once at the start of each co-op or solo-test battle.</summary>
        public bool ShowCoopHelp = true;

        /// <summary>Loading a save (on the Argo/Leopard) starts hosting by itself, so a friend can be invited from Steam
        /// ("Invite to Game") with no MULTIPLAYER panel.</summary>
        public bool AutoHost = true;

        /// <summary>Off (owner, 2026-12-12: "main menu remains untouched", "host is in charge of starting the game up on ship or
        /// mid mission"): the Steam lobby opens when hosting starts. On: it opens at the main menu already and an accepted
        /// invite waits until the host loads a save.</summary>
        public bool InviteFromMainMenu = true; // owner, 2026-12-12: "invite from menu is okay now since its just forming that connection"

        /// <summary>Friends who join are let in without the host approving them (banned players are still refused).</summary>
        public bool AutoAcceptJoins = true;

        /// <summary>Guest: after accepting an invite, how many seconds to keep trying to reach a host who hasn't loaded a save yet.</summary>
        public int WaitForHostSeconds = 300;

        /// <summary>Guest: when the connection to a Steam host drops (not when you leave, are removed, or the host closes the
        /// campaign), rejoin the same host by itself from the main menu, trying for up to WaitForHostSeconds.</summary>
        public bool AutoRejoin = true;

        /// <summary>A contract you launch while hosting with nobody connected starts as a co-op battle, so a friend can
        /// still join mid-battle and take Mechs 3-4 (UCU would refuse them until the battle ends).</summary>
        public bool HostedBattlesAreCoop = true;

        /// <summary>Hide UCU's MULTIPLAYER button in the Esc menu in the campaign: friends are invited from PLAYERS. The main
        /// menu is left as the game has it (owner, 2026-12-12: "main menu remains untouched").</summary>
        public bool HideMultiplayerButton = true;

        /// <summary>Player 2 watches the ship's conversations but the host makes every choice.</summary>
        public bool GuestWatchesConversations = true;

        /// <summary>WIN MISSION pays the most the contract can: full C-Bills, full salvage share and full reputation, whatever was negotiated.</summary>
        public bool WinMissionMaxRewards = true;

        /// <summary>In a co-op session, a small list of the players in the top-right corner: colour, name, their Mechs.
        /// Click it to open the Cooperative menu.</summary>
        public bool ShowPlayersOverlay = true;

        /// <summary>Skip the boot logos and the opening video (UCU's skip-intro, on without the launch option). The
        /// default; the checkbox under SEAMLESS COOP changes it and is remembered (SkipIntros.cs).</summary>
        public bool SkipIntros = true;


        /// <summary>Player 2 may use every ship screen (Mech Bay, Store, Barracks, Engineering, Star Map, contracts, events):
        /// when they connect, the host grants them everything UCU can grant a guest. Off = UCU's MULTIPLAYER checkboxes.</summary>
        public bool GuestFullAccess = true;

        /// <summary>Off (owner, 2026-12-12): UCU's own ready check: each friend with a lance slot toggles READY / NOT READY
        /// in their MISSION SETUP box and the host's button becomes DEPLOY once all are ready. On: friends count as ready.</summary>
        public bool GuestsAlwaysReady = false;

        /// <summary>When the players here change, the lance is dealt by how many there are: two players 1-2 / 3-4, four one
        /// each (MOD7-T13, owner 2026-12-12). Off: the plan stays as the host left it (new players spectate: NewPlayersSpectate).</summary>
        public bool SplitByPlayers = true;
    }
}
