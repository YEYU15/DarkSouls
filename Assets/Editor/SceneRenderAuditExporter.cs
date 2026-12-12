using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>只读扫描当前打开场景的三角面大户、阴影投射体、蒙皮网格、贴图与网格显存占用以及材质/Shader分布，输出到 docs/性能优化。</summary>
public static class SceneRenderAuditExporter
{
    /// <summary>体检清单输出的项目相对目录。</summary>
    private const string OutputDirectory = "docs/性能优化";

    /// <summary>按共享网格汇总的三角面与阴影统计数据。</summary>
    private sealed class MeshGroupStat
    {
        /// <summary>网格资产引用。</summary>
        public Mesh Mesh;

        /// <summary>网格资产路径或名称。</summary>
        public string AssetPath;

        /// <summary>单网格三角面数。</summary>
        public int TrianglesPerMesh;

        /// <summary>场景中激活状态的渲染器实例数。</summary>
        public int InstanceCount;

        /// <summary>开启实时阴影投射的实例数。</summary>
        public int ShadowCasterCount;

        /// <summary>处于 LODGroup 管控下的实例数。</summary>
        public int LodControlledCount;

        /// <summary>网格在运行时占用的估算显存字节数。</summary>
        public long RuntimeMemoryBytes;

        /// <summary>一个代表性场景节点层级路径，便于定位。</summary>
        public string SampleObjectPath;
    }

    /// <summary>按 Shader 汇总的场景材质与渲染器分布。</summary>
    private sealed class ShaderGroupStat
    {
        /// <summary>着色器对象引用，用于查询 Unity 官方 SRP Batcher 兼容性与原因。</summary>
        public Shader Shader;

        /// <summary>着色器名称。</summary>
        public string ShaderName;

        /// <summary>使用该着色器的不同材质数量。</summary>
        public HashSet<Material> Materials = new HashSet<Material>();

        /// <summary>使用该着色器的渲染器槽位次数。</summary>
        public int RendererSlotCount;

        /// <summary>开启实时阴影投射的槽位次数。</summary>
        public int ShadowSlotCount;

        /// <summary>开启 GPU Instancing 的材质数量。</summary>
        public int InstancingEnabledMaterials;
    }

    /// <summary>场景中某张贴图的显存与引用统计。</summary>
    private sealed class TextureStat
    {
        /// <summary>贴图对象。</summary>
        public Texture Texture;

        /// <summary>资源路径。</summary>
        public string AssetPath;

        /// <summary>运行时估算内存占用字节数。</summary>
        public long RuntimeBytes;

        /// <summary>引用该贴图的材质数量。</summary>
        public int MaterialRefCount;
    }

