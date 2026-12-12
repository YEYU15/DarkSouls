using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>第 3 步渲染裁剪一键优化工具：安全补齐静态 Occluder/Occludee 标记、精简非必要实时阴影投射体、关闭非必要离屏蒙皮更新并重新烘焙遮挡剔除。</summary>
public static class Step3RenderCullingOptimizer
{
    /// <summary>优化报告输出的项目相对目录。</summary>
    private const string OutputDirectory = "docs/性能优化";

    /// <summary>透空或细碎结构关键词；命中时不自动新增 OccluderStatic，防止窗户、拱门或细柱误挡视线导致穿帮。</summary>
    private static readonly string[] OccluderExcludeKeywords =
    {
        "window", "arch", "gate", "fence", "railing", "iron", "tree", "fir", "foliage",
        "leaf", "leaves", "branch", "bush", "grass", "ivy", "pew", "candle", "pillar",
        "pinnacle", "spire", "cross", "stair", "grave", "tomb", "statue", "ruin",
        "water", "cloud", "fog", "fire", "flame", "ash", "ember", "lantern", "lamp",
        "窗", "拱", "门", "栏", "树", "叶", "草", "椅", "烛", "柱", "塔", "阶", "墓", "碑", "水", "雾", "云", "火"
    };

    /// <summary>绝对不标记静态的动态、可破坏或特效节点关键词。</summary>
    private static readonly string[] DynamicExcludeKeywords =
    {
        "water", "shallowwater", "cloudsea", "fire", "flame", "ash", "ember", "fog",
        "trigger", "sensor", "pickup", "chest", "lever", "spawn", "checkpoint", "player", "enemy", "boss"
    };

    /// <summary>适合安全关闭实时阴影投射的小物件与远景低模关键词。</summary>
    private static readonly string[] ShadowOffMeshKeywords =
    {
        "tile_01", "tile_02", "candle_small", "_lod2", "_lod3", "_lod4", "_cross",
        "sm_cliff_01_lod", "sm_cliff_02_lod", "sm_cliff_03_lod",
        "pebble", "debris", "splinter", "grass", "fern", "ivy"
    };

    /// <summary>处于深渊底层或远景不可见阴影区域的路径关键词。</summary>
    private static readonly string[] ShadowOffPathKeywords =
    {
        "深渊托底", "undergroundabyss", "deepabyss", "outerabyss", "abysscore", "远景云海孤峰"
    };

    /// <summary>执行第 3 步优化：安全补齐遮挡静态标记、精简非必要阴影投射体、修复离屏蒙皮包围盒并关闭 UpdateWhenOffscreen，最后重新烘焙遮挡剔除。</summary>
    [MenuItem("Tools/性能优化/执行第3步：遮挡剔除、阴影精简与离屏蒙皮优化")]
    public static void RunStep3Optimization()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("当前没有有效的活动场景。");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("第3步性能优化：遮挡标记、阴影精简与离屏蒙皮");

        Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        int beforeOccluder = 0;
        int beforeOccludee = 0;
        int beforeShadowCasters = 0;
        int beforeOffscreenSkinned = 0;

        int addedOccluder = 0;
        int addedOccludee = 0;
        int disabledShadowsByLodOrSmall = 0;
        int disabledShadowsByAbyss = 0;
        int disabledShadowsByTinyBounds = 0;
        int disabledOffscreenSkinned = 0;
        int expandedSkinnedBounds = 0;

