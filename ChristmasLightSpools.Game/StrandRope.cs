using System.Collections.Generic;
using UnityEngine;
using VerletRope;

namespace ChristmasLightSpools.Game
{
    // The game's own Verlet rope (used by air, MU and fuel hoses), pinned at both ends and drawn as a tube.
    // Positions are in the local space of the transform the rope is created under.
    public class StrandRope : MonoBehaviour, IBulbPath
    {
        // Extra length over the straight distance, as a share of it, so the strand hangs a little.
        public const float DefaultSlack = 0.04f;
        public const float MinSlack = 0f;
        // At or below this slack a strand is rigid: every point is pinned on the straight line.
        public const float RigidSlack = 0.005f;
        public const float MaxSlack = 0.5f;
        private const float TubeThickness = 0.012f;
        private const float WireThickness = 0.005f;
        // End caps are a little wider than the tube, so they close its open ends.
        private const float CapOversize = 1.15f;
        private static readonly Color TubeCapColor = new Color(0.85f, 0.85f, 0.85f);

        // Length of one full turn of the twisted wire pair.
        public const float TwistPitch = 0.015f;

        // The solver's gravity for these ropes; 1 g of acceleration maps to it.
        private static readonly Vector3 Gravity = new Vector3(0f, -0.2f, 0f);
        // A push stronger than gravity outruns the solver's length correction and stretches the strand.
        private const float MaxPushG = 1f;
        // Few points: each solver pass only corrects neighbors, so a rope of n points needs on the order
        // of n * n passes to keep its length; with too many points a long rope sags far below its slack.
        // The mesh smooths between them (Catmull-Rom), with a vertex ring about every MeshStep.
        public const int PreviewPoints = 24;
        private const float PointsPerMeter = 2f;
        private const int MinPoints = 8;
        private const int MaxPoints = 24;
        private const float MeshStep = 0.1f;
        private const int MinInterpolation = 3;
        private const int MaxInterpolation = 12;
        private const int MinSolverIterations = 50;
        private const int MaxSolverIterations = 200;

        private RopeBehaviour behaviour = null!;
        private MeshRenderer meshRenderer = null!;
        private List<Pin> pins = null!;
        private Material? wireMaterial;
        private float slack = DefaultSlack;
        private bool tube;
        // Smoothed points per rope segment, as in the tube mesh.
        private int subdivisions = 1;
        private Vector3[] rawPoints = new Vector3[0];
        private Material? capMaterial;
        private Transform? endCap;
        private float twistPitch = TwistPitch;

        public LightPatternDriver Lights { get; private set; } = null!;

        // Length the rope is meant to have, slack included.
        public float RestLength { get; private set; }

        // lightsLength sets how many lit segments or bulbs the strand gets; the preview passes the longest
        // possible strand, since it starts at zero length and stretches. Without a wire material the bulb
        // style falls back to the tube.
        public static StrandRope Create(Transform parent, Vector3 localStart, Vector3 localEnd, StrandStyle style,
            StrandSize size, Material tubeMaterial, Material? wireMaterial, LightColor color, LightPattern pattern,
            float slack, int pointCount = 0, float lightsLength = 0f)
        {
            slack = Mathf.Clamp(slack, MinSlack, MaxSlack);
            bool bulbs = style == StrandStyle.Bulbs && wireMaterial != null;
            float scale = StrandSizes.Scale(size);
            float length = Vector3.Distance(localStart, localEnd) * (1f + slack);
            if (pointCount <= 0)
            {
                pointCount = Mathf.Clamp(Mathf.CeilToInt(length * PointsPerMeter) + 1, MinPoints, MaxPoints);
            }

            // RopeBehaviour and RopeMeshGenerator read their settings in Awake, so set everything up first.
            var go = new GameObject("[christmas light strand]");
            go.SetActive(false);
            go.transform.SetParent(parent, false);

            go.AddComponent<MeshFilter>().sharedMesh = new Mesh();
            var renderer = go.AddComponent<MeshRenderer>();
            float lit = lightsLength > 0f ? lightsLength : length;
            LightPatternDriver lights;
            Material? wire = null;
            if (bulbs)
            {
                wire = new Material(wireMaterial) { mainTexture = TwistTexture };
                renderer.sharedMaterial = wire;
                lights = StrandBulbs.Create(go.transform, wire, tubeMaterial, lit, scale, color, pattern);
            }
            else
            {
                lights = go.AddComponent<LightPatternDriver>();
                lights.Setup(renderer, 0, tubeMaterial, LightPatternDriver.SegmentsFor(lit), color, pattern);
                lights.ShowLength(length);
            }
            var mesh = go.AddComponent<RopeMeshGenerator>();
            mesh.thickness = (bulbs ? WireThickness : TubeThickness) * scale;
            // The preview stretches up to lightsLength; its mesh is set up for that.
            float meshLength = Mathf.Max(length, lightsLength);
            mesh.interpolation = Mathf.Clamp(Mathf.CeilToInt(meshLength / (pointCount - 1) / MeshStep), MinInterpolation, MaxInterpolation);
            // uv.y runs 0..1 along the whole rope, so segment lighting can address it by fraction.
            mesh.uvScale = 1f;

            var behaviour = go.AddComponent<RopeBehaviour>();
            behaviour.solver = CouplingHoseSolverManager.Solver;
            behaviour.meshGenerator = mesh;
            behaviour.ropeParams = new RopeParams
            {
                ropeLength = length,
                numPoints = pointCount,
                gravity = Gravity,
                friction = 0.96f,
                bendingCorrectionFactor = 0.2f,
                solverIterations = Mathf.Clamp(pointCount * pointCount / 4, MinSolverIterations, MaxSolverIterations),
            };
            behaviour.pins = new List<Pin>
            {
                new Pin { pointIndex = 0, pinLocalPos = localStart, active = true },
                new Pin { pointIndex = pointCount - 1, pinLocalPos = localEnd, active = true },
            };

            var strand = go.AddComponent<StrandRope>();
            strand.behaviour = behaviour;
            strand.meshRenderer = renderer;
            strand.pins = behaviour.pins;
            strand.Lights = lights;
            strand.tube = !bulbs;
            strand.wireMaterial = wire;
            strand.slack = slack;
            strand.subdivisions = mesh.interpolation + 1;
            strand.RestLength = length;
            if (wireMaterial != null)
            {
                strand.AddCaps(wireMaterial, bulbs, localStart, localEnd, mesh.thickness * CapOversize);
            }
            strand.twistPitch = TwistPitch * scale;
            strand.ApplyTwistScale(length);
            if (bulbs)
            {
                lights.GetComponent<StrandBulbs>().Rope = strand;
            }

            strand.UpdateRigidPins();

            go.SetActive(true);
            strand.LayOut(localStart, localEnd, length);
            return strand;
        }

