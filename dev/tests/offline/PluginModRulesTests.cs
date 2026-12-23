using System;
using System.IO;
using System.Linq;
using SodExtender;
using static SodOffline.Assert;

/// <summary>Discovery of BepInEx plugin mods (extender/SodExtender/Pure/PluginModRules.cs).</summary>
public static class PluginModRulesTests
{
    private const string Good = "{\"Schema\":1,\"Name\":\"A mod\",\"Version\":\"1.0\",\"PluginsDirectory\":\"plugins\"}";
    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "mod1");

    public static void TestParseGood()
    {
        var m = PluginModRules.Parse(Dir, Good);
        Check(m.Error == null && m.Name == "A mod" && m.PluginsDirectory == Path.Combine(Dir, "plugins"), m.Error ?? m.PluginsDirectory);
    }

    public static void TestParseBad()
    {
        Check(PluginModRules.Parse(Dir, "nope").Error != null, "not json");
        Check(PluginModRules.Parse(Dir, null).Error != null, "missing");
        Check(PluginModRules.Parse(Dir, "[]").Error != null, "not an object");
        Check(PluginModRules.Parse(Dir, Good.Replace(":1,", ":2,")).Error != null, "unknown schema");
        Check(PluginModRules.Parse(Dir, "nope").Name == "mod1", "the folder name stays as the name");
    }

    public static void TestPluginsFolderCannotEscape()
    {
        foreach (var bad in new[] { "..", "../mod10", "plugins/../../x", "C:/Windows", "/x", "." })
            Check(PluginModRules.Parse(Dir, Good.Replace("\"plugins\"", "\"" + bad + "\"")).Error != null, bad);
    }

    public static void TestEnabledState()
    {
        Check(PluginModRules.IsEnabled(null), "no state file yet: on");
        Check(PluginModRules.IsEnabled("{\"enabled\": true}"), "on");
        Check(!PluginModRules.IsEnabled("{\"enabled\": false}"), "off");
        Check(PluginModRules.IsEnabled("broken"), "broken file: on");
    }

    public static void TestDiscover()
    {
        var root = Path.Combine(Path.GetTempPath(), "sod-offline-" + Guid.NewGuid().ToString("N"));
        try
        {
            string ws = Path.Combine(root, "ws"), local = Path.Combine(root, "local");
            Mod(Path.Combine(ws, "1")); Mod(Path.Combine(ws, "2")); Mod(Path.Combine(ws, "3")); Mod(Path.Combine(ws, "99"));
            Directory.CreateDirectory(Path.Combine(ws, "3", "Code"));
            Directory.CreateDirectory(Path.Combine(ws, "4"));
            Directory.CreateDirectory(Path.Combine(local, "workshop_2"));
            File.WriteAllText(Path.Combine(local, "workshop_2", "ModSettings.txt"), "{\"enabled\": false}");
            Mod(Path.Combine(local, "Mine"));
            var got = PluginModRules.Discover(ws, local, "99");
            var text = string.Join(",", got.Select(m => Path.GetFileName(m.Directory) + (m.Enabled ? "+" : "-")));
            Check(text == "1+,2-,Mine+", text);
            Check(!PluginModRules.IsCatCarLib(got[0]), "an ordinary mod");
            File.WriteAllText(Path.Combine(ws, "1", "plugins", "CatCarLib.Mod.dll"), "");
            Check(PluginModRules.IsCatCarLib(got[0]), "the other loader");
            Check(PluginModRules.Discover(Path.Combine(root, "none"), null, "").Count == 0, "missing folders");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    public static void TestReferences()
    {
        var here = Path.GetDirectoryName(typeof(PluginModRulesTests).Assembly.Location);
        Check(PluginModRules.References(here, "System.Runtime"), "a real reference");
        Check(!PluginModRules.References(here, "SOD.Common"), "no such reference");
    }

    private static void Mod(string dir)
    {
        Directory.CreateDirectory(Path.Combine(dir, "plugins"));
        File.WriteAllText(Path.Combine(dir, "workshop-loader.json"), Good);
    }
}
