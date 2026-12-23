using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace TestPluginMod
{
    /// <summary>Fixture: an ordinary BepInEx plugin in the CatCar Lib layout that needs SOD.Common.</summary>
    [BepInPlugin("test.sod.pluginmod", "TestPluginMod", "1.0.0")]
    [BepInDependency("Venomaus.SOD.Common")]
    public class Plugin : BasePlugin
    {
        public static int Calls;
        public static string CommonVersion;
        public static ConfigEntry<bool> Setting;

        public override void Load()
        {
            Setting = Config.Bind("General", "Setting", true, "Shown in the SOD Extender panel.");
            CommonVersion = SOD.Common.Plugin.PLUGIN_VERSION;
            CommonAssembly = typeof(SOD.Common.Lib).Assembly.Location;
            new Harmony("test.sod.pluginmod").PatchAll(typeof(PlayerUpdate));
        }

        public static string CommonAssembly;
    }

    [HarmonyPatch(typeof(Player), "Update")]
    internal static class PlayerUpdate
    {
        private static void Postfix() => Plugin.Calls++;
    }
}