        // Lengthens or shortens the rope for the given slack. Used by the preview.
        public void SetSlack(float newSlack)
        {
            slack = Mathf.Clamp(newSlack, MinSlack, MaxSlack);
            SetEnd(pins[1].pinLocalPos);
        }

        // Moves the end and stretches the rope to match. Used by the preview while the player aims.
        public void SetEnd(Vector3 localEnd)
        {
            Vector3 localStart = pins[0].pinLocalPos;
            Pin end = pins[1];
            end.pinLocalPos = localEnd;
            pins[1] = end;
            if (endCap != null) endCap.localPosition = localEnd;

            float length = Vector3.Distance(localStart, localEnd) * (1f + slack);
            // The solver's job from last frame may still run until its LateUpdate.
            behaviour.solver.Complete();
            // Points closer than the solver can separate (the end aimed back at the start) become NaN and
            // stay so; lay the rope out afresh.
            if (HasInvalidPoints())
            {
                LayOut(localStart, localEnd, length);
            }
            ApplyTwistScale(length);
            RestLength = length;
            ApplyStickLengths();
            UpdateRigidPins();
            if (tube) Lights.ShowLength(length);
        }

        // Pushes the strand sideways, in multiples of gravity and world space, capped at MaxPushG. Not the
        // solver's receiveForcesFrom: that pushes with the carrier's movement per frame, unbounded, which at
        // train speeds blows the strand back and stretches it.
        public void SetPush(Vector3 pushG)
        {
            behaviour.ropeParams.gravity = Gravity + Vector3.ClampMagnitude(pushG, MaxPushG) * -Gravity.y;
        }

        public static bool IsRigid(float slack) => slack <= RigidSlack;

        // The first two pins hold the ends. A rigid strand also pins every point between them on the straight
        // line; dropping those pins lets the points hang again on the solver's next step.
        private void UpdateRigidPins()
        {
            if (pins.Count > 2) pins.RemoveRange(2, pins.Count - 2);
            if (!IsRigid(slack)) return;
            Vector3 start = pins[0].pinLocalPos;
            Vector3 end = pins[1].pinLocalPos;
            int last = pins[1].pointIndex;
            for (int i = 1; i < last; i++)
            {
                pins.Add(new Pin { pointIndex = i, pinLocalPos = Vector3.Lerp(start, end, i / (float)last), active = true });
            }
        }

        // Callers complete the solver's job first.
        private void ApplyStickLengths()
        {
            var sticks = behaviour.GetArrays().Item2;
            float stickLength = RestLength / sticks.Length;
            for (int i = 0; i < sticks.Length; i++)
            {
                Stick stick = sticks[i];
                stick.length = stickLength;
                sticks[i] = stick;
            }
        }

        private void OnDestroy()
        {
            if (wireMaterial != null) Destroy(wireMaterial);
            if (capMaterial != null) Destroy(capMaterial);
        }

        // The rope mesh is an open tube. Round caps on the pinned ends close it; pinned points do not
        // move, so the caps only follow the preview's end.
        private void AddCaps(Material opaqueTemplate, bool bulbs, Vector3 localStart, Vector3 localEnd, float diameter)
        {
            capMaterial = new Material(opaqueTemplate);
            if (!bulbs) capMaterial.color = TubeCapColor;
            CreateCap(localStart, diameter);
            endCap = CreateCap(localEnd, diameter);
        }

