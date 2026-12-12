using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>给原素瓶热更新练习制作 Windows 背包图标资源包。</summary>
internal static class FlaskIconBundleBuilder
{
    /// <summary>点击菜单时，只打包背包图标图集，并在控制台显示资源包路径。</summary>
    [MenuItem("Tools/热更新练习/打包原素瓶图标")]
    private static void BuildIconBundle()
    {
        string outputFolder = Path.Combine(Application.persistentDataPath, "FlaskLesson", "Bundles");
        Directory.CreateDirectory(outputFolder);

        var icons = new AssetBundleBuild
        {
            assetBundleName = "flask-icons.bundle",
            assetNames = new[] { "Assets/Art/Textures/Inventory/InventoryIcons.png" }
        };

        var manifest = BuildPipeline.BuildAssetBundles(outputFolder, new[] { icons },
            BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        if (manifest == null)
        {
            Debug.LogError("原素瓶图标打包失败，请查看 Console 中的构建错误。");
            return;
        }

        string bundlePath = Path.Combine(outputFolder, icons.assetBundleName);
        Debug.Log($"原素瓶图标包已生成：{bundlePath}");
    }
}
