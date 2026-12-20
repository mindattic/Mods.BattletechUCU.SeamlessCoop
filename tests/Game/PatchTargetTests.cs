using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using NUnit.Framework;

/// <summary>
/// Proves every Harmony patch in the built mod lands on UCU's code. At game start Harmony matches each patch by
/// type + method name, and injects each Prefix/Postfix parameter by NAME and type (__instance, __result, or the
/// original's parameter names). A mismatch means that patch silently does nothing. These tests read both DLLs
/// (nothing runs) and fail on any mismatch, so after a UCU update they say exactly what broke.
/// Skipped unless the built mod and UCU's Assembly-CSharp.dll are found (see the .csproj for MOD_DLL / UCU_DIR).
/// </summary>
[TestFixture]
public class PatchTargetTests
{
    /// <summary>Skipped (Ignored) unless the built mod and UCU's Assembly-CSharp.dll are found.</summary>
    [SetUp]
    public void NeedsGameFiles()
    {
        string missing = GameFiles.Missing;
        if (missing != null) Assert.Ignore(missing);
    }

    static readonly Lazy<(ModuleDefinition mod, ModuleDefinition game)> Modules = new Lazy<(ModuleDefinition, ModuleDefinition)>(() =>
        (ModuleDefinition.ReadModule(GameFiles.ModDll, Reader()), ModuleDefinition.ReadModule(GameFiles.GameDll, Reader())));

    /// <summary>Finds Harmony (for [HarmonyPatch(..., MethodType.Getter)]) and the game's assemblies.</summary>
    static ReaderParameters Reader()
    {
        var resolver = new DefaultAssemblyResolver();
        string managed = Path.GetDirectoryName(GameFiles.GameDll);
        // ModTek's HarmonyX first: the game's own Managed folder carries an old 0Harmony 1.2 without the attribute
        // constructors the mod uses (a getter patch's [HarmonyPatch(typeof(T), "Name", MethodType.Getter)] then reads as bare).
        // On UCU 3.x HarmonyX is in lib\coreclr10 (lib itself holds only 0Harmony109/12): without it the getter patches
        // read as bare and were reported "target type not in UCU" (MOD7-T105).
        string modTek = Path.Combine(GameFiles.UcuDir, "Mods", "ModTek", "lib");
        string coreClr = Path.Combine(modTek, "coreclr10");
        if (GameFiles.Is3x && Directory.Exists(coreClr)) resolver.AddSearchDirectory(coreClr);
        if (Directory.Exists(modTek)) resolver.AddSearchDirectory(modTek);
        resolver.AddSearchDirectory(managed);
        return new ReaderParameters { AssemblyResolver = resolver };
    }

    static ModuleDefinition Mod => Modules.Value.mod;
    static ModuleDefinition Game => Modules.Value.game;

    /// <summary>The mod's patch classes: by default those for the UCU line checked (ForUcu(2)/ForUcu(3) mark a patch
    /// for one line, MOD7-T99); allLines for every class.</summary>
    static IEnumerable<(TypeDefinition patch, TypeDefinition targetType, string methodName)> Patches(bool allLines = false)
    {
        foreach (TypeDefinition t in Mod.Types.SelectMany(AllTypes))
        {
            CustomAttribute a = t.CustomAttributes.FirstOrDefault(c => c.AttributeType.Name == "HarmonyPatch");
            if (a == null) continue;
            CustomAttribute only = t.CustomAttributes.FirstOrDefault(c => c.AttributeType.Name == "ForUcuAttribute");
            if (!allLines && only != null && (int)only.ConstructorArguments[0].Value != (GameFiles.Is3x ? 3 : 2)) continue;
            if (a.ConstructorArguments.Count == 0)
            {
                // [HarmonyPatch] + TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Type"), "Method"): a Unity type reached by name.
                MethodDefinition target = t.Methods.SingleOrDefault(m => m.Name == "TargetMethod");
                if (target == null) { yield return (t, null, null); continue; } // reported as "target type not in UCU", never thrown
                string[] names = target.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToArray();
                // A third string names the one argument's type, to pick one overload (JoinedHostPatch: GameBrowser.JoinGame(NetworkGameInfo)).
                bool named = names.Length == 2 || names.Length == 3;
                yield return (t, named ? Game.GetType(names[0]) : null, named ? names[1] : null);
                continue;
            }
            var typeRef = (TypeReference)a.ConstructorArguments[0].Value;
            string method = a.ConstructorArguments.Count > 1 ? (string)a.ConstructorArguments[1].Value : null;
            // [HarmonyPatch(typeof(T), "Name", MethodType.Getter)] patches the property's getter, get_Name (MethodType.Getter = 1).
            if (method != null && a.ConstructorArguments.Count > 2 && a.ConstructorArguments[2].Type.Name == "MethodType")
            {
                int kind = Convert.ToInt32(a.ConstructorArguments[2].Value);
                if (kind == 1) method = "get_" + method; else if (kind == 2) method = "set_" + method;
            }
            yield return (t, Game.GetType(typeRef.FullName), method);
        }
    }

