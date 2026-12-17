using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Mods.BattletechUCU.Coop;
using Mods.BattletechUCU.Shared;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NUnit.Framework;

/// <summary>
/// What gets shipped: mod.json, the built DLL and the zip in dist/ agree, and the DLL needs nothing UCU doesn't have.
/// Ignored unless the built mod is found (run build.ps1 or test.ps1).
/// </summary>
[TestFixture]
public class PackageTests
{
    static string Root => GameFiles.RepoRoot;
    static string ModJson => File.ReadAllText(Path.Combine(Root, "mod.json"));

    [SetUp]
    public void NeedsBuiltMod()
    {
        if (!File.Exists(GameFiles.ModDll)) Assert.Ignore("built mod not found at " + GameFiles.ModDll + " (run build.ps1 or set MOD_DLL)");
    }

    static string Section(string json, string name)
    {
        int at = json.IndexOf("\"" + name + "\"", StringComparison.Ordinal);
        int open = json.IndexOf('{', at), depth = 0;
        for (int i = open; i < json.Length; i++)
        {
            if (json[i] == '{') depth++;
            else if (json[i] == '}' && --depth == 0) return json.Substring(open, i - open + 1);
        }
        throw new FormatException("no " + name + " object");
    }

    static string Top(string json, string key) => Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;

    /// <summary>ModSettings' fields and their defaults, read from the built DLL (the field initialisers in its constructor).</summary>
    static Dictionary<string, (string type, object value)> CodeDefaults()
    {
        TypeDefinition t = ModuleDefinition.ReadModule(GameFiles.ModDll).GetType("Mods.BattletechUCU.Coop.ModSettings");
        var result = t.Fields.Where(f => f.IsPublic && !f.IsStatic).ToDictionary(f => f.Name, f => (type: f.FieldType.FullName, value: f.FieldType.FullName == "System.Boolean" ? (object)false : f.FieldType.FullName == "System.Int32" ? (object)0 : null));
        var ins = t.Methods.Single(m => m.IsConstructor && !m.IsStatic).Body.Instructions;
        for (int i = 1; i < ins.Count; i++)
        {
            if (ins[i].OpCode != OpCodes.Stfld || !(ins[i].Operand is FieldReference f) || !result.ContainsKey(f.Name)) continue;
            Instruction v = ins[i - 1];
            object value = v.OpCode == OpCodes.Ldstr ? v.Operand
                : v.OpCode == OpCodes.Ldnull ? null
                : v.OpCode.Name.StartsWith("ldc.i4") ? (object)LdcValue(v) : "?";
            if (result[f.Name].type == "System.Boolean" && value is int b) value = b != 0;
            result[f.Name] = (result[f.Name].type, value);
        }
        return result;
    }

    static int LdcValue(Instruction v)
    {
        if (v.Operand is int n) return n;
        if (v.Operand is sbyte s) return s;
        return v.OpCode == OpCodes.Ldc_I4_M1 ? -1 : int.Parse(v.OpCode.Name.Substring("ldc.i4.".Length));
    }

    [Test]
    public void EveryShippedSettingIsARealSettingWithTheCodesDefault()
    {
        var shipped = SettingsReader.Parse(Section(ModJson, "Settings"));
        var code = CodeDefaults();
        Assert.That(shipped.Keys, Is.EquivalentTo(code.Keys), "mod.json Settings and ModSettings fields differ");
        foreach (var kv in shipped)
        {
            object expected = code[kv.Key].value;
            object actual = kv.Value is double d ? (object)(int)d : kv.Value;
            Assert.That(actual, Is.EqualTo(expected), "mod.json " + kv.Key + " differs from the code's default");
        }
    }

    [Test]
    public void VersionsAgree()
    {
        // The mod's version is always the UCU release it is built for: TARGET_VERSION.txt's first line ("2.4.3-5B").
        string ucu = File.ReadAllLines(Path.Combine(Root, "TARGET_VERSION.txt"))[0].Trim();
        Assert.That(ucu, Does.Match(@"^\d+\.\d+\.\d+-\w+$"), "TARGET_VERSION.txt starts with a UCU release like 2.4.3-5B");
        Assert.That(Top(ModJson, "Version"), Is.EqualTo(ucu), "mod.json Version is the UCU release");
        Assert.That(File.ReadAllText(Path.Combine(GameFiles.SharedRoot, "build", "Mod.targets")), Does.Contain("<Version>$(UcuRelease)</Version>"), "the build takes the version from TARGET_VERSION.txt");
        AssemblyDefinition dll = ModuleDefinition.ReadModule(GameFiles.ModDll).Assembly;
        Assert.That(dll.Name.Version, Is.EqualTo(new Version(ucu.Split('-')[0] + ".0")));
        var info = dll.CustomAttributes.First(a => a.AttributeType.Name == "AssemblyInformationalVersionAttribute");
        Assert.That(info.ConstructorArguments[0].Value, Is.EqualTo(ucu), "the DLL's informational version (shown in game) is the UCU release");
        Assert.That(Top(ModJson, "DLL"), Is.EqualTo(Path.GetFileName(GameFiles.ModDll)));
    }

