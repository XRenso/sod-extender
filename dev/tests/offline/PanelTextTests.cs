using System;
using SodExtender;
using static SodOffline.Assert;

/// <summary>Words and numbers of the mods window (Pure/PanelText.cs).</summary>
public static class PanelTextTests
{
    private static void Same(string got, string want) => Check(got == want, "got: " + got + " | want: " + want);

    public static void TestWords()
    {
        Same(PanelText.Words("FixControlRoomAndSecurity"), "Fix Control Room And Security");
        Same(PanelText.Words("QoL"), "QoL");
        Same(PanelText.Words("WorldAndAI"), "World And AI");
        Same(PanelText.Words("AIBudgetMode"), "AI Budget Mode");
        Same(PanelText.Words("2. Low_End performance"), "Low End performance");
        Same(PanelText.Words(null), "");
    }

    public static void TestInternalSettings()
    {
        Check(PanelText.IsInternal("Internal. Do not edit.") && PanelText.IsInternal("Version of this file, do not change"), "internal");
        Check(!PanelText.IsInternal("Fixes internal doors") && !PanelText.IsInternal(null), "a normal setting");
    }

    public static void TestDescription()
    {
        Same(PanelText.Description("Skip Intro Start the game faster.", "Skip Intro"), "Start the game faster.");
        Same(PanelText.Description("SOD Performance makes the game smoother.", "SOD Performance"), "SOD Performance makes the game smoother.");
        Same(PanelText.Description("[b]Big[/b]\n[url=http://x]map[/url]", "Mod"), "Big map");
        var first = new string('a', 100) + " b.";
        Same(PanelText.Description(first + " " + new string('c', 100) + " " + new string('d', 60), "Mod"), first);
        Check(PanelText.Description(new string('a', 200) + " " + new string('b', 60), "Mod").EndsWith("a…"), "cut between words");
        Same(PanelText.Description(null, "Mod"), "");
        Same(PanelText.Description("Mod", "Mod"), "Mod");
    }

    public static void TestProblem()
    {
        Check(PanelText.Problem("needs a newer SOD Extender: it is made for 0.6.0").Todo.StartsWith("Update SOD Extender"), "newer");
        Same(PanelText.Problem("Could not load [A 1.0.0] because it has missing dependencies: no.such.plugin. Install the listed").What, "Another mod is missing: no.such.plugin.");
        Same(PanelText.Problem("3 errors in patches or events, last: Exception: boom").What, "Turned off: it had too many errors.");
        Same(PanelText.Problem("Exception: boom").What, "This mod did not start.");
        Same(PanelText.Problem(null).What, "This mod did not start.");
    }

    public static void TestSummary()
    {
        Same(PanelText.Summary(1, 0), "1 mod");
        Same(PanelText.Summary(5, 1), "5 mods · 1 needs attention");
        Same(PanelText.Summary(5, 2), "5 mods · 2 need attention");
        Same(PanelText.Safe("a</noparse><b>"), "<noparse>a<b></noparse>");
    }

    public static void TestSteps()
    {
        Check(PanelText.Step(false, 0, 1, 0.5) == 0.05, "0..1: " + PanelText.Step(false, 0, 1, 0.5));
        Check(PanelText.Step(true, 0, 10, 5) == 1, "whole numbers");
        Check(PanelText.Step(true, 0, 1000, 5) == 50, "0..1000");
        Check(PanelText.Step(true, null, null, 45) == 1 && PanelText.Step(true, null, null, 450) == 10, "no range");
        Check(PanelText.Step(false, null, null, 0) == 0.1, "default 0");
        Check(PanelText.Step(true, int.MinValue, int.MaxValue, 3) == 1, "a range that is no range");
    }

    public static void TestNext()
    {
        Check(PanelText.Next(0.3, 1, 0.1, 0, 1) == 0.4, "no 0.30000000000000004");
        Check(PanelText.Next(0.33, 1, 0.1, 0, 1) == 0.4 && PanelText.Next(0.33, -1, 0.1, 0, 1) == 0.3, "goes to the grid");
        Check(PanelText.Next(0.38, 1, 0.1, 0, 1) == 0.4 && PanelText.Next(0.38, -1, 0.1, 0, 1) == 0.3, "goes to the grid from above");
        Check(PanelText.Next(1, 1, 0.1, 0, 1) == 1 && PanelText.Next(0, -1, 0.1, 0, 1) == 0, "stays in the range");
        Same(PanelText.Number(1.5), "1.5");
    }
}
