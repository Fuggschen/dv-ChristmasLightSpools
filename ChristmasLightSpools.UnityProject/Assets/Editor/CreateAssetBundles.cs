using System.IO;
using UnityEditor;

public static class CreateAssetBundles
{
    [MenuItem("Assets/Build AssetBundles")]
    public static void BuildAllAssetBundles()
    {
        string bundleDir = "Assets/AssetBundles";
        if (!Directory.Exists(bundleDir))
        {
            Directory.CreateDirectory(bundleDir);
        }

        // Forced: an incremental build skips unchanged assets, so player setting changes such as the VR
        // stereo mode would not reach the shader variants in the bundle.
        BuildPipeline.BuildAssetBundles(bundleDir,
            BuildAssetBundleOptions.UncompressedAssetBundle | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
    }

    // Entry point for: Unity.exe -batchmode -quit -projectPath <this project> -executeMethod CreateAssetBundles.BuildFromCommandLine
    public static void BuildFromCommandLine()
    {
        PlaceholderAssets.CreateMissing();
        BuildAllAssetBundles();
    }
}
