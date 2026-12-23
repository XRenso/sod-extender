using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>A mod folder that ships ordinary BepInEx plugins and a workshop-loader.json (the CatCar Lib layout).</summary>
    public sealed class PluginMod
    {
        public string Name;
        public string Directory;
        /// <summary>Full path of the folder with the plugin DLLs, always inside <see cref="Directory"/>.</summary>
        public string PluginsDirectory;
        public bool Enabled;
        /// <summary>Not null: the mod cannot load, and why.</summary>
        public string Error;
    }

    public static class PluginModRules
    {
        public const string Manifest = "workshop-loader.json";

        /// <summary>Finds plugin mods in the Workshop folder of the game and in the local Mods folder.
        /// The game writes its on/off state of a Workshop mod to Mods/workshop_&lt;id&gt;/ModSettings.txt.</summary>
        public static List<PluginMod> Discover(string workshopRoot, string localMods, string ownItemId)
        {
            var found = new List<PluginMod>();
            foreach (var dir in Folders(workshopRoot))
            {
                var id = Path.GetFileName(dir);
                if (id == ownItemId) continue;
                var state = localMods == null ? null : Path.Combine(localMods, "workshop_" + id, "ModSettings.txt");
                Add(found, dir, state);
            }
            foreach (var dir in Folders(localMods))
                Add(found, dir, Path.Combine(dir, "ModSettings.txt"));
            return found;
        }

        private static void Add(List<PluginMod> found, string dir, string stateFile)
        {
            var manifest = Path.Combine(dir, Manifest);
            // A folder with Code/ is a SOD Extender mod: loading its plugins too would run the mod twice.
            if (!File.Exists(manifest) || System.IO.Directory.Exists(Path.Combine(dir, "Code"))) return;
            var mod = Parse(dir, ReadText(manifest));
            mod.Enabled = IsEnabled(stateFile == null ? null : ReadText(stateFile));
            if (mod.Error == null && !System.IO.Directory.Exists(mod.PluginsDirectory))
                mod.Error = "the plugins folder is missing";
            found.Add(mod);
        }

        public static PluginMod Parse(string dir, string json)
        {
            var mod = new PluginMod { Directory = dir, Name = Path.GetFileName(dir.TrimEnd('/', '\\')) };
            try
            {
                using var doc = JsonDocument.Parse(json ?? "");
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) { mod.Error = Manifest + " is not an object"; return mod; }
                if (Text(root, "Name") is { Length: > 0 } name) mod.Name = name;
                if (!root.TryGetProperty("Schema", out var s) || s.ValueKind != JsonValueKind.Number || !s.TryGetInt32(out var schema) || schema != 1)
                { mod.Error = "unknown Schema in " + Manifest; return mod; }
                var relative = Text(root, "PluginsDirectory");
                mod.PluginsDirectory = Inside(dir, string.IsNullOrWhiteSpace(relative) ? "plugins" : relative);
                if (mod.PluginsDirectory == null) mod.Error = "PluginsDirectory points outside the mod folder";
            }
            catch (JsonException) { mod.Error = Manifest + " is not valid JSON"; }
            return mod;
        }

        /// <summary>Default is on: the game has no state file yet for a new subscription.</summary>
        public static bool IsEnabled(string settingsJson)
        {
            if (string.IsNullOrWhiteSpace(settingsJson)) return true;
            try
            {
                using var doc = JsonDocument.Parse(settingsJson);
                return doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("enabled", out var e) || e.ValueKind != JsonValueKind.False;
            }
            catch (JsonException) { return true; }
        }

        /// <summary>True when a DLL in the folder references one of the assemblies, e.g. "SOD.Common". Does not load the DLLs.</summary>
        public static bool References(string dir, params string[] assemblyNames)
        {
            foreach (var dll in System.IO.Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
            {
                try
                {
                    using var pe = new PEReader(File.OpenRead(dll));
                    if (!pe.HasMetadata) continue;
                    var md = pe.GetMetadataReader();
                    if (md.AssemblyReferences.Any(h => assemblyNames.Contains(md.GetString(md.GetAssemblyReference(h).Name)))) return true;
                }
                catch (Exception ex) when (ex is BadImageFormatException || ex is IOException || ex is InvalidOperationException) { }
            }
            return false;
        }

        /// <summary>CatCar Lib's own Workshop item: a mod loader that has the same layout as its mods.</summary>
        public static bool IsCatCarLib(PluginMod mod)
            => mod.Error == null && File.Exists(Path.Combine(mod.PluginsDirectory, "CatCarLib.Mod.dll"));

        private static string Inside(string dir, string relative)
        {
            if (Path.IsPathRooted(relative)) return null;
            var root = Path.GetFullPath(dir).TrimEnd('/', '\\') + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(root, relative));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        private static string Text(JsonElement root, string key)
            => root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static string ReadText(string file)
        {
            try { return File.Exists(file) ? File.ReadAllText(file) : null; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        private static IEnumerable<string> Folders(string root)
            => root != null && System.IO.Directory.Exists(root)
                ? System.IO.Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
                : Enumerable.Empty<string>();
    }
}
