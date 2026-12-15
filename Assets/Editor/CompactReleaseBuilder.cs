using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>一键构建剔除废弃测试场景、开启无损高压缩率LZ4HC与网格顶点通道裁剪的精简正式发布包。</summary>
public static class CompactReleaseBuilder
{
    /// <summary>独立开始标题场景路径，作为正式发布包的第0号启动入口场景。</summary>
    private const string TitleReleaseScenePath = "Assets/Scenes/TitleScreen.unity";

    /// <summary>正式游戏使用的完整主关卡路径；排除旧测试场景Cemetery_Nave（约564MB）与SampleScene（约10MB）。</summary>
    private const string MainReleaseScenePath = "Assets/Scenes/Levels/Cemetery_Of_Ash.unity";

    /// <summary>精简正式包相对于工程根目录的可执行文件输出路径。</summary>
    private const string ReleaseExeRelativePath = "Builds/Release_Compact/DarkSouls.exe";

    /// <summary>优化前性能基线包相对于工程根目录的目录路径，用于输出包体瘦身前后体积对比。</summary>
    private const string BeforeBuildDirRelativePath = "Builds/ProfilerBaseline_Before";

    /// <summary>优化后开发测试包相对于工程根目录的目录路径，用于输出包体瘦身前后体积对比。</summary>
    private const string AfterDevBuildDirRelativePath = "Builds/ProfilerBaseline_After";

    /// <summary>需要检查并补齐高质量BC7硬件压缩的界面与特效贴图目录列表。</summary>
    private static readonly string[] UncompressedTextureCheckFolders =
    {
        "Assets/Art/Textures/Inventory",
        "Assets/Art/Textures/Effects",
        "Assets/Art/Textures/UI",
        "Assets/Art/Textures/Environment/Bonfire"
    };

