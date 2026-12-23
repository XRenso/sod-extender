using BepInEx;
using BepInEx.Unity.IL2CPP;

namespace TestPluginBroken
{
    /// <summary>Fixture: a BepInEx plugin whose dependency does not exist. It must be reported, not loaded.</summary>
    [BepInPlugin("test.sod.pluginbroken", "TestPluginBroken", "1.0.0")]
    [BepInDependency("no.such.plugin")]
    public class Plugin : BasePlugin
    {
        public static bool Ran;
        public override void Load() => Ran = true;
    }
}
