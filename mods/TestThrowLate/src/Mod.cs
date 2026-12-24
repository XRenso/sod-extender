using System;
using HarmonyLib;
using SodExtender;

namespace TestThrowLate
{
    // Test fixture: the patch comes after OnLoad and not from the mod's own Harmony property.
    public class Mod : SodMod
    {
        public override void OnGameStarted(bool isNewGame)
            => new Harmony("testthrowlate.own").Patch(AccessTools.Method(typeof(Toolbox), nameof(Toolbox.NumbersToVersion)),
                postfix: new HarmonyMethod(typeof(Mod), nameof(Boom)));

        public static void Boom() => throw new Exception("boom in late patch");
    }
}
