using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>Where mods may change files: the game's own folders, and nothing else on the computer.</summary>
    public sealed class WriteRules
    {
        private const string GameKey = @"HKEY_CURRENT_USER\Software\ColePowered Games";
        private readonly List<string> _roots;

        public WriteRules(IEnumerable<string> folders)
            => _roots = folders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => Full(f.Trim())).Where(f => f != null)
                .Select(f => f.TrimEnd('\\', '/') + Path.DirectorySeparatorChar).ToList();

        public bool Allowed(string path)
        {
            var full = Full(path);
            if (full == null) return false;
            if (full.Equals(@"\\.\NUL", StringComparison.OrdinalIgnoreCase)) return true;
            // The folder itself counts too: creating a folder that exists is harmless.
            full = full.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return _roots.Any(r => full.StartsWith(r, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>A link inside an allowed folder must not lead out of it.</summary>
        public bool AllowedLink(string link, string target)
            => Allowed(link) && !string.IsNullOrEmpty(target) && Allowed(Path.Combine(Path.GetDirectoryName(Full(link)) ?? "", target));

        /// <summary>Web and Steam pages may open. Programs may not start: a program is not limited by these rules.</summary>
        public static bool AllowedStart(string fileName)
            => Uri.TryCreate(fileName, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "steam";

        public static bool AllowedKey(string registryKey)
            => registryKey != null && (registryKey + "\\").StartsWith(GameKey + "\\", StringComparison.OrdinalIgnoreCase);

        /// <summary>Resolves "..", "/" and short names (PROGRA~1). Null when the text is not a path.</summary>
        private static string Full(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                // Windows does not resolve ".." after this prefix, so drop it first.
                if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) path = @"\\" + path.Substring(8);
                else if (path.StartsWith(@"\\?\") || path.StartsWith(@"\??\")) path = path.Substring(4);
                return Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException) { return null; }
        }
    }
}
