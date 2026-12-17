using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NUnit.Framework;

/// <summary>
/// Where the mod under test and UCU's game code are; a [Test] is skipped when either is missing.
/// The mod checked is this repo (its mod.json, TARGET_VERSION.txt, dist\ and bin\Release build), or MOD_REPO's.
/// SharedRoot is BattletechUCU Shared beside it (its build\Mod.targets).
/// </summary>
public static class GameFiles
{
    public static readonly string RepoRoot = Environment.GetEnvironmentVariable("MOD_REPO") ?? FindUp("mod.json");
    public static readonly string SharedRoot = Path.Combine(Path.GetDirectoryName(RepoRoot) ?? RepoRoot, "Mods.BattletechUCU.Shared");

    /// <summary>"Mods.BattletechUCU.SeamlessCoop": the mod's csproj name (its folder, DLL and log name).</summary>
    public static string ModName =>
        Directory.Exists(RepoRoot) ? Path.GetFileNameWithoutExtension(Directory.GetFiles(RepoRoot, "*.csproj").FirstOrDefault() ?? "") : "";

    /// <summary>"SeamlessCoop".</summary>
    public static string ShortName => ModName.Substring(ModName.LastIndexOf('.') + 1);

    public static string ModDll => Environment.GetEnvironmentVariable("MOD_DLL")
        ?? Path.Combine(RepoRoot, "bin", "Release", ModName + ".dll");

    /// <summary>The UCU install checked: UCU_DIR, else the 2.x install. UCU_DIR may name a 3.x install (MOD7-T96).</summary>
    public static string UcuDir => Environment.GetEnvironmentVariable("UCU_DIR") ?? @"D:\Games\Steam\steamapps\common\BATTLETECH-UCU";

    /// <summary>UCU 3.x (Unity 7, CoreCLR): its game code is in Managed\ at the game root; 2.x keeps it in BattleTech_Data\Managed.</summary>
    public static bool Is3x => Directory.Exists(Path.Combine(UcuDir, "Managed")) && Directory.Exists(Path.Combine(UcuDir, "CoreCLR"));

    public static string GameDll => Is3x
        ? Path.Combine(UcuDir, "Managed", "Assembly-CSharp.dll")
        : Path.Combine(UcuDir, "BattleTech_Data", "Managed", "Assembly-CSharp.dll");

    public static string Missing =>
        !File.Exists(ModDll) ? "built mod not found at " + ModDll + " (build it with its build.ps1, or set MOD_REPO / MOD_DLL)"
        : !File.Exists(GameDll) ? "UCU's Assembly-CSharp.dll not found at " + GameDll + " (set UCU_DIR)"
        : null;

    /// <summary>This repo's root: the first folder up from the test binaries that has <paramref name="marker"/> in it.</summary>
    static string FindUp(string marker)
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, marker))) dir = Path.GetDirectoryName(dir);
        return dir ?? AppContext.BaseDirectory;
    }
}
