using System.IO;
using UnityEditor;
using UnityEngine;

// Renders the spool's inventory icons in the style of the vanilla ones (Assets/Texture2D/*_Icon.png in
// the game): a 128 px three-quarter view of the model with a thin dark rim, and for the dropped icon the
// same silhouette as a light blue outline over a faint fill.
// Needs a graphics device: run from the editor menu, or in batch mode without -nographics.
public static class ItemIcons
{
    private const string Textures = PlaceholderAssets.Root + "/Textures";

    private const int Size = 128;
    private const int Supersample = 4;
    // Share of the icon the model's bounding sphere spans, like the vanilla icons' margin.
    private const float Fill = 0.85f;
    // The cable is white in the prefab and tinted by the game; the icon shows it red.
    private static readonly Color IconCableColor = new Color(0.85f, 0.08f, 0.05f);

    // Measured from the vanilla dropped icons.
    private static readonly Color32 DroppedColor = new Color32(134, 213, 241, 255);
    private const byte DroppedOutlineAlpha = 153;
    private const byte DroppedFillAlpha = 25;
    private const int DroppedOutlineWidth = 4;
    private static readonly Color32 RimColor = new Color32(45, 40, 35, 255);

    [MenuItem("Christmas Light Spools/Render Item Icons")]
    public static void RenderAll()
    {
        RenderIcons(PlaceholderAssets.SpoolPrefab, "spool_icon");
        RenderIcons(PlaceholderAssets.BulbSpoolPrefab, "bulb_spool_icon");
        RenderIcons(PlaceholderAssets.ThickSpoolPrefab, "thick_spool_icon");
        RenderIcons(PlaceholderAssets.ThickBulbSpoolPrefab, "thick_bulb_spool_icon");
        AssetDatabase.SaveAssets();
    }

    // Writes <name>.png and <name>_dropped.png.
    private static void RenderIcons(string prefabPath, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Color32[] render = RenderModel(prefab);
        bool[] mask = new bool[render.Length];
        for (int i = 0; i < render.Length; i++) mask[i] = render[i].a > 127;

        Save($"{Textures}/{name}.png", AddRim(render, mask));
        Save($"{Textures}/{name}_dropped.png", Silhouette(mask));
    }

    // Entry point for: Unity.exe -batchmode -quit -projectPath <this project> -executeMethod ItemIcons.RenderFromCommandLine
    public static void RenderFromCommandLine()
    {
        // The prefabs the icons show may not exist yet.
        PlaceholderAssets.CreateMissing();
        RenderAll();
    }

    private static Color32[] RenderModel(GameObject prefab)
    {
        var model = Object.Instantiate(prefab);
        var cableMaterial = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/ChristmasLights/Materials/SpoolCable.mat"));
        cableMaterial.color = IconCableColor;
        Bounds bounds = default;
        bool first = true;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (renderer.name == "Cable") renderer.sharedMaterial = cableMaterial;
            if (first) bounds = renderer.bounds; else bounds.Encapsulate(renderer.bounds);
            first = false;
        }

        var lightObject = new GameObject("Icon Key Light");
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightObject.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
        var previousAmbient = RenderSettings.ambientLight;
        var previousMode = RenderSettings.ambientMode;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);

        // Three-quarter view from front right above; the item's front is -Z.
        float radius = bounds.extents.magnitude;
        var cameraObject = new GameObject("Icon Camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = radius / Fill;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = radius * 10f;
        Vector3 direction = new Vector3(0.9f, 0.7f, -1f).normalized;
        cameraObject.transform.position = bounds.center + direction * radius * 4f;
        cameraObject.transform.LookAt(bounds.center);

        int big = Size * Supersample;
        var target = new RenderTexture(big, big, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        camera.targetTexture = target;
        camera.Render();

        RenderTexture.active = target;
        var read = new Texture2D(big, big, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, big, big), 0, 0);
        read.Apply();
        RenderTexture.active = null;
        Color32[] full = read.GetPixels32();

        RenderSettings.ambientLight = previousAmbient;
        RenderSettings.ambientMode = previousMode;
        Object.DestroyImmediate(read);
        camera.targetTexture = null;
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(cameraObject);
        Object.DestroyImmediate(lightObject);
        Object.DestroyImmediate(model);
        Object.DestroyImmediate(cableMaterial);

        return Downsample(full, big);
    }

    // Box filter in premultiplied alpha, so the edges do not pick up the black background.
    private static Color32[] Downsample(Color32[] source, int sourceSize)
    {
        var result = new Color32[Size * Size];
        int samples = Supersample * Supersample;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int sy = 0; sy < Supersample; sy++)
                {
                    for (int sx = 0; sx < Supersample; sx++)
                    {
                        Color32 c = source[(y * Supersample + sy) * sourceSize + x * Supersample + sx];
                        float alpha = c.a / 255f;
                        r += c.r * alpha; g += c.g * alpha; b += c.b * alpha; a += alpha;
                    }
                }
                result[y * Size + x] = a > 0f
                    ? new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / samples * 255f))
                    : new Color32(0, 0, 0, 0);
            }
        }
        return result;
    }

    // One pixel of dark rim just outside the model, as on the vanilla icons.
    private static Color32[] AddRim(Color32[] render, bool[] mask)
    {
        var result = (Color32[])render.Clone();
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                if (mask[i] || DistanceToMask(mask, x, y, 1, inside: false) > 1) continue;
                Color32 under = render[i];
                result[i] = Color32.Lerp(RimColor, under, under.a / 255f);
                result[i].a = 255;
            }
        }
        return result;
    }

    private static Color32[] Silhouette(bool[] mask)
    {
        var result = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                if (!mask[i]) continue;
                bool edge = DistanceToMask(mask, x, y, DroppedOutlineWidth, inside: true) <= DroppedOutlineWidth;
                result[i] = new Color32(DroppedColor.r, DroppedColor.g, DroppedColor.b, edge ? DroppedOutlineAlpha : DroppedFillAlpha);
            }
        }
        return result;
    }

    // Chebyshev distance from (x, y) to the nearest pixel that is outside the mask (inside: true) or
    // inside it (inside: false), searched up to maxDistance; returns maxDistance + 1 if none is found.
    // The image border counts as outside.
    private static int DistanceToMask(bool[] mask, int x, int y, int maxDistance, bool inside)
    {
        for (int d = 1; d <= maxDistance; d++)
        {
            for (int dy = -d; dy <= d; dy++)
            {
                for (int dx = -d; dx <= d; dx++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != d) continue;
                    int nx = x + dx, ny = y + dy;
                    bool outsideImage = nx < 0 || ny < 0 || nx >= Size || ny >= Size;
                    bool masked = !outsideImage && mask[ny * Size + nx];
                    if (inside ? !masked : masked) return d;
                }
            }
        }
        return maxDistance + 1;
    }

    private static void Save(string path, Color32[] pixels)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }
}
