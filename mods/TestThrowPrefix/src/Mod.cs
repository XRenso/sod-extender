using System;
using HarmonyLib;
using SodExtender;

namespace TestThrowPrefix
{
    public class Mod : SodMod { }

    // Test fixture: without the guard on patch methods, ToBase26 would not run and would return null.
    [HarmonyPatch(typeof(Toolbox), nameof(Toolbox.ToBase26))]
    public static class ThrowingPrefix
    {
        public static int Calls;
        public static bool Armed; // the game calls ToBase26 while it loads: the test decides when to throw
        public static bool Prefix()
        {
            if (!Armed) return true;
            Calls++;
            throw new Exception("boom in prefix");
        }
    }
}
