using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>为 Windows 制作原素瓶图标包：V1 来自背包图集，V3 来自独立的蓝绿色瓶 Sprite。</summary>
/// <remarks>
/// Build 把项目里已有的背包图集打成 AssetBundle，
/// 放到 StreamingAssets 里随安装包一起发出去，作为客户端离线可用的 V1 内容。
/// BuildV3Icon 则把独立的新图打包到服务器源文件目录。发布菜单决定何时让玩家发现这份内容。
/// </remarks>
internal static class BuiltInFlaskContentBuilder
{
    /// <summary>在 Library 中构建图集，只将客户端要读取的资源包复制到 StreamingAssets。</summary>
    [MenuItem("Tools/热更新系统/制作随包 V1 图标包")]
    private static void Build()
    {
        // 项目根目录（Application.dataPath 是 .../Assets）
        string project = Directory.GetParent(Application.dataPath).FullName;

        // 构建输出目录放在 Library 下：属于临时产物，不进版本库、不污染 Assets
        string output = Path.Combine(project, "Library", "HotUpdateBuild", "V1");
        Directory.CreateDirectory(output);

        // 指定"打哪个 bundle、打包哪些资源"
        var icons = new AssetBundleBuild
        {
            assetBundleName = "flask-icons.bundle",
            assetNames = new[] { "Assets/Art/Textures/Inventory/InventoryIcons.png" }
        };

        // 真正执行打包：ChunkBasedCompression 压缩、目标平台 Windows64
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { icons },
            BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        if (manifest == null)
        {
            // 打包失败（资源不存在、路径错误等），Console 里会有详细错误
            Debug.LogError("随包 V1 制作失败，请查看 Console 中的构建错误。");
            return;
        }

        // 把 bundle 复制到 StreamingAssets，让它随安装包一起发出去
        string folder = Path.Combine(Application.streamingAssetsPath, "HotUpdate", "V1");
        Directory.CreateDirectory(folder);
        // 只复制 bundle 本体，不复制 manifest 等构建副产物
        File.Copy(Path.Combine(output, icons.assetBundleName), Path.Combine(folder, icons.assetBundleName), true);

        // 刷新 AssetDatabase，让编辑器立即看到新文件
        AssetDatabase.Refresh();
        Debug.Log("随包 V1 图标包已就绪，可以离线进入播放。");
    }

    /// <summary>用独立的包名构建蓝绿色原素瓶，保存为服务器发布时使用的源文件。</summary>
    [MenuItem("Tools/热更新系统/制作 V3 蓝绿色图标包")]
    public static void BuildV3Icon()
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.Combine(project, "Library", "HotUpdateBuild", "V3");
        Directory.CreateDirectory(output);
        // Unity 允许同时加载内部名称不同的两个包。因此 V1 可以继续显示，直到 V3 试读成功。
        // addressableNames 是包内部的资源地址，客户端可以按固定名字查找 Sprite。
        var build = new AssetBundleBuild
        {
            assetBundleName = "flask-icons-v3.bundle",
            assetNames = new[] { "Assets/Art/Textures/Inventory/AzureFlaskV3.png" },
            addressableNames = new[] { "flask-detail-icon" }
        };
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new System.IO.InvalidDataException("V3 图标包构建失败，请查看 Console。");
        string source = Path.Combine(project, "Docs", "热更新系统", "服务器", "源文件", "V3");
        Directory.CreateDirectory(source);
        File.Copy(Path.Combine(output, build.assetBundleName), Path.Combine(source, "flask-icons.bundle"), true);
        Debug.Log("V3 蓝绿色原素瓶图标包制作完成。");
    }
}