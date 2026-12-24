using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace SodExtender
{
    public enum ModState { Loaded, Failed }

    public sealed class ModRecord
    {
        public string Name { get; internal set; }
        /// <summary>Unique in this session: settings file name, Harmony id suffix, save data section. See ModConfig.UniqueKey.</summary>
        public string Key { get; internal set; }
        public string Directory { get; internal set; }
        public ModState State { get; internal set; }
        public string Error { get; internal set; }
        public SodMod Instance { get; internal set; }
        /// <summary>True: a BepInEx plugin mod (see PluginMods). It has no Instance, events, save data or run-time guard.</summary>
        public bool IsPlugin { get; internal set; }
        private readonly List<string> _blocked = new();
        /// <summary>What the mod tried to do outside the game and could not. See WriteGuard.</summary>
        public IReadOnlyList<string> Blocked { get { lock (_blocked) return _blocked.ToList(); } }
        /// <summary>False: this action is already in the list.</summary>
        internal bool AddBlocked(string action)
        {
            lock (_blocked)
            {
                if (_blocked.Count >= 50 || _blocked.Contains(action)) return false;
                _blocked.Add(action);
                return true;
            }
        }
        /// <summary>The mod's settings (same object as SodMod.Config). Null if the mod failed to load.</summary>
        public BepInEx.Configuration.ConfigFile Config { get; internal set; }
    }

    /// <summary>Finds code mods in the game's mod list and loads them, one failure at a time.</summary>
    public static class Extender
    {
        public const string CodeFolder = "Code";
        internal const string OwnerPrefix = "sodmod.";

        private static readonly List<ModRecord> _mods = new();
        private static readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> _codeDirs = new();
        private static readonly HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> _conflicts = new();
        /// <summary>The DLL with the SodMod class of each mod. A second copy of it must not load.</summary>
        private static readonly Dictionary<Assembly, ModRecord> _modDlls = new();
        private static ManualLogSource _log;

        /// <summary>All code mods the extender tried to load, in load order.</summary>
        public static IReadOnlyList<ModRecord> Mods => _mods;

        /// <summary>Methods patched by more than one mod: "Type.Method: ModA, ModB".</summary>
        public static IReadOnlyList<string> Conflicts => _conflicts;

        internal static void Init(ManualLogSource log)
        {
            _log = log;
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromModFolders;
        }

        /// <summary>The game can list mods several times (Workshop items arrive late),
        /// so a mod folder loads only the first time it appears.</summary>
        internal static void ScanGameMods()
        {
            var list = ModLoader.Instance == null ? null : ModLoader.Instance.sortedModsList;
            if (list == null) return;

            var changed = false;
            for (var i = 0; i < list.Count; i++)
            {
                var entry = list[i];
                if (entry == null || !entry.enabled) continue;
                var directory = entry.GetContentDirectory();
                if (string.IsNullOrEmpty(directory)) continue;
                var code = Path.Combine(directory, CodeFolder);
                if (!System.IO.Directory.Exists(code) || !_seen.Add(Path.GetFullPath(code))) continue;

                var name = string.IsNullOrEmpty(entry.name) ? Path.GetFileName(directory.TrimEnd('/', '\\')) : entry.name;
                _codeDirs.Add(code);
                LoadMod(name, directory, code);
                changed = true;
            }

            if (!changed) return;
            FindConflicts();
            WriteReport();
        }

        internal static void AddResolveFolder(string folder) => _codeDirs.Add(folder);

        /// <summary>Lists a BepInEx plugin mod in the report and the panel, before it loads.</summary>
        internal static ModRecord AddPluginMod(string name, string directory)
        {
            var record = new ModRecord { Name = name, Key = ModConfig.UniqueKey(name, directory, _keys), Directory = directory, IsPlugin = true };
            _mods.Add(record);
            return record;
        }

        /// <summary>error null = loaded.</summary>
        internal static void PluginModLoaded(ModRecord record, string error, BepInEx.Configuration.ConfigFile config)
        {
            record.State = error == null ? ModState.Loaded : ModState.Failed;
            record.Error = error;
            record.Config = config;
            if (error == null) _log.LogInfo($"Loaded plugin mod {record.Name}");
            else _log.LogError($"Plugin mod {record.Name} is off: {error}");
        }

        internal static void PluginModsDone() => WriteReport();

        private static void LoadMod(string name, string directory, string code)
        {
            var key = ModConfig.UniqueKey(name, directory, _keys);
            if (key != ModConfig.SafeFileName(name))
                _log.LogWarning($"Mod name '{name}' is used by another mod: this one uses the key '{key}' for settings and save data");
            var record = new ModRecord { Name = name, Key = key, Directory = directory };
            _mods.Add(record);
            var harmony = new Harmony(OwnerPrefix + key);
            try
            {
                var assemblies = LoadDlls(name, code, out var taken);
                var modTypes = assemblies.SelectMany(a => a.GetTypes())
                    .Where(t => t.IsSubclassOf(typeof(SodMod)) && !t.IsAbstract).ToList();
                if (modTypes.Count == 0 && taken != null) throw new ModLoadException(taken);
                if (modTypes.Count != 1)
                    throw new ModLoadException($"expected 1 SodMod class, found {modTypes.Count}");
                _modDlls[modTypes[0].Assembly] = record;

                foreach (var assembly in assemblies)
                {
                    PatchGuard.Register(assembly, record, harmony);
                    PatchGuard.ProtectPatchMethods(assembly); // before PatchAll, see there
                }
                foreach (var assembly in assemblies) harmony.PatchAll(assembly);
                PatchGuard.Protect(harmony);

                var mod = (SodMod)Activator.CreateInstance(modTypes[0]);
                mod.Name = name;
                mod.Key = key;
                mod.Directory = directory;
                mod.Harmony = harmony;
                mod.Log = BepInEx.Logging.Logger.CreateLogSource(name);
                mod.Config = new BepInEx.Configuration.ConfigFile(ModConfig.PathFor(key), true);
                record.Config = mod.Config;
                mod.OnLoad();
                PatchGuard.Protect(harmony); // patches the mod made by hand in OnLoad

                record.Instance = mod;
                record.State = ModState.Loaded;
                _log.LogInfo($"Loaded mod {name}");
                Events.CatchUp(record);
            }
            catch (Exception ex)
            {
                // Undo a partial load: a half-patched mod is worse than a missing mod.
                var unpatch = TryUnpatch(record, harmony);
                var cause = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                // Its own message does not name the missing DLL, the inner one does.
                if (cause is ReflectionTypeLoadException types)
                    cause = types.LoaderExceptions.FirstOrDefault(e => e != null) ?? cause;
                record.Config = null; // the .cfg file stays on disk, the object is dropped
                record.State = ModState.Failed;
                record.Error = (cause is ModLoadException ? "" : cause.GetType().Name + ": ") + cause.Message + unpatch;
                _log.LogError($"Mod {name} failed to load and is off: {cause}");
            }
        }

        /// <summary>Loads the .NET DLLs of Code/. One process holds one DLL of a name, so a DLL that is already loaded
        /// is not loaded again: a shared library is reused. taken = the reason, if the loaded one is another mod.</summary>
        private static List<Assembly> LoadDlls(string mod, string code, out string taken)
        {
            taken = null;
            var result = new List<Assembly>();
            foreach (var path in System.IO.Directory.GetFiles(code, "*.dll"))
            {
                var file = Path.GetFileName(path);
                var dll = CodeDll.Read(path);
                if (dll == null)
                {
                    _log.LogInfo($"Mod {mod}: {file} is not a .NET DLL, the mod loads it itself");
                    continue;
                }
                var loaded = Loaded(dll.Name);
                if (loaded == null)
                {
                    CheckApi(mod, path);
                    result.Add(Assembly.LoadFrom(path));
                    continue;
                }
                if (_modDlls.TryGetValue(loaded, out var other))
                    taken = dll.TakenBy(loaded.ManifestModule.ModuleVersionId, other.Name, other.Directory);
                else if (loaded.GetName().Version != dll.Version)
                    _log.LogWarning($"Mod {mod} brings {dll.Name} {dll.Version}, but {loaded.GetName().Version} is already loaded and will be used");
            }
            return result;
        }

        /// <summary>Our own reason not to load a mod. The player sees the text without the exception name.</summary>
        private sealed class ModLoadException : Exception { public ModLoadException(string message) : base(message) { } }

        /// <summary>Throws when the DLL uses a part of the SodMod API that this version does not have.</summary>
        private static void CheckApi(string mod, string path)
        {
            ApiUse use = null;
            string problem = null;
            try
            {
                use = ApiUse.Read(path, "SodExtender");
                problem = use?.Problem(typeof(Extender).Assembly, Plugin.Version);
            }
            catch (Exception ex) { _log.LogWarning($"Mod {mod}: could not check its SOD Extender version: {ex.Message}"); } // the mod may still work
            if (problem != null) throw new ModLoadException(problem);
            if (use != null && use.IsNewer(Plugin.Version))
                _log.LogWarning($"Mod {mod} is made for SOD Extender {use.BuiltWith.ToString(3)}, this is {Plugin.Version}: update SOD Extender if the mod does not work");
        }

        private static Assembly Loaded(string name)
            => AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => !a.IsDynamic && string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>harmony is null for a plugin mod: its patches are found by its DLLs.</summary>
        private static string TryUnpatch(ModRecord record, Harmony harmony)
        {
            try
            {
                harmony?.UnpatchSelf();
                PatchGuard.RemovePatches(record);
                return "";
            }
            catch (Exception ex)
            {
                _log.LogError($"Could not remove patches of {record.Name}: {ex}");
                return " (patches not removed)";
            }
        }

        /// <summary>Turns off a mod that failed at run time. PatchGuard calls this outside the patched methods.</summary>
        internal static void TurnOff(ModRecord record, Harmony harmony, string reason, bool unpatchNow)
        {
            record.State = ModState.Failed;
            record.Error = reason + (unpatchNow ? TryUnpatch(record, harmony) : " (patches removed later)");
            _log.LogError($"Mod {record.Name} is off for this session: {reason}");
            FindConflicts();
            WriteReport();
        }

        /// <summary>Deferred part of TurnOff (flag [Guard] DeferUnpatch): removes the patches when the game is calm.</summary>
        internal static void FinishTurnOff(ModRecord record, Harmony harmony)
        {
            var unpatch = TryUnpatch(record, harmony);
            record.Error = record.Error.Replace(" (patches removed later)", unpatch);
            _log.LogInfo($"Mod {record.Name}: deferred unpatch done{unpatch}");
            FindConflicts();
            WriteReport();
        }

        /// <summary>WriteGuard stopped something. Can run on any thread, so the report waits for Tick.</summary>
        internal static void OnBlocked(string action)
        {
            var record = PatchGuard.OwnerOf(new System.Diagnostics.StackTrace());
            if (record != null && !record.AddBlocked(action)) return;
            _log.LogWarning($"Blocked: {(record == null ? "a mod" : "mod " + record.Name)} tried to {action}. [Safety] BlockOutsideWrites = false allows it");
            _reportOld = true;
        }

        private static volatile bool _reportOld;

        internal static void Tick()
        {
            if (!_reportOld) return;
            _reportOld = false;
            WriteReport();
        }

        internal static void LogError(string message) => _log.LogError(message);
        internal static void LogInfo(string message) => _log.LogInfo(message);
        internal static void LogWarning(string message) => _log.LogWarning(message);

        private static void FindConflicts()
        {
            _conflicts.Clear();
            foreach (var method in Harmony.GetAllPatchedMethods())
            {
                var owners = Harmony.GetPatchInfo(method).Owners
                    .Where(o => o.StartsWith(OwnerPrefix))
                    .Select(o => o.Substring(OwnerPrefix.Length))
                    .Distinct().ToList();
                if (owners.Count < 2) continue;
                var line = $"{method.DeclaringType?.Name}.{method.Name}: {string.Join(", ", owners)}";
                _conflicts.Add(line);
                _log.LogWarning("Patch overlap: " + line);
            }
        }

        private static void WriteReport()
        {
            try
            {
                var text = new StringBuilder();
                text.AppendLine("Extender\t" + Plugin.Version + "\tcore: " + Plugin.Source);
                foreach (var m in _mods)
                    text.AppendLine($"{m.State}\t{m.Name}\t{m.Error}");
                foreach (var m in _mods)
                    foreach (var action in m.Blocked)
                        text.AppendLine($"Blocked\t{m.Name}\t{action}");
                foreach (var c in _conflicts)
                    text.AppendLine("Overlap\t" + c);
                var folder = Path.Combine(Application.persistentDataPath, "SodExtender");
                System.IO.Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "report.txt"), text.ToString());
            }
            catch (Exception ex)
            {
                _log.LogWarning("Could not write the report: " + ex.Message);
            }
        }

        /// <summary>Lets a mod ship its own dependency DLLs in Code/.</summary>
        private static Assembly ResolveFromModFolders(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            // Another version of a library that is already loaded: .NET refuses to load a second one.
            var loaded = Loaded(name);
            if (loaded != null) return loaded;
            var file = name + ".dll";
            foreach (var dir in _codeDirs)
            {
                var path = Path.Combine(dir, file);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        }
    }
}
