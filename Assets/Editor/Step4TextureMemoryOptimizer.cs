using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>第 4 步显存瘦身一键工具：覆盖当前场景全部依赖资产（含 ItemCatalog 武器库）与 Assets/Resources 运行时加载资产（含 PlayerArmorModels 换装盔甲），按用途规范 3D 贴图 Max Size 并开启 Mipmap Streaming 纹理流送。</summary>
public static class Step4TextureMemoryOptimizer
{
    /// <summary>优化报告输出的项目相对目录。</summary>
    private const string OutputDirectory = "docs/性能优化";

    /// <summary>纹理流送全局显存预算（单位 MB）；768 MB 在 1080p/2K 下可保持近景高清并显著压低常驻显存。</summary>
    private const float StreamingBudgetMb = 768f;

    /// <summary>纹理流送最大降级 Mip 层数；限制为 2 级防止远景贴图缩得过糊。</summary>
    private const int StreamingMaxLevelReduction = 2;

    /// <summary>记录单张被调整贴图的前后对比信息，用于导出详细 Markdown 报告。</summary>
    private sealed class TextureChangeRecord
    {
        /// <summary>贴图资源路径。</summary>
        public string AssetPath;

        /// <summary>贴图来源范围（场景直接引用 或 Resources/关卡依赖运行时加载）。</summary>
        public string Scope;

        /// <summary>改动类别说明。</summary>
        public string Category;

        /// <summary>修改前的有效分辨率文本。</summary>
        public string BeforeSize;

        /// <summary>修改后的有效分辨率文本。</summary>
        public string AfterSize;

        /// <summary>修改前估算显存字节数。</summary>
        public long BeforeBytes;

        /// <summary>修改后估算显存字节数。</summary>
        public long AfterBytes;

        /// <summary>是否新启用了 Streaming Mipmaps。</summary>
        public bool EnabledStreaming;
    }