    /// <summary>执行包体瘦身配置并构建Windows 64位精简正式包到Builds/Release_Compact/DarkSouls.exe。</summary>
    [MenuItem("Tools/性能优化/一键构建精简正式包 (Builds/Release_Compact)")]
    public static void BuildCompactReleasePlayer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("请先退出 Play 运行模式，再执行精简正式包构建。");
            return;
        }

        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), MainReleaseScenePath)))
        {
            Debug.LogError($"未找到正式主关卡场景文件：{MainReleaseScenePath}");
            return;
        }

        Stopwatch stopwatch = Stopwatch.StartNew();

        // 1. 确保第5步的URP未用特性精简与IPreprocessShaders变体裁剪已生效。
        Step5ShaderVariantOptimizer.RunStep5UrpFeatureCleanup();

        // 2. 将界面Resources与血液特效中未开压缩且无需CPU读写的RGBA32大图改为高质量压缩（PC下自动使用BC7）。
        int compressedTexCount = CompressUncompressedArtTextures();

        // 3. 开启网格无用顶点通道剥离（Optimize Mesh Data）与安全的低级别托管代码裁剪。
        ApplyPlayerSizeOptimizations();

        // 4. 清理旧的Release_Compact输出目录，确保统计体积无历史残留文件。
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fullExePath = Path.Combine(projectRoot, ReleaseExeRelativePath);
        string outputDir = Path.GetDirectoryName(fullExePath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
            Directory.CreateDirectory(outputDir);
        }

        // 5. 打包独立开始界面TitleScreen与正式主关卡Cemetery_Of_Ash，关闭Development调试开销并开启LZ4HC高压缩率块压缩。
        string[] releaseScenes = File.Exists(Path.Combine(Directory.GetCurrentDirectory(), TitleReleaseScenePath))
            ? new[] { TitleReleaseScenePath, MainReleaseScenePath }
            : new[] { MainReleaseScenePath };
        BuildPlayerOptions buildOptions = new BuildPlayerOptions
        {
            scenes = releaseScenes,
            locationPathName = fullExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC
        };

        Debug.Log($"开始构建精简正式发布包：{fullExePath}（仅含正式主场景 {MainReleaseScenePath}，启用 LZ4HC 高压缩率块压缩与 Optimize Mesh Data，本次新压缩未压缩贴图 {compressedTexCount} 张）……");
        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);

        // 6. 自动删除Unity生成的带DoNotShip/DontShip标记的本地调试符号与备份文件夹。
        int removedDebugDirs = RemoveDoNotShipDirectories(outputDir);

        stopwatch.Stop();

        if (!File.Exists(fullExePath))
        {
            Debug.LogError($"精简正式包构建失败（结果：{report.summary.result}），请检查 Console 错误信息。");
            return;
        }

        double compactMb = CalculateDirectorySizeMb(outputDir);
        double beforeMb = CalculateDirectorySizeMb(Path.Combine(projectRoot, BeforeBuildDirRelativePath));
        double afterDevMb = CalculateDirectorySizeMb(Path.Combine(projectRoot, AfterDevBuildDirRelativePath));

        string compareText = string.Empty;
        if (beforeMb > 1.0 && afterDevMb > 1.0)
        {
            double dropFromBeforePct = (1.0 - compactMb / beforeMb) * 100.0;
            double dropFromAfterDevPct = (1.0 - compactMb / afterDevMb) * 100.0;
            compareText = $" | 体积对比：初始基线包 {beforeMb:F1} MB -> 优化后开发包 {afterDevMb:F1} MB -> 精简正式包 {compactMb:F1} MB（相比开发包再缩减 {dropFromAfterDevPct:F1}%，相比初始包总缩减 {dropFromBeforePct:F1}%）";
        }
        else if (afterDevMb > 1.0)
        {
            double dropFromAfterDevPct = (1.0 - compactMb / afterDevMb) * 100.0;
            compareText = $" | 体积对比：优化后开发包 {afterDevMb:F1} MB -> 精简正式包 {compactMb:F1} MB（缩减 {dropFromAfterDevPct:F1}%）";
        }

        Debug.Log($"精简正式包构建完成：{fullExePath} | 最终整包大小：{compactMb:F1} MB（耗时 {stopwatch.Elapsed.TotalSeconds:F1} 秒，已清理 DoNotShip 调试目录 {removedDebugDirs} 个）{compareText}");
        EditorUtility.RevealInFinder(fullExePath);
    }

    /// <summary>扫描指定美术目录下的未压缩贴图，在未开启CPU读写的前提下切换为高质量硬件压缩（PC端为BC7）。</summary>
    private static int CompressUncompressedArtTextures()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", UncompressedTextureCheckFolders);
        List<TextureImporter> toReimport = new List<TextureImporter>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path)) continue;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.isReadable) continue;

            bool modified = false;
            if (importer.textureCompression == TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                modified = true;
            }

            TextureImporterPlatformSettings pcSettings = importer.GetPlatformTextureSettings("Standalone");
            if (pcSettings != null && pcSettings.overridden && pcSettings.textureCompression == TextureImporterCompression.Uncompressed)
            {
                pcSettings.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SetPlatformTextureSettings(pcSettings);
                modified = true;
            }

            if (modified)
            {
                toReimport.Add(importer);
            }
        }

        if (toReimport.Count > 0)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < toReimport.Count; i++)
                {
                    toReimport[i].SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();
        }

        return toReimport.Count;
    }

    /// <summary>开启构建时剔除Shader未使用网格顶点通道（Optimize Mesh Data）与安全低级别托管代码裁剪。</summary>
    private static void ApplyPlayerSizeOptimizations()
    {
        bool changed = false;

        if (!PlayerSettings.stripUnusedMeshComponents)
        {
            PlayerSettings.stripUnusedMeshComponents = true;
            changed = true;
        }

        if (!PlayerSettings.stripEngineCode)
        {
            PlayerSettings.stripEngineCode = true;
            changed = true;
        }

        NamedBuildTarget standaloneTarget = NamedBuildTarget.Standalone;
        ManagedStrippingLevel currentLevel = PlayerSettings.GetManagedStrippingLevel(standaloneTarget);
        if (currentLevel == ManagedStrippingLevel.Disabled || currentLevel == ManagedStrippingLevel.Minimal)
        {
            PlayerSettings.SetManagedStrippingLevel(standaloneTarget, ManagedStrippingLevel.Low);
            changed = true;
        }

        if (changed)
        {
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>删除输出目录中Unity自动生成的DoNotShip与DontShipItWithYourGame调试备份子目录。</summary>
    private static int RemoveDoNotShipDirectories(string outputDir)
    {
        if (string.IsNullOrEmpty(outputDir) || !Directory.Exists(outputDir)) return 0;

        int removed = 0;
        string[] subDirs = Directory.GetDirectories(outputDir);
        for (int i = 0; i < subDirs.Length; i++)
        {
            string dirName = Path.GetFileName(subDirs[i]);
            if (dirName.IndexOf("DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                dirName.IndexOf("DontShipItWithYourGame", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Directory.Delete(subDirs[i], recursive: true);
                removed++;
            }
        }
        return removed;
    }

    /// <summary>计算指定目录下全部文件的总大小并转换为兆字节（MB）；目录不存在时返回0。</summary>
    private static double CalculateDirectorySizeMb(string directoryPath)
    {
        if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath)) return 0.0;

        long totalBytes = 0;
        string[] files = Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            totalBytes += new FileInfo(files[i]).Length;
        }
        return totalBytes / (1024.0 * 1024.0);
    }
}
