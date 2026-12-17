using System;
using System.IO;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.Coop
{
    /// <summary>
    /// Which UCU line loaded the mod (owner, 2026-12-16, MOD7-T96: one DLL for both, "always maintain both versions"):
    /// 2.x runs on Mono (Unity 2018 player), 3.x on CoreCLR (Unity 7). Is2x is the only test; Is3x is its opposite.
    /// The few places that differ branch on these (a patch with two targets: one class per line, marked ForUcu).
    /// </summary>
    internal static class UcuLine
    {
        internal static readonly bool Is2x = Type.GetType("Mono.Runtime") != null;
        internal static bool Is3x => !Is2x;

        /// <summary>The game's own release ("2.4.10-5B", "3.0.5-1B"): BattleTech_Data\build-label.txt, on both lines.</summary>
        internal static string Release
        {
            get
            {
                if (_release != null) return _release;
                try
                {
                    string file = Path.Combine(UnityEngine.Application.dataPath, "build-label.txt");
                    _release = File.Exists(file) ? CoopRules.ReleaseFromLabel(File.ReadAllText(file)) : "";
                }
                catch (Exception e) { Log.Error("could not read the game's build-label.txt", e); _release = ""; }
                return _release;
            }
        }
        static string _release;

        internal static string Describe() => CoopRules.UcuLineText(Is2x, Release);
    }

    /// <summary>A patch class for one UCU line only (2 or 3): its Prepare returns false on the other, and the patch-target
    /// tests check it against that line's game DLL only.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class ForUcuAttribute : Attribute
    {
        internal int Line { get; }
        internal ForUcuAttribute(int line) { Line = line; }
    }
}
