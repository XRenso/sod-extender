using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SodExtender
{
    /// <summary>The game's own mod list: on or off and the load order. The game keeps both in the ModSettings.txt of each mod,
    /// so its Mods screen and our window always show the same.</summary>
    internal static class GameMods
    {
        private static string _firstOrder;

        /// <summary>All mods of the game in load order, also those that are off or have no code.</summary>
        internal static List<ModSettingsData> All()
        {
            var result = new List<ModSettingsData>();
            var list = ModLoader.Instance == null ? null : ModLoader.Instance.sortedModsList;
            for (var i = 0; list != null && i < list.Count; i++)
                if (list[i] != null) result.Add(list[i]);
            return result;
        }

        internal static string Folder(ModSettingsData mod) => mod.GetContentDirectory();

        internal static bool HasCode(ModSettingsData mod)
        {
            var folder = Folder(mod);
            return !string.IsNullOrEmpty(folder) && Directory.Exists(Path.Combine(folder, Extender.CodeFolder));
        }

        /// <summary>A mod in the CatCar Lib format, but not CatCar Lib itself.</summary>
        internal static bool HasPlugins(ModSettingsData mod)
        {
            var folder = Folder(mod);
            if (string.IsNullOrEmpty(folder) || HasCode(mod)) return false;
            var manifest = Path.Combine(folder, PluginModRules.Manifest);
            return File.Exists(manifest) && !PluginModRules.IsCatCarLib(PluginModRules.Parse(folder, File.ReadAllText(manifest)));
        }

        internal static void SetEnabled(ModSettingsData mod, bool on)
        {
            mod.enabled = on;
            mod.SaveSettings();
            Extender.LogInfo($"{mod.name}: {(on ? "on" : "off")} after a restart");
            RefreshGameScreen();
        }

        /// <summary>Puts the mod at the place of another one.</summary>
        internal static void Move(ModSettingsData mod, ModSettingsData place)
        {
            var all = All();
            _firstOrder ??= Order(all);
            var moved = LoadOrder.Move(all, IndexOf(all, mod), IndexOf(all, place));
            var numbers = LoadOrder.Numbers(all.Select(m => m.loadOrderValue));
            var list = ModLoader.Instance.sortedModsList;
            for (var i = 0; i < moved.Count; i++)
            {
                list[i] = moved[i];
                if (moved[i].loadOrderValue == numbers[i]) continue;
                moved[i].loadOrderValue = numbers[i];
                moved[i].SaveSettings();
            }
            RefreshGameScreen();
        }

        /// <summary>The player moved a mod in this session, and it is not back at its old place.</summary>
        internal static bool OrderChanged => _firstOrder != null && _firstOrder != Order(All());

        private static string Order(List<ModSettingsData> mods) => string.Join("|", mods.Select(m => m.directory));

        private static int IndexOf(List<ModSettingsData> mods, ModSettingsData mod) => mods.FindIndex(m => m.Pointer == mod.Pointer);

        /// <summary>The rows of the game's own list: the on/off picture and the order.</summary>
        private static void RefreshGameScreen()
        {
            try
            {
                var rows = ModController.Instance == null ? null : ModController.Instance.spawnedModElements;
                if (rows == null) return;
                var byMod = new Dictionary<IntPtr, ModEntryController>();
                for (var i = 0; i < rows.Count; i++)
                    if (rows[i] != null && rows[i].mod != null) byMod[rows[i].mod.Pointer] = rows[i];
                foreach (var mod in All())
                {
                    if (!byMod.TryGetValue(mod.Pointer, out var row)) continue;
                    row.StateRefresh();
                    row.transform.SetAsLastSibling();
                }
            }
            catch (Exception ex) { Extender.LogWarning("The game's mod list was not refreshed: " + ex.Message); } // the files are right
        }
    }
}
