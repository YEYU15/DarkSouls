using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 在完全保留《灰烬墓地》全部三维雕凿石板、双层同心石圈与泥缝水洼视觉渲染网格（MeshFilter）不变的前提下，
    /// 为全图九类程序化碎石地面与山道生成齐平于石板顶面的连续平滑物理碰撞网格（MeshCollider），彻底根除地砖卡脚、角色微幅上下颠簸以及石像场地导航网格断裂问题。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>
        /// 遍历场景中所有程序化三维雕凿石板地面与山道对象，将其MeshCollider替换为齐平石板顶面的连续平滑行走碰撞网格资产，并返回完成平滑替换的地面碰撞体数量。
        /// </summary>
        private static int ApplySmoothWalkableCollisionMeshes(Scene scene)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            int replacedCount = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null
                    || root.name == "PlayerHandle"
                    || root.name == "关卡敌人与Boss配置"
                    || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                    {
                        continue;
                    }

                    MeshCollider mc = mf.GetComponent<MeshCollider>();
                    if (mc == null)
                    {
                        continue;
                    }

                    Mesh visualMesh = mf.sharedMesh;
                    string meshName = visualMesh.name;
                    string goName = mf.gameObject.name;
                    Mesh smoothColMesh = null;

                    if (meshName == "CoA_HermeticVaultedCryptMesh")
                    {
                        smoothColMesh = BuildCryptSmoothCollisionMesh(visualMesh);
                    }
                    else if (meshName == "CoA_CentralValley_2Tier_ChiseledGroundAndWall")
                    {
                        smoothColMesh = BuildCentralValleySmoothCollisionMesh(visualMesh);
                        RemoveObsoleteChildColliders(mf.transform, new[]
                        {
                            "中央谷地上层主路平顺承重板",
                            "中央谷地主路北路缘过渡斜坡",
                            "中央谷地主路南路缘过渡斜坡",
                            "中央谷地北教堂回廊内院平顺承重板"
                        });
                    }
                    else if (meshName == "CoA_CentralValley_CurvedEastBay")
                    {
                        smoothColMesh = BuildCurvedEastBaySmoothCollisionMesh(visualMesh);
                    }
                    else if (goName == "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路" || meshName.Contains("SCanyon_VarA"))
                    {
                        smoothColMesh = BuildSCanyonSmoothCollisionMesh(visualMesh);
                    }
                    else if (meshName == "CoA_GolemArena_1to1_ChiseledCourt" || meshName == "CoA_GolemDoubleRingArena_V3Std")
                    {
                        smoothColMesh = BuildGolemArenaSmoothCollisionMesh(visualMesh);
                    }
                    else if (meshName == "CoA_CCurve_1to1_ChiseledRoadDeck")
                    {
                        smoothColMesh = BuildCCurveSmoothCollisionMesh(visualMesh);
                    }
                    else if (meshName == "CoA_SummitForecourtSlateApron")
                    {
                        smoothColMesh = BuildSummitForecourtSmoothCollisionMesh(visualMesh);
                    }
                    else if (meshName == "CoA_ConcentricStonePlaza")
                    {
                        smoothColMesh = BuildConcentricPlazaSmoothCollisionMesh();
                        RemoveObsoleteChildColliders(mf.transform, new[]
                        {
                            "山巅同心圆广场中央平顺承重板_A",
                            "山巅同心圆广场中央平顺承重板_B"
                        });
                    }
                    else if (meshName == "CoA_SummitCurvedEntranceFanSteps")
                    {
                        smoothColMesh = BuildEntranceFanStepsSmoothCollisionMesh();
                    }
                    else if (meshName == "CoA_SummitB1_TwoTierSanctuary")
                    {
                        smoothColMesh = BuildSummitB1SanctuarySmoothCollisionMesh(visualMesh);
                    }

                    if (smoothColMesh != null)
                    {
                        mc.sharedMesh = null;
                        mc.sharedMesh = smoothColMesh;
                        EditorUtility.SetDirty(mc);
                        replacedCount++;
                    }
                }
            }

            return replacedCount;
        }

        /// <summary>停用或移除已被一体平滑碰撞网格完全取代的旧版局部凸出附加BoxCollider子节点，消除高低台阶接缝。</summary>
        private static void RemoveObsoleteChildColliders(Transform parent, string[] childNames)
        {
            if (parent == null || childNames == null)
            {
                return;
            }

            for (int i = 0; i < childNames.Length; i++)
            {
                Transform child = parent.Find(childNames[i]);
                if (child != null && child.gameObject.activeSelf)
                {
                    foreach (Collider c in child.GetComponents<Collider>())
                    {
                        if (c != null && c.enabled)
                        {
                            c.enabled = false;
                            EditorUtility.SetDirty(c);
                        }
                    }
                    child.gameObject.SetActive(false);
                    EditorUtility.SetDirty(child.gameObject);
                }
            }
        }

        /// <summary>加载或创建指定资产名称的持久化平滑碰撞Mesh对象，清空旧几何并统一设为32位索引。</summary>
        private static Mesh LoadOrCreateSmoothCollisionMeshAsset(string assetName)
        {
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.name = assetName;
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            return mesh;
        }

        /// <summary>向目标碰撞网格顶点与索引列表追加一个朝向expectedNormal方向的单面四边形。</summary>
        private static void AppendCollisionQuad(
            List<Vector3> verts,
            List<int> tris,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Vector3 expectedNormal)
        {
            int b = verts.Count;
            verts.Add(p0);
            verts.Add(p1);
            verts.Add(p2);
            verts.Add(p3);
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, expectedNormal) >= 0f)
            {
                tris.Add(b);
                tris.Add(b + 1);
                tris.Add(b + 2);
                tris.Add(b);
                tris.Add(b + 2);
                tris.Add(b + 3);
            }
            else
            {
                tris.Add(b);
                tris.Add(b + 2);
                tris.Add(b + 1);
                tris.Add(b);
                tris.Add(b + 3);
                tris.Add(b + 2);
            }
        }

        /// <summary>将平滑碰撞顶点与三角索引写入Mesh资产并更新包围盒与法线。</summary>
        private static Mesh FinalizeSmoothCollisionMesh(Mesh dst, List<Vector3> verts, List<int> tris)
        {
            dst.SetVertices(verts);
            dst.SetTriangles(tris, 0);
            dst.RecalculateNormals();
            dst.RecalculateBounds();
            EditorUtility.SetDirty(dst);
            return dst;
        }

        /// <summary>对连续带状路基子网格执行纵向与横向邻接顶点Y坐标拉普拉斯平滑，消除局部车辙泥坑微凹造成的角色上下起伏。</summary>
        private static void SmoothRibbonSubmeshHeights(Vector3[] workingVerts, int[] subTris, float liftY, int passes)
        {
            var usedSet = new HashSet<int>(subTris);
            var usedList = new List<int>(usedSet);
            var neighbors = new Dictionary<int, List<int>>(usedList.Count);
            for (int i = 0; i < usedList.Count; i++)
            {
                int vi = usedList[i];
                workingVerts[vi].y += liftY;
                neighbors[vi] = new List<int>(6);
            }

            void Link(int a, int b)
            {
                List<int> listA = neighbors[a];
                if (!listA.Contains(b))
                {
                    listA.Add(b);
                }
                List<int> listB = neighbors[b];
                if (!listB.Contains(a))
                {
                    listB.Add(a);
                }
            }

            for (int t = 0; t + 2 < subTris.Length; t += 3)
            {
                int i0 = subTris[t];
                int i1 = subTris[t + 1];
                int i2 = subTris[t + 2];
                // 仅在近似水平路面三角面之间传播高度平滑，避免把向下垂落的护边裙边顶点拉上来
                float maxDy = Mathf.Max(
                    Mathf.Abs(workingVerts[i0].y - workingVerts[i1].y),
                    Mathf.Max(
                        Mathf.Abs(workingVerts[i1].y - workingVerts[i2].y),
                        Mathf.Abs(workingVerts[i2].y - workingVerts[i0].y)));
                if (maxDy <= 0.32f)
                {
                    Link(i0, i1);
                    Link(i1, i2);
                    Link(i2, i0);
                }
            }

            var nextY = new Dictionary<int, float>(usedList.Count);
            for (int p = 0; p < passes; p++)
            {
                for (int i = 0; i < usedList.Count; i++)
                {
                    int vi = usedList[i];
                    List<int> nb = neighbors[vi];
                    if (nb.Count < 2)
                    {
                        nextY[vi] = workingVerts[vi].y;
                        continue;
                    }
                    float sum = 0f;
                    for (int k = 0; k < nb.Count; k++)
                    {
                        sum += workingVerts[nb[k]].y;
                    }
                    float avg = sum / nb.Count;
                    nextY[vi] = Mathf.Lerp(workingVerts[vi].y, avg, 0.55f);
                }
                for (int i = 0; i < usedList.Count; i++)
                {
                    int vi = usedList[i];
                    workingVerts[vi].y = nextY[vi];
                }
            }
        }

        /// <summary>生成区块一地下石棺墓室的平滑碰撞网格：仅保留Submesh 0连续石壁、拱顶与平整实心底板，剔除Submesh 1凸凹碎石板。</summary>
        private static Mesh BuildCryptSmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_HermeticVaultedCrypt");
            var verts = new List<Vector3>(src.vertices);
            var tris = new List<int>(src.GetTriangles(0));
            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>
        /// 生成区块二双层中央谷地与下沉A2悬崖台地的平滑碰撞网格：
        /// 上层谷地与下层A2全部采用齐平石板顶面的连续无裂缝光滑平面，同时完整保留2.40m挡土石墙、西石台阶梯护墙、A2双侧阶梯护边及南崖4段残断护墙。
        /// </summary>
        private static Mesh BuildCentralValleySmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_CentralValley");
            Vector3[] srcVerts = src.vertices;
            var verts = new List<Vector3>(srcVerts.Length + 256);
            var tris = new List<int>(src.triangles.Length / 2);

            // 1. Submesh 0（砂浆底衬）：上层谷地抬升+0.044m至Y=+0.052m，下层A2台地抬升+0.078m至Y=-2.340m齐平悬挑崖口大板顶面
            if (src.subMeshCount > 0)
            {
                int[] mortarTris = src.GetTriangles(0);
                int baseIdx = verts.Count;
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    Vector3 v = srcVerts[i];
                    if (v.y > -0.15f)
                    {
                        v.y = 0.052f;
                    }
                    else if (v.y < -2.36f)
                    {
                        v.y = -2.340f;
                    }
                    verts.Add(v);
                }

                for (int t = 0; t + 2 < mortarTris.Length; t += 3)
                {
                    Vector3 a = verts[baseIdx + mortarTris[t]];
                    Vector3 b = verts[baseIdx + mortarTris[t + 1]];
                    Vector3 c = verts[baseIdx + mortarTris[t + 2]];
                    // 跳过A2东西14级阶梯井道范围（该处由精确齐踏步鼻端的BoxCollider平顺斜坡承接）
                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    if (maxY - minY > 0.50f)
                    {
                        continue;
                    }
                    Vector3 triCenter = (a + b + c) * (1f / 3f);
                    bool inStairOpening = triCenter.z < -8.24f && triCenter.z > -15.50f
                                       && (Mathf.Abs(triCenter.x + 52.65f) < 2.22f || Mathf.Abs(triCenter.x + 11.95f) < 2.22f);
                    if (inStairOpening && triCenter.y > -1.0f)
                    {
                        continue;
                    }
                    tris.Add(baseIdx + mortarTris[t]);
                    tris.Add(baseIdx + mortarTris[t + 1]);
                    tris.Add(baseIdx + mortarTris[t + 2]);
                }
            }

            // 补齐上层谷地全区域连续光滑地面片（在东西两座14级石阶顶口Z=-8.24m处严丝合缝截齐，绝不悬挑遮挡首级台阶，也不留任何空隙）
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-56.20f, 0.052f, -4.05f),
                new Vector3(-56.20f, 0.052f,  2.85f),
                new Vector3( 16.85f, 0.052f,  2.85f),
                new Vector3( 16.85f, 0.052f, -4.05f),
                Vector3.up);
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-50.05f, 0.052f, -11.15f),
                new Vector3(-50.05f, 0.052f,  -3.95f),
                new Vector3(-22.15f, 0.052f,  -3.95f),
                new Vector3(-22.15f, 0.052f, -11.15f),
                Vector3.up);
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-56.20f, 0.052f, -8.24f),
                new Vector3(-56.20f, 0.052f, -3.95f),
                new Vector3(-49.95f, 0.052f, -3.95f),
                new Vector3(-49.95f, 0.052f, -8.24f),
                Vector3.up);
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-15.25f, 0.052f, -8.24f),
                new Vector3(-15.25f, 0.052f, -3.95f),
                new Vector3( -8.35f, 0.052f, -3.95f),
                new Vector3( -8.35f, 0.052f, -8.24f),
                Vector3.up);
            AppendCollisionQuad(
                verts, tris,
                new Vector3( 4.95f, 0.052f, -6.45f),
                new Vector3( 4.95f, 0.052f, -3.95f),
                new Vector3(15.05f, 0.052f, -3.95f),
                new Vector3(15.05f, 0.052f, -6.45f),
                Vector3.up);
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-15.65f, 0.052f,  2.75f),
                new Vector3(-15.65f, 0.052f, 11.25f),
                new Vector3(  4.35f, 0.052f, 11.25f),
                new Vector3(  4.35f, 0.052f,  2.75f),
                Vector3.up);

            // 沿A2南崖唇外探0.32m铺齐悬挑大板平滑碰撞带，确保玩家走到残断矮护墙脚下也平顺无落差
            const float brinkStep = 0.80f;
            for (float lx = -55.0f; lx < -9.8f; lx += brinkStep)
            {
                float lxNext = Mathf.Min(-9.8f, lx + brinkStep);
                float zOutL = EvaluateCentralSouthBrinkZ(lx) - 0.24f;
                float zOutR = EvaluateCentralSouthBrinkZ(lxNext) - 0.24f;
                float zInL = zOutL + 1.10f;
                float zInR = zOutR + 1.10f;
                AppendCollisionQuad(
                    verts, tris,
                    new Vector3(lx,     -2.340f, zOutL),
                    new Vector3(lx,     -2.340f, zInL),
                    new Vector3(lxNext, -2.340f, zInR),
                    new Vector3(lxNext, -2.340f, zOutR),
                    Vector3.up);
            }

            // 2. 从Submesh 1中仅提取建筑挡土墙、阶梯侧护墙与南崖矮护墙，剔除全部地面石板、18cm绊脚路缘与台阶单砖
            if (src.subMeshCount > 1)
            {
                int[] stoneTris = src.GetTriangles(1);
                int stoneBase = verts.Count;
                verts.AddRange(srcVerts);

                for (int t = 0; t + 2 < stoneTris.Length; t += 3)
                {
                    Vector3 v0 = srcVerts[stoneTris[t]];
                    Vector3 v1 = srcVerts[stoneTris[t + 1]];
                    Vector3 v2 = srcVerts[stoneTris[t + 2]];
                    Vector3 c = (v0 + v1 + v2) * (1f / 3f);
                    float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));

                    bool isPatioCheekWall = c.x >= -59.30f && c.x <= -54.90f && (c.z < -3.46f || c.z > 2.46f) && maxY > 0.22f;
                    bool isRetainingWall = c.z >= -12.30f && c.z <= -10.72f && c.x >= -50.65f && c.x <= -13.95f;
                    bool isWestA2StairCurb = c.z >= -15.65f && c.z <= -8.10f && Mathf.Abs(c.x - (-52.65f)) > 2.17f && Mathf.Abs(c.x - (-52.65f)) < 2.70f;
                    bool isEastA2StairCurb = c.z >= -15.65f && c.z <= -8.10f && Mathf.Abs(c.x - (-11.95f)) > 2.17f && Mathf.Abs(c.x - (-11.95f)) < 2.70f;
                    bool isA2SouthBrinkParapet = c.z < -20.0f && maxY > -2.24f;

                    if (isPatioCheekWall || isRetainingWall || isWestA2StairCurb || isEastA2StairCurb || isA2SouthBrinkParapet)
                    {
                        tris.Add(stoneBase + stoneTris[t]);
                        tris.Add(stoneBase + stoneTris[t + 1]);
                        tris.Add(stoneBase + stoneTris[t + 2]);
                    }
                }
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块二东山湾弧形高台的平滑碰撞网格：保留圆台连续底衬（抬升齐平石板面）与高耸尖拱残廊柱墩，剔除台面与台阶散碎石板。</summary>
        private static Mesh BuildCurvedEastBaySmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_CurvedEastBay");
            Vector3[] srcVerts = src.vertices;
            var verts = new List<Vector3>(srcVerts.Length * 2);
            var tris = new List<int>();

            if (src.subMeshCount > 0)
            {
                int[] mortarTris = src.GetTriangles(0);
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    Vector3 v = srcVerts[i];
                    v.y = 0.902f;
                    verts.Add(v);
                }
                tris.AddRange(mortarTris);
            }

            if (src.subMeshCount > 1)
            {
                int stoneBase = verts.Count;
                verts.AddRange(srcVerts);
                int[] stoneTris = src.GetTriangles(1);
                for (int t = 0; t + 2 < stoneTris.Length; t += 3)
                {
                    float maxY = Mathf.Max(
                        srcVerts[stoneTris[t]].y,
                        Mathf.Max(srcVerts[stoneTris[t + 1]].y, srcVerts[stoneTris[t + 2]].y));
                    if (maxY > 0.98f)
                    {
                        tris.Add(stoneBase + stoneTris[t]);
                        tris.Add(stoneBase + stoneTris[t + 1]);
                        tris.Add(stoneBase + stoneTris[t + 2]);
                    }
                }
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块三S形山道变体A的平滑碰撞网格：采用Submesh 0连续水密泥床并抬升+4厘米拉普拉斯平滑至齐平石板顶面，裁剪伸入石像入口台阶上方的悬挑端，完全剔除Submesh 1凸凹裂纹石板。</summary>
        private static Mesh BuildSCanyonSmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_SCanyonRoad");
            Vector3[] workingVerts = src.vertices;
            var tris = new List<int>();

            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Quaternion invArenaRot = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-0.50f, 0f, -0.8660254f), Vector3.up));

            if (src.subMeshCount > 0)
            {
                int[] mudTris = src.GetTriangles(0);
                SmoothRibbonSubmeshHeights(workingVerts, mudTris, liftY: 0.040f, passes: 3);
                // S形山道Submesh 0由北向南生成时原三角面绕序朝下，此处统一翻转为正面朝上，并剔除越过石像入口第一级台阶顶缘的悬空面片。
                for (int t = 0; t + 2 < mudTris.Length; t += 3)
                {
                    Vector3 v0 = workingVerts[mudTris[t]];
                    Vector3 v1 = workingVerts[mudTris[t + 1]];
                    Vector3 v2 = workingVerts[mudTris[t + 2]];
                    if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude < 1e-6f)
                    {
                        continue;
                    }

                    Vector3 l0 = invArenaRot * (v0 - gCenter);
                    Vector3 l1 = invArenaRot * (v1 - gCenter);
                    Vector3 l2 = invArenaRot * (v2 - gCenter);
                    float avgX = (l0.x + l1.x + l2.x) * (1f / 3f);
                    float maxZ = Mathf.Max(l0.z, Mathf.Max(l1.z, l2.z));
                    float limitZ = Mathf.Abs(avgX) <= 2.65f ? -10.28f : -10.60f;
                    if (maxZ > limitZ && l0.y > -0.5f && l0.y < 1.5f)
                    {
                        continue;
                    }

                    if (Vector3.Cross(v1 - v0, v2 - v0).y < 0f)
                    {
                        tris.Add(mudTris[t]);
                        tris.Add(mudTris[t + 2]);
                        tris.Add(mudTris[t + 1]);
                    }
                    else
                    {
                        tris.Add(mudTris[t]);
                        tris.Add(mudTris[t + 1]);
                        tris.Add(mudTris[t + 2]);
                    }
                }
            }

            if (src.subMeshCount > 2)
            {
                int[] skirtTris = src.GetTriangles(2);
                for (int t = 0; t + 2 < skirtTris.Length; t += 3)
                {
                    Vector3 v0 = workingVerts[skirtTris[t]];
                    Vector3 v1 = workingVerts[skirtTris[t + 1]];
                    Vector3 v2 = workingVerts[skirtTris[t + 2]];
                    if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude < 1e-6f)
                    {
                        continue;
                    }
                    Vector3 lc = invArenaRot * (((v0 + v1 + v2) * (1f / 3f)) - gCenter);
                    if (lc.z > -10.55f && lc.y > -6.0f && lc.y < 1.5f)
                    {
                        continue;
                    }
                    tris.Add(skirtTris[t]);
                    tris.Add(skirtTris[t + 1]);
                    tris.Add(skirtTris[t + 2]);
                }
            }

            return FinalizeSmoothCollisionMesh(dst, new List<Vector3>(workingVerts), tris);
        }

        /// <summary>
        /// 生成区块三石像战斗场地的平滑碰撞网格：
        /// 用72段无裂缝光滑缓坡圆盘覆盖内盘水洼空洞与两道18~23厘米凸出同心石圈（最大径向过渡倾角小于8度），既消除卡脚颠簸，又让石像场地烘焙出完整连通的导航网格；
        /// 同时完整保留悬崖边残砖护墙、入口弧形外撇护墙、后方抬高宝箱台与宝箱石座碰撞。
        /// </summary>
        private static Mesh BuildGolemArenaSmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_GolemArena");
            var verts = new List<Vector3>(1024);
            var tris = new List<int>(3072);

            float EvalOuterRadius(float ang)
            {
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                float rx = cx < 0f ? 9.95f : 8.45f;
                float rz = cz > 0f ? 11.65f : 11.45f;
                float ellip = 1f / Mathf.Sqrt((cx * cx) / (rx * rx) + (cz * cz) / (rz * rz));
                float crag = (cx < -0.15f) ? (Mathf.Sin(ang * 9f + 0.6f) * 0.34f) : 0f;
                return Mathf.Max(7.4f, ellip + crag);
            }

            const int segs = 72;
            (float r0, float r1, float y0, float y1)[] smoothBands =
            {
                (0.00f, 4.75f, -0.142f, -0.142f),
                (4.75f, 5.48f, -0.142f, -0.048f),
                (5.48f, 6.90f, -0.048f,  0.020f)
            };

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));

                for (int b = 0; b < smoothBands.Length; b++)
                {
                    var band = smoothBands[b];
                    AppendCollisionQuad(
                        verts, tris,
                        new Vector3(d0.x * band.r0, band.y0, d0.y * band.r0),
                        new Vector3(d1.x * band.r0, band.y0, d1.y * band.r0),
                        new Vector3(d1.x * band.r1, band.y1, d1.y * band.r1),
                        new Vector3(d0.x * band.r1, band.y1, d0.y * band.r1),
                        Vector3.up);
                }

                float ro0 = EvalOuterRadius(a0);
                float ro1 = EvalOuterRadius(a1);
                Vector3 q00 = new Vector3(d0.x * 6.90f, 0.020f, d0.y * 6.90f);
                Vector3 q10 = new Vector3(d1.x * 6.90f, 0.020f, d1.y * 6.90f);
                Vector3 q11 = new Vector3(d1.x * ro1,   0.020f, d1.y * ro1);
                Vector3 q01 = new Vector3(d0.x * ro0,   0.020f, d0.y * ro0);
                AppendCollisionQuad(verts, tris, q00, q10, q11, q01, Vector3.up);

                // 外圈悬崖下垂封边裙壁
                Vector3 outHint = new Vector3((d0.x + d1.x) * 0.5f, 0f, (d0.y + d1.y) * 0.5f).normalized;
                AppendCollisionQuad(
                    verts, tris,
                    new Vector3(q01.x, -2.20f, q01.z),
                    new Vector3(q11.x, -2.20f, q11.z),
                    q11,
                    q01,
                    outHint);
            }

            // 从原始网格中仅保留高于+0.09m的护墙、宝箱高台实体、宝箱石座与十字架基座（排除由平滑斜坡BoxCollider承接的三处台阶单砖）
            Vector3[] srcVerts = src.vertices;
            int stoneSub = src.subMeshCount > 1 ? 1 : 0;
            int[] stoneTris = src.GetTriangles(stoneSub);
            int baseIdx = verts.Count;
            verts.AddRange(srcVerts);

            for (int t = 0; t + 2 < stoneTris.Length; t += 3)
            {
                Vector3 v0 = srcVerts[stoneTris[t]];
                Vector3 v1 = srcVerts[stoneTris[t + 1]];
                Vector3 v2 = srcVerts[stoneTris[t + 2]];
                float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));
                if (maxY <= 0.09f)
                {
                    continue;
                }

                Vector3 c = (v0 + v1 + v2) * (1f / 3f);
                bool inEntranceStepTreads = Mathf.Abs(c.x) <= 2.72f && c.z >= -10.72f && c.z <= -7.95f && maxY <= 0.66f;
                bool inChestDaisSteps = c.x >= -4.72f && c.x <= 1.12f && c.z >= 6.95f && c.z <= 8.18f && maxY <= 0.62f;
                bool inRightNarrowSteps = c.x >= 1.14f && c.x <= 3.22f && c.z >= 7.18f && c.z <= 10.90f;
                if (inEntranceStepTreads || inChestDaisSteps || inRightNarrowSteps)
                {
                    continue;
                }

                tris.Add(baseIdx + stoneTris[t]);
                tris.Add(baseIdx + stoneTris[t + 1]);
                tris.Add(baseIdx + stoneTris[t + 2]);
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块四幽暗窄峡谷与C形贴山悬崖路的平滑碰撞网格：平滑并抬升Submesh 0/1连续泥砂路基至石板顶面，保留Submesh 3外侧干砌护墙并过滤墙根绊脚小碎石。</summary>
        private static Mesh BuildCCurveSmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_CCurveRoad");
            Vector3[] workingVerts = src.vertices;
            var tris = new List<int>();

            if (src.subMeshCount > 0)
            {
                int[] gorgeMudTris = src.GetTriangles(0);
                SmoothRibbonSubmeshHeights(workingVerts, gorgeMudTris, liftY: 0.046f, passes: 2);
                tris.AddRange(gorgeMudTris);
            }

            var roadSamplePts = new List<Vector3>(512);
            if (src.subMeshCount > 1)
            {
                int[] ccurveMudTris = src.GetTriangles(1);
                SmoothRibbonSubmeshHeights(workingVerts, ccurveMudTris, liftY: 0.032f, passes: 3);
                tris.AddRange(ccurveMudTris);

                var seen = new HashSet<int>();
                for (int i = 0; i < ccurveMudTris.Length; i += 3)
                {
                    int vi = ccurveMudTris[i];
                    if (seen.Add(vi))
                    {
                        roadSamplePts.Add(workingVerts[vi]);
                    }
                }
            }

            // 保留Submesh 3外缘干砌风化残垣墙体，仅剔除散落进路面的低于路面20厘米的墙根扁碎石片
            if (src.subMeshCount > 3)
            {
                int[] parapetTris = src.GetTriangles(3);
                for (int t = 0; t + 2 < parapetTris.Length; t += 3)
                {
                    Vector3 v0 = workingVerts[parapetTris[t]];
                    Vector3 v1 = workingVerts[parapetTris[t + 1]];
                    Vector3 v2 = workingVerts[parapetTris[t + 2]];
                    Vector3 c = (v0 + v1 + v2) * (1f / 3f);
                    float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));

                    float nearestRoadY = c.y - 1.0f;
                    float bestDistSq = float.PositiveInfinity;
                    for (int s = 0; s < roadSamplePts.Count; s++)
                    {
                        Vector3 rp = roadSamplePts[s];
                        float dx = rp.x - c.x;
                        float dz = rp.z - c.z;
                        float dSq = dx * dx + dz * dz;
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            nearestRoadY = rp.y;
                        }
                    }

                    if (maxY - nearestRoadY >= 0.19f)
                    {
                        tris.Add(parapetTris[t]);
                        tris.Add(parapetTris[t + 1]);
                        tris.Add(parapetTris[t + 2]);
                    }
                }
            }

            return FinalizeSmoothCollisionMesh(dst, new List<Vector3>(workingVerts), tris);
        }

        /// <summary>生成区块五山巅前庭的平滑碰撞网格：直接复用Submesh 0连续无孔洞前庭底衬并抬升+0.032m齐平石板顶面（完整保留右侧下沉观景台开口），仅保留崖边护边条石。</summary>
        private static Mesh BuildSummitForecourtSmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_SummitForecourt");
            Vector3[] srcVerts = src.vertices;
            var verts = new List<Vector3>(srcVerts.Length * 2);
            var tris = new List<int>();

            if (src.subMeshCount > 0)
            {
                int[] mudTris = src.GetTriangles(0);
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    Vector3 v = srcVerts[i];
                    v.y = SummitPlateauY + 0.020f;
                    verts.Add(v);
                }
                tris.AddRange(mudTris);
            }

            if (src.subMeshCount > 1)
            {
                int stoneBase = verts.Count;
                verts.AddRange(srcVerts);
                int[] slabTris = src.GetTriangles(1);
                for (int t = 0; t + 2 < slabTris.Length; t += 3)
                {
                    float maxY = Mathf.Max(
                        srcVerts[slabTris[t]].y,
                        Mathf.Max(srcVerts[slabTris[t + 1]].y, srcVerts[slabTris[t + 2]].y));
                    if (maxY > SummitPlateauY + 0.12f)
                    {
                        tris.Add(stoneBase + slabTris[t]);
                        tris.Add(stoneBase + slabTris[t + 1]);
                        tris.Add(stoneBase + slabTris[t + 2]);
                    }
                }
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块五直径24米同心圆古石砖广场的平滑圆盘碰撞网格（本地Y=+0.020m，与外围山巅前庭平滑碰撞层零高差无缝衔接）。</summary>
        private static Mesh BuildConcentricPlazaSmoothCollisionMesh()
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_ConcentricStonePlaza");
            var verts = new List<Vector3>(260);
            var tris = new List<int>(512);

            const int segs = 64;
            const float radius = 12.02f;
            const float topY = 0.020f;
            const float botY = -0.14f;

            verts.Add(new Vector3(0f, topY, 0f));
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(ang) * radius, topY, Mathf.Sin(ang) * radius));
            }
            for (int i = 0; i < segs; i++)
            {
                int i0 = 1 + i;
                int i1 = 1 + ((i + 1) % segs);
                // 绕+Y朝上顺时针绕序
                tris.Add(0);
                tris.Add(i1);
                tris.Add(i0);
            }
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                AppendCollisionQuad(
                    verts, tris,
                    d0 * radius + Vector3.up * botY,
                    d1 * radius + Vector3.up * botY,
                    d1 * radius + Vector3.up * topY,
                    d0 * radius + Vector3.up * topY,
                    (d0 + d1).normalized);
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块五山巅圆广场入口弧形扇展过渡石坎的无接缝平滑扇面碰撞网格，消除36块扇形薄石板之间的倒角缝隙。</summary>
        private static Mesh BuildEntranceFanStepsSmoothCollisionMesh()
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_EntranceFanSteps");
            var verts = new List<Vector3>(128);
            var tris = new List<int>(256);

            const int arcSegs = 16;
            const float r0 = 5.10f;
            const float rMid = 6.10f;
            const float r1 = 7.18f;
            Vector3 offset = new Vector3(0f, 0f, 6.40f);

            for (int a = 0; a < arcSegs; a++)
            {
                float ang0 = Mathf.Lerp(-35f, 35f, a / (float)arcSegs) * Mathf.Deg2Rad;
                float ang1 = Mathf.Lerp(-35f, 35f, (a + 1) / (float)arcSegs) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Sin(ang0), 0f, -Mathf.Cos(ang0));
                Vector3 d1 = new Vector3(Mathf.Sin(ang1), 0f, -Mathf.Cos(ang1));

                AppendCollisionQuad(
                    verts, tris,
                    offset + d0 * r0   + Vector3.up * 0.018f,
                    offset + d0 * rMid + Vector3.up * 0.028f,
                    offset + d1 * rMid + Vector3.up * 0.028f,
                    offset + d1 * r0   + Vector3.up * 0.018f,
                    Vector3.up);
                AppendCollisionQuad(
                    verts, tris,
                    offset + d0 * rMid + Vector3.up * 0.028f,
                    offset + d0 * r1   + Vector3.up * 0.020f,
                    offset + d1 * r1   + Vector3.up * 0.020f,
                    offset + d1 * rMid + Vector3.up * 0.028f,
                    Vector3.up);
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }

        /// <summary>生成区块五B1马蹄形双层祭祀高台的平滑碰撞网格：将Submesh 0一层台面抬升至+2.572m光滑平面并补齐+3.472m二层光滑台面，保留全部挡土立墙、阶梯护栏与中央石棺基座。</summary>
        private static Mesh BuildSummitB1SanctuarySmoothCollisionMesh(Mesh src)
        {
            Mesh dst = LoadOrCreateSmoothCollisionMeshAsset("CoA_SmoothCol_SummitB1Sanctuary");
            Vector3[] srcVerts = src.vertices;
            var verts = new List<Vector3>(srcVerts.Length * 2 + 16);
            var tris = new List<int>();

            const float tier1Y = 2.55f;
            const float tier2Y = 3.45f;

            // 1. Submesh 0：连续马蹄形一层台面，自2.518m抬升+0.054m至2.572m齐平一层石板顶面（完整覆盖雨水浅池空缺）
            if (src.subMeshCount > 0)
            {
                int[] mortarTris = src.GetTriangles(0);
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    Vector3 v = srcVerts[i];
                    v.y = tier1Y + 0.022f;
                    verts.Add(v);
                }
                tris.AddRange(mortarTris);
            }

            // 二层圣坛光滑连续顶面（x=-5.30..+5.30, z=-14.60..-7.58, y=3.472m）
            AppendCollisionQuad(
                verts, tris,
                new Vector3(-5.30f, tier2Y + 0.022f, -14.60f),
                new Vector3(-5.30f, tier2Y + 0.022f,  -7.58f),
                new Vector3( 5.30f, tier2Y + 0.022f,  -7.58f),
                new Vector3( 5.30f, tier2Y + 0.022f, -14.60f),
                Vector3.up);

            // 2. Submesh 1：保留前挡土墙、左右封墙、12级大石阶两侧护栏墙、二层台基立壁与中央双阶石棺座，剔除台面碎石砖与两段阶梯踏步单砖
            if (src.subMeshCount > 1)
            {
                int stoneBase = verts.Count;
                verts.AddRange(srcVerts);
                int[] stoneTris = src.GetTriangles(1);

                float EvalFrontWallZ(float lx)
                {
                    float ax = Mathf.Abs(lx);
                    if (ax <= 3.65f)
                    {
                        return -5.25f;
                    }
                    if (ax <= 9.65f)
                    {
                        return Mathf.Lerp(-5.25f, -1.25f, (ax - 3.65f) / 6.0f);
                    }
                    return -1.25f;
                }

                for (int t = 0; t + 2 < stoneTris.Length; t += 3)
                {
                    Vector3 v0 = srcVerts[stoneTris[t]];
                    Vector3 v1 = srcVerts[stoneTris[t + 1]];
                    Vector3 v2 = srcVerts[stoneTris[t + 2]];
                    Vector3 c = (v0 + v1 + v2) * (1f / 3f);
                    float minY = Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y));
                    float maxY = Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y));

                    bool inMainStairTreads = Mathf.Abs(c.x) <= 3.68f && c.z >= -5.30f && c.z <= 0.42f;
                    bool inTier2StairTreads = Mathf.Abs(c.x) <= 3.70f && c.z >= -7.65f && c.z <= -5.98f;
                    if (inMainStairTreads || inTier2StairTreads)
                    {
                        continue;
                    }

                    float fz = EvalFrontWallZ(c.x);
                    bool isTier1FloorSlab = c.z < fz - 0.16f && minY >= tier1Y - 0.06f && maxY <= tier1Y + 0.065f;
                    bool isTier2FloorSlab = Mathf.Abs(c.x) < 5.15f && c.z >= -14.50f && c.z <= -7.55f && minY >= tier2Y - 0.06f && maxY <= tier2Y + 0.065f;
                    if (isTier1FloorSlab || isTier2FloorSlab)
                    {
                        continue;
                    }

                    tris.Add(stoneBase + stoneTris[t]);
                    tris.Add(stoneBase + stoneTris[t + 1]);
                    tris.Add(stoneBase + stoneTris[t + 2]);
                }
            }

            return FinalizeSmoothCollisionMesh(dst, verts, tris);
        }
    }
}
