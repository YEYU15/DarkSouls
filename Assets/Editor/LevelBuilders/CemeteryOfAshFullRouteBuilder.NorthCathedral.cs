using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责将山巅区域的七跨北教堂重构为方案C（半坍塌露骨哥特尖拱石肋、左矮右高不对称前庭双钟塔、陡山花大玫瑰窗、成排飞扶壁尖塔与枯藤残断飞扶壁）的分部实现类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>TS_Medieval_Fantasy模块化家具与软装预制体根目录。</summary>
        private const string TSMF = "Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/";

        /// <summary>方案C外立面与屋顶重构生成的统一挂载子节点名称，重复执行构建时先清理同名旧子节点。</summary>
        private const string NorthCathedralSchemeCGroupName = "方案C_哥特飞扶壁与半坍塌露骨拱肋外立面";

        /// <summary>北教堂原始墙体与拱券网格的资产路径，供无损派生左侧中段高侧窗崩塌缺口副本使用。</summary>
        private const string OriginalNaveWallMasonryAssetPath = "Assets/Art/Environment/Cemetery_Nave/Nave/Wall and arch masonry.asset";

        /// <summary>
        /// 将现有北教堂七跨中殿重构为方案C造型：隐藏旧平直灰盒屋顶，调整前庭左右钟塔为左矮右高不对称天际线，
        /// 用现成GothicExterior与Dark Fantasy Environment构件加装七跨飞扶壁、外扶壁墩、哥特小尖塔、中段崩裂残墙与枯藤，
        /// 并构建前后保留段三维叠压厚石板瓦、暗木屋架椽条以及中段三跨敞口露骨哥特尖拱石肋。
        /// </summary>
        private static void RebuildNorthCathedralToSchemeC(Transform nave)
        {
            if (nave == null)
            {
                return;
            }

            // 1. 幂等清理上一次构建生成的方案C子节点，并恢复原始高侧窗与墙体网格引用
            for (int i = nave.childCount - 1; i >= 0; i--)
            {
                Transform ch = nave.GetChild(i);
                if (ch != null && ch.name == NorthCathedralSchemeCGroupName)
                {
                    Object.DestroyImmediate(ch.gameObject);
                }
            }

            Mesh originalWallMesh = AssetDatabase.LoadAssetAtPath<Mesh>(OriginalNaveWallMasonryAssetPath);
            Transform wallMasonryTr = nave.Find("Wall and arch masonry");
            if (wallMasonryTr != null && originalWallMesh != null)
            {
                MeshFilter wmf = wallMasonryTr.GetComponent<MeshFilter>();
                if (wmf != null)
                {
                    wmf.sharedMesh = originalWallMesh;
                }
                MeshCollider wmc = wallMasonryTr.GetComponent<MeshCollider>();
                if (wmc != null)
                {
                    wmc.sharedMesh = originalWallMesh;
                }
            }

            // 2. 隐藏旧平直长条盒状屋顶（Roof and vault），开启中段左侧两跨高侧窗崩塌缺口，并重塑左矮右高不对称前庭双钟塔
            for (int i = 0; i < nave.childCount; i++)
            {
                Transform ch = nave.GetChild(i);
                if (ch == null)
                {
                    continue;
                }

                if (ch.name == "Roof and vault")
                {
                    ch.gameObject.SetActive(false);
                    continue;
                }

                if (ch.name.Contains("高侧窗"))
                {
                    // 左侧（localPos.x < 0）中段Z=26.5..43.5范围内的4扇高侧窗在方案C中坍塌敞口，其余高侧窗全部保持启用
                    bool breachedLeftMiddleBay = (ch.localPosition.x < -5.0f)
                                              && (ch.localPosition.z >= 26.5f)
                                              && (ch.localPosition.z <= 43.5f);
                    ch.gameObject.SetActive(!breachedLeftMiddleBay);
                    continue;
                }

                if (ch.name == "前庭钟楼")
                {
                    ch.gameObject.SetActive(true);
                    if (ch.localPosition.x < 0f)
                    {
                        // 左前钟塔（正面视角左侧）：压低为沧桑风化矮尖塔（顶高约22.6m）
                        ch.localScale = new Vector3(0.88f, 0.76f, 0.92f);
                    }
                    else
                    {
                        // 右前钟塔（正面视角右侧）：拔高为高耸镂空主尖塔（顶高约37.5m，高出中殿屋脊7m）
                        ch.localScale = new Vector3(0.95f, 1.24f, 0.96f);
                    }
                }
            }

            // 为Wall and arch masonry派生无损破口副本网格，移去左侧中段高侧窗上方连续实心石梁（保留下部全部室内尖拱柱廊与原始资产不变）
            if (wallMasonryTr != null && originalWallMesh != null)
            {
                Mesh breachedWallMesh = CreateBreachedNaveWallMasonryClone(originalWallMesh);
                if (breachedWallMesh != null)
                {
                    MeshFilter wmf = wallMasonryTr.GetComponent<MeshFilter>();
                    if (wmf != null)
                    {
                        wmf.sharedMesh = breachedWallMesh;
                    }
                    MeshCollider wmc = wallMasonryTr.GetComponent<MeshCollider>();
                    if (wmc != null)
                    {
                        wmc.sharedMesh = null;
                        wmc.sharedMesh = breachedWallMesh;
                    }
                }
            }

            Transform schemeCGrp = CreateChildGroup(nave, NorthCathedralSchemeCGroupName);

            // 3. 拼装现成模块化哥特构件：七跨成排飞扶壁、外扶壁墩、哥特小尖塔、前双塔副针塔、前后山花顶饰、中段崩裂残墙与攀爬枯藤
            AssembleSchemeCModularGothicPrefabs(nave, schemeCGrp);

            // 4. 先将实例化的现成预制体统一转换为北教堂同海拔冷灰风化石材与暗枯藤材质
            EnsureMaterialsAndCollider(schemeCGrp.gameObject, true);
            ApplyElevationWeatheringToHierarchy(schemeCGrp.gameObject, "NorthCathedralSchemeC", SummitPlateauY + 1.81f);

            // 5. 在预制体风化转换之后构建三维错缝叠压冷炭灰厚石板瓦、露骨暗木屋架椽条、连续平面UV陡山花圆花窗、哥特式锤梁悬架与中段敞口尖拱石肋，保持屋面校准色不被二次染色
            BuildSchemeCRoofSlatesRaftersAndExposedVaultRibs(schemeCGrp);

            // 5b. 刷新教堂墙体与斜坡石瓦屋面的物理碰撞体后，沿实际石墙与屋面表面逐段射线贴合生成攀爬枯藤，消除预制体枝条悬空问题
            Physics.SyncTransforms();
            BuildCathedralWallHuggingVines(nave, schemeCGrp);

            // 6. 在中段敞口石拱肋正下方布置不阻挡首领战斗走位的细碎浅雨水反光洼与天顶阴云冷银漫射天光
            Vector3 midNaveWorldA = nave.TransformPoint(new Vector3(-2.6f, 0.012f, 31.5f));
            Vector3 midNaveWorldB = nave.TransformPoint(new Vector3(2.4f, 0.012f, 38.5f));
            CreateOrganicShallowWaterSheet(
                schemeCGrp,
                "北教堂中殿坍塌天窗下镜面浅雨水洼_前",
                "NorthCathedral_CollapsedRoofPuddleA",
                midNaveWorldA,
                nave.rotation,
                new Vector2(4.6f, 6.2f),
                midNaveWorldA.y,
                seed: 8821,
                fillBias: 0.08f);
            CreateOrganicShallowWaterSheet(
                schemeCGrp,
                "北教堂中殿坍塌天窗下镜面浅雨水洼_后",
                "NorthCathedral_CollapsedRoofPuddleB",
                midNaveWorldB,
                nave.rotation,
                new Vector2(4.2f, 5.6f),
                midNaveWorldB.y,
                seed: 8847,
                fillBias: 0.08f);

            CreateWarmPointLight(
                schemeCGrp,
                "北教堂坍塌天窗冷银天光漫射_前中段",
                nave.TransformPoint(new Vector3(-1.5f, 19.5f, 27.5f)),
                36.0f,
                1.65f,
                new Color(0.76f, 0.83f, 0.92f));
            CreateWarmPointLight(
                schemeCGrp,
                "北教堂坍塌天窗冷银天光漫射_后中段",
                nave.TransformPoint(new Vector3(-1.0f, 19.5f, 41.5f)),
                36.0f,
                1.65f,
                new Color(0.76f, 0.83f, 0.92f));

            // 7. 按用户选定的图5方案A2实装北教堂七跨中殿静态地面与高空陈设（中轴破损暗红长毯、双列礼拜木长椅、立式铁烛台、锻铁吊灯残旗与三圣像高祭坛；暂不附加长椅受击打碎脚本）
            BuildSchemeCOptionA2NaveInteriorAndHighAltar(nave, schemeCGrp);
        }

        /// <summary>
        /// 基于北教堂原始墙体网格生成无损派生网格资产：仅剔除左侧中段高侧窗坍塌区域（x&lt;-10.2m, y&gt;14.25m, z∈[25.8, 43.8]）的三角面，保持下部柱廊与其余墙体完整。
        /// </summary>
        private static Mesh CreateBreachedNaveWallMasonryClone(Mesh srcMesh)
        {
            if (srcMesh == null)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_NorthCathedral_BreachedWallMasonry";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh dst = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (dst == null)
            {
                dst = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(dst, meshPath);
            }
            dst.Clear();
            dst.indexFormat = srcMesh.indexFormat;

            Vector3[] verts = srcMesh.vertices;
            dst.vertices = verts;
            dst.normals = srcMesh.normals;
            dst.tangents = srcMesh.tangents;
            dst.uv = srcMesh.uv;
            dst.uv2 = srcMesh.uv2;
            dst.colors = srcMesh.colors;

            int subCount = srcMesh.subMeshCount;
            dst.subMeshCount = subCount;
            for (int sub = 0; sub < subCount; sub++)
            {
                int[] tris = srcMesh.GetTriangles(sub);
                var kept = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    Vector3 c = (verts[i0] + verts[i1] + verts[i2]) * (1f / 3f);
                    bool inLeftUpperBreach = (c.x < -10.20f)
                                          && (c.y > 14.25f)
                                          && (c.z > 25.80f)
                                          && (c.z < 43.80f);
                    if (!inLeftUpperBreach)
                    {
                        kept.Add(i0);
                        kept.Add(i1);
                        kept.Add(i2);
                    }
                }
                dst.SetTriangles(kept, sub);
            }

            dst.RecalculateBounds();
            EditorUtility.SetDirty(dst);
            return dst;
        }

        /// <summary>在北教堂局部坐标系下实例化指定路径的现成预制体，并返回实例对象。</summary>
        private static GameObject InstantiateCathedralLocalPrefab(
            string assetPath,
            Transform parent,
            string instanceName,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null)
            {
                inst = Object.Instantiate(prefab, parent);
            }
            inst.name = instanceName;
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = localScale;
            return inst;
        }

        /// <summary>计算子节点下所有网格顶点转换到北教堂根节点（nave）局部坐标系后的精确包围盒，用于零误差贴合墙面与柱位。</summary>
        private static bool TryComputeBoundsInNaveLocal(Transform nave, GameObject target, out Bounds localBounds)
        {
            localBounds = default;
            if (nave == null || target == null)
            {
                return false;
            }

            bool any = false;
            foreach (MeshFilter mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf != null ? mf.sharedMesh : null;
                if (m == null)
                {
                    continue;
                }
                Bounds mb = m.bounds;
                Vector3 min = mb.min;
                Vector3 max = mb.max;
                Transform tr = mf.transform;
                for (int ix = 0; ix < 2; ix++)
                {
                    float vx = ix == 0 ? min.x : max.x;
                    for (int iy = 0; iy < 2; iy++)
                    {
                        float vy = iy == 0 ? min.y : max.y;
                        for (int iz = 0; iz < 2; iz++)
                        {
                            float vz = iz == 0 ? min.z : max.z;
                            Vector3 wp = tr.TransformPoint(new Vector3(vx, vy, vz));
                            Vector3 lp = nave.InverseTransformPoint(wp);
                            if (!any)
                            {
                                localBounds = new Bounds(lp, Vector3.zero);
                                any = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(lp);
                            }
                        }
                    }
                }
            }
            return any;
        }

        /// <summary>
        /// 使用现成预制体拼装北教堂方案C的全部哥特外立面结构：左右8轴凌空跨越侧廊屋顶的飞扶壁与外扶壁尖塔墩、中段左侧枯藤残断飞扶壁、破口残墙、前后山花顶饰与侧边坠落残石。
        /// </summary>
        private static void AssembleSchemeCModularGothicPrefabs(Transform nave, Transform schemeCGrp)
        {
            // 1. 左前矮钟塔与左侧破口高侧窗的攀爬枯藤统一在屋面碰撞体就绪后由BuildCathedralWallHuggingVines逐点射线贴墙生成，此处不再放置自带外凸悬空枝条的SM_Climber_01a预制体

            // 2. 正门陡山花（Z=0.82）与后殿临渊陡山花（Z=69.16）顶端十字尖花饰及两侧山肩哥特小尖塔
            float[] gableZs = { 0.82f, 69.16f };
            for (int g = 0; g < gableZs.Length; g++)
            {
                float gz = gableZs[g];
                string tag = g == 0 ? "正门山花" : "后殿山花";
                InstantiateCathedralLocalPrefab(
                    DFE + "Modular Pieces/SM_finial_01.prefab",
                    schemeCGrp,
                    $"{tag}_山尖十字石雕顶饰",
                    new Vector3(0f, 33.85f, gz),
                    Quaternion.identity,
                    new Vector3(1.65f, 1.75f, 1.65f));

                foreach (int side in new[] { -1, 1 })
                {
                    InstantiateCathedralLocalPrefab(
                        GE + "SM_PinnacleSingle_01a.prefab",
                        schemeCGrp,
                        $"{tag}_高檐角尖塔_{(side < 0 ? "左" : "右")}",
                        new Vector3(side * 12.25f, 22.05f, gz),
                        Quaternion.identity,
                        new Vector3(0.58f, 0.62f, 0.58f));
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                InstantiateCathedralLocalPrefab(
                    GE + "SM_PinnacleSingle_01a.prefab",
                    schemeCGrp,
                    $"后殿临渊侧廊角尖塔_{(side < 0 ? "左" : "右")}",
                    new Vector3(side * 17.65f, 10.15f, 68.85f),
                    Quaternion.identity,
                    new Vector3(0.68f, 0.72f, 0.68f));
            }

            // 3. 左右两侧8轴哥特飞扶壁：外展至±24.05m侧廊外阶梯扶壁墩之上，自Y=9.95m凌空跨越侧廊石板瓦坡顶直抵±11.84m高侧窗外壁（不穿入室内侧廊，且从正面同心圆广场仰视时在双钟塔两侧清晰展开成排飞拱与尖塔轮廓）
            float[] pierZs = { 4.35f, 11.07f, 20.64f, 30.21f, 39.79f, 49.36f, 58.93f, 66.85f };
            for (int idx = 0; idx < pierZs.Length; idx++)
            {
                float fz = pierZs[idx];
                foreach (int side in new[] { -1, 1 })
                {
                    bool isLeftVineFracturedFlyer = (side < 0 && idx == 3);
                    bool isLeftCollapsedMissingFlyer = (side < 0 && idx == 4);
                    float outerPierX = side * 24.05f;

                    if (!isLeftCollapsedMissingFlyer)
                    {
                        Quaternion flyRot = side < 0
                            ? (isLeftVineFracturedFlyer ? Quaternion.Euler(2.4f, 0f, -4.2f) : Quaternion.identity)
                            : Quaternion.Euler(0f, 180f, 0f);
                        GameObject flyer = InstantiateCathedralLocalPrefab(
                            GE + "SM_FlyingButtress_01.prefab",
                            schemeCGrp,
                            $"飞扶壁_{(side < 0 ? "左" : "右")}_{idx + 1}",
                            new Vector3(side * 18.0f, 10.0f, fz),
                            flyRot,
                            new Vector3(1.48f, 0.80f, 0.92f));

                        if (flyer != null && TryComputeBoundsInNaveLocal(nave, flyer, out Bounds fb))
                        {
                            // 内端严密抵住±11.84m高侧窗外壁，下端起脚于Y=9.95m侧廊外檐口以上，凌空跨越侧廊屋顶而不穿入室内侧廊
                            float targetInnerX = side * 11.84f;
                            float curInnerX = side < 0 ? fb.max.x : fb.min.x;
                            float shiftX = targetInnerX - curInnerX;
                            float shiftY = (isLeftVineFracturedFlyer ? 9.55f : 9.95f) - fb.min.y;
                            float shiftZ = fz - fb.center.z;
                            flyer.transform.localPosition += new Vector3(shiftX, shiftY, shiftZ);

                            if (TryComputeBoundsInNaveLocal(nave, flyer, out Bounds fbAligned))
                            {
                                outerPierX = side < 0 ? (fbAligned.min.x + 0.82f) : (fbAligned.max.x - 0.82f);
                            }
                        }

                        // 自地面至Y=13.5m托住飞扶壁外脚的厚重外侧阶梯扶壁墩与顶部哥特小尖塔
                        GameObject pier = InstantiateCathedralLocalPrefab(
                            GE + "SM_ButtressPier_02a.prefab",
                            schemeCGrp,
                            $"外扶壁墩_{(side < 0 ? "左" : "右")}_{idx + 1}",
                            new Vector3(outerPierX, 0f, fz),
                            Quaternion.Euler(0f, side < 0 ? -90f : 90f, 0f),
                            new Vector3(0.62f, 2.94f, 0.76f));
                        float pierTopY = 13.3f;
                        if (pier != null && TryComputeBoundsInNaveLocal(nave, pier, out Bounds pb))
                        {
                            pier.transform.localPosition += new Vector3(outerPierX - pb.center.x, -0.10f - pb.min.y, fz - pb.center.z);
                            if (TryComputeBoundsInNaveLocal(nave, pier, out Bounds pbAligned))
                            {
                                pierTopY = pbAligned.max.y - 0.16f;
                            }
                        }

                        InstantiateCathedralLocalPrefab(
                            GE + "SM_PinnacleSingle_01a.prefab",
                            schemeCGrp,
                            $"外扶壁尖塔_{(side < 0 ? "左" : "右")}_{idx + 1}",
                            new Vector3(outerPierX, pierTopY, fz),
                            Quaternion.identity,
                            new Vector3(0.84f, 0.90f, 0.84f));

                        if (!(side < 0 && (idx == 3 || idx == 4)))
                        {
                            InstantiateCathedralLocalPrefab(
                                GE + "SM_PinnacleSingle_01a.prefab",
                                schemeCGrp,
                                $"高侧窗檐口尖塔_{(side < 0 ? "左" : "右")}_{idx + 1}",
                                new Vector3(side * 12.05f, 22.05f, fz),
                                Quaternion.identity,
                                new Vector3(0.46f, 0.48f, 0.46f));
                        }
                    }
                    else
                    {
                        // 左侧第5轴（Z=39.79）：上部飞拱完全坍塌缺失，仅保留外侧半截断扶壁墩、崩裂残石冠与坠落碎石块
                        float brokenPierX = -23.75f;
                        GameObject brokenPier = InstantiateCathedralLocalPrefab(
                            GE + "SM_ButtressPier_02a.prefab",
                            schemeCGrp,
                            "左侧坍塌断扶壁墩_5",
                            new Vector3(brokenPierX, 0f, fz),
                            Quaternion.Euler(0f, -90f, 0f),
                            new Vector3(0.62f, 1.94f, 0.76f));
                        float stumpTopY = 8.8f;
                        if (brokenPier != null && TryComputeBoundsInNaveLocal(nave, brokenPier, out Bounds bpb))
                        {
                            brokenPier.transform.localPosition += new Vector3(brokenPierX - bpb.center.x, -0.10f - bpb.min.y, fz - bpb.center.z);
                            if (TryComputeBoundsInNaveLocal(nave, brokenPier, out Bounds bpbAligned))
                            {
                                stumpTopY = bpbAligned.max.y - 0.25f;
                            }
                        }
                        InstantiateCathedralLocalPrefab(
                            GE + "SM_Wall_8x8_Broken_01d.prefab",
                            schemeCGrp,
                            "左侧坍塌断扶壁残冠_5",
                            new Vector3(brokenPierX, stumpTopY, fz),
                            Quaternion.identity,
                            new Vector3(0.58f, 0.48f, 0.24f));
                        InstantiateCathedralLocalPrefab(
                            GE + "SM_Chunk_02a.prefab",
                            schemeCGrp,
                            "左侧廊顶坠落飞拱残石_A",
                            new Vector3(-14.6f, 12.15f, fz - 1.2f),
                            Quaternion.Euler(14f, 38f, -18f),
                            Vector3.one * 0.92f);
                    }
                }
            }

            // 4. 左侧中段两跨高侧窗破口（X=-11.85, Z=26..43.8）参差崩裂残墙构件与标志性攀爬垂挂暗黑枯藤（1:1对齐四视角概念图）
            InstantiateCathedralLocalPrefab(
                GE + "SM_Wall_8x8_Broken_01d.prefab",
                schemeCGrp,
                "左侧高侧窗破口下部参差残墙_前跨",
                new Vector3(-11.85f, 14.35f, 30.8f),
                Quaternion.identity,
                new Vector3(0.52f, 0.62f, 0.88f));
            InstantiateCathedralLocalPrefab(
                GE + "SM_Wall_8x8_Broken_01d.prefab",
                schemeCGrp,
                "左侧高侧窗破口下部参差残墙_后跨",
                new Vector3(-11.85f, 14.35f, 39.2f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector3(0.52f, 0.56f, 0.86f));
            InstantiateCathedralLocalPrefab(
                GE + "SM_Wall_8x8_Broken_01g.prefab",
                schemeCGrp,
                "左侧高侧窗破口北侧阶梯断肩",
                new Vector3(-11.85f, 14.45f, 43.2f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector3(0.52f, 0.68f, 0.74f));
            InstantiateCathedralLocalPrefab(
                GE + "SM_Wall_8x8_Broken_01g.prefab",
                schemeCGrp,
                "左侧高侧窗破口南侧阶梯断肩",
                new Vector3(-11.85f, 14.45f, 26.4f),
                Quaternion.identity,
                new Vector3(0.52f, 0.72f, 0.74f));

            // 左侧高侧窗破口、第4轴残断飞扶壁与下层侧廊石瓦坡顶的攀爬暗枯藤统一由BuildCathedralWallHuggingVines按真实石面法线逐点贴合生成，彻底消除悬空枝条

            // 5. 中殿内部两侧柱脚边缘散落少量坍塌屋顶石板与断肋残块（严格退居|X|>=9.6m柱列边，保持中央19m宽首领战斗场地100%平坦畅通！）
            InstantiateCathedralLocalPrefab(
                GE + "SM_Debris_01a.prefab",
                schemeCGrp,
                "中殿左侧坍塌坠地残石堆_前",
                new Vector3(-10.15f, 0.02f, 29.80f),
                Quaternion.Euler(0f, 34f, 0f),
                new Vector3(1.05f, 0.95f, 1.05f));
            InstantiateCathedralLocalPrefab(
                GE + "SM_Chunk_03a.prefab",
                schemeCGrp,
                "中殿左侧坍塌坠地断石块",
                new Vector3(-9.75f, 0.04f, 31.20f),
                Quaternion.Euler(8f, -42f, 6f),
                Vector3.one * 0.86f);
            InstantiateCathedralLocalPrefab(
                GE + "SM_Debris_02a.prefab",
                schemeCGrp,
                "中殿左侧坍塌坠地残石堆_后",
                new Vector3(-10.25f, 0.02f, 38.60f),
                Quaternion.Euler(0f, 128f, 0f),
                new Vector3(0.96f, 0.88f, 0.96f));
            InstantiateCathedralLocalPrefab(
                GE + "SM_Debris_01a.prefab",
                schemeCGrp,
                "中殿右侧零星坠落石瓦残片",
                new Vector3(10.35f, 0.02f, 34.40f),
                Quaternion.Euler(0f, -64f, 0f),
                new Vector3(0.85f, 0.78f, 0.85f));
        }

        /// <summary>创建或更新北教堂方案C三维石板瓦屋面专用的PBR冷炭灰风化石板瓦材质（使用冷灰岩石底色贴图叠加T_Roof_01立体瓦片法线，杜绝红棕陶瓦偏色）。</summary>
        private static Material GetOrCreateCathedralRoofSlateMaterial(bool mossyVariant)
        {
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + (mossyVariant ? "/CoA_CathedralRoofSlateMossy.mat" : "/CoA_CathedralRoofSlateDark.mat");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_rock_detail__02_BC.TGA");
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_Roof_01_N.TGA");
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
            }
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.32f);
            }
            mat.SetColor("_BaseColor", mossyVariant ? new Color(0.20f, 0.225f, 0.245f, 1f) : new Color(0.24f, 0.265f, 0.295f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", mossyVariant ? 0.16f : 0.23f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>创建或更新北教堂方案C露骨木屋架与破损檩条专用的深炭褐古橡木材质（引用PBR Graveyard现成T_roof_wood贴图）。</summary>
        private static Material GetOrCreateCathedralDarkOakRafterMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_CathedralDarkOakRafter.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_roof_wood_BC_H.TGA");
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_roof_wood_N.TGA");
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
            }
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.15f);
            }
            mat.SetColor("_BaseColor", new Color(0.27f, 0.24f, 0.21f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 构建北教堂方案C多子网格一体屋面与穹顶拱肋（Submesh 0 冷灰哥特条石拱肋/山花斜檐/圆花窗/扶壁台基，Submesh 1 深灰叠压三维石板瓦，Submesh 2 苔斑风化石板瓦，Submesh 3 露骨暗木屋架与参差断檩条）。
        /// </summary>
        private static GameObject BuildSchemeCRoofSlatesRaftersAndExposedVaultRibs(Transform parent)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_NorthCathedral_SchemeCRoofAndVaults";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.subMeshCount = 4;

            var verts = new List<Vector3>(24000);
            var norms = new List<Vector3>(24000);
            var uvs = new List<Vector2>(24000);
            var trisStone = new List<int>(36000);
            var trisSlate = new List<int>(36000);
            var trisMossSlate = new List<int>(18000);
            var trisWood = new List<int>(24000);

            const float eavesX = 12.25f;
            const float eavesY = 22.15f;
            const float ridgeY = 33.65f;

            // =========================================================================
            // 1. 外扶壁墩紧贴悬崖台地的紧凑冷灰条石台座（配合拓宽至±26.2m的山巅孤峰台地，使16座外扶壁墩扎实落脚于悬崖石台且不伸出方形悬挑块）
            // =========================================================================
            float[] pierZs = { 4.35f, 11.07f, 20.64f, 30.21f, 39.79f, 49.36f, 58.93f, 66.85f };
            for (int i = 0; i < pierZs.Length; i++)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    float plinthX = (side < 0 && i == 4) ? -23.75f : (side * 24.05f);
                    AppendOrientedStoneBox(
                        verts, norms, uvs, trisStone,
                        new Vector3(plinthX, -0.82f, pierZs[i]),
                        Quaternion.identity,
                        new Vector3(2.38f, 1.75f, 2.28f),
                        0.32f);
                }
            }

            // =========================================================================
            // 2. 正门（Z=0.82）与后殿（Z=69.16）连续平面UV陡直哥特灰石山花墙（消除分列明暗横纹，完整框出大玫瑰窗）+ 斜压顶石檐 + 上方圆花窗 + 正门拱肩灰石饰面 + 后殿玫瑰窗下方外墙
            // =========================================================================
            const float gableUvScale = 0.25f;
            void AppendPlanarGableSlice(float x0, float x1, float yBot0, float yBot1, float yTop0, float yTop1, float zFace, float outSignZ)
            {
                if (yTop0 <= yBot0 + 0.04f && yTop1 <= yBot1 + 0.04f)
                {
                    return;
                }
                yTop0 = Mathf.Max(yBot0 + 0.02f, yTop0);
                yTop1 = Mathf.Max(yBot1 + 0.02f, yTop1);
                Vector3 p0 = new Vector3(x0, yBot0, zFace);
                Vector3 p1 = new Vector3(x1, yBot1, zFace);
                Vector3 p2 = new Vector3(x1, yTop1, zFace);
                Vector3 p3 = new Vector3(x0, yTop0, zFace);
                AppendQuadOutward(
                    verts, norms, uvs, trisStone,
                    p0, p1, p2, p3,
                    new Vector2(x0 * gableUvScale, yBot0 * gableUvScale),
                    new Vector2(x1 * gableUvScale, yBot1 * gableUvScale),
                    new Vector2(x1 * gableUvScale, yTop1 * gableUvScale),
                    new Vector2(x0 * gableUvScale, yTop0 * gableUvScale),
                    new Vector3(0f, 0f, outSignZ));
            }

            (float extZ, float intZ, float extNormalZ)[] gablePlanes =
            {
                (0.46f, 1.48f, -1f),
                (69.54f, 68.52f, 1f)
            };
            foreach (var gp in gablePlanes)
            {
                (float zVal, float nSign)[] faces = { (gp.extZ, gp.extNormalZ), (gp.intZ, -gp.extNormalZ) };
                foreach (var fc in faces)
                {
                    const int gCols = 48;
                    for (int gc = 0; gc < gCols; gc++)
                    {
                        float x0 = Mathf.Lerp(-eavesX, eavesX, gc / (float)gCols);
                        float x1 = Mathf.Lerp(-eavesX, eavesX, (gc + 1) / (float)gCols);
                        float xm = (x0 + x1) * 0.5f;
                        float ax = Mathf.Abs(xm);
                        float top0 = Mathf.Lerp(ridgeY, eavesY, Mathf.Abs(x0) / eavesX);
                        float top1 = Mathf.Lerp(ridgeY, eavesY, Mathf.Abs(x1) / eavesX);
                        const float botY = 14.12f;
                        const float roseCenterY = 18.825f;
                        const float roseClearR = 3.68f;
                        const float ocCenterY = 28.15f;
                        const float ocClearR = 1.05f;

                        float curLow0 = botY;
                        float curLow1 = botY;
                        if (ax < roseClearR)
                        {
                            float dyR0 = Mathf.Sqrt(Mathf.Max(0f, roseClearR * roseClearR - Mathf.Min(roseClearR, Mathf.Abs(x0)) * Mathf.Min(roseClearR, Mathf.Abs(x0))));
                            float dyR1 = Mathf.Sqrt(Mathf.Max(0f, roseClearR * roseClearR - Mathf.Min(roseClearR, Mathf.Abs(x1)) * Mathf.Min(roseClearR, Mathf.Abs(x1))));
                            AppendPlanarGableSlice(x0, x1, botY, botY, roseCenterY - dyR0, roseCenterY - dyR1, fc.zVal, fc.nSign);
                            curLow0 = roseCenterY + dyR0;
                            curLow1 = roseCenterY + dyR1;
                        }

                        if (ax < ocClearR)
                        {
                            float dyO = Mathf.Sqrt(Mathf.Max(0f, ocClearR * ocClearR - ax * ax));
                            AppendPlanarGableSlice(x0, x1, curLow0, curLow1, ocCenterY - dyO, ocCenterY - dyO, fc.zVal, fc.nSign);
                            AppendPlanarGableSlice(x0, x1, ocCenterY + dyO, ocCenterY + dyO, top0, top1, fc.zVal, fc.nSign);
                        }
                        else
                        {
                            AppendPlanarGableSlice(x0, x1, curLow0, curLow1, top0, top1, fc.zVal, fc.nSign);
                        }
                    }
                }

                float gz = gp.extZ;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 pPeak = new Vector2(0f, ridgeY + 0.24f);
                    Vector2 pEave = new Vector2(side * (eavesX + 0.42f), eavesY - 0.18f);
                    Vector2 mid = (pPeak + pEave) * 0.5f;
                    float len = Vector2.Distance(pPeak, pEave) + 0.22f;
                    float rollDeg = Mathf.Atan2(pEave.y - pPeak.y, pEave.x - pPeak.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(mid.x, mid.y, (gp.extZ + gp.intZ) * 0.5f), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(len, 0.42f, 1.62f), 0.30f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(mid.x, mid.y + 0.24f, (gp.extZ + gp.intZ) * 0.5f), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(len + 0.10f, 0.22f, 1.82f), 0.30f);
                }

                // 大玫瑰窗外圈28段立体哥特石雕拱圈（掩盖原方形红褐砖框边角，使圆玫瑰窗与冷灰石山墙浑然一体）
                const float roseCy = 18.825f;
                const float roseRingR = 3.76f;
                const int roseSegs = 28;
                for (int r = 0; r < roseSegs; r++)
                {
                    float a0 = (r / (float)roseSegs) * Mathf.PI * 2f;
                    float a1 = ((r + 1) / (float)roseSegs) * Mathf.PI * 2f;
                    Vector2 c0 = new Vector2(Mathf.Cos(a0) * roseRingR, roseCy + Mathf.Sin(a0) * roseRingR);
                    Vector2 c1 = new Vector2(Mathf.Cos(a1) * roseRingR, roseCy + Mathf.Sin(a1) * roseRingR);
                    Vector2 cm = (c0 + c1) * 0.5f;
                    float segL = Vector2.Distance(c0, c1) + 0.06f;
                    float ang = Mathf.Atan2(c1.y - c0.y, c1.x - c0.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cm.x, cm.y, gz), Quaternion.Euler(0f, 0f, ang), new Vector3(segL, 0.36f, 0.48f), 0.32f);
                }

                // 山花顶端十字底座与大玫瑰窗上方直径2.40m的雕刻石框圆花窗（Oculus）
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, ridgeY + 0.36f, gz), Quaternion.identity, new Vector3(0.92f, 0.72f, 1.56f), 0.32f);
                const float ocCy = 28.15f;
                const float ocRad = 1.22f;
                const int ocSegs = 16;
                for (int r = 0; r < ocSegs; r++)
                {
                    float a0 = (r / (float)ocSegs) * Mathf.PI * 2f;
                    float a1 = ((r + 1) / (float)ocSegs) * Mathf.PI * 2f;
                    Vector2 c0 = new Vector2(Mathf.Cos(a0) * ocRad, ocCy + Mathf.Sin(a0) * ocRad);
                    Vector2 c1 = new Vector2(Mathf.Cos(a1) * ocRad, ocCy + Mathf.Sin(a1) * ocRad);
                    Vector2 cm = (c0 + c1) * 0.5f;
                    float segL = Vector2.Distance(c0, c1) + 0.05f;
                    float ang = Mathf.Atan2(c1.y - c0.y, c1.x - c0.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cm.x, cm.y, (gp.extZ + gp.intZ) * 0.5f), Quaternion.Euler(0f, 0f, ang), new Vector3(segL, 0.28f, 1.48f), 0.32f);
                }
                for (int sp = 0; sp < 4; sp++)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, ocCy, (gp.extZ + gp.intZ) * 0.5f), Quaternion.Euler(0f, 0f, sp * 45f), new Vector3(ocRad * 1.90f, 0.14f, 1.18f), 0.32f);
                }
            }

            // 正门尖拱门洞上方两侧浅白灰泥三角拱肩（Z=0.52, |X|∈[0.35..3.42], Y∈[11.05..14.13]）包覆同色冷灰哥特三角门楣山花与拱肩石板，不遮挡尖拱门洞
            foreach (int side in new[] { -1, 1 })
            {
                const int spSlices = 8;
                for (int sc = 0; sc < spSlices; sc++)
                {
                    float sx0 = Mathf.Lerp(0.35f, 3.42f, sc / (float)spSlices);
                    float sx1 = Mathf.Lerp(0.35f, 3.42f, (sc + 1) / (float)spSlices);
                    float archTop0 = Mathf.Lerp(13.62f, 10.10f, (sx0 - 0.35f) / 3.07f);
                    float archTop1 = Mathf.Lerp(13.62f, 10.10f, (sx1 - 0.35f) / 3.07f);
                    float yLow0 = Mathf.Max(11.15f, archTop0);
                    float yLow1 = Mathf.Max(11.15f, archTop1);
                    if (side < 0)
                    {
                        AppendPlanarGableSlice(-sx1, -sx0, yLow1, yLow0, 14.14f, 14.14f, 0.54f, -1f);
                    }
                    else
                    {
                        AppendPlanarGableSlice(sx0, sx1, yLow0, yLow1, 14.14f, 14.14f, 0.54f, -1f);
                    }
                }
                Vector2 g0 = new Vector2(0f, 13.88f);
                Vector2 g1 = new Vector2(side * 3.50f, 10.95f);
                Vector2 gm = (g0 + g1) * 0.5f;
                float gLen = Vector2.Distance(g0, g1) + 0.10f;
                float gAng = Mathf.Atan2(g1.y - g0.y, g1.x - g0.x) * Mathf.Rad2Deg;
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(gm.x, gm.y, 0.48f), Quaternion.Euler(0f, 0f, gAng), new Vector3(gLen, 0.24f, 0.36f), 0.32f);
            }
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, 14.12f, 0.50f), Quaternion.identity, new Vector3(24.6f, 0.34f, 0.56f), 0.28f);

            // 后殿临渊外立面玫瑰窗下方（Z=69.54, X∈[-4.92, +4.92], Y∈[-0.35, 14.14]）增补冷灰条石封护背墙、竖向盲尖拱肋与两侧壁柱斜坡压顶石（彻底封合视角3底部暗洞）
            AppendPlanarGableSlice(-4.92f, 4.92f, -0.35f, -0.35f, 14.14f, 14.14f, 69.54f, 1f);
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, 14.12f, 69.56f), Quaternion.identity, new Vector3(24.6f, 0.36f, 0.58f), 0.28f);
            foreach (float ribX in new[] { -3.25f, -1.08f, 1.08f, 3.25f })
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(ribX, 6.90f, 69.68f), Quaternion.identity, new Vector3(0.42f, 14.35f, 0.38f), 0.30f);
            }
            foreach (int side in new[] { -1, 1 })
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 6.85f, 14.30f, 69.62f), Quaternion.Euler(16f, 0f, 0f), new Vector3(4.35f, 0.44f, 1.65f), 0.30f);
            }

            // =========================================================================
            // 3. 横跨23.7m中殿高侧窗上空的哥特尖拱横向石拱肋（Z=11.07, 20.64, 30.21, 39.79, 49.36, 58.93）
            //    拱顶Y=28.25m严格低于Y=33.65m陡坡石瓦屋面，并在左侧中段坍塌破口处补齐自柱顶贯通至拱脚的竖向承重束柱，杜绝拱脚悬空
            // =========================================================================
            const float ribHalfSpan = 11.72f;
            const float ribSpringY = 17.65f;
            const float ribRiseY = 10.60f;
            const int ribHalfSegs = 16;

            Vector2 EvalPointedNaveRibXY(int side, float t01)
            {
                // 双圆心哥特尖拱曲线：底部沿柱壁垂直起拱，顶部在X=0处交汇成锐利哥特尖券
                float u = 1f - t01;
                float maxP = Mathf.Sqrt(1.30f * 1.30f - 0.30f * 0.30f);
                float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.30f * 1.30f - (u + 0.30f) * (u + 0.30f))) / maxP);
                return new Vector2(side * u * ribHalfSpan, ribSpringY + ribRiseY * ny);
            }

            float[] mainRibZs = { 11.07f, 20.64f, 30.21f, 39.79f, 49.36f, 58.93f };
            for (int r = 0; r < mainRibZs.Length; r++)
            {
                float rz = mainRibZs[r];
                foreach (int side in new[] { -1, 1 })
                {
                    // 拱脚牛腿柱头托座与沿柱列向下贯通至Y=13.35m柱廊顶部的竖向附壁承重束柱（使左侧破口处两道主石拱肋扎实坐落于下部主石柱之上）
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 11.65f, ribSpringY - 0.25f, rz), Quaternion.identity, new Vector3(0.88f, 0.72f, 1.06f), 0.34f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 11.72f, 15.38f, rz), Quaternion.identity, new Vector3(0.76f, 4.10f, 0.88f), 0.32f);

                    for (int s = 0; s < ribHalfSegs; s++)
                    {
                        float t0 = s / (float)ribHalfSegs;
                        float t1 = (s + 1) / (float)ribHalfSegs;
                        Vector2 p0 = EvalPointedNaveRibXY(side, t0);
                        Vector2 p1 = EvalPointedNaveRibXY(side, t1);
                        Vector2 pm = (p0 + p1) * 0.5f;
                        float segLen = Vector2.Distance(p0, p1) + 0.05f;
                        float rollDeg = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                        // 双层退阶哥特石拱肋断面（下层雕琢窄腹肋 + 上层宽翼石券背）
                        AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(pm.x, pm.y, rz), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(segLen, 0.54f, 0.64f), 0.34f);
                        AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(pm.x, pm.y + 0.32f, rz), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(segLen + 0.04f, 0.28f, 0.86f), 0.34f);
                    }

                    // 柱顶低位短小残断对角拱脚（严控在主横肋拱背以下0.55m，使仰视主横肋呈现纯净凌厉的哥特尖拱轮廓）
                    if (r >= 1 && r <= 4)
                    {
                        foreach (int zDir in new[] { -1, 1 })
                        {
                            for (int ds = 0; ds < 2; ds++)
                            {
                                float dt0 = ds * 0.055f;
                                float dt1 = (ds + 1) * 0.055f;
                                Vector2 dp0 = EvalPointedNaveRibXY(side, dt0);
                                Vector2 dp1 = EvalPointedNaveRibXY(side, dt1);
                                Vector3 w0 = new Vector3(dp0.x, dp0.y - 0.55f, rz + zDir * dt0 * 8.5f);
                                Vector3 w1 = new Vector3(dp1.x, dp1.y - 0.55f, rz + zDir * dt1 * 8.5f);
                                Vector3 wm = (w0 + w1) * 0.5f;
                                float dLen = Vector3.Distance(w0, w1) + 0.03f;
                                Quaternion dRot = Quaternion.LookRotation((w1 - w0).normalized, Vector3.up);
                                AppendOrientedStoneBox(verts, norms, uvs, trisStone, wm, dRot, new Vector3(0.38f, 0.40f, dLen), 0.34f);
                            }
                        }
                    }
                }

                // 尖拱顶点雕花拱心石（Keystone Boss）
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, ribSpringY + ribRiseY + 0.14f, rz), Quaternion.identity, new Vector3(0.92f, 0.96f, 0.98f), 0.34f);

                // =========================================================================
                // 3b. 哥特式石牛腿双层尖拱锤梁悬架（Gothic Hammerbeam Suspension Truss）
                //     以附壁石牛腿、弧形哥特拱撑、水平悬挑主锤梁、八角垂莲柱头、竖向承重锤柱及玫瑰窗上缘以上的高位尖拱锁口梁构成正统哥特木石复合屋架，承托下方锻铁环形吊灯
                // =========================================================================
                bool isBreachedOpenBay = (r == 2 || r == 3);
                const float hammerBeamY = 19.85f;

                foreach (int side in new[] { -1, 1 })
                {
                    // 附壁三阶退台石雕牛腿支座（深嵌入X=±11.72m承重束柱，逐级向中殿挑出承托木拱脚）
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 11.46f, 16.18f, rz), Quaternion.identity, new Vector3(0.76f, 0.48f, 0.72f), 0.34f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 11.30f, 16.66f, rz), Quaternion.identity, new Vector3(1.06f, 0.50f, 0.78f), 0.34f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(side * 11.12f, 17.16f, rz), Quaternion.identity, new Vector3(1.42f, 0.44f, 0.86f), 0.34f);

                    // 判断本侧锤梁在天窗坍塌区的保留长度与下沉倾角（r==2左侧保留斜倾残梁以悬挂破口斜挂残灯，其余破口侧保留参差折断锤梁残根）
                    bool isLeftTiltedChandelierBeam = (r == 2 && side < 0);
                    float innerReachAbsX = !isBreachedOpenBay
                        ? 4.25f
                        : (isLeftTiltedChandelierBeam ? 4.35f : 7.35f);
                    float tipDropY = isLeftTiltedChandelierBeam
                        ? 0.84f
                        : (isBreachedOpenBay ? 0.28f : 0f);

                    Vector2 beamOuter = new Vector2(side * 11.68f, hammerBeamY);
                    Vector2 beamInner = new Vector2(side * innerReachAbsX, hammerBeamY - tipDropY);
                    Vector2 beamMid = (beamOuter + beamInner) * 0.5f;
                    float beamLen = Vector2.Distance(beamOuter, beamInner);
                    float beamAngDeg = Mathf.Atan2(beamInner.y - beamOuter.y, beamInner.x - beamOuter.x) * Mathf.Rad2Deg;

                    // 水平悬挑主锤梁（下腹倒角主木梁 + 上沿哥特线脚压顶木枋）
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(beamMid.x, beamMid.y, rz), Quaternion.Euler(0f, 0f, beamAngDeg), new Vector3(beamLen, 0.46f, 0.44f), 0.42f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(beamMid.x, beamMid.y + 0.26f, rz), Quaternion.Euler(0f, 0f, beamAngDeg), new Vector3(beamLen + 0.04f, 0.12f, 0.54f), 0.42f);

                    if (isBreachedOpenBay)
                    {
                        // 坍塌跨锤梁断口处伸出两根参差劈裂的木芯残茬，避免齐平切口
                        AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(beamInner.x - side * 0.34f, beamInner.y + 0.07f, rz - 0.10f), Quaternion.Euler(0f, 0f, beamAngDeg), new Vector3(0.76f, 0.16f, 0.15f), 0.45f);
                        AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(beamInner.x - side * 0.22f, beamInner.y - 0.10f, rz + 0.11f), Quaternion.Euler(0f, 0f, beamAngDeg), new Vector3(0.52f, 0.14f, 0.14f), 0.45f);
                    }
                    else
                    {
                        // 完整跨锤梁内端悬挂哥特式八角雕花垂莲柱头（Hammer-Post Pendant Boss）
                        AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(side * 4.46f, hammerBeamY - 0.38f, rz), Quaternion.identity, new Vector3(0.46f, 0.52f, 0.46f), 0.42f);
                        AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(side * 4.46f, hammerBeamY - 0.72f, rz), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.28f, 0.34f, 0.28f), 0.42f);
                    }

                    // 下部弧形哥特木拱撑（自石牛腿顶面平滑弯弧顶托至锤梁外悬腹底）
                    const int braceSegs = 7;
                    float braceTargetAbsX = Mathf.Max(innerReachAbsX + 0.65f, 5.25f);
                    float braceTargetT = Mathf.Clamp01((11.68f - braceTargetAbsX) / Mathf.Max(0.5f, 11.68f - innerReachAbsX));
                    Vector2 braceEnd = Vector2.Lerp(beamOuter, beamInner, braceTargetT) + new Vector2(0f, -0.20f);
                    Vector2 braceStart = new Vector2(side * 11.34f, 17.26f);
                    for (int bs = 0; bs < braceSegs; bs++)
                    {
                        float u0 = bs / (float)braceSegs;
                        float u1 = (bs + 1) / (float)braceSegs;
                        float archBow0 = Mathf.Sin(u0 * Mathf.PI) * 0.58f;
                        float archBow1 = Mathf.Sin(u1 * Mathf.PI) * 0.58f;
                        Vector2 bp0 = Vector2.Lerp(braceStart, braceEnd, u0) + new Vector2(-side * archBow0 * 0.35f, archBow0);
                        Vector2 bp1 = Vector2.Lerp(braceStart, braceEnd, u1) + new Vector2(-side * archBow1 * 0.35f, archBow1);
                        Vector2 bpm = (bp0 + bp1) * 0.5f;
                        float bLen = Vector2.Distance(bp0, bp1) + 0.05f;
                        float bAng = Mathf.Atan2(bp1.y - bp0.y, bp1.x - bp0.x) * Mathf.Rad2Deg;
                        AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(bpm.x, bpm.y, rz), Quaternion.Euler(0f, 0f, bAng), new Vector3(bLen, 0.32f, 0.34f), 0.42f);
                    }

                    // 锤梁上方承重竖向锤柱与哥特三角拱肩竖棂（向上严密顶入主尖拱石肋腹面，使整副悬梁与哥特石拱肋融为一体）
                    if (!isBreachedOpenBay || isLeftTiltedChandelierBeam)
                    {
                        float postAbsX = isLeftTiltedChandelierBeam ? 5.25f : 5.15f;
                        float postT01 = 1f - (postAbsX / ribHalfSpan);
                        Vector2 ribAtPost = EvalPointedNaveRibXY(side, postT01);
                        float postFracOnBeam = Mathf.Clamp01((11.68f - postAbsX) / Mathf.Max(0.5f, 11.68f - innerReachAbsX));
                        float postBotY = Mathf.Lerp(beamOuter.y, beamInner.y, postFracOnBeam) + 0.16f;
                        float postTopY = ribAtPost.y - 0.12f;
                        if (postTopY > postBotY + 0.4f)
                        {
                            AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(side * postAbsX, (postBotY + postTopY) * 0.5f, rz), Quaternion.identity, new Vector3(0.42f, postTopY - postBotY, 0.42f), 0.42f);
                        }
                    }

                    // 外侧拱肩双竖棂短柱（填充|X|=7.6m与9.4m处锤梁顶面至尖拱石肋之间的三角形拱肩）
                    foreach (float mullionAbsX in new[] { 7.55f, 9.35f })
                    {
                        if (mullionAbsX < innerReachAbsX + 0.35f)
                        {
                            continue;
                        }
                        float mT01 = 1f - (mullionAbsX / ribHalfSpan);
                        Vector2 ribAtM = EvalPointedNaveRibXY(side, mT01);
                        float mBeamFrac = Mathf.Clamp01((11.68f - mullionAbsX) / Mathf.Max(0.5f, 11.68f - innerReachAbsX));
                        float mBotY = Mathf.Lerp(beamOuter.y, beamInner.y, mBeamFrac) + 0.18f;
                        float mTopY = ribAtM.y - 0.14f;
                        if (mTopY > mBotY + 0.35f)
                        {
                            AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(side * mullionAbsX, (mBotY + mTopY) * 0.5f, rz), Quaternion.identity, new Vector3(0.24f, mTopY - mBotY, 0.26f), 0.44f);
                        }
                    }
                }

                // 完整保留跨（Z=11.07, 20.64, 49.36, 58.93）在玫瑰窗顶缘（Y=24.30m）以上设高位哥特锁口横系梁、弧形上拱撑与中轴脊柱，既贯通左右锤柱又100%不遮挡后殿大玫瑰窗
                if (!isBreachedOpenBay)
                {
                    const float collarBeamY = 24.62f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(0f, collarBeamY, rz), Quaternion.identity, new Vector3(10.55f, 0.40f, 0.40f), 0.42f);
                    float keystoneSoffitY = ribSpringY + ribRiseY - 0.10f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(0f, (collarBeamY + keystoneSoffitY) * 0.5f, rz), Quaternion.identity, new Vector3(0.36f, keystoneSoffitY - collarBeamY, 0.36f), 0.42f);

                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector2 upStart = new Vector2(side * 5.05f, 21.65f);
                        Vector2 upEnd = new Vector2(side * 1.15f, collarBeamY - 0.14f);
                        for (int us = 0; us < 5; us++)
                        {
                            float u0 = us / 5f;
                            float u1 = (us + 1) / 5f;
                            float bow0 = Mathf.Sin(u0 * Mathf.PI) * 0.42f;
                            float bow1 = Mathf.Sin(u1 * Mathf.PI) * 0.42f;
                            Vector2 p0 = Vector2.Lerp(upStart, upEnd, u0) + new Vector2(-side * bow0 * 0.25f, bow0);
                            Vector2 p1 = Vector2.Lerp(upStart, upEnd, u1) + new Vector2(-side * bow1 * 0.25f, bow1);
                            Vector2 pm = (p0 + p1) * 0.5f;
                            float len = Vector2.Distance(p0, p1) + 0.04f;
                            float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                            AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(pm.x, pm.y, rz), Quaternion.Euler(0f, 0f, ang), new Vector3(len, 0.28f, 0.30f), 0.42f);
                        }
                    }
                }
            }

            // =========================================================================
            // 4. 前入口第1跨（Z=1.35..11.07）与后圣坛最后2跨（Z=49.36..68.65）保留完整室内哥特尖拱石穹顶壳体
            //    （拱底严格高于Y=24.3m玫瑰窗顶缘，保证前后大玫瑰窗从室内视角4完全通透无遮挡，同时营造圣坛幽暗深邃穹顶感！）
            // =========================================================================
            void BuildVaultedCeilingSpan(float zStart, float zEnd, bool raggedFrontEdge, bool raggedBackEdge)
            {
                const int zSlices = 14;
                for (int zs = 0; zs < zSlices; zs++)
                {
                    float z0 = Mathf.Lerp(zStart, zEnd, zs / (float)zSlices);
                    float z1 = Mathf.Lerp(zStart, zEnd, (zs + 1) / (float)zSlices);
                    float zMid = (z0 + z1) * 0.5f;

                    foreach (int side in new[] { -1, 1 })
                    {
                        for (int s = 0; s < ribHalfSegs; s++)
                        {
                            float tMid = (s + 0.5f) / ribHalfSegs;
                            if (raggedBackEdge)
                            {
                                float jag = 0.65f + 0.35f * StrataHash01(s * 31 + (side < 0 ? 7 : 19));
                                if (zs >= zSlices - 2 && tMid > jag)
                                {
                                    continue;
                                }
                            }
                            if (raggedFrontEdge)
                            {
                                float jag = 0.62f + 0.38f * StrataHash01(s * 37 + (side < 0 ? 11 : 23));
                                if (zs <= 1 && tMid > jag)
                                {
                                    continue;
                                }
                            }

                            Vector2 a = EvalPointedNaveRibXY(side, s / (float)ribHalfSegs);
                            Vector2 b = EvalPointedNaveRibXY(side, (s + 1) / (float)ribHalfSegs);
                            // 靠近前后山墙（Z<3.2或Z>66.8）时拱腹平滑抬升至24.35m以上，100%避让直径10m的前后大玫瑰窗！
                            float roseClearLift = (Smoothstep(4.2f, 1.8f, zMid) + Smoothstep(65.8f, 68.2f, zMid)) * 2.15f;
                            Vector3 p00 = new Vector3(a.x, Mathf.Max(a.y, a.y + roseClearLift * (s / (float)ribHalfSegs)), z0);
                            Vector3 p10 = new Vector3(b.x, Mathf.Max(b.y, b.y + roseClearLift * ((s + 1) / (float)ribHalfSegs)), z0);
                            Vector3 p11 = new Vector3(b.x, Mathf.Max(b.y, b.y + roseClearLift * ((s + 1) / (float)ribHalfSegs)), z1);
                            Vector3 p01 = new Vector3(a.x, Mathf.Max(a.y, a.y + roseClearLift * (s / (float)ribHalfSegs)), z1);

                            Vector3 inNorm = new Vector3(-side * 0.55f, -0.83f, 0f).normalized;
                            AppendQuadOutward(verts, norms, uvs, trisStone, p00, p10, p11, p01,
                                new Vector2(s * 0.35f, z0 * 0.25f), new Vector2((s + 1) * 0.35f, z0 * 0.25f),
                                new Vector2((s + 1) * 0.35f, z1 * 0.25f), new Vector2(s * 0.35f, z1 * 0.25f), inNorm);
                            AppendQuadOutward(verts, norms, uvs, trisStone, p00 + Vector3.up * 0.22f, p01 + Vector3.up * 0.22f, p11 + Vector3.up * 0.22f, p10 + Vector3.up * 0.22f,
                                new Vector2(s * 0.35f, z0 * 0.25f), new Vector2(s * 0.35f, z1 * 0.25f),
                                new Vector2((s + 1) * 0.35f, z1 * 0.25f), new Vector2((s + 1) * 0.35f, z0 * 0.25f), -inNorm);
                        }
                    }
                }
            }

            BuildVaultedCeilingSpan(1.30f, 11.45f, raggedFrontEdge: false, raggedBackEdge: true);
            BuildVaultedCeilingSpan(49.15f, 68.70f, raggedFrontEdge: true, raggedBackEdge: false);

            // =========================================================================
            // 5. 露骨深色古橡木屋架椽条、横系梁与参差伸入坍塌天窗的断檩条（1:1复刻视角2右上与视角4头顶断木椽架！）
            // =========================================================================
            float[] frontTrussZs = { 3.2f, 5.8f, 8.4f, 11.07f, 13.6f, 16.2f, 18.8f, 21.4f, 23.8f };
            for (int tz = 0; tz < frontTrussZs.Length; tz++)
            {
                float fz = frontTrussZs[tz];
                foreach (int side in new[] { -1, 1 })
                {
                    // Z>19m后左坡木椽部分折断缺失，呈现自然崩塌残椽感
                    if (fz > 20.0f && side < 0 && tz == 8)
                    {
                        continue;
                    }
                    float topFrac = (fz > 21.0f && side < 0) ? 0.62f : ((fz > 22.5f && side > 0) ? 0.78f : 1.0f);
                    Vector2 r0 = new Vector2(side * eavesX, eavesY - 0.08f);
                    Vector2 r1 = Vector2.Lerp(r0, new Vector2(0f, ridgeY - 0.12f), topFrac);
                    Vector2 rm = (r0 + r1) * 0.5f;
                    float rLen = Vector2.Distance(r0, r1);
                    float rAng = Mathf.Atan2(r1.y - r0.y, r1.x - r0.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(rm.x, rm.y, fz), Quaternion.Euler(0f, 0f, rAng), new Vector3(rLen, 0.26f, 0.24f), 0.45f);
                }
                if (fz <= 19.2f)
                {
                    // 高处水平锁口木横梁（Collar Tie Beam，高于26.4m不遮挡前玫瑰窗）
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(0f, 27.15f, fz), Quaternion.identity, new Vector3(9.40f, 0.24f, 0.22f), 0.45f);
                }
            }

            // 纵向木脊檩与斜坡参差伸出坍塌破口的纵向断木檩条（前后两端均伸出石瓦破口2~4米！）
            AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(0f, ridgeY - 0.08f, 14.1f), Quaternion.identity, new Vector3(0.30f, 0.32f, 25.6f), 0.45f);
            AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(0f, ridgeY - 0.08f, 57.6f), Quaternion.identity, new Vector3(0.30f, 0.32f, 22.2f), 0.45f);
            float[] purlinFracs = { 0.18f, 0.38f, 0.58f, 0.78f };
            for (int pf = 0; pf < purlinFracs.Length; pf++)
            {
                float frac = purlinFracs[pf];
                foreach (int side in new[] { -1, 1 })
                {
                    float px = Mathf.Lerp(side * eavesX, 0f, frac);
                    float py = Mathf.Lerp(eavesY - 0.04f, ridgeY - 0.08f, frac);

                    // 前段伸向中段天窗的参差断木檩
                    float frontEndZ = (side < 0 ? 21.8f : 24.4f) + (StrataHash01(pf * 29 + (side < 0 ? 3 : 17)) - 0.4f) * 3.4f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(px, py, (1.25f + frontEndZ) * 0.5f), Quaternion.identity, new Vector3(0.22f, 0.22f, frontEndZ - 1.25f), 0.45f);

                    // 后段伸向中段天窗的参差断木檩
                    float rearStartZ = 46.8f + (StrataHash01(pf * 41 + (side < 0 ? 9 : 23)) - 0.3f) * 3.2f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(px, py, (rearStartZ + 68.75f) * 0.5f), Quaternion.identity, new Vector3(0.22f, 0.22f, 68.75f - rearStartZ), 0.45f);
                }
            }

            float[] rearTrussZs = { 48.2f, 51.0f, 54.0f, 57.0f, 60.0f, 63.0f, 66.0f };
            for (int tz = 0; tz < rearTrussZs.Length; tz++)
            {
                float rz = rearTrussZs[tz];
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 r0 = new Vector2(side * eavesX, eavesY - 0.08f);
                    Vector2 r1 = new Vector2(0f, ridgeY - 0.12f);
                    Vector2 rm = (r0 + r1) * 0.5f;
                    float rLen = Vector2.Distance(r0, r1);
                    float rAng = Mathf.Atan2(r1.y - r0.y, r1.x - r0.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(rm.x, rm.y, rz), Quaternion.Euler(0f, 0f, rAng), new Vector3(rLen, 0.26f, 0.24f), 0.45f);
                }
            }

            // =========================================================================
            // 6. 上层主殿三维错缝叠压厚石板瓦（前段Z=1.2..21.2阶梯剥落露椽，中段Z=21.2..48.2完全敞口坍塌，后段Z=48.2..68.8完整沧桑冷炭灰厚石瓦）
            // =========================================================================
            const int upperCourses = 18;
            const float tileStepZ = 1.15f;
            int totalZCols = Mathf.CeilToInt(67.7f / tileStepZ);

            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int side = sideIdx == 0 ? -1 : 1;
                Vector2 eavePt = new Vector2(side * (eavesX + 0.28f), eavesY);
                Vector2 ridgePt = new Vector2(0f, ridgeY + 0.08f);
                float slopeAngleDeg = Mathf.Atan2(ridgePt.y - eavePt.y, ridgePt.x - eavePt.x) * Mathf.Rad2Deg;

                for (int c = 0; c < upperCourses; c++)
                {
                    float t0 = Mathf.Max(0f, (c - 0.22f) / upperCourses);
                    float t1 = (c + 1.0f) / upperCourses;
                    Vector2 cA = Vector2.Lerp(eavePt, ridgePt, t0);
                    Vector2 cB = Vector2.Lerp(eavePt, ridgePt, t1);
                    Vector2 cMid = (cA + cB) * 0.5f + new Vector2(0f, 0.03f * (c % 2));
                    float courseW = Vector2.Distance(cA, cB);
                    float courseMidFrac = (c + 0.5f) / upperCourses;
                    float rowShiftZ = (c % 2) * (tileStepZ * 0.5f);

                    for (int kz = -1; kz <= totalZCols; kz++)
                    {
                        float z0 = Mathf.Max(1.16f, 1.16f + kz * tileStepZ + rowShiftZ);
                        float z1 = Mathf.Min(68.84f, 1.16f + (kz + 1) * tileStepZ + rowShiftZ - 0.025f);
                        if (z1 - z0 < 0.28f)
                        {
                            continue;
                        }
                        float zMid = (z0 + z1) * 0.5f;
                        int tileHash = sideIdx * 997 + c * 131 + (kz + 2) * 37;
                        float hRand = StrataHash01(tileHash);

                        // 前段剥落边界：左坡（side<0）自Z=11.5..18.5阶梯剥落露出整片黑木屋架，右坡自Z=14.5..21.5阶梯剥落
                        float frontKeepZ = (side < 0)
                            ? Mathf.Lerp(17.8f, 10.6f, courseMidFrac * 0.65f) + (hRand - 0.5f) * 3.4f
                            : Mathf.Lerp(20.8f, 15.2f, courseMidFrac * 0.45f) + (hRand - 0.5f) * 3.2f;

                        // 后段崩塌边界：自Z=48.4..52.8形成自然参差碎瓦破口
                        float rearKeepZ = Mathf.Lerp(48.6f, 51.8f, Mathf.Abs(courseMidFrac - 0.45f)) + (hRand - 0.5f) * 3.0f;

                        if (zMid > frontKeepZ && zMid < rearKeepZ)
                        {
                            continue;
                        }

                        // 使用低频连续空间噪声控制潮湿暗苔石瓦成片聚集于檐口与阴面，消除单块随机棋盘格杂色
                        float mossCluster = CliffValueNoise2D(zMid * 0.11f, courseMidFrac * 2.4f, sideIdx * 137 + 911)
                                          + (1f - courseMidFrac) * 0.22f;
                        bool isMossy = mossCluster > 0.64f;
                        List<int> targetTris = isMossy ? trisMossSlate : trisSlate;
                        float tiltJitter = (StrataHash01(tileHash + 7) - 0.5f) * 1.5f;
                        AppendOrientedStoneBox(
                            verts, norms, uvs, targetTris,
                            new Vector3(cMid.x, cMid.y + 0.06f, zMid),
                            Quaternion.Euler(0f, 0f, slopeAngleDeg + tiltJitter),
                            new Vector3(courseW, 0.11f, (z1 - z0)),
                            0.38f);
                    }
                }
            }

            // 前保留段与后保留段石雕屋脊压顶瓦（Ridge Cresting）
            for (int rk = 0; rk < totalZCols; rk++)
            {
                float rz = 1.16f + (rk + 0.5f) * tileStepZ;
                if (rz > 13.2f && rz < 51.2f)
                {
                    continue;
                }
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, ridgeY + 0.20f, rz), Quaternion.identity, new Vector3(0.54f, 0.28f, tileStepZ - 0.03f), 0.35f);
            }

            // =========================================================================
            // 7. 左右下层侧廊三维错缝叠压厚石板瓦坡顶（|X|=11.85..17.68m, Y=10.22..14.42m；左侧中段Z=29.2..39.4m局部塌穿露木椽）
            // =========================================================================
            const int aisleCourses = 8;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                int side = sideIdx == 0 ? -1 : 1;
                Vector2 aOut = new Vector2(side * 17.68f, 10.22f);
                Vector2 aIn = new Vector2(side * 11.86f, 14.42f);
                float aAng = Mathf.Atan2(aIn.y - aOut.y, aIn.x - aOut.x) * Mathf.Rad2Deg;

                // 侧廊屋面下方的横向暗橡木椽条（左侧坍塌破洞处自然外露）
                for (int az = 0; az < 24; az++)
                {
                    float fz = 2.5f + az * 2.8f;
                    Vector2 am = (aOut + aIn) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisWood, new Vector3(am.x, am.y - 0.10f, fz), Quaternion.Euler(0f, 0f, aAng), new Vector3(Vector2.Distance(aOut, aIn), 0.20f, 0.20f), 0.45f);
                }

                for (int c = 0; c < aisleCourses; c++)
                {
                    float t0 = Mathf.Max(0f, (c - 0.20f) / aisleCourses);
                    float t1 = (c + 1.0f) / aisleCourses;
                    Vector2 cA = Vector2.Lerp(aOut, aIn, t0);
                    Vector2 cB = Vector2.Lerp(aOut, aIn, t1);
                    Vector2 cMid = (cA + cB) * 0.5f;
                    float cW = Vector2.Distance(cA, cB);
                    float cFrac = (c + 0.5f) / aisleCourses;
                    float rowShiftZ = (c % 2) * (tileStepZ * 0.5f);

                    for (int kz = -1; kz <= totalZCols; kz++)
                    {
                        float z0 = Mathf.Max(1.16f, 1.16f + kz * tileStepZ + rowShiftZ);
                        float z1 = Mathf.Min(68.84f, 1.16f + (kz + 1) * tileStepZ + rowShiftZ - 0.025f);
                        if (z1 - z0 < 0.28f)
                        {
                            continue;
                        }
                        float zMid = (z0 + z1) * 0.5f;
                        int aHash = 4001 + sideIdx * 613 + c * 97 + (kz + 2) * 29;

                        // 左侧高侧窗破口正下方（Z=29.5..38.8）侧廊石瓦同步被砸穿出现参差破洞
                        if (side < 0)
                        {
                            float holeSpan = 3.8f + StrataHash01(aHash) * 2.2f;
                            if (Mathf.Abs(zMid - 34.2f) < holeSpan * 0.5f && c >= 1)
                            {
                                continue;
                            }
                        }

                        float mossCluster = CliffValueNoise2D(zMid * 0.12f, cFrac * 2.2f, sideIdx * 193 + 733)
                                          + (1f - cFrac) * 0.24f;
                        bool isMossy = mossCluster > 0.63f;
                        AppendOrientedStoneBox(
                            verts, norms, uvs, isMossy ? trisMossSlate : trisSlate,
                            new Vector3(cMid.x, cMid.y + 0.05f, zMid),
                            Quaternion.Euler(0f, 0f, aAng + (StrataHash01(aHash + 5) - 0.5f) * 1.2f),
                            new Vector3(cW, 0.10f, z1 - z0),
                            0.38f);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisStone, 0);
            mesh.SetTriangles(trisSlate, 1);
            mesh.SetTriangles(trisMossSlate, 2);
            mesh.SetTriangles(trisWood, 3);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("北教堂方案C_三维叠压石板瓦与露骨尖拱石肋主体");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[]
            {
                GetOrCreateGothicAshlarStoneMaterial(),
                GetOrCreateCathedralRoofSlateMaterial(mossyVariant: false),
                GetOrCreateCathedralRoofSlateMaterial(mossyVariant: true),
                GetOrCreateCathedralDarkOakRafterMaterial()
            };
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 创建或更新北教堂中殿礼拜木长椅专用的深胡桃古橡木PBR材质，统一侧廊既有木椅与中殿新增双列木长椅的风化木纹色调。
        /// </summary>
        private static Material GetOrCreateCathedralDarkOakPewMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_CathedralDarkOakPew.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_roof_wood_BC_H.TGA");
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_roof_wood_N.TGA");
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
            }
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.10f);
            }
            mat.SetColor("_BaseColor", new Color(0.38f, 0.27f, 0.18f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.22f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 计算北教堂仪式红毯在归一化横向坐标u（0..1）与纵向米制坐标zMeters处的哥特织锦颜色与微浮雕高度。
        /// </summary>
        private static void SampleCathedralLiturgicalBrocade(
            float u,
            float zMeters,
            float tearMarginMeters,
            out Color albedo,
            out float height01)
        {
            float edgeDist = Mathf.Abs(u - 0.5f) * 2f;

            // 高频斜纹经纬纱线肌理（使近景俯视呈现厚重羊毛织物颗粒而非平滑塑料色块）
            float warp = Mathf.Sin((u * 3.68f) * 215f + Mathf.Sin(zMeters * 42f) * 0.6f);
            float weft = Mathf.Sin(zMeters * 210f + (u * 3.68f) * 35f);
            float twill = 0.5f + 0.28f * warp + 0.22f * weft;
            float fineGrain = CliffValueNoise2D(u * 95f, zMeters * 48f, 1733);

            // 深沉复古暗绯红羊毛底色 + 岁月褪色层次
            float macroShade = CliffValueNoise2D(u * 4.2f, zMeters * 0.55f, 731);
            Color baseCrimson = Color.Lerp(
                new Color(0.22f, 0.042f, 0.052f, 1f),
                new Color(0.34f, 0.068f, 0.078f, 1f),
                macroShade);

            float embroideryH = 0f;
            Color col = baseCrimson;

            // 中央哥特四叶花与菱格暗提花织纹
            if (edgeDist < 0.72f)
            {
                float gx = (u - 0.5f) * 3.68f * 3.2f;
                float gz = zMeters * 1.45f;
                float diamond = Mathf.Abs(Mathf.Sin(gx * Mathf.PI) * Mathf.Sin(gz * Mathf.PI));
                float rosette = Mathf.Cos(gx * Mathf.PI * 2f) * Mathf.Cos(gz * Mathf.PI * 2f);
                float damask = Smoothstep(0.52f, 0.86f, diamond) * 0.65f + Smoothstep(0.58f, 0.90f, rosette) * 0.35f;
                float centerFootWear = 1f - 0.52f * (1f - Smoothstep(0.0f, 0.46f, edgeDist));
                damask *= centerFootWear;
                col = Color.Lerp(col, new Color(0.39f, 0.145f, 0.105f, 1f), damask * 0.34f);
                col = Color.Lerp(col, new Color(0.16f, 0.028f, 0.036f, 1f), (1f - diamond) * 0.18f);
                embroideryH += damask * 0.16f;
            }
            // 双道暗古铜金线哥特卷草滚边
            else if (edgeDist >= 0.74f && edgeDist <= 0.915f)
            {
                bool innerCord = edgeDist <= 0.768f;
                bool outerCord = edgeDist >= 0.886f;
                bool mainBand = edgeDist >= 0.778f && edgeDist <= 0.876f;
                if (innerCord || outerCord)
                {
                    float ropeTwist = 0.75f + 0.25f * Mathf.Sin(zMeters * 135f + edgeDist * 60f);
                    float threadBreak = Smoothstep(0.24f, 0.58f, CliffValueNoise2D(u * 18f, zMeters * 2.8f, 911));
                    Color antiqueGold = new Color(0.49f, 0.38f, 0.21f, 1f) * ropeTwist;
                    col = Color.Lerp(col, antiqueGold, 0.80f * threadBreak);
                    embroideryH += 0.28f * threadBreak;
                }
                else if (mainBand)
                {
                    float bt = (edgeDist - 0.778f) / 0.098f;
                    float scrollA = Mathf.Sin(zMeters * 19.0f + Mathf.Sin(bt * Mathf.PI * 2f) * 1.4f);
                    float scrollB = Mathf.Cos((bt - 0.5f) * Mathf.PI * 3.0f) * Mathf.Sin(zMeters * 38.0f);
                    float brocadeMask = Smoothstep(0.05f, 0.62f, Mathf.Abs(scrollA) * 0.55f + Mathf.Max(0f, scrollB) * 0.75f);
                    float goldWear = Smoothstep(0.22f, 0.68f, CliffValueNoise2D(u * 14f, zMeters * 1.9f, 1217));
                    Color darkBacking = new Color(0.17f, 0.036f, 0.044f, 1f);
                    Color tarnishedGold = new Color(0.50f, 0.385f, 0.215f, 1f);
                    col = Color.Lerp(darkBacking, tarnishedGold, brocadeMask * (0.35f + 0.55f * goldWear));
                    embroideryH += brocadeMask * 0.24f * goldWear;
                }
            }
            else if (edgeDist > 0.915f)
            {
                col = new Color(0.15f, 0.035f, 0.040f, 1f);
                embroideryH += 0.12f;
            }

            // 中轴靴印蒙灰与天窗雨水落灰层次
            float ashNoise = CliffValueNoise2D(u * 5.5f + 3.1f, zMeters * 0.85f, 1451) * 0.65f
                           + CliffValueNoise2D(u * 19f, zMeters * 3.4f, 1597) * 0.35f;
            float centerTraffic = (1f - Smoothstep(0.05f, 0.62f, edgeDist)) * Smoothstep(0.42f, 0.82f, ashNoise);
            float skylightDust = Smoothstep(24f, 31f, zMeters) * Smoothstep(45f, 37f, zMeters) * 0.35f;
            col = Color.Lerp(col, new Color(0.25f, 0.235f, 0.225f, 1f), Mathf.Clamp01(centerTraffic * 0.36f + skylightDust * ashNoise));

            // 撕裂破口与外缘潮湿霉变焦黑晕染 + 织物厚度斜坡高度
            float edgeBevel = Smoothstep(0.0f, 0.055f, tearMarginMeters) * Smoothstep(1.0f, 0.955f, edgeDist);
            float rotHalo = 1f - Smoothstep(0.0f, 0.16f, tearMarginMeters);
            col = Color.Lerp(col, new Color(0.075f, 0.032f, 0.034f, 1f), rotHalo * 0.72f);

            float threadMod = Mathf.Lerp(0.84f, 1.14f, twill * 0.65f + fineGrain * 0.35f);
            col.r = Mathf.Clamp01(col.r * threadMod);
            col.g = Mathf.Clamp01(col.g * threadMod);
            col.b = Mathf.Clamp01(col.b * threadMod);
            col.a = 1f;

            albedo = col;
            height01 = Mathf.Clamp01(edgeBevel * (0.58f + twill * 0.16f + fineGrain * 0.08f + embroideryH));
        }

        /// <summary>获取或生成供URP细节法线通道使用的中性50%灰底图，确保_DETAIL_MULX2仅叠加真实布料纤维法线而不改变织物颜色。</summary>
        private static Texture2D GetOrCreateNeutralDetailGrayTexture()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string grayPath = GeneratedMatDir + "/CoA_NeutralDetailGray.png";
            if (!File.Exists(grayPath))
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = new Color(0.5f, 0.5f, 0.5f, 1f);
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(grayPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(grayPath, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(grayPath);
        }

        /// <summary>为红毯材质统一挂载真实扫描粗麻绒布细节法线贴图，消除塑料反光感并增强近景经纬纤维质感。</summary>
        private static void ConfigureCarpetClothDetailNormals(Material mat, Vector2 detailTiling)
        {
            if (mat == null) return;
            Texture clothDetailNrm = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_grave_body_cloth_N.TGA");
            Texture2D neutralGray = GetOrCreateNeutralDetailGrayTexture();
            if (clothDetailNrm != null && neutralGray != null)
            {
                mat.SetTexture("_DetailAlbedoMap", neutralGray);
                mat.SetTextureScale("_DetailAlbedoMap", detailTiling);
                mat.SetFloat("_DetailAlbedoMapScale", 1.0f);
                mat.SetTexture("_DetailNormalMap", clothDetailNrm);
                mat.SetFloat("_DetailNormalMapScale", 0.92f);
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.065f);
            mat.SetFloat("_Cull", 0f);
        }

        /// <summary>从高度数组烘焙切线空间法线贴图并导入为NormalMap资产，赋予红毯边缘厚度倒角与金线刺绣立体凹凸。</summary>
        private static Texture2D BakeAndImportCarpetNormalMap(string nrmPath, float[] heights, int w, int h, float strength)
        {
            var nrmTex = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            var nrmPixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int ym = Mathf.Max(0, y - 1);
                int yp = Mathf.Min(h - 1, y + 1);
                for (int x = 0; x < w; x++)
                {
                    int xm = Mathf.Max(0, x - 1);
                    int xp = Mathf.Min(w - 1, x + 1);
                    float dx = (heights[y * w + xp] - heights[y * w + xm]) * strength;
                    float dy = (heights[yp * w + x] - heights[ym * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    nrmPixels[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            nrmTex.SetPixels(nrmPixels);
            nrmTex.Apply();
            File.WriteAllBytes(nrmPath, nrmTex.EncodeToPNG());
            Object.DestroyImmediate(nrmTex);
            AssetDatabase.ImportAsset(nrmPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(nrmPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
        }

        /// <summary>
        /// 创建或更新高祭坛五级完整石阶共用的哥特织锦暗红绒毯材质（带刺绣浮雕法线与扫描布料纤维细节法线）。
        /// </summary>
        private static Material GetOrCreateCathedralCrimsonRunnerMaterial(bool forceRegenerate = false)
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string texPath = GeneratedMatDir + "/CoA_CathedralCrimsonRunner_BC.png";
            const string nrmPath = GeneratedMatDir + "/CoA_CathedralCrimsonRunner_N.png";
            if (forceRegenerate || !File.Exists(texPath) || !File.Exists(nrmPath))
            {
                const int w = 512;
                const int h = 512;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
                var pixels = new Color[w * h];
                var heights = new float[w * h];
                for (int y = 0; y < h; y++)
                {
                    float zMeters = (y / (float)h) * 6.25f;
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w;
                        float edgeMargin = (1f - Mathf.Abs(u - 0.5f) * 2f) * 1.84f;
                        SampleCathedralLiturgicalBrocade(u, zMeters, edgeMargin, out Color col, out float h01);
                        pixels[y * w + x] = col;
                        heights[y * w + x] = h01;
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
                BakeAndImportCarpetNormalMap(nrmPath, heights, w, h, 3.2f);
            }

            Texture2D runnerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Texture2D runnerNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            const string matPath = GeneratedMatDir + "/CoA_CathedralTatteredCrimsonRunner.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            if (runnerTex != null) mat.SetTexture("_BaseMap", runnerTex);
            if (runnerNrm != null)
            {
                mat.SetTexture("_BumpMap", runnerNrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 0.95f);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            ConfigureCarpetClothDetailNormals(mat, new Vector2(4.5f, 4.5f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 计算北教堂中殿破损红毯在局部坐标(lx, lz)处的连续有符号边距（单位：米；正值在毯内，负值在破口外），
        /// 包含南入口自然磨损碎须端头、中段两处坍塌天窗水洼弧形腐烂裂口与两侧参差虫蛀毛边，彻底消除任何直角截断。
        /// </summary>
        private static float EvaluateCathedralNaveRunnerSignedMargin(float lx, float lz, float zStart, float zEnd)
        {
            const float halfWidth = 1.84f;
            float nLow = CliffValueNoise2D(lx * 0.95f + 7.3f, lz * 0.42f, 991) - 0.5f;
            float nMid = CliffValueNoise2D(lx * 2.45f - 3.7f, lz * 1.35f, 1307) - 0.5f;
            float nHigh = CliffValueNoise2D(lx * 6.8f, lz * 4.9f, 1619) - 0.5f;

            float sideWaver = nLow * 0.14f + nMid * 0.08f + nHigh * 0.035f;
            float notchWave = Mathf.Max(0f, CliffValueNoise2D(lx * 1.4f + 19.1f, lz * 0.72f, 2027) - 0.58f) * 0.85f;
            float dSide = (halfWidth - 0.05f + sideWaver - notchWave) - Mathf.Abs(lx);

            float centerFootScoop = 0.65f * (1f - Mathf.Clamp01(Mathf.Abs(lx) / 1.35f));
            float cornerRound = 0.55f * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(lx) / halfWidth), 2.4f);
            float southEdgeZ = zStart + 0.35f + centerFootScoop + cornerRound + nLow * 0.75f + nMid * 0.34f + nHigh * 0.12f;
            float dSouth = lz - southEdgeZ;

            float dNorth = (zEnd - 0.02f) - lz;

            Vector2 puddleA = new Vector2(-2.60f, 31.50f);
            Vector2 da = new Vector2((lx - puddleA.x) / 2.72f, (lz - puddleA.y) / 3.55f);
            float dPuddleA = (da.magnitude - (1.03f + nLow * 0.22f + nMid * 0.11f + nHigh * 0.04f)) * 2.4f;

            Vector2 puddleB = new Vector2(2.40f, 38.50f);
            Vector2 db = new Vector2((lx - puddleB.x) / 2.52f, (lz - puddleB.y) / 3.22f);
            float dPuddleB = (db.magnitude - (1.03f + nLow * 0.22f + nMid * 0.11f + nHigh * 0.04f)) * 2.4f;

            float tearCurveZ = 32.15f - lx * 0.46f + Mathf.Sin(lx * 1.75f) * 0.38f + nLow * 0.85f + nMid * 0.36f;
            float tearHalfGap = 0.72f + nLow * 0.38f + nMid * 0.20f + nHigh * 0.07f;
            float dMidSplit = Mathf.Abs(lz - tearCurveZ) - Mathf.Max(0.26f, tearHalfGap);

            return Mathf.Min(Mathf.Min(dSide, Mathf.Min(dSouth, dNorth)), Mathf.Min(dPuddleA, Mathf.Min(dPuddleB, dMidSplit)));
        }

        /// <summary>
        /// 创建或更新北教堂中殿全长专属的512×2048逐像素Alpha裁剪毛边破损织锦长毯材质，消除网格锯齿直角并呈现散乱经纬毛须与边缘厚度立体感。
        /// </summary>
        private static Material GetOrCreateCathedralNaveTatteredRunnerMaterial(float zStart, float zEnd, bool forceRegenerate = false)
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string texPath = GeneratedMatDir + "/CoA_CathedralNaveRunner_Full_BC.png";
            const string nrmPath = GeneratedMatDir + "/CoA_CathedralNaveRunner_Full_N.png";
            const float halfWidth = 1.84f;

            if (forceRegenerate || !File.Exists(texPath) || !File.Exists(nrmPath))
            {
                const int w = 512;
                const int h = 2048;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
                var pixels = new Color[w * h];
                var heights = new float[w * h];

                for (int y = 0; y < h; y++)
                {
                    float v = y / (float)(h - 1);
                    float lz = Mathf.Lerp(zStart, zEnd, v);
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)(w - 1);
                        float lx = Mathf.Lerp(-halfWidth, halfWidth, u);
                        float margin = EvaluateCathedralNaveRunnerSignedMargin(lx, lz, zStart, zEnd);

                        float warpFray = (Mathf.Sin(lx * 185f + Mathf.Sin(lz * 19f) * 1.8f) * 0.5f + 0.5f);
                        float weftFray = (Mathf.Sin(lz * 165f + Mathf.Cos(lx * 23f) * 1.6f) * 0.5f + 0.5f);
                        float fiberNoise = CliffValueNoise2D(lx * 38f, lz * 38f, 2713) - 0.5f;
                        float threadFringe = ((warpFray * 0.58f + weftFray * 0.42f) - 0.5f) * 0.042f + fiberNoise * 0.032f;

                        float alpha = Smoothstep(-0.012f, 0.012f, margin + threadFringe);
                        SampleCathedralLiturgicalBrocade(u, lz - zStart, Mathf.Max(0f, margin), out Color col, out float h01);
                        col.a = alpha;
                        pixels[y * w + x] = col;
                        heights[y * w + x] = h01 * alpha;
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter bcImp)
                {
                    bcImp.wrapMode = TextureWrapMode.Clamp;
                    bcImp.alphaIsTransparency = true;
                    bcImp.SaveAndReimport();
                }

                Texture2D nrm = BakeAndImportCarpetNormalMap(nrmPath, heights, w, h, 3.6f);
                if (nrm != null && AssetImporter.GetAtPath(nrmPath) is TextureImporter nImp && nImp.wrapMode != TextureWrapMode.Clamp)
                {
                    nImp.wrapMode = TextureWrapMode.Clamp;
                    nImp.SaveAndReimport();
                }
            }

            Texture2D fullTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Texture2D fullNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            const string matPath = GeneratedMatDir + "/CoA_CathedralNaveTatteredRunner.mat";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            if (fullTex != null) mat.SetTexture("_BaseMap", fullTex);
            if (fullNrm != null)
            {
                mat.SetTexture("_BumpMap", fullNrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.05f);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 1.0f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            ConfigureCarpetClothDetailNormals(mat, new Vector2(6.5f, 84.0f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 创建或更新北教堂高空拱廊悬挂残破仪式垂旗专用的双面深炭灰织物材质，以及吊灯悬链用的深锻铁材质。
        /// </summary>
        private static Material GetOrCreateCathedralDarkBannerOrIronMaterial(bool wroughtIron)
        {
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + (wroughtIron ? "/CoA_CathedralWroughtIron.mat" : "/CoA_CathedralTatteredBanner.mat");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (litShader != null)
            {
                mat.shader = litShader;
            }

            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(GY + "Models/Textures/T_rock_detail__02_BC.TGA");
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
            }
            if (wroughtIron)
            {
                mat.SetColor("_BaseColor", new Color(0.14f, 0.145f, 0.155f, 1f));
                mat.SetFloat("_Metallic", 0.72f);
                mat.SetFloat("_Smoothness", 0.34f);
            }
            else
            {
                mat.SetColor("_BaseColor", new Color(0.20f, 0.185f, 0.180f, 1f));
                mat.SetFloat("_Metallic", 0.0f);
                mat.SetFloat("_Smoothness", 0.10f);
                mat.SetFloat("_Cull", 0f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 按用户选定的图5方案A2完整构建北教堂七跨首领战中殿的室内空间与高祭坛：
        /// 1. 地面中轴铺设零碰撞破损暗红仪式长毯（在坍塌天窗浅水洼处自然撕裂断开，保留水面镜面反光）；
        /// 2. 两侧对称排布7排×2列共14张深胡桃古橡木礼拜长椅（并为中殿14张及侧廊既有木长椅统一装配方案1预置六块断木+方案1A约2.2秒落稳保留静态残骸机制，中央留出9m宽首领战走道）；
        /// 3. 柱列内侧布置12组立式多枝锻铁烛台、融蜡白烛群与暖金柱脚点光；
        /// 4. 高空拱肋垂挂5盏锻铁环形吊灯（含左破口旁斜挂残灯）与6面残破仪式垂旗；
        /// 5. 北端升级为带双侧宝瓶石栏副台、圣徒与王者双副石像、五级红毯祭坛阶与青铜火盆的三圣像哥特高祭坛。
        /// </summary>
        private static void BuildSchemeCOptionA2NaveInteriorAndHighAltar(Transform nave, Transform schemeCGrp)
        {
            Transform interiorGrp = CreateChildGroup(schemeCGrp, "北教堂中殿方案A2_暗红长毯双列木长椅吊灯与三圣像高祭坛");
            Material pewOakMat = GetOrCreateCathedralDarkOakPewMaterial();
            Material pewSplinterMat = GetOrCreateCathedralPewSplinterParticleMaterial();
            Mesh pewStanchionMesh = GetOrCreateCathedralPewDebrisMesh_ArmrestStanchion();
            Mesh pewBackrestLeftMesh = GetOrCreateCathedralPewDebrisMesh_HalfBackrest(isRightHalf: false);
            Mesh pewBackrestRightMesh = GetOrCreateCathedralPewDebrisMesh_HalfBackrest(isRightHalf: true);
            Mesh pewSeatLeftMesh = GetOrCreateCathedralPewDebrisMesh_HalfSeat(isRightHalf: false);
            Mesh pewSeatRightMesh = GetOrCreateCathedralPewDebrisMesh_HalfSeat(isRightHalf: true);

            // 0. 查找北教堂自带的哥特靠背实木排椅作为1:1高细节长椅模板；先剥离旧的预置断木与传感器以保证克隆模板干净，再统一校准为深胡桃古橡木材质
            GameObject existingPewTemplate = null;
            var sideAislePews = new List<GameObject>(8);
            for (int i = 0; i < nave.childCount; i++)
            {
                Transform ch = nave.GetChild(i);
                if (ch != null && ch.name.Contains("实木排椅"))
                {
                    StripExistingBreakablePewRig(ch.gameObject);
                    sideAislePews.Add(ch.gameObject);
                    if (existingPewTemplate == null)
                    {
                        existingPewTemplate = ch.gameObject;
                    }
                    foreach (MeshRenderer mr in ch.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        Material[] mats = mr.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            mats[m] = pewOakMat;
                        }
                        mr.sharedMaterials = mats;
                    }
                }
            }

            // 探测北端既有主祭坛的前沿Z坐标，确保新增五级石阶与左右副圣像台严丝合缝衔接既有中央圣像台
            float existingAltarFrontZ = 58.2f;
            for (int i = 0; i < nave.childCount; i++)
            {
                Transform ch = nave.GetChild(i);
                if (ch != null && (ch.name.Contains("圣坛") || ch.name.Contains("祭坛")) && !ch.name.Contains("玫瑰窗"))
                {
                    if (TryComputeBoundsInNaveLocal(nave, ch.gameObject, out Bounds ab) && ab.size.x > 3.0f && ab.center.z > 48.0f)
                    {
                        existingAltarFrontZ = Mathf.Min(existingAltarFrontZ, ab.min.z);
                    }
                }
            }
            float sanctuaryStepFrontZ = Mathf.Clamp(existingAltarFrontZ - 2.65f, 54.2f, 56.2f);

            // =========================================================================
            // 1. 中轴零碰撞破损暗红仪式长毯（Z=2.8..sanctuaryStepFrontZ，坍塌天窗双浅水洼处自然撕裂露出湿石板与镜面水光）
            // =========================================================================
            BuildCathedralTatteredCrimsonRunner(interiorGrp, zStart: 2.85f, zEnd: sanctuaryStepFrontZ + 0.15f);

            // =========================================================================
            // 2. 对称双列礼拜木长椅阵列（7排×左右2列=14张，挂载方案1预置六块断木与方案1A落稳保留静态残骸组件）
            // =========================================================================
            Transform pewsRoot = CreateChildGroup(interiorGrp, "北教堂中殿_双列礼拜木长椅组");
            float[] pewRowZs = { 7.8f, 13.8f, 19.8f, 25.8f, 31.8f, 37.8f, 43.8f };
            const float pewCenterAbsX = 6.35f;
            const float targetPewWidth = 3.72f;

            for (int r = 0; r < pewRowZs.Length; r++)
            {
                float pz = pewRowZs[r];
                foreach (int side in new[] { -1, 1 })
                {
                    string sideTag = side < 0 ? "左" : "右";
                    string pewName = $"中殿礼拜木长椅_{sideTag}_{r + 1}";

                    // 天窗破口下方（左第5排Z=31.8）与右第3排（Z=19.8）带轻微受潮移位斜角，保持整体双列庄严序列同时增添古旧真实感
                    float yawOffset = (side < 0 && r == 4) ? -8.5f : ((side > 0 && r == 2) ? 4.2f : ((r % 2 == 0 ? 0.6f : -0.6f) * side));
                    float xShift = (side < 0 && r == 4) ? -0.22f : 0f;

                    GameObject pewInst = null;
                    if (existingPewTemplate != null)
                    {
                        pewInst = Object.Instantiate(existingPewTemplate, pewsRoot);
                        pewInst.name = pewName;
                        pewInst.SetActive(true);
                        pewInst.transform.localPosition = Vector3.zero;
                        pewInst.transform.localRotation = Quaternion.identity;
                        pewInst.transform.localScale = Vector3.one;

                        if (TryComputeBoundsInNaveLocal(nave, pewInst, out Bounds rawB) && rawB.size.x > 0.05f && rawB.size.z > 0.05f)
                        {
                            // 自动识别模板排椅的长轴方向，统一旋转为横向朝北（面向+Z高祭坛）
                            bool zIsLong = rawB.size.z > rawB.size.x;
                            pewInst.transform.localRotation = Quaternion.Euler(0f, (zIsLong ? 90f : 0f) + yawOffset, 0f);
                            if (TryComputeBoundsInNaveLocal(nave, pewInst, out Bounds rotB) && rotB.size.x > 0.1f)
                            {
                                float widthScale = Mathf.Clamp(targetPewWidth / rotB.size.x, 0.85f, 1.32f);
                                pewInst.transform.localScale = new Vector3(widthScale, 1.04f, 1.04f);
                            }
                        }
                    }
                    else
                    {
                        pewInst = InstantiateCathedralLocalPrefab(
                            TSMF + "Furniture/L_Bench_Grp.prefab",
                            pewsRoot,
                            pewName,
                            Vector3.zero,
                            Quaternion.Euler(0f, yawOffset, 0f),
                            new Vector3(1.55f, 1.15f, 1.15f));
                    }

                    if (pewInst != null)
                    {
                        foreach (MeshRenderer mr in pewInst.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            Material[] mats = mr.sharedMaterials;
                            for (int m = 0; m < mats.Length; m++)
                            {
                                mats[m] = pewOakMat;
                            }
                            mr.sharedMaterials = mats;
                        }

                        if (TryComputeBoundsInNaveLocal(nave, pewInst, out Bounds alignedB))
                        {
                            Vector3 targetCenter = new Vector3(side * pewCenterAbsX + xShift, 0f, pz);
                            pewInst.transform.localPosition += new Vector3(
                                targetCenter.x - alignedB.center.x,
                                0.005f - alignedB.min.y,
                                targetCenter.z - alignedB.center.z);
                        }
                        EnsureMaterialsAndCollider(pewInst, true);
                        AttachBreakableCathedralPewRig(
                            pewInst,
                            pewOakMat,
                            pewSplinterMat,
                            pewStanchionMesh,
                            pewBackrestLeftMesh,
                            pewBackrestRightMesh,
                            pewSeatLeftMesh,
                            pewSeatRightMesh);
                    }
                }
            }

            // 为侧廊既有激活状态的单张哥特实木排椅同步挂载相同的方案1+1A可打碎预置断木结构，保持教堂内全部木长椅交互一致
            for (int i = 0; i < sideAislePews.Count; i++)
            {
                GameObject sidePew = sideAislePews[i];
                if (sidePew == null || !sidePew.activeInHierarchy)
                {
                    continue;
                }
                if (TryComputeBoundsInNaveLocal(nave, sidePew, out Bounds sb) && Mathf.Max(sb.size.x, sb.size.z) <= 6.5f)
                {
                    EnsureMaterialsAndCollider(sidePew, true);
                    AttachBreakableCathedralPewRig(
                        sidePew,
                        pewOakMat,
                        pewSplinterMat,
                        pewStanchionMesh,
                        pewBackrestLeftMesh,
                        pewBackrestRightMesh,
                        pewSeatLeftMesh,
                        pewSeatRightMesh);
                }
            }

            // 在左侧天窗破口旁受潮斜移的第5排长椅脚边散落两根折断古橡木板条（仅装饰，无碰撞）
            for (int wb = 0; wb < 2; wb++)
            {
                GameObject plank = InstantiateCathedralLocalPrefab(
                    TSMF + "Basic/A_Beam_04.prefab",
                    pewsRoot,
                    $"中殿破口长椅旁散落断木条_{wb + 1}",
                    new Vector3(-5.35f - wb * 1.45f, 0.05f, 30.35f + wb * 2.55f),
                    Quaternion.Euler(0f, wb == 0 ? 28f : -46f, 0f),
                    new Vector3(0.32f, 0.22f, 0.42f));
                if (plank != null)
                {
                    foreach (Collider col in plank.GetComponentsInChildren<Collider>(true))
                    {
                        Object.DestroyImmediate(col);
                    }
                    foreach (MeshRenderer mr in plank.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = pewOakMat;
                    }
                }
            }

            // =========================================================================
            // 3. 两侧柱列与圣坛前立式多枝锻铁烛台、融蜡白烛群及暖金柱脚补光
            // =========================================================================
            Transform candleGrp = CreateChildGroup(interiorGrp, "北教堂中殿_立式锻铁烛台与白烛群");
            (float cx, float cz, bool addLight)[] candelabraSpots =
            {
                (-9.25f,  8.6f, true),  ( 9.25f,  8.6f, true),
                (-9.25f, 17.8f, false), ( 9.25f, 17.8f, false),
                (-9.25f, 27.2f, true),  ( 9.25f, 27.2f, true),
                (-9.25f, 36.6f, false), ( 9.25f, 36.6f, false),
                (-9.25f, 46.0f, true),  ( 9.25f, 46.0f, true),
                (-5.05f, 52.2f, true),  ( 5.05f, 52.2f, true)
            };

            for (int c = 0; c < candelabraSpots.Length; c++)
            {
                var sp = candelabraSpots[c];
                GameObject stand = InstantiateCathedralLocalPrefab(
                    DFE + "Props/SM_candelabra.prefab",
                    candleGrp,
                    $"中殿立式锻铁多枝烛台_{c + 1}",
                    new Vector3(sp.cx, 0.01f, sp.cz),
                    Quaternion.Euler(0f, sp.cx < 0f ? 90f : -90f, 0f),
                    Vector3.one * 1.38f);
                if (stand != null && TryComputeBoundsInNaveLocal(nave, stand, out Bounds cb))
                {
                    stand.transform.localPosition += new Vector3(0f, 0.008f - cb.min.y, 0f);
                }

                string waxClusterPath = DFE + ((c % 2 == 0) ? "Props/SM_candle_set_01.prefab" : "Props/SM_candle_set_02.prefab");
                GameObject wax = InstantiateCathedralLocalPrefab(
                    waxClusterPath,
                    candleGrp,
                    $"中殿烛台底座融蜡白烛群_{c + 1}",
                    new Vector3(sp.cx + (sp.cx < 0f ? 0.34f : -0.34f), 0.01f, sp.cz + 0.22f),
                    Quaternion.Euler(0f, c * 53f, 0f),
                    Vector3.one * 1.15f);
                if (wax != null && TryComputeBoundsInNaveLocal(nave, wax, out Bounds wb))
                {
                    wax.transform.localPosition += new Vector3(0f, 0.006f - wb.min.y, 0f);
                }

                if (sp.addLight)
                {
                    Vector3 lightWorld = nave.TransformPoint(new Vector3(sp.cx * 0.94f, 2.05f, sp.cz));
                    CreateWarmPointLight(
                        candleGrp,
                        $"中殿立式烛台暖金辉光_{c + 1}",
                        lightWorld,
                        range: 9.6f,
                        intensity: 1.38f,
                        color: new Color(1.0f, 0.74f, 0.38f));
                }
            }

            // =========================================================================
            // 4. 悬挂于哥特式石牛腿锤梁悬架正下方的锻铁环形吊灯（含锻铁抱梁铁箍、节环悬链与左破口残梁斜挂吊灯）及两侧拱廊残破垂旗
            // =========================================================================
            Transform upperDecorGrp = CreateChildGroup(interiorGrp, "北教堂中殿_高空锻铁环形吊灯与残破垂旗");
            Material ironMat = GetOrCreateCathedralDarkBannerOrIronMaterial(wroughtIron: true);
            Material bannerMat = GetOrCreateCathedralDarkBannerOrIronMaterial(wroughtIron: false);

            // 每盏吊灯严格对准上方主横肋哥特锤梁轴线（Z=11.07完整锤梁、Z=30.21左侧下倾6.5度残断锤梁、Z=49.36圣坛前完整锤梁），确保悬吊铁链100%实打实接入木悬梁抱箍
            (Vector3 localPos, Vector3 tiltEuler, Vector3 beamAnchorLocal, float beamRollDeg, bool lit, string tag)[] chandeliers =
            {
                (new Vector3(-5.15f, 13.85f, 11.07f), Vector3.zero,                new Vector3(-5.15f, 19.85f, 11.07f),  0.0f, false, "前跨左"),
                (new Vector3( 5.15f, 13.85f, 11.07f), Vector3.zero,                new Vector3( 5.15f, 19.85f, 11.07f),  0.0f, false, "前跨右"),
                (new Vector3(-5.25f, 14.35f, 30.21f), new Vector3(14f, 22f, -16f), new Vector3(-5.25f, 19.12f, 30.21f), -6.5f, false, "破口斜挂残灯"),
                (new Vector3(-5.15f, 13.85f, 49.36f), Vector3.zero,                new Vector3(-5.15f, 19.85f, 49.36f),  0.0f, true,  "圣坛前左"),
                (new Vector3( 5.15f, 13.85f, 49.36f), Vector3.zero,                new Vector3( 5.15f, 19.85f, 49.36f),  0.0f, true,  "圣坛前右")
            };

            for (int chIdx = 0; chIdx < chandeliers.Length; chIdx++)
            {
                var chSpec = chandeliers[chIdx];
                // 先以无倾斜姿态实测吊灯预制体自身顶冠高度，再施加旋转，从而精确求出倾斜或直立吊灯顶冠吊环的局部三维坐标
                GameObject chand = InstantiateCathedralLocalPrefab(
                    DFE + "Props/SM_chandelier_01.prefab",
                    upperDecorGrp,
                    $"高空锻铁环形吊灯_{chSpec.tag}",
                    chSpec.localPos,
                    Quaternion.identity,
                    Vector3.one * 1.48f);

                float unrotatedTopDeltaY = 1.42f;
                if (chand != null && TryComputeBoundsInNaveLocal(nave, chand, out Bounds uprightB))
                {
                    unrotatedTopDeltaY = Mathf.Max(0.45f, (uprightB.max.y - chSpec.localPos.y) - 0.10f);
                }

                Quaternion chandRot = Quaternion.Euler(chSpec.tiltEuler);
                if (chand != null)
                {
                    chand.transform.localRotation = chandRot;
                }

                Vector3 crownAttachLocal = chSpec.localPos + chandRot * new Vector3(0f, unrotatedTopDeltaY, 0f);

                // 在上方哥特锤梁对应锚点处套设三维锻铁抱梁铁箍与下垂吊耳（严密包裹0.46m×0.44m木锤梁断面）
                GameObject strap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strap.name = $"锻铁锤梁抱箍_{chSpec.tag}";
                strap.transform.SetParent(upperDecorGrp, false);
                strap.transform.localPosition = chSpec.beamAnchorLocal;
                strap.transform.localRotation = Quaternion.Euler(0f, 0f, chSpec.beamRollDeg);
                strap.transform.localScale = new Vector3(0.24f, 0.64f, 0.54f);
                Collider strapCol = strap.GetComponent<Collider>();
                if (strapCol != null)
                {
                    Object.DestroyImmediate(strapCol);
                }
                MeshRenderer strapMr = strap.GetComponent<MeshRenderer>();
                if (strapMr != null)
                {
                    strapMr.sharedMaterial = ironMat;
                }

                Vector3 clevisBottomLocal = chSpec.beamAnchorLocal + new Vector3(0f, -0.26f, 0f);
                GameObject clevis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                clevis.name = $"锻铁锤梁吊耳_{chSpec.tag}";
                clevis.transform.SetParent(upperDecorGrp, false);
                clevis.transform.localPosition = clevisBottomLocal;
                clevis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                clevis.transform.localScale = new Vector3(0.20f, 0.08f, 0.20f);
                Collider clevisCol = clevis.GetComponent<Collider>();
                if (clevisCol != null)
                {
                    Object.DestroyImmediate(clevisCol);
                }
                MeshRenderer clevisMr = clevis.GetComponent<MeshRenderer>();
                if (clevisMr != null)
                {
                    clevisMr.sharedMaterial = ironMat;
                }

                // 点对点精确连接吊灯顶冠与上方哥特锤梁锻铁吊耳（两端各深入插接0.10m，杜绝任何悬空断缝）
                Vector3 rodStart = crownAttachLocal - (clevisBottomLocal - crownAttachLocal).normalized * 0.10f;
                Vector3 rodEnd = clevisBottomLocal + (clevisBottomLocal - crownAttachLocal).normalized * 0.14f;
                Vector3 rodVec = rodEnd - rodStart;
                float rodLen = Mathf.Max(0.5f, rodVec.magnitude);
                Vector3 rodDir = rodVec / rodLen;

                GameObject rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rod.name = $"锻铁吊灯悬链杆_{chSpec.tag}";
                rod.transform.SetParent(upperDecorGrp, false);
                rod.transform.localPosition = (rodStart + rodEnd) * 0.5f;
                rod.transform.localRotation = Quaternion.FromToRotation(Vector3.up, rodDir);
                rod.transform.localScale = new Vector3(0.072f, rodLen * 0.5f, 0.072f);
                Collider rodCol = rod.GetComponent<Collider>();
                if (rodCol != null)
                {
                    Object.DestroyImmediate(rodCol);
                }
                MeshRenderer rodMr = rod.GetComponent<MeshRenderer>();
                if (rodMr != null)
                {
                    rodMr.sharedMaterial = ironMat;
                }

                // 沿悬吊铁杆每隔约1.25m布置一处锻铁节环套箍，增强近景仰视时的哥特铁艺细节层次
                int knotCount = Mathf.Clamp(Mathf.FloorToInt(rodLen / 1.25f), 2, 5);
                for (int k = 1; k <= knotCount; k++)
                {
                    float kt = k / (float)(knotCount + 1);
                    GameObject knot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    knot.name = $"锻铁悬链节环_{chSpec.tag}_{k}";
                    knot.transform.SetParent(upperDecorGrp, false);
                    knot.transform.localPosition = Vector3.Lerp(crownAttachLocal, clevisBottomLocal, kt);
                    knot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, rodDir);
                    knot.transform.localScale = new Vector3(0.145f, 0.055f, 0.145f);
                    Collider knotCol = knot.GetComponent<Collider>();
                    if (knotCol != null)
                    {
                        Object.DestroyImmediate(knotCol);
                    }
                    MeshRenderer knotMr = knot.GetComponent<MeshRenderer>();
                    if (knotMr != null)
                    {
                        knotMr.sharedMaterial = ironMat;
                    }
                }

                if (chSpec.lit)
                {
                    CreateWarmPointLight(
                        upperDecorGrp,
                        $"高空锻铁吊灯烛火微光_{chSpec.tag}",
                        nave.TransformPoint(chSpec.localPos + new Vector3(0f, -0.25f, 0f)),
                        range: 13.5f,
                        intensity: 1.15f,
                        color: new Color(1.0f, 0.76f, 0.44f));
                }
            }

            float[] bannerZs = { 15.85f, 25.40f, 44.60f };
            for (int bz = 0; bz < bannerZs.Length; bz++)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    CreateCathedralTatteredHangingBanner(
                        upperDecorGrp,
                        $"高侧廊残破仪式垂旗_{(side < 0 ? "左" : "右")}_{bz + 1}",
                        $"NorthCathedral_Banner_{(side < 0 ? "L" : "R")}_{bz}",
                        new Vector3(side * 10.32f, 16.55f, bannerZs[bz]),
                        Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f),
                        bannerMat,
                        ironMat,
                        seed: 6301 + bz * 41 + (side < 0 ? 7 : 19));
                }
            }

            // =========================================================================
            // 5. 北端三圣像哥特高祭坛（五级红毯石阶 + 左右宝瓶石栏副圣像高台 + 圣徒/王者副石像 + 双青铜余烬火盆与祭坛烛群）
            // =========================================================================
            BuildCathedralOptionA2TripleStatueHighAltar(nave, interiorGrp, sanctuaryStepFrontZ, existingAltarFrontZ);
        }

        /// <summary>
        /// 构建北教堂中殿零碰撞破损暗红仪式长毯网格：使用连续微褶皱布面配合512×2048逐像素毛须Alpha裁剪贴图，
        /// 彻底根除网格删面造成的90度直角锯齿截断，并在天窗浅水洼及南入口呈现自然圆润腐烂毛边与厚重织锦质感。
        /// </summary>
        private static GameObject BuildCathedralTatteredCrimsonRunner(Transform parent, float zStart, float zEnd, bool forceRegenerateTextures = false)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_NorthCathedral_TatteredCrimsonRunner";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            PopulateCathedralTatteredCrimsonRunnerMesh(mesh, zStart, zEnd);

            var go = new GameObject("北教堂中殿_破损暗红灰仪式长毯");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateCathedralNaveTatteredRunnerMaterial(zStart, zEnd, forceRegenerateTextures);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        /// <summary>填充北教堂中殿破损红毯的连续微褶皱网格顶点与全长归一化UV，仅剔除完全远离可见边缘的纯透明空洞三角面。</summary>
        private static void PopulateCathedralTatteredCrimsonRunnerMesh(Mesh mesh, float zStart, float zEnd)
        {
            if (mesh == null) return;
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;

            const float halfWidth = 1.84f;
            const int xCols = 36;
            int zRows = Mathf.Max(140, Mathf.RoundToInt((zEnd - zStart) / 0.24f));

            var verts = new List<Vector3>((xCols + 1) * (zRows + 1));
            var norms = new List<Vector3>((xCols + 1) * (zRows + 1));
            var uvs = new List<Vector2>((xCols + 1) * (zRows + 1));
            var tris = new List<int>(xCols * zRows * 6);
            var margins = new float[(xCols + 1) * (zRows + 1)];

            for (int iz = 0; iz <= zRows; iz++)
            {
                float tz = iz / (float)zRows;
                float lz = Mathf.Lerp(zStart, zEnd, tz);
                for (int ix = 0; ix <= xCols; ix++)
                {
                    float tx = ix / (float)xCols;
                    float px = Mathf.Lerp(-halfWidth, halfWidth, tx);
                    float margin = EvaluateCathedralNaveRunnerSignedMargin(px, lz, zStart, zEnd);
                    margins[iz * (xCols + 1) + ix] = margin;

                    float settle = Smoothstep(-0.02f, 0.14f, margin);
                    float wrinkle = (CliffValueNoise2D(px * 1.8f, lz * 1.1f, 523) - 0.5f) * 0.0045f
                                  + Mathf.Sin(lz * 2.4f + px * 1.9f) * 0.0018f;
                    float py = Mathf.Lerp(0.009f, 0.015f + wrinkle, settle);

                    verts.Add(new Vector3(px, py, lz));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(tx, tz));
                }
            }

            int stride = xCols + 1;
            for (int iz = 0; iz < zRows; iz++)
            {
                for (int ix = 0; ix < xCols; ix++)
                {
                    int i00 = iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;

                    if (margins[i00] < -0.18f && margins[i10] < -0.18f && margins[i01] < -0.18f && margins[i11] < -0.18f)
                    {
                        continue;
                    }

                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        /// <summary>
        /// 在北教堂高侧廊拱券旁构建双面渲染的残破哥特仪式垂旗（含锻铁横挂杆与底部燕尾撕裂破布网格，无碰撞体）。
        /// </summary>
        private static GameObject CreateCathedralTatteredHangingBanner(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 topLocalPos,
            Quaternion localRot,
            Material clothMat,
            Material ironMat,
            int seed)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            const float halfW = 0.68f;
            const float fullDrop = 5.35f;
            const int cols = 8;
            const int rows = 18;
            var verts = new List<Vector3>((cols + 1) * (rows + 1));
            var norms = new List<Vector3>((cols + 1) * (rows + 1));
            var uvs = new List<Vector2>((cols + 1) * (rows + 1));
            var tris = new List<int>(cols * rows * 6);

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float x = Mathf.Lerp(-halfW, halfW, u);
                    // 底部不对称燕尾撕裂与风化缺口
                    float notch = 1f - 0.34f * (1f - Mathf.Abs(u - 0.5f) * 2f)
                                + (CliffValueNoise2D(u * 4.2f, seed * 0.13f, seed) - 0.5f) * 0.22f;
                    float y = -v * fullDrop * Mathf.Clamp(notch, 0.52f, 1.06f);
                    float foldZ = Mathf.Sin(u * Mathf.PI * 3.0f + v * 2.2f) * (0.045f + v * 0.055f);
                    verts.Add(new Vector3(x, y, foldZ));
                    norms.Add(Vector3.forward);
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float n = CliffValueNoise2D(c * 0.7f, r * 0.55f, seed + 71);
                    if (r >= rows - 3 && n > 0.72f)
                    {
                        continue;
                    }
                    int i00 = r * stride + c;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.localPosition = topLocalPos;
            rootGo.transform.localRotation = localRot;
            rootGo.transform.localScale = Vector3.one;

            rootGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = clothMat;

            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bar.name = "垂旗锻铁横杆";
            bar.transform.SetParent(rootGo.transform, false);
            bar.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            bar.transform.localScale = new Vector3(0.05f, halfW + 0.14f, 0.05f);
            Collider barCol = bar.GetComponent<Collider>();
            if (barCol != null)
            {
                Object.DestroyImmediate(barCol);
            }
            MeshRenderer barMr = bar.GetComponent<MeshRenderer>();
            if (barMr != null)
            {
                barMr.sharedMaterial = ironMat;
            }

            return rootGo;
        }

        /// <summary>
        /// 构建北教堂北端方案A2的三圣像哥特高祭坛：在保留既有中央神龛圣像的基础上，向前衔接铺有暗红地毯的五级宽石阶，
        /// 向左右扩展带宝瓶石雕栏杆（SM_Banister_01a）的副圣像高台、圣徒石像（SM_statue_saint_01）、王者石像（SM_statue_king）、双侧青铜余烬火盆与祭坛暖金烛群。
        /// </summary>
        private static void BuildCathedralOptionA2TripleStatueHighAltar(
            Transform nave,
            Transform interiorGrp,
            float stepFrontZ,
            float altarFrontZ)
        {
            Transform altarGrp = CreateChildGroup(interiorGrp, "北教堂中殿_三圣像哥特高祭坛与宝瓶石栏");
            Transform stoneSubGrp = CreateChildGroup(altarGrp, "高祭坛石砌副台与双副圣像组");

            // 1. 构建一体式五级中央祭坛宽石阶（含踏步暗红礼仪地毯层）与左右对称石砌副圣像台基网格
            Directory.CreateDirectory(GeneratedMeshDir);
            const string meshAssetName = "CoA_NorthCathedral_OptionA2HighAltarPodium";
            string meshPath = GeneratedMeshDir + "/" + meshAssetName + ".asset";
            Mesh podiumMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (podiumMesh == null)
            {
                podiumMesh = new Mesh { name = meshAssetName };
                AssetDatabase.CreateAsset(podiumMesh, meshPath);
            }
            podiumMesh.Clear();
            podiumMesh.indexFormat = IndexFormat.UInt32;
            podiumMesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisStone = new List<int>();
            var trisCarpet = new List<int>();

            const int steps = 5;
            const float stepTotalH = 0.92f;
            const float stairHalfW = 4.15f;
            const float carpetHalfW = 1.78f;
            float stairDepth = Mathf.Max(2.2f, altarFrontZ - stepFrontZ + 0.35f);
            float treadRun = stairDepth / steps;
            float riserH = stepTotalH / steps;

            for (int s = 0; s < steps; s++)
            {
                float z0 = stepFrontZ + s * treadRun;
                float z1 = stepFrontZ + (s + 1) * treadRun + 0.04f;
                float yTop = (s + 1) * riserH;
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisStone,
                    new Vector3(0f, yTop * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity,
                    new Vector3(stairHalfW * 2f, yTop, z1 - z0),
                    0.32f);

                // 石阶中央暗红仪式阶毯（踏面+踢面紧贴包裹）
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisCarpet,
                    new Vector3(0f, yTop + 0.008f, (z0 + z1 - 0.04f) * 0.5f),
                    Quaternion.identity,
                    new Vector3(carpetHalfW * 2f, 0.016f, treadRun + 0.02f),
                    0.26f);
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisCarpet,
                    new Vector3(0f, yTop - riserH * 0.5f, z0 - 0.008f),
                    Quaternion.identity,
                    new Vector3(carpetHalfW * 2f, riserH + 0.016f, 0.016f),
                    0.26f);
            }

            // 石阶左右两侧厚实石砌护阶望柱耳墙
            foreach (int side in new[] { -1, 1 })
            {
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisStone,
                    new Vector3(side * (stairHalfW + 0.28f), stepTotalH * 0.56f, stepFrontZ + stairDepth * 0.5f),
                    Quaternion.identity,
                    new Vector3(0.56f, stepTotalH * 1.12f, stairDepth + 0.16f),
                    0.32f);
            }

            // 左右两侧副圣像高台（|X|∈[4.45, 10.35], Z∈[altarFrontZ-0.35, altarFrontZ+5.35], 顶高1.28m）与雕花圣像方座
            const float wingPodiumH = 1.28f;
            float wingFrontZ = altarFrontZ - 0.35f;
            float wingBackZ = Mathf.Min(66.4f, altarFrontZ + 5.25f);
            float wingMidZ = (wingFrontZ + wingBackZ) * 0.5f;
            float wingDepth = wingBackZ - wingFrontZ;

            foreach (int side in new[] { -1, 1 })
            {
                float wingMidX = side * 7.40f;
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisStone,
                    new Vector3(wingMidX, wingPodiumH * 0.5f, wingMidZ),
                    Quaternion.identity,
                    new Vector3(5.90f, wingPodiumH, wingDepth),
                    0.30f);
                // 副台顶部外挑压顶石线脚
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisStone,
                    new Vector3(wingMidX, wingPodiumH + 0.07f, wingMidZ),
                    Quaternion.identity,
                    new Vector3(6.08f, 0.14f, wingDepth + 0.18f),
                    0.30f);
                // 副圣像八角/双阶石雕基座
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisStone,
                    new Vector3(side * 7.35f, wingPodiumH + 0.34f, wingFrontZ + wingDepth * 0.58f),
                    Quaternion.identity,
                    new Vector3(2.05f, 0.42f, 2.05f),
                    0.34f);
            }

            podiumMesh.SetVertices(verts);
            podiumMesh.SetNormals(norms);
            podiumMesh.SetUVs(0, uvs);
            podiumMesh.SetTriangles(trisStone, 0);
            podiumMesh.SetTriangles(trisCarpet, 1);
            podiumMesh.RecalculateTangents();
            podiumMesh.RecalculateBounds();
            EditorUtility.SetDirty(podiumMesh);

            var podiumGo = new GameObject("高祭坛五级红毯石阶与双翼副圣像台基");
            podiumGo.transform.SetParent(altarGrp, false);
            podiumGo.transform.localPosition = Vector3.zero;
            podiumGo.transform.localRotation = Quaternion.identity;
            podiumGo.transform.localScale = Vector3.one;
            podiumGo.AddComponent<MeshFilter>().sharedMesh = podiumMesh;
            var podiumMr = podiumGo.AddComponent<MeshRenderer>();
            podiumMr.sharedMaterials = new[]
            {
                GetOrCreateGothicAshlarStoneMaterial(),
                GetOrCreateCathedralCrimsonRunnerMaterial()
            };
            podiumGo.AddComponent<MeshCollider>().sharedMesh = podiumMesh;

            // 中央五级石阶平顺行走斜坡碰撞体，保证玩家与首领踏上祭坛台阶无卡顿
            var rampGo = new GameObject("高祭坛中央五级石阶平顺行走斜坡");
            rampGo.transform.SetParent(altarGrp, false);
            rampGo.transform.localPosition = new Vector3(0f, stepTotalH * 0.5f, stepFrontZ + stairDepth * 0.5f);
            float rampAngle = -Mathf.Atan2(stepTotalH, stairDepth) * Mathf.Rad2Deg;
            rampGo.transform.localRotation = Quaternion.Euler(rampAngle, 0f, 0f);
            var rampCol = rampGo.AddComponent<BoxCollider>();
            rampCol.size = new Vector3(stairHalfW * 2f, 0.14f, Mathf.Sqrt(stairDepth * stairDepth + stepTotalH * stepTotalH));

            // 2. 左右副圣像台前沿哥特宝瓶石雕栏杆（SM_Banister_01a + 两端望柱墩SM_Banister_Block_02a）及左右副圣像
            foreach (int side in new[] { -1, 1 })
            {
                string sideLabel = side < 0 ? "左" : "右";
                float railY = wingPodiumH + 0.14f;
                float[] railXs = { side * 5.85f, side * 8.85f };
                for (int rx = 0; rx < railXs.Length; rx++)
                {
                    GameObject rail = InstantiateCathedralLocalPrefab(
                        GE + "SM_Banister_01a.prefab",
                        stoneSubGrp,
                        $"高祭坛{sideLabel}翼宝瓶石栏_{rx + 1}",
                        new Vector3(railXs[rx], railY, wingFrontZ + 0.18f),
                        Quaternion.identity,
                        new Vector3(0.78f, 0.90f, 0.88f));
                    if (rail != null && TryComputeBoundsInNaveLocal(nave, rail, out Bounds rb))
                    {
                        bool zLong = rb.size.z > rb.size.x;
                        if (zLong)
                        {
                            rail.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                            TryComputeBoundsInNaveLocal(nave, rail, out rb);
                        }
                        rail.transform.localPosition += new Vector3(railXs[rx] - rb.center.x, railY - rb.min.y, (wingFrontZ + 0.18f) - rb.center.z);
                    }
                }

                float[] postXs = { side * 4.58f, side * 10.18f };
                for (int px = 0; px < postXs.Length; px++)
                {
                    GameObject post = InstantiateCathedralLocalPrefab(
                        GE + "SM_Banister_Block_02a.prefab",
                        stoneSubGrp,
                        $"高祭坛{sideLabel}翼石栏望柱_{px + 1}",
                        new Vector3(postXs[px], railY, wingFrontZ + 0.18f),
                        Quaternion.identity,
                        Vector3.one * 0.90f);
                    if (post != null && TryComputeBoundsInNaveLocal(nave, post, out Bounds pb))
                    {
                        post.transform.localPosition += new Vector3(postXs[px] - pb.center.x, railY - pb.min.y, (wingFrontZ + 0.18f) - pb.center.z);
                    }
                }

                // 左翼圣徒石像（SM_statue_saint_01）与右翼王者石像（SM_statue_king），均面向-Z中殿入口，等比缩放至3.7m庄严高度
                string statuePath = side < 0 ? (DFE + "Props/SM_statue_saint_01.prefab") : (DFE + "Props/SM_statue_king.prefab");
                Vector3 pedestalTop = new Vector3(side * 7.35f, wingPodiumH + 0.55f, wingFrontZ + wingDepth * 0.58f);
                GameObject statue = InstantiateCathedralLocalPrefab(
                    statuePath,
                    stoneSubGrp,
                    $"高祭坛{sideLabel}翼哥特石雕圣像",
                    pedestalTop,
                    Quaternion.Euler(0f, 180f, 0f),
                    Vector3.one);
                if (statue != null && TryComputeBoundsInNaveLocal(nave, statue, out Bounds sb0) && sb0.size.y > 0.2f)
                {
                    float sFactor = 3.68f / sb0.size.y;
                    statue.transform.localScale = Vector3.one * sFactor;
                    if (TryComputeBoundsInNaveLocal(nave, statue, out Bounds sb1))
                    {
                        statue.transform.localPosition += new Vector3(pedestalTop.x - sb1.center.x, pedestalTop.y - sb1.min.y, pedestalTop.z - sb1.center.z);
                    }
                }
            }

            // 将副圣像台宝瓶栏杆与双侧石像统一为北教堂同海拔冷灰风化石雕质感
            EnsureMaterialsAndCollider(stoneSubGrp.gameObject, true);
            ApplyElevationWeatheringToHierarchy(stoneSubGrp.gameObject, "NorthCathedralAltarStone", SummitPlateauY + 1.81f);

            // 3. 中央高祭坛两侧青铜余烬火盆（prefab_goblet_fire）与密集祭坛白烛群、暖金圣殿背光
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 brazierBase = new Vector3(side * 3.35f, stepTotalH, altarFrontZ + 0.42f);
                GameObject sockle = InstantiateCathedralLocalPrefab(
                    GY + "Prefabs/Props/prefab_sockle.prefab",
                    altarGrp,
                    $"高祭坛青铜火盆石底座_{(side < 0 ? "左" : "右")}",
                    brazierBase,
                    Quaternion.identity,
                    new Vector3(0.76f, 0.72f, 0.76f));
                float fireY = stepTotalH + 0.78f;
                if (sockle != null && TryComputeBoundsInNaveLocal(nave, sockle, out Bounds skB))
                {
                    sockle.transform.localPosition += new Vector3(brazierBase.x - skB.center.x, brazierBase.y - skB.min.y, brazierBase.z - skB.center.z);
                    if (TryComputeBoundsInNaveLocal(nave, sockle, out Bounds skB2))
                    {
                        fireY = skB2.max.y - 0.02f;
                    }
                }

                GameObject goblet = InstantiateCathedralLocalPrefab(
                    GY + "Prefabs/Props/prefab_goblet_fire.prefab",
                    altarGrp,
                    $"高祭坛青铜余烬火盆_{(side < 0 ? "左" : "右")}",
                    new Vector3(brazierBase.x, fireY, brazierBase.z),
                    Quaternion.identity,
                    Vector3.one * 0.96f);
                if (goblet != null && TryComputeBoundsInNaveLocal(nave, goblet, out Bounds gb))
                {
                    goblet.transform.localPosition += new Vector3(brazierBase.x - gb.center.x, fireY - gb.min.y, brazierBase.z - gb.center.z);
                }

                InstantiateCathedralLocalPrefab(
                    GY + "Prefabs/Props/prefab_altar_candle_candles_01.prefab",
                    altarGrp,
                    $"高祭坛多烛群_{(side < 0 ? "左" : "右")}",
                    new Vector3(side * 2.15f, stepTotalH + 0.02f, altarFrontZ + 0.35f),
                    Quaternion.Euler(0f, side < 0 ? 15f : -15f, 0f),
                    Vector3.one * 1.25f);

                InstantiateCathedralLocalPrefab(
                    DFE + "Props/SM_candle_set_03.prefab",
                    altarGrp,
                    $"高祭坛副圣像前烛群_{(side < 0 ? "左" : "右")}",
                    new Vector3(side * 7.35f, wingPodiumH + 0.15f, wingFrontZ + 0.95f),
                    Quaternion.identity,
                    Vector3.one * 1.25f);

                CreateWarmPointLight(
                    altarGrp,
                    $"高祭坛火盆与副圣像暖金辉光_{(side < 0 ? "左" : "右")}",
                    nave.TransformPoint(new Vector3(side * 6.85f, 3.65f, altarFrontZ + 0.35f)),
                    range: 14.5f,
                    intensity: 2.35f,
                    color: new Color(1.0f, 0.76f, 0.44f));
            }

            CreateWarmPointLight(
                altarGrp,
                "高祭坛中央主圣像暖金洗墙光",
                nave.TransformPoint(new Vector3(0f, 4.45f, altarFrontZ + 1.65f)),
                range: 15.0f,
                intensity: 2.10f,
                color: new Color(1.0f, 0.75f, 0.40f));
        }

        /// <summary>
        /// 在北教堂石墙与三维斜坡石瓦屋面的物理碰撞体全部就绪后，沿破口内外石墙、残断飞扶壁、下层侧廊石瓦屋面及左前矮钟塔表面逐点射线吸附生成攀爬暗枯藤网格。
        /// 每一节20cm藤茎均要求命中真实教堂石面或石瓦碰撞体并紧贴表面1cm以内延伸，遇到窗洞或破口边缘无实体支撑时立即收尖终止，从根源上杜绝任何枝条悬空。
        /// </summary>
        private static GameObject BuildCathedralWallHuggingVines(Transform nave, Transform schemeCGrp)
        {
            if (nave == null || schemeCGrp == null)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_NorthCathedral_WallHuggingVines";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;

            var cathColliders = new HashSet<Collider>(nave.GetComponentsInChildren<Collider>(false));
            if (cathColliders.Count == 0)
            {
                return null;
            }

            var verts = new List<Vector3>(4096);
            var norms = new List<Vector3>(4096);
            var uvs = new List<Vector2>(4096);
            var tris = new List<int>(12288);

            // 在北教堂局部坐标系下沿指定探测射线查找最近的教堂自身石墙或石瓦表面命中点
            bool TryProjectOntoCathedralSurface(
                Vector3 localProbeOrigin,
                Vector3 localProbeDir,
                float maxDist,
                out Vector3 hitLocalPos,
                out Vector3 hitLocalNormal)
            {
                hitLocalPos = Vector3.zero;
                hitLocalNormal = Vector3.up;

                Vector3 worldOrigin = nave.TransformPoint(localProbeOrigin);
                Vector3 worldDir = nave.TransformDirection(localProbeDir).normalized;
                RaycastHit[] hits = Physics.RaycastAll(worldOrigin, worldDir, maxDist, ~0, QueryTriggerInteraction.Ignore);
                if (hits == null || hits.Length == 0)
                {
                    return false;
                }

                float bestDist = float.MaxValue;
                bool found = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit h = hits[i];
                    if (h.collider == null || !cathColliders.Contains(h.collider))
                    {
                        continue;
                    }
                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        hitLocalPos = nave.InverseTransformPoint(h.point);
                        hitLocalNormal = nave.InverseTransformDirection(h.normal).normalized;
                        found = true;
                    }
                }
                return found;
            }

            // 将一条已验证完全贴合石面/瓦面的局部三维中心线挤出为6棱圆管藤茎网格
            void ExtrudeHuggingVineTube(List<Vector3> pts, List<Vector3> surfNormals, float baseRadius, float tipRadius)
            {
                int count = pts.Count;
                if (count < 3)
                {
                    return;
                }

                const int sides = 6;
                int baseVert = verts.Count;
                float accumLen = 0f;

                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)(count - 1);
                    if (i > 0)
                    {
                        accumLen += Vector3.Distance(pts[i - 1], pts[i]);
                    }

                    Vector3 tang;
                    if (i == 0)
                    {
                        tang = (pts[1] - pts[0]).normalized;
                    }
                    else if (i == count - 1)
                    {
                        tang = (pts[count - 1] - pts[count - 2]).normalized;
                    }
                    else
                    {
                        tang = (pts[i + 1] - pts[i - 1]).normalized;
                    }
                    if (tang.sqrMagnitude < 1e-5f)
                    {
                        tang = Vector3.up;
                    }

                    Vector3 nrm = surfNormals[i];
                    Vector3 sideAx = Vector3.Cross(nrm, tang);
                    if (sideAx.sqrMagnitude < 1e-5f)
                    {
                        sideAx = Vector3.Cross(Vector3.right, tang);
                    }
                    sideAx.Normalize();
                    Vector3 outAx = Vector3.Cross(tang, sideAx).normalized;

                    float rad = Mathf.Lerp(baseRadius, tipRadius, Mathf.Pow(t, 0.78f));
                    if (i == count - 1)
                    {
                        rad = Mathf.Min(rad, 0.005f);
                    }

                    // 藤茎中心仅浮出石面0.62倍半径（背面略微嵌入石缝），在任何掠射视角下均严密咬合墙体与石瓦
                    Vector3 ringCenter = pts[i] + nrm * (rad * 0.62f + 0.005f);
                    for (int s = 0; s <= sides; s++)
                    {
                        float ang = (s / (float)sides) * Mathf.PI * 2f;
                        // 朝墙方向轻微压扁为椭圆贴壁藤条断面，更加贴合砖石表面
                        float ca = Mathf.Cos(ang);
                        float sa = Mathf.Sin(ang) * 0.76f;
                        Vector3 radial = (sideAx * ca + outAx * sa).normalized;
                        Vector3 vPos = ringCenter + sideAx * (ca * rad) + outAx * (sa * rad);
                        verts.Add(vPos);
                        norms.Add(radial);
                        uvs.Add(new Vector2(s / (float)sides, accumLen * 1.35f));
                    }
                }

                int ringStride = sides + 1;
                for (int i = 0; i < count - 1; i++)
                {
                    int r0 = baseVert + i * ringStride;
                    int r1 = baseVert + (i + 1) * ringStride;
                    for (int s = 0; s < sides; s++)
                    {
                        int a = r0 + s;
                        int b = r0 + s + 1;
                        int c = r1 + s + 1;
                        int d = r1 + s;
                        tris.Add(a);
                        tris.Add(c);
                        tris.Add(b);
                        tris.Add(a);
                        tris.Add(d);
                        tris.Add(c);
                    }
                }
            }

            // 沿教堂真实碰撞表面步进追踪一根主藤及其贴壁分叉侧须；一旦前方无墙面或深度突变超过0.30m则立即收尖停止，绝不跨越空洞
            void TraceSurfaceVineRecursive(
                Vector3 startProbeOrigin,
                Vector3 initProbeDir,
                Vector3 initCrawlDir,
                int maxSteps,
                float stepMeters,
                float baseRadius,
                int seed,
                int depth)
            {
                if (!TryProjectOntoCathedralSurface(startProbeOrigin, initProbeDir, 2.20f, out Vector3 curPos, out Vector3 curNormal))
                {
                    return;
                }

                var pathPts = new List<Vector3>(maxSteps + 1) { curPos };
                var pathNormals = new List<Vector3>(maxSteps + 1) { curNormal };

                Vector3 crawlDir = Vector3.ProjectOnPlane(initCrawlDir, curNormal);
                if (crawlDir.sqrMagnitude < 1e-5f)
                {
                    crawlDir = Vector3.ProjectOnPlane(Vector3.up, curNormal);
                }
                crawlDir.Normalize();

                for (int step = 0; step < maxSteps; step++)
                {
                    Vector3 sideTangent = Vector3.Cross(curNormal, crawlDir).normalized;
                    float meander = (CliffValueNoise2D(step * 0.42f, seed * 0.17f, seed + 19) - 0.5f) * 0.72f;
                    Vector3 nextDir = Vector3.ProjectOnPlane(crawlDir + sideTangent * meander, curNormal).normalized;
                    if (nextDir.sqrMagnitude < 1e-5f)
                    {
                        break;
                    }

                    Vector3 candidateAhead = curPos + nextDir * stepMeters;
                    Vector3 rayStart = candidateAhead + curNormal * 0.34f;
                    if (!TryProjectOntoCathedralSurface(rayStart, -curNormal, 0.68f, out Vector3 nextPos, out Vector3 nextNormal))
                    {
                        break;
                    }

                    // 若相邻步落点距离过大或法线背离（说明跳到了远处另一层构件），立刻终止本根藤条以防止拉出悬空直线
                    if (Vector3.Distance(curPos, nextPos) > stepMeters * 1.65f || Vector3.Dot(curNormal, nextNormal) < 0.25f)
                    {
                        break;
                    }

                    pathPts.Add(nextPos);
                    pathNormals.Add(nextNormal);

                    // 在主藤与二级支藤中段按固定随机种子向两侧萌发紧贴同一石面的细小分叉卷须
                    if (depth < 2 && step >= 3 && step < maxSteps - 3 && (step % (depth == 0 ? 4 : 5) == (seed & 1)))
                    {
                        float branchSign = (StrataHash01(seed + step * 37) >= 0.5f) ? 1f : -1f;
                        Vector3 branchTangent = (nextDir * 0.68f + Vector3.Cross(nextNormal, nextDir).normalized * (branchSign * 0.73f)).normalized;
                        int childSteps = Mathf.Max(4, (maxSteps - step) * 3 / 5);
                        TraceSurfaceVineRecursive(
                            nextPos + nextNormal * 0.22f,
                            -nextNormal,
                            branchTangent,
                            childSteps,
                            stepMeters * 0.88f,
                            baseRadius * 0.58f,
                            seed * 31 + step * 17 + 7,
                            depth + 1);
                    }

                    crawlDir = Vector3.ProjectOnPlane(nextPos - curPos, nextNormal);
                    if (crawlDir.sqrMagnitude < 1e-5f)
                    {
                        crawlDir = Vector3.ProjectOnPlane(nextDir, nextNormal);
                    }
                    if (crawlDir.sqrMagnitude < 1e-5f)
                    {
                        break;
                    }
                    crawlDir.Normalize();
                    curPos = nextPos;
                    curNormal = nextNormal;
                }

                if (pathPts.Count >= 3)
                {
                    ExtrudeHuggingVineTube(pathPts, pathNormals, baseRadius, Mathf.Max(0.005f, baseRadius * 0.16f));
                }
            }

            // 1. 左侧中段侧廊石瓦斜坡屋面（|X|=12.0..17.4, Z=25.6..35.8, Y=10.3..14.4）：自外檐与第4飞扶壁脚紧贴石瓦向上匍匐攀爬至高侧窗破口墙基
            (Vector3 probe, Vector3 probeDir, Vector3 crawl, int steps, float rad, int seed)[] vineSeeds =
            {
                // 侧廊石瓦坡顶紧贴石瓦向右上（+X）爬向破口墙根的粗壮主藤群（完全贴合图2斜坡瓦顶，零腾空）
                (new Vector3(-17.20f, 11.40f, 26.15f), Vector3.down,  new Vector3( 0.88f,  0.42f,  0.20f), 32, 0.092f, 7101),
                (new Vector3(-17.05f, 11.50f, 27.25f), Vector3.down,  new Vector3( 0.86f,  0.44f,  0.24f), 32, 0.098f, 7113),
                (new Vector3(-16.85f, 11.65f, 28.25f), Vector3.down,  new Vector3( 0.90f,  0.42f, -0.14f), 30, 0.094f, 7127),
                (new Vector3(-16.55f, 11.85f, 29.00f), Vector3.down,  new Vector3( 0.85f,  0.43f, -0.26f), 28, 0.088f, 7133),
                (new Vector3(-15.40f, 12.65f, 27.65f), Vector3.down,  new Vector3( 0.84f,  0.40f,  0.34f), 24, 0.082f, 7139),
                (new Vector3(-14.35f, 13.35f, 26.65f), Vector3.down,  new Vector3( 0.72f,  0.36f,  0.58f), 24, 0.078f, 7145),
                (new Vector3(-17.05f, 11.45f, 39.95f), Vector3.down,  new Vector3( 0.88f,  0.42f,  0.16f), 30, 0.090f, 7151),
                (new Vector3(-16.75f, 11.70f, 40.95f), Vector3.down,  new Vector3( 0.88f,  0.42f, -0.18f), 28, 0.086f, 7157),
                (new Vector3(-16.20f, 12.10f, 41.95f), Vector3.down,  new Vector3( 0.86f,  0.42f, -0.24f), 26, 0.082f, 7163),

                // 左侧高侧窗破口南端与北端保留断墙外壁（X≈-11.85m, Z=25.4..30.2 与 Z=39.6..43.6）：紧贴垂直石墙面攀爬
                (new Vector3(-12.75f, 14.25f, 26.05f), Vector3.right, new Vector3( 0.0f,   0.92f,  0.38f), 26, 0.092f, 7207),
                (new Vector3(-12.75f, 14.25f, 27.15f), Vector3.right, new Vector3( 0.0f,   0.90f,  0.42f), 26, 0.088f, 7213),
                (new Vector3(-12.75f, 14.30f, 28.15f), Vector3.right, new Vector3( 0.0f,   0.88f, -0.45f), 24, 0.086f, 7219),
                (new Vector3(-12.75f, 14.35f, 29.55f), Vector3.right, new Vector3( 0.0f,   0.95f, -0.28f), 26, 0.090f, 7231),
                (new Vector3(-12.75f, 14.35f, 40.15f), Vector3.right, new Vector3( 0.0f,   0.94f,  0.32f), 26, 0.088f, 7243),
                (new Vector3(-12.75f, 14.35f, 41.25f), Vector3.right, new Vector3( 0.0f,   0.92f, -0.36f), 24, 0.084f, 7251),
                (new Vector3(-12.75f, 14.35f, 42.30f), Vector3.right, new Vector3( 0.0f,   0.90f, -0.40f), 24, 0.082f, 7259),

                // 第4轴残损飞扶壁（Z≈30.21m）石墩与下拱背贴面攀爬枯藤
                (new Vector3(-17.65f, 10.65f, 29.55f), Vector3.forward, new Vector3(0.72f, 0.68f,  0.0f),  28, 0.092f, 7309),
                (new Vector3(-17.45f, 10.85f, 30.90f), Vector3.back,    new Vector3(0.72f, 0.68f,  0.0f),  28, 0.088f, 7321),

                // 中殿室内视角（X≈-11.35m）破口下方拱肩内壁贴墙垂落枯藤（紧贴室内石壁向下蜿蜒，绝不伸入半空）
                (new Vector3(-10.55f, 16.40f, 26.35f), Vector3.left,  new Vector3( 0.0f,  -0.92f,  0.38f), 24, 0.082f, 7411),
                (new Vector3(-10.55f, 15.65f, 29.85f), Vector3.left,  new Vector3( 0.0f,  -0.94f, -0.32f), 22, 0.080f, 7423),
                (new Vector3(-10.55f, 14.15f, 32.20f), Vector3.left,  new Vector3( 0.0f,  -0.90f,  0.42f), 20, 0.076f, 7439),
                (new Vector3(-10.55f, 15.80f, 39.85f), Vector3.left,  new Vector3( 0.0f,  -0.93f,  0.35f), 22, 0.080f, 7451),

                // 左前矮钟塔基座外壁贴墙攀爬枯藤
                (new Vector3(-19.15f,  0.55f, -3.65f), Vector3.right, new Vector3( 0.0f,   0.95f,  0.30f), 28, 0.082f, 7507),
                (new Vector3(-19.15f,  0.55f, -2.45f), Vector3.right, new Vector3( 0.0f,   0.93f, -0.34f), 24, 0.076f, 7523)
            };

            for (int i = 0; i < vineSeeds.Length; i++)
            {
                var vs = vineSeeds[i];
                TraceSurfaceVineRecursive(vs.probe, vs.probeDir, vs.crawl, vs.steps, 0.21f, vs.rad, vs.seed, 0);
            }

            if (verts.Count == 0)
            {
                return null;
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var vineGo = new GameObject("北教堂方案C_紧贴石墙与侧廊瓦顶攀爬暗枯藤");
            vineGo.transform.SetParent(schemeCGrp, false);
            vineGo.transform.localPosition = Vector3.zero;
            vineGo.transform.localRotation = Quaternion.identity;
            vineGo.transform.localScale = Vector3.one;
            vineGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = vineGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateCathedralClimbingVineBarkMaterial();
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return vineGo;
        }

        /// <summary>
        /// 获取或创建北教堂贴墙攀爬枯藤专用的深灰褐风化木皮材质（低高光哑光枯藤质感，与冷灰哥特石墙和石板瓦协调统一）。
        /// </summary>
        private static Material GetOrCreateCathedralClimbingVineBarkMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_NorthCathedral_WallVineBark.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit) { name = "CoA_NorthCathedral_WallVineBark" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (lit != null && mat.shader != lit)
            {
                mat.shader = lit;
            }

            Material oakRef = GetOrCreateCathedralDarkOakRafterMaterial();
            if (oakRef != null && oakRef.HasProperty("_BaseMap") && oakRef.GetTexture("_BaseMap") != null)
            {
                mat.SetTexture("_BaseMap", oakRef.GetTexture("_BaseMap"));
                mat.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.4f));
            }
            if (oakRef != null && oakRef.HasProperty("_BumpMap") && oakRef.GetTexture("_BumpMap") != null)
            {
                mat.SetTexture("_BumpMap", oakRef.GetTexture("_BumpMap"));
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale"))
                {
                    mat.SetFloat("_BumpScale", 1.15f);
                }
            }

            Color vineBarkColor = new Color(0.20f, 0.17f, 0.15f, 1f);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", vineBarkColor);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", vineBarkColor);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.14f);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", 0.0f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 在场景重复重建或克隆排椅模板前，剥离长椅上旧的打碎脚本、武器受击传感器、预置断木块组、运动学刚体与外层触发盒，并恢复原始网格渲染与实体碰撞启用状态。
        /// </summary>
        private static void StripExistingBreakablePewRig(GameObject pewGo)
        {
            if (pewGo == null)
            {
                return;
            }

            foreach (BreakableCathedralPew oldComp in pewGo.GetComponents<BreakableCathedralPew>())
            {
                if (oldComp != null)
                {
                    Object.DestroyImmediate(oldComp);
                }
            }

            for (int i = pewGo.transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = pewGo.transform.GetChild(i);
                if (ch != null && (ch.name == "长椅武器受击传感器" || ch.name == "预置断木块组"))
                {
                    Object.DestroyImmediate(ch.gameObject);
                }
            }

            foreach (BoxCollider bc in pewGo.GetComponents<BoxCollider>())
            {
                if (bc != null && bc.isTrigger)
                {
                    Object.DestroyImmediate(bc);
                }
            }

            foreach (Rigidbody rb in pewGo.GetComponents<Rigidbody>())
            {
                if (rb != null)
                {
                    Object.DestroyImmediate(rb);
                }
            }

            foreach (MeshRenderer mr in pewGo.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr != null)
                {
                    mr.enabled = true;
                }
            }

            foreach (Collider col in pewGo.GetComponentsInChildren<Collider>(true))
            {
                if (col != null)
                {
                    col.enabled = true;
                }
            }
        }

        /// <summary>
        /// 为单张北教堂礼拜木长椅装配方案1（平时隐藏的预置六块哥特深胡桃断木+武器Sensor层传感器+翻滚与首领冲撞触发器）与方案1A（约2.2秒落稳后销毁物理组件永久保留静态木块残骸）。
        /// </summary>
        private static void AttachBreakableCathedralPewRig(
            GameObject pewGo,
            Material pewOakMat,
            Material splinterParticleMat,
            Mesh stanchionMesh,
            Mesh backrestLeftMesh,
            Mesh backrestRightMesh,
            Mesh seatLeftMesh,
            Mesh seatRightMesh)
        {
            if (pewGo == null)
            {
                return;
            }

            StripExistingBreakablePewRig(pewGo);

            MeshRenderer[] intactRenderers = pewGo.GetComponentsInChildren<MeshRenderer>(false);
            if (intactRenderers == null || intactRenderers.Length == 0)
            {
                return;
            }

            if (!ComputePewIntactLocalBoundsAndBackrestSign(pewGo, out Bounds localBounds, out bool xIsLongLocal, out float backrestSignOnShortAxis))
            {
                return;
            }

            pewGo.layer = 0;

            var solidList = new List<Collider>(4);
            foreach (Collider col in pewGo.GetComponentsInChildren<Collider>(false))
            {
                if (col != null && !col.isTrigger)
                {
                    col.gameObject.layer = 0;
                    solidList.Add(col);
                }
            }
            if (solidList.Count == 0)
            {
                BoxCollider solidFallback = pewGo.AddComponent<BoxCollider>();
                solidFallback.isTrigger = false;
                solidFallback.center = localBounds.center;
                solidFallback.size = localBounds.size;
                solidList.Add(solidFallback);
            }

            Vector3 lossy = pewGo.transform.lossyScale;
            Vector3 absScale = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(lossy.x)),
                Mathf.Max(0.01f, Mathf.Abs(lossy.y)),
                Mathf.Max(0.01f, Mathf.Abs(lossy.z)));

            // 根节点挂载睡眠运动学刚体，使根节点的身体翻滚触发器与子节点的Sensor层武器触发器统一回调到BreakableCathedralPew
            Rigidbody rootKinematicRb = pewGo.AddComponent<Rigidbody>();
            rootKinematicRb.isKinematic = true;
            rootKinematicRb.useGravity = false;

            // 外扩0.27米的Default层身体触发器：玩家翻滚或首领冲锋在接触内部实体阻挡盒前即刻触发碎裂，不损失移动速度
            BoxCollider bodyRollTrigger = pewGo.AddComponent<BoxCollider>();
            bodyRollTrigger.isTrigger = true;
            bodyRollTrigger.center = localBounds.center;
            bodyRollTrigger.size = localBounds.size + new Vector3(0.54f / absScale.x, 0.22f / absScale.y, 0.54f / absScale.z);

            // 子节点挂载在Sensor层（第10层），专门接收Weapon层（第7层）玩家武器与首领大剑的挥击触发
            int sensorLayer = LayerMask.NameToLayer("Sensor");
            GameObject weaponSensorGo = new GameObject("长椅武器受击传感器");
            weaponSensorGo.layer = sensorLayer >= 0 ? sensorLayer : 10;
            weaponSensorGo.transform.SetParent(pewGo.transform, false);
            weaponSensorGo.transform.localPosition = Vector3.zero;
            weaponSensorGo.transform.localRotation = Quaternion.identity;
            weaponSensorGo.transform.localScale = Vector3.one;

            BoxCollider weaponSensorBox = weaponSensorGo.AddComponent<BoxCollider>();
            weaponSensorBox.isTrigger = true;
            weaponSensorBox.center = localBounds.center;
            weaponSensorBox.size = localBounds.size + new Vector3(0.32f / absScale.x, 0.28f / absScale.y, 0.32f / absScale.z);

            // 在世界1:1尺度下对齐长椅底面中心、横向长轴与正前方朝向，生成平时隐藏的预置六块断木
            Vector3 worldBaseCenter = pewGo.transform.TransformPoint(new Vector3(localBounds.center.x, localBounds.min.y, localBounds.center.z));
            Vector3 longAxisWorld = xIsLongLocal ? pewGo.transform.right : pewGo.transform.forward;
            longAxisWorld.y = 0f;
            if (longAxisWorld.sqrMagnitude < 0.001f)
            {
                longAxisWorld = Vector3.right;
            }
            longAxisWorld.Normalize();

            Vector3 shortAxisWorld = xIsLongLocal ? pewGo.transform.forward : pewGo.transform.right;
            shortAxisWorld.y = 0f;
            Vector3 frontDirWorld = -backrestSignOnShortAxis * shortAxisWorld;
            frontDirWorld -= Vector3.Dot(frontDirWorld, longAxisWorld) * longAxisWorld;
            if (frontDirWorld.sqrMagnitude < 0.001f)
            {
                frontDirWorld = Vector3.Cross(longAxisWorld, Vector3.up);
            }
            frontDirWorld.Normalize();

            Quaternion benchBasisRot = Quaternion.LookRotation(frontDirWorld, Vector3.up);
            float worldWidth = Mathf.Clamp(
                xIsLongLocal ? localBounds.size.x * absScale.x : localBounds.size.z * absScale.z,
                2.40f,
                4.40f);
            float widthRatio = worldWidth / 3.72f;

            GameObject debrisRoot = new GameObject("预置断木块组");
            debrisRoot.transform.position = worldBaseCenter;
            debrisRoot.transform.rotation = benchBasisRot;
            debrisRoot.transform.localScale = Vector3.one;

            int ignoredCharacterAndSensorMask = LayerMask.GetMask("Weapon", "Enemy", "Player", "Sensor", "Caster");
            var debrisBodies = new Rigidbody[6];
            var debrisColliders = new Collider[6];

            (string pieceName, Mesh pieceMesh, Vector3 localPos, Quaternion localRot, Vector3 localScale, Vector3 boxSize)[] specs =
            {
                ("左扶手立板", stanchionMesh, new Vector3(-worldWidth * 0.5f + 0.08f, 0.50f, 0.00f), Quaternion.identity, Vector3.one, new Vector3(0.14f, 0.90f, 0.58f)),
                ("右扶手立板", stanchionMesh, new Vector3( worldWidth * 0.5f - 0.08f, 0.50f, 0.00f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, new Vector3(0.14f, 0.90f, 0.58f)),
                ("左半截断裂靠背板", backrestLeftMesh, new Vector3(-worldWidth * 0.235f, 0.72f, -0.20f), Quaternion.identity, new Vector3(widthRatio, 1f, 1f), new Vector3(1.58f, 0.42f, 0.09f)),
                ("右半截断裂靠背板", backrestRightMesh, new Vector3( worldWidth * 0.235f, 0.72f, -0.20f), Quaternion.identity, new Vector3(widthRatio, 1f, 1f), new Vector3(1.58f, 0.42f, 0.09f)),
                ("左半截断裂坐垫板", seatLeftMesh, new Vector3(-worldWidth * 0.235f, 0.43f,  0.06f), Quaternion.identity, new Vector3(widthRatio, 1f, 1f), new Vector3(1.58f, 0.09f, 0.44f)),
                ("右半截断裂坐垫板", seatRightMesh, new Vector3( worldWidth * 0.235f, 0.43f,  0.06f), Quaternion.identity, new Vector3(widthRatio, 1f, 1f), new Vector3(1.58f, 0.09f, 0.44f))
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                GameObject pieceGo = new GameObject(sp.pieceName);
                pieceGo.layer = 0;
                pieceGo.transform.SetParent(debrisRoot.transform, false);
                pieceGo.transform.localPosition = sp.localPos;
                pieceGo.transform.localRotation = sp.localRot;
                pieceGo.transform.localScale = sp.localScale;

                MeshFilter mf = pieceGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sp.pieceMesh;

                MeshRenderer mr = pieceGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = pewOakMat;

                BoxCollider box = pieceGo.AddComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = sp.boxSize;
                box.excludeLayers = ignoredCharacterAndSensorMask;

                Rigidbody rb = pieceGo.AddComponent<Rigidbody>();
                rb.mass = 3.2f;
                rb.linearDamping = 0.45f;
                rb.angularDamping = 0.65f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                debrisBodies[i] = rb;
                debrisColliders[i] = box;
            }

            debrisRoot.transform.SetParent(pewGo.transform, true);
            debrisRoot.SetActive(false);

            BreakableCathedralPew breakable = pewGo.AddComponent<BreakableCathedralPew>();
            breakable.ConfigureEditorBindings(
                intactRenderers,
                solidList.ToArray(),
                bodyRollTrigger,
                weaponSensorGo,
                rootKinematicRb,
                debrisRoot,
                debrisBodies,
                debrisColliders,
                splinterParticleMat,
                settleSeconds: 2.2f);

            EditorUtility.SetDirty(pewGo);
        }

        /// <summary>
        /// 精确测量完整长椅网格在根节点局部空间下的包围盒、长轴归属方向，以及高靠背位于短轴正侧还是负侧。
        /// </summary>
        private static bool ComputePewIntactLocalBoundsAndBackrestSign(
            GameObject pewGo,
            out Bounds localBounds,
            out bool xIsLongLocal,
            out float backrestSignOnShortAxis)
        {
            localBounds = default;
            xIsLongLocal = true;
            backrestSignOnShortAxis = -1f;

            MeshFilter[] mfs = pewGo.GetComponentsInChildren<MeshFilter>(false);
            if (mfs == null || mfs.Length == 0)
            {
                return false;
            }

            bool hasPt = false;
            Matrix4x4 worldToRoot = pewGo.transform.worldToLocalMatrix;
            var cachedRootPts = new List<Vector3>(2048);

            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 childToRoot = worldToRoot * mf.transform.localToWorldMatrix;
                Vector3[] verts = mf.sharedMesh.vertices;
                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 p = childToRoot.MultiplyPoint3x4(verts[v]);
                    cachedRootPts.Add(p);
                    if (!hasPt)
                    {
                        localBounds = new Bounds(p, Vector3.zero);
                        hasPt = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(p);
                    }
                }
            }

            if (!hasPt || localBounds.size.sqrMagnitude < 0.01f)
            {
                return false;
            }

            xIsLongLocal = localBounds.size.x >= localBounds.size.z;
            float upperYThreshold = localBounds.min.y + localBounds.size.y * 0.65f;
            float shortSum = 0f;
            int shortCount = 0;

            for (int i = 0; i < cachedRootPts.Count; i++)
            {
                Vector3 p = cachedRootPts[i];
                if (p.y >= upperYThreshold)
                {
                    shortSum += xIsLongLocal ? p.z : p.x;
                    shortCount++;
                }
            }

            if (shortCount > 0)
            {
                float avgUpperShort = shortSum / shortCount;
                float centerShort = xIsLongLocal ? localBounds.center.z : localBounds.center.x;
                backrestSignOnShortAxis = avgUpperShort >= centerShort ? 1f : -1f;
            }

            return true;
        }

        /// <summary>
        /// 创建或更新木长椅被打碎瞬间喷射细小深胡桃木屑与灰尘颗粒所用的URP无光照粒子材质资产。
        /// </summary>
        private static Material GetOrCreateCathedralPewSplinterParticleMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_CathedralPewSplinterParticle.mat";
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                 ?? Shader.Find("Particles/Standard Unlit")
                                 ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(particleShader) { name = "CoA_CathedralPewSplinterParticle" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (particleShader != null && mat.shader != particleShader)
            {
                mat.shader = particleShader;
            }

            Material oakMat = GetOrCreateCathedralDarkOakPewMaterial();
            if (oakMat != null && oakMat.HasProperty("_BaseMap") && oakMat.GetTexture("_BaseMap") != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", oakMat.GetTexture("_BaseMap"));
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(0.75f, 0.65f, 0.54f, 1f));
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 生成并保存哥特礼拜木长椅两侧扶手立板断块网格（含底部雪橇脚座、竖向厚橡木立板、卷曲扶手压顶、哥特尖顶柱头及内侧扯断榫头）。
        /// </summary>
        private static Mesh GetOrCreateCathedralPewDebrisMesh_ArmrestStanchion()
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CathedralPewDebris_ArmrestStanchion";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>(256);
            var norms = new List<Vector3>(256);
            var uvs = new List<Vector2>(256);
            var tris = new List<int>(384);

            // 底部厚底座横木（Y=-0.45..-0.35）与前后雕花脚垫
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f, -0.40f, 0.00f), Quaternion.identity, new Vector3(0.14f, 0.10f, 0.62f), 0.85f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f, -0.33f, 0.00f), Quaternion.identity, new Vector3(0.12f, 0.05f, 0.56f), 0.85f);
            // 中段主体哥特立板与靠背竖梃
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f, -0.06f, 0.02f), Quaternion.identity, new Vector3(0.10f, 0.50f, 0.50f), 0.85f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f,  0.14f, 0.04f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.135f, 0.07f, 0.55f), 0.85f);
            // 后侧向上延伸的哥特尖顶靠背立柱与柱头尖饰
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f,  0.26f, -0.18f), Quaternion.identity, new Vector3(0.11f, 0.34f, 0.16f), 0.85f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0f,  0.44f, -0.18f), Quaternion.Euler(45f, 0f, 0f), new Vector3(0.095f, 0.11f, 0.11f), 0.85f);
            // 内侧（+X朝向椅身内侧）残留的两处撕裂断榫木刺
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0.09f, -0.07f,  0.06f), Quaternion.Euler(0f,  6f, -4f), new Vector3(0.11f, 0.055f, 0.22f), 0.95f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(0.08f,  0.22f, -0.19f), Quaternion.Euler(0f, -8f,  5f), new Vector3(0.10f, 0.14f,  0.055f), 0.95f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 生成并保存哥特礼拜木长椅左半截或右半截断裂靠背板网格，在中轴断口处生成参差交错的撕裂木刺齿。
        /// </summary>
        private static Mesh GetOrCreateCathedralPewDebrisMesh_HalfBackrest(bool isRightHalf)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = isRightHalf
                ? "CoA_CathedralPewDebris_HalfBackrestRight"
                : "CoA_CathedralPewDebris_HalfBackrestLeft";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>(320);
            var norms = new List<Vector3>(320);
            var uvs = new List<Vector2>(320);
            var tris = new List<int>(480);

            // 左半截断口朝+X，右半截断口朝-X
            float breakDir = isRightHalf ? -1f : 1f;

            // 主体靠背芯板、上压顶横梁、下底横档与两道哥特竖向分隔木梃
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-breakDir * 0.08f,  0.00f, 0.00f), Quaternion.identity, new Vector3(1.48f, 0.34f, 0.055f), 0.75f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-breakDir * 0.06f,  0.19f, 0.00f), Quaternion.identity, new Vector3(1.54f, 0.065f, 0.085f), 0.75f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-breakDir * 0.10f, -0.18f, 0.00f), Quaternion.identity, new Vector3(1.44f, 0.055f, 0.075f), 0.75f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-0.46f, 0.00f, 0.005f), Quaternion.identity, new Vector3(0.08f, 0.36f, 0.072f), 0.75f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3( 0.28f, 0.00f, 0.005f), Quaternion.identity, new Vector3(0.08f, 0.36f, 0.072f), 0.75f);

            // 断口端5根长短错落、带轻微劈裂斜角的实木断茬尖齿
            float[] toothYs = { -0.17f, -0.08f, 0.01f, 0.10f, 0.185f };
            float[] toothLens = isRightHalf
                ? new[] { 0.22f, 0.34f, 0.16f, 0.30f, 0.25f }
                : new[] { 0.31f, 0.17f, 0.33f, 0.19f, 0.28f };
            for (int t = 0; t < toothYs.Length; t++)
            {
                float tLen = toothLens[t];
                float baseEnd = breakDir * 0.66f;
                Vector3 toothCenter = new Vector3(baseEnd + breakDir * (tLen * 0.42f), toothYs[t], (t % 2 == 0 ? 0.006f : -0.006f));
                Quaternion toothRot = Quaternion.Euler(0f, (t % 2 == 0 ? 3.5f : -4.0f) * breakDir, (t - 2) * 2.2f * breakDir);
                AppendOrientedStoneBox(verts, norms, uvs, tris, toothCenter, toothRot, new Vector3(tLen, 0.062f, 0.048f), 0.85f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 生成并保存哥特礼拜木长椅左半截或右半截断裂坐垫厚木板网格，包含前口圆润裙边、板底加固横撑与断口参差撕裂木刺。
        /// </summary>
        private static Mesh GetOrCreateCathedralPewDebrisMesh_HalfSeat(bool isRightHalf)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = isRightHalf
                ? "CoA_CathedralPewDebris_HalfSeatRight"
                : "CoA_CathedralPewDebris_HalfSeatLeft";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>(320);
            var norms = new List<Vector3>(320);
            var uvs = new List<Vector2>(320);
            var tris = new List<int>(480);

            float breakDir = isRightHalf ? -1f : 1f;

            // 坐垫厚橡木主板、前缘下垂裙板横条与底部横向加固穿带木方
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-breakDir * 0.08f,  0.015f,  0.00f), Quaternion.identity, new Vector3(1.48f, 0.062f, 0.44f), 0.72f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-breakDir * 0.06f, -0.025f,  0.19f), Quaternion.identity, new Vector3(1.52f, 0.065f, 0.055f), 0.75f);
            AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(-0.22f * breakDir, -0.032f, -0.02f), Quaternion.identity, new Vector3(0.11f, 0.052f, 0.38f), 0.80f);

            // 断口端5根前后错落的长短撕裂木板茬口
            float[] toothZs = { -0.17f, -0.08f, 0.01f, 0.10f, 0.18f };
            float[] toothLens = isRightHalf
                ? new[] { 0.28f, 0.16f, 0.34f, 0.20f, 0.30f }
                : new[] { 0.18f, 0.32f, 0.20f, 0.35f, 0.22f };
            for (int t = 0; t < toothZs.Length; t++)
            {
                float tLen = toothLens[t];
                float baseEnd = breakDir * 0.66f;
                Vector3 toothCenter = new Vector3(baseEnd + breakDir * (tLen * 0.42f), 0.012f + (t % 2 == 0 ? 0.004f : -0.004f), toothZs[t]);
                Quaternion toothRot = Quaternion.Euler(0f, (t - 2) * 2.4f * breakDir, (t % 2 == 0 ? 2.0f : -2.5f) * breakDir);
                AppendOrientedStoneBox(verts, norms, uvs, tris, toothCenter, toothRot, new Vector3(tLen, 0.050f, 0.068f), 0.85f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
