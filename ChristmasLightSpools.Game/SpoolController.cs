using System.Collections.Generic;
using System.Linq;
using custom_item_mod;
using DV;
using DV.CabControls;
using DV.Common;
using DV.Customization;
using DV.Customization.Gadgets;
using DV.JObjectExtstensions;
using DV.Utils;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // Held spool: the first click sets where the strand starts, the second where it ends.
    // Both ends must sit on the same customization (the world or one train car). Scrolling picks the
    // color, which the spool keeps in its save data.
    public class SpoolController : MonoBehaviour
    {
        public const float MinLength = 0.1f;
        public const float MaxLength = 30f;
        private const float Reach = 3f;

        private static readonly LayerMask ClipOverlapMask = (Layers.DVLayerMask.Default | Layers.DVLayerMask.Terrain
            | Layers.DVLayerMask.Interactable | Layers.DVLayerMask.Gadget_Mesh_Placing).ToLayerMask();

        // Same surfaces vanilla gadgets accept (GadgetItem.TryPlaceOnHit), minus mounts.
        private static readonly LayerMask RaycastMask = (Layers.DVLayerMask.Default | Layers.DVLayerMask.Terrain
            | Layers.DVLayerMask.Interactable | Layers.DVLayerMask.Gadget_Mesh_Placing).ToLayerMask();
        private const Layers.DVLayerMask SurfaceLayers = Layers.DVLayerMask.Default | Layers.DVLayerMask.Terrain
            | Layers.DVLayerMask.Gadget_Mesh_Placing;
        // Car bodies are hit through their placement meshes (Gadget_Mesh_Placing) and interior colliders.
        private static readonly LayerMask ObstacleMask = (Layers.DVLayerMask.Default | Layers.DVLayerMask.Terrain
            | Layers.DVLayerMask.Gadget_Mesh_Placing | Layers.DVLayerMask.Train_Interior
            | Layers.DVLayerMask.Train_Walkable).ToLayerMask();

        // Lifts the obstacle check off the surfaces, so the surfaces the ends sit on do not count.
        private const float SurfaceClearance = 0.02f;

        // Keeps the far end just off the surface it is attached to.
        private const float EndLift = 0.005f;
        // Fixed so the preview can stretch to any length without rebuilding the rope.

        private const string ColorKey = "christmasLightsColor";
        private const string SlackKey = "christmasLightsSlack";
        // Slack change per scroll step while dragging.
        private const float SlackStep = 0.02f;
        // Palette repeats along the spool's cable.
        private const float CableStripeRepeats = 12f;

        private static GadgetItem? strandTemplate;

        private ItemBase? item;
        private ItemSaveData? saveData;
        private ItemScrolling? scrolling;
        private bool usePressed;
        private LightColor color = LightColor.WarmWhite;
        private float slack = StrandRope.DefaultSlack;

        // Set on the item prefab (SpoolPrefabPatch); public so instances copy it.
        public StrandStyle style;
        public StrandSize size;
        private Material? cableMaterial;
        private Texture2D? cableStripes;

        private Customization? startTarget;
        private Collider? startCollider;
        private StrandRope? preview;
        private const float PreviewMinSpan = 0.05f;
        private Vector3 startLocalPoint;
        private Vector3 startLocalNormal;

        // The whistle rope under the aim while no strand is being laid; clicks and scrolling go to it.
        private WhistleDecoration? aimedWhistle;
        // How close the aim must pass the whistle rope.
        private const float WhistleAimRadius = 0.03f;

        private bool IsDragging => startTarget != null;

        // Subscribed in Awake: a loaded spool gets its save data before Start may have run.
        private void Awake()
        {
            saveData = GetComponent<ItemSaveData>();
            if (saveData == null)
            {
                Main.Error($"SpoolController: no ItemSaveData on {name}, the color will not be saved");
                return;
            }
            saveData.ItemSaveDataRequested += OnSaveDataRequested;
            saveData.ItemSaveDataLoaded += OnSaveDataLoaded;
        }

        private void Start()
        {
            item = GetComponent<ItemBase>();
            if (item == null)
            {
                Main.Error($"SpoolController: no ItemBase on {name}");
                return;
            }
            item.Used += OnUsed;
            item.Grabbed += OnGrabbed;
            item.Ungrabbed += OnUngrabbed;

            // Same scrolling setup as vanilla held tools (GenericGadgetSpawner); it only listens while grabbed.
            scrolling = VRManager.IsVREnabled()
                ? (ItemScrolling)gameObject.AddComponent<ItemScrollingVR>()
                : gameObject.AddComponent<ItemScrollingNonVR>();
            scrolling.Scrolled += OnScrolled;

            // The spool model's cable node (PlaceholderAssets.CreateSpoolPrefabFromModel); the placeholder
            // has none.
            var cable = GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Cable");
            if (cable != null)
            {
                cableMaterial = cable.material;
                ApplyCableTint();
            }

            enabled = item.IsGrabbed();
        }

        private void OnDestroy()
        {
            CancelDrag();
            if (saveData != null)
            {
                saveData.ItemSaveDataRequested -= OnSaveDataRequested;
                saveData.ItemSaveDataLoaded -= OnSaveDataLoaded;
            }
            if (scrolling != null)
            {
                scrolling.Scrolled -= OnScrolled;
            }
            if (cableMaterial != null)
            {
                Destroy(cableMaterial);
            }
            if (cableStripes != null)
            {
                Destroy(cableStripes);
            }
            if (item == null) return;
            item.Used -= OnUsed;
            item.Grabbed -= OnGrabbed;
            item.Ungrabbed -= OnUngrabbed;
        }

        private JObject OnSaveDataRequested(JObject data)
        {
            data.SetInt(ColorKey, (int)color);
            data.SetFloat(SlackKey, slack);
            return data;
        }

        private void OnSaveDataLoaded(JObject data)
        {
            color = LightColors.FromIndex(data?.GetInt(ColorKey));
            slack = Mathf.Clamp(data?.GetFloat(SlackKey) ?? StrandRope.DefaultSlack, StrandRope.MinSlack, StrandRope.MaxSlack);
            ApplyCableTint();
        }

        private void ApplyCableTint()
        {
            if (cableMaterial == null) return;
            cableMaterial.color = LightColors.CableTint(color);
            if (color == LightColor.Multicolor)
            {
                cableMaterial.mainTexture = cableStripes ??= CreateCableStripes();
                cableMaterial.mainTextureScale = new Vector2(CableStripeRepeats, 1f);
            }
            else
            {
                cableMaterial.mainTexture = null;
            }
        }

        // The spool model's cable has u running along its whole length, so a 1 pixel high palette
        // repeated along u gives stripes of each multicolor color.
        private static Texture2D CreateCableStripes()
        {
            int count = LightColors.MulticolorCount;
            var texture = new Texture2D(count, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "[christmas light cable stripes]",
            };
            for (int i = 0; i < count; i++)
            {
                texture.SetPixel(i, 0, LightColors.SegmentColor(LightColor.Multicolor, i));
            }
            texture.Apply(false);
            return texture;
        }

        private void OnScrolled(ScrollAction action)
        {
            int step = action == ScrollAction.ScrollUp || action == ScrollAction.ScrollRight ? 1
                : action == ScrollAction.ScrollDown || action == ScrollAction.ScrollLeft ? -1
                : 0;
            if (step == 0) return;
            // A lit whistle rope under the aim takes the scroll for its pattern.
            if (!IsDragging && aimedWhistle != null && aimedWhistle.Lights != null)
            {
                aimedWhistle.StepPattern(step);
                return;
            }
            // Before the first click scrolling picks the color, after it the slack of the strand being laid.
            if (IsDragging)
            {
                slack = Mathf.Clamp(slack + step * SlackStep, StrandRope.MinSlack, StrandRope.MaxSlack);
                preview?.SetSlack(slack);
                return;
            }
            color = LightColors.Step(color, step);
            ApplyCableTint();
            if (preview != null)
            {
                preview.Lights.CurrentColor = color;
            }
        }

        private void OnUsed() => usePressed = true;

        private void OnGrabbed(ControlImplBase _)
        {
            CancelDrag();
            enabled = true;
        }

        private void OnUngrabbed(ControlImplBase _)
        {
            CancelDrag();
            enabled = false;
        }

        private void Update()
        {
            bool use = usePressed;
            usePressed = false;

            // The car under the start point was deleted, or the world was unloaded.
            if (IsDragging && !startTarget)
            {
                CancelDrag();
            }

            // Car surfaces are only hittable while their placement colliders are on; vanilla gadgets
            // request them every frame the same way.
            CustomizationPlacementMeshes.EnsurePlacingMeshesAreActive();
            if (!GadgetSystemUtility.AllowGadgetPlacement) return;

            bool hasHit = TryGetSurfaceHit(out var hit, out var target);

            aimedWhistle = IsDragging ? null : FindAimedWhistle(hasHit ? hit.distance : Reach);
            if (aimedWhistle != null)
            {
                ShowText(WhistleText(aimedWhistle));
                if (use) aimedWhistle.Toggle(style, color);
                return;
            }

            if (!IsDragging)
            {
                if (!hasHit) return;
                string? startProblem = GetStartProblem(hit.point, hit.normal);
                ShowText(startProblem ?? Texts.SetStart(color));
                if (use && startProblem == null)
                {
                    BeginDrag(hit, target!);
                }
                return;
            }

            Vector3 start = StartPoint;
            Vector3 startNormal = startTarget!.GetParentingTransform().TransformDirection(startLocalNormal);
            Vector3 end = hasHit ? hit.point : AimPoint();
            string? problem = hasHit
                ? GetEndProblem(start, startNormal, hit.point, hit.normal, target!)
                : Texts.AimAtSurface;

            Vector3 endLifted = hasHit ? end + hit.normal * EndLift : end;
            UpdatePreview(startTarget!.GetParentingTransform().InverseTransformPoint(endLifted));
            if (problem != null)
            {
                GadgetSystemUtility.ScheduleWireDraw(start, end, WireHighlightMode.Remove);
            }
            ShowText(problem ?? Texts.SetEnd(Vector3.Distance(start, end), slack));

            // A failed placement keeps the start point, so the player can aim again.
            if (use && problem == null && Place(start, startNormal, endLifted))
            {
                CancelDrag();
            }
        }

        private Vector3 StartPoint => startTarget!.GetParentingTransform().TransformPoint(startLocalPoint);

        private void BeginDrag(RaycastHitDV hit, Customization target)
        {
            Transform parent = target.GetParentingTransform();
            startTarget = target;
            startCollider = hit.collider;
            startLocalPoint = parent.InverseTransformPoint(hit.point);
            startLocalNormal = parent.InverseTransformDirection(hit.normal);
        }

        // Created once the end is away from the start: a rope of zero length has all points on one spot,
        // and the solver turns those into NaN.
        private void UpdatePreview(Vector3 localEnd)
        {
            if (preview != null)
            {
                preview.SetEnd(localEnd);
                return;
            }

            var template = StrandTemplate;
            if (template == null || !(template.gadgetPrefab is LightStrandGadget prefab) || prefab.tubeMaterial == null) return;
            Vector3 ropeStart = startLocalPoint + startLocalNormal * ClipDepth(template);
            if (Vector3.Distance(ropeStart, localEnd) < PreviewMinSpan) return;
            preview = StrandRope.Create(startTarget!.GetParentingTransform(), ropeStart, localEnd, style, size, prefab.tubeMaterial,
                prefab.wireMaterial, null, color, LightPattern.Static, slack, StrandRope.PreviewPoints, MaxLength);
        }

        private void CancelDrag()
        {
            startTarget = null;
            startCollider = null;
            if (preview != null)
            {
                Destroy(preview.gameObject);
                preview = null;
            }
        }

        private bool Place(Vector3 start, Vector3 startNormal, Vector3 end)
        {
            var template = StrandTemplate;
            if (template == null)
            {
                Main.Error("Light strand item missing, cannot place");
                return false;
            }

            GetClipPose(template, start, startNormal, out var position, out var rotation);
            if (!FindClipOverlaps(position, rotation, template.gadgetPrefab, out var strandColliders)) return false;

            // TryPlace runs vanilla's own overlap check again, which would reject clips of other strands.
            foreach (var collider in strandColliders) collider.enabled = false;
            bool placed;
            GadgetBase? gadget;
            try
            {
                placed = GadgetItem.TryPlace(startTarget!, position, rotation, template, startCollider, instantiateGadget: true, out gadget);
            }
            finally
            {
                foreach (var collider in strandColliders) collider.enabled = true;
            }
            if (!placed) return false;
            if (gadget is LightStrandGadget strand)
            {
                strand.Init(strand.transform.InverseTransformPoint(end), color, style, size, slack);
            }
            return true;
        }

        // The checks vanilla runs before placing a gadget (GadgetItem.TryPlaceOnHit, GadgetItem.CanPlace).
        private string? GetStartProblem(Vector3 point, Vector3 normal)
        {
            var template = StrandTemplate;
            if (template == null) return Texts.StrandItemMissing;

            GetClipPose(template, point, normal, out var position, out var rotation);
            if (!GameFeatureFlags.IsAllowed(GameFeatureFlags.Flag.MountingGadgets)
                || !SingletonBehaviour<GadgetSystemUtility>.Instance.CheckPlacementAgainstRestrictions(position, rotation * Vector3.up))
            {
                return Texts.NotAllowedHere;
            }
            if (!FindClipOverlaps(position, rotation, template.gadgetPrefab, out _))
            {
                return Texts.NoRoomForClip;
            }
            return null;
        }

        // Vanilla's overlap test for a gadget's box (GadgetItem.CanPlace), except that other light strands do
        // not block: several strands may start at the same spot. False if anything else is in the way;
        // otherwise strandColliders holds the strand colliders inside the box.
        private static bool FindClipOverlaps(Vector3 position, Quaternion rotation, GadgetBase gadget, out List<Collider> strandColliders)
        {
            strandColliders = new List<Collider>();
            Bounds bounds = gadget.Bounds;
            var hits = Physics.OverlapBox(position + rotation * bounds.center,
                Vector3.Max(bounds.extents - new Vector3(0.005f, 0.005f, 0.005f), new Vector3(0.001f, 0.001f, 0.001f)),
                rotation, ClipOverlapMask, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.GetComponentInParent<LightStrandGadget>() == null) return false;
                strandColliders.Add(hit);
            }
            return true;
        }

        // Same pose vanilla gives a gadget on this surface (GadgetItem.AttemptRaycastPlace): +Z into the
        // surface, the clip's back face on it.
        private static void GetClipPose(GadgetItem template, Vector3 point, Vector3 normal, out Vector3 position, out Quaternion rotation)
        {
            Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.95f
                ? PlayerManager.ActiveCamera.transform.up
                : Vector3.up;
            rotation = Quaternion.LookRotation(-normal, up);
            position = point + normal * ClipDepth(template);
        }

        private static float ClipDepth(GadgetItem template)
        {
            Bounds bounds = template.gadgetPrefab.Bounds;
            return bounds.center.z + bounds.extents.z;
        }

        // The strand item, which also carries the bundled tube and wire materials.
        internal static GadgetItem? StrandTemplate
        {
            get
            {
                if (strandTemplate == null)
                {
                    var item = ItemModsFinder.CustomItems.FirstOrDefault(i => i.Name == ItemNames.Strand);
                    strandTemplate = item?.ItemPrefab.GetComponent<GadgetItem>();
                }
                return strandTemplate;
            }
        }

        private string? GetEndProblem(Vector3 start, Vector3 startNormal, Vector3 end, Vector3 endNormal, Customization endTarget)
        {
            if (endTarget != startTarget) return Texts.DifferentTarget;

            float length = Vector3.Distance(start, end);
            if (length < MinLength) return Texts.TooShort;
            if (length > MaxLength) return Texts.TooLong(length, MaxLength);

            // The rope only collides with its own floor plane, so it would pass straight through a corner.
            Vector3 from = start + startNormal * SurfaceClearance;
            Vector3 to = end + endNormal * SurfaceClearance;
            // Other strands' clips do not count: strands may start or end at the same spot.
            Vector3 path = to - from;
            foreach (var hit in Physics.RaycastAll(from, path, path.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<LightStrandGadget>() == null) return Texts.Obstructed;
            }
            return null;
        }

        private bool TryGetSurfaceHit(out RaycastHitDV hit, out Customization? target)
        {
            target = null;
            GetAimRay(out var origin, out var direction);
            // Mounted strands are not surfaces; aiming past one still finds the wall behind it.
            if (!PhysicsQueryBuilder.Raycast(origin, direction, Reach, RaycastMask)
                .Where(h => h.collider.GetComponentInParent<LightStrandGadget>() == null)
                .TryGetFirst(out hit))
            {
                return false;
            }
            if (!hit.collider.gameObject.layer.IsLayerPartOfMask(SurfaceLayers))
            {
                return false;
            }
            target = Customization.Resolve(hit.collider.gameObject);
            return target != null;
        }

        // The nearest whistle rope the aim passes within WhistleAimRadius, closer than maxDistance.
        private WhistleDecoration? FindAimedWhistle(float maxDistance)
        {
            GetAimRay(out var origin, out var direction);
            WhistleDecoration? best = null;
            float bestAlong = maxDistance;
            foreach (var whistle in WhistleDecoration.All)
            {
                if (whistle.TryGetAimDistance(origin, direction, out float along, out float miss)
                    && miss <= WhistleAimRadius && along <= bestAlong)
                {
                    best = whistle;
                    bestAlong = along;
                }
            }
            return best;
        }

        private string WhistleText(WhistleDecoration whistle)
        {
            if (!(whistle.Lights is WhistleLights lit)) return Texts.LightWhistle(color);
            return lit.Style == style && lit.Color == color
                ? Texts.UnlightWhistle(lit.Pattern)
                : Texts.RelightWhistle(color, lit.Pattern);
        }

        private Vector3 AimPoint()
        {
            GetAimRay(out var origin, out var direction);
            return origin + direction;
        }

        // Non-VR aims with the camera like vanilla gadgets. VR has no telegrab beam here yet, so it aims
        // along the spool's front (-Z, the custom_item_mod item convention).
        private void GetAimRay(out Vector3 origin, out Vector3 direction)
        {
            if (VRManager.IsVREnabled())
            {
                origin = transform.position;
                direction = -transform.forward;
                return;
            }
            Transform camera = PlayerManager.ActiveCamera.transform;
            origin = camera.position;
            direction = camera.forward;
        }

        private static void ShowText(string text)
        {
            if (!VRManager.IsVREnabled())
            {
                SingletonBehaviour<InteractionTextControllerNonVr>.Instance.DisplayText(text);
            }
        }
    }
}
