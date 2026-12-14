using System.Collections.Generic;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // A rope bulbs can sit on.
    public interface IBulbPath
    {
        // The rope as drawn, in the local space of the bulbs' parent. Returns the point count.
        int CopySmoothedPoints(ref Vector3[] buffer);

        // Length the bulbs are spread over, one per Spacing.
        float RestLength { get; }

        // True once the rope no longer moves.
        bool Frozen { get; }
    }

    // Mini bulbs along a rope, all in one mesh that follows the rope's points. Submesh 0 holds the sockets
    // (wire material), submesh 1 the glass (lit by a LightPatternDriver). Each bulb's glass has uv.y at the
    // middle of its own segment, so the driver lights bulb i with pixel i.
    public class StrandBulbs : MonoBehaviour
    {
        public const float Spacing = 0.1f;
        // Bulbs lean to alternating sides of the hanging direction, like a real string.
        private const float LeanDegrees = 30f;

        private static readonly Vector2[] GlassProfile =
        {
            // (height along the bulb, radius)
            new Vector2(0.006f, 0.0025f),
            new Vector2(0.009f, 0.0035f),
            new Vector2(0.013f, 0.0034f),
            new Vector2(0.017f, 0.0024f),
            new Vector2(0.020f, 0.0010f),
        };
        private const float GlassTip = 0.0215f;
        private const int GlassSides = 8;
        private const float SocketRadius = 0.0028f;
        private const float SocketHeight = 0.007f;
        private const int SocketSides = 6;

        private static BulbTemplate? template;

        private Mesh mesh = null!;
        private Vector3[] vertices = new Vector3[0];
        private Vector3[] normals = new Vector3[0];
        private Vector3[] points = new Vector3[0];
        private float[] distances = new float[0];
        private int count;
        private bool updatedWhileFrozen;
        // Bulb size relative to the template.
        private float scale = 1f;

        public IBulbPath? Rope { get; set; }

        // Bulbs for lightLength meters of strand. Placed bulbs beyond the rope's current length stay hidden,
        // which lets the preview grow.
        public static LightPatternDriver Create(Transform rope, Material wire, Material glassTemplate, float lightLength,
            float scale, LightColor color, LightPattern pattern)
        {
            var go = new GameObject("[christmas light bulbs]");
            go.transform.SetParent(rope, false);
            var bulbs = go.AddComponent<StrandBulbs>();
            bulbs.scale = scale;
            bulbs.Build(Mathf.Max(1, Mathf.RoundToInt(lightLength / Spacing)));

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { wire, wire };
            var lights = go.AddComponent<LightPatternDriver>();
            lights.Setup(renderer, 1, glassTemplate, bulbs.count, color, pattern);
            return lights;
        }

        private void Build(int bulbCount)
        {
            var shape = template ??= new BulbTemplate();
            count = bulbCount;
            int perBulb = shape.Vertices.Length;
            vertices = new Vector3[count * perBulb];
            normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var sockets = new int[count * shape.SocketTriangles.Length];
            var glass = new int[count * shape.GlassTriangles.Length];
            for (int b = 0; b < count; b++)
            {
                int offset = b * perBulb;
                var uv = new Vector2(0.5f, (b + 0.5f) / count);
                for (int v = 0; v < perBulb; v++) uvs[offset + v] = uv;
                for (int t = 0; t < shape.SocketTriangles.Length; t++)
                    sockets[b * shape.SocketTriangles.Length + t] = offset + shape.SocketTriangles[t];
                for (int t = 0; t < shape.GlassTriangles.Length; t++)
                    glass[b * shape.GlassTriangles.Length + t] = offset + shape.GlassTriangles[t];
            }

            mesh = new Mesh { name = "[christmas light bulbs]" };
            mesh.indexFormat = vertices.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sockets, 0);
            mesh.SetTriangles(glass, 1);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        // After the rope solver's LateUpdate has written this frame's points.
        private void LateUpdate()
        {
            if (Rope == null) return;
            // A frozen rope no longer moves; one more pass catches its final shape.
            if (Rope.Frozen && updatedWhileFrozen) return;
            updatedWhileFrozen = Rope.Frozen;

            int pointCount = Rope.CopySmoothedPoints(ref points);
            if (pointCount < 2) return;
            // A rope the solver broke keeps its last good shape here until it is laid out again.
            for (int i = 0; i < pointCount; i++)
            {
                if (float.IsNaN(points[i].x) || float.IsNaN(points[i].y) || float.IsNaN(points[i].z)) return;
            }
            Place(pointCount);
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        private void Place(int pointCount)
        {
            if (distances.Length < pointCount) distances = new float[pointCount];
            distances[0] = 0f;
            for (int i = 1; i < pointCount; i++)
            {
                distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            }
            float total = distances[pointCount - 1];
            Vector3 down = transform.InverseTransformDirection(Vector3.down);
            var shape = template!;
            int perBulb = shape.Vertices.Length;

            // Spread over the rope as it hangs, so a rope stretched by its weight still has bulbs to its end.
            // Bulbs past the rest length (the preview's spare ones) stay hidden.
            int visible = Mathf.Clamp(Mathf.RoundToInt(Rope!.RestLength / Spacing), 1, count);
            float step = total / visible;
            int segment = 1;
            for (int b = 0; b < count; b++)
            {
                int offset = b * perBulb;
                float at = (b + 0.5f) * step;
                if (b >= visible)
                {
                    // Not on the rope yet: collapse to a point.
                    for (int v = 0; v < perBulb; v++)
                    {
                        vertices[offset + v] = points[pointCount - 1];
                        normals[offset + v] = Vector3.up;
                    }
                    continue;
                }

                while (segment < pointCount - 1 && distances[segment] < at) segment++;
                Vector3 a = points[segment - 1];
                Vector3 c = points[segment];
                float span = distances[segment] - distances[segment - 1];
                float t = span > 0f ? (at - distances[segment - 1]) / span : 0f;
                Vector3 position = Vector3.Lerp(a, c, t);
                Vector3 tangent = c - a;
                if (tangent.sqrMagnitude < 1e-10f) tangent = Vector3.forward;
                tangent.Normalize();

                Vector3 outward = down - tangent * Vector3.Dot(down, tangent);
                if (outward.sqrMagnitude < 1e-6f) outward = Vector3.Cross(tangent, Vector3.right);
                outward = Quaternion.AngleAxis(b % 2 == 0 ? LeanDegrees : -LeanDegrees, tangent) * outward.normalized;
                Quaternion rotation = Quaternion.LookRotation(tangent, outward);

                for (int v = 0; v < perBulb; v++)
                {
                    vertices[offset + v] = position + rotation * (shape.Vertices[v] * scale);
                    normals[offset + v] = rotation * shape.Normals[v];
                }
            }
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // One bulb pointing along +Y from the wire at the origin.
        private class BulbTemplate
        {
            public readonly Vector3[] Vertices;
            public readonly Vector3[] Normals;
            public readonly int[] SocketTriangles;
            public readonly int[] GlassTriangles;

            public BulbTemplate()
            {
                var vertices = new List<Vector3>();
                var socket = new List<int>();
                var glass = new List<int>();

                // Socket: open cylinder; the glass covers its top.
                for (int ring = 0; ring < 2; ring++)
                {
                    for (int side = 0; side < SocketSides; side++)
                    {
                        vertices.Add(Around(side, SocketSides, SocketRadius, ring * SocketHeight));
                    }
                }
                AddBand(socket, 0, SocketSides, SocketSides);

                // Glass: rings up the profile, closed by a tip vertex.
                int glassStart = vertices.Count;
                foreach (var ring in GlassProfile)
                {
                    for (int side = 0; side < GlassSides; side++)
                    {
                        vertices.Add(Around(side, GlassSides, ring.y, ring.x));
                    }
                }
                for (int ring = 0; ring < GlassProfile.Length - 1; ring++)
                {
                    AddBand(glass, glassStart + ring * GlassSides, glassStart + (ring + 1) * GlassSides, GlassSides);
                }
                int tip = vertices.Count;
                vertices.Add(new Vector3(0f, GlassTip, 0f));
                int lastRing = glassStart + (GlassProfile.Length - 1) * GlassSides;
                for (int side = 0; side < GlassSides; side++)
                {
                    glass.Add(lastRing + side);
                    glass.Add(tip);
                    glass.Add(lastRing + (side + 1) % GlassSides);
                }

                Vertices = vertices.ToArray();
                SocketTriangles = socket.ToArray();
                GlassTriangles = glass.ToArray();

                // Smooth normals from the shape itself.
                var temp = new Mesh { vertices = Vertices, subMeshCount = 2 };
                temp.SetTriangles(SocketTriangles, 0);
                temp.SetTriangles(GlassTriangles, 1);
                temp.RecalculateNormals();
                Normals = temp.normals;
                Object.Destroy(temp);
            }

            private static Vector3 Around(int side, int sides, float radius, float height)
            {
                float angle = side * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            }

            // Quads between two rings of the same side count, facing outward.
            private static void AddBand(List<int> triangles, int lower, int upper, int sides)
            {
                for (int side = 0; side < sides; side++)
                {
                    int next = (side + 1) % sides;
                    triangles.Add(lower + side);
                    triangles.Add(upper + side);
                    triangles.Add(upper + next);
                    triangles.Add(lower + side);
                    triangles.Add(upper + next);
                    triangles.Add(lower + next);
                }
            }
        }
    }
}
