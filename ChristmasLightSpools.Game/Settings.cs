using UnityModManagerNet;

namespace ChristmasLightSpools.Game
{
    // Read live: brightness and real lights apply to placed strands at once.
    public class Settings : UnityModManager.ModSettings, IDrawable
    {
        [Draw("Glow brightness", DrawType.Slider, Min = 0.5f, Max = 5f, Precision = 1)]
        public float Brightness = 2f;

        [Draw("Strands light up their surroundings (costs performance)")]
        public bool RealLights = false;

        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

        public void OnChange() { }
    }
}
