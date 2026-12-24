using System;
using System.Linq;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

// A mod remembers the version it was built with: see Pure/ApiUse.cs.
[assembly: System.Reflection.AssemblyVersion(SodExtender.Plugin.Version)]

namespace SodExtender
{
    /// <summary>The extender core. Not a BepInEx plugin itself: the loader (SodExtender.Loader, GUID sod.extender)
    /// picks this DLL (bundled or from the Workshop) and calls <see cref="Start"/>.</summary>
    public static class Plugin
    {
        public const string Version = "0.5.1";

        /// <summary>The loader contract: Start(BasePlugin). Change only with a new loader; core.json "api" must match.</summary>
        public const int ApiMajor = 1;

        /// <summary>Config sod.extender: the "SOD Extender" button on the Mods screen.</summary>
        internal static bool PanelEnabled { get; private set; }

        /// <summary>Config sod.extender [Guard] DeferUnpatch, default true since 2026-11-17: see PatchGuard.Tick.</summary>
        internal static bool DeferUnpatch { get; private set; }

        /// <summary>Config sod.extender [Guard] GuardPatchMethods, default true: see PatchGuard.ProtectPatchMethods.</summary>
        internal static bool GuardPatchMethods { get; private set; }

        /// <summary>Config sod.extender [Guard] GuardPluginMods, default true: turn off a broken plugin mod too.</summary>
        internal static bool GuardPluginMods { get; private set; }

        /// <summary>Where this core came from, for the report ("bundled" or "workshop ..."). Set by the loader.</summary>
        public static string Source { get; private set; } = "bundled";

        private static bool _started;

        /// <summary>Called once by the loader from its BasePlugin.Load. Uses the host's config file and log.</summary>
        public static void Start(BasePlugin host, string source)
        {
            if (_started) return;
            _started = true;
            Source = source ?? "bundled";
            Extender.Init(host.Log);
            PanelEnabled = host.Config.Bind("Panel", "Enabled", true,
                "Show the SOD Extender status button on the Mods screen.").Value;
            DeferUnpatch = host.Config.Bind("Guard", "DeferUnpatch", true,
                "Remove the patches of a mod turned off at run time only after 5 s of calm gameplay, not at once. " +
                "An immediate unpatch during a save load could freeze the game. Set false for the old behaviour.").Value;
            GuardPatchMethods = host.Config.Bind("Guard", "GuardPatchMethods", true,
                "Catch errors inside each patch of a mod, so a broken mod cannot stop the game's own method " +
                "or the patches of other mods. Set false if a mod works only without it.").Value;
            GuardPluginMods = host.Config.Bind("Guard", "GuardPluginMods", true,
                "Turn off a mod made for CatCar Lib after 3 errors in its patches, like the other mods.").Value;
            try { BlockOutsideWrites(host); }
            catch (Exception ex) { host.Log.LogError("BlockOutsideWrites is not working: " + ex); }
            ConsoleWindow.Apply(host.Log, host.Config.Bind("Console", "Show", false,
                "Show the black BepInEx log window. The log file is written either way. Works from the next start.").Value);
            if (host.Config.Bind("Compat", "PluginMods", true,
                    "Load Workshop and local mods that are ordinary BepInEx plugins (made for CatCar Lib: workshop-loader.json).").Value)
                PluginMods.Init(host.Log, Setting(host, "WorkshopItemId"), Setting(host, "DirOverride"));
            new Harmony("sod.extender").PatchAll(typeof(Plugin).Assembly);
            ClassInjector.RegisterTypeInIl2Cpp<ExtenderBehaviour>();
            var go = new GameObject("SodExtender");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<ExtenderBehaviour>();
            host.Log.LogInfo($"SOD Extender {Version} ready (core: {Source})");
        }

        /// <summary>Must run before any mod loads. See WriteGuard for its limits.</summary>
        private static void BlockOutsideWrites(BasePlugin host)
        {
            var on = host.Config.Bind("Safety", "BlockOutsideWrites", true,
                "Mods cannot change files outside the game's folders, start programs or change the registry. " +
                "This limits the damage of a bad mod. It is not a full protection: install only mods you trust.").Value;
            var extra = host.Config.Bind("Safety", "AllowedFolders", "",
                "More folders that mods may change, separated by ';'. Example: C:\\Users\\me\\Documents\\SoD maps").Value;
            if (!on) return;
            var workshop = System.IO.Path.GetFullPath(System.IO.Path.Combine(Paths.GameRootPath, "..", "..", "workshop", "content", "986130"));
            var rules = new WriteRules(new[] { Paths.GameRootPath, Application.persistentDataPath, System.IO.Path.GetTempPath(), workshop }.Concat(extra.Split(';')));
            var open = WriteGuard.Install(new Harmony("sod.extender.safety"), rules, Extender.OnBlocked);
            if (open.Length > 0) host.Log.LogWarning("BlockOutsideWrites does not cover: " + string.Join(", ", open));
        }

        /// <summary>A [Core] setting that the loader has already bound.</summary>
        private static string Setting(BasePlugin host, string key)
            => host.Config.TryGetEntry<string>("Core", key, out var entry) ? entry.Value.Trim() : "";
    }

    /// <summary>Runs when the game has finished listing local, mod.io and Workshop mods.</summary>
    [HarmonyPatch(typeof(ModLoader), nameof(ModLoader.GetModsComplete))]
    internal static class GetModsCompletePatch
    {
        private static void Postfix()
        {
            try
            {
                Extender.ScanGameMods();
            }
            catch (Exception ex)
            {
                // The extender must never break the game's own mod list.
                BepInEx.Logging.Logger.CreateLogSource("SOD Extender").LogError(ex);
            }
        }
    }
}
