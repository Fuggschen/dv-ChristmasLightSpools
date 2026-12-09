using System.Reflection;
using ChristmasLightSpools.Unity;
using custom_item_mod;
using DV.Customization.Gadgets;
using HarmonyLib;
using UnityModManagerNet;

namespace ChristmasLightSpools.Game
{
    public static class Main
    {
        private static UnityModManager.ModEntry Instance { get; set; } = null!;

        public static Settings Settings { get; private set; } = null!;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Instance = modEntry;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            modEntry.OnGUI = entry => Settings.Draw(entry);
            modEntry.OnSaveGUI = entry => Settings.Save(entry);

            var harmony = new Harmony(modEntry.Info.Id);
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            CustomGadgetBaseMap.RegisterGadgetImplementation(
                typeof(LightStrandProxy),
                typeof(LightStrandGadget),
                (custom_item_components.GadgetBase source, ref GadgetBase target) =>
                {
                    if (source is LightStrandProxy proxy && target is LightStrandGadget strand)
                    {
                        strand.tubeMaterial = proxy.tubeMaterial;
                        strand.wireMaterial = proxy.wireMaterial;
                    }
                });

            Log("Loaded");
            return true;
        }

        public static void Log(string message) => Instance.Logger.Log(message);

        public static void Error(string message) => Instance.Logger.Error(message);
    }
}