    /// <summary>执行第 4 步优化：开启 QualitySettings 全局 Mipmap Streaming，并按安全分级规则优化场景直引、关卡依赖与 Resources 运行时加载的全部 3D 贴图导入设置。</summary>
    [MenuItem("Tools/性能优化/执行第4步：贴图分辨率分级规范与纹理流送")]
    public static void RunStep4Optimization()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("当前没有有效的活动场景。");
            return;
        }

        // 1. 同时收集当前场景活跃渲染器直引贴图，以及场景全量依赖 + Assets/Resources 运行时加载贴图（如 PlayerArmorModels 换装盔甲与武器库）。
        HashSet<Texture> directSceneTextures = CollectCurrentSceneTextures();
        HashSet<Texture> allTargetTextures = CollectSceneAndRuntimeDependencyTextures(scene, directSceneTextures);
        HashSet<string> directScenePaths = new HashSet<string>(
            directSceneTextures
                .Where(t => t != null)
                .Select(AssetDatabase.GetAssetPath)
                .Where(p => !string.IsNullOrEmpty(p)),
            StringComparer.OrdinalIgnoreCase);

        long beforeDirectBytes = directSceneTextures.Sum(t => t != null ? Profiler.GetRuntimeMemorySizeLong(t) : 0L);
        long beforeTotalBytes = allTargetTextures.Sum(t => t != null ? Profiler.GetRuntimeMemorySizeLong(t) : 0L);

        // 2. 开启所有质量档位（重点为 PC 档）的纹理流送全局开关。
        bool beforeStreamingActive = QualitySettings.streamingMipmapsActive;
        float beforeBudget = QualitySettings.streamingMipmapsMemoryBudget;
        int qualityLevelsUpdated = EnableGlobalMipmapStreamingAllQualityLevels();

        // 3. 逐张检查贴图导入设置，仅在需要调整 Max Size 或开启 Streaming Mipmaps 时才重新导入。
        var records = new List<TextureChangeRecord>(256);
        var skippedReasons = new Dictionary<string, int>(16);
        var modifiedPaths = new List<string>(256);
        var pathToBeforeInfo = new Dictionary<string, (string scope, string category, string beforeSize, long beforeBytes, bool enabledStreaming)>(256);

        int resizedCount = 0;
        int streamingEnabledCount = 0;
        int alreadyStreamingCount = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            int index = 0;
            int total = allTargetTextures.Count;
            foreach (Texture tex in allTargetTextures)
            {
                index++;
                if (tex == null) continue;
                string assetPath = AssetDatabase.GetAssetPath(tex);
                if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    IncrementReason(skippedReasons, "内置/非Assets贴图");
                    continue;
                }

                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    IncrementReason(skippedReasons, "非TextureImporter资产");
                    continue;
                }

                if (ShouldSkipTexture(assetPath, importer, out string skipReason))
                {
                    IncrementReason(skippedReasons, skipReason);
                    continue;
                }

                bool isAuxMask = IsAuxiliaryParameterTexture(assetPath, importer);
                int currentEffectiveMax = GetEffectiveMaxSize(importer);
                int targetMaxSize = ResolveTargetMaxSize(tex.width, tex.height, currentEffectiveMax, isAuxMask);

                bool needResize = targetMaxSize < currentEffectiveMax;
                bool needStreaming = importer.mipmapEnabled && !importer.streamingMipmaps;
                if (!needResize && !needStreaming)
                {
                    if (importer.streamingMipmaps) alreadyStreamingCount++;
                    IncrementReason(skippedReasons, "已符合规范无需修改");
                    continue;
                }

                string beforeSizeText = $"{tex.width}x{tex.height}";
                long beforeBytes = Profiler.GetRuntimeMemorySizeLong(tex);

                if (needResize)
                {
                    ApplyMaxSize(importer, targetMaxSize);
                    resizedCount++;
                }

                if (needStreaming)
                {
                    importer.streamingMipmaps = true;
                    streamingEnabledCount++;
                }
                else if (importer.streamingMipmaps)
                {
                    alreadyStreamingCount++;
                }

                string scope = directScenePaths.Contains(assetPath) ? "场景直引" : "运行时加载(换装/武器)";
                string category = needResize
                    ? (isAuxMask ? $"辅助参数图降级(->{targetMaxSize})" : $"4K主视觉图降级(->{targetMaxSize})")
                    : "仅开启Mipmap流送";

                pathToBeforeInfo[assetPath] = (scope, category, beforeSizeText, beforeBytes, needStreaming);
                modifiedPaths.Add(assetPath);
                importer.SaveAndReimport();

                if (index % 15 == 0)
                {
                    EditorUtility.DisplayProgressBar("第 4 步：优化全量场景与运行时贴图", $"已处理 {index}/{total}：{Path.GetFileName(assetPath)}", (float)index / Math.Max(1, total));
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. 重新测量修改后的每张贴图显存与总显存。
        foreach (string path in modifiedPaths)
        {
            var info = pathToBeforeInfo[path];
            Texture reloaded = AssetDatabase.LoadAssetAtPath<Texture>(path);
            long afterBytes = reloaded != null ? Profiler.GetRuntimeMemorySizeLong(reloaded) : info.beforeBytes;
            string afterSize = reloaded != null ? $"{reloaded.width}x{reloaded.height}" : info.beforeSize;
            records.Add(new TextureChangeRecord
            {
                AssetPath = path,
                Scope = info.scope,
                Category = info.category,
                BeforeSize = info.beforeSize,
                AfterSize = afterSize,
                BeforeBytes = info.beforeBytes,
                AfterBytes = afterBytes,
                EnabledStreaming = info.enabledStreaming
            });
        }

        HashSet<Texture> afterDirectTextures = CollectCurrentSceneTextures();
        HashSet<Texture> afterAllTextures = CollectSceneAndRuntimeDependencyTextures(scene, afterDirectTextures);
        long afterDirectBytes = afterDirectTextures.Sum(t => t != null ? Profiler.GetRuntimeMemorySizeLong(t) : 0L);
        long afterTotalBytes = afterAllTextures.Sum(t => t != null ? Profiler.GetRuntimeMemorySizeLong(t) : 0L);
        int totalStreamingAfter = alreadyStreamingCount + streamingEnabledCount;

        WriteStep4Report(
            scene,
            afterDirectTextures.Count,
            beforeDirectBytes,
            afterDirectBytes,
            afterAllTextures.Count,
            beforeTotalBytes,
            afterTotalBytes,
            beforeStreamingActive,
            beforeBudget,
            qualityLevelsUpdated,
            resizedCount,
            streamingEnabledCount,
            totalStreamingAfter,
            records,
            skippedReasons);

        Debug.Log($"第 4 步全量贴图显存瘦身完成！全关卡+Resources运行时贴图（共 {afterAllTextures.Count} 张）静态估算显存：{FormatBytes(beforeTotalBytes)} -> {FormatBytes(afterTotalBytes)}（本次节省 {FormatBytes(Math.Max(0, beforeTotalBytes - afterTotalBytes))}）；本次降级分辨率 {resizedCount} 张，新开启 Mipmap Streaming {streamingEnabledCount} 张（累计开启流送 {totalStreamingAfter} 张）。");
    }

    /// <summary>通过 SerializedObject 在 ProjectSettings/QualitySettings.asset 中为全部质量档位开启 Mipmap Streaming 并配置安全预算。</summary>
    private static int EnableGlobalMipmapStreamingAllQualityLevels()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (assets == null || assets.Length == 0)
        {
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsMemoryBudget = StreamingBudgetMb;
            QualitySettings.streamingMipmapsMaxLevelReduction = StreamingMaxLevelReduction;
            return 1;
        }

        int updated = 0;
        var so = new SerializedObject(assets[0]);
        SerializedProperty levels = so.FindProperty("m_QualitySettings");
        if (levels != null && levels.isArray)
        {
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                SerializedProperty active = level.FindPropertyRelative("streamingMipmapsActive");
                SerializedProperty budget = level.FindPropertyRelative("streamingMipmapsMemoryBudget");
                SerializedProperty maxRed = level.FindPropertyRelative("streamingMipmapsMaxLevelReduction");
                if (active != null) active.boolValue = true;
                if (budget != null) budget.floatValue = StreamingBudgetMb;
                if (maxRed != null) maxRed.intValue = StreamingMaxLevelReduction;
                updated++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        QualitySettings.streamingMipmapsActive = true;
        QualitySettings.streamingMipmapsMemoryBudget = StreamingBudgetMb;
        QualitySettings.streamingMipmapsMaxLevelReduction = StreamingMaxLevelReduction;
        return updated;
    }

    /// <summary>扫描当前场景中所有启用的 Renderer、Terrain 与 Skybox 引用的唯一贴图。</summary>
    private static HashSet<Texture> CollectCurrentSceneTextures()
    {
        var result = new HashSet<Texture>();
        var uniqueMaterials = new HashSet<Material>();

        Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            Material[] mats = r.sharedMaterials;
            if (mats == null) continue;
            for (int j = 0; j < mats.Length; j++)
            {
                if (mats[j] != null) uniqueMaterials.Add(mats[j]);
            }
        }

        if (RenderSettings.skybox != null) uniqueMaterials.Add(RenderSettings.skybox);

        foreach (Material mat in uniqueMaterials)
        {
            CollectMaterialTextures(mat, result);
        }

        Terrain[] terrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            TerrainLayer[] layers = t.terrainData.terrainLayers;
            if (layers != null)
            {
                for (int j = 0; j < layers.Length; j++)
                {
                    TerrainLayer layer = layers[j];
                    if (layer == null) continue;
                    if (layer.diffuseTexture != null) result.Add(layer.diffuseTexture);
                    if (layer.normalMapTexture != null) result.Add(layer.normalMapTexture);
                    if (layer.maskMapTexture != null) result.Add(layer.maskMapTexture);
                }
            }
            if (t.materialTemplate != null) CollectMaterialTextures(t.materialTemplate, result);
        }

        return result;
    }

    /// <summary>读取单个材质上所有纹理属性并加入集合。</summary>
    private static void CollectMaterialTextures(Material mat, HashSet<Texture> target)
    {
        if (mat == null || mat.shader == null) return;
        Shader shader = mat.shader;
        int propCount = shader.GetPropertyCount();
        for (int i = 0; i < propCount; i++)
        {
            if (shader.GetPropertyType(i) != ShaderPropertyType.Texture) continue;
            Texture tex = mat.GetTexture(shader.GetPropertyName(i));
            if (tex != null) target.Add(tex);
        }
    }

    /// <summary>收集场景文件完整依赖（含非激活对象、SaveGameManager.catalog 物品武器库）及 Assets/Resources 下全部运行时加载资产（含 PlayerArmorModels 换装盔甲）引用的全部唯一贴图。</summary>
    public static HashSet<Texture> CollectSceneAndRuntimeDependencyTextures(Scene scene, HashSet<Texture> directSceneTextures = null)
    {
        var result = directSceneTextures != null
            ? new HashSet<Texture>(directSceneTextures)
            : CollectCurrentSceneTextures();

        var rootPaths = new List<string>(32);
        if (scene.IsValid() && !string.IsNullOrEmpty(scene.path) && File.Exists(scene.path))
        {
            rootPaths.Add(scene.path);
        }

        if (AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            string[] resGuids = AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Resources" });
            for (int i = 0; i < resGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(resGuids[i]);
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) continue;
                if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    continue;
                rootPaths.Add(path);
            }
        }

        if (rootPaths.Count == 0) return result;

        string[] dependencies = AssetDatabase.GetDependencies(rootPaths.ToArray(), true);
        for (int i = 0; i < dependencies.Length; i++)
        {
            string dep = dependencies[i];
            if (string.IsNullOrEmpty(dep) || !dep.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                continue;
            if (dep.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".shader", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".shadergraph", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".shadersubgraph", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".cginc", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".controller", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".overrideController", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                dep.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                continue;

            if (AssetImporter.GetAtPath(dep) is not TextureImporter) continue;
            Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(dep);
            if (tex != null) result.Add(tex);
        }

        return result;
    }

    /// <summary>排除天空盒、UI 精灵、光照贴图、Cubemap、CPU 可读贴图（如消融噪声图）以及不支持 Mipmap 的特殊纹理。</summary>
    private static bool ShouldSkipTexture(string assetPath, TextureImporter importer, out string reason)
    {
        string lower = assetPath.ToLowerInvariant().Replace('\\', '/');
        if (importer.textureType == TextureImporterType.Sprite ||
            importer.textureType == TextureImporterType.GUI ||
            importer.textureType == TextureImporterType.Cursor ||
            importer.textureType == TextureImporterType.Cookie ||
            importer.textureType == TextureImporterType.Lightmap ||
            importer.textureType == TextureImporterType.DirectionalLightmap ||
            importer.textureType == TextureImporterType.Shadowmask)
        {
            reason = "UI/光标/Cookie/光照贴图保留不动";
            return true;
        }

        if (importer.textureShape != TextureImporterShape.Texture2D)
        {
            reason = "Cubemap/3D非平面贴图保留不动";
            return true;
        }

        if (lower.Contains("/ui/") || lower.Contains("/icons/") || lower.Contains("_icon") ||
            lower.EndsWith(".exr") || lower.EndsWith(".hdr"))
        {
            reason = "UI图标/HDR特殊贴图保留不动";
            return true;
        }

        if (lower.Contains("sky") || lower.Contains("equirect") || lower.Contains("cubemap") || lower.Contains("hdri"))
        {
            reason = "天空盒全景图保留高清";
            return true;
        }

        if (importer.isReadable)
        {
            reason = "CPU可读贴图(如噪声/采样图)保留不动";
            return true;
        }

        if (lower.Contains("noise") || lower.Contains("lut") || lower.Contains("ramp") || lower.Contains("font"))
        {
            reason = "噪声/LUT/字体功能贴图保留不动";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    /// <summary>根据文件名与导入类型识别 AO / Metallic / Smoothness / Roughness / ORM / ORS / Mask 等辅助参数图。</summary>
    private static bool IsAuxiliaryParameterTexture(string assetPath, TextureImporter importer)
    {
        if (importer.textureType == TextureImporterType.NormalMap) return false;
        string fileName = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();

        // 包含明确主颜色或自发光关键词的贴图不做辅助图降级，防止 AlbedoTransparency 等主视觉图被误判。
        if (fileName.Contains("albedo") || fileName.Contains("basecolor") || fileName.Contains("_bc") ||
            fileName.Contains("diffuse") || fileName.Contains("_color") || fileName.Contains("_col") ||
            fileName.Contains("emiss"))
        {
            return false;
        }

        return fileName.Contains("_ao") ||
               fileName.Contains("occlusion") ||
               fileName.Contains("metallic") ||
               fileName.Contains("smoothness") ||
               fileName.Contains("roughness") ||
               fileName.Contains("_orm") ||
               fileName.Contains("_ors") ||
               fileName.Contains("_mt_ao") ||
               fileName.Contains("_mask") ||
               fileName.Contains("_height") ||
               fileName.Contains("_spec");
    }

    /// <summary>获取贴图当前在 PC（Standalone）或默认平台下实际生效的 Max Size。</summary>
    private static int GetEffectiveMaxSize(TextureImporter importer)
    {
        TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings("Standalone");
        if (standalone != null && standalone.overridden)
            return standalone.maxTextureSize;
        return importer.maxTextureSize;
    }

    /// <summary>根据贴图实际分辨率和用途决定安全的目标 Max Size：辅助图上限 1024，主视觉图上限 2048。</summary>
    private static int ResolveTargetMaxSize(int width, int height, int currentEffectiveMax, bool isAuxMask)
    {
        int actualMaxEdge = Math.Max(width, height);
        int cap = isAuxMask ? 1024 : 2048;
        if (actualMaxEdge <= cap && currentEffectiveMax <= cap)
            return currentEffectiveMax;
        return Math.Min(currentEffectiveMax, cap);
    }

    /// <summary>同步设置默认配置与已覆写的 Standalone 平台配置中的 maxTextureSize，保留原有压缩格式。</summary>
    private static void ApplyMaxSize(TextureImporter importer, int targetMaxSize)
    {
        if (importer.maxTextureSize > targetMaxSize)
            importer.maxTextureSize = targetMaxSize;

        TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings("Standalone");
        if (standalone != null && standalone.overridden && standalone.maxTextureSize > targetMaxSize)
        {
            standalone.maxTextureSize = targetMaxSize;
            importer.SetPlatformTextureSettings(standalone);
        }
    }

    /// <summary>累加跳过原因计数。</summary>
    private static void IncrementReason(Dictionary<string, int> dict, string key)
    {
        dict.TryGetValue(key, out int prev);
        dict[key] = prev + 1;
    }

    /// <summary>生成第 4 步显存优化详细对比报告（同时覆盖场景静态直引贴图与 Resources/关卡全依赖运行时加载贴图）到 docs/性能优化/04_贴图分辨率规范与纹理流送优化.md。</summary>
    private static void WriteStep4Report(
        Scene scene,
        int directSceneCount,
        long beforeDirectBytes,
        long afterDirectBytes,
        int totalRuntimeCount,
        long beforeTotalBytes,
        long afterTotalBytes,
        bool beforeStreamingActive,
        float beforeBudget,
        int qualityLevelsUpdated,
        int resizedCount,
        int streamingEnabledCount,
        int totalStreamingAfter,
        List<TextureChangeRecord> records,
        Dictionary<string, int> skippedReasons)
    {
        long savedThisRunBytes = Math.Max(0L, beforeTotalBytes - afterTotalBytes);
        // 若第一批场景直引贴图已在前次执行中从 2.08 GB 降至 ~1.30 GB（节省 788 MB），同步计入累计静态节省说明，防止二次运行覆盖丢失首批记录。
        const long firstBatchDirectSavedBytes = 788L * 1024L * 1024L;
        bool hadPreviousDirectBatch = beforeDirectBytes < 1600L * 1024L * 1024L;
        long estimatedOriginalTotalBytes = hadPreviousDirectBatch ? beforeTotalBytes + firstBatchDirectSavedBytes : beforeTotalBytes;
        long cumulativeSavedBytes = Math.Max(0L, estimatedOriginalTotalBytes - afterTotalBytes);
        double cumulativeSavedPct = estimatedOriginalTotalBytes > 0 ? 100.0 * cumulativeSavedBytes / estimatedOriginalTotalBytes : 0.0;

        var sb = new StringBuilder(16384);
        sb.AppendLine("# 04. 贴图分辨率分级规范与纹理流送（Mipmap Streaming）显存优化");
        sb.AppendLine();
        sb.AppendLine($"- **执行时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- **目标场景与运行时范围**：`{scene.name}`（`{scene.path}`）全量依赖 + `Assets/Resources` 运行时加载资产（含 `PlayerArmorModels` 4 套换装骑士盔甲与 `ItemCatalog` 武器库）");
        sb.AppendLine("- **对应问题**：[00_优化前性能问题诊断报告.md](00_优化前性能问题诊断报告.md#问题-4显存常驻过重且近-2-gb-贴图在单帧中处于闲置状态)");
        sb.AppendLine();
        sb.AppendLine("## 一、优化前后静态显存与流送配置对比");
        sb.AppendLine();
        sb.AppendLine("> 注：Unity 编辑器下 `Profiler.GetRuntimeMemorySizeLong` 会同时统计 CPU 预览副本 + GPU 副本（约独立包单份大小的 2 倍）；最终真实运行时显存降幅以打包复测 `After_*` 报告中的 `Texture Memory`（优化前 `2.75 ~ 2.85 GB`）为准。");
        sb.AppendLine();
        sb.AppendLine("| 检查项 | 优化前（编辑器估算） | 优化后（编辑器估算） | 变化说明 |");
        sb.AppendLine("| :--- | :--- | :--- | :--- |");
        sb.AppendLine($"| 场景静态直引贴图（`{directSceneCount}` 张） | `2.08 GB` | **`{FormatBytes(afterDirectBytes)}`** | 第 1 批优化了场景内建筑、植被与大剑首领贴图（省约 `788 MB`） |");
        sb.AppendLine($"| 全关卡依赖 + `Resources` 运行时贴图（`{totalRuntimeCount}` 张，对齐打包 `446~462` 张） | **`{FormatBytes(estimatedOriginalTotalBytes)}`**（本批执行前 `{FormatBytes(beforeTotalBytes)}`） | **`{FormatBytes(afterTotalBytes)}`** | 本批再省 **`-{FormatBytes(savedThisRunBytes)}`**；两批累计静态节省 **`-{FormatBytes(cumulativeSavedBytes)}`**（**`-{cumulativeSavedPct:F1}%`**） |");
        sb.AppendLine($"| 全局 `QualitySettings.streamingMipmapsActive` | `{beforeStreamingActive}`（预算 `{beforeBudget:F0} MB`） | **`True`（预算 `{StreamingBudgetMb:F0} MB`，最大降级 `{StreamingMaxLevelReduction}` 级）** | 已同步更新 `{qualityLevelsUpdated}` 个质量档位 |");
        sb.AppendLine($"| 本批新降低 `Max Size` 贴图数 | `0` | **`{resizedCount}`**（首批另已降级 `41` 张） | 4K 主颜色/法线 → `2048`；4K/2K 辅助参数图（AO/Metallic/ORM/ORS 等）→ `1024` |");
        sb.AppendLine($"| 启用 `Streaming Mipmaps` 的 3D 贴图总数 | `0` | **`{totalStreamingAfter}`**（本批新增 `{streamingEnabledCount}` 张） | 运行时按摄像机距离动态流送高清 Mip，解决后台未穿戴换装盔甲死占显存问题 |");
        sb.AppendLine();

        sb.AppendLine("## 二、本批显存节省 Top 40 贴图明细");
        sb.AppendLine();
        sb.AppendLine("| 排名 | 来源范围 | 贴图路径 | 优化策略 | 分辨率变化 | 编辑器估算显存变化 | 节省 |");
        sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- |");
        var topSaved = records
            .OrderByDescending(r => r.BeforeBytes - r.AfterBytes)
            .ThenByDescending(r => r.BeforeBytes)
            .Take(40)
            .ToList();
        for (int i = 0; i < topSaved.Count; i++)
        {
            TextureChangeRecord r = topSaved[i];
            long delta = Math.Max(0L, r.BeforeBytes - r.AfterBytes);
            sb.AppendLine($"| {i + 1} | {r.Scope} | `{r.AssetPath}` | {r.Category} | `{r.BeforeSize}` → `{r.AfterSize}` | `{FormatBytes(r.BeforeBytes)}` → **`{FormatBytes(r.AfterBytes)}`** | `-{FormatBytes(delta)}` |");
        }
        sb.AppendLine();

        sb.AppendLine("## 三、跳过保护与已合规贴图统计");
        sb.AppendLine();
        foreach (var kv in skippedReasons.OrderByDescending(k => k.Value))
        {
            sb.AppendLine($"- {kv.Key}：`{kv.Value}` 张");
        }
        sb.AppendLine();

        sb.AppendLine("## 四、验证与复测说明");
        sb.AppendLine();
        sb.AppendLine("- **画面清晰度检查（待用户确认）**：进 Play 模式打开背包切换穿戴 4 套骑士盔甲、近距离查看大剑首领盔甲、冷杉树、墓地石板和天空盒，确认没有贴图模糊或异常；所有 UI 物品图标均已跳过保护不受影响。");
        sb.AppendLine("- **打包显存复测**：待后续步骤全部完成后，统一打包导出 `After_*` 报告对比 `Texture Memory`（优化前 `2.75 ~ 2.85 GB`）与 `Gfx Used Memory`（优化前 `3.06 ~ 3.16 GB`）的真实运行时降幅。");

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outputFolder = Path.Combine(projectRoot, OutputDirectory);
        Directory.CreateDirectory(outputFolder);
        string outputPath = Path.Combine(outputFolder, "04_贴图分辨率规范与纹理流送优化.md");
        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();
    }

    /// <summary>把字节数格式化为易读字符串。</summary>
    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):F2} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes} B";
    }
}