    static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t) => new[] { t }.Concat(t.NestedTypes.SelectMany(AllTypes));

    static string Plain(TypeReference t) => (t is ByReferenceType b ? b.ElementType : t).FullName;

    /// <summary>The UCU methods a patch can mean: those with its name, narrowed to the overload when the attribute names its
    /// argument types ([HarmonyPatch(typeof(T), "Name", new[] { typeof(string), typeof(string) })]).</summary>
    static List<MethodDefinition> Targets(TypeDefinition patch, TypeDefinition type, string method)
    {
        var found = type.Methods.Where(m => m.Name == method).ToList();
        CustomAttribute a = patch.CustomAttributes.FirstOrDefault(c => c.AttributeType.Name == "HarmonyPatch");
        string[] byName = patch.Methods.SingleOrDefault(m => m.Name == "TargetMethod")?.Body.Instructions
            .Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand).ToArray();
        if (byName != null && byName.Length == 3)
            found = found.Where(m => m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == byName[2]).ToList();
        var args = a?.ConstructorArguments.FirstOrDefault(c => c.Type is ArrayType at && at.ElementType.Name == "Type");
        if (args?.Value is CustomAttributeArgument[] list)
        {
            string[] wanted = list.Select(x => ((TypeReference)x.Value).FullName).ToArray();
            found = found.Where(m => m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(wanted)).ToList();
        }
        return found;
    }

    [Test]
    public void TheModHasTheExpectedPatches()
    {
        string[] names = Patches(allLines: true).Select(p => p.patch.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.That(names, Is.EqualTo(new[]
        {
            "AnyBattleSaveOpensCoopPatch", "CoopHelpPatch", "BindLoadedLancePatch",
            "FixedLanceSplitPatch", "GuestSavePatch",
            "NoWaitOnBattleLoadPatch", "Player2SeatAcceptPatch", "Player2SeatConnectPatch", "Player2SeatRosterPatch",
            "OwnerColorPatch",
            // v1.4: Steam invites, the Cooperative menu, auto-host and auto-accept
            "AnnounceConnectedPatch", "AutoAcceptJoinPatch",
            "GuestWaitDonePatch", "GuestWaitRetryPatch", "GuestWaitStartPatch", "InviteTickPatch",
            "HostedBattleIsCoopPatch", "HostedBattleSeatPatch", "SyncReceivePatch", "InviteWhileHostingPatch",
            // v2.4.3-5B: Win Mission pays the maximum; Player 2 watches conversations
            "MaxRewardsPatch", "GuestConversationClickPatch", "GuestConversationChoicePatch",
            // (UCU 2.4.9-5B follows the host to another campaign and out of a battle left by LOAD itself: those patches are gone)
            // from v6 (merged): crew chats to the guests, notices of what the others changed
            "CrewChatMirrorPatch", "PartnerRequestPatch", "OwnRequestPatch",
            // v2.4.3-5B: UCU's co-op battle-load fixes installed at the main menu (a co-op battle-save load hung)
            "EarlyCoopLoadersPatch",
            // v2.4.3-5B: Player 2 gets every ship screen
            "GuestAccessPatch",
            "GuestShipRequestRouterPatch", "GuestExpenditurePatch", "GuestExpenditureButtonPatch", "GuestFormAlliancePatch",
            "GuestBreakAlliancePatch", "GuestAllianceButtonsPatch", "GuestHeraldryPatch", "GuestSaveAndQuitPatch", "GuestLoadPatch",
            // v2.4.4-5B: skip intros (UCU's SkipIntro.Enabled, on by default)
            "SkipIntroEnabledPatch",
            // v2.4.5-5B: a dropped guest rejoins the same Steam host by itself
            "AutoRejoinPatch",
            // Skirmish is UCU's own; a skirmish started while the party waits at the main menu plays alone
            "SkirmishGatePatch",
            // drop in, drop out: every contract is hosted before it starts (CONTINUE into a mission skipped the ship)
            "HostBeforeContractPatch",
            // 2026-12-12: the SKULL MENU's slot plan decides; UCU's OWNER popup writes into it; the COOP buttons; a second copy on one PC
            "OwnerPopupFollowsPlanPatch", "GuestEventChoicePatch", "CoopMenuButtonPatch",  "SecondPlayerProfilePatch", "SecondPlayerProfileSavePatch",
            // 2026-12-15: what each player is preparing, over their portraits (MOD7-T71)
            "IntentSelectionPatch", "IntentHostPatch",
            // 2026-12-15: the intent label in the portrait name's font (MOD7-T73); the others' move dots in the game's UI pass (MOD7-T78)
            "PortraitIntentPatch", "MoveDotDrawPatch", "MoveDotDrawUcu3Patch", "IdleReticlePatch",
            // 2026-12-16: the Mech Bay shows who is editing a Mech (UCU's Mech Lab locks, MOD7-T81)
            "MechBayLockRowPatch", "HostScrapClaimPatch", "GuestScrapClaimPatch",
            // 2026-12-16: a guest's Mech Lab closes cleanly and isn't covered by the ship's panels (MOD7-T83)
            "GuestLabViewAfterSnapshotPatch", "CameraPositionGuardPatch",
            // 2026-12-16: MechWarriors are checked out in the Barracks (MOD7-T81)
            "PilotPagePatch", "PilotEditPatch", "PilotRequestPatch", "PilotRosterBadgePatch",
            // 2026-12-16: a host joined from the Local Network list is rejoined after a drop (MOD7-T77)
            "RememberListHostPatch",
            // 2026-12-16: UCU's refusals on the host's screen read as words, not its network form (MOD7-T86)
            "WireTextPopupPatch", "WireTextTypedPopupPatch",
            // 2026-12-16: a guest's answer click in a ship event is their pick, a square in their colour (MOD7-T87)
            "GuestEventPickPatch", "JoinerSkipsEndedStoryPatch", "CrewChatViewPatch", "CrewChatViewEndPatch", "CrewChatCameraPatch",
            // 2026-12-16: a story video skips only when everyone watching skips (MOD7-T88)
            "StoryVideoStartPatch", "VideoSkipVotePatch",
            // 2026-12-15: nothing under SEAMLESS COOP takes the mouse, wheel or ESC (MOD7-T69)
            "CombatInputPatch", "CombatInputBlockedPatch", "CameraInputPatch", "EscapePatch",
            "JoinedHostPatch",
            // 2026-12-12: the waiting room (MOD7-T25)
            "StayInHostLobbyPatch", "RefusedJoinEndsWaitPatch", "DirectAddressWaitPatch", "LanListPatch", "HostBeforeRestartedContractPatch",
        }.OrderBy(n => n, StringComparer.Ordinal)));
    }

    /// <summary>EarlyCoopLoadersPatch runs UCU's own arm/disarm actions, found through these AppDomain keys; turning
    /// IsCoopCombat on is what would otherwise install them, mid-load.</summary>
    [Test]
    public void UcuCoopLoaderKeysAreUnchanged()
    {
        TypeDefinition gate = Game.GetType("BattleTechPort.CombatSavesRuntimeGate");
        Assert.That(gate, Is.Not.Null, "UCU's CombatSavesRuntimeGate is gone");
        string[] keys = gate.Fields.Where(f => f.HasConstant).Select(f => f.Constant as string).ToArray();
        Assert.That(keys, Does.Contain("BattleTech.UCU.CoopCombat.v1"));
        Assert.That(keys, Does.Contain("BattleTech.UCU.CoopSaveAdapters.Arm.v1"));
        Assert.That(keys, Does.Contain("BattleTech.UCU.CoopSaveAdapters.Disarm.v1"));
        MethodDefinition setter = Game.GetType("BattleTech.Network.Client.NetworkGameInstance").Methods.Single(m => m.Name == "set_IsCoopCombat");
        Assert.That(setter.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "NoteCoopCombat"), Is.True);
    }

    /// <summary>
    /// Storage parts in a build in progress are checked out (owner, 2026-12-10: no PPC taken from under a player): UCU's
    /// Mech Lab claims them with the host on every loadout change (ValidateLoadout -> CMP11SyncClaims -> SetClaim) and
    /// rolls a drop back when another player holds the last one. The mod relies on that; this fails if UCU drops it.
    /// The lance follows the seats' gear through CampaignSetupSlot.mechGuid / pilotGuid (FixedLanceSplitPatch.FollowGear).
    /// </summary>
    [Test]
    public void UcuChecksOutStoragePartsOfABuildInProgress()
    {
        MethodDefinition validate = Game.GetType("BattleTech.UI.MechLabPanel").Methods.Single(m => m.Name == "ValidateLoadout");
        Assert.That(validate.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "CMP11SyncClaims"), Is.True);
        MethodDefinition sync = Game.GetType("BattleTech.UI.MechLabPanel").Methods.Single(m => m.Name == "CMP11SyncClaims");
        Assert.That(sync.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "SetClaim"), Is.True);
        TypeDefinition slot = Game.GetType("BattleTech.Network.CampaignSetupSlot");
        Assert.That(slot.Properties.Select(p => p.Name), Is.SupersetOf(new[] { "slot", "mechGuid", "pilotGuid" }));
    }

    /// <summary>
    /// MOD7-T10 (owner, 2026-12-12: "revisiting main menu re-adds buttons"): UCU adds its MULTIPLAYER button only when the
    /// menu has no child named "button-Multiplayer"; the mod relabels it COOP and must keep that name.
    /// </summary>
    [Test]
    public void TheMainMenuCoopButtonKeepsUcusNameSoItIsAddedOnce()
    {
        MethodDefinition add = Game.GetType("BattleTech.UI.MainMenu").Methods.Single(m => m.Name == "AddMultiplayerButton");
        Assert.That(add.Body.Instructions.Any(i => i.Operand as string == "button-Multiplayer"), Is.True, "UCU still checks the name");
        bool renames = Mod.Types.SelectMany(t => new[] { t }.Concat(t.NestedTypes)).SelectMany(t => t.Methods).Where(m => m.HasBody)
            .Any(m => m.Body.Instructions.Any(i => i.Operand as string == "button-Coop"));
        Assert.That(renames, Is.False, "the mod never renames UCU's button");
    }

    /// <summary>
    /// The guest watches the host's conversations (GuestConversationClickPatch): UCU plays the host's choice on the
    /// guest by clicking the answer itself (DriveReplay sets applyingTape around SGDialogOption.OnClick, which asks
    /// InterceptOptionClick). The patch must let that click through, so it reads both static flags by name.
    /// </summary>
    [Test]
    public void UcuReplaysTheHostsConversationChoiceThroughTheClick()
    {
        TypeDefinition story = Game.GetType("BattleTech.Network.Client.CampaignStoryClient");
        foreach (string flag in new[] { "replaying", "applyingTape" })
            Assert.That(story.Fields.Any(f => f.Name == flag && f.IsStatic && f.FieldType.FullName == "System.Boolean"), Is.True, flag);
        MethodDefinition drive = story.Methods.Single(m => m.Name == "DriveReplay");
        Assert.That(drive.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "OnClick" && r.DeclaringType.Name == "SGDialogOption"), Is.True);
        MethodDefinition click = Game.GetType("BattleTech.UI.SGDialogOption").Methods.Single(m => m.Name == "OnClick");
        Assert.That(click.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "InterceptOptionClick"), Is.True);
    }

    /// <summary>
    /// UCU 2.4.9-5B took two of the mod's co-op fixes in (the mod's FollowHostToOtherCampaignPatch and
    /// GuestsFollowHostOutOfBattlePatch are gone): a guest loads the host's other campaign fresh (FinishSet ->
    /// IsOtherCampaign -> StartOtherCampaignReload), and a battle left without its result (the host's Esc > LOAD of a
    /// ship save) sends the friends home once the host's ship is up (NotifyCombatEnded -> ArmUnresolvedReturn,
    /// PumpUnresolvedReturn sets returnPending). This fails if UCU drops either, so the patches can come back.
    /// </summary>
    [Test]
    public void UcuFollowsTheHostToAnotherCampaignAndOutOfABattleLeftByLoad()
    {
        TypeDefinition client = Game.GetType("BattleTech.Network.Client.CampaignSessionClient");
        MethodDefinition finish = client.Methods.Single(m => m.Name == "FinishSet");
        Assert.That(finish.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "IsOtherCampaign"), Is.True, "FinishSet checks for another campaign");
        Assert.That(finish.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "StartOtherCampaignReload"), Is.True, "and loads it fresh");
        TypeDefinition host = Game.GetType("BattleTech.Network.Server.CampaignSessionHost");
        MethodDefinition ended = host.Methods.Single(m => m.Name == "NotifyCombatEnded");
        Assert.That(ended.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "ArmUnresolvedReturn"), Is.True, "an unresolved battle arms the return");
        MethodDefinition pump = host.Methods.Single(m => m.Name == "PumpUnresolvedReturn");
        Assert.That(pump.Body.Instructions.Any(i => i.Operand is FieldReference f && f.Name == "returnPending" && i.OpCode == OpCodes.Stfld), Is.True, "and sends UCU's return");
    }

    /// <summary>Patches whose targets can't be read from literal strings (TargetMethods(), or a TargetMethod on a type
    /// reached by name): the UCU type and the methods each patches, checked by hand here. Each must exist (overloads are
    /// picked in the patch itself).</summary>
    static readonly Dictionary<string, (string type, string[] methods)> ByHand = new Dictionary<string, (string, string[])>
    {
        ["CrewChatCameraPatch"] = ("BattleTech.SimGameCameraController", new[] { "TransitionCamera" }),
        ["CrewChatViewPatch"] = ("BattleTech.SimGameConversationManager", new[] { "StartConversation" }),
        ["PilotEditPatch"] = ("BattleTech.UI.SGBarracksMWDetailPanel", new[] { "OnPilotConfirmAccepted", "OnDismissPiot", "CustomizePilot" }),
        ["MechBayLockRowPatch"] = ("BattleTech.UI.MechBayMechUnitElement", new[] { "SetData" }),
        ["StoryVideoStartPatch"] = ("BattleTech.SimGameState", new[] { "PlayVideo", "PlayStoryVideo" }),
        ["JoinerSkipsEndedStoryPatch"] = ("BattleTech.Network.Server.CampaignStoryMirror", new[] { "SendCurrent" }),
    };

    /// <summary>TARGET_VERSION.txt names the UCU release installed on this line (line 1 for 2.x, line 2 for 3.x), the same
    /// releases the zip's version.csv carries (owner, 2026-12-17, MOD7-T106: "make sure those stay in sync"). Fails after a
    /// UCU update until the mod has been checked against it and TARGET_VERSION.txt names it.</summary>
    [Test]
    public void TargetVersionNamesTheInstalledUcu()
    {
        string label = Path.Combine(GameFiles.UcuDir, "BattleTech_Data", "build-label.txt");
        if (!File.Exists(label)) Assert.Ignore("no build-label.txt at " + label);
        string installed = File.ReadLines(label).FirstOrDefault()?.Trim() ?? "";
        string[] target = File.ReadAllLines(Path.Combine(GameFiles.RepoRoot, "TARGET_VERSION.txt"));
        string named = (GameFiles.Is3x ? target.Skip(1).FirstOrDefault() : target.FirstOrDefault())?.Trim() ?? "";
        Assert.That(named, Is.EqualTo(installed), "TARGET_VERSION.txt line " + (GameFiles.Is3x ? 2 : 1) + " vs the installed UCU " + (GameFiles.Is3x ? "3.x" : "2.x"));
    }

    [Test]
    public void EveryPatchTargetExistsOnce()
    {
        var problems = new List<string>();
        foreach (var (patch, type, method) in Patches())
        {
            if (type == null && ByHand.TryGetValue(patch.Name, out var hand))
            {
                TypeDefinition t = Game.GetType(hand.type);
                if (t == null) { problems.Add(patch.Name + ": " + hand.type + " not in UCU"); continue; }
                foreach (string m in hand.methods)
                    if (!t.Methods.Any(x => x.Name == m)) problems.Add(patch.Name + ": " + t.Name + "." + m + " not in UCU");
                if (patch.Name == "PilotEditPatch" && Game.GetType("BattleTech.UI.SGBarracksAdvancementPanel")?.Methods.Any(x => x.Name == "OnValueClick") != true)
                    problems.Add(patch.Name + ": SGBarracksAdvancementPanel.OnValueClick not in UCU");
                continue;
            }
            if (type == null) { problems.Add(patch.Name + ": target type not in UCU"); continue; }
            int n = Targets(patch, type, method).Count;
            if (n != 1) problems.Add(patch.Name + ": " + type.Name + "." + method + " has " + n + " overloads in UCU (expected 1)");
        }
        Assert.That(problems, Is.Empty);
    }

    [Test]
    public void EveryInjectedParameterMatchesByNameAndType()
    {
        var problems = new List<string>();
        int checkedParams = 0;
        foreach (var (patch, type, methodName) in Patches())
        {
            var targets = type == null ? new List<MethodDefinition>() : Targets(patch, type, methodName);
            MethodDefinition target = targets.Count == 1 ? targets[0] : null;
            if (target == null) continue; // reported by EveryPatchTargetExistsOnce
            foreach (MethodDefinition hook in patch.Methods.Where(m => m.Name == "Prefix" || m.Name == "Postfix"))
            {
                if (hook.Name == "Prefix" && hook.ReturnType.FullName != "System.Void" && hook.ReturnType.FullName != "System.Boolean")
                    problems.Add(patch.Name + ".Prefix must return void or bool");
                foreach (ParameterDefinition p in hook.Parameters)
                {
                    checkedParams++;
                    string where = patch.Name + "." + hook.Name + "(" + p.Name + ")";
                    if (p.Name == "__instance")
                    {
                        if (target.IsStatic) problems.Add(where + ": target is static");
                        else if (Plain(p.ParameterType) != type.FullName && Plain(p.ParameterType) != "System.Object") problems.Add(where + ": is " + Plain(p.ParameterType) + ", target is " + type.FullName);
                    }
                    else if (p.Name == "__state" || p.Name == "__originalMethod" || p.Name == "__exception")
                    {
                        // Harmony's own: not the target's
                    }
                    else if (p.Name == "__result")
                    {
                        if (Plain(p.ParameterType) != target.ReturnType.FullName) problems.Add(where + ": is " + Plain(p.ParameterType) + ", target returns " + target.ReturnType.FullName);
                    }
                    else
                    {
                        ParameterDefinition orig = target.Parameters.SingleOrDefault(o => o.Name == p.Name);
                        if (orig == null) problems.Add(where + ": " + type.Name + "." + methodName + " has no parameter named " + p.Name + " (has: " + string.Join(", ", target.Parameters.Select(o => o.Name)) + ")");
                        else if (Plain(p.ParameterType) != Plain(orig.ParameterType) && Plain(p.ParameterType) != "System.Object") problems.Add(where + ": is " + Plain(p.ParameterType) + ", original is " + Plain(orig.ParameterType));
                    }
                }
            }
        }
        Assert.That(problems, Is.Empty);
        Assert.That(checkedParams >= 10, Is.True, "only " + checkedParams + " parameters checked");
    }

    /// <summary>Private UCU members the mod reaches by name (MOD7-T103): AccessTools.FieldRefAccess&lt;T, F&gt;("name"), and
    /// AccessTools.Field / Property / PropertyGetter / PropertySetter / Method (and their Declared* forms) whose type is typeof(T),
    /// AccessTools.TypeByName("Full.Name"), or a static Type field set from one of those (static readonly Type Mirror = ...), including
    /// Method's Type[] overloads. Each argument is found by walking the IL stack back from the call. Skipped, not reported: a type known
    /// only at runtime (x.GetType(), a local), a type outside UCU's game assemblies (Unity, Steamworks, ModTek), the mod's own types,
    /// and a TypeByName type this UCU doesn't have (a guarded `Mirror == null ? null : ...` lookup is checked whenever the type is there).</summary>
    [Test]
    public void EveryPrivateFieldAndMethodLookedUpByNameExists()
    {
        NameLookupScan scan = ScanNameLookups(Mod, Game, Path.GetDirectoryName(GameFiles.GameDll));
        Assert.That(scan.Problems, Is.Empty);
        Assert.That(scan.Checked >= 50, Is.True, "only " + scan.Checked + " of " + scan.Found + " name lookups checked; the IL scan may be broken");
    }

    internal sealed class NameLookupScan
    {
        public int Found, Checked;
        public readonly List<string> Problems = new List<string>(), Skipped = new List<string>(), Ok = new List<string>();
    }

    static readonly string[] LookupCalls = { "Field", "DeclaredField", "Property", "DeclaredProperty", "PropertyGetter", "DeclaredPropertyGetter",
        "PropertySetter", "DeclaredPropertySetter", "Method", "DeclaredMethod" };

    /// <summary>Every by-name lookup in the mod, checked against UCU's Assembly-CSharp (and, for TypeByName, its other BattleTech*.dll).</summary>
    internal static NameLookupScan ScanNameLookups(ModuleDefinition mod, ModuleDefinition game, string managedDir)
    {
        var scan = new NameLookupScan();
        var others = new List<ModuleDefinition>();
        foreach (string dll in Directory.GetFiles(managedDir, "BattleTech*.dll"))
            try { others.Add(ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = game.AssemblyResolver })); } catch (BadImageFormatException) { }
        var methods = mod.Types.SelectMany(AllTypes).SelectMany(t => t.Methods).Where(m => m.HasBody).ToList();

        // Static Type fields set once from typeof(T) or TypeByName("X").
        var statics = new Dictionary<string, object>();
        var ambiguous = new HashSet<string>();
        foreach (MethodDefinition m in methods)
        {
            var ins = m.Body.Instructions;
            for (int i = 0; i < ins.Count; i++)
            {
                if (ins[i].OpCode != OpCodes.Stsfld || !(ins[i].Operand is FieldReference f) || f.FieldType.FullName != "System.Type") continue;
                int[] s = ArgStarts(ins, i, 1);
                object t = s == null ? null : TypeArg(ins, s[0], i - 1, null);
                string key = f.DeclaringType.FullName + "::" + f.Name;
                if (t == null || (statics.TryGetValue(key, out object had) && TypeKey(had) != TypeKey(t))) ambiguous.Add(key);
                else statics[key] = t;
            }
        }
        foreach (string key in ambiguous) statics.Remove(key);

        foreach (MethodDefinition m in methods)
        {
            var ins = m.Body.Instructions;
            for (int i = 0; i < ins.Count; i++)
            {
                if (ins[i].OpCode != OpCodes.Call || !(ins[i].Operand is MethodReference called) || called.DeclaringType.Name != "AccessTools") continue;
                string where = m.DeclaringType.Name + "." + m.Name + ": ";
                if (called.Name == "FieldRefAccess" && called is GenericInstanceMethod g && g.GenericArguments.Count == 2 && called.Parameters.Count == 1)
                {
                    if (ins[i - 1].OpCode != OpCodes.Ldstr) continue;
                    string field = (string)ins[i - 1].Operand;
                    string what = "FieldRefAccess<" + g.GenericArguments[0].Name + ">(\"" + field + "\")";
                    scan.Found++;
                    TypeDefinition owner = LookupType(g.GenericArguments[0], mod, game, others, out string skip);
                    if (owner == null) { (skip == null ? scan.Problems : scan.Skipped).Add(where + what + ": " + (skip ?? "type not in UCU")); continue; }
                    scan.Checked++;
                    FieldDefinition fd = owner.Fields.SingleOrDefault(x => x.Name == field);
                    if (fd == null) scan.Problems.Add(where + what + ": field not in UCU");
                    else if (fd.FieldType.FullName != g.GenericArguments[1].FullName) scan.Problems.Add(where + what + ": is " + fd.FieldType.FullName + ", mod expects " + g.GenericArguments[1].FullName);
                    else scan.Ok.Add(where + what);
                    continue;
                }
                if (!LookupCalls.Contains(called.Name) || called.Parameters.Count < 2
                    || called.Parameters[0].ParameterType.FullName != "System.Type" || called.Parameters[1].ParameterType.FullName != "System.String") continue;
                int[] a = ArgStarts(ins, i, called.Parameters.Count);
                if (a == null) { scan.Skipped.Add(where + called.Name + ": arguments not followed in the IL"); continue; }
                int nameEnd = a.Length > 2 ? a[2] - 1 : i - 1;
                if (a[1] != nameEnd || ins[a[1]].OpCode != OpCodes.Ldstr) continue; // a name computed at runtime
                string name = (string)ins[a[1]].Operand;
                scan.Found++;
                object type = TypeArg(ins, a[0], a[1] - 1, statics);
                string desc = where + called.Name + "(" + (type == null ? "<runtime type>" : TypeKey(type)) + ", \"" + name + "\")";
                if (type == null) { scan.Skipped.Add(desc); continue; }
                TypeDefinition def = LookupType(type, mod, game, others, out string why);
                if (def == null) { (why == null ? scan.Problems : scan.Skipped).Add(desc + ": " + (why ?? "type not in UCU")); continue; }

                bool declaredOnly = called.Name.StartsWith("Declared");
                string kind = declaredOnly ? called.Name.Substring("Declared".Length) : called.Name;
                var chain = SelfAndBases(def, declaredOnly).ToList();
                bool wholeChain = declaredOnly || chain[chain.Count - 1].BaseType == null;
                bool ok;
                string expected = "";
                if (kind == "Field") ok = chain.Any(t => t.Fields.Any(f => f.Name == name));
                else if (kind.StartsWith("Property"))
                    ok = chain.Any(t => t.Properties.Any(p => p.Name == name && (kind == "Property" || (kind == "PropertyGetter" ? p.GetMethod != null : p.SetMethod != null)))
                        || chain.Any(t => t.Methods.Any(x => kind != "PropertySetter" && x.Name == "get_" + name || kind != "PropertyGetter" && x.Name == "set_" + name)));
                else
                {
                    List<string> args = null;
                    bool known = true;
                    if (a.Length > 2) args = TypeArrayArg(ins, a[2], (a.Length > 3 ? a[3] : i) - 1, statics, out known);
                    if (!known) { ok = chain.Any(t => t.Methods.Any(x => x.Name == name)); expected = " (any overload: parameter types not read)"; }
                    else if (args == null)
                    {
                        // No parameter types: HarmonyX takes the first type up the chain with that name, and throws if it has several.
                        TypeDefinition first = chain.FirstOrDefault(t => t.Methods.Any(x => x.Name == name));
                        ok = first != null && first.Methods.Count(x => x.Name == name) == 1;
                        expected = " (once)";
                    }
                    else
                    {
                        ok = chain.Any(t => t.Methods.Any(x => x.Name == name && x.Parameters.Count == args.Count
                            && x.Parameters.Select(p => Plain(p.ParameterType)).SequenceEqual(args)));
                        expected = "(" + string.Join(", ", args) + ")";
                    }
                }
                if (ok) { scan.Checked++; scan.Ok.Add(desc + expected); }
                else if (!wholeChain) scan.Skipped.Add(desc + ": a base type could not be read");
                else { scan.Checked++; scan.Problems.Add(desc + expected + ": not in UCU"); }
            }
        }
        return scan;
    }

    /// <summary>The UCU type a lookup names, or null with why it is skipped (null why: a typeof(T) the mod was built against that UCU lacks).</summary>
    static TypeDefinition LookupType(object type, ModuleDefinition mod, ModuleDefinition game, List<ModuleDefinition> others, out string skip)
    {
        skip = null;
        string name = TypeKey(type);
        if (mod.GetType(name) != null) { skip = "the mod's own type"; return null; }
        if (type is TypeReference r)
        {
            string scope = r.Scope.Name.Replace(".dll", "");
            if (scope != "Assembly-CSharp") { skip = "in " + scope + ", not UCU's Assembly-CSharp"; return null; }
            return game.GetType(name);
        }
        TypeDefinition def = game.GetType(name) ?? others.Select(o => o.GetType(name)).FirstOrDefault(d => d != null);
        if (def == null) skip = "type not in UCU's game assemblies (outside them, or missing from this UCU)";
        return def;
    }

    static IEnumerable<TypeDefinition> SelfAndBases(TypeDefinition t, bool declaredOnly)
    {
        while (t != null)
        {
            yield return t;
            if (declaredOnly || t.BaseType == null) yield break;
            TypeDefinition b = null;
            try { b = t.BaseType.Resolve(); } catch (Exception) { }
            if (b == null) yield break;
            t = b;
        }
    }

    /// <summary>Cecil's full name for typeof(T) or a TypeByName string (nested types with '/').</summary>
    static string TypeKey(object type) => type is TypeReference r ? r.FullName : ((string)type).Replace('+', '/');

    /// <summary>A Type argument spanning instructions s..e: typeof(T) (TypeReference), AccessTools.TypeByName("X") (string), or a static
    /// field set from one of those; null when it is only known at runtime.</summary>
    static object TypeArg(Mono.Collections.Generic.Collection<Instruction> ins, int s, int e, Dictionary<string, object> statics)
    {
        if (e == s + 1 && ins[e].Operand is MethodReference c)
        {
            if (ins[s].OpCode == OpCodes.Ldtoken && ins[s].Operand is TypeReference t && c.Name == "GetTypeFromHandle") return t;
            if (ins[s].OpCode == OpCodes.Ldstr && c.Name == "TypeByName" && c.DeclaringType.Name == "AccessTools") return (string)ins[s].Operand;
        }
        if (e == s && ins[s].OpCode == OpCodes.Ldsfld && ins[s].Operand is FieldReference f && statics != null
            && statics.TryGetValue(f.DeclaringType.FullName + "::" + f.Name, out object v)) return v;
        return null;
    }

    /// <summary>A Type[] argument spanning s..e as Cecil full names: null for ldnull (known), empty for Type.EmptyTypes, the elements
    /// of new[] { typeof(A), ... }; known false when an element is only known at runtime.</summary>
    static List<string> TypeArrayArg(Mono.Collections.Generic.Collection<Instruction> ins, int s, int e, Dictionary<string, object> statics, out bool known)
    {
        known = true;
        if (s == e && ins[s].OpCode == OpCodes.Ldnull) return null;
        if (s == e && ins[s].OpCode == OpCodes.Ldsfld && ins[s].Operand is FieldReference f && f.Name == "EmptyTypes") return new List<string>();
        var list = new List<string>();
        if (e > s && ins[s + 1].OpCode == OpCodes.Newarr)
        {
            int k = s + 2;
            while (k <= e && ins[k].OpCode == OpCodes.Dup)
            {
                int j = k + 2;
                while (j <= e && ins[j].OpCode != OpCodes.Stelem_Ref) j++;
                object t = j > e ? null : TypeArg(ins, k + 2, j - 1, statics);
                if (t == null) break;
                list.Add(TypeKey(t));
                k = j + 1;
            }
            if (k == e + 1) return list;
        }
        known = false;
        return null;
    }

    /// <summary>Where each of a call's n arguments starts, walking the stack back from the call; null if the walk crosses a branch.</summary>
    static int[] ArgStarts(Mono.Collections.Generic.Collection<Instruction> ins, int call, int n)
    {
        var starts = new int[n];
        int k = call - 1;
        for (int arg = n - 1; arg >= 0; arg--)
        {
            int need = 1;
            while (true)
            {
                if (k < 0) return null;
                Instruction x = ins[k];
                FlowControl flow = x.OpCode.FlowControl;
                if (flow == FlowControl.Branch || flow == FlowControl.Cond_Branch || flow == FlowControl.Return || flow == FlowControl.Throw) return null;
                int pops = Pops(x);
                if (pops < 0) return null;
                need = need - Pushes(x) + pops;
                k--;
                if (need == 0) { starts[arg] = k + 1; break; }
                if (need < 0) return null;
            }
        }
        return starts;
    }

    static int Pushes(Instruction x)
    {
        switch (x.OpCode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: return 0;
            case StackBehaviour.Push1_push1: return 2;
            case StackBehaviour.Varpush: return x.Operand is MethodReference r && r.ReturnType.FullName != "System.Void" ? 1 : 0;
            default: return 1;
        }
    }

    static int Pops(Instruction x)
    {
        StackBehaviour b = x.OpCode.StackBehaviourPop;
        if (b == StackBehaviour.Pop0) return 0;
        if (b == StackBehaviour.PopAll) return -1;
        if (b == StackBehaviour.Varpop)
        {
            if (!(x.Operand is MethodReference r) || x.OpCode == OpCodes.Calli) return -1;
            return r.Parameters.Count + (r.HasThis && !r.ExplicitThis && x.OpCode != OpCodes.Newobj ? 1 : 0);
        }
        return b.ToString().Split('_').Length; // Pop1, Popi_popi, Popref_popi_popi, ...
    }

    /// <summary>UCU's own behaviour the any-battle-save patches rely on.</summary>
    [Test]
    public void UcuRejoinMachineryTheModReliesOnExists()
    {
        TypeDefinition host = Game.GetType("BattleTech.Network.Server.CampaignSessionHost");
        // A rejoining player gets their launch slots back between activations, and the battle is sent to them.
        Assert.That((host.Methods).Count(m => m.Name == "RestoreRejoinSlots"), Is.EqualTo(1));
        Assert.That((host.Methods).Count(m => m.Name == "QueueRejoin"), Is.EqualTo(1));
        // TryResumeFromSave reads the co-op record the mod writes; ApplyReload turns it into the session.
        MethodDefinition resume = host.Methods.Single(m => m.Name == "TryResumeFromSave");
        Assert.That((resume.Body.Instructions).Any(i => i.Operand is MethodReference r && r.Name == "Load" && r.DeclaringType.Name == "CampaignCoopRecord"), Is.True);
        // The game calls TryResumeFromSave whenever a battle save loads.
        TypeDefinition gi = Game.GetType("BattleTech.GameInstance");
        MethodDefinition launch = gi.Methods.Single(m => m.Name == "LaunchContractFromSave");
        Assert.That((launch.Body.Instructions).Any(i => i.Operand is MethodReference r && r.Name == "TryResumeFromSave"), Is.True);
        // The co-op map the mod edits.
        TypeDefinition map = Game.GetType("BattleTech.Network.CoopUnitMap");
        foreach (string m in new[] { "BindSlot", "ReassignOwner", "get_SlotOwners", "get_GuidBySlot", "get_OwnersByUnitGuid", "get_LocalPlayerId" }) Assert.That((map.Methods).Count(x => x.Name == m), Is.EqualTo(1));
        // F5-F8 send the changed map the way UCU sends it to a rejoining player; the guest's game adopts any such map.
        Assert.That((host.Methods).Count(m => m.Name == "SendRejoinCoopState" && m.Parameters.Count == 2), Is.EqualTo(1));
        Assert.That((host.Methods).Count(m => m.Name == "RecordLaunchSlots" && m.IsPublic), Is.EqualTo(1));
        // F12 does what the game's own debug "complete all contract objectives" does.
        TypeDefinition objective = Game.GetType("BattleTech.Framework.ContractObjectiveGameLogic");
        Assert.That((objective.Methods).Count(m => m.Name == "SucceedObjective" && m.IsPublic && m.Parameters.Count == 0), Is.EqualTo(1));
        TypeDefinition debugHud = Game.GetType("BattleTech.UI.CombatDebugHUD");
        MethodDefinition debugWin = debugHud.Methods.Single(m => m.Name == "DEBUG_CompleteAllContractObjectives");
        Assert.That((debugWin.Body.Instructions).Any(i => i.Operand is MethodReference r && r.Name == "SucceedObjective"), Is.True);
        // The co-op help uses the game's own popup.
        TypeDefinition popup = Game.GetType("BattleTech.UI.GenericPopupBuilder");
        Assert.That((popup.Methods).Any(m => m.Name == "Create" && m.IsStatic && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.FullName == "System.String"), Is.True);
        Assert.That((Game.GetType("BattleTech.Network.Client.CampaignSessionClient").Methods).Any(m => m.Name == "NameOfPlayer" && m.IsStatic && m.IsPublic), Is.True);
        // Portrait borders are coloured through CombatHUDPortrait.Frame.
        Assert.That((Game.GetType("BattleTech.UI.CombatHUDPortrait").Fields).Count(f => f.Name == "Frame"), Is.EqualTo(1));
    }

    [Test]
    public void ModTekEntryPointExists()
    {
        string json = File.ReadAllText(Path.Combine(GameFiles.RepoRoot, "mod.json"));
        string entry = System.Text.RegularExpressions.Regex.Match(json, "\"DLLEntryPoint\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
        int dot = entry.LastIndexOf('.');
        TypeDefinition t = Mod.GetType(entry.Substring(0, dot));
        MethodDefinition init = t?.Methods.SingleOrDefault(m => m.Name == entry.Substring(dot + 1));
        Assert.That(init, Is.Not.Null);
        Assert.That(init.IsPublic && init.IsStatic, Is.True);
        Assert.That(init.Parameters.Select(p => p.ParameterType.FullName), Is.EqualTo(new[] { "System.String", "System.String" }));
    }
}
