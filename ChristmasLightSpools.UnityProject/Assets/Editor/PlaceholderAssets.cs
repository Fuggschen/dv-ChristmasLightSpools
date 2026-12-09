using System.IO;
using ChristmasLightSpools.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Creates the mod's assets that do not exist yet. Existing files are never touched, so an icon saved
// under the same path replaces its placeholder for good. The spool prefab is the exception: it is rebuilt
// from the spool model on every run while that model exists.
public static class PlaceholderAssets
{
    public const string Root = "Assets/ChristmasLights";
    public const string BundleName = "christmaslights";

    private const string Prefabs = Root + "/Prefabs";
    private const string Materials = Root + "/Materials";
    private const string Textures = Root + "/Textures";

    public const string SpoolPrefab = Prefabs + "/Spool.prefab";
    public const string BulbSpoolPrefab = Prefabs + "/BulbSpool.prefab";
    public const string ThickSpoolPrefab = Prefabs + "/ThickSpool.prefab";
    public const string ThickBulbSpoolPrefab = Prefabs + "/ThickBulbSpool.prefab";
    public const string StrandItemPrefab = Prefabs + "/LightStrand.prefab";
    public const string StrandGadgetPrefab = Prefabs + "/LightStrand_Gadget.prefab";
    public const string TubeMaterial = Materials + "/LightTube.mat";
    private const string SpoolMaterial = Materials + "/Spool_placeholder.mat";
    // Cable Drum by YodhaGameStudio, CC BY 4.0: https://sketchfab.com/3d-models/cable-drum-366b9959f9d54cfb9ceb8a9d06a53b28
    private const string SpoolModel = Root + "/Cable Drum.fbx";
    private const string SpoolDrumMaterial = Materials + "/SpoolDrum.mat";
    private const string BulbSpoolDrumMaterial = Materials + "/BulbSpoolDrum.mat";
    private const string ThickSpoolDrumMaterial = Materials + "/ThickSpoolDrum.mat";
    private const string ThickBulbSpoolDrumMaterial = Materials + "/ThickBulbSpoolDrum.mat";
    // White, so the tint the game sets from the selected light color shows unchanged.
    private const string SpoolCableMaterial = Materials + "/SpoolCable.mat";
    // Outer diameter of the spool in the hand; thick strands come on a bigger spool.
    private const float SpoolDiameter = 0.2f;
    private const float ThickSpoolDiameter = 0.26f;
    private const string ClipMaterial = Materials + "/StrandClip.mat";
    private const string WireMaterial = Materials + "/BulbWire.mat";
    public const string SpoolIcon = Textures + "/spool_icon_placeholder.png";
    public const string SpoolIconDropped = Textures + "/spool_dropped_placeholder.png";

    // Inventory silhouettes of vanilla items use this blue.
    private static readonly Color DroppedIconBlue = new Color32(0x72, 0xA2, 0xB3, 0xFF);

    [MenuItem("Christmas Light Spools/Create Missing Assets")]
    public static void CreateMissing()
    {
        Directory.CreateDirectory(Prefabs);
        Directory.CreateDirectory(Materials);
        Directory.CreateDirectory(Textures);
        AssetDatabase.Refresh();

        CreateIcon(SpoolIcon, new Color(0.75f, 0.12f, 0.12f));
        CreateIcon(SpoolIconDropped, DroppedIconBlue);
        CreateTubeMaterial();
        CreateOpaqueMaterial(SpoolMaterial, new Color(0.75f, 0.12f, 0.12f));
        CreateOpaqueMaterial(ClipMaterial, new Color(0.15f, 0.15f, 0.15f));
        CreateOpaqueMaterial(WireMaterial, new Color(0.08f, 0.2f, 0.08f));
        CreateOpaqueMaterial(SpoolDrumMaterial, new Color(1f, 0.5f, 0.05f));
        CreateOpaqueMaterial(BulbSpoolDrumMaterial, new Color(0.1f, 0.35f, 0.12f));
        CreateOpaqueMaterial(ThickSpoolDrumMaterial, new Color(0.7f, 0.28f, 0.03f));
        CreateOpaqueMaterial(ThickBulbSpoolDrumMaterial, new Color(0.04f, 0.2f, 0.06f));
        CreateOpaqueMaterial(SpoolCableMaterial, Color.white);
        if (File.Exists(SpoolModel))
        {
            CreateSpoolPrefabFromModel(SpoolPrefab, SpoolDrumMaterial, SpoolDiameter);
            CreateSpoolPrefabFromModel(BulbSpoolPrefab, BulbSpoolDrumMaterial, SpoolDiameter);
            CreateSpoolPrefabFromModel(ThickSpoolPrefab, ThickSpoolDrumMaterial, ThickSpoolDiameter);
            CreateSpoolPrefabFromModel(ThickBulbSpoolPrefab, ThickBulbSpoolDrumMaterial, ThickSpoolDiameter);
        }
        else
        {
            CreateSpoolPrefab();
        }
        CreateStrandGadgetPrefab();
        AssignGadgetMaterials();
        CreateStrandItemPrefab();

        AssetImporter.GetAtPath(Root).SetAssetBundleNameAndVariant(BundleName, "");
        AssetDatabase.SaveAssets();
    }

