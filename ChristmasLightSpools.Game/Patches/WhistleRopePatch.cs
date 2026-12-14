using DV.Simulation.Controllers;
using HarmonyLib;

namespace ChristmasLightSpools.Game.Patches
{
    // Every whistle rope gets a WhistleDecoration, which puts saved lights back on it.
    [HarmonyPatch(typeof(WhistleRopeController), "Start")]
    public static class WhistleRopePatch
    {
        private static void Postfix(WhistleRopeController __instance)
        {
            if (__instance.GetComponent<WhistleDecoration>() == null)
            {
                __instance.gameObject.AddComponent<WhistleDecoration>();
            }
        }
    }
}
