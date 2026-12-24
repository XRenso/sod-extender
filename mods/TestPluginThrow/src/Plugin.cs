using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace TestPluginThrow
{
    /// <summary>Fixture: a BepInEx plugin in the CatCar Lib layout with a prefix that throws.</summary>
    [BepInPlugin("test.sod.pluginthrow", "TestPluginThrow", "1.0.0")]
    public class Plugin : BasePlugin
    {
        public override void Load() => new Harmony("test.sod.pluginthrow").PatchAll(typeof(ThrowingPrefix));
    }

    [HarmonyPatch(typeof(Toolbox), nameof(Toolbox.GetNumbericalStringReference))]
    public static class ThrowingPrefix
    {
        public static bool Armed; // the test decides when to throw
        public static bool Prefix()
        {
            if (Armed) throw new Exception("boom in plugin prefix");
            return true;
        }
    }
}
