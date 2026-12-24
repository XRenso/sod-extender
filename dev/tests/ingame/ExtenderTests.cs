using System.Collections;
using System.Linq;
using SodExtender;
using UnityEngine;
using static SodDevBridge.Api;

/// <summary>Needs the fixture mods deployed (TestBrokenLoad, TestBadPatch, TestThrowPatch, TestThrowPrefix,
/// TestThrowManual, TestThrowLate, TestOutsideWrite, TestDisabled)
/// and a loaded save, because Player.Update runs only in gameplay.</summary>
public static class ExtenderTests
{
    private static ModRecord Find(string name) => Extender.Mods.FirstOrDefault(m => m.Name == name);

    private static int Counter(string typeName)
    {
        var type = System.AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(typeName))
            .FirstOrDefault(t => t != null);
        Check(type != null, typeName + " not found");
        return (int)type.GetField("Calls").GetValue(null);
    }

    private static string CfgPath(string mod) =>
        System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "SodMods", mod + ".cfg");

    private static BepInEx.Configuration.ConfigEntry<bool> LogLineEntry() =>
        (BepInEx.Configuration.ConfigEntry<bool>)Find("ExampleMod").Config["General", "EnabledLogLine"];

    public static void TestSafeFileName()
    {
        Check(ModConfig.SafeFileName("My Mod") == "My Mod", "plain name");
        Check(ModConfig.SafeFileName("a/b:c*d") == "a_b_c_d", "invalid chars: " + ModConfig.SafeFileName("a/b:c*d"));
        Check(ModConfig.SafeFileName("x\\evil") == "x_evil" && ModConfig.SafeFileName("x/evil") == "x_evil", "path separators");
        Check(ModConfig.SafeFileName("name. ") == "name", "trailing dot/space");
        Check(ModConfig.SafeFileName("CON") == "_CON", "reserved name");
        Check(ModConfig.SafeFileName("  ") == "_" && ModConfig.SafeFileName(null) == "_", "empty name");
    }

    public static void TestSettingFileHasDefault()
    {
        var mod = Find("ExampleMod");
        Check(mod != null && mod.Config != null, "ExampleMod has no Config");
        Check(mod.Instance.Config == mod.Config, "SodMod.Config and ModRecord.Config differ");
        Check(mod.Config.ConfigFilePath == CfgPath("ExampleMod"), "wrong path: " + mod.Config.ConfigFilePath);
        Check(System.IO.File.Exists(CfgPath("ExampleMod")), "no .cfg file");
        var text = System.IO.File.ReadAllText(CfgPath("ExampleMod"));
        Check(text.Contains("[General]") && text.Contains("EnabledLogLine ="), "setting not in file: " + text);
        Check(mod.Config.Keys.Any(k => k.Key == "EnabledLogLine"), "setting not listed");
    }

    public static void TestSettingFileMatchesValue()
    {
        // The loaded value must equal the file. To prove the file is read, edit it by hand before a reload.
        var line = System.IO.File.ReadAllLines(CfgPath("ExampleMod")).First(l => l.StartsWith("EnabledLogLine ="));
        var inFile = line.Split('=')[1].Trim();
        Check(string.Equals(inFile, LogLineEntry().Value.ToString(), System.StringComparison.OrdinalIgnoreCase),
            $"file says {inFile}, loaded value is {LogLineEntry().Value}");
    }

    public static void TestSettingChangeIsSaved()
    {
        var entry = LogLineEntry();
        var old = entry.Value;
        try
        {
            entry.Value = !old;
            var text = System.IO.File.ReadAllText(CfgPath("ExampleMod"));
            Check(text.Contains("EnabledLogLine = " + (!old).ToString().ToLowerInvariant()), "change not on disk: " + text);
        }
        finally { entry.Value = old; }
    }

    public static void TestFailedModHasNoConfig()
    {
        var mod = Find("TestBrokenLoad");
        Check(mod != null && mod.Config == null, "failed mod keeps a Config object");
    }

    public static void TestExampleModLoaded()
    {
        var mod = Find("ExampleMod");
        Check(mod != null && mod.State == ModState.Loaded, "ExampleMod is not loaded: " + mod?.Error);
    }

    public static void TestOnLoadFailureIsIsolated()
    {
        var mod = Find("TestBrokenLoad");
        Check(mod != null && mod.State == ModState.Failed, "TestBrokenLoad must be Failed");
        Check(mod.Error.Contains("boom in OnLoad"), "wrong error: " + mod.Error);
    }

    public static void TestFailedModPatchesAreRemoved()
    {
        Check(Extender.Conflicts.All(c => !c.Contains("TestBrokenLoad")), "a patch of the failed mod is still applied");
    }

    public static void TestMissingMethodIsIsolated()
    {
        var mod = Find("TestBadPatch");
        Check(mod != null && mod.State == ModState.Failed, "TestBadPatch must be Failed");
    }

    public static void TestDisabledModIsNotLoaded()
    {
        Check(Find("TestDisabled") == null, "a disabled mod was loaded");
    }

    public static void TestOverlapIsReported()
    {
        var overlap = Extender.Conflicts.FirstOrDefault(c => c.StartsWith("Player.Update"));
        Check(overlap != null && overlap.Contains("ExampleMod") && overlap.Contains("TestOverlap"),
            "no overlap report: " + string.Join("; ", Extender.Conflicts));
    }

    /// <summary>Fixture TestThrowPrefix. Without [Guard] GuardPatchMethods the game's method does not run.</summary>
    public static IEnumerator TestThrowingPrefixKeepsGameMethod()
    {
        var mod = Find("TestThrowPrefix");
        Check(mod != null, "fixture TestThrowPrefix is not deployed");
        var calls = Counter("TestThrowPrefix.ThrowingPrefix");
        mod.Instance.GetType().Assembly.GetType("TestThrowPrefix.ThrowingPrefix").GetField("Armed").SetValue(null, true);
        for (var i = 1; i <= 5; i++)
            Check(!string.IsNullOrEmpty(Toolbox.Instance.ToBase26(i)), $"the game's method did not run, call {i}");
        Check(Counter("TestThrowPrefix.ThrowingPrefix") == calls + 5, "the prefix is not on the method any more: restart the game");
        yield return WaitUntil(() => mod.State == ModState.Failed, 5f);
        Check(mod.State == ModState.Failed && mod.Error.Contains("boom in prefix"), "not turned off: " + mod.Error);
    }

    /// <summary>Fixture TestThrowManual: its patch is made by hand in OnLoad.</summary>
    public static IEnumerator TestPatchMadeInOnLoadIsGuarded()
    {
        var mod = Find("TestThrowManual");
        Check(mod != null, "fixture TestThrowManual is not deployed");
        for (var i = 0; i < 3; i++) Toolbox.Instance.AddZeros(1f, 2);
        yield return WaitUntil(() => mod.State == ModState.Failed, 5f);
        Check(mod.State == ModState.Failed && mod.Error.Contains("boom in manual patch"), "not turned off: " + mod.Error);
    }

    /// <summary>Fixture TestThrowLate: patches in OnGameStarted, with its own Harmony instance.</summary>
    public static IEnumerator TestLatePatchIsGuarded()
    {
        var mod = Find("TestThrowLate");
        Check(mod != null, "fixture TestThrowLate is not deployed");
        yield return WaitUntil(() => HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(Toolbox), nameof(Toolbox.NumbersToVersion)))
            ?.Finalizers.Count > 0, 10f);
        for (var i = 0; i < 3; i++) Toolbox.Instance.NumbersToVersion(100);
        yield return WaitUntil(() => mod.State == ModState.Failed, 5f);
        Check(mod.Error.Contains("boom in late patch"), "wrong error: " + mod.Error);
        yield return WaitUntil(() => !mod.Error.Contains("removed later"), 30f);
        Check(HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(Toolbox), nameof(Toolbox.NumbersToVersion))).Postfixes.Count == 0,
            "the patch of its own Harmony instance must go too");
    }

    /// <summary>Fixture TestOutsideWrite: tries to write next to the game's LocalLow folder and to start a program.</summary>
    public static void TestOutsideWriteIsBlocked()
    {
        var mod = Find("TestOutsideWrite");
        Check(mod != null && mod.State == ModState.Loaded, "state: " + mod?.State + " " + mod?.Error);
        var result = (string)mod.Instance.GetType().GetField("Result").GetValue(null);
        Check(result == "outside: blocked, inside: written, program: blocked", result);
        Check(mod.Blocked.Count == 2 && mod.Blocked[0].Contains("sod-extender-probe.txt") && mod.Blocked[1].Contains("cmd.exe"),
            "the panel list: " + string.Join(" | ", mod.Blocked));
        Check(!System.IO.File.Exists((string)mod.Instance.GetType().GetField("Outside").GetValue(null)), "the file exists");
    }

    /// <summary>Loads a folder with a native DLL, a library that is already loaded and a second copy of ExampleMod.</summary>
    public static void TestSecondCopyIsRefused()
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var root = System.IO.Path.Combine(Application.persistentDataPath, "SodExtender", "test-mods");
        var code = System.IO.Path.Combine(root, "Code");
        var mods = (System.Collections.Generic.List<ModRecord>)typeof(Extender).GetField("_mods", Hidden).GetValue(null);
        var before = mods.Count;
        try
        {
            System.IO.Directory.CreateDirectory(code);
            foreach (var dll in new[] { "dobby.dll", "0Harmony.dll" })
                System.IO.File.Copy(System.IO.Path.Combine(BepInEx.Paths.BepInExAssemblyDirectory, dll), System.IO.Path.Combine(code, dll), true);
            System.IO.File.Copy(System.IO.Path.Combine(Find("ExampleMod").Directory, "Code", "ExampleMod.dll"),
                System.IO.Path.Combine(code, "ExampleMod.dll"), true);
            typeof(Extender).GetMethod("LoadMod", Hidden).Invoke(null, new object[] { "TestSecondCopy", root, code });
            var copy = Find("TestSecondCopy");
            Check(copy.State == ModState.Failed && copy.Error.Contains("this mod is already loaded from"), "wrong result: " + copy.Error);
            Check(Find("ExampleMod").State == ModState.Loaded, "the first copy was affected");
        }
        finally
        {
            if (mods.Count > before) mods.RemoveRange(before, mods.Count - before);
            if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true);
        }
    }

    public static IEnumerator TestPatchRunsInGameplay()
    {
        Check(Player.Instance != null, "load a save first: sod.py load \"name\"");
        var start = Counter("ExampleMod.PlayerUpdatePatch");
        yield return Wait(1f);
        Check(Counter("ExampleMod.PlayerUpdatePatch") > start, "the Player.Update patch does not run");
    }

    public static IEnumerator TestThrowingModIsTurnedOff()
    {
        Check(Player.Instance != null, "load a save first: sod.py load \"name\"");
        yield return WaitUntil(() => Find("TestThrowPatch").State == ModState.Failed, 10f);
        Check(Find("TestThrowPatch").Error.Contains("boom in patch"), "wrong error: " + Find("TestThrowPatch").Error);
        // With [Guard] DeferUnpatch the patches go after ~5 s of calm gameplay.
        yield return WaitUntil(() => !Find("TestThrowPatch").Error.Contains("(patches removed later)"), 30f);
        Check(!Find("TestThrowPatch").Error.Contains("(patches removed later)"), "deferred unpatch did not run in 30 s");

        // The patch is gone: its counter stops, and the other mods on the same method keep running.
        var throws = Counter("TestThrowPatch.ThrowingPatch");
        var example = Counter("ExampleMod.PlayerUpdatePatch");
        yield return Wait(1f);
        Check(Counter("TestThrowPatch.ThrowingPatch") == throws, "the patch of the failed mod still runs");
        Check(Counter("ExampleMod.PlayerUpdatePatch") > example, "ExampleMod stopped too");
    }
}
