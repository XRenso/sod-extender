using System;
using System.IO;
using SodExtender;
using static SodOffline.Assert;

/// <summary>DLLs of a mod's Code/ folder (extender/SodExtender/Pure/CodeDll.cs) and the backup name of save data.</summary>
public static class CodeDllTests
{
    public static void TestReadsManagedDll()
    {
        var own = typeof(CodeDllTests).Assembly;
        var dll = CodeDll.Read(own.Location);
        Check(dll != null && dll.Name == own.GetName().Name, "name");
        Check(dll.Version == own.GetName().Version, "version");
        Check(dll.Build == own.ManifestModule.ModuleVersionId, "build id");
    }

    public static void TestNativeAndBrokenAreNotManaged()
    {
        Check(CodeDll.Read(Path.Combine(Environment.SystemDirectory, "kernel32.dll")) == null, "native DLL");
        var file = Path.GetTempFileName();
        try
        {
            Check(CodeDll.Read(file) == null, "empty file");
            File.WriteAllText(file, "not a DLL");
            Check(CodeDll.Read(file) == null, "text file");
        }
        finally { File.Delete(file); }
    }

    public static void TestTakenMessage()
    {
        var dll = new CodeDll { Name = "Mine", Build = Guid.NewGuid() };
        Check(dll.TakenBy(dll.Build, "A", "folderA").Contains("already loaded from folderA"), "same build");
        var other = dll.TakenBy(Guid.NewGuid(), "A", "folderA");
        Check(other.Contains("Mine.dll") && other.Contains("'A'"), other);
    }

    public static void TestBackupPathIsFree()
    {
        Check(SavePaths.BackupPath("a.sodmods", _ => false) == "a.sodmods.bak", "first");
        Check(SavePaths.BackupPath("a.sodmods", p => p != "a.sodmods.bak3") == "a.sodmods.bak3", "third");
    }
}