    [Test]
    public void TheDllNeedsOnlyWhatUcuHas()
    {
        var allowed = new[] { "mscorlib", "System", "System.Core", "netstandard", "Assembly-CSharp", "0Harmony", "UnityEngine", "UnityEngine.CoreModule", "UnityEngine.IMGUIModule", "UnityEngine.TextRenderingModule", "UnityEngine.UIModule", "UnityEngine.UI", "Unity.TextMeshPro", "com.rlabrecque.steamworks.net" }; // Steamworks: UCU's own, in Managed
        var refs = ModuleDefinition.ReadModule(GameFiles.ModDll).AssemblyReferences.Select(r => r.Name).ToArray();
        Assert.That(refs.Except(allowed), Is.Empty, "references: " + string.Join(", ", refs));
        Assert.That(refs, Does.Not.Contain("Newtonsoft.Json"), "a fixed Newtonsoft.Json version could fail to load in UCU");
    }

    static string[] Shape(ModuleDefinition m) =>
        m.GetTypes().SelectMany(t => t.Methods.Select(x => t.FullName + "::" + x.Name + "(" + string.Join(",", x.Parameters.Select(p => p.ParameterType.FullName)) + ")"))
         .OrderBy(x => x, StringComparer.Ordinal).ToArray();

    [Test]
    public void ReleaseZipMatchesThisBuild()
    {
        string version = Top(ModJson, "Version");
        // Owner, 2026-12-12 (MOD7-T47, T48): Mods.BattletechUCU.SeamlessCoop.v<build>.zip (build = the commit
        // number) holding one folder named after the mod, dist\'s only file. mod.json's Version is the UCU release.
        string name = GameFiles.ModName, folder = name; // the full name, as the DLL (owner, 2026-12-12)
        string[] zips = Directory.GetFiles(Path.Combine(Root, "dist")).Select(Path.GetFileName).ToArray();
        Assert.That(zips.Length, Is.EqualTo(1), "dist holds only the newest zip: " + string.Join(", ", zips));
        string zipName = zips[0];
        Assert.That(zipName, Does.Match("^" + System.Text.RegularExpressions.Regex.Escape(name) + @"\.v\d+\.zip$"), "zip name");
        string zip = Path.Combine(Root, "dist", zipName);
        using var archive = ZipFile.OpenRead(zip);
        var names = archive.Entries.Select(e => e.FullName).ToArray();
        Assert.That(names, Does.Contain(folder + "/" + name + ".dll"));
        Assert.That(names, Does.Contain(folder + "/mod.json"));
        // version.csv (owner, 2026-12-17, MOD7-T106; was version.txt, MOD7-T48/T101): the header SeamlessCoop,UCU2.x,UCU3.x,
        // then the build (as the zip's name), the UCU release it was built for and the UCU 3.x release (TARGET_VERSION.txt's second line).
        Assert.That(names, Does.Contain(folder + "/version.csv"));
        Assert.That(names, Does.Not.Contain(folder + "/version.txt"));
        using (var r = new StreamReader(archive.GetEntry(folder + "/version.csv").Open()))
        {
            string[] lines = r.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string build = zipName.Substring(name.Length + 1, zipName.Length - name.Length - 1 - ".zip".Length);
            string ucu3 = File.ReadAllLines(Path.Combine(Root, "TARGET_VERSION.txt")).Skip(1).FirstOrDefault()?.Trim() ?? "";
            Assert.That(ucu3, Does.Match(@"^3\.\d+\.\d+-\w+$"), "TARGET_VERSION.txt's second line is the UCU 3.x release");
            Assert.That(lines, Is.EqualTo(new[] { "SeamlessCoop,UCU2.x,UCU3.x", build + "," + version + "," + ucu3 }), "version.csv: the header, then the build and the UCU 2.x and 3.x releases");
        }
        Assert.That(names.All(n => n.StartsWith(folder + "/", StringComparison.Ordinal)), Is.True, "everything sits in the mod's folder");
        using (var r = new StreamReader(archive.GetEntry(folder + "/mod.json").Open()))
            Assert.That(r.ReadToEnd(), Is.EqualTo(ModJson), "zip mod.json differs from the repo's");
        using var ms = new MemoryStream();
        using (var s = archive.GetEntry(folder + "/" + name + ".dll").Open()) s.CopyTo(ms);
        // Not byte-for-byte (a build on another PC embeds other paths): same version and the same code shape.
        ms.Position = 0;
        ModuleDefinition zipped = ModuleDefinition.ReadModule(ms), built = ModuleDefinition.ReadModule(GameFiles.ModDll);
        Assert.That(zipped.Assembly.Name.Version, Is.EqualTo(built.Assembly.Name.Version), "zip DLL version");
        Assert.That(Shape(zipped), Is.EqualTo(Shape(built)), "zip DLL has different types or methods than this build");
        Assert.That(zipped.AssemblyReferences.Select(r => r.Name), Is.EquivalentTo(built.AssemblyReferences.Select(r => r.Name)), "zip DLL references");
    }
}