        var shadowOffBreakdown = new Dictionary<string, int>(32);
        var skinnedDetails = new List<string>(16);

        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null || !r.enabled) continue;

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            if ((flags & StaticEditorFlags.OccluderStatic) != 0) beforeOccluder++;
            if ((flags & StaticEditorFlags.OccludeeStatic) != 0) beforeOccludee++;
            if (r.shadowCastingMode != ShadowCastingMode.Off) beforeShadowCasters++;

            // 1. 处理蒙皮网格的离屏更新（SkinnedMeshRenderer）。
            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.updateWhenOffscreen)
                {
                    beforeOffscreenSkinned++;
                    Undo.RecordObject(smr, "关闭非必要离屏蒙皮更新并确保安全包围盒");
                    Bounds lb = smr.localBounds;
                    bool expanded = false;
                    Vector3 size = lb.size;
                    if (size.x < 1.8f || size.y < 2.2f || size.z < 1.8f)
                    {
                        lb.size = new Vector3(
                            Mathf.Max(size.x, 2.2f),
                            Mathf.Max(size.y, 2.6f),
                            Mathf.Max(size.z, 2.2f));
                        smr.localBounds = lb;
                        expanded = true;
                        expandedSkinnedBounds++;
                    }
                    smr.updateWhenOffscreen = false;
                    disabledOffscreenSkinned++;
                    skinnedDetails.Add($"- `{GetFullPath(smr.transform)}`（原包围盒 `{size.x:F2}x{size.y:F2}x{size.z:F2}`{(expanded ? " -> 已扩展至安全尺寸" : " -> 包围盒已足够")}）");
                }
                continue;
            }

            // 仅对静态网格渲染器处理遮挡标记与阴影裁剪，不碰粒子、拖尾与动态角色。
            if (r is not MeshRenderer mr) continue;
            if (IsDynamicOrExcludedObject(mr.gameObject)) continue;

            string fullPath = GetFullPath(mr.transform);
            string meshName = GetMeshName(mr);
            string assetPath = GetMeshAssetPath(mr);
            string combinedLower = (fullPath + " " + meshName + " " + assetPath).ToLowerInvariant();
            bool hasOnlyOpaqueMaterials = HasOnlyOpaqueMaterials(mr);
            Vector3 boundsSize = mr.bounds.size;

            // 2. 增量安全补齐静态遮挡标记（保留原有标记，仅做增量补齐）。
            StaticEditorFlags newFlags = flags;
            if ((newFlags & StaticEditorFlags.OccludeeStatic) == 0)
            {
                newFlags |= StaticEditorFlags.OccludeeStatic;
                addedOccludee++;
            }

            if ((newFlags & StaticEditorFlags.OccluderStatic) == 0 &&
                hasOnlyOpaqueMaterials &&
                IsSafeSolidOccluder(combinedLower, boundsSize))
            {
                newFlags |= StaticEditorFlags.OccluderStatic;
                addedOccluder++;
            }

            if (newFlags != flags)
            {
                Undo.RecordObject(mr.gameObject, "补齐静态遮挡标记");
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, newFlags);
            }

            // 3. 安全精简肉眼不可察觉的实时阴影投射体。
            if (mr.shadowCastingMode != ShadowCastingMode.Off)
            {
                string offReason = ResolveSafeShadowOffReason(meshName.ToLowerInvariant(), assetPath.ToLowerInvariant(), fullPath.ToLowerInvariant(), boundsSize);
                if (!string.IsNullOrEmpty(offReason))
                {
                    Undo.RecordObject(mr, "关闭非必要实时阴影投射");
                    mr.shadowCastingMode = ShadowCastingMode.Off;

                    if (offReason == "深渊/远景云海") disabledShadowsByAbyss++;
                    else if (offReason == "微型贴地装饰") disabledShadowsByTinyBounds++;
                    else disabledShadowsByLodOrSmall++;

                    string key = string.IsNullOrEmpty(meshName) ? offReason : $"{offReason} :: {meshName}";
                    shadowOffBreakdown.TryGetValue(key, out int prev);
                    shadowOffBreakdown[key] = prev + 1;
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        // 重新统计修改后的数量并触发一次最新遮挡剔除烘焙。
        int afterOccluder = 0;
        int afterOccludee = 0;
        int afterShadowCasters = 0;
        int afterOffscreenSkinned = 0;

        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null || !r.enabled) continue;

            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
            if ((flags & StaticEditorFlags.OccluderStatic) != 0) afterOccluder++;
            if ((flags & StaticEditorFlags.OccludeeStatic) != 0) afterOccludee++;
            if (r.shadowCastingMode != ShadowCastingMode.Off) afterShadowCasters++;
            if (r is SkinnedMeshRenderer smr && smr.updateWhenOffscreen) afterOffscreenSkinned++;
        }

        long umbraBytesBefore = StaticOcclusionCulling.umbraDataSize;
        bool bakeOk = StaticOcclusionCulling.Compute();
        long umbraBytesAfter = StaticOcclusionCulling.umbraDataSize;

        WriteStep3Report(
            scene,
            allRenderers.Count(r => r != null && r.enabled),
            beforeOccluder, afterOccluder, addedOccluder,
            beforeOccludee, afterOccludee, addedOccludee,
            beforeShadowCasters, afterShadowCasters,
            disabledShadowsByLodOrSmall, disabledShadowsByAbyss, disabledShadowsByTinyBounds,
            beforeOffscreenSkinned, afterOffscreenSkinned, disabledOffscreenSkinned, expandedSkinnedBounds,
            umbraBytesBefore, umbraBytesAfter, bakeOk,
            shadowOffBreakdown,
            skinnedDetails);

        Debug.Log($"第 3 步渲染裁剪优化完成！阴影投射体：{beforeShadowCasters} -> {afterShadowCasters}；Occluder：{beforeOccluder} -> {afterOccluder}；Occludee：{beforeOccludee} -> {afterOccludee}；离屏蒙皮：{beforeOffscreenSkinned} -> {afterOffscreenSkinned}；Occlusion 烘焙：{(bakeOk ? "成功" : "失败")}（{FormatBytes(umbraBytesAfter)}）。请按 Ctrl+S 保存场景。");
    }

    /// <summary>判断物体是否属于动态角色、刚体、可破坏长椅、可交互机关或粒子特效，命中则跳过静态标记与阴影修改。</summary>
    private static bool IsDynamicOrExcludedObject(GameObject go)
    {
        if (go.CompareTag("Player")) return true;
        if (go.GetComponentInParent<ActorController>() != null) return true;
        if (go.GetComponentInParent<ActorManager>() != null) return true;
        if (go.GetComponentInParent<BreakableCathedralPew>() != null) return true;
        if (go.GetComponentInParent<InteractiveObjectController>() != null) return true;
        if (go.GetComponentInParent<EventCasterManager>() != null) return true;
        if (go.GetComponentInParent<Rigidbody>() != null) return true;

        string lowerName = go.name.ToLowerInvariant();
        for (int i = 0; i < DynamicExcludeKeywords.Length; i++)
        {
            if (lowerName.Contains(DynamicExcludeKeywords[i])) return true;
        }
        return false;
    }

    /// <summary>检查渲染器上的全部有效材质是否均为不透明材质（renderQueue 小于 AlphaTest 2450）。</summary>
    private static bool HasOnlyOpaqueMaterials(Renderer renderer)
    {
        Material[] mats = renderer.sharedMaterials;
        if (mats == null || mats.Length == 0) return false;
        bool hasAny = false;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat == null) continue;
            hasAny = true;
            if (mat.renderQueue >= (int)RenderQueue.AlphaTest) return false;
        }
        return hasAny;
    }

    /// <summary>保守判断静态不透明物体是否适合作为实心 OccluderStatic（仅限大型山崖与大块实心建筑/地基，排除透空与细碎部件）。</summary>
    private static bool IsSafeSolidOccluder(string combinedLower, Vector3 boundsSize)
    {
        for (int i = 0; i < OccluderExcludeKeywords.Length; i++)
        {
            if (combinedLower.Contains(OccluderExcludeKeywords[i])) return false;
        }

        float maxDim = Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z));
        float minDim = Mathf.Min(boundsSize.x, Mathf.Min(boundsSize.y, boundsSize.z));
        float midDim = boundsSize.x + boundsSize.y + boundsSize.z - maxDim - minDim;

        if (combinedLower.Contains("coa_cliff_") || combinedLower.Contains("sm_cliff_"))
        {
            return maxDim >= 6.0f && midDim >= 3.0f && minDim >= 1.2f;
        }

        return maxDim >= 5.5f && midDim >= 3.0f && minDim >= 0.4f;
    }

    /// <summary>判断静态网格是否属于肉眼不可察觉的阴影投射体，命中时返回裁剪类别说明，否则返回空串保留阴影。</summary>
    private static string ResolveSafeShadowOffReason(string meshLower, string assetLower, string pathLower, Vector3 boundsSize)
    {
        for (int i = 0; i < ShadowOffMeshKeywords.Length; i++)
        {
            string kw = ShadowOffMeshKeywords[i];
            if (meshLower.Contains(kw) || assetLower.Contains(kw))
            {
                if (kw.StartsWith("_lod") || kw.Contains("cross") || kw.Contains("_lod")) return "远景低模LOD/十字片";
                return "贴地碎砖/小蜡烛/植被碎叶";
            }
        }

        for (int i = 0; i < ShadowOffPathKeywords.Length; i++)
        {
            if (pathLower.Contains(ShadowOffPathKeywords[i])) return "深渊/远景云海";
        }

        float maxDim = Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z));
        if (maxDim < 0.45f && boundsSize.y < 0.35f)
        {
            return "微型贴地装饰";
        }

        return string.Empty;
    }

    /// <summary>读取 MeshRenderer 关联的共享网格名称。</summary>
    private static string GetMeshName(MeshRenderer mr)
    {
        return mr.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null ? mf.sharedMesh.name : string.Empty;
    }

    /// <summary>读取 MeshRenderer 关联的共享网格资源路径。</summary>
    private static string GetMeshAssetPath(MeshRenderer mr)
    {
        if (!mr.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return string.Empty;
        return AssetDatabase.GetAssetPath(mf.sharedMesh) ?? string.Empty;
    }

    /// <summary>获取物体在场景中的完整层级路径。</summary>
    private static string GetFullPath(Transform t)
    {
        var stack = new Stack<string>(8);
        Transform cur = t;
        while (cur != null)
        {
            stack.Push(cur.name);
            cur = cur.parent;
        }
        return string.Join("/", stack);
    }

    /// <summary>将第 3 步全部改动明细与数量对比写入 docs/性能优化/03_遮挡剔除与阴影蒙皮优化.md。</summary>
    private static void WriteStep3Report(
        Scene scene,
        int totalRenderers,
        int beforeOccluder, int afterOccluder, int addedOccluder,
        int beforeOccludee, int afterOccludee, int addedOccludee,
        int beforeShadowCasters, int afterShadowCasters,
        int offByLodOrSmall, int offByAbyss, int offByTiny,
        int beforeOffscreenSkinned, int afterOffscreenSkinned, int disabledOffscreenSkinned, int expandedSkinnedBounds,
        long umbraBefore, long umbraAfter, bool bakeOk,
        Dictionary<string, int> shadowOffBreakdown,
        List<string> skinnedDetails)
    {
        var sb = new StringBuilder(8192);
        sb.AppendLine("# 03. 遮挡剔除（Occlusion Culling）、非必要阴影裁剪与离屏蒙皮优化");
        sb.AppendLine();
        sb.AppendLine($"- **执行时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- **目标场景**：`{scene.name}`（`{scene.path}`）");
        sb.AppendLine("- **对应问题**：[00_优化前性能问题诊断报告.md](00_优化前性能问题诊断报告.md#问题-3三角面数绘制调用与阴影投射体极度超标室内仍在画室外)");
        sb.AppendLine();
        sb.AppendLine("## 一、场景静态配置前后对比");
        sb.AppendLine();
        sb.AppendLine("| 检查项 | 优化前 | 优化后 | 变化说明 |");
        sb.AppendLine("| :--- | :--- | :--- | :--- |");
        sb.AppendLine($"| 启用 Renderer 总数 | `{totalRenderers:N0}` | `{totalRenderers:N0}` | 未删除任何场景视觉模型 |");
        sb.AppendLine($"| `OccluderStatic`（遮挡物） | `{beforeOccluder:N0}` | **`{afterOccluder:N0}`** | 安全新增 `+{addedOccluder}` 个大型实心山崖与墙体 |");
        sb.AppendLine($"| `OccludeeStatic`（被遮挡物） | `{beforeOccludee:N0}` | **`{afterOccludee:N0}`** | 安全新增 `+{addedOccludee}` 个静态物体 |");
        sb.AppendLine($"| 烘焙遮挡数据（Umbra Data Size） | `{FormatBytes(umbraBefore)}` | **`{FormatBytes(umbraAfter)}`** | 烘焙状态：`{(bakeOk ? "成功" : "失败")}` |");
        sb.AppendLine($"| 开启实时阴影投射（Shadow Casters） | `{beforeShadowCasters:N0}` | **`{afterShadowCasters:N0}`** | 共精简 `-{beforeShadowCasters - afterShadowCasters}` 个（LOD/碎砖蜡烛 `{offByLodOrSmall}`、深渊远景 `{offByAbyss}`、微型贴地 `{offByTiny}`） |");
        sb.AppendLine($"| `SkinnedMeshRenderer.updateWhenOffscreen` | `{beforeOffscreenSkinned}` | **`{afterOffscreenSkinned}`** | 关闭 `{disabledOffscreenSkinned}` 个离屏蒙皮（其中 `{expandedSkinnedBounds}` 个已同步扩展安全包围盒防误裁剪） |");
        sb.AppendLine();

        sb.AppendLine("## 二、关闭实时阴影投射的物件分类明细（Top 25）");
        sb.AppendLine();
        sb.AppendLine("| 排名 | 裁剪分类 :: 网格名 | 关闭阴影数量 |");
        sb.AppendLine("| :--- | :--- | :--- |");
        var topShadow = shadowOffBreakdown.OrderByDescending(kv => kv.Value).Take(25).ToList();
        for (int i = 0; i < topShadow.Count; i++)
        {
            sb.AppendLine($"| {i + 1} | `{topShadow[i].Key}` | `{topShadow[i].Value}` |");
        }
        sb.AppendLine();

        sb.AppendLine("## 三、关闭 `updateWhenOffscreen` 的蒙皮网格明细");
        sb.AppendLine();
        if (skinnedDetails.Count == 0)
        {
            sb.AppendLine("无需要关闭的离屏蒙皮网格。");
        }
        else
        {
            for (int i = 0; i < skinnedDetails.Count; i++)
                sb.AppendLine(skinnedDetails[i]);
        }
        sb.AppendLine();

        sb.AppendLine("## 四、验证与复测说明");
        sb.AppendLine();
        sb.AppendLine("- **场景外观检查（待用户确认）**：在 `Cemetery_Of_Ash` 中检查墓地、石像场地与北教堂室内，确认近景建筑、柱子、树木与角色阴影自然完整，且没有墙体/敌人因遮挡或包围盒异常闪烁消失；确认无误后按 `Ctrl + S` 保存场景。");
        sb.AppendLine("- **打包性能复测**：待第 4～6 步（贴图显存、合批材质、Shader 变体）全部完成后，统一重新打包录制 `After_01 / 02 / 03` 对比三角面、Shadow Casters、SetPass 与帧耗时降幅。");

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outputFolder = Path.Combine(projectRoot, OutputDirectory);
        Directory.CreateDirectory(outputFolder);
        string outputPath = Path.Combine(outputFolder, "03_遮挡剔除与阴影蒙皮优化.md");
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
