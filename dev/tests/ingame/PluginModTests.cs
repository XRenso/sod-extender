using System;
using System.Collections;
using System.Linq;
using SodExtender;
using UnityEngine;
using static SodDevBridge.Api;

/// <summary>BepInEx plugin mods in the CatCar Lib layout. Needs [Compat] PluginMods = true, the fixtures
/// TestPluginMod and TestPluginBroken, and a loaded save.</summary>
public static class PluginModTests
{
    private static ModRecord Find(string name) => Extender.Mods.FirstOrDefault(m => m.Name == name);

    private static object Field(string type, string field)
    {
        var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(type)).FirstOrDefault(x => x != null);
        Check(t != null, type + " not found");
        return t.GetField(field).GetValue(null);
    }

    public static void TestPluginModLoads()
    {
        var mod = Find("TestPluginMod");
        Check(mod != null && mod.IsPlugin && mod.State == ModState.Loaded, "state: " + mod?.State + " " + mod?.Error);
        Check(mod.Config != null && mod.Config.Keys.Any(k => k.Key == "Setting"), "its settings reach the panel");
    }

    public static void TestSodCommonComesFromTheCore()
    {
        var where = (string)Field("TestPluginMod.Plugin", "CommonAssembly");
        Check(where.Replace('\\', '/').Contains("/Compat/SODCommon/"), where);
    }

    public static IEnumerator TestPluginPatchRunsInGameplay()
    {
        var before = (int)Field("TestPluginMod.Plugin", "Calls");
        yield return new WaitForSeconds(0.5f);
        Check((int)Field("TestPluginMod.Plugin", "Calls") > before, "its Player.Update patch must run");
    }

    /// <summary>Fixture TestPluginThrow: its prefix throws, its Harmony instance is its own.</summary>
    public static IEnumerator TestBrokenPluginIsTurnedOff()
    {
        var mod = Find("TestPluginThrow");
        Check(mod != null, "fixture TestPluginThrow is not deployed");
        var target = HarmonyLib.AccessTools.Method(typeof(Toolbox), nameof(Toolbox.GetNumbericalStringReference));
        Check(mod.State == ModState.Loaded && HarmonyLib.Harmony.GetPatchInfo(target).Prefixes.Count == 1, "before: " + mod.State + ". Restart the game");
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TestPluginThrow.ThrowingPrefix")).First(t => t != null).GetField("Armed").SetValue(null, true);
        for (var i = 0; i < 5; i++) Check(Toolbox.Instance.GetNumbericalStringReference(2) == "2", "the game's method did not run");
        yield return WaitUntil(() => mod.State == ModState.Failed, 5f);
        Check(mod.Error.Contains("boom in plugin prefix"), mod.Error);
        yield return WaitUntil(() => !mod.Error.Contains("removed later"), 30f);
        Check(HarmonyLib.Harmony.GetPatchInfo(target).Prefixes.Count == 0, "its patch must be removed");
        Check(Find("TestPluginMod").State == ModState.Loaded, "the other plugin mod stays on");
    }

    public static void TestMissingDependencyIsReported()
    {
        var mod = Find("TestPluginBroken");
        Check(mod != null && mod.State == ModState.Failed, "state: " + mod?.State);
        Check(mod.Error.Contains("no.such.plugin"), mod.Error);
    }
}
