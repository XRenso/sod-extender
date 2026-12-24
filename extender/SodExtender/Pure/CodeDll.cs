using System;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>What a DLL in a mod's Code/ folder says about itself. Reading it does not load it.</summary>
    public sealed class CodeDll
    {
        public string Name;
        public Version Version;
        /// <summary>Different for each build. The same value means the same build.</summary>
        public Guid Build;

        /// <summary>Null when the file is not a .NET assembly (a native DLL). A file that cannot be opened throws.</summary>
        public static CodeDll Read(string path)
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            try
            {
                using var pe = new PEReader(file);
                if (!pe.HasMetadata) return null;
                var md = pe.GetMetadataReader();
                if (!md.IsAssembly) return null;
                var assembly = md.GetAssemblyDefinition();
                return new CodeDll
                {
                    Name = md.GetString(assembly.Name),
                    Version = assembly.Version,
                    Build = md.GetGuid(md.GetModuleDefinition().Mvid),
                };
            }
            catch (BadImageFormatException) { return null; }
        }

        /// <summary>Why a mod cannot load when another mod already owns a DLL with this name.</summary>
        public string TakenBy(Guid loadedBuild, string otherName, string otherDirectory)
            => loadedBuild == Build
                ? $"this mod is already loaded from {otherDirectory}: keep one copy"
                : $"{Name}.dll is already loaded by the mod '{otherName}' ({otherDirectory}): keep one copy, or rename the DLL";
    }
}
