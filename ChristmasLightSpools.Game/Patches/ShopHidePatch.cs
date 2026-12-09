using custom_item_mod;
using DV.Shops;
using HarmonyLib;

namespace ChristmasLightSpools.Game.Patches
{
    // The strand item only exists so placed strands save as installed gadgets; the spool places it.
    [HarmonyPatch(typeof(CustomItem), nameof(CustomItem.AddToShop))]
    public static class ShopHidePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(CustomItem __instance, Shop shop)
        {
            return __instance.Name != ItemNames.Strand;
        }
    }
}
