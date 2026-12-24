using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>Which parts of a library a DLL uses. Reading it does not load the DLL.
    /// It finds a mod made for a newer SOD Extender before the mod breaks in the middle of the game.</summary>
    public sealed class ApiUse
    {
        /// <summary>Version of the library the DLL was built with. 0.0.0.0 for SOD Extender before 0.5.0.</summary>
        public Version BuiltWith;
        /// <summary>Type and member name; the member is null for the type itself.</summary>
        public readonly List<(string Type, string Member)> Uses = new();

        /// <summary>Null when the DLL does not use the library.</summary>
        public static ApiUse Read(string path, string library)
        {
            using var pe = new PEReader(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            var md = pe.GetMetadataReader();
            var use = new ApiUse();
            foreach (var handle in md.AssemblyReferences)
            {
                var reference = md.GetAssemblyReference(handle);
                if (md.GetString(reference.Name) == library) use.BuiltWith = reference.Version;
            }
            if (use.BuiltWith == null) return null;

            foreach (var handle in md.TypeReferences)
                if (NameIn(md, handle, library) is { } type) use.Uses.Add((type, null));
            foreach (var handle in md.MemberReferences)
            {
                var member = md.GetMemberReference(handle);
                if (member.Parent.Kind == HandleKind.TypeReference && NameIn(md, (TypeReferenceHandle)member.Parent, library) is { } type)
                    use.Uses.Add((type, md.GetString(member.Name)));
            }
            return use;
        }

        /// <summary>The first used part that the library does not have, or null.</summary>
        public string Missing(Assembly library)
        {
            const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            foreach (var (name, member) in Uses)
            {
                var type = library.GetType(name);
                if (type == null) return name;
                if (member != null && !type.GetMember(member, All).Any()) return name + "." + member;
            }
            return null;
        }

        /// <summary>The text for the player. Null: nothing is missing.</summary>
        public string Problem(Assembly library, string libraryVersion)
        {
            var missing = Missing(library);
            if (missing == null) return null;
            var madeFor = IsNewer(libraryVersion) ? $"it is made for SOD Extender {BuiltWith.ToString(3)}" : $"it uses {missing}";
            return $"needs a newer SOD Extender: {madeFor}, and you have {libraryVersion}. Update SOD Extender";
        }

        public bool IsNewer(string libraryVersion) => BuiltWith > new Version(libraryVersion + ".0");

        /// <summary>"Namespace.Outer+Inner", or null when the type is not from the library.</summary>
        private static string NameIn(MetadataReader md, TypeReferenceHandle handle, string library)
        {
            var type = md.GetTypeReference(handle);
            var name = md.GetString(type.Name);
            if (type.ResolutionScope.Kind == HandleKind.TypeReference)
                return NameIn(md, (TypeReferenceHandle)type.ResolutionScope, library) is { } outer ? outer + "+" + name : null;
            if (type.ResolutionScope.Kind != HandleKind.AssemblyReference) return null;
            var from = md.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope);
            if (md.GetString(from.Name) != library) return null;
            var space = md.GetString(type.Namespace);
            return space.Length == 0 ? name : space + "." + name;
        }
    }
}
