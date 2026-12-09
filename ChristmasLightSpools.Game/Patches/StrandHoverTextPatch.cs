using DV.Utils;
using HarmonyLib;

namespace ChristmasLightSpools.Game.Patches
{
    // Vanilla shows hover texts for the empty hand here; this adds one for mounted strands.
    [HarmonyPatch(typeof(ItemInteractionTextScanNonVr), "Update")]
    public static class StrandHoverTextPatch
    {
        [HarmonyPostfix]
        public static void Postfix(ItemInteractionTextScanNonVr __instance)
        {
            var grabber = __instance.grabber;
            if (grabber == null || grabber.IsGrabbing() || !grabber.Raycaster.AnythingHit) return;

            var collider = grabber.Raycaster.CurrentlyHit.collider;
            if (collider == null) return;
            var strand = collider.GetComponentInParent<LightStrandGadget>();
            if (strand == null) return;

            SingletonBehaviour<InteractionTextControllerNonVr>.Instance.DisplayText(Texts.ChangePattern(strand.Pattern));
        }
    }
}