    /// <summary>只读扫描当前活动场景并导出详细渲染与显存体检清单，不修改任何场景对象或资产。</summary>
    [MenuItem("Tools/性能优化/扫描当前场景渲染与显存大户")]
    public static void ExportCurrentSceneRenderAudit()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("当前没有有效的活动场景。");
            return;
        }

        var report = new StringBuilder(32768);
        report.AppendLine("# 场景渲染与显存只读体检清单");
        report.AppendLine();
        report.AppendLine($"- **扫描时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"- **当前场景**：`{scene.name}`（`{scene.path}`）");
        report.AppendLine();

        Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Light[] allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Terrain[] allTerrains = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        LODGroup[] allLodGroups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        var meshStats = new Dictionary<Mesh, MeshGroupStat>(512);
        var shaderStats = new Dictionary<string, ShaderGroupStat>(64);
        var uniqueMaterials = new HashSet<Material>();
        var textureStats = new Dictionary<Texture, TextureStat>(512);
        var skinnedGroups = new Dictionary<string, (int count, int offscreenCount, long totalTris)>(32);

        int totalEnabledRenderers = 0;
        int totalShadowCasters = 0;
        int occluderStaticCount = 0;
        int occludeeStaticCount = 0;
        int batchingStaticCount = 0;
        int lodControlledRenderers = 0;
        long totalSceneTriangles = 0;
        long totalShadowTriangles = 0;
        int totalSkinnedRenderers = 0;
        int offscreenSkinnedRenderers = 0;

        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null || !r.enabled) continue;
            totalEnabledRenderers++;

            bool castsShadow = r.shadowCastingMode != ShadowCastingMode.Off;
            if (castsShadow) totalShadowCasters++;

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            if ((flags & StaticEditorFlags.OccluderStatic) != 0) occluderStaticCount++;
            if ((flags & StaticEditorFlags.OccludeeStatic) != 0) occludeeStaticCount++;
            if ((flags & StaticEditorFlags.BatchingStatic) != 0) batchingStaticCount++;

            bool underLod = r.GetComponentInParent<LODGroup>() != null;
            if (underLod) lodControlledRenderers++;

            Mesh mesh = null;
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf))
            {
                mesh = mf.sharedMesh;
            }
            else if (r is SkinnedMeshRenderer smr)
            {
                mesh = smr.sharedMesh;
                totalSkinnedRenderers++;
                if (smr.updateWhenOffscreen) offscreenSkinnedRenderers++;

                string rootName = r.transform.root.name;
                long smrTris = mesh != null ? GetMeshTriangleCount(mesh) : 0;
                skinnedGroups.TryGetValue(rootName, out var sg);
                sg.count++;
                if (smr.updateWhenOffscreen) sg.offscreenCount++;
                sg.totalTris += smrTris;
                skinnedGroups[rootName] = sg;
            }

            if (mesh != null)
            {
                int tris = GetMeshTriangleCount(mesh);
                totalSceneTriangles += tris;
                if (castsShadow) totalShadowTriangles += tris;

                if (!meshStats.TryGetValue(mesh, out MeshGroupStat stat))
                {
                    string path = AssetDatabase.GetAssetPath(mesh);
                    stat = new MeshGroupStat
                    {
                        Mesh = mesh,
                        AssetPath = string.IsNullOrEmpty(path) ? mesh.name : $"{path} :: {mesh.name}",
                        TrianglesPerMesh = tris,
                        RuntimeMemoryBytes = Profiler.GetRuntimeMemorySizeLong(mesh),
                        SampleObjectPath = GetShortHierarchyPath(r.transform)
                    };
                    meshStats[mesh] = stat;
                }

                stat.InstanceCount++;
                if (castsShadow) stat.ShadowCasterCount++;
                if (underLod) stat.LodControlledCount++;
            }

            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null) continue;
                uniqueMaterials.Add(mat);

                string shaderName = mat.shader != null ? mat.shader.name : "(Missing Shader)";
                if (!shaderStats.TryGetValue(shaderName, out ShaderGroupStat sStat))
                {
                    sStat = new ShaderGroupStat { Shader = mat.shader, ShaderName = shaderName };
                    shaderStats[shaderName] = sStat;
                }

                if (sStat.Materials.Add(mat) && mat.enableInstancing)
                {
                    sStat.InstancingEnabledMaterials++;
                }

                sStat.RendererSlotCount++;
                if (castsShadow) sStat.ShadowSlotCount++;
            }
        }

        // 收集所有材质与地形引用的贴图，统计真实显存占用排名。
        foreach (Material mat in uniqueMaterials)
        {
            CollectMaterialTextures(mat, textureStats);
        }
        for (int t = 0; t < allTerrains.Length; t++)
        {
            CollectTerrainTextures(allTerrains[t], textureStats);
        }

        AppendOverviewSection(
            report,
            scene,
            totalEnabledRenderers,
            totalShadowCasters,
            totalSceneTriangles,
            totalShadowTriangles,
            occluderStaticCount,
            occludeeStaticCount,
            batchingStaticCount,
            lodControlledRenderers,
            allLodGroups.Length,
            totalSkinnedRenderers,
            offscreenSkinnedRenderers,
            allLights,
            allTerrains,
            uniqueMaterials.Count,
            textureStats,
            meshStats);

        AppendTopMeshTrianglesSection(report, meshStats);
        AppendTopShadowCastersSection(report, meshStats);
        AppendSkinnedMeshesSection(report, skinnedGroups);
        AppendShadersSection(report, shaderStats);
        AppendTopTexturesSection(report, textureStats);
        AppendTopMemoryMeshesSection(report, meshStats);

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outputFolder = Path.Combine(projectRoot, OutputDirectory);
        Directory.CreateDirectory(outputFolder);
        string outputPath = Path.Combine(outputFolder, "场景渲染与显存体检清单.md");
        File.WriteAllText(outputPath, report.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        Debug.Log("场景渲染与显存体检清单导出完成：" + outputPath);
    }

    /// <summary>输出场景渲染管线设置、遮挡剔除状态、光源、阴影与显存总览。</summary>
    private static void AppendOverviewSection(
        StringBuilder report,
        Scene scene,
        int totalRenderers,
        int totalShadowCasters,
        long totalSceneTriangles,
        long totalShadowTriangles,
        int occluderStaticCount,
        int occludeeStaticCount,
        int batchingStaticCount,
        int lodControlledRenderers,
        int lodGroupCount,
        int totalSkinnedRenderers,
        int offscreenSkinnedRenderers,
        Light[] lights,
        Terrain[] terrains,
        int uniqueMaterialCount,
        Dictionary<Texture, TextureStat> textureStats,
        Dictionary<Mesh, MeshGroupStat> meshStats)
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        long totalTexBytes = textureStats.Values.Sum(t => t.RuntimeBytes);
        long totalMeshBytes = meshStats.Values.Sum(m => m.RuntimeMemoryBytes);
        int realtimeLights = lights.Count(l => l != null && l.enabled);
        int shadowLights = lights.Count(l => l != null && l.enabled && l.shadows != LightShadows.None);

        report.AppendLine("## 1. 场景与管线总览");
        report.AppendLine();
        report.AppendLine("| 检查项 | 当前状态 |");
        report.AppendLine("| :--- | :--- |");
        report.AppendLine($"| 启用中的 Renderer 总数 | `{totalRenderers:N0}` |");
        report.AppendLine($"| 开启实时阴影投射的 Renderer 数 | **`{totalShadowCasters:N0}`**（占 `{100.0 * totalShadowCasters / Math.Max(1, totalRenderers):F1}%`） |");
        report.AppendLine($"| 场景网格静态累计三角面（不含地形/重复阴影） | **`{FormatCount(totalSceneTriangles)}`**（投射阴影面数 `{FormatCount(totalShadowTriangles)}`） |");
        report.AppendLine($"| 静态标记覆盖（Occluder / Occludee / Batching） | `{occluderStaticCount}` / `{occludeeStaticCount}` / `{batchingStaticCount}` |");
        report.AppendLine($"| 烘焙遮挡剔除数据（Umbra Data Size） | **`{FormatBytes(StaticOcclusionCulling.umbraDataSize)}`**（`0 B` 表示未烘焙 Occlusion Culling） |");
        report.AppendLine($"| LODGroup 数量 / 受 LOD 管控的 Renderer 数 | `{lodGroupCount}` / `{lodControlledRenderers}`（占 `{100.0 * lodControlledRenderers / Math.Max(1, totalRenderers):F1}%`） |");
        report.AppendLine($"| SkinnedMeshRenderer 总数 / 开启 UpdateWhenOffscreen 数 | `{totalSkinnedRenderers}` / `{offscreenSkinnedRenderers}` |");
        report.AppendLine($"| 启用光源数 / 开启阴影光源数 | `{realtimeLights}` / `{shadowLights}` |");
        report.AppendLine($"| Terrain 地形数量 | `{terrains.Length}` |");
        report.AppendLine($"| 场景引用独立材质数 / 唯一网格数 / 唯一贴图数 | `{uniqueMaterialCount}` / `{meshStats.Count}` / `{textureStats.Count}` |");
        report.AppendLine($"| 场景引用贴图运行时估算显存合计 | **`{FormatBytes(totalTexBytes)}`** |");
        HashSet<Texture> allRuntimeTextures = Step4TextureMemoryOptimizer.CollectSceneAndRuntimeDependencyTextures(scene);
        long allRuntimeTexBytes = allRuntimeTextures.Sum(t => t != null ? Profiler.GetRuntimeMemorySizeLong(t) : 0L);
        report.AppendLine($"| 全关卡依赖 + Resources 运行时贴图（含换装与武器库） | **`{allRuntimeTextures.Count}` 张 / `{FormatBytes(allRuntimeTexBytes)}`** |");
        report.AppendLine($"| 场景引用网格运行时估算内存合计 | **`{FormatBytes(totalMeshBytes)}`** |");
        report.AppendLine($"| QualitySettings.streamingMipmapsActive（纹理流送总开关） | `{QualitySettings.streamingMipmapsActive}`（预算 `{QualitySettings.streamingMipmapsMemoryBudget:F0} MB`） |");
        if (urp != null)
        {
            report.AppendLine($"| 当前 URP 管线资产 | `{urp.name}`（RenderScale `{urp.renderScale:F2}`，SRP Batcher `{urp.useSRPBatcher}`，ShadowDistance `{urp.shadowDistance:F0} m`，Cascades `{urp.shadowCascadeCount}`，MainLightShadowRes `{urp.mainLightShadowmapResolution}`） |");
        }
        report.AppendLine();
    }

    /// <summary>按“单模型面数 × 场景实例数”总贡献排出前 25 名三角面大户。</summary>
    private static void AppendTopMeshTrianglesSection(StringBuilder report, Dictionary<Mesh, MeshGroupStat> meshStats)
    {
        report.AppendLine("## 2. 场景三角面总贡献 Top 25（单模型面数 × 实例数）");
        report.AppendLine();
        report.AppendLine("| 排名 | 模型 / 网格资产 | 单网格面数 | 实例数 | 累计总面数 | 投射阴影数 | 受 LOD 管控数 | 示例物体 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

        var top = meshStats.Values
            .OrderByDescending(s => (long)s.TrianglesPerMesh * s.InstanceCount)
            .Take(25)
            .ToList();

        for (int i = 0; i < top.Count; i++)
        {
            MeshGroupStat s = top[i];
            long total = (long)s.TrianglesPerMesh * s.InstanceCount;
            report.AppendLine($"| {i + 1} | `{s.AssetPath}` | `{FormatCount(s.TrianglesPerMesh)}` | `{s.InstanceCount}` | **`{FormatCount(total)}`** | `{s.ShadowCasterCount}` | `{s.LodControlledCount}` | `{s.SampleObjectPath}` |");
        }
        report.AppendLine();
    }

    /// <summary>按开启实时阴影的实例数与阴影面数列出 Top 20 阴影投射体大户。</summary>
    private static void AppendTopShadowCastersSection(StringBuilder report, Dictionary<Mesh, MeshGroupStat> meshStats)
    {
        report.AppendLine("## 3. 实时阴影投射体大户 Top 20（按开启阴影实例数排序）");
        report.AppendLine();
        report.AppendLine("| 排名 | 模型 / 网格资产 | 阴影实例数 | 单网格面数 | 阴影总面数 | 示例物体 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");

        var top = meshStats.Values
            .Where(s => s.ShadowCasterCount > 0)
            .OrderByDescending(s => s.ShadowCasterCount)
            .ThenByDescending(s => (long)s.TrianglesPerMesh * s.ShadowCasterCount)
            .Take(20)
            .ToList();

        for (int i = 0; i < top.Count; i++)
        {
            MeshGroupStat s = top[i];
            long shadowTris = (long)s.TrianglesPerMesh * s.ShadowCasterCount;
            report.AppendLine($"| {i + 1} | `{s.AssetPath}` | **`{s.ShadowCasterCount}`** | `{FormatCount(s.TrianglesPerMesh)}` | `{FormatCount(shadowTris)}` | `{s.SampleObjectPath}` |");
        }
        report.AppendLine();
    }

    /// <summary>按根节点汇总场景中全部 SkinnedMeshRenderer 的归属、面数与离屏更新设置。</summary>
    private static void AppendSkinnedMeshesSection(StringBuilder report, Dictionary<string, (int count, int offscreenCount, long totalTris)> skinnedGroups)
    {
        report.AppendLine("## 4. 蒙皮网格（SkinnedMeshRenderer）分布清点");
        report.AppendLine();
        report.AppendLine("| 根物体名称 | 蒙皮网格部件数 | UpdateWhenOffscreen 数 | 合计三角面 |");
        report.AppendLine("| :--- | :--- | :--- | :--- |");

        foreach (var kv in skinnedGroups.OrderByDescending(k => k.Value.count))
        {
            report.AppendLine($"| `{kv.Key}` | `{kv.Value.count}` | `{kv.Value.offscreenCount}` | `{FormatCount(kv.Value.totalTris)}` |");
        }
        report.AppendLine();
    }

    /// <summary>按渲染器槽位数量列出场景使用的全部 Shader 分布，用于排查 Non-SRP Compatible 与 SetPass 偏高。</summary>
    private static void AppendShadersSection(StringBuilder report, Dictionary<string, ShaderGroupStat> shaderStats)
    {
        report.AppendLine("## 5. 场景着色器（Shader）与 SRP Batcher 兼容性分布");
        report.AppendLine();
        report.AppendLine("| 排名 | Shader 名称 | 渲染器槽位数 | 投射阴影槽位数 | 独立材质数 | GPU Instancing 材质数 | Unity 官方 SRP Batcher 判定 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

        var list = shaderStats.Values
            .OrderByDescending(s => s.RendererSlotCount)
            .ToList();

        for (int i = 0; i < list.Count; i++)
        {
            ShaderGroupStat s = list[i];
            string srpStatus = DescribeSrpBatcherCompatibility(s.Shader);
            report.AppendLine($"| {i + 1} | `{s.ShaderName}` | **`{s.RendererSlotCount}`** | `{s.ShadowSlotCount}` | `{s.Materials.Count}` | `{s.InstancingEnabledMaterials}` | {srpStatus} |");
        }
        report.AppendLine();
    }

    /// <summary>通过反射调用 Unity Inspector 同款 ShaderUtil.GetSRPBatcherCompatibilityCode 获取精确的 SRP Batcher 兼容性及原因。</summary>
    private static string DescribeSrpBatcherCompatibility(Shader shader)
    {
        if (shader == null) return "Missing";
        try
        {
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var codeMethod = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", flags);
            var reasonMethod = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", flags);
            if (codeMethod == null) return "未知(API不可用)";

            int code = (int)codeMethod.Invoke(null, new object[] { shader, 0 });
            if (code == 0) return "✅ compatible";

            string reason = reasonMethod != null
                ? (string)reasonMethod.Invoke(null, new object[] { shader, 0, code })
                : $"code={code}";
            reason = string.IsNullOrEmpty(reason) ? $"code={code}" : reason.Replace("\r", " ").Replace("\n", " ").Replace("|", "/").Trim();
            return $"❌ **not compatible**（`{reason}`）";
        }
        catch (Exception ex)
        {
            return $"查询失败({ex.Message})";
        }
    }

    /// <summary>按运行时显存占用降序排出前 35 张最大贴图，检查 4K 原图、压缩格式与流送配置。</summary>
    private static void AppendTopTexturesSection(StringBuilder report, Dictionary<Texture, TextureStat> textureStats)
    {
        report.AppendLine("## 6. 场景贴图显存占用 Top 35（按运行时估算显存排序）");
        report.AppendLine();
        report.AppendLine("| 排名 | 贴图资源路径 | 分辨率 | 格式 / Mipmap / Streaming | 估算显存 | 引用材质数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");

        var top = textureStats.Values
            .OrderByDescending(t => t.RuntimeBytes)
            .Take(35)
            .ToList();

        for (int i = 0; i < top.Count; i++)
        {
            TextureStat t = top[i];
            string sizeText = $"{t.Texture.width}x{t.Texture.height}";
            string extra = DescribeTextureDetails(t.Texture);
            report.AppendLine($"| {i + 1} | `{t.AssetPath}` | `{sizeText}` | `{extra}` | **`{FormatBytes(t.RuntimeBytes)}`** | `{t.MaterialRefCount}` |");
        }
        report.AppendLine();
    }

    /// <summary>按运行时网格内存降序排出前 20 个最大网格资产。</summary>
    private static void AppendTopMemoryMeshesSection(StringBuilder report, Dictionary<Mesh, MeshGroupStat> meshStats)
    {
        report.AppendLine("## 7. 场景网格内存占用 Top 20（按单个 Mesh 运行时内存排序）");
        report.AppendLine();
        report.AppendLine("| 排名 | 模型 / 网格资产 | 单网格面数 | 是否可读(isReadable) | 运行时内存 | 场景实例数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");

        var top = meshStats.Values
            .OrderByDescending(m => m.RuntimeMemoryBytes)
            .Take(20)
            .ToList();

        for (int i = 0; i < top.Count; i++)
        {
            MeshGroupStat m = top[i];
            report.AppendLine($"| {i + 1} | `{m.AssetPath}` | `{FormatCount(m.TrianglesPerMesh)}` | `{m.Mesh.isReadable}` | **`{FormatBytes(m.RuntimeMemoryBytes)}`** | `{m.InstanceCount}` |");
        }
        report.AppendLine();
    }

    /// <summary>扫描材质上全部纹理属性，累加唯一贴图引用计数与运行时显存。</summary>
    private static void CollectMaterialTextures(Material mat, Dictionary<Texture, TextureStat> textureStats)
    {
        if (mat == null || mat.shader == null) return;
        Shader shader = mat.shader;
        int propCount = shader.GetPropertyCount();
        var seenInThisMat = new HashSet<Texture>();

        for (int i = 0; i < propCount; i++)
        {
            if (shader.GetPropertyType(i) != ShaderPropertyType.Texture) continue;
            string propName = shader.GetPropertyName(i);
            Texture tex = mat.GetTexture(propName);
            if (tex == null || !seenInThisMat.Add(tex)) continue;
            RegisterTexture(tex, textureStats);
        }
    }

    /// <summary>扫描地形图层贴图（漫反射、法线、遮罩与树/草原型贴图），避免遗漏地形显存大户。</summary>
    private static void CollectTerrainTextures(Terrain terrain, Dictionary<Texture, TextureStat> textureStats)
    {
        if (terrain == null || terrain.terrainData == null) return;
        TerrainData td = terrain.terrainData;
        TerrainLayer[] layers = td.terrainLayers;
        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                TerrainLayer layer = layers[i];
                if (layer == null) continue;
                RegisterTexture(layer.diffuseTexture, textureStats);
                RegisterTexture(layer.normalMapTexture, textureStats);
                RegisterTexture(layer.maskMapTexture, textureStats);
            }
        }
        if (terrain.materialTemplate != null)
        {
            CollectMaterialTextures(terrain.materialTemplate, textureStats);
        }
    }

    /// <summary>登记一张唯一贴图并记录其估算显存与引用次数。</summary>
    private static void RegisterTexture(Texture tex, Dictionary<Texture, TextureStat> textureStats)
    {
        if (tex == null) return;
        if (!textureStats.TryGetValue(tex, out TextureStat stat))
        {
            string path = AssetDatabase.GetAssetPath(tex);
            stat = new TextureStat
            {
                Texture = tex,
                AssetPath = string.IsNullOrEmpty(path) ? tex.name : path,
                RuntimeBytes = Profiler.GetRuntimeMemorySizeLong(tex)
            };
            textureStats[tex] = stat;
        }
        stat.MaterialRefCount++;
    }

    /// <summary>安全计算网格全部子网格的三角面总数。</summary>
    private static int GetMeshTriangleCount(Mesh mesh)
    {
        long totalIndices = 0;
        int subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < subMeshCount; i++)
        {
            if (mesh.GetTopology(i) == MeshTopology.Triangles)
                totalIndices += mesh.GetIndexCount(i);
        }
        return (int)(totalIndices / 3);
    }

    /// <summary>返回贴图的格式、Mipmap 数量及是否启用流送信息。</summary>
    private static string DescribeTextureDetails(Texture tex)
    {
        if (tex is Texture2D t2d)
        {
            return $"{t2d.format} | Mips:{t2d.mipmapCount} | Stream:{t2d.streamingMipmaps}";
        }
        return $"{tex.graphicsFormat} | Mips:{tex.mipmapCount}";
    }

    /// <summary>生成最多 3 层级的简短物体路径，便于快速在 Hierarchy 定位。</summary>
    private static string GetShortHierarchyPath(Transform target)
    {
        var parts = new List<string>(4);
        Transform current = target;
        while (current != null && parts.Count < 3)
        {
            parts.Add(current.name);
            current = current.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    /// <summary>把较大整数格式化为易读的 K / M 计数字符串。</summary>
    private static string FormatCount(long count)
    {
        if (count >= 1_000_000L) return $"{count / 1_000_000.0:F2}M";
        if (count >= 1_000L) return $"{count / 1_000.0:F1}K";
        return count.ToString("N0");
    }

    /// <summary>把字节数格式化为易读的 B / KB / MB / GB 字符串。</summary>
    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):F2} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes} B";
    }
}
