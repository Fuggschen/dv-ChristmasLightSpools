using System.Collections.Generic;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // Lights the tube segment by segment. The tube's uv.y runs 0..1 along the rope (StrandRope sets
    // uvScale 1), so a 1 x N emission map gives N segments. All strands read the same clock, so strands
    // with the same pattern blink in step.
    public class LightPatternDriver : MonoBehaviour
    {
        private const float SegmentLength = 0.1f;
        private const int MinSegments = 4;
        private const float UpdateInterval = 1f / 30f;
        private const float LightRange = 2.5f;
        // Real light intensity per unit of glow brightness.
        private const float LightIntensityFactor = 0.4f;

        private Renderer? tubeRenderer;
        private Material? material;
        private readonly List<Light> lights = new List<Light>();
        private float appliedBrightness = -1f;
        private Texture2D? texture;
        private Color32[] pixels = new Color32[0];
        private LightColor color;
        private LightPattern pattern;
        private bool dirty = true;
        private float nextUpdate;

        public LightColor CurrentColor
        {
            get => color;
            set { color = value; ApplyTint(); dirty = true; }
        }

        public LightPattern CurrentPattern
        {
            get => pattern;
            set { pattern = value; dirty = true; }
        }

        // For a rope whose uv.y runs 0..1 over its current length: shows only the segments that length
        // holds, so a preview set up for the longest strand keeps segments of SegmentLength while short.
        // Standard applies the main texture scale to the emission map too.
        public void ShowLength(float length)
        {
            if (material == null || pixels.Length == 0) return;
            float shown = Mathf.Clamp01(length / (pixels.Length * SegmentLength));
            material.mainTextureScale = new Vector2(1f, Mathf.Max(shown, 1f / pixels.Length));
        }

        public static int SegmentsFor(float length)
        {
            return Mathf.Max(MinSegments, Mathf.RoundToInt(length / SegmentLength));
        }

        // Lights material slot materialIndex of the renderer with a copy of template; vertex uv.y picks the
        // segment, 0..1 over all segments.
        public void Setup(Renderer renderer, int materialIndex, Material template, int segments, LightColor lightColor, LightPattern lightPattern)
        {
            texture = new Texture2D(1, segments, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "[christmas light segments]",
            };
            pixels = new Color32[segments];

            // The bundled material already has emission on; only its map and color change here.
            material = new Material(template);
            material.SetTexture("_EmissionMap", texture);
            var materials = renderer.sharedMaterials;
            // A freshly added renderer has no material slots yet.
            if (materials.Length <= materialIndex)
            {
                System.Array.Resize(ref materials, materialIndex + 1);
            }
            materials[materialIndex] = material;
            renderer.sharedMaterials = materials;
            tubeRenderer = renderer;

            color = lightColor;
            pattern = lightPattern;
            ApplyTint();
            dirty = true;
        }

        // Adds real lights at the given points, in this object's local space. They are switched on and off
        // with the setting.
        public void AddLights(IEnumerable<Vector3> localPositions)
        {
            foreach (var position in localPositions)
            {
                var go = new GameObject("[christmas light]");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = position;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = LightRange;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lights.Add(light);
            }
            dirty = true;
        }

        private void Update()
        {
            if (texture == null || material == null) return;

            float brightness = Main.Settings.Brightness;
            if (brightness != appliedBrightness)
            {
                appliedBrightness = brightness;
                material.SetColor("_EmissionColor", Color.white * brightness);
                dirty = true;
            }

            bool lightsOn = Main.Settings.RealLights && lights.Count > 0;
            if (lights.Count > 0 && lights[0].enabled != lightsOn)
            {
                foreach (var light in lights) light.enabled = lightsOn;
                dirty = true;
            }

            // A static strand only needs redrawing when its color or pattern changes.
            if (!dirty && (pattern == LightPattern.Static || Time.time < nextUpdate)) return;
            // The rope solver turns the renderer off while the tube is outside the view.
            bool tubeSeen = tubeRenderer != null && tubeRenderer.enabled && tubeRenderer.isVisible;
            if (!tubeSeen && !lightsOn) return;
            nextUpdate = Time.time + UpdateInterval;
            dirty = false;

            float time = Time.time;
            Color sum = Color.clear;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = LightColors.SegmentColor(color, i) * Brightness(pattern, i, pixels.Length, time);
                pixels[i] = pixel;
                sum += pixel;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);

            if (lightsOn)
            {
                // One color for all lights: the strand's average, so a dark phase dims them too.
                Color average = sum / pixels.Length;
                average.a = 1f;
                foreach (var light in lights)
                {
                    light.color = average;
                    light.intensity = brightness * LightIntensityFactor;
                }
            }
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (texture != null) Destroy(texture);
        }

        private void ApplyTint()
        {
            if (material == null) return;
            Color tint = LightColors.TubeTint(color);
            tint.a = material.color.a;
            material.color = tint;
        }

        private static float Brightness(LightPattern pattern, int segment, int segments, float time)
        {
            switch (pattern)
            {
                case LightPattern.SlowFade:
                    return 0.1f + 0.9f * (0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2f / 4f));
                case LightPattern.Blink:
                    return Mathf.Repeat(time, 1f) < 0.5f ? 1f : 0f;
                case LightPattern.Alternate:
                    return (segment + Mathf.FloorToInt(time)) % 2 == 0 ? 1f : 0f;
                case LightPattern.Chase:
                    // A lit segment every fourth, moving 8 segments a second.
                    return (segment - Mathf.FloorToInt(time * 8f)) % 4 == 0 ? 1f : 0.1f;
                case LightPattern.Twinkle:
                {
                    // Each segment flickers at its own rate and phase, fixed by its index.
                    float rate = 1.5f + Hash(segment) * 2f;
                    float phase = Hash(segment + segments) * Mathf.PI * 2f;
                    float wave = Mathf.Max(0f, Mathf.Sin(time * rate + phase));
                    return 0.25f + 0.75f * wave * wave * wave * wave;
                }
                case LightPattern.Wave:
                    return 0.15f + 0.85f * (0.5f + 0.5f * Mathf.Sin((segment / 10f - time * 0.5f) * Mathf.PI * 2f));
                default:
                    return 1f;
            }
        }

        // Stable pseudo random 0..1 per integer.
        private static float Hash(int n)
        {
            uint x = (uint)n * 747796405u + 2891336453u;
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return x / (float)uint.MaxValue;
        }
    }
}