        private Transform CreateCap(Vector3 localPosition, float diameter)
        {
            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "[christmas light end cap]";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(transform, false);
            cap.transform.localPosition = localPosition;
            cap.transform.localScale = Vector3.one * diameter;
            cap.GetComponent<MeshRenderer>().sharedMaterial = capMaterial;
            return cap.transform;
        }

        // The tube's uv.y runs 0..1 over the whole rope, so the twist repeats once per pitch of length.
        private void ApplyTwistScale(float length)
        {
            if (wireMaterial == null) return;
            wireMaterial.mainTextureScale = TwistScale(length, twistPitch);
        }

        public static Vector2 TwistScale(float length, float pitch) => new Vector2(1f, Mathf.Max(1f, length / pitch));

        private static Texture2D? twistTexture;

        // Two wires wound around each other, seen as helical stripes: uv.x goes around the tube, uv.y along
        // it. Gray, so the wire material's own color shows.
        public static Texture2D TwistTexture
        {
            get
            {
                if (twistTexture != null) return twistTexture;
                const int size = 32;
                twistTexture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    wrapMode = TextureWrapMode.Repeat,
                    name = "[christmas light wire twist]",
                };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // Two starts around the circumference, one turn per texture height.
                        float phase = Mathf.Repeat(2f * x / size + 2f * y / size, 1f);
                        float shade = 0.45f + 0.55f * Mathf.Sqrt(Mathf.Sin(phase * Mathf.PI));
                        twistTexture.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                    }
                }
                twistTexture.Apply(true);
                return twistTexture;
            }
        }

        // A frozen rope leaves the solver and keeps its last mesh. Points are in local space, so a frozen
        // strand on a car still moves with the car; it only stops swinging.
        public bool Frozen
        {
            get => !behaviour.enabled;
            set => behaviour.enabled = !value;
        }

        // The solver only writes the mesh while the rope is in view, and switches the renderer off
        // otherwise. Freeze only when this is true, or the frozen strand stays invisible or outdated.
        public bool MeshCurrent => meshRenderer.enabled;

        // The rope as the tube mesh draws it: the solver's points with Catmull-Rom points between them, in
        // the same local space as the pins.
        public Vector3[] GetLocalPoints()
        {
            var result = new Vector3[0];
            int count = CopySmoothedPoints(ref result);
            System.Array.Resize(ref result, count);
            return result;
        }

        // Same as GetLocalPoints, into a reused buffer that grows when needed. Returns the point count.
        public int CopySmoothedPoints(ref Vector3[] buffer)
        {
            int raw = CopyLocalPoints(ref rawPoints);
            int count = (raw - 1) * subdivisions + 1;
            if (buffer.Length < count) buffer = new Vector3[count];
            for (int i = 0; i < raw - 1; i++)
            {
                Vector3 p1 = rawPoints[i];
                Vector3 p2 = rawPoints[i + 1];
                // Mirrored neighbors at the ends.
                Vector3 p0 = i > 0 ? rawPoints[i - 1] : p1 - (p2 - p1);
                Vector3 p3 = i < raw - 2 ? rawPoints[i + 2] : p2 + (p2 - p1);
                for (int j = 0; j < subdivisions; j++)
                {
                    buffer[i * subdivisions + j] = CatmullRom(p0, p1, p2, p3, j / (float)subdivisions);
                }
            }
            buffer[count - 1] = rawPoints[raw - 1];
            return count;
        }

        // Largest distance any point moved in the last solver step.
        public float MaxPointMotion()
        {
            behaviour.solver.Complete();
            var points = behaviour.GetArrays().Item1;
            float max = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                max = Mathf.Max(max, Vector3.Distance(points[i].curPos, points[i].oldPos));
            }
            return max;
        }

        private bool HasInvalidPoints()
        {
            var points = behaviour.GetArrays().Item1;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i].curPos;
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) return true;
            }
            return false;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        // The solver's own points, into a reused buffer that grows when needed. Returns the point count.
        private int CopyLocalPoints(ref Vector3[] buffer)
        {
            behaviour.solver.Complete();
            var points = behaviour.GetArrays().Item1;
            if (buffer.Length < points.Length) buffer = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                buffer[i] = points[i].curPos;
            }
            return points.Length;
        }

        // RopeBehaviour starts as a straight line, along a direction that ignores the end points.
        // Starting from a sagging curve between the pins avoids a visible snap on the first frames.
        private void LayOut(Vector3 localStart, Vector3 localEnd, float length)
        {
            float span = Vector3.Distance(localStart, localEnd);
            // Depth of a parabola whose arc is about as long as the rope.
            float sag = Mathf.Sqrt(Mathf.Max(0f, 3f * span * (length - span) / 8f));
            Vector3 down = transform.InverseTransformDirection(Vector3.down);

            var points = behaviour.GetArrays().Item1;
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (float)(points.Length - 1);
                Vector3 position = Vector3.Lerp(localStart, localEnd, t) + down * (sag * 4f * t * (1f - t));
                Point point = points[i];
                point.curPos = position;
                point.oldPos = position;
                points[i] = point;
            }
        }
    }
}