    // A ring on a transparent background, the spool seen from the side.
    private static void CreateIcon(string path, Color color)
    {
        if (File.Exists(path)) return;

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var center = new Vector2(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                texture.SetPixel(x, y, distance < 56f && distance > 18f ? color : Color.clear);
            }
        }
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    // Standard in Fade mode with emission. Set up here because the bundle only ships the shader variants
    // its own materials use, so the game cannot switch keywords at runtime.
    private static void CreateTubeMaterial()
    {
        if (File.Exists(TubeMaterial)) return;

        var material = new Material(Shader.Find("Standard"));
        material.SetFloat("_Mode", 2f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetColor("_Color", new Color(1f, 1f, 1f, 0.45f));
        material.SetFloat("_Glossiness", 0.8f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", Color.white);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(material, TubeMaterial);
    }

    private static void CreateOpaqueMaterial(string path, Color color)
    {
        if (File.Exists(path)) return;

        var material = new Material(Shader.Find("Standard"));
        material.SetColor("_Color", color);
        material.SetFloat("_Glossiness", 0.3f);
        AssetDatabase.CreateAsset(material, path);
    }

    // Item convention of custom_item_mod: origin at the bottom front, front along -Z, top along +Y.
    private static void CreateSpoolPrefab()
    {
        if (File.Exists(SpoolPrefab)) return;

        var root = new GameObject("Spool");
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.1f, 0.1f);
        collider.size = new Vector3(0.12f, 0.2f, 0.2f);

        // Cylinder primitive: 1 m wide, 2 m tall along its local Y. Turned so the spool axle runs along X.
        var body = CreateVisual(PrimitiveType.Cylinder, "Body", root.transform, SpoolMaterial);
        body.transform.localPosition = new Vector3(0f, 0.1f, 0.1f);
        body.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        body.transform.localScale = new Vector3(0.2f, 0.06f, 0.2f);

        var nozzle = new GameObject("Nozzle");
        nozzle.transform.SetParent(root.transform, false);
        nozzle.transform.localPosition = new Vector3(0f, 0.2f, 0.1f);

        SavePrefab(root, SpoolPrefab);
    }

    // The model's axle runs along its Z and it stands on y = 0. It is scaled to hand size and turned so
    // the axle runs along X, like the placeholder. The cable keeps its node name "Cable", which the game
    // looks up to tint it.
    private static void CreateSpoolPrefabFromModel(string path, string drumMaterial, float diameter)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SpoolModel));
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        var renderers = model.GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in renderers)
        {
            string material = renderer.name == "Cable" ? SpoolCableMaterial : drumMaterial;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(material);
        }

        Bounds bounds = WorldBounds(renderers);
        float scale = diameter / bounds.size.y;
        model.transform.localScale = Vector3.one * scale;
        bounds = WorldBounds(renderers);
        // Bottom front at the origin, front along -Z.
        model.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.min.z);
        bounds = WorldBounds(renderers);

        var collider = root.AddComponent<BoxCollider>();
        collider.center = bounds.center;
        collider.size = bounds.size;

        var nozzle = new GameObject("Nozzle");
        nozzle.transform.SetParent(root.transform, false);
        nozzle.transform.localPosition = new Vector3(0f, bounds.max.y, bounds.center.z);

        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        SavePrefab(root, path);
    }

    private static Bounds WorldBounds(MeshRenderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    // Gadget convention: +Z points out of the surface, +Y up along it. The clip is the start anchor.
    private static void CreateStrandGadgetPrefab()
    {
        if (File.Exists(StrandGadgetPrefab)) return;

        var root = new GameObject("LightStrand_Gadget");
        var clip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        clip.name = "Clip";
        clip.transform.SetParent(root.transform, false);
        clip.transform.localPosition = new Vector3(0f, 0f, 0.0075f);
        clip.transform.localScale = new Vector3(0.03f, 0.02f, 0.015f);
        clip.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ClipMaterial);

        var proxy = root.AddComponent<LightStrandProxy>();
        proxy.boundsCenter = new Vector3(0f, 0f, 0.0075f);
        proxy.boundsSize = new Vector3(0.03f, 0.02f, 0.015f);
        proxy.removalMethod = custom_item_components.GadgetBase.GadgetRemovalMethod.Remover;
        proxy.highlightMeshes = new[] { clip.GetComponent<MeshFilter>() };
        proxy.tubeMaterial = AssetDatabase.LoadAssetAtPath<Material>(TubeMaterial);

        SavePrefab(root, StrandGadgetPrefab);
    }

    // Materials added after the gadget prefab first existed; set on every run so older prefabs get them.
    private static void AssignGadgetMaterials()
    {
        var root = PrefabUtility.LoadPrefabContents(StrandGadgetPrefab);
        var proxy = root.GetComponent<LightStrandProxy>();
        proxy.tubeMaterial = AssetDatabase.LoadAssetAtPath<Material>(TubeMaterial);
        proxy.wireMaterial = AssetDatabase.LoadAssetAtPath<Material>(WireMaterial);
        PrefabUtility.SaveAsPrefabAsset(root, StrandGadgetPrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    // Never sold: each placed strand gets a copy of this item so the game saves it as an installed gadget.
    private static void CreateStrandItemPrefab()
    {
        if (File.Exists(StrandItemPrefab)) return;

        var root = new GameObject("LightStrand");
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.01f, 0.04f);
        collider.size = new Vector3(0.08f, 0.02f, 0.08f);

        var coil = CreateVisual(PrimitiveType.Cylinder, "Coil", root.transform, ClipMaterial);
        coil.transform.localPosition = new Vector3(0f, 0.01f, 0.04f);
        coil.transform.localScale = new Vector3(0.08f, 0.01f, 0.08f);

        var gadgetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StrandGadgetPrefab);
        var gadgetItem = root.AddComponent<custom_item_components.GadgetItem>();
        gadgetItem.gadget = gadgetPrefab.GetComponent<LightStrandProxy>();

        SavePrefab(root, StrandItemPrefab);
    }

    private static GameObject CreateVisual(PrimitiveType type, string name, Transform parent, string materialPath)
    {
        var visual = GameObject.CreatePrimitive(type);
        visual.name = name;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(parent, false);
        visual.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        return visual;
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }
}
