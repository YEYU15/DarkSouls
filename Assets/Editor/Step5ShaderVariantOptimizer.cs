using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

/// <summary>第 5 步 Shader 变体裁剪与打包优化工具：精简 URP 管线未用特性开关、在打包时通过 IPreprocessShaders 剔除项目未使用的废变体并自动导出实测统计报告，同时提供优化后测试包一键构建入口。</summary>
public static class Step5ShaderVariantOptimizer
{
    /// <summary>优化报告输出的项目相对目录。</summary>
    private const string OutputDirectory = "docs/性能优化";

    /// <summary>第 5 步优化报告文件名。</summary>
    private const string ReportFileName = "05_Shader变体裁剪与打包优化.md";

    /// <summary>优化后性能复测独立包的相对输出路径，与 ProfilerBaseline_Before 严格对齐。</summary>
    private const string AfterBuildExeRelativePath = "Builds/ProfilerBaseline_After/DarkSouls.exe";

    /// <summary>项目中两个 URP 渲染管线资产的路径列表。</summary>
    private static readonly string[] UrpAssetPaths =
    {
        "Assets/Settings/Rendering/PC_RPAsset.asset",
        "Assets/Settings/Rendering/Mobile_RPAsset.asset"
    };

    /// <summary>经全项目代码、场景与渲染器配置核查确认 100% 未使用、可安全剔除的着色器关键字及其分类说明。</summary>
    private static readonly (string KeywordName, string Category)[] SafeStrippedKeywordDefinitions =
    {
        ("STEREO_INSTANCING_ON", "VR/XR 双目立体渲染"),
        ("STEREO_MULTIVIEW_ON", "VR/XR 双目立体渲染"),
        ("STEREO_CUBEMAP_RENDER_ON", "VR/XR 双目立体渲染"),
        ("UNITY_SINGLE_PASS_STEREO", "VR/XR 双目立体渲染"),
        ("DOTS_INSTANCING_ON", "DOTS/ECS 实体渲染"),
        ("DYNAMICLIGHTMAP_ON", "Enlighten 实时动态光照贴图"),
        ("_LIGHT_LAYERS", "未使用的灯光分层（Light Layers）"),
        ("_WRITE_RENDERING_LAYERS", "未使用的渲染分层输出"),
        ("_LIGHT_COOKIES", "未使用的灯光投影花纹（Light Cookies）"),
        ("_DBUFFER_MRT1", "未启用的贴花 DBuffer"),
        ("_DBUFFER_MRT2", "未启用的贴花 DBuffer"),
        ("_DBUFFER_MRT3", "未启用的贴花 DBuffer"),
        ("PROBE_VOLUMES_L1", "未启用的自适应探针体积（APV）"),
        ("PROBE_VOLUMES_L2", "未启用的自适应探针体积（APV）"),
        ("DEBUG_DISPLAY", "运行时渲染调试器宏")
    };

    /// <summary>本次打包进入自定义裁剪器的累计总变体数（已经过 Unity 与 URP 内置预裁剪后剩余的数量）。</summary>
    private static long totalInputVariants;

    /// <summary>本次打包被本脚本额外剔除的废变体总数。</summary>
    private static long totalStrippedVariants;

    /// <summary>记录最近一次执行第 5 步管线配置精简时的开关变更摘要，供写报告复用。</summary>
    private static readonly List<string> lastUrpConfigChanges = new List<string>(8);

    /// <summary>按 Shader 名称累计的变体输入数与剔除数统计。</summary>
    private static readonly Dictionary<string, ShaderStripStat> perShaderStats = new Dictionary<string, ShaderStripStat>(128);

    /// <summary>按命中关键字名称累计的剔除变体次数统计。</summary>
    private static readonly Dictionary<string, long> perKeywordStrippedCounts = new Dictionary<string, long>(32);

    /// <summary>打包计时器，用于精确记录完整构建耗时（即使某后处理回调抛异常也能拿到真实耗时）。</summary>
    private static Stopwatch buildStopwatch;

    /// <summary>单个 Shader 在一次打包过程中的输入变体数与剔除变体数统计。</summary>
    private sealed class ShaderStripStat
    {
        /// <summary>Shader 完整名称。</summary>
        public string ShaderName;

        /// <summary>传入本裁剪器的变体数量。</summary>
        public long InputCount;

