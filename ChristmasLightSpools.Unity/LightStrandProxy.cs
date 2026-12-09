using custom_item_components;
using UnityEngine;

namespace ChristmasLightSpools.Unity
{
    public class LightStrandProxy : GadgetBase
    {
        [Tooltip("Standard shader, Fade mode with emission enabled. The runtime swaps only the emission map and color.")]
        public Material? tubeMaterial;

        [Tooltip("Standard shader, opaque. Wire and bulb sockets of the bulb strand; the runtime adds the twist texture.")]
        public Material? wireMaterial;
    }
}
