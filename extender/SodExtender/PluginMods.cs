using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace SodExtender
{
    /// <summary>Loads mods that are ordinary BepInEx plugins (folder layout of CatCar Lib: workshop-loader.json + plugins/).
    /// BepInEx itself loads them, right after its own plugins: such mods may patch the title screen,
    /// so they cannot wait for the game's mod list. A change in the Mods menu works from the next start.</summary>
    internal static class PluginMods
    {
        private const string GameAppId = "986130";
        private const string CommonAssembly = "SOD.Common";
        private static readonly string CommonFolder = Path.Combine("Compat", "SODCommon");

        private static ManualLogSource _log;
        private static string _coreItemId;
        private static string[] _coreDirs;

        internal static void Init(ManualLogSource log, string coreItemId, string coreDirOverride)
        {
            _log = log;
            _coreItemId = coreItemId;
            _coreDirs = new[]
            {
                coreDirOverride,
                WorkshopRoot() is { } root && coreItemId.Length > 0 ? Path.Combine(root, coreItemId, "Core") : "",
                // Not under plugins/: BepInEx would load SOD.Common from there at every start.
                Path.Combine(Paths.BepInExRootPath, "SodExtender"),
            };
            IL2CPPChainloader.Instance.Finished += LoadAll;
        }

        private static string WorkshopRoot()
        {
            var steamapps = Directory.GetParent(Paths.GameRootPath)?.Parent?.FullName;
            return steamapps == null ? null : Path.Combine(steamapps, "workshop", "content", GameAppId);
        }

        private static void LoadAll()
        {
            try
            {
                var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "AppData", "LocalLow", "ColePowered Games", "Shadows of Doubt", "Mods");
                var mods = PluginModRules.Discover(WorkshopRoot(), local, _coreItemId).Where(m => m.Enabled).ToList();
                if (mods.Count == 0) return;

                foreach (var other in mods.Where(PluginModRules.IsCatCarLib).ToList())
                {
                    // A second mod loader. Its library is useful only to mods built against it.
                    if (mods.Any(m => m != other && m.Error == null && PluginModRules.References(m.PluginsDirectory, "CatCarLib", "CatCarLib.Unity"))) continue;
                    mods.Remove(other);
                    _log.LogInfo("CatCar Lib is not loaded: SOD Extender loads its mods");
                }

                var usable = mods.Where(m => m.Error == null).ToList();
                var folders = usable.Select(m => m.PluginsDirectory).ToList();
                if (NeedsCommon(folders)) AddCommon(folders);
                foreach (var folder in folders)
                {
                    TypeLoader.SearchDirectories.Add(folder);
                    Extender.AddResolveFolder(folder);
                }

                var chain = IL2CPPChainloader.Instance;
                var errorsBefore = chain.DependencyErrors.Count;
                if (folders.Count > 0) chain.LoadPlugins(folders.ToArray());
                var errors = chain.DependencyErrors.Skip(errorsBefore).ToList();

                foreach (var mod in mods)
                {
                    var plugin = mod.Error == null ? Loaded(mod, chain.Plugins.Values) : null;
                    var error = plugin != null ? null : mod.Error ?? Problem(mod, errors);
                    Extender.AddPluginMod(mod.Name, mod.Directory, error, (plugin?.Instance as BasePlugin)?.Config);
                }
                Extender.PluginModsDone();
            }
            catch (Exception ex)
            {
                _log.LogError("Loading of BepInEx plugin mods stopped: " + ex);
            }
        }

        private static bool NeedsCommon(List<string> folders)
            => !IL2CPPChainloader.Instance.Plugins.Values.Any(p => Path.GetFileNameWithoutExtension(p.Location) == CommonAssembly)
               && !folders.Any(f => Directory.GetFiles(f, CommonAssembly + ".dll", SearchOption.AllDirectories).Length > 0)
               && folders.Any(f => PluginModRules.References(f, CommonAssembly));

        private static void AddCommon(List<string> folders)
        {
            var dir = _coreDirs.Where(d => !string.IsNullOrEmpty(d)).Select(d => Path.Combine(d, CommonFolder)).FirstOrDefault(Directory.Exists);
            if (dir == null) { _log.LogError("A mod needs SOD.Common, but it is not in the extender core folder"); return; }
            _log.LogInfo("A mod needs SOD.Common: loading " + dir);
            folders.Insert(0, dir);
        }

        private static PluginInfo Loaded(PluginMod mod, IEnumerable<PluginInfo> plugins)
        {
            var root = Path.GetFullPath(mod.PluginsDirectory).TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
            return plugins.FirstOrDefault(p => p.Instance != null && p.Location != null &&
                Path.GetFullPath(p.Location).StartsWith(root, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>BepInEx logs the exact error of a plugin; dependency errors are also kept in a list.</summary>
        private static string Problem(PluginMod mod, List<string> errors)
            => errors.FirstOrDefault(e => e.Contains("[" + mod.Name + " ", StringComparison.OrdinalIgnoreCase))
               ?? "no plugin of this mod loaded (already installed another way, or see BepInEx/LogOutput.log)";
    }
}