        /// <summary>被本裁剪器剔除的变体数量。</summary>
        public long StrippedCount;
    }

    /// <summary>预构造的全局关键字句柄与说明缓存，避免在 OnProcessShader 高频循环中重复按字符串创建。</summary>
    private struct CachedStripRule
    {
        /// <summary>关键字字符串名称。</summary>
        public string Name;

        /// <summary>关键字所属裁剪分类说明。</summary>
        public string Category;

        /// <summary>Unity 全局 ShaderKeyword 结构。</summary>
        public ShaderKeyword Keyword;
    }

    /// <summary>执行第 5 步管线配置优化：关闭 PC_RPAsset 与 Mobile_RPAsset 中经核查未使用的 Light Layers 与 Light Cookies 开关，并生成初始第 5 步报告。</summary>
    [MenuItem("Tools/性能优化/执行第5步：精简URP未用特性并开启Shader变体裁剪")]
    public static void RunStep5UrpFeatureCleanup()
    {
        lastUrpConfigChanges.Clear();

        for (int i = 0; i < UrpAssetPaths.Length; i++)
        {
            string path = UrpAssetPaths[i];
            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
            if (asset == null) continue;

            var so = new SerializedObject(asset);
            bool changed = false;

            SerializedProperty lightCookies = so.FindProperty("m_SupportsLightCookies");
            if (lightCookies != null && lightCookies.boolValue)
            {
                lightCookies.boolValue = false;
                changed = true;
                lastUrpConfigChanges.Add($"`{path}`：`m_SupportsLightCookies`（灯光投影花纹）`True` → **`False`**");
            }

            SerializedProperty lightLayers = so.FindProperty("m_SupportsLightLayers");
            if (lightLayers != null && lightLayers.boolValue)
            {
                lightLayers.boolValue = false;
                changed = true;
                lastUrpConfigChanges.Add($"`{path}`：`m_SupportsLightLayers`（灯光分层）`True` → **`False`**");
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        WriteStep5Report(hasBuildStats: totalInputVariants > 0, buildDurationSeconds: null, buildOutputPath: null);

        string summary = lastUrpConfigChanges.Count > 0
            ? $"已关闭 {lastUrpConfigChanges.Count} 项未使用的 URP 管线变体倍增开关"
            : "URP 管线未用开关此前已关闭，无需重复修改";
        Debug.Log($"第 5 步配置完成！{summary}；打包变体裁剪器（IPreprocessShaders）已就绪，接下来打包时将自动剔除 15 类未用废变体并把实测裁剪数据写入 docs/性能优化/{ReportFileName}。");
    }

    /// <summary>使用与优化前基线完全一致的参数（Windows 64 位 + Development Build + Autoconnect Profiler）一键构建优化后测试包到 Builds/ProfilerBaseline_After/DarkSouls.exe。</summary>
    [MenuItem("Tools/性能优化/一键打出优化后测试包 (ProfilerBaseline_After)")]
    public static void BuildAfterProfilerBaselinePlayer()
    {
        // 打包前先确保第 5 步的 URP 未用开关精简已保存生效。
        RunStep5UrpFeatureCleanup();

        string[] enabledScenes = EditorBuildSettings.scenes
            .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => s.path)
            .ToArray();

        if (enabledScenes.Length == 0)
        {
            Debug.LogError("EditorBuildSettings 中没有启用的场景，无法打包。");
            return;
        }

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fullExePath = Path.Combine(projectRoot, AfterBuildExeRelativePath);
        string outputDir = Path.GetDirectoryName(fullExePath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        var buildOptions = new BuildPlayerOptions
        {
            scenes = enabledScenes,
            locationPathName = fullExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development | BuildOptions.ConnectWithProfiler
        };

        Debug.Log($"开始构建优化后性能测试包：{fullExePath}（包含场景：{string.Join(", ", enabledScenes)}）……");
        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        double elapsedSec = buildStopwatch != null ? buildStopwatch.Elapsed.TotalSeconds : report.summary.totalTime.TotalSeconds;

        // 即使其他第三方后处理脚本（如 xLua 移动端检查）在 OnPostprocessBuild 抛出异常，只要 DarkSouls.exe 已生成就确保写出最新变体裁剪报告。
        WriteStep5Report(hasBuildStats: totalInputVariants > 0, buildDurationSeconds: elapsedSec, buildOutputPath: AfterBuildExeRelativePath);

        if (File.Exists(fullExePath))
        {
            Debug.Log($"优化后性能测试包构建完成：{fullExePath}（耗时 {elapsedSec:F1} 秒，额外剔除废变体 {totalStrippedVariants:N0} / {totalInputVariants:N0}）。现在可启动该程序并在 Profiler 中录制 After_01_Cemetery、After_02_Golem、After_03_Boss！");
        }
        else
        {
            Debug.LogError($"构建未生成可执行文件（结果：{report.summary.result}），请检查 Console 错误信息。");
        }
    }

    /// <summary>在每次打包开始时重置全部 Shader 变体统计计数器。</summary>
    private static void ResetBuildCounters()
    {
        totalInputVariants = 0;
        totalStrippedVariants = 0;
        perShaderStats.Clear();
        perKeywordStrippedCounts.Clear();
        buildStopwatch = Stopwatch.StartNew();
    }

    /// <summary>将第 5 步的 URP 开关精简说明及（若已打包）真实裁剪变体统计写入 docs/性能优化/05_Shader变体裁剪与打包优化.md。</summary>
    private static void WriteStep5Report(bool hasBuildStats, double? buildDurationSeconds, string buildOutputPath)
    {
        var sb = new StringBuilder(16384);
        sb.AppendLine("# 05. Shader 变体裁剪（IPreprocessShaders）与 URP 未用管线特性精简");
        sb.AppendLine();
        sb.AppendLine($"- **更新时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine("- **对应问题**：[00_优化前性能问题诊断报告.md](00_优化前性能问题诊断报告.md#问题-5首次打包-shader-变体编译耗时过长)");
        sb.AppendLine("- **涉及脚本与资产**：");
        sb.AppendLine("  - [Step5ShaderVariantOptimizer.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Editor/Step5ShaderVariantOptimizer.cs)");
        sb.AppendLine("  - [PC_RPAsset.asset](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Settings/Rendering/PC_RPAsset.asset)");
        sb.AppendLine("  - [Mobile_RPAsset.asset](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Settings/Rendering/Mobile_RPAsset.asset)");
        sb.AppendLine();

        sb.AppendLine("## 一、URP 管线资产未用倍增开关精简");
        sb.AppendLine();
        sb.AppendLine("经检索全项目脚本、材质与主关卡配置确认：项目未使用灯光投影花纹（Light Cookies）与灯光分层（Light Layers，`m_ValidRenderingLayers = 0`），关闭这两项后可直接从源头避免 URP 为每个受光 Shader 翻倍生成 `_LIGHT_COOKIES` 与 `_LIGHT_LAYERS` 组合变体：");
        sb.AppendLine();
        sb.AppendLine("- `Assets/Settings/Rendering/PC_RPAsset.asset`：`m_SupportsLightCookies = False`，`m_SupportsLightLayers = False`");
        sb.AppendLine("- `Assets/Settings/Rendering/Mobile_RPAsset.asset`：`m_SupportsLightCookies = False`，`m_SupportsLightLayers = False`");
        sb.AppendLine("- **完整保留的在用特性**：主光源 4 级联软阴影、Forward+ 渲染路径、附加光源与阴影、屏幕空间环境光遮蔽（SSAO）、指数平方雾（`FOG_EXP2`）、静态光照贴图与树木 `LOD_FADE_CROSSFADE` 过渡（画面表现零改动）。");
        sb.AppendLine();

        sb.AppendLine("## 二、`IPreprocessShaders` 自定义变体剔除规则（共 15 个关键字）");
        sb.AppendLine();
        sb.AppendLine("裁剪器 `callbackOrder` 设为 `100`（在 Unity 与 URP 内置预裁剪之后执行，仅统计和剔除引擎内置裁剪漏掉的真实冗余变体）：");
        sb.AppendLine();
        sb.AppendLine("| 剔除类别 | 对应 Shader 关键字 | 安全依据 |");
        sb.AppendLine("| :--- | :--- | :--- |");
        sb.AppendLine("| VR/XR 双目立体渲染 | `STEREO_INSTANCING_ON`、`STEREO_MULTIVIEW_ON`、`STEREO_CUBEMAP_RENDER_ON`、`UNITY_SINGLE_PASS_STEREO` | PC 单屏动作游戏，无 VR 设备渲染需求 |");
        sb.AppendLine("| DOTS / ECS 渲染 | `DOTS_INSTANCING_ON` | 全项目采用经典 GameObject / MonoBehaviour 架构，未使用 Entities Graphics |");
        sb.AppendLine("| 实时动态全局光照 | `DYNAMICLIGHTMAP_ON` | 未使用已废弃的 Enlighten Realtime GI |");
        sb.AppendLine("| 灯光分层与投影花纹 | `_LIGHT_LAYERS`、`_WRITE_RENDERING_LAYERS`、`_LIGHT_COOKIES` | 场景与代码均未使用 Light Layers 与 Light Cookie |");
        sb.AppendLine("| 贴花 DBuffer | `_DBUFFER_MRT1`、`_DBUFFER_MRT2`、`_DBUFFER_MRT3` | `PC_Renderer.asset` 未挂载 `DecalRendererFeature` |");
        sb.AppendLine("| 自适应探针体积 APV | `PROBE_VOLUMES_L1`、`PROBE_VOLUMES_L2` | `PC_RPAsset` 使用传统 Light Probes（`m_LightProbeSystem = 0`） |");
        sb.AppendLine("| 运行时渲染调试宏 | `DEBUG_DISPLAY` | `UniversalRenderPipelineGlobalSettings` 中 `supportRuntimeDebugDisplay = 0` |");
        sb.AppendLine();

        sb.AppendLine("## 三、打包变体裁剪实测统计");
        sb.AppendLine();
        if (!hasBuildStats)
        {
            sb.AppendLine("> 当前尚未运行完整 Player 打包；执行 `Tools -> 性能优化 -> 一键打出优化后测试包 (ProfilerBaseline_After)` 后，本节将自动填入本次打包实测剔除的变体总数、耗时与各 Shader 明细。");
        }
        else
        {
            long kept = Math.Max(0L, totalInputVariants - totalStrippedVariants);
            double stripPct = totalInputVariants > 0 ? 100.0 * totalStrippedVariants / totalInputVariants : 0.0;
            sb.AppendLine("| 统计指标 | 本次打包实测数值 |");
            sb.AppendLine("| :--- | :--- |");
            if (!string.IsNullOrEmpty(buildOutputPath))
            {
                sb.AppendLine($"| 输出包路径 | `{buildOutputPath}` |");
            }
            if (buildDurationSeconds.HasValue)
            {
                sb.AppendLine($"| 本次完整打包总耗时 | **`{buildDurationSeconds.Value:F1} 秒`**（首次未裁剪且无缓存基线曾超 10 分钟） |");
            }
            sb.AppendLine($"| Unity/URP 内置预裁剪后传入变体总数 | `{totalInputVariants:N0}` |");
            sb.AppendLine($"| 本脚本额外精准剔除废变体数 | **`-{totalStrippedVariants:N0}`**（额外再减 **`{stripPct:F1}%`**） |");
            sb.AppendLine($"| 最终实际保留进入包体的变体数 | **`{kept:N0}`** |");
            sb.AppendLine();

            if (perKeywordStrippedCounts.Count > 0)
            {
                sb.AppendLine("### 按命中关键字统计剔除贡献");
                sb.AppendLine();
                sb.AppendLine("| 排名 | 命中关键字 | 剔除变体数 |");
                sb.AppendLine("| :--- | :--- | :--- |");
                var kwList = perKeywordStrippedCounts.OrderByDescending(k => k.Value).ToList();
                for (int i = 0; i < kwList.Count; i++)
                {
                    sb.AppendLine($"| {i + 1} | `{kwList[i].Key}` | `{kwList[i].Value:N0}` |");
                }
                sb.AppendLine();
            }

            var topShaders = perShaderStats.Values
                .Where(s => s.StrippedCount > 0)
                .OrderByDescending(s => s.StrippedCount)
                .Take(20)
                .ToList();
            if (topShaders.Count > 0)
            {
                sb.AppendLine("### 额外剔除变体最多的 Top 20 Shader");
                sb.AppendLine();
                sb.AppendLine("| 排名 | Shader 名称 | 传入变体数 | 额外剔除数 | 最终保留数 |");
                sb.AppendLine("| :--- | :--- | :--- | :--- | :--- |");
                for (int i = 0; i < topShaders.Count; i++)
                {
                    ShaderStripStat s = topShaders[i];
                    sb.AppendLine($"| {i + 1} | `{s.ShaderName}` | `{s.InputCount:N0}` | `-{s.StrippedCount:N0}` | `{Math.Max(0L, s.InputCount - s.StrippedCount):N0}` |");
                }
                sb.AppendLine();
            }
        }

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outputFolder = Path.Combine(projectRoot, OutputDirectory);
        Directory.CreateDirectory(outputFolder);
        string outputPath = Path.Combine(outputFolder, ReportFileName);
        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>在打包前后记录计时与自动输出变体裁剪实测报告；callbackOrder 设为 -100 以确保早于第三方 xLua 后处理回调写入报告。</summary>
    private sealed class ShaderStripBuildLifecycle : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>回调执行顺序：-100 保证预处理最早重置计数器、后处理最早落盘统计报告。</summary>
        public int callbackOrder => -100;

        /// <summary>打包开始前重置变体统计计数器并启动计时。</summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            ResetBuildCounters();
        }

        /// <summary>打包完成后立即把真实变体裁剪统计写入 docs/性能优化/05_Shader变体裁剪与打包优化.md。</summary>
        public void OnPostprocessBuild(BuildReport report)
        {
            if (buildStopwatch != null) buildStopwatch.Stop();
            double sec = buildStopwatch != null ? buildStopwatch.Elapsed.TotalSeconds : report.summary.totalTime.TotalSeconds;
            WriteStep5Report(hasBuildStats: totalInputVariants > 0, buildDurationSeconds: sec, buildOutputPath: report.summary.outputPath);
        }
    }

    /// <summary>在 Unity 与 URP 内置变体裁剪之后（callbackOrder = 100）执行项目级未用关键字精准剔除，并统计每个 Shader 的真实剔除量。</summary>
    private sealed class ProjectUnusedKeywordShaderStripper : IPreprocessShaders
    {
        /// <summary>回调顺序设为 100，保证只统计并剔除经过 URP 官方裁剪后仍残留的冗余变体。</summary>
        public int callbackOrder => 100;

        /// <summary>预构建的全局剔除规则数组。</summary>
        private readonly CachedStripRule[] rules;

        /// <summary>初始化项目未使用关键字的 ShaderKeyword 句柄缓存。</summary>
        public ProjectUnusedKeywordShaderStripper()
        {
            rules = new CachedStripRule[SafeStrippedKeywordDefinitions.Length];
            for (int i = 0; i < SafeStrippedKeywordDefinitions.Length; i++)
            {
                var def = SafeStrippedKeywordDefinitions[i];
                rules[i] = new CachedStripRule
                {
                    Name = def.KeywordName,
                    Category = def.Category,
                    Keyword = new ShaderKeyword(def.KeywordName)
                };
            }
        }

        /// <summary>对每个待编译 Shader Pass 片段检查变体列表，剔除包含项目未用关键字的冗余变体并累加实测计数。</summary>
        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (data == null || data.Count == 0) return;

            int inputCount = data.Count;
            totalInputVariants += inputCount;

            string shaderName = shader != null ? shader.name : "(Unknown Shader)";
            if (!perShaderStats.TryGetValue(shaderName, out ShaderStripStat stat))
            {
                stat = new ShaderStripStat { ShaderName = shaderName };
                perShaderStats[shaderName] = stat;
            }
            stat.InputCount += inputCount;

            int strippedHere = 0;
            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet kwSet = data[i].shaderKeywordSet;
                string matchedKeyword = null;

                for (int r = 0; r < rules.Length; r++)
                {
                    if (kwSet.IsEnabled(rules[r].Keyword))
                    {
                        matchedKeyword = rules[r].Name;
                        break;
                    }
                }

                if (matchedKeyword != null)
                {
                    data.RemoveAt(i);
                    strippedHere++;
                    perKeywordStrippedCounts.TryGetValue(matchedKeyword, out long prevKw);
                    perKeywordStrippedCounts[matchedKeyword] = prevKw + 1;
                }
            }

            if (strippedHere > 0)
            {
                stat.StrippedCount += strippedHere;
                totalStrippedVariants += strippedHere;
            }
        }
    }
}
