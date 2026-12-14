using System.Collections;
using System.Collections.Generic;
using DV.Customization.Gadgets;
using DV.JObjectExtstensions;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // The gadget sits at the start of the strand; vanilla saves its pose. The far end is saved here,
    // relative to the gadget.
    public class LightStrandGadget : GadgetBase
    {
        private const string EndKey = "christmasLightsEnd";
        private const string PatternKey = "christmasLightsPattern";
        private const string ColorKey = "christmasLightsColor";
        private const string StyleKey = "christmasLightsStyle";
        private const string SizeKey = "christmasLightsSize";
        private const string SlackKey = "christmasLightsSlack";

        // The hitbox follows the rope's resting shape, so it is built once the rope has settled.
        // Checked from MinSettleSeconds on; a rope still moving after MaxSettleSeconds is taken as it is.
        private const float MinSettleSeconds = 1f;
        private const float MaxSettleSeconds = 30f;
        private const float SettleCheckInterval = 0.25f;
        // Largest movement of any rope point in one frame that still counts as hanging still.
        private const float SettledMotion = 0.0005f;
        // One real light per this many meters of strand.
        private const float MetersPerLight = 5f;

        public Material? tubeMaterial;
        public Material? wireMaterial;

        private Vector3? endLocal;
        private StrandRope? rope;
        private GameObject? hitbox;
        private Coroutine? hitboxBuild;
        private bool settled;

        public LightPattern Pattern { get; private set; } = LightPattern.Static;
        public LightColor StrandColor { get; private set; } = LightColor.WarmWhite;
        public StrandStyle Style { get; private set; } = StrandStyle.Tube;
        public StrandSize Size { get; private set; } = StrandSize.Thin;
        public float Slack { get; private set; } = StrandRope.DefaultSlack;

        // Called right after vanilla placement. Linking already ran then, before the end point was known,
        // so the rope is built here and not in OnAfterLinked.
        public void Init(Vector3 endLocalPoint, LightColor color, StrandStyle style, StrandSize size, float slack)
        {
            Slack = slack;
            Size = size;
            endLocal = endLocalPoint;
            StrandColor = color;
            Style = style;
            BuildRope();
            Main.Log($"Light strand placed on {Custom?.GetIdentificationKey()}, {endLocalPoint.magnitude:0.00} m");
        }

        public void NextPattern()
        {
            Pattern = LightPatterns.Next(Pattern);
            if (rope != null)
            {
                rope.Lights.CurrentPattern = Pattern;
            }
        }

        public override void SaveDataRequested(JObject dst)
        {
            base.SaveDataRequested(dst);
            if (endLocal.HasValue)
            {
                dst.SetVector3(EndKey, endLocal.Value);
            }
            dst.SetInt(PatternKey, (int)Pattern);
            dst.SetInt(ColorKey, (int)StrandColor);
            dst.SetInt(StyleKey, (int)Style);
            dst.SetInt(SizeKey, (int)Size);
            dst.SetFloat(SlackKey, Slack);
        }

        // Runs after the loaded gadget was placed and linked again (GadgetItem.OnItemSaveDataLoadedInternal).
        // When the car it was on no longer exists, vanilla moves the item to Lost & Found and still calls
        // this on the unlinked, inactive gadget.
        public override void SaveDataLoaded(JObject src)
        {
            base.SaveDataLoaded(src);
            Pattern = LightPatterns.FromIndex(src.GetInt(PatternKey));
            StrandColor = LightColors.FromIndex(src.GetInt(ColorKey));
            Style = StrandStyles.FromIndex(src.GetInt(StyleKey));
            Size = StrandSizes.FromIndex(src.GetInt(SizeKey));
            Slack = src.GetFloat(SlackKey) ?? StrandRope.DefaultSlack;

            endLocal = src.GetVector3(EndKey);
            if (!endLocal.HasValue)
            {
                Main.Error($"Light strand on {Custom?.GetIdentificationKey()} has no saved end point");
                return;
            }
            if (IsLinked)
            {
                BuildRope();
                Main.Log($"Light strand loaded on {Custom?.GetIdentificationKey()}, {endLocal.Value.magnitude:0.00} m");
            }
        }

        public override void OnBeforeUnlinked()
        {
            DestroyRope();
            base.OnBeforeUnlinked();
        }

        private void BuildRope()
        {
            DestroyRope();
            // A rope under an inactive parent never runs Awake, so it would have no points to lay out.
            if (!endLocal.HasValue || tubeMaterial == null || !gameObject.activeInHierarchy) return;

            rope = StrandRope.Create(transform, Vector3.zero, endLocal.Value, Style, Size, tubeMaterial, wireMaterial,
                StrandColor, Pattern, Slack);
            hitboxBuild = StartCoroutine(BuildHitboxWhenSettled());
        }

        // Share of each frame's acceleration taken in; physics velocities jump between fixed steps.
        private const float SwaySmoothing = 0.1f;
        private const float EarthGravity = 9.81f;
        // Car acceleration beyond this many g is ignored, so a coupling jolt does not fling the strand.
        private const float MaxSwayG = 0.5f;
        // Speed at which the airflow pushes as hard as gravity, so the strand leans back 45°. Airflow grows
        // with the square of the speed.
        private const float FullLeanSpeed = 100f / 3.6f;
        private Vector3? lastVelocity;
        private Vector3 smoothedAcceleration;

        // Strands in the world have nothing left to move them once they hang still. Strands on a car only
        // swing while it moves.
        private void Update()
        {
            if (rope == null) return;
            UpdateSway();
            if (!settled) return;
            bool still = !IsOnTrainCar || TrainCar.isStationary;
            if (still && !rope.Frozen && rope.MeshCurrent)
            {
                rope.Frozen = true;
            }
            else if (!still && rope.Frozen)
            {
                rope.Frozen = false;
            }
        }

        // The car's acceleration swings the strand and its speed blows it back; strands in the world only
        // feel gravity.
        private void UpdateSway()
        {
            if (!IsOnTrainCar || TrainCar.rb == null || Time.deltaTime <= 0f) return;
            Vector3 velocity = TrainCar.rb.velocity;
            if (lastVelocity.HasValue)
            {
                Vector3 acceleration = (velocity - lastVelocity.Value) / Time.deltaTime;
                smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, acceleration, SwaySmoothing);
                Vector3 sway = Vector3.ClampMagnitude(-smoothedAcceleration / EarthGravity, MaxSwayG);
                float speed = velocity.magnitude;
                Vector3 airflow = speed > 0.01f
                    ? -velocity / speed * Mathf.Min(1f, speed * speed / (FullLeanSpeed * FullLeanSpeed))
                    : Vector3.zero;
                rope!.SetPush(sway + airflow);
            }
            lastVelocity = velocity;
        }

        private IEnumerator BuildHitboxWhenSettled()
        {
            yield return new WaitForSeconds(MinSettleSeconds);
            float waited = MinSettleSeconds;
            while (rope != null && waited < MaxSettleSeconds && rope.MaxPointMotion() > SettledMotion)
            {
                yield return new WaitForSeconds(SettleCheckInterval);
                waited += SettleCheckInterval;
            }
            hitboxBuild = null;
            if (rope == null) yield break;
            // The rope sits at the gadget's origin, so its points are already in gadget space.
            var points = rope.GetLocalPoints();
            hitbox = StrandHitbox.Create(transform, points, NextPattern, StrandHitbox.DefaultRadius * StrandSizes.Scale(Size));
            rope.Lights.AddLights(LightPositions(points));
            settled = true;
        }

        // Evenly spread along the strand, each in the middle of its stretch.
        private static IEnumerable<Vector3> LightPositions(Vector3[] points)
        {
            float length = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                length += Vector3.Distance(points[i - 1], points[i]);
            }
            int count = Mathf.Max(1, Mathf.CeilToInt(length / MetersPerLight));
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                yield return points[Mathf.RoundToInt(t * (points.Length - 1))];
            }
        }

        private void DestroyRope()
        {
            settled = false;
            if (hitboxBuild != null)
            {
                StopCoroutine(hitboxBuild);
                hitboxBuild = null;
            }
            if (hitbox != null)
            {
                Destroy(hitbox);
                hitbox = null;
            }
            if (rope != null)
            {
                Destroy(rope.gameObject);
                rope = null;
            }
        }
    }
}
