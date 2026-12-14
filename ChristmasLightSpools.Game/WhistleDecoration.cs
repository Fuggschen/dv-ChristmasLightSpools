using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DV.Utils;
using Newtonsoft.Json.Linq;
using Obi;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    public struct WhistleLights
    {
        public StrandStyle Style;
        public LightColor Color;
        public LightPattern Pattern;
    }

    // Christmas lights on a steam loco's whistle ropes. Only the look changes: the ropes keep their physics,
    // so the whistle still works. WhistleRopePatch adds one to every whistle. The cab interior holding the
    // ropes loads and unloads with the player's distance, so each new instance reads its lights from the
    // save data, and every change is written there at once.
    public class WhistleDecoration : MonoBehaviour
    {
        private const string SaveKey = "christmasLightsWhistles";
        private const string StyleKey = "style";
        private const string ColorKey = "color";
        private const string PatternKey = "pattern";

        public static readonly List<WhistleDecoration> All = new List<WhistleDecoration>();

        private readonly List<RopeLights> ropes = new List<RopeLights>();
        private string? carGuid;

        public WhistleLights? Lights { get; private set; }

        private void OnEnable() => All.Add(this);

        private void OnDisable() => All.Remove(this);

        private IEnumerator Start()
        {
            // The controller activates the ropes on its first frame. Lights sized for a rope without its
            // length yet would get a single bulb or segment.
            ObiRope? first;
            while ((first = GetComponentInChildren<ObiRope>()) == null || !IsReady(first))
            {
                yield return null;
            }
            // The pull rope hangs from the whistle rope in the same solver, not always under this object.
            // A solver may serve the whole cab, so only ropes of this car count.
            var car = TrainCar.Resolve(gameObject);
            var found = GetComponentsInChildren<ObiRope>()
                .Concat(first.Solver != null ? first.Solver.actors.OfType<ObiRope>() : Enumerable.Empty<ObiRope>())
                .Where(r => r != null && TrainCar.Resolve(r.gameObject) == car)
                .Distinct()
                .ToList();
            while (found.Any(r => r != null && !IsReady(r)))
            {
                yield return null;
            }
            foreach (var rope in found)
            {
                if (rope != null) ropes.Add(new RopeLights(rope));
            }

            carGuid = car?.CarGUID;
            Main.Log($"Whistle on {carGuid}: " + string.Join("; ", ropes.Select(r => r.Describe())));

            var saved = LoadLights(carGuid);
            if (saved != null) Show(saved.Value);
        }

        private static bool IsReady(ObiRope rope) => rope.Initialized && rope.RestLength > 0f && rope.curves.Count > 0;

        private void OnDestroy()
        {
            foreach (var rope in ropes) rope.Hide();
        }

        // Puts lights of this style and color on the ropes, keeping the pattern of lights already there.
        // The same style and color again take them off. Size does not count: the ropes keep their thickness.
        public void Toggle(StrandStyle style, LightColor color)
        {
            if (Lights is WhistleLights current && current.Style == style && current.Color == color)
            {
                Set(null);
                return;
            }
            Set(new WhistleLights
            {
                Style = style,
                Color = color,
                Pattern = Lights?.Pattern ?? LightPattern.Static,
            });
        }

        public void StepPattern(int step)
        {
            if (!(Lights is WhistleLights current)) return;
            current.Pattern = LightPatterns.Step(current.Pattern, step);
            Lights = current;
            foreach (var rope in ropes) rope.SetPattern(current.Pattern);
            SaveLights(carGuid, current);
        }

        private void Set(WhistleLights? value)
        {
            carGuid ??= TrainCar.Resolve(gameObject)?.CarGUID;
            if (carGuid == null) Main.Error($"No train car found for the whistle {name}, its lights will not be saved");
            foreach (var rope in ropes) rope.Hide();
            Lights = null;
            if (value != null) Show(value.Value);
            SaveLights(carGuid, value);
        }

        private void Show(WhistleLights value)
        {
            var template = SpoolController.StrandTemplate;
            if (template == null || !(template.gadgetPrefab is LightStrandGadget prefab) || prefab.tubeMaterial == null || prefab.wireMaterial == null)
            {
                Main.Error("Light strand materials missing, cannot light the whistle");
                return;
            }
            foreach (var rope in ropes) rope.Show(value, prefab.tubeMaterial, prefab.wireMaterial);
            Lights = value;
        }

        // Closest approach of the ray to any of the drawn ropes: the distance along the ray, and how far the
        // rope passes from it.
        public bool TryGetAimDistance(Vector3 origin, Vector3 direction, out float along, out float miss)
        {
            along = 0f;
            miss = float.MaxValue;
            foreach (var rope in ropes)
            {
                if (rope.TryGetAimDistance(origin, direction, out float ropeAlong, out float ropeMiss) && ropeMiss < miss)
                {
                    miss = ropeMiss;
                    along = ropeAlong;
                }
            }
            return miss < float.MaxValue;
        }

        private static WhistleLights? LoadLights(string? guid)
        {
            if (guid == null) return null;
            var data = SingletonBehaviour<SaveGameManager>.Instance?.data;
            if (!(data?.GetJObject(SaveKey)?[guid] is JObject entry)) return null;
            return new WhistleLights
            {
                Style = StrandStyles.FromIndex(entry.Value<int?>(StyleKey)),
                Color = LightColors.FromIndex(entry.Value<int?>(ColorKey)),
                Pattern = LightPatterns.FromIndex(entry.Value<int?>(PatternKey)),
            };
        }

        private static void SaveLights(string? guid, WhistleLights? value)
        {
            if (guid == null) return;
            var data = SingletonBehaviour<SaveGameManager>.Instance?.data;
            if (data == null) return;
            var all = data.GetJObject(SaveKey) ?? new JObject();
            if (value is WhistleLights lit)
            {
                all[guid] = new JObject
                {
                    [StyleKey] = (int)lit.Style,
                    [ColorKey] = (int)lit.Color,
                    [PatternKey] = (int)lit.Pattern,
                };
            }
            else
            {
                all.Remove(guid);
            }
            data.SetJObject(SaveKey, all);
        }

        // Lights on one rope. They are drawn by an overlay that shares the rope's mesh; the rope's own
        // renderer is only switched off meanwhile, so its materials are never touched.
        private class RopeLights : IBulbPath
        {
            private readonly ObiRope rope;
            private readonly MeshRenderer? ropeRenderer;

            private Vector2 originalUVScale;
            private float originalUVAnchor;
            private bool originalNormalizeV;

            private GameObject? overlay;
            private MeshFilter? overlayFilter;
            private LightPatternDriver? driver;
            private Material? wire;

            public RopeLights(ObiRope rope)
            {
                this.rope = rope;
                ropeRenderer = rope.GetComponent<MeshRenderer>();
            }

            public float RestLength => rope != null ? rope.RestLength : 0f;

            public bool Frozen => false;

            public string Describe()
            {
                var first = rope.curves[0][0];
                float radius = (rope.thicknessFromParticles ? first.w : rope.thickness) * rope.sectionThicknessScale;
                return $"{rope.name}: mode {rope.RenderMode}, length {rope.RestLength:0.00} m, radius {radius:0.0000}, " +
                    $"uv {rope.UVScale}, anchor {rope.UVAnchor}, normalizeV {rope.NormalizeV}, " +
                    $"materials {string.Join(", ", ropeRenderer != null ? ropeRenderer.sharedMaterials.Select(m => m != null ? $"{m.name} ({m.shader.name})" : "none") : new string[0])}";
            }

            public void Show(WhistleLights value, Material tubeMaterial, Material wireMaterial)
            {
                if (rope == null || ropeRenderer == null || overlay != null) return;

                originalUVScale = rope.UVScale;
                originalUVAnchor = rope.UVAnchor;
                originalNormalizeV = rope.NormalizeV;
                // uv.y then runs 0..1 along the rope, which the segment lighting and the twist texture expect.
                rope.UVScale = Vector2.one;
                rope.UVAnchor = 0f;
                rope.NormalizeV = true;

                overlay = new GameObject("[christmas lights]");
                overlay.layer = rope.gameObject.layer;
                overlay.transform.SetParent(rope.transform, false);
                overlayFilter = overlay.AddComponent<MeshFilter>();
                overlayFilter.sharedMesh = rope.ropeMesh;
                var renderer = overlay.AddComponent<MeshRenderer>();
                overlay.AddComponent<OverlaySync>().Rope = rope;

                float length = rope.RestLength;
                if (value.Style == StrandStyle.Bulbs)
                {
                    wire = new Material(wireMaterial)
                    {
                        mainTexture = StrandRope.TwistTexture,
                        mainTextureScale = StrandRope.TwistScale(length, StrandRope.TwistPitch),
                    };
                    renderer.sharedMaterial = wire;
                    driver = StrandBulbs.Create(overlay.transform, wire, tubeMaterial, length, 1f, value.Color, value.Pattern);
                    driver.GetComponent<StrandBulbs>().Rope = this;
                }
                else
                {
                    driver = overlay.AddComponent<LightPatternDriver>();
                    driver.Setup(renderer, 0, tubeMaterial, LightPatternDriver.SegmentsFor(length), value.Color, value.Pattern);
                }
                ropeRenderer.enabled = false;
            }

            public void Hide()
            {
                if (overlay == null) return;
                if (rope != null)
                {
                    rope.UVScale = originalUVScale;
                    rope.UVAnchor = originalUVAnchor;
                    rope.NormalizeV = originalNormalizeV;
                }
                if (ropeRenderer != null) ropeRenderer.enabled = true;
                Object.Destroy(overlay);
                overlay = null;
                overlayFilter = null;
                driver = null;
                if (wire != null) Object.Destroy(wire);
                wire = null;
            }

            public void SetPattern(LightPattern pattern)
            {
                if (driver != null) driver.CurrentPattern = pattern;
            }

            // The smoothed curve the rope mesh was last built from, in the rope's local space. The overlay and
            // the bulbs under it sit on the rope with no offset, so this is their space too.
            public int CopySmoothedPoints(ref Vector3[] buffer)
            {
                if (rope == null) return 0;
                int count = 0;
                foreach (var curve in rope.curves) count += curve.Length;
                if (buffer.Length < count) buffer = new Vector3[count];
                int i = 0;
                foreach (var curve in rope.curves)
                {
                    foreach (var point in curve) buffer[i++] = point;
                }
                return count;
            }

            public bool TryGetAimDistance(Vector3 origin, Vector3 direction, out float along, out float miss)
            {
                along = 0f;
                miss = float.MaxValue;
                if (rope == null || !rope.isActiveAndEnabled) return false;
                Transform space = rope.transform;
                foreach (var curve in rope.curves)
                {
                    for (int i = 1; i < curve.Length; i++)
                    {
                        Vector3 a = space.TransformPoint(curve[i - 1]);
                        Vector3 b = space.TransformPoint(curve[i]);
                        float distance = RaySegmentDistance(origin, direction, a, b, out float t);
                        if (distance < miss)
                        {
                            miss = distance;
                            along = t;
                        }
                    }
                }
                return miss < float.MaxValue;
            }
        }

        // Obi builds a new mesh when the rope is re-enabled; the overlay follows it.
        private class OverlaySync : MonoBehaviour
        {
            public ObiRope? Rope;
            private MeshFilter? filter;

            private void Awake() => filter = GetComponent<MeshFilter>();

            private void LateUpdate()
            {
                if (Rope != null && filter != null && filter.sharedMesh != Rope.ropeMesh)
                {
                    filter.sharedMesh = Rope.ropeMesh;
                }
            }
        }

        // Distance between a ray (direction normalized) and segment ab, with the ray parameter of the
        // closest point.
        private static float RaySegmentDistance(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, out float along)
        {
            Vector3 segment = b - a;
            Vector3 offset = origin - a;
            float segmentLengthSq = Vector3.Dot(segment, segment);
            float d = Vector3.Dot(direction, segment);
            float e = Vector3.Dot(direction, offset);
            float f = Vector3.Dot(segment, offset);
            float denominator = segmentLengthSq - d * d;
            // Fraction along the segment; parallel lines take its start.
            float s = denominator > 1e-8f ? Mathf.Clamp01((f - d * e) / denominator) : 0f;
            along = Mathf.Max(0f, Vector3.Dot(a + segment * s - origin, direction));
            // With the ray point fixed, the segment point may move again.
            Vector3 rayPoint = origin + direction * along;
            s = segmentLengthSq > 1e-8f ? Mathf.Clamp01(Vector3.Dot(rayPoint - a, segment) / segmentLengthSq) : 0f;
            return Vector3.Distance(rayPoint, a + segment * s);
        }
    }
}
