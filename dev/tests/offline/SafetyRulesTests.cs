using System;
using System.IO;
using System.Linq;
using SodExtender;
using static SodOffline.Assert;

/// <summary>Where mods may write (Pure/WriteRules.cs) and the check for a newer extender (Pure/ApiUse.cs).</summary>
public static class SafetyRulesTests
{
    private static readonly WriteRules Rules = new(new[] { @"C:\Games\SoD", @"D:\Data\SoD\", "", null });

    public static void TestInsideIsAllowed()
    {
        foreach (var p in new[] { @"C:\Games\SoD\a.txt", @"c:\games\sod\BepInEx\config\x.cfg", "D:/Data/SoD/Save/x.sodb", @"C:\Games\SoD", @"\\?\C:\Games\SoD\a.txt", @"C:\Games\SoD\x\..\a.txt", "NUL" })
            Check(Rules.Allowed(p), p);
    }

    public static void TestOutsideIsBlocked()
    {
        foreach (var p in new[] { @"C:\Games\SoD2\a.txt", @"C:\Games\a.txt", @"C:\Games\SoD\..\a.txt", @"\\?\C:\Games\SoD\..\a.txt", @"C:\Users\me\Documents\a.docx",
            @"\\server\share\a", @"\\?\UNC\server\share\a", @"\\.\PhysicalDrive0", "", null })
            Check(!Rules.Allowed(p), p ?? "null");
        Check(!new WriteRules(new string[0]).Allowed(@"C:\a"), "no folders: nothing is allowed");
    }

    public static void TestLinksStayInside()
    {
        Check(Rules.AllowedLink(@"C:\Games\SoD\l", "a.txt"), "relative inside");
        Check(!Rules.AllowedLink(@"C:\Games\SoD\l", @"..\..\Users"), "relative outside");
        Check(!Rules.AllowedLink(@"C:\Games\SoD\l", @"C:\Users"), "outside");
    }

    public static void TestProgramsAndKeys()
    {
        Check(WriteRules.AllowedStart("https://steamcommunity.com/x") && WriteRules.AllowedStart("steam://run/1"), "pages open");
        foreach (var p in new[] { "cmd.exe", @"C:\Windows\explorer.exe", "file:///C:/Windows/notepad.exe", "ms-settings:", "", null })
            Check(!WriteRules.AllowedStart(p), p ?? "null");
        Check(WriteRules.AllowedKey(@"HKEY_CURRENT_USER\Software\ColePowered Games\Shadows of Doubt"), "the game's key");
        Check(!WriteRules.AllowedKey(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run") && !WriteRules.AllowedKey(@"HKEY_CURRENT_USER\Software\ColePowered Games2"), "other keys");
    }

    public static void TestApiUse()
    {
        var own = typeof(SafetyRulesTests).Assembly.Location;
        var name = typeof(Enumerable).Assembly.GetName().Name; // System.Linq: this test DLL uses it
        var use = ApiUse.Read(own, name);
        Check(use != null && use.Uses.Any(u => u.Type == "System.Linq.Enumerable" && u.Member == "Any"), "finds the used method");
        Check(use.Missing(typeof(Enumerable).Assembly) == null, "nothing is missing: " + use.Missing(typeof(Enumerable).Assembly));
        Check(use.Problem(typeof(Enumerable).Assembly, "0.5.0") == null, "a newer build with nothing missing still loads");
        Check(ApiUse.Read(own, "NoSuchLibrary") == null, "does not use it");
    }

    public static void TestApiProblemText()
    {
        var use = new ApiUse { BuiltWith = new Version(0, 6, 0, 0) };
        use.Uses.Add(("System.String", "Length"));
        Check(use.Missing(typeof(string).Assembly) == null, "exists");
        use.Uses.Add(("System.String", "NoSuch"));
        Check(use.Missing(typeof(string).Assembly) == "System.String.NoSuch", "member");
        var text = use.Problem(typeof(string).Assembly, "0.5.0");
        Check(text.Contains("made for SOD Extender 0.6.0") && text.Contains("you have 0.5.0"), text);
        Check(!use.IsNewer("0.6.0") && use.IsNewer("0.5.9"), "version compare");
    }
}
