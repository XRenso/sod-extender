using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace SodExtender
{
    /// <summary>Flag [Safety] BlockOutsideWrites: a mod cannot change files outside the game's folders, start programs
    /// or change the registry. It patches the few .NET methods that all such calls go through. The game itself is
    /// IL2CPP code and does not use them.
    /// This is NOT a security boundary: native code (DllImport, a native DLL) and the game's own IL2CPP file classes
    /// go around it, and reading files stays possible. It stops mistakes and simple harmful mods.</summary>
    internal static class WriteGuard
    {
        private static WriteRules _rules;
        /// <summary>What was blocked, for the log and the panel. Called on the thread of the mod.</summary>
        private static Action<string> _blocked;

        /// <summary>Returns the entry points that could not be covered (a .NET update), normally none.</summary>
        internal static string[] Install(Harmony harmony, WriteRules rules, Action<string> blocked)
        {
            _rules = rules;
            _blocked = blocked;
            var core = typeof(object).Assembly;
            var files = core.GetType("System.IO.FileSystem");
            var process = typeof(Process);
            var key = typeof(Microsoft.Win32.RegistryKey);
            var hooks = new (Type Type, string Method, string Prefix)[]
            {
                (core.GetType("Microsoft.Win32.SafeHandles.SafeFileHandle"), "Open", nameof(Open)),
                (files, "CopyFile", nameof(Copy)),
                (files, "ReplaceFile", nameof(Replace)),
                (files, "MoveFile", nameof(Move)),
                (files, "MoveDirectory", nameof(Move)),
                (files, "DeleteFile", nameof(Change)),
                (files, "RemoveDirectory", nameof(Change)),
                (files, "CreateDirectory", nameof(Change)),
                (files, "SetAttributes", nameof(Change)),
                (files, "OpenHandleToWriteAttributes", nameof(Change)),
                (files, "Encrypt", nameof(Encrypt)),
                (files, "Decrypt", nameof(Encrypt)),
                // .NET inlines FileSystem.CreateSymbolicLink and Process.StartCore: a patch there never runs.
                (typeof(File), "CreateSymbolicLink", nameof(Link)),
                (typeof(Directory), "CreateSymbolicLink", nameof(Link)),
                (typeof(FileSystemInfo), "CreateAsSymbolicLink", nameof(LinkInfo)),
                (process, "StartWithCreateProcess", nameof(Start)),
                (process, "StartWithShellExecuteEx", nameof(Start)),
                (key, "SetValueCore", nameof(Key)),
                (key, "DeleteValueCore", nameof(Key)),
                (key, "DeleteSubKeyCore", nameof(Key)),
                (key, "DeleteSubKeyTreeCore", nameof(Key)),
            };
            return hooks.Where(h => !Hook(harmony, h.Type, h.Method, h.Prefix)).Select(h => h.Method).ToArray();
        }

        private static bool Hook(Harmony harmony, Type type, string method, string prefix)
        {
            try
            {
                const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
                var own = typeof(WriteGuard).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static);
                var names = own.GetParameters().Select(p => p.Name).Where(n => !n.StartsWith("__")).ToArray();
                var target = type.GetMethods(All).Single(m => m.Name == method && names.All(n => m.GetParameters().Any(p => p.Name == n)));
                harmony.Patch(target, prefix: new HarmonyMethod(own));
                return true;
            }
            catch (Exception) { return false; }
        }

        private static void Open(string fullPath, FileMode mode, FileAccess access, FileOptions options)
        {
            if (mode != FileMode.Open || access != FileAccess.Read || (options & FileOptions.DeleteOnClose) != 0) Check(fullPath);
        }

        private static void Change(string fullPath) => Check(fullPath);
        private static void Encrypt(string path) => Check(path);
        private static void Copy(string destFullPath) => Check(destFullPath);

        private static void Move(string sourceFullPath, string destFullPath)
        {
            Check(sourceFullPath);
            Check(destFullPath);
        }

        private static void Replace(string sourceFullPath, string destFullPath, string destBackupFullPath)
        {
            Move(sourceFullPath, destFullPath);
            if (destBackupFullPath != null) Check(destBackupFullPath);
        }

        private static void Link(string path, string pathToTarget)
        {
            if (!_rules.AllowedLink(path, pathToTarget)) Block("make a link from " + path + " to " + pathToTarget);
        }

        private static void LinkInfo(FileSystemInfo __instance, string pathToTarget) => Link(__instance.FullName, pathToTarget);

        private static void Start(ProcessStartInfo startInfo)
        {
            if (!WriteRules.AllowedStart(startInfo.FileName)) Block("start the program " + startInfo.FileName);
        }

        private static void Key(Microsoft.Win32.RegistryKey __instance)
        {
            if (!WriteRules.AllowedKey(__instance.Name)) Block("change the registry key " + __instance.Name);
        }

        private static void Check(string path)
        {
            if (!_rules.Allowed(path)) Block("change " + path);
        }

        private static void Block(string action)
        {
            try { _blocked(action); }
            catch (Exception) { } // the report must not replace the block
            throw new UnauthorizedAccessException("SOD Extender did not let a mod " + action);
        }
    }
}
