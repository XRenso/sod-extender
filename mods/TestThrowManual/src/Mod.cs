using System;
using HarmonyLib;
using SodExtender;

namespace TestThrowManual
{
    // Test fixture: this patch has no [HarmonyPatch] class, so only the guard after OnLoad can see it.
    public class Mod : SodMod
    {
        public static int Calls;

        public override void OnLoad()
            => Harmony.Patch(AccessTools.Method(typeof(Toolbox), nameof(Toolbox.AddZeros)),
                postfix: new HarmonyMethod(typeof(Mod), nameof(Boom)));

        public static void Boom()
        {
            Calls++;
            throw new Exception("boom in manual patch");
        }
    }
}
