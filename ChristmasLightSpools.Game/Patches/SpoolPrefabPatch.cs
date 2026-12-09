using custom_item_mod;
using HarmonyLib;

namespace ChristmasLightSpools.Game.Patches
{
    // custom_item_mod builds the item prefab inside the CustomItem constructor. Adding components right
    // after puts them on every instance, bought or loaded from a save.
    [HarmonyPatch(typeof(CustomItem), MethodType.Constructor)]
    [HarmonyPatch(new[]
    {
        typeof(CustomItemInfo), typeof(UnityEngine.GameObject), typeof(UnityEngine.Sprite), typeof(UnityEngine.Sprite),
        typeof(UnityEngine.GameObject), typeof(System.Collections.Generic.List<Shop>), typeof(bool), typeof(bool), typeof(bool),
    })]
    public static class SpoolPrefabPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CustomItem __instance)
        {
            switch (__instance.Name)
            {
                case ItemNames.Spool: AddSpool(__instance, StrandStyle.Tube, StrandSize.Thin); break;
                case ItemNames.ThickSpool: AddSpool(__instance, StrandStyle.Tube, StrandSize.Thick); break;
                case ItemNames.BulbSpool: AddSpool(__instance, StrandStyle.Bulbs, StrandSize.Thin); break;
                case ItemNames.ThickBulbSpool: AddSpool(__instance, StrandStyle.Bulbs, StrandSize.Thick); break;
            }
            if (__instance.Name == ItemNames.Strand)
            {
                __instance.ItemPrefab.AddComponent<StrandItemGuard>();
            }
        }

        private static void AddSpool(CustomItem item, StrandStyle style, StrandSize size)
        {
            var spool = item.ItemPrefab.AddComponent<SpoolController>();
            spool.style = style;
            spool.size = size;
        }
    }
}
