using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责《灰烬墓地》区块二“上下双层中央谷地”1:1高细节组装的分部类（严格对齐重新绘制且四视角100%结构同步的双层中央谷地概念图）。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>铁栅栏尖拱短残墙专用的深黑锻铁材质缓存引用。</summary>
        private static Material s_DarkWroughtIronGrateMat;

        /// <summary>创建或获取深灰黑哑光锻铁栅栏材质。</summary>
        private static Material GetOrCreateDarkWroughtIronMaterial()
        {
            if (s_DarkWroughtIronGrateMat != null)
            {
                return s_DarkWroughtIronGrateMat;
            }
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_DarkWroughtIronGrate.mat";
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
            mat.SetColor("_BaseColor", new Color(0.12f, 0.13f, 0.14f, 1f));
            mat.SetFloat("_Metallic", 0.55f);
            mat.SetFloat("_Smoothness", 0.28f);
            EditorUtility.SetDirty(mat);
            s_DarkWroughtIronGrateMat = mat;
            return mat;
        }

        /// <summary>
        /// 为中央谷地北侧无顶哥特大教堂（X=-47.0..-24.5, Z=+5.85..+17.15）生成4道横跨敞口中殿上空的弯曲露骨哥特石拱肋（含中段崩断缺口与东端不对称断肋，强化百年坍塌废墟感）。
        /// </summary>
        private static GameObject CreateExposedCathedralVaultRibs(Transform parent, string objName)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_CathedralVaultRibs";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ribXs = { -44.2f, -38.4f, -32.6f, -26.8f };
            const float zSouth = 6.05f;
            const float zNorth = 16.95f;
            const float zMid = 11.50f;
            const float halfSpan = (zNorth - zSouth) * 0.5f;
            const float springY = 7.45f;
            const float riseY = 5.85f;
            const int archSegs = 16;

            for (int r = 0; r < ribXs.Length; r++)
            {
                float rx = ribXs[r];

                Vector2 EvalRibYZ(float u)
                {
                    float au = Mathf.Abs(u);
                    float maxP = Mathf.Sqrt(1.28f * 1.28f - 0.28f * 0.28f);
                    float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.28f * 1.28f - (au + 0.28f) * (au + 0.28f))) / maxP);
                    return new Vector2(zMid + u * halfSpan, springY + riseY * ny);
                }

                for (int s = 0; s < archSegs; s++)
                {
                    // 第3榀拱肋（r==2）拱顶中央崩塌缺失，第4榀拱肋（r==3）南半侧坍塌仅余残根与北半拱
                    if (r == 2 && s >= 6 && s <= 9)
                    {
                        continue;
                    }
                    if (r == 3 && s >= 3 && s <= 8)
                    {
                        continue;
                    }

                    float u0 = Mathf.Lerp(-1f, 1f, s / (float)archSegs);
                    float u1 = Mathf.Lerp(-1f, 1f, (s + 1) / (float)archSegs);
                    Vector2 p0 = EvalRibYZ(u0);
                    Vector2 p1 = EvalRibYZ(u1);
                    Vector2 pm = (p0 + p1) * 0.5f;
                    float len = Vector2.Distance(p0, p1) + 0.04f;
                    float pitchDeg = -Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(rx, pm.y, pm.x), Quaternion.Euler(pitchDeg, 0f, 0f), new Vector3(0.42f, 0.36f, len), 0.28f);
                    if ((s + r) % 3 != 0)
                    {
                        AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(rx, pm.y + 0.22f, pm.x), Quaternion.Euler(pitchDeg, 0f, 0f), new Vector3(0.54f, 0.16f, len + 0.02f), 0.28f);
                    }
                }

                if (r <= 1)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(rx, springY + riseY + 0.12f, zMid), Quaternion.identity, new Vector3(0.64f, 0.56f, 0.64f), 0.28f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateGothicAshlarStoneMaterial();
            return go;
        }

        /// <summary>
        /// 构建紧连哥特大教堂东北侧的“八角形露骨弯肋洗礼堂”（8面条石围墙、束柱墩、尖拱门窗、局部坍塌断口及顶部带残缺断肋的露骨石穹肋）。
        /// </summary>
        private static GameObject CreateOctagonalOpenRibbedBaptistery(
            Transform parent,
            string objName,
            Vector3 baseCenterWorld)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_OctagonalBaptistery";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int sides = 8;
            const float radius = 4.65f;
            const float wallH = 5.85f;
            const float wallThick = 0.62f;
            const float domeRise = 4.15f;
            const float oculusRad = 1.05f;

            var corners = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = ((i + 0.5f) / sides) * Mathf.PI * 2f;
                corners[i] = new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
            }

            for (int i = 0; i < sides; i++)
            {
                Vector3 cA = corners[i];
                Vector3 cB = corners[(i + 1) % sides];
                Vector3 mid = (cA + cB) * 0.5f;
                Vector3 edgeDir = (cB - cA).normalized;
                Vector3 outN = new Vector3(mid.x, 0f, mid.z).normalized;
                float edgeLen = Vector3.Distance(cA, cB);
                Quaternion wallRot = Quaternion.LookRotation(edgeDir, Vector3.up);

                // 转角八棱阶梯束柱墩与高低错落残损柱头
                float pierTopH = (i == 2 || i == 5) ? (wallH - 0.55f) : (wallH + 0.22f);
                Quaternion pierRot = Quaternion.LookRotation(new Vector3(cA.x, 0f, cA.z).normalized, Vector3.up);
                AppendOrientedStoneBox(verts, norms, uvs, tris, cA + new Vector3(0f, pierTopH * 0.5f, 0f), pierRot, new Vector3(0.68f, pierTopH, 0.82f), 0.28f);
                AppendOrientedStoneBox(verts, norms, uvs, tris, cA + new Vector3(0f, 0.28f, 0f), pierRot, new Vector3(0.84f, 0.56f, 0.96f), 0.28f);
                if (i != 2 && i != 5)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, cA + new Vector3(0f, wallH + 0.14f, 0f), pierRot, new Vector3(0.82f, 0.28f, 0.92f), 0.28f);
                }

                bool isDoorBay = (outN.z < -0.75f);
                bool hasWindow = !isDoorBay && (i % 2 == 1);
                bool isCollapsedWall = (i == 2);

                if (isDoorBay)
                {
                    float sideW = (edgeLen - 1.75f) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid - edgeDir * (0.875f + sideW * 0.5f) + Vector3.up * (wallH * 0.5f), wallRot, new Vector3(wallThick, wallH, sideW + 0.08f), 0.28f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + edgeDir * (0.875f + sideW * 0.5f) + Vector3.up * (wallH * 0.5f), wallRot, new Vector3(wallThick, wallH, sideW + 0.08f), 0.28f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + Vector3.up * (wallH - 0.95f), wallRot, new Vector3(wallThick, 1.90f, 1.85f), 0.28f);
                }
                else if (hasWindow)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + Vector3.up * 1.15f, wallRot, new Vector3(wallThick, 2.30f, edgeLen + 0.06f), 0.28f);
                    float jambW = (edgeLen - 1.35f) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid - edgeDir * (0.675f + jambW * 0.5f) + Vector3.up * 3.85f, wallRot, new Vector3(wallThick, 3.15f, jambW + 0.06f), 0.28f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + edgeDir * (0.675f + jambW * 0.5f) + Vector3.up * 3.85f, wallRot, new Vector3(wallThick, 3.15f, jambW + 0.06f), 0.28f);
                    if (i != 5)
                    {
                        AppendOrientedStoneBox(verts, norms, uvs, tris, mid + Vector3.up * (wallH - 0.35f), wallRot, new Vector3(wallThick, 0.70f, edgeLen + 0.06f), 0.28f);
                        AppendOrientedStoneBox(verts, norms, uvs, tris, mid + Vector3.up * 3.85f, wallRot, new Vector3(0.22f, 3.05f, 0.14f), 0.30f);
                    }
                }
                else if (isCollapsedWall)
                {
                    // 东侧一面墙体上部呈4级阶梯状崩缺坍塌，打破完整八棱筒的新建感
                    for (int st = 0; st < 4; st++)
                    {
                        float t0 = st / 4f;
                        float t1 = (st + 1) / 4f;
                        float segW = edgeLen * 0.25f + 0.02f;
                        float hCol = wallH - (1.85f - Mathf.Abs(st - 1.5f) * 0.68f);
                        Vector3 colMid = Vector3.Lerp(cA, cB, (t0 + t1) * 0.5f) + Vector3.up * (hCol * 0.5f);
                        AppendOrientedStoneBox(verts, norms, uvs, tris, colMid, wallRot, new Vector3(wallThick, hCol, segW), 0.28f);
                    }
                }
                else
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + Vector3.up * (wallH * 0.5f), wallRot, new Vector3(wallThick, wallH, edgeLen + 0.06f), 0.28f);
                }

                // 中腰线与局部残缺顶檐压顶圈梁
                AppendOrientedStoneBox(verts, norms, uvs, tris, mid + outN * 0.06f + Vector3.up * 2.32f, wallRot, new Vector3(wallThick + 0.18f, 0.20f, edgeLen + 0.12f), 0.28f);
                if (!isCollapsedWall && i != 5)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, mid + outN * 0.08f + Vector3.up * (wallH + 0.12f), wallRot, new Vector3(wallThick + 0.24f, 0.26f, edgeLen + 0.18f), 0.28f);
                }

                // 8道向中心圆环弯拱合拢的露骨石穹肋（其中第2、第5道穹肋半途崩断，塑造沧桑残破穹顶骨架！）
                Vector3 radialDir = new Vector3(cA.x, 0f, cA.z).normalized;
                const int ribSegs = 9;
                int maxRibSeg = (i == 2) ? 4 : ((i == 5) ? 5 : ribSegs);
                for (int rs = 0; rs < maxRibSeg; rs++)
                {
                    float t0 = rs / (float)ribSegs;
                    float t1 = (rs + 1) / (float)ribSegs;
                    float r0 = Mathf.Lerp(radius - 0.08f, oculusRad, t0);
                    float r1 = Mathf.Lerp(radius - 0.08f, oculusRad, t1);
                    float y0 = wallH + 0.20f + Mathf.Sin(t0 * Mathf.PI * 0.5f) * domeRise;
                    float y1 = wallH + 0.20f + Mathf.Sin(t1 * Mathf.PI * 0.5f) * domeRise;
                    Vector3 p0 = radialDir * r0 + Vector3.up * y0;
                    Vector3 p1 = radialDir * r1 + Vector3.up * y1;
                    Vector3 pm = (p0 + p1) * 0.5f;
                    float segLen = Vector3.Distance(p0, p1) + 0.04f;
                    Quaternion ribRot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, pm, ribRot, new Vector3(0.34f, 0.38f, segLen), 0.30f);
                }

                // 穹顶中心圆环石箍（缺口一格与断肋呼应）
                if (i != 2)
                {
                    Vector3 ringA = new Vector3(corners[i].x, 0f, corners[i].z).normalized * oculusRad + Vector3.up * (wallH + 0.20f + domeRise);
                    Vector3 ringB = new Vector3(corners[(i + 1) % sides].x, 0f, corners[(i + 1) % sides].z).normalized * oculusRad + Vector3.up * (wallH + 0.20f + domeRise);
                    Vector3 ringM = (ringA + ringB) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, tris, ringM, Quaternion.LookRotation((ringB - ringA).normalized, Vector3.up), new Vector3(0.36f, 0.38f, Vector3.Distance(ringA, ringB) + 0.06f), 0.30f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = baseCenterWorld;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateGothicAshlarStoneMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建洗礼堂前方“带锻铁竖栅栏尖拱门的阶梯崩裂短石墙”双子网格（Submesh 0 条石与尖拱残墙，Submesh 1 锻铁竖栅与横档，1:1还原四视角概念图）。
        /// </summary>
        private static GameObject CreateIronGratedRuinedArchWall(
            Transform parent,
            string objName,
            Vector3 baseCenterWorld,
            Quaternion worldRot)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_IronGratedArchWall";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisStone = new List<int>();
            var trisIron = new List<int>();

            const float clearW = 2.05f;
            const float hw = clearW * 0.5f;
            const float springH = 2.35f;
            const float archRise = 1.35f;
            const float wallThick = 0.68f;

            // 左右阶梯状崩裂残砖翼墙（逐皮退缩，绝非平切矩形！）
            for (int row = 0; row < 14; row++)
            {
                float ry = (row + 0.5f) * 0.34f;
                float leftMax = (row < 11) ? 2.75f : (2.75f - (row - 10) * 0.42f);
                float rightMax = (row < 8) ? 2.95f : (2.95f - (row - 7) * 0.36f);

                float archHalfAtRow = 0f;
                if (ry < springH)
                {
                    archHalfAtRow = hw + 0.18f;
                }
                else if (ry < springH + archRise + 0.25f)
                {
                    float ny = Mathf.Clamp01((ry - springH) / (archRise + 0.25f));
                    archHalfAtRow = (hw + 0.18f) * Mathf.Max(0f, 1f - ny * ny * 0.92f);
                }

                if (leftMax > archHalfAtRow + 0.18f)
                {
                    float cx = -(leftMax + archHalfAtRow) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cx, ry, 0f), Quaternion.identity, new Vector3(leftMax - archHalfAtRow, 0.32f, wallThick), 0.28f);
                }
                if (rightMax > archHalfAtRow + 0.18f)
                {
                    float cx = +(rightMax + archHalfAtRow) * 0.5f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cx, ry, 0f), Quaternion.identity, new Vector3(rightMax - archHalfAtRow, 0.32f, wallThick), 0.28f);
                }
            }

            // 尖拱门框双侧束柱与双层凸出尖拱石券
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-hw - 0.14f, springH * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, springH, wallThick + 0.14f), 0.28f);
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(+hw + 0.14f, springH * 0.5f, 0f), Quaternion.identity, new Vector3(0.28f, springH, wallThick + 0.14f), 0.28f);
            const int aSegs = 14;
            for (int i = 0; i < aSegs; i++)
            {
                float u0 = Mathf.Lerp(-1f, 1f, i / (float)aSegs);
                float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)aSegs);
                Vector2 Pt(float u)
                {
                    float au = Mathf.Abs(u);
                    float maxP = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                    float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (au + 0.25f) * (au + 0.25f))) / maxP);
                    return new Vector2(u * (hw + 0.10f), springH + archRise * ny);
                }
                Vector2 a = Pt(u0);
                Vector2 b = Pt(u1);
                Vector2 m = (a + b) * 0.5f;
                float len = Vector2.Distance(a, b) + 0.04f;
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(m.x, m.y + 0.08f, 0f), Quaternion.Euler(0f, 0f, ang), new Vector3(len, 0.24f, wallThick + 0.16f), 0.28f);
            }

            // 拱门内7根锻铁竖栅条与3道锻铁横梁（其中1根竖条锈断缺失，增强残垣质感）
            const int barCount = 7;
            for (int b = 0; b < barCount; b++)
            {
                float u = Mathf.Lerp(-0.82f, 0.82f, b / (float)(barCount - 1));
                float au = Mathf.Abs(u);
                float maxP = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (au + 0.25f) * (au + 0.25f))) / maxP);
                float barTop = (b == 4) ? 1.72f : (springH + archRise * ny - 0.05f);
                AppendOrientedStoneBox(verts, norms, uvs, trisIron, new Vector3(u * hw, barTop * 0.5f, 0f), Quaternion.identity, new Vector3(0.055f, barTop, 0.055f), 0.5f);
            }
            foreach (float hy in new[] { 0.85f, 1.75f, 2.32f })
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisIron, new Vector3(0f, hy, 0f), Quaternion.identity, new Vector3(clearW + 0.08f, 0.06f, 0.07f), 0.5f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisStone, 0);
            mesh.SetTriangles(trisIron, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = baseCenterWorld;
            go.transform.rotation = worldRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateGothicAshlarStoneMaterial(), GetOrCreateDarkWroughtIronMaterial() };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建东侧弧形山湾紧凑“4级半圆弧形雕凿石阶台 + 3跨参差崩缺弧形哥特尖拱残廊”双子网格（严格匹配真实地形比例与四视角概念图东端收束地标）。
        /// </summary>
        private static GameObject CreateCurvedEastBayArcadeAndSteps(
            Transform parent,
            string objName,
            Vector3 centerWorld,
            Vector3 faceValleyDirXZ)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_CurvedEastBay";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMortar = new List<int>();
            var trisStone = new List<int>();

            const float platRise = 0.88f;
            const float innerPlatR = 4.65f;
            const int stepCount = 4;
            const int arcSlices = 20;

            for (int st = 0; st < stepCount; st++)
            {
                float rOut = innerPlatR + (stepCount - st) * 0.47f;
                float rIn = (st == stepCount - 1) ? 0.25f : (rOut - 0.50f);
                float yTop = ((st + 1) / (float)stepCount) * platRise;

                for (int s = 0; s < arcSlices; s++)
                {
                    float a0 = Mathf.Lerp(-84f, 84f, s / (float)arcSlices) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(-84f, 84f, (s + 1) / (float)arcSlices) * Mathf.Deg2Rad;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                    Vector3 d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));

                    if (st < stepCount - 1)
                    {
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            d0 * rIn, d0 * rOut, d1 * rOut, d1 * rIn,
                            -0.25f, yTop + ((s % 2) * 0.01f), 0.022f, 14100 + st * 31 + s, 0.28f);
                    }
                }
            }

            for (int s = 0; s < 24; s++)
            {
                float a0 = (s / 24f) * Mathf.PI * 2f;
                float a1 = ((s + 1) / 24f) * Mathf.PI * 2f;
                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(0f, platRise - 0.03f, 0f),
                    new Vector3(Mathf.Sin(a0) * innerPlatR, platRise - 0.03f, Mathf.Cos(a0) * innerPlatR),
                    new Vector3(Mathf.Sin(a1) * innerPlatR, platRise - 0.03f, Mathf.Cos(a1) * innerPlatR),
                    new Vector3(0f, platRise - 0.03f, 0f),
                    Vector2.zero, Vector2.right, Vector2.one, Vector2.zero, Vector3.up);
            }
            for (float gx = -4.2f; gx < 4.2f; gx += 1.15f)
            {
                for (float gz = -4.2f; gz < 4.2f; gz += 1.15f)
                {
                    Vector2 m = new Vector2(gx + 0.57f, gz + 0.57f);
                    if (m.magnitude > innerPlatR - 0.32f) continue;
                    int hSeed = 14300 + Mathf.Abs(Mathf.RoundToInt(gx * 29f + gz * 53f));
                    if (Vector2.Distance(m, new Vector2(0.8f, 1.1f)) < 1.35f && StrataHash01(hSeed) > 0.4f) continue;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(gx + 0.03f, 0f, gz + 0.03f),
                        new Vector3(gx + 0.03f, 0f, gz + 1.12f),
                        new Vector3(gx + 1.12f, 0f, gz + 1.12f),
                        new Vector3(gx + 1.12f, 0f, gz + 0.03f),
                        -0.25f, platRise + 0.02f + (StrataHash01(hSeed + 3) - 0.5f) * 0.02f, 0.024f, hSeed, 0.28f);
                }
            }

            const float arcR = 4.15f;
            float[] pierDegs = { 117f, 159f, 201f, 243f };
            float[] pierHeights = { 4.35f, 4.75f, 4.45f, 3.85f };
            for (int p = 0; p < pierDegs.Length; p++)
            {
                float rad = pierDegs[p] * Mathf.Deg2Rad;
                Vector3 pPos = new Vector3(Mathf.Sin(rad) * arcR, 0f, Mathf.Cos(rad) * arcR);
                Quaternion pRot = Quaternion.LookRotation(-pPos.normalized, Vector3.up);
                float ph = pierHeights[p];
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, pPos + Vector3.up * (platRise + 0.24f), pRot, new Vector3(0.86f, 0.48f, 0.92f), 0.28f);
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, pPos + Vector3.up * (platRise + 0.48f + ph * 0.5f), pRot, new Vector3(0.66f, ph, 0.76f), 0.28f);
                if (p != 3)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, pPos + Vector3.up * (platRise + 0.52f + ph), pRot, new Vector3(0.84f, 0.26f, 0.90f), 0.28f);
                }
            }

            for (int bay = 0; bay < 3; bay++)
            {
                float dA = pierDegs[bay] + 4f;
                float dB = pierDegs[bay + 1] - 4f;
                const int bSegs = 12;
                for (int i = 0; i < bSegs; i++)
                {
                    // 第3跨右半侧尖拱顶部坍塌敞口，避免整排弧墙平直如新
                    if (bay == 2 && i >= 6 && i <= 10)
                    {
                        continue;
                    }

                    float u0 = Mathf.Lerp(-1f, 1f, i / (float)bSegs);
                    float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)bSegs);
                    float deg0 = Mathf.Lerp(dA, dB, (u0 + 1f) * 0.5f) * Mathf.Deg2Rad;
                    float deg1 = Mathf.Lerp(dA, dB, (u1 + 1f) * 0.5f) * Mathf.Deg2Rad;

                    float EvalY(float u)
                    {
                        float au = Mathf.Abs(u);
                        float maxP = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                        float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (au + 0.25f) * (au + 0.25f))) / maxP);
                        return platRise + 3.45f + 1.65f * ny;
                    }

                    Vector3 p0 = new Vector3(Mathf.Sin(deg0) * arcR, EvalY(u0), Mathf.Cos(deg0) * arcR);
                    Vector3 p1 = new Vector3(Mathf.Sin(deg1) * arcR, EvalY(u1), Mathf.Cos(deg1) * arcR);
                    Vector3 pm = (p0 + p1) * 0.5f;
                    float len = Vector3.Distance(p0, p1) + 0.04f;
                    Quaternion segRot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, pm, segRot, new Vector3(0.62f, 0.26f, len), 0.28f);

                    float stepJag = ((i + bay * 3) % 3) * 0.24f + (bay == 0 && i < 4 ? 0.42f : 0f);
                    float topCorniceY = platRise + 5.56f - stepJag;
                    if (bay != 2 && topCorniceY > pm.y + 0.22f)
                    {
                        Vector3 horizM = new Vector3(pm.x, (pm.y + 0.16f + topCorniceY) * 0.5f, pm.z);
                        Quaternion hRot = Quaternion.LookRotation(new Vector3(p1.x - p0.x, 0f, p1.z - p0.z).normalized, Vector3.up);
                        AppendOrientedStoneBox(verts, norms, uvs, trisStone, horizM, hRot, new Vector3(0.56f, topCorniceY - (pm.y + 0.16f), Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z)) + 0.04f), 0.28f);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMortar, 0);
            mesh.SetTriangles(trisStone, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = centerWorld;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(faceValleyDirXZ.x, 0f, faceValleyDirXZ.z).normalized, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateDarkCreviceMortarMaterial(), GetOrCreateGothicAshlarStoneMaterial() };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建1:1米制等比UV、分区严密无重叠、带真实阶梯崩塌断口与残缺辐条玫瑰圆窗的北侧哥特大教堂西立面网格（彻底消除左右窗墙横向挤压、扶壁柱纵向拉伸、玫瑰窗矩形漏空与崭新三角山墙问题）。
        /// </summary>
        private static GameObject CreateRuinedCathedralWestFacade(
            Transform parent,
            string objName,
            Vector3 baseCenterWorld)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_RuinedCathedralWestFacade";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMain = new List<int>();
            var trisTrim = new List<int>();
            const float uvScale = 0.28f;

            // 本地坐标与世界方向一致：-X朝西（正立面外侧），+X朝东（中殿室内，严格止于x=-0.02避免与X=-46.98侧墙重叠），+Z朝北（图2左侧），-Z朝南（图2右侧）
            void MainBoxBounds(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisMain,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity,
                    new Vector3(x1 - x0, y1 - y0, z1 - z0),
                    uvScale);
            }

            void TrimBoxBounds(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(
                    verts, norms, uvs, trisTrim,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity,
                    new Vector3(x1 - x0, y1 - y0, z1 - z0),
                    uvScale);
            }

            Vector2 EvalPointedArchZY(float u, float zCenter, float halfSpan, float springY, float archRise)
            {
                float au = Mathf.Abs(u);
                float maxP = Mathf.Sqrt(1.26f * 1.26f - 0.26f * 0.26f);
                float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.26f * 1.26f - (au + 0.26f) * (au + 0.26f))) / maxP);
                return new Vector2(zCenter + u * halfSpan, springY + archRise * ny);
            }

            // 1. 四座等比无拉伸哥特三退阶扶壁柱（严格占用独立Z区间：[-6.12,-5.24]、[-2.56,-1.78]、[+1.78,+2.56]、[+5.24,+6.12]，零穿插！）
            void BuildSteppedFacadePier(float z0, float z1, float tier1Top, float tier2Top, float tier3Top, int capType)
            {
                float zc = (z0 + z1) * 0.5f;
                float zw = z1 - z0;
                MainBoxBounds(-1.12f, -0.02f, -0.35f, 0.55f, z0 - 0.05f, z1 + 0.05f);
                MainBoxBounds(-1.02f, -0.02f, 0.55f, tier1Top, z0, z1);
                TrimBoxBounds(-1.06f, -0.78f, tier1Top, tier1Top + 0.24f, z0 - 0.03f, z1 + 0.03f);

                MainBoxBounds(-0.82f, -0.02f, tier1Top + 0.24f, tier2Top, zc - zw * 0.46f, zc + zw * 0.46f);
                TrimBoxBounds(-0.86f, -0.60f, tier2Top, tier2Top + 0.22f, zc - zw * 0.48f, zc + zw * 0.48f);

                if (capType == 0)
                {
                    // 南外角柱（图2最右侧）：上部坍塌呈3级不对称参差断石，不再放置崭新尖锥
                    MainBoxBounds(-0.64f, -0.02f, tier2Top + 0.22f, tier3Top, zc, zc + zw * 0.43f);
                    MainBoxBounds(-0.64f, -0.02f, tier2Top + 0.22f, tier3Top - 0.52f, zc - zw * 0.43f, zc);
                    MainBoxBounds(-0.56f, -0.14f, tier3Top, tier3Top + 0.32f, zc + 0.05f, zc + zw * 0.38f);
                }
                else if (capType == 1)
                {
                    // 南内柱：残损半截八棱石塔墩冠
                    MainBoxBounds(-0.64f, -0.02f, tier2Top + 0.22f, tier3Top, zc - zw * 0.43f, zc + zw * 0.43f);
                    TrimBoxBounds(-0.68f, -0.02f, tier3Top, tier3Top + 0.22f, zc - zw * 0.46f, zc + zw * 0.46f);
                    MainBoxBounds(-0.56f, -0.10f, tier3Top + 0.22f, tier3Top + 0.78f, zc - zw * 0.32f, zc + zw * 0.32f);
                    MainBoxBounds(-0.48f, -0.18f, tier3Top + 0.78f, tier3Top + 1.12f, zc - zw * 0.10f, zc + zw * 0.26f);
                }
                else if (capType == 2)
                {
                    // 北内柱：保留较高风化哥特折尖小塔，但塔尖崩断缺角，与南内柱形成高低不对称废墟剪影
                    MainBoxBounds(-0.64f, -0.02f, tier2Top + 0.22f, tier3Top, zc - zw * 0.43f, zc + zw * 0.43f);
                    TrimBoxBounds(-0.68f, -0.02f, tier3Top, tier3Top + 0.22f, zc - zw * 0.46f, zc + zw * 0.46f);
                    for (int st = 0; st < 5; st++)
                    {
                        float frac = st / 5f;
                        float halfS = Mathf.Lerp(zw * 0.34f, zw * 0.12f, frac);
                        float yB = tier3Top + 0.22f + st * 0.34f;
                        MainBoxBounds(-0.34f - halfS, -0.34f + halfS, yB, yB + 0.34f, zc - halfS, zc + halfS);
                    }
                }
                else
                {
                    // 北外角柱（图2最左侧）：阶梯风化残冠
                    MainBoxBounds(-0.64f, -0.02f, tier2Top + 0.22f, tier3Top, zc - zw * 0.43f, zc + zw * 0.43f);
                    TrimBoxBounds(-0.68f, -0.02f, tier3Top, tier3Top + 0.20f, zc - zw * 0.45f, zc + zw * 0.45f);
                    MainBoxBounds(-0.56f, -0.08f, tier3Top + 0.20f, tier3Top + 0.62f, zc - zw * 0.32f, zc + zw * 0.12f);
                }
            }

            BuildSteppedFacadePier(-6.12f, -5.24f, 3.55f, 6.95f, 8.65f, capType: 0);
            BuildSteppedFacadePier(-2.56f, -1.78f, 4.05f, 7.65f, 10.45f, capType: 1);
            BuildSteppedFacadePier(+1.78f, +2.56f, 4.05f, 7.65f, 11.15f, capType: 2);
            BuildSteppedFacadePier(+5.24f, +6.12f, 3.65f, 7.15f, 9.85f, capType: 3);

            // 2. 左右两侧等比修长哥特柳叶尖拱窗翼墙（严格填在[-5.24,-2.56]与[+2.56,+5.24]内，100%消除0.45倍横向挤压变形！）
            void BuildFlankingLancetBay(float zMin, float zMax, bool isSouthCollapsedSide)
            {
                float zMid = (zMin + zMax) * 0.5f;
                const float clearHalfW = 0.74f; // 净宽1.48m，高宽比真实协调
                const float sillY = 1.18f;
                const float springY = 4.58f;
                const float archRise = 1.86f;

                // 窗台以下实心条石裙墙与外挑斜角窗台石
                MainBoxBounds(-0.50f, -0.02f, -0.35f, sillY - 0.12f, zMin, zMax);
                TrimBoxBounds(-0.58f, -0.02f, sillY - 0.12f, sillY, zMin, zMax);

                // 窗洞左右实心侧垛与内退雕花窗框束柱
                MainBoxBounds(-0.50f, -0.02f, sillY, springY + 0.06f, zMin, zMid - clearHalfW - 0.14f);
                MainBoxBounds(-0.50f, -0.02f, sillY, springY + 0.06f, zMid + clearHalfW + 0.14f, zMax);
                TrimBoxBounds(-0.54f, -0.02f, sillY, springY + 0.06f, zMid - clearHalfW - 0.14f, zMid - clearHalfW);
                TrimBoxBounds(-0.54f, -0.02f, sillY, springY + 0.06f, zMid + clearHalfW, zMid + clearHalfW + 0.14f);

                // 双层凸出哥特尖拱窗券 + 拱肩上方参差阶梯崩塌条石墙顶
                const int lSegs = 14;
                for (int i = 0; i < lSegs; i++)
                {
                    float u0 = Mathf.Lerp(-1f, 1f, i / (float)lSegs);
                    float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)lSegs);
                    Vector2 p0 = EvalPointedArchZY(u0, zMid, clearHalfW + 0.05f, springY, archRise);
                    Vector2 p1 = EvalPointedArchZY(u1, zMid, clearHalfW + 0.05f, springY, archRise);
                    Vector2 pm = (p0 + p1) * 0.5f;
                    float segLen = Vector2.Distance(p0, p1) + 0.04f;
                    float pitch = -Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.28f, pm.y + 0.09f, pm.x), Quaternion.Euler(pitch, 0f, 0f), new Vector3(0.54f, 0.20f, segLen), uvScale);
                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.31f, pm.y + 0.25f, pm.x), Quaternion.Euler(pitch, 0f, 0f), new Vector3(0.60f, 0.14f, segLen + 0.04f), uvScale);
                }

                // 拱外侧至zMin/zMax及顶部的阶梯状崩裂砌体（南翼自内向外阶梯坍塌斜降2米，北翼带局部残缺垛口）
                const int wallCols = 8;
                for (int c = 0; c < wallCols; c++)
                {
                    float cz0 = Mathf.Lerp(zMin, zMax, c / (float)wallCols);
                    float cz1 = Mathf.Lerp(zMin, zMax, (c + 1) / (float)wallCols);
                    float czMid = (cz0 + cz1) * 0.5f;

                    float colBotY = springY + 0.04f;
                    float relU = (czMid - zMid) / (clearHalfW + 0.16f);
                    if (Mathf.Abs(relU) < 1.0f)
                    {
                        colBotY = EvalPointedArchZY(relU, zMid, clearHalfW + 0.16f, springY, archRise).y + 0.28f;
                    }

                    float colTopY;
                    if (isSouthCollapsedSide)
                    {
                        // 南翼（图2右侧）：c=0靠外角低至7.85m，c=7靠内柱高9.85m，逐列呈真实条石阶梯断口
                        float tIn = (c + 0.5f) / wallCols;
                        colTopY = Mathf.Lerp(7.80f, 9.85f, tIn) + ((c % 2 == 0) ? 0.18f : -0.16f);
                    }
                    else
                    {
                        // 北翼（图2左侧）：总体保留至9.7..10.3m，中段崩缺一处深凹口
                        float notch = (c == 3 || c == 4) ? -0.68f : ((c % 2 == 0) ? 0.18f : -0.14f);
                        colTopY = 10.05f + notch;
                    }

                    MainBoxBounds(-0.50f, -0.02f, colBotY, colTopY, cz0, cz1);
                }

                // 窗内细石中梃与子拱残迹：北翼保留中梃与左半子券，南翼中梃折断仅余半截残桩，凸显真实废墟非对称感
                if (isSouthCollapsedSide)
                {
                    TrimBoxBounds(-0.34f, -0.14f, sillY, sillY + 1.15f, zMid - 0.09f, zMid + 0.09f);
                }
                else
                {
                    TrimBoxBounds(-0.34f, -0.14f, sillY, springY + 0.35f, zMid - 0.09f, zMid + 0.09f);
                    for (int k = 0; k < 5; k++)
                    {
                        float uA = Mathf.Lerp(-1f, 1f, k / 5f);
                        float uB = Mathf.Lerp(-1f, 1f, (k + 1) / 5f);
                        Vector2 q0 = EvalPointedArchZY(uA, zMid + clearHalfW * 0.5f, clearHalfW * 0.46f, springY - 0.25f, 0.72f);
                        Vector2 q1 = EvalPointedArchZY(uB, zMid + clearHalfW * 0.5f, clearHalfW * 0.46f, springY - 0.25f, 0.72f);
                        Vector2 qm = (q0 + q1) * 0.5f;
                        float qLen = Vector2.Distance(q0, q1) + 0.03f;
                        float qPitch = -Mathf.Atan2(q1.y - q0.y, q1.x - q0.x) * Mathf.Rad2Deg;
                        AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.24f, qm.y, qm.x), Quaternion.Euler(qPitch, 0f, 0f), new Vector3(0.28f, 0.14f, qLen), uvScale);
                    }
                }
            }

            BuildFlankingLancetBay(-5.24f, -2.56f, isSouthCollapsedSide: true);
            BuildFlankingLancetBay(+2.56f, +5.24f, isSouthCollapsedSide: false);

            // 3. 中央跨（z ∈ [-1.78, +1.78]）下部：三层内退哥特尖拱主门 + 100%实心封闭拱肩砌体（彻底封死图2玫瑰窗下方的两个长方形漏天孔洞！）
            const float portalHalfClear = 1.14f;
            const float portalSpringY = 3.62f;
            const float portalRise = 1.72f;
            const float roseBandBotY = 6.26f;

            // 门洞两侧三阶退晕门框束柱与柱础柱头（严格位于[-1.78,-1.14]与[+1.14,+1.78]内）
            for (int side = -1; side <= 1; side += 2)
            {
                float zIn = side * portalHalfClear;
                float zOut = side * 1.78f;
                float zA = Mathf.Min(zIn, zOut);
                float zB = Mathf.Max(zIn, zOut);
                MainBoxBounds(-0.56f, -0.02f, -0.35f, portalSpringY + 0.06f, Mathf.Min(side * 1.52f, zOut), Mathf.Max(side * 1.52f, zOut));
                TrimBoxBounds(-0.68f, -0.02f, -0.35f, 0.42f, zA, zB);
                TrimBoxBounds(-0.62f, -0.06f, 0.42f, portalSpringY - 0.18f, Mathf.Min(side * 1.32f, side * 1.54f), Mathf.Max(side * 1.32f, side * 1.54f));
                TrimBoxBounds(-0.52f, -0.10f, 0.42f, portalSpringY - 0.18f, Mathf.Min(zIn, side * 1.32f), Mathf.Max(zIn, side * 1.32f));
                TrimBoxBounds(-0.70f, -0.04f, portalSpringY - 0.18f, portalSpringY + 0.08f, zA - 0.02f, zB + 0.02f);
            }

            // 三层凸出尖拱门券与实心拱肩墙（顶高严格控制在6.12m以下，绝不向上刺入玫瑰圆窗！）
            const int pSegs = 18;
            for (int i = 0; i < pSegs; i++)
            {
                float u0 = Mathf.Lerp(-1f, 1f, i / (float)pSegs);
                float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)pSegs);
                Vector2 a0 = EvalPointedArchZY(u0, 0f, portalHalfClear + 0.08f, portalSpringY, portalRise);
                Vector2 a1 = EvalPointedArchZY(u1, 0f, portalHalfClear + 0.08f, portalSpringY, portalRise);
                Vector2 am = (a0 + a1) * 0.5f;
                float len = Vector2.Distance(a0, a1) + 0.04f;
                float pitch = -Mathf.Atan2(a1.y - a0.y, a1.x - a0.x) * Mathf.Rad2Deg;

                AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.30f, am.y + 0.10f, am.x), Quaternion.Euler(pitch, 0f, 0f), new Vector3(0.56f, 0.22f, len), uvScale);
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.36f, am.y + 0.30f, am.x), Quaternion.Euler(pitch, 0f, 0f), new Vector3(0.66f, 0.20f, len + 0.05f), uvScale);
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(-0.41f, am.y + 0.46f, am.x), Quaternion.Euler(pitch, 0f, 0f), new Vector3(0.74f, 0.14f, len + 0.06f), uvScale);

                // 拱券外背直抵roseBandBotY的实心条石封堵墙
                float zCol0 = Mathf.Lerp(-1.54f, 1.54f, i / (float)pSegs);
                float zCol1 = Mathf.Lerp(-1.54f, 1.54f, (i + 1) / (float)pSegs);
                float spandrelBot = Mathf.Max(a0.y, a1.y) + 0.44f;
                if (roseBandBotY - 0.12f > spandrelBot)
                {
                    MainBoxBounds(-0.50f, -0.02f, spandrelBot, roseBandBotY - 0.12f, zCol0, zCol1);
                }
            }
            MainBoxBounds(-0.50f, -0.02f, portalSpringY, roseBandBotY - 0.12f, -1.78f, -1.52f);
            MainBoxBounds(-0.50f, -0.02f, portalSpringY, roseBandBotY - 0.12f, +1.52f, +1.78f);
            TrimBoxBounds(-0.62f, -0.02f, roseBandBotY - 0.12f, roseBandBotY + 0.04f, -1.78f, +1.78f);

            // 4. 中央跨中部（z ∈ [-1.78, +1.78], y ∈ [6.30, 10.46]）：一体实心拱肩墙环抱的3D石雕残缺玫瑰圆花窗（零矩形漏空、零异色细砖贴片！）
            const float roseCenterY = 8.38f;
            const float roseOuterR = 1.60f;
            const float roseInnerR = 1.36f;
            const float roseBandTopY = 10.46f;

            // 沿矩形[-1.78,+1.78]×[6.30,10.46]四条边精确分段向圆环(0,8.38,roseOuterR)放射闭合砌筑，四角100%严密无缺口
            var rectPerim = new List<Vector2>(33);
            const int perSide = 8;
            for (int k = 0; k < perSide; k++) rectPerim.Add(new Vector2(Mathf.Lerp(-1.78f, 1.78f, k / (float)perSide), roseBandTopY));
            for (int k = 0; k < perSide; k++) rectPerim.Add(new Vector2(1.78f, Mathf.Lerp(roseBandTopY, roseBandBotY + 0.04f, k / (float)perSide)));
            for (int k = 0; k < perSide; k++) rectPerim.Add(new Vector2(Mathf.Lerp(1.78f, -1.78f, k / (float)perSide), roseBandBotY + 0.04f));
            for (int k = 0; k < perSide; k++) rectPerim.Add(new Vector2(-1.78f, Mathf.Lerp(roseBandBotY + 0.04f, roseBandTopY, k / (float)perSide)));

            for (int k = 0; k < rectPerim.Count; k++)
            {
                Vector2 out0 = rectPerim[k];
                Vector2 out1 = rectPerim[(k + 1) % rectPerim.Count];
                Vector2 dir0 = (out0 - new Vector2(0f, roseCenterY)).normalized;
                Vector2 dir1 = (out1 - new Vector2(0f, roseCenterY)).normalized;
                Vector2 in0 = new Vector2(0f, roseCenterY) + dir0 * (roseOuterR - 0.03f);
                Vector2 in1 = new Vector2(0f, roseCenterY) + dir1 * (roseOuterR - 0.03f);

                const float xWest = -0.50f;
                const float xEast = -0.02f;
                Vector3 wOut0 = new Vector3(xWest, out0.y, out0.x);
                Vector3 wOut1 = new Vector3(xWest, out1.y, out1.x);
                Vector3 wIn1 = new Vector3(xWest, in1.y, in1.x);
                Vector3 wIn0 = new Vector3(xWest, in0.y, in0.x);

                Vector3 eOut0 = new Vector3(xEast, out0.y, out0.x);
                Vector3 eOut1 = new Vector3(xEast, out1.y, out1.x);
                Vector3 eIn1 = new Vector3(xEast, in1.y, in1.x);
                Vector3 eIn0 = new Vector3(xEast, in0.y, in0.x);

                // 西向正立面与东向背立面（按真实世界米制坐标映射UV，绝无拉伸！）
                AppendQuadOutward(verts, norms, uvs, trisMain, wIn0, wIn1, wOut1, wOut0,
                    new Vector2(in0.x, in0.y) * uvScale, new Vector2(in1.x, in1.y) * uvScale,
                    new Vector2(out1.x, out1.y) * uvScale, new Vector2(out0.x, out0.y) * uvScale, Vector3.left);
                AppendQuadOutward(verts, norms, uvs, trisMain, eOut0, eOut1, eIn1, eIn0,
                    new Vector2(out0.x, out0.y) * uvScale, new Vector2(out1.x, out1.y) * uvScale,
                    new Vector2(in1.x, in1.y) * uvScale, new Vector2(in0.x, in0.y) * uvScale, Vector3.right);
            }

            // 玫瑰圆窗双层深雕石环 + 中心石毂 + 12根放射花窗石辐条（故意在右上方崩断3根仅留残桩，凸显真实废墟破损细节！）
            const int roseSegs = 24;
            for (int r = 0; r < roseSegs; r++)
            {
                float a0 = (r / (float)roseSegs) * Mathf.PI * 2f;
                float a1 = ((r + 1) / (float)roseSegs) * Mathf.PI * 2f;
                Vector2 c0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 c1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 midOuter = (c0 + c1) * 0.5f * ((roseOuterR + roseInnerR) * 0.5f);
                float segL = Vector2.Distance(c0 * roseOuterR, c1 * roseOuterR) + 0.04f;
                float pitch = -Mathf.Atan2(c1.y - c0.y, c1.x - c0.x) * Mathf.Rad2Deg;

                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3(-0.31f, roseCenterY + midOuter.y, midOuter.x),
                    Quaternion.Euler(pitch, 0f, 0f),
                    new Vector3(0.58f, roseOuterR - roseInnerR + 0.05f, segL), uvScale);

                // 中心花窗完整内圆石毂（与放射辐条精确衔接）
                Vector2 midHub = (c0 + c1) * 0.5f * 0.38f;
                float hubL = Vector2.Distance(c0 * 0.38f, c1 * 0.38f) + 0.03f;
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3(-0.26f, roseCenterY + midHub.y, midHub.x),
                    Quaternion.Euler(pitch, 0f, 0f),
                    new Vector3(0.32f, 0.13f, hubL), uvScale);
            }

            const int spokes = 12;
            for (int sp = 0; sp < spokes; sp++)
            {
                float ang = (sp / (float)spokes) * Mathf.PI * 2f;
                float nextAng = ((sp + 1) / (float)spokes) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 nextDir = new Vector2(Mathf.Cos(nextAng), Mathf.Sin(nextAng));
                // 本地+Z旋转pitch度后方向为(0, -sin(pitch), cos(pitch))，令pitch=-ang即可精确沿径向(z=cos(ang), y=sin(ang))放射延伸！
                float radialPitch = -ang * Mathf.Rad2Deg;

                // 右上象限（z<0且y>0，对应sp=4,5）两根辐条折断，仅在外圈与中毂留短残根，塑造真实破损玫瑰花窗！
                if (sp == 4 || sp == 5)
                {
                    float stubLen = (sp == 4) ? 0.28f : 0.22f;
                    Vector2 outerStub = dir * (roseInnerR - stubLen * 0.5f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                        new Vector3(-0.26f, roseCenterY + outerStub.y, outerStub.x),
                        Quaternion.Euler(radialPitch, 0f, 0f),
                        new Vector3(0.24f, 0.10f, stubLen), uvScale);
                    continue;
                }

                float spokeLen = roseInnerR - 0.38f;
                Vector2 spokeMid = dir * (0.38f + spokeLen * 0.5f);
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3(-0.26f, roseCenterY + spokeMid.y, spokeMid.x),
                    Quaternion.Euler(radialPitch, 0f, 0f),
                    new Vector3(0.26f, 0.10f, spokeLen + 0.04f), uvScale);

                // 相邻两根完整辐条外端之间连接哥特小分拱弦石（Sub-Archlet Chord）
                if (sp != 3)
                {
                    Vector2 pA = dir * (roseInnerR - 0.18f);
                    Vector2 pB = nextDir * (roseInnerR - 0.18f);
                    Vector2 chordMid = (pA + pB) * 0.5f;
                    float chordLen = Vector2.Distance(pA, pB) + 0.03f;
                    float chordPitch = -Mathf.Atan2(pB.y - pA.y, pB.x - pA.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                        new Vector3(-0.27f, roseCenterY + chordMid.y, chordMid.x),
                        Quaternion.Euler(chordPitch, 0f, 0f),
                        new Vector3(0.26f, 0.10f, chordLen), uvScale);
                }
            }

            // 玫瑰窗顶部断续风化檐口弦线（右侧随山墙崩口一并残断）
            TrimBoxBounds(-0.62f, -0.02f, roseBandTopY, roseBandTopY + 0.20f, -0.95f, +1.78f);

            // 5. 上部哥特陡峭残破山墙（y ∈ [10.66, 15.10]，z ∈ [-2.46, +2.46]）：按0.36m条石皮数逐层砌筑，右坡（南侧）大面积阶梯崩塌，绝非崭新光滑三角板！
            const int gableCourses = 13;
            const float gableBaseY = 10.66f;
            const float courseH = 0.35f;
            for (int row = 0; row < gableCourses; row++)
            {
                float y0 = gableBaseY + row * courseH;
                float y1 = y0 + courseH;
                float t = (row + 0.5f) / gableCourses;

                // 左坡（+Z北侧，图2左侧）：基本维持陡峭山墙斜线，仅在第6皮脱落一块压顶石、顶端折断平齐
                float zNorthMax = Mathf.Lerp(2.44f, 0.22f, t);
                if (row == 6) zNorthMax -= 0.24f;

                // 右坡（-Z南侧，图2右侧）：自第3皮起向内深幅阶梯崩塌，露出参差错落的水平块石断口！
                float intactSouth = Mathf.Lerp(-2.44f, -0.22f, t);
                float collapseInward = (row < 2) ? 0.12f : (0.55f + (row - 2) * 0.16f + ((row % 2) * 0.26f));
                float zSouthMin = Mathf.Min(zNorthMax - 0.42f, intactSouth + collapseInward);

                if (zNorthMax > zSouthMin + 0.28f)
                {
                    MainBoxBounds(-0.48f, -0.02f, y0, y1, zSouthMin, zNorthMax);
                    // 北侧斜坡保留分段风化斜压顶石块（局部缺口）
                    if (row < gableCourses - 1 && row != 6)
                    {
                        TrimBoxBounds(-0.56f, -0.02f, y0 + 0.04f, y1 + 0.06f, zNorthMax - 0.28f, zNorthMax + 0.10f);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMain, 0);
            mesh.SetTriangles(trisTrim, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = baseCenterWorld;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateWeatheredRuinAshlarMaterial(),
                GetOrCreateWeatheredRuinCarvedTrimMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建1:1米制等比UV的三退阶哥特外扶壁柱墩网格，支持风化披水帽、阶梯崩断平顶与残缺半截尖塔三种做旧冠顶，彻底替代纵向拉伸3.6倍的SM_ButtressPier预制体。
        /// </summary>
        private static GameObject CreateRuinedOuterButtressPier(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 bottomCenterWorld,
            Quaternion faceOutwardRot,
            float totalHeight,
            int ruinCapMode)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_Pier_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_Pier_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMain = new List<int>();
            var trisTrim = new List<int>();
            const float uvScale = 0.28f;

            void MainBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisMain,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            void TrimBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            // 本地+Z朝向外侧，-Z紧贴飞扶壁外缘（z = -0.52..+0.56），宽0.84m
            float t1 = totalHeight * 0.42f;
            float t2 = totalHeight * 0.76f;

            MainBox(-0.48f, 0.48f, -0.35f, 0.48f, -0.54f, 0.60f);
            MainBox(-0.42f, 0.42f, 0.48f, t1, -0.52f, 0.52f);
            TrimBox(-0.45f, 0.45f, t1, t1 + 0.20f, -0.52f, 0.56f);

            MainBox(-0.38f, 0.38f, t1 + 0.20f, t2, -0.52f, 0.34f);
            TrimBox(-0.41f, 0.41f, t2, t2 + 0.18f, -0.52f, 0.38f);

            if (ruinCapMode == 0)
            {
                // 参差阶梯崩塌断顶（尖塔已坠落）
                MainBox(-0.35f, 0.35f, t2 + 0.18f, totalHeight - 0.36f, -0.52f, 0.20f);
                MainBox(-0.35f, 0.06f, totalHeight - 0.36f, totalHeight, -0.52f, 0.16f);
                MainBox(-0.28f, -0.02f, totalHeight, totalHeight + 0.28f, -0.48f, 0.05f);
            }
            else if (ruinCapMode == 1)
            {
                // 风化双坡披水石帽（局部缺角）
                MainBox(-0.35f, 0.35f, t2 + 0.18f, totalHeight, -0.52f, 0.20f);
                TrimBox(-0.39f, 0.39f, totalHeight, totalHeight + 0.18f, -0.54f, 0.24f);
                MainBox(-0.26f, 0.26f, totalHeight + 0.18f, totalHeight + 0.46f, -0.48f, 0.16f);
            }
            else
            {
                // 半截折断哥特方尖墩残冠
                MainBox(-0.35f, 0.35f, t2 + 0.18f, totalHeight, -0.52f, 0.20f);
                TrimBox(-0.39f, 0.39f, totalHeight, totalHeight + 0.18f, -0.54f, 0.24f);
                for (int s = 0; s < 4; s++)
                {
                    float hs = Mathf.Lerp(0.26f, 0.11f, s / 4f);
                    float yB = totalHeight + 0.18f + s * 0.28f;
                    MainBox(-hs, hs, yB, yB + 0.28f, -0.16f - hs, -0.16f + hs);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMain, 0);
            mesh.SetTriangles(trisTrim, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenterWorld;
            go.transform.rotation = faceOutwardRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateWeatheredRuinAshlarMaterial(),
                GetOrCreateWeatheredRuinCarvedTrimMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 在哥特花窗侧墙顶檐上方生成1:1米制等比UV的阶梯状崩裂残砖垛冠（向下包覆平直顶檐0.18m并向上砌出高低错落缺口，彻底消除侧墙平直新切边与压扁残墙预制体）。
        /// </summary>
        private static GameObject CreateSteppedBrokenWallCrest(
            Transform parent,
            GameObject wallInst,
            Vector3 wallTangentXZ,
            int seed,
            bool deeperCollapse = false)
        {
            if (wallInst == null || !TryComputeMeshWorldBounds(wallInst, out Bounds wb))
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = "CoA_WallCrest_" + seed;
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 tang = new Vector3(wallTangentXZ.x, 0f, wallTangentXZ.z).normalized;
            float span = Mathf.Max(wb.size.x, wb.size.z) - 0.16f;
            float thick = Mathf.Min(wb.size.x, wb.size.z) + 0.06f;
            const int cols = 11;

            for (int c = 0; c < cols; c++)
            {
                // 留出两处崩塌豁口，彻底打断长直线条
                if ((deeperCollapse && c >= 4 && c <= 6) || (!deeperCollapse && c == ((seed * 3) % 7 + 2)))
                {
                    continue;
                }

                float u0 = Mathf.Lerp(-span * 0.5f, span * 0.5f, c / (float)cols);
                float u1 = Mathf.Lerp(-span * 0.5f, span * 0.5f, (c + 1) / (float)cols);
                float hRand = StrataHash01(seed * 37 + c * 19);
                int courses = deeperCollapse ? (1 + (c % 2)) : (1 + Mathf.FloorToInt(hRand * 3.2f));
                float crestH = courses * 0.31f;

                AppendOrientedStoneBox(
                    verts, norms, uvs, tris,
                    new Vector3(0f, -0.18f + (crestH + 0.18f) * 0.5f, (u0 + u1) * 0.5f),
                    Quaternion.identity,
                    new Vector3(thick, crestH + 0.18f, (u1 - u0) - 0.015f),
                    0.28f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("哥特侧墙阶梯崩裂残垛_" + seed);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(wb.center.x, wb.max.y, wb.center.z);
            go.transform.rotation = Quaternion.LookRotation(tang, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateWeatheredRuinAshlarMaterial();
            return go;
        }

        /// <summary>
        /// 构建1:1米制等比UV的阶梯坍塌哥特残翼石墙（自高端逐列呈参差块石断口跌落至低端，彻底取代横向压缩0.42倍的SM_Wall_8x8_Broken预制体）。
        /// </summary>
        private static GameObject CreateSteppedRuinedWingWall(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 startWorldAtHighEnd,
            Vector3 runDirXZ,
            float totalLength,
            float highEndY,
            float lowEndY,
            float wallThickness,
            int seed)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_RuinedWing_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_RuinedWing_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int cols = 8;
            for (int c = 0; c < cols; c++)
            {
                float t0 = c / (float)cols;
                float t1 = (c + 1) / (float)cols;
                float z0 = t0 * totalLength;
                float z1 = t1 * totalLength;
                float jag = (StrataHash01(seed * 29 + c * 17) - 0.5f) * 0.48f;
                float rawH = Mathf.Lerp(highEndY, lowEndY, (t0 + t1) * 0.5f) + jag;
                float quantH = Mathf.Max(0.68f, Mathf.Round(rawH / 0.34f) * 0.34f);

                AppendOrientedStoneBox(
                    verts, norms, uvs, tris,
                    new Vector3(0f, -0.30f + (quantH + 0.30f) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity,
                    new Vector3(wallThickness, quantH + 0.30f, (z1 - z0) + 0.01f),
                    0.28f);

                // 断口边缘交错外挑单块条石咬口（齿墙效果），强化砌体坍塌质感
                if (c < cols - 1 && c % 2 == 0)
                {
                    AppendOrientedStoneBox(
                        verts, norms, uvs, tris,
                        new Vector3(0f, quantH - 0.51f, z1 + 0.14f),
                        Quaternion.identity,
                        new Vector3(wallThickness * 0.96f, 0.32f, 0.28f),
                        0.28f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Quaternion rot = Quaternion.LookRotation(new Vector3(runDirXZ.x, 0f, runDirXZ.z).normalized, Vector3.up);
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = startWorldAtHighEnd;
            go.transform.rotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateWeatheredRuinAshlarMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建南侧4跨一体式等比无重叠且各跨损毁程度不同的哥特尖拱残破回廊网格（彻底消除4座崭新冷灰SM_arch_03复制品与5根纵向拉伸黄色扶壁柱的重叠和色差问题）。
        /// </summary>
        private static GameObject CreateRuinedGothicCloisterArcade(
            Transform parent,
            string objName)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_RuinedSouthCloister";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMain = new List<int>();
            var trisTrim = new List<int>();
            const float uvScale = 0.28f;
            const float cloisterZ = -10.15f;

            void MainBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisMain,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            void TrimBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            Vector2 EvalArchXY(float u, float xCenter, float halfSpan, float springY, float archRise)
            {
                float au = Mathf.Abs(u);
                float maxP = Mathf.Sqrt(1.26f * 1.26f - 0.26f * 0.26f);
                float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.26f * 1.26f - (au + 0.26f) * (au + 0.26f))) / maxP);
                return new Vector2(xCenter + u * halfSpan, springY + archRise * ny);
            }

            // 1. 4座独立三退阶哥特束柱墩（X=-48.52, -41.97, -35.42, -28.87；东端X=-22.46直接咬合18米钟楼西南角X=-22.44，彻底消除第5柱穿入钟楼的重叠！）
            float[] pierXs = { -48.52f, -41.97f, -35.42f, -28.87f };
            float[] pierTops = { 8.15f, 8.85f, 7.15f, 8.35f };
            for (int p = 0; p < pierXs.Length; p++)
            {
                float px = pierXs[p];
                float pt = pierTops[p];
                MainBox(px - 0.48f, px + 0.48f, -0.38f, 0.52f, cloisterZ - 0.62f, cloisterZ + 0.62f);
                MainBox(px - 0.43f, px + 0.43f, 0.52f, 4.05f, cloisterZ - 0.56f, cloisterZ + 0.56f);
                TrimBox(px - 0.47f, px + 0.47f, 4.05f, 4.25f, cloisterZ - 0.60f, cloisterZ + 0.60f);
                MainBox(px - 0.39f, px + 0.39f, 4.25f, pt, cloisterZ - 0.46f, cloisterZ + 0.46f);

                // 每座柱墩顶部采用不同的残断形态（第2柱带风化尖墩残冠，第3柱随崩塌跨一并阶梯折断）
                if (p == 1)
                {
                    TrimBox(px - 0.42f, px + 0.42f, pt, pt + 0.18f, cloisterZ - 0.48f, cloisterZ + 0.48f);
                    MainBox(px - 0.28f, px + 0.28f, pt + 0.18f, pt + 0.68f, cloisterZ - 0.30f, cloisterZ + 0.30f);
                    MainBox(px - 0.18f, px + 0.12f, pt + 0.68f, pt + 1.02f, cloisterZ - 0.18f, cloisterZ + 0.18f);
                }
                else
                {
                    MainBox(px - 0.36f, px + 0.08f, pt, pt + 0.32f, cloisterZ - 0.42f, cloisterZ + 0.36f);
                }
            }

            // 2. 4跨净区间（严格位于相邻束柱墩外缘之间，零重叠！）各自呈现不同坍塌阶段的哥特尖拱与残损山花
            (float xLeft, float xRight, int bayMode)[] baySpans =
            {
                (-48.09f, -42.40f, 0), // 第1跨：陡山花顶部尖花折断呈平齐断口，左斜坡局部缺齿
                (-41.54f, -35.85f, 1), // 第2跨：保留最高山花与镂空圆窗，但右半斜坡大面积阶梯崩塌
                (-34.99f, -29.30f, 2), // 第3跨：上部三角山花完全坍塌，仅余裸露尖拱石券与参差拱肩断砖
                (-28.44f, -22.46f, 3)  // 第4跨：东端严密贴合钟楼西壁（X=-22.44），上部呈向钟楼抬升的阶梯残墙
            };

            for (int b = 0; b < baySpans.Length; b++)
            {
                float xL = baySpans[b].xLeft;
                float xR = baySpans[b].xRight;
                int mode = baySpans[b].bayMode;
                float xc = (xL + xR) * 0.5f;
                float clearW = xR - xL;
                float archHalfSpan = clearW * 0.5f - 0.28f;
                const float springY = 3.92f;
                const float archRise = 2.68f;

                // 两侧贴柱细石束柱与柱头（位于[xL, xL+0.28]与[xR-0.28, xR]，不碰主墩亦不侵占净拱）
                TrimBox(xL, xL + 0.30f, -0.35f, 0.42f, cloisterZ - 0.42f, cloisterZ + 0.42f);
                TrimBox(xL, xL + 0.26f, 0.42f, springY - 0.16f, cloisterZ - 0.36f, cloisterZ + 0.36f);
                TrimBox(xL - 0.01f, xL + 0.32f, springY - 0.16f, springY + 0.06f, cloisterZ - 0.42f, cloisterZ + 0.42f);

                TrimBox(xR - 0.30f, xR, -0.35f, 0.42f, cloisterZ - 0.42f, cloisterZ + 0.42f);
                TrimBox(xR - 0.26f, xR, 0.42f, springY - 0.16f, cloisterZ - 0.36f, cloisterZ + 0.36f);
                TrimBox(xR - 0.32f, xR + 0.01f, springY - 0.16f, springY + 0.06f, cloisterZ - 0.42f, cloisterZ + 0.42f);

                // 三层凸出哥特尖拱石券 + 内缘悬挑哥特叶尖分券齿饰（第3跨局部崩缺）
                const int aSegs = 18;
                for (int i = 0; i < aSegs; i++)
                {
                    float u0 = Mathf.Lerp(-1f, 1f, i / (float)aSegs);
                    float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)aSegs);
                    Vector2 p0 = EvalArchXY(u0, xc, archHalfSpan + 0.06f, springY, archRise);
                    Vector2 p1 = EvalArchXY(u1, xc, archHalfSpan + 0.06f, springY, archRise);
                    Vector2 pm = (p0 + p1) * 0.5f;
                    float segL = Vector2.Distance(p0, p1) + 0.04f;
                    float rollDeg = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(pm.x, pm.y + 0.10f, cloisterZ), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(segL, 0.22f, 0.72f), uvScale);
                    AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(pm.x, pm.y + 0.30f, cloisterZ), Quaternion.Euler(0f, 0f, rollDeg), new Vector3(segL + 0.04f, 0.20f, 0.84f), uvScale);

                    // 内缘哥特叶尖雕花齿饰（Cuspings）
                    if (i >= 2 && i <= aSegs - 3 && i % 3 == 0 && !(mode == 2 && i > 8))
                    {
                        AppendOrientedStoneBox(verts, norms, uvs, trisTrim, new Vector3(pm.x, pm.y - 0.14f, cloisterZ), Quaternion.Euler(0f, 0f, rollDeg + 42f), new Vector3(0.28f, 0.22f, 0.42f), uvScale);
                    }

                    // 拱背上方分跨差异化残破砌体与山花！
                    float colX0 = Mathf.Lerp(xL, xR, i / (float)aSegs);
                    float colX1 = Mathf.Lerp(xL, xR, (i + 1) / (float)aSegs);
                    float uMid = (u0 + u1) * 0.5f;
                    float spandrelBot = Mathf.Max(p0.y, p1.y) + 0.38f;
                    float targetTop = spandrelBot;

                    if (mode == 0)
                    {
                        // 第1跨：陡峭山花上升至9.05m处平齐折断，左坡局部崩落一阶
                        float gableLine = 7.05f + (1f - Mathf.Abs(uMid)) * 2.45f;
                        targetTop = Mathf.Min(8.98f, gableLine) - ((i == 3 || i == 4) ? 0.38f : 0f);
                    }
                    else if (mode == 1)
                    {
                        // 第2跨：左半坡完整挺拔至9.52m，右半坡（uMid > 0.08）大幅阶梯崩塌跌至7.25m！
                        if (uMid <= 0.08f)
                        {
                            targetTop = 7.12f + (1f - Mathf.Abs(uMid)) * 2.52f;
                        }
                        else
                        {
                            float stepIndex = Mathf.Floor((uMid - 0.08f) * 5f);
                            targetTop = Mathf.Max(spandrelBot + 0.18f, 8.65f - stepIndex * 0.46f);
                        }
                    }
                    else if (mode == 2)
                    {
                        // 第3跨：上部山花全部坍塌消失，仅两侧拱腋残留高低不齐的断石垛，中央裸露尖拱背脊！
                        if (Mathf.Abs(uMid) > 0.42f)
                        {
                            targetTop = 7.28f + ((i % 2 == 0) ? 0.26f : -0.14f);
                        }
                        else
                        {
                            targetTop = spandrelBot - 0.1f;
                        }
                    }
                    else
                    {
                        // 第4跨：自西侧7.45m向东侧18米钟楼方向阶梯抬升至8.88m，自然过渡咬合钟楼石壁
                        float tEast = (uMid + 1f) * 0.5f;
                        float rawH = Mathf.Lerp(7.42f, 8.92f, tEast) + ((i % 2 == 0) ? 0.18f : -0.16f);
                        targetTop = Mathf.Round(rawH / 0.32f) * 0.32f;
                    }

                    // 在第1、第2跨山花心部留出一个小型哥特透空尖眼洞，打破实心三角沉闷感
                    if ((mode == 0 || mode == 1) && Mathf.Abs(uMid) < 0.14f && targetTop > 8.35f)
                    {
                        MainBox(colX0, colX1, spandrelBot, 7.55f, cloisterZ - 0.36f, cloisterZ + 0.36f);
                        MainBox(colX0, colX1, 8.22f, targetTop, cloisterZ - 0.36f, cloisterZ + 0.36f);
                    }
                    else if (targetTop > spandrelBot + 0.08f)
                    {
                        MainBox(colX0, colX1, spandrelBot, targetTop, cloisterZ - 0.36f, cloisterZ + 0.36f);
                    }

                    // 完整斜坡段附加哥特卷叶石脊压顶块（Crocketed Coping）
                    bool hasIntactSlope = (mode == 0 && i != 3 && i != 4 && targetTop < 8.92f) || (mode == 1 && uMid <= 0.06f);
                    if (hasIntactSlope && targetTop > spandrelBot + 0.10f)
                    {
                        TrimBox(colX0 - 0.03f, colX1 + 0.03f, targetTop, targetTop + 0.20f, cloisterZ - 0.44f, cloisterZ + 0.44f);
                        if (i % 2 == 1)
                        {
                            TrimBox((colX0 + colX1) * 0.5f - 0.09f, (colX0 + colX1) * 0.5f + 0.09f, targetTop + 0.20f, targetTop + 0.40f, cloisterZ - 0.22f, cloisterZ + 0.22f);
                        }
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMain, 0);
            mesh.SetTriangles(trisTrim, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateWeatheredRuinAshlarMaterial(),
                GetOrCreateWeatheredRuinCarvedTrimMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }


        /// <summary>
        /// 构建下层浅水台地专用的1:1等比无拉伸哥特尖拱残垣门框网格（纤秀阶梯束柱墩 + 双层凸出哥特尖券 + 三种差异化崩塌拱肩断口，彻底替代厚重圆顶涵洞状的SM_arch_01预制体）。
        /// </summary>
        private static GameObject CreateRuinedFreestandingGothicArch(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 bottomCenterWorld,
            Quaternion worldRot,
            float targetHeight,
            int ruinVariant)
        {
            Mesh mesh = RebuildRuinedFreestandingGothicArchMeshAsset(assetKey, targetHeight, ruinVariant);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenterWorld;
            go.transform.rotation = worldRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateWeatheredRuinAshlarMaterial(),
                GetOrCreateWeatheredRuinCarvedTrimMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>生成或原地刷新下层浅水台地独立哥特尖拱残垣门框Mesh资产，消除柱面双材质共面与拱券旋转长方体交叉闪烁。</summary>
        internal static Mesh RebuildRuinedFreestandingGothicArchMeshAsset(
            string assetKey,
            float targetHeight,
            int ruinVariant)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_FreeArch_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_FreeArch_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMain = new List<int>();
            var trisTrim = new List<int>();
            const float uvScale = 0.28f;

            void MainBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisMain,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            void TrimBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 <= x0 + 0.005f || y1 <= y0 + 0.005f || z1 <= z0 + 0.005f) return;
                AppendOrientedStoneBox(verts, norms, uvs, trisTrim,
                    new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                    Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), uvScale);
            }

            Vector2 FrontUV(Vector2 xy) => new Vector2(xy.x * uvScale, xy.y * uvScale);

            // 沿XY截面环形放样一段前后平齐的楔形石拱环块，避免旋转长方体在接缝与尖顶前后立面共面闪烁
            void AppendExtrudedXYQuad(
                List<int> targetTris,
                Vector2 q0,
                Vector2 q1,
                Vector2 q2,
                Vector2 q3,
                float zBack,
                float zFront,
                bool capStart,
                bool capEnd)
            {
                Vector3 f0 = new Vector3(q0.x, q0.y, zFront);
                Vector3 f1 = new Vector3(q1.x, q1.y, zFront);
                Vector3 f2 = new Vector3(q2.x, q2.y, zFront);
                Vector3 f3 = new Vector3(q3.x, q3.y, zFront);
                Vector3 b0 = new Vector3(q0.x, q0.y, zBack);
                Vector3 b1 = new Vector3(q1.x, q1.y, zBack);
                Vector3 b2 = new Vector3(q2.x, q2.y, zBack);
                Vector3 b3 = new Vector3(q3.x, q3.y, zBack);

                AppendQuadOutward(verts, norms, uvs, targetTris,
                    f0, f1, f2, f3, FrontUV(q0), FrontUV(q1), FrontUV(q2), FrontUV(q3), Vector3.forward);
                AppendQuadOutward(verts, norms, uvs, targetTris,
                    b0, b3, b2, b1, FrontUV(q0), FrontUV(q3), FrontUV(q2), FrontUV(q1), Vector3.back);

                Vector2 eIn = q1 - q0;
                Vector3 nIn = new Vector3(eIn.y, -eIn.x, 0f);
                if (Vector2.Dot(new Vector2(nIn.x, nIn.y), ((q0 + q1) - (q2 + q3)) * 0.5f) < 0f)
                    nIn = -nIn;
                float lenIn = eIn.magnitude * uvScale;
                float depUV = (zFront - zBack) * uvScale;
                AppendQuadOutward(verts, norms, uvs, targetTris,
                    b0, b1, f1, f0, Vector2.zero, new Vector2(lenIn, 0f), new Vector2(lenIn, depUV), new Vector2(0f, depUV), nIn.normalized);

                Vector2 eOut = q2 - q3;
                Vector3 nOut = -nIn;
                float lenOut = eOut.magnitude * uvScale;
                AppendQuadOutward(verts, norms, uvs, targetTris,
                    b3, f3, f2, b2, Vector2.zero, new Vector2(0f, depUV), new Vector2(lenOut, depUV), new Vector2(lenOut, 0f), nOut.normalized);

                if (capStart)
                {
                    Vector2 es = q3 - q0;
                    Vector3 ns = new Vector3(-es.y, es.x, 0f);
                    if (Vector2.Dot(new Vector2(ns.x, ns.y), ((q0 + q3) - (q1 + q2)) * 0.5f) < 0f)
                        ns = -ns;
                    float ls = es.magnitude * uvScale;
                    AppendQuadOutward(verts, norms, uvs, targetTris,
                        b0, f0, f3, b3, Vector2.zero, new Vector2(0f, depUV), new Vector2(ls, depUV), new Vector2(ls, 0f), ns.normalized);
                }
                if (capEnd)
                {
                    Vector2 ee = q2 - q1;
                    Vector3 ne = new Vector3(ee.y, -ee.x, 0f);
                    if (Vector2.Dot(new Vector2(ne.x, ne.y), ((q1 + q2) - (q0 + q3)) * 0.5f) < 0f)
                        ne = -ne;
                    float le = ee.magnitude * uvScale;
                    AppendQuadOutward(verts, norms, uvs, targetTris,
                        b1, b2, f2, f1, Vector2.zero, new Vector2(le, 0f), new Vector2(le, depUV), new Vector2(0f, depUV), ne.normalized);
                }
            }

            const float halfClear = 1.24f;
            float springY = targetHeight * 0.54f;
            float archRise = targetHeight * 0.34f;
            const float halfDepth = 0.42f;

            // 左右阶梯哥特束柱墩与柱础柱头：主柱身与内侧凸出束柱线脚留出6毫米分界，彻底杜绝门洞内立面双材质共面闪烁
            for (int side = -1; side <= 1; side += 2)
            {
                float xBaseA = Mathf.Min(side * (halfClear - 0.08f), side * (halfClear + 0.76f));
                float xBaseB = Mathf.Max(side * (halfClear - 0.08f), side * (halfClear + 0.76f));
                MainBox(xBaseA, xBaseB, -0.32f, 0.454f, -halfDepth - 0.10f, halfDepth + 0.10f);

                float xShaftA = Mathf.Min(side * (halfClear + 0.246f), side * (halfClear + 0.68f));
                float xShaftB = Mathf.Max(side * (halfClear + 0.246f), side * (halfClear + 0.68f));
                MainBox(xShaftA, xShaftB, 0.460f, springY - 0.166f, -halfDepth, halfDepth);

                float xTrimA = Mathf.Min(side * (halfClear - 0.02f), side * (halfClear + 0.240f));
                float xTrimB = Mathf.Max(side * (halfClear - 0.02f), side * (halfClear + 0.240f));
                TrimBox(xTrimA, xTrimB, 0.460f, springY - 0.166f, -halfDepth - 0.05f, halfDepth + 0.05f);

                float xCapA = Mathf.Min(side * (halfClear - 0.05f), side * (halfClear + 0.72f));
                float xCapB = Mathf.Max(side * (halfClear - 0.05f), side * (halfClear + 0.72f));
                TrimBox(xCapA, xCapB, springY - 0.160f, springY + 0.080f, -halfDepth - 0.08f, halfDepth + 0.08f);

                // 外侧阶梯扶壁残墩（左右不对称高度，且与拱券外缘留出1.5厘米净距）
                float pierTop = springY + archRise * ((side < 0 ? 0.68f : 0.52f) + (ruinVariant == 1 ? 0.18f : 0f));
                float xPierA = Mathf.Min(side * (halfClear + 0.31f), side * (halfClear + 0.68f));
                float xPierB = Mathf.Max(side * (halfClear + 0.31f), side * (halfClear + 0.68f));
                MainBox(xPierA, xPierB, springY + 0.086f, pierTop, -halfDepth + 0.04f, halfDepth - 0.04f);
            }

            // 左右两半连续楔形双层哥特尖拱石券与拱背残损砌体：在中垂面x=±0.003收口，零交叉零共面
            const int halfSegs = 8;
            float archBaseY = springY + 0.088f;
            float maxP = Mathf.Sqrt(1.26f * 1.26f - 0.26f * 0.26f);

            for (int archSide = -1; archSide <= 1; archSide += 2)
            {
                var pIn = new Vector2[halfSegs + 1];
                var pMid = new Vector2[halfSegs + 1];
                var pOut = new Vector2[halfSegs + 1];

                for (int s = 0; s <= halfSegs; s++)
                {
                    float t = s / (float)halfSegs;
                    float au = 1f - t;
                    float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.26f * 1.26f - (au + 0.26f) * (au + 0.26f))) / maxP);
                    float xIn = archSide * Mathf.Max(0.003f, halfClear * au);
                    float yIn = archBaseY + (archRise - 0.04f) * ny;
                    pIn[s] = new Vector2(xIn, yIn);

                    Vector2 radial = new Vector2(archSide * Mathf.Lerp(1.0f, 0.0f, t * t), Mathf.Lerp(0.18f, 1.0f, t)).normalized;
                    Vector2 rawMid = pIn[s] + radial * 0.20f;
                    Vector2 rawOut = pIn[s] + radial * 0.38f;

                    float clampMidX = archSide * Mathf.Clamp(Mathf.Abs(rawMid.x), 0.003f, halfClear + 0.185f);
                    float clampOutX = archSide * Mathf.Clamp(Mathf.Abs(rawOut.x), 0.003f, halfClear + 0.292f);
                    pMid[s] = new Vector2(clampMidX, Mathf.Max(archBaseY, rawMid.y));
                    pOut[s] = new Vector2(clampOutX, Mathf.Max(archBaseY, rawOut.y));
                }

                for (int s = 0; s < halfSegs; s++)
                {
                    bool isFirst = (s == 0);
                    bool isLast = (s == halfSegs - 1);
                    AppendExtrudedXYQuad(
                        trisTrim, pIn[s], pIn[s + 1], pMid[s + 1], pMid[s],
                        -halfDepth - 0.03f, halfDepth + 0.03f, isFirst, isLast);
                    AppendExtrudedXYQuad(
                        trisTrim, pMid[s], pMid[s + 1], pOut[s + 1], pOut[s],
                        -halfDepth - 0.07f, halfDepth + 0.07f, isFirst, isLast);

                    float uMid = archSide * (1f - (s + 0.5f) / halfSegs);
                    float baseTop = Mathf.Max(pOut[s].y, pOut[s + 1].y);
                    float spTop = baseTop;
                    int segOrder = archSide < 0 ? s : (halfSegs * 2 - 1 - s);
                    if (ruinVariant == 1)
                    {
                        spTop = (uMid <= 0.18f)
                            ? (springY + archRise + 0.35f + (1f - Mathf.Abs(uMid)) * 0.92f)
                            : (baseTop + (Mathf.Abs(uMid) > 0.55f ? 0.32f : 0f));
                    }
                    else if (ruinVariant == 0)
                    {
                        spTop = (uMid < -0.15f)
                            ? (springY + archRise + 0.42f - (segOrder % 2) * 0.24f)
                            : (baseTop + ((segOrder % 3 == 0) ? 0.26f : 0f));
                    }
                    else
                    {
                        spTop = (uMid > 0.15f)
                            ? (springY + archRise + 0.38f - (segOrder % 2) * 0.22f)
                            : (baseTop + ((segOrder % 3 == 1) ? 0.24f : 0f));
                    }

                    float xA = Mathf.Min(pOut[s].x, pOut[s + 1].x) + 0.003f;
                    float xB = Mathf.Max(pOut[s].x, pOut[s + 1].x) - 0.003f;
                    if (spTop > baseTop + 0.08f && xB - xA > 0.035f)
                    {
                        float yL = (pOut[s].x < pOut[s + 1].x ? pOut[s].y : pOut[s + 1].y) + 0.006f;
                        float yR = (pOut[s].x < pOut[s + 1].x ? pOut[s + 1].y : pOut[s].y) + 0.006f;
                        AppendExtrudedXYQuad(
                            trisMain,
                            new Vector2(xA, yL),
                            new Vector2(xB, yR),
                            new Vector2(xB, spTop),
                            new Vector2(xA, spTop),
                            -halfDepth + 0.05f,
                            halfDepth - 0.05f,
                            capStart: true,
                            capEnd: true);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMain, 0);
            mesh.SetTriangles(trisTrim, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 向网格缓冲区追加一块带顶面斜切倒角、厚重立面断口与底部内收斜岩托的多边形悬挑裂石大板（用于区域A2悬崖边缘双层错落悬挑石板，消除直角网格锯齿与扁平悬空底面）。
        /// </summary>
        private static void AppendChiseledOverhangingRimPolygon(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3[] polyXZ,
            Vector3 inwardDirXZ,
            float corbelBottomY,
            float lipBottomY,
            float topY,
            float bevelInset,
            int hashSeed,
            float uvScale = 0.34f)
        {
            if (polyXZ == null || polyXZ.Length < 4)
            {
                return;
            }

            int n = polyXZ.Length;
            Vector3 center = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                center += new Vector3(polyXZ[i].x, 0f, polyXZ[i].z);
            }
            center /= n;

            float tiltX = (StrataHash01(hashSeed * 19 + 5) - 0.5f) * 0.022f;
            float tiltZ = (StrataHash01(hashSeed * 37 + 13) - 0.5f) * 0.022f;
            Vector2 uvOff = new Vector2(StrataHash01(hashSeed * 53 + 7), StrataHash01(hashSeed * 79 + 23));
            Vector3 inDir = new Vector3(inwardDirXZ.x, 0f, inwardDirXZ.z).normalized;

            Vector2 EvalUV(Vector3 p) => new Vector2(p.x * uvScale + uvOff.x, p.z * uvScale + uvOff.y);
            float EvalTiltedY(Vector3 p, float baseY) => baseY + (p.x - center.x) * tiltX + (p.z - center.z) * tiltZ;

            var topRing = new Vector3[n];
            var midRing = new Vector3[n];
            var lipRing = new Vector3[n];
            var botRing = new Vector3[n];
            float shoulderY = topY - Mathf.Min(0.032f, (topY - lipBottomY) * 0.28f);

            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3(polyXZ[i].x, 0f, polyXZ[i].z);
                Vector3 rad = p - center;
                float rLen = rad.magnitude;
                float pull = Mathf.Min(bevelInset, rLen * 0.26f);
                Vector3 tXZ = rLen > 1e-4f ? (p - (rad / rLen) * pull) : p;
                Vector3 bXZ = (rLen > 1e-4f ? (p - (rad / rLen) * 0.08f) : p) + inDir * 0.36f;

                topRing[i] = new Vector3(tXZ.x, EvalTiltedY(tXZ, topY), tXZ.z);
                midRing[i] = new Vector3(p.x, EvalTiltedY(p, shoulderY), p.z);
                lipRing[i] = new Vector3(p.x, EvalTiltedY(p, lipBottomY), p.z);
                botRing[i] = new Vector3(bXZ.x, corbelBottomY, bXZ.z);
            }

            Vector3 topCenter = new Vector3(center.x, topY, center.z);
            Vector3 botCenter = new Vector3(center.x + inDir.x * 0.36f, corbelBottomY, center.z + inDir.z * 0.36f);

            for (int i = 0; i < n; i++)
            {
                int nxt = (i + 1) % n;
                Vector3 edgeMid = (polyXZ[i] + polyXZ[nxt]) * 0.5f;
                Vector3 outHint = new Vector3(edgeMid.x - center.x, 0f, edgeMid.z - center.z);
                if (outHint.sqrMagnitude < 1e-5f)
                {
                    outHint = -inDir;
                }
                outHint.Normalize();

                // 顶面扇形三角（以退化四边形式复用AppendQuadOutward自动保证朝上绕序）
                int tcIdx = verts.Count;
                verts.Add(topCenter); verts.Add(topRing[i]); verts.Add(topRing[nxt]);
                Vector3 triCross = Vector3.Cross(topRing[i] - topCenter, topRing[nxt] - topCenter);
                if (triCross.y < 0f)
                {
                    verts[tcIdx + 1] = topRing[nxt];
                    verts[tcIdx + 2] = topRing[i];
                }
                Vector3 topN = Vector3.Cross(verts[tcIdx + 1] - verts[tcIdx], verts[tcIdx + 2] - verts[tcIdx]).normalized;
                norms.Add(topN); norms.Add(topN); norms.Add(topN);
                uvs.Add(EvalUV(verts[tcIdx])); uvs.Add(EvalUV(verts[tcIdx + 1])); uvs.Add(EvalUV(verts[tcIdx + 2]));
                tris.Add(tcIdx); tris.Add(tcIdx + 1); tris.Add(tcIdx + 2);

                // 上沿斜切倒角面、厚重凿切立面与板底斜向内收岩托面
                Vector2 uvA = new Vector2(i * 0.42f + uvOff.x, 0f);
                Vector2 uvB = new Vector2((i + 1) * 0.42f + uvOff.x, 0f);
                AppendQuadOutward(verts, norms, uvs, tris,
                    topRing[i], topRing[nxt], midRing[nxt], midRing[i],
                    EvalUV(topRing[i]), EvalUV(topRing[nxt]), EvalUV(midRing[nxt]), EvalUV(midRing[i]),
                    (outHint + Vector3.up * 0.85f).normalized);

                float rimH = Mathf.Max(0.05f, shoulderY - lipBottomY) * uvScale;
                AppendQuadOutward(verts, norms, uvs, tris,
                    midRing[i], midRing[nxt], lipRing[nxt], lipRing[i],
                    new Vector2(uvA.x, rimH), new Vector2(uvB.x, rimH), new Vector2(uvB.x, 0f), new Vector2(uvA.x, 0f),
                    outHint);

                float corbelH = Mathf.Max(0.08f, lipBottomY - corbelBottomY) * uvScale;
                AppendQuadOutward(verts, norms, uvs, tris,
                    lipRing[i], lipRing[nxt], botRing[nxt], botRing[i],
                    new Vector2(uvA.x, corbelH), new Vector2(uvB.x, corbelH), new Vector2(uvB.x, 0f), new Vector2(uvA.x, 0f),
                    (outHint + Vector3.down * 0.75f).normalized);

                // 底面封闭扇形
                int bcIdx = verts.Count;
                verts.Add(botCenter); verts.Add(botRing[nxt]); verts.Add(botRing[i]);
                Vector3 bCross = Vector3.Cross(verts[bcIdx + 1] - botCenter, verts[bcIdx + 2] - botCenter);
                if (bCross.y > 0f)
                {
                    Vector3 tmp = verts[bcIdx + 1];
                    verts[bcIdx + 1] = verts[bcIdx + 2];
                    verts[bcIdx + 2] = tmp;
                }
                norms.Add(Vector3.down); norms.Add(Vector3.down); norms.Add(Vector3.down);
                uvs.Add(EvalUV(verts[bcIdx])); uvs.Add(EvalUV(verts[bcIdx + 1])); uvs.Add(EvalUV(verts[bcIdx + 2]));
                tris.Add(bcIdx); tris.Add(bcIdx + 1); tris.Add(bcIdx + 2);
            }
        }

        /// <summary>
        /// 一体生成双层中央谷地的全三维雕凿湿裂石板主路、西石台6级宽台阶、无重叠2.4m连续条石挡土墙、下层A2全幅三维裂石地面及南崖4段残砖护墙网格。
        /// </summary>
        /// <summary>生成或原地刷新区块二上下双层中央谷地的三维雕凿湿裂石板、东西双直跑石阶及顶部无缝封口石板与2.4米挡土墙Mesh资产。</summary>
        internal static Mesh RebuildCentralValleyChiseledFloorMeshAsset()
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CentralValley_2Tier_ChiseledGroundAndWall";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMortar = new List<int>();
            var trisStone = new List<int>();

            // 1. 西侧出生石台（X=-58.6, Y=+0.85m）降入中央谷地（X=-55.6, Y=0.0m）的6级宽阔纪念碑石阶与双侧护墙望柱（1:1对应视角1与视角3左下角！）
            const int patioSteps = 6;
            for (int ps = 0; ps < patioSteps; ps++)
            {
                float x0 = Mathf.Lerp(-58.6f, -55.6f, ps / (float)patioSteps);
                float x1 = Mathf.Lerp(-58.6f, -55.6f, (ps + 1) / (float)patioSteps) - 0.02f;
                float yt = (patioSteps - ps) * (0.85f / patioSteps);
                for (int sb = 0; sb < 5; sb++)
                {
                    float z0 = Mathf.Lerp(-3.45f, 2.45f, sb / 5f) + 0.015f;
                    float z1 = Mathf.Lerp(-3.45f, 2.45f, (sb + 1) / 5f) - 0.015f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1),
                        new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0),
                        -0.25f, yt, 0.022f, 15100 + ps * 11 + sb, 0.35f);
                }
            }
            foreach (float cz in new[] { -3.82f, +2.82f })
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-58.65f, 0.72f, cz), Quaternion.identity, new Vector3(0.86f, 1.44f, 0.86f));
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-55.55f, 0.48f, cz), Quaternion.identity, new Vector3(0.86f, 0.96f, 0.86f));
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-57.10f, 0.56f, cz), Quaternion.Euler(0f, 0f, -15.8f), new Vector3(3.15f, 0.65f, 0.68f));
            }

            // 2. 上层中央谷地（Y=0.0m）不规则错缝三维雕凿湿裂古石板主路与两侧路缘条石（零重叠单层底衬，且严格避让东侧C形路、南侧S形山道与东西楼梯封口带）
            const float uStep = 1.42f;
            for (float gx = -55.4f; gx < 14.8f; gx += uStep)
            {
                for (float gz = -10.4f; gz < 12.2f; gz += uStep)
                {
                    Vector2 c = new Vector2(gx + uStep * 0.5f, gz + uStep * 0.5f);
                    bool onMainRoad = (c.y >= -3.65f && c.y <= 2.55f);
                    bool onCloisterCourt = (c.x >= -49.1f && c.x <= -22.3f && c.y >= -10.3f && c.y < -3.65f);
                    bool onWestStairApproach = (c.x >= -56.2f && c.x <= -49.1f && c.y >= -7.45f && c.y < -3.65f);
                    bool onEastStairApproach = (c.x >= -15.25f && c.x <= -8.30f && c.y >= -7.45f && c.y < -3.65f);
                    bool onEastBayCourt = (c.x >= -15.5f && c.x <= 4.2f && c.y > 2.55f && c.y <= 11.2f
                        && Vector2.Distance(c, new Vector2(-13.8f, 5.4f)) > 2.2f
                        && Vector2.Distance(c, new Vector2(-19.4f, 13.4f)) > 5.15f
                        && Vector2.Distance(c, new Vector2(5.8f, 10.8f)) > 5.55f);
                    if (!onMainRoad && !onCloisterCourt && !onWestStairApproach && !onEastStairApproach && !onEastBayCourt)
                    {
                        continue;
                    }
                    // 避开钟楼底座（X=-22.1..-15.3, Z=-10.7..-4.1）
                    if (c.x > -22.3f && c.x < -15.15f && c.y < -3.9f)
                    {
                        continue;
                    }
                    // 避开东西直跑楼梯顶部封口带（Z<-7.50）与挡土墙后缘封口带（Z<-10.34），杜绝双层石板与双层底衬重叠闪烁
                    if ((c.x < -49.40f || c.x > -15.26f) && gz < -7.50f)
                    {
                        continue;
                    }
                    if (gz < -10.34f)
                    {
                        continue;
                    }

                    int hSeed = 15400 + Mathf.Abs(Mathf.RoundToInt(gx * 41f + gz * 83f));
                    bool nearRetainingEdge = onCloisterCourt && c.y < -8.30f;
                    if (!onMainRoad && !onWestStairApproach && !onEastStairApproach && !nearRetainingEdge && StrataHash01(hSeed + 19) > 0.78f)
                    {
                        continue;
                    }

                    float cellX0 = (gz < -3.9f && gx > -16.0f && gx < -15.24f) ? -15.24f : gx;
                    float cellX1 = Mathf.Min(gx + uStep, 14.80f);
                    if (cellX1 - cellX0 < 0.25f)
                    {
                        continue;
                    }

                    AppendQuadOutward(verts, norms, uvs, trisMortar,
                        new Vector3(cellX0, 0.015f, gz), new Vector3(cellX0, 0.015f, gz + uStep),
                        new Vector3(cellX1, 0.015f, gz + uStep), new Vector3(cellX1, 0.015f, gz),
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);
                    bool inPuddle = Vector2.Distance(c, new Vector2(-41.5f, -0.8f)) < 2.2f
                                 || Vector2.Distance(c, new Vector2(-28.5f, -0.4f)) < 1.9f
                                 || Vector2.Distance(c, new Vector2(-8.5f, -0.6f)) < 2.3f
                                 || Vector2.Distance(c, new Vector2(-35.5f, -6.8f)) < 2.1f;
                    if (inPuddle && StrataHash01(hSeed + 7) > 0.32f)
                    {
                        continue;
                    }

                    Vector2 j00 = new Vector2((StrataHash01(hSeed) - 0.5f) * 0.16f, (StrataHash01(hSeed + 1) - 0.5f) * 0.16f);
                    Vector2 j11 = new Vector2((StrataHash01(hSeed + 2) - 0.5f) * 0.16f, (StrataHash01(hSeed + 3) - 0.5f) * 0.16f);
                    float topY = (inPuddle ? 0.022f : 0.050f) + (StrataHash01(hSeed + 5) - 0.5f) * 0.020f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(cellX0 + 0.035f + j00.x, 0f, gz + 0.035f + j00.y),
                        new Vector3(cellX0 + 0.035f - j11.x, 0f, gz + uStep - 0.035f + j00.y),
                        new Vector3(cellX1 - 0.035f + j11.x, 0f, gz + uStep - 0.035f + j11.y),
                        new Vector3(cellX1 - 0.035f + j00.x, 0f, gz + 0.035f - j11.y),
                        -0.16f, topY, 0.026f, hSeed, 0.34f);
                }
            }

            // 主石道南北两侧断续风化条石路缘（还原视角3斜向石板主路两侧条石镶边！）
            for (float kx = -53.5f; kx <= 4.5f; kx += 2.65f)
            {
                if (Mathf.Abs(kx + 35f) < 1.8f || Mathf.Abs(kx + 12f) < 2.2f) continue;
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(kx, 0.04f, 2.68f), Quaternion.identity, new Vector3(2.42f, 0.18f, 0.42f), 0.32f);
                if ((kx < -15.5f || kx > -7.5f) && Mathf.Abs(kx + 52.65f) > 2.6f)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(kx, 0.04f, -3.72f), Quaternion.identity, new Vector3(2.42f, 0.18f, 0.42f), 0.32f);
                }
            }

            // 3. 100%齐平零闪烁的2.40m连续错缝条石挡土墙（Z=-11.22, X=-49.50..-15.10，在东西两端与同风格雕凿暗板岩石阶护栏无缝齐平收口，彻底杜绝穿模！）
            const float retZ = -11.22f;
            const int retRows = 7;
            for (int r = 0; r < retRows; r++)
            {
                float y0 = -2.44f + r * (2.46f / retRows);
                float y1 = y0 + (2.46f / retRows) - 0.018f;
                float stagger = (r % 2) * 0.65f;
                for (float bx = -49.50f + stagger; bx < -15.20f; bx += 1.32f)
                {
                    float bxEnd = Mathf.Min(-15.10f, bx + 1.29f);
                    if (bxEnd - bx < 0.25f) continue;
                    float zJit = (StrataHash01(r * 37 + Mathf.RoundToInt(bx * 10)) - 0.5f) * 0.03f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3((bx + bxEnd) * 0.5f, (y0 + y1) * 0.5f, retZ - 0.38f + zJit), Quaternion.identity, new Vector3(bxEnd - bx, y1 - y0, 0.82f), 0.30f);
                }
            }
            // 挡土墙顶部连续挑檐压顶厚条石（X=-49.52..-15.08，严格停在左右石阶内侧护栏之外，零穿模！）与5座竖向扶壁壁柱
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-32.30f, 0.07f, retZ - 0.34f), Quaternion.identity, new Vector3(34.44f, 0.20f, 1.02f), 0.30f);
            for (int cp = 0; cp <= 4; cp++)
            {
                float px = -48.52f + cp * 6.55f;
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(px, -1.18f, retZ + 0.08f), Quaternion.identity, new Vector3(0.78f, 2.52f, 0.36f), 0.30f);
            }

            // 3b. 区域A2东西两侧同风格深冷灰三维雕凿湿裂石板直跑阶梯（与上下层地面共用同一雕凿湿板岩材质与暗缝砂浆，精确嵌入挡土墙两侧开口，零色差零穿模！）
            float[] stairCenterXs = { -52.65f, -11.95f };
            for (int st = 0; st < stairCenterXs.Length; st++)
            {
                float scx = stairCenterXs[st];
                const float stairClearW = 4.36f;
                const float stairHalfW = stairClearW * 0.5f;
                const float stairTopZ = -8.28f;
                const float stairTotalRun = 7.14f;
                const float stairTotalDrop = 2.38f;
                const int stairSteps = 14;
                float sRun = stairTotalRun / stairSteps;
                float sRise = stairTotalDrop / stairSteps;
                int stSeedBase = 17400 + st * 900;

                // 阶梯下方连续暗缝砂浆斜底衬（封死踏步石缝，绝不漏空）
                Vector3 sm0 = new Vector3(scx - stairHalfW - 0.38f, 0.01f, stairTopZ + 0.08f);
                Vector3 sm1 = new Vector3(scx - stairHalfW - 0.38f, -2.41f, stairTopZ - stairTotalRun - 0.06f);
                Vector3 sm2 = new Vector3(scx + stairHalfW + 0.38f, -2.41f, stairTopZ - stairTotalRun - 0.06f);
                Vector3 sm3 = new Vector3(scx + stairHalfW + 0.38f, 0.01f, stairTopZ + 0.08f);
                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    sm1, sm0, sm3, sm2,
                    new Vector2(sm1.x * 0.35f, sm1.z * 0.35f),
                    new Vector2(sm0.x * 0.35f, sm0.z * 0.35f),
                    new Vector2(sm3.x * 0.35f, sm3.z * 0.35f),
                    new Vector2(sm2.x * 0.35f, sm2.z * 0.35f),
                    new Vector3(0f, 0.94f, -0.32f).normalized);

                // 14级错缝不等宽三维倒角雕凿石板踏步
                for (int s = 0; s < stairSteps; s++)
                {
                    float zNorth = stairTopZ - s * sRun + (s == 0 ? 0.06f : 0.025f);
                    float zSouth = stairTopZ - (s + 1) * sRun - 0.018f;
                    float yStepTop = 0.036f - s * sRise;
                    float yStepBot = yStepTop - sRise - 0.16f;

                    // 每级踏步由3块不等宽错缝雕凿古石条拼成，赋予微小风化倾角与倒角缝隙
                    float f1 = Mathf.Lerp(0.28f, 0.38f, StrataHash01(stSeedBase + s * 19 + 3));
                    float f2 = Mathf.Lerp(0.63f, 0.73f, StrataHash01(stSeedBase + s * 23 + 7));
                    float[] splitFracs = { 0f, f1, f2, 1f };
                    for (int b = 0; b < 3; b++)
                    {
                        float bx0 = Mathf.Lerp(scx - stairHalfW, scx + stairHalfW, splitFracs[b]) + 0.014f;
                        float bx1 = Mathf.Lerp(scx - stairHalfW, scx + stairHalfW, splitFracs[b + 1]) - 0.014f;
                        int blkSeed = stSeedBase + s * 41 + b * 13;
                        float yJit = (StrataHash01(blkSeed) - 0.5f) * 0.014f;
                        float zLipJit = (StrataHash01(blkSeed + 5) - 0.5f) * 0.018f;
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(bx0, 0f, zSouth + zLipJit),
                            new Vector3(bx0, 0f, zNorth),
                            new Vector3(bx1, 0f, zNorth),
                            new Vector3(bx1, 0f, zSouth - zLipJit),
                            yStepBot, yStepTop + yJit, 0.022f, blkSeed, 0.35f);
                    }
                }

                // 阶梯顶部与上层中央谷地地面无缝咬合的5块过渡封口厚石板及两侧护边外肩封盖板（填死Z=-8.23..-7.54与护边外肩空隙，底衬高度独立错开至0.008f杜绝共面闪烁）
                float topSpanX0 = (st == 0) ? -56.15f : -15.24f;
                float topSpanX1 = (st == 0) ? -49.48f : -8.40f;
                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(topSpanX0, 0.008f, stairTopZ + 0.02f),
                    new Vector3(topSpanX0, 0.008f, -7.50f),
                    new Vector3(topSpanX1, 0.008f, -7.50f),
                    new Vector3(topSpanX1, 0.008f, stairTopZ + 0.02f),
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);

                const int topThresholdBlocks = 5;
                for (int tb = 0; tb < topThresholdBlocks; tb++)
                {
                    float tx0 = Mathf.Lerp(topSpanX0, topSpanX1, tb / (float)topThresholdBlocks) + 0.016f;
                    float tx1 = Mathf.Lerp(topSpanX0, topSpanX1, (tb + 1) / (float)topThresholdBlocks) - 0.016f;
                    int tSeed = stSeedBase + 510 + tb * 23;
                    float tTopY = 0.048f + (StrataHash01(tSeed) - 0.5f) * 0.012f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(tx0, 0f, stairTopZ + 0.055f),
                        new Vector3(tx0, 0f, -7.53f),
                        new Vector3(tx1, 0f, -7.53f),
                        new Vector3(tx1, 0f, stairTopZ + 0.055f),
                        -0.24f, tTopY, 0.022f, tSeed, 0.35f);
                }

                // 阶梯底部与A2盆地地面平顺衔接的3块落地过渡厚石板（Z=-16.18..-15.42）
                for (int lb = 0; lb < 3; lb++)
                {
                    float lx0 = Mathf.Lerp(scx - stairHalfW - 0.12f, scx + stairHalfW + 0.12f, lb / 3f) + 0.018f;
                    float lx1 = Mathf.Lerp(scx - stairHalfW - 0.12f, scx + stairHalfW + 0.12f, (lb + 1) / 3f) - 0.018f;
                    int lSeed = stSeedBase + 620 + lb * 17;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(lx0, 0f, -16.18f),
                        new Vector3(lx0, 0f, -15.42f),
                        new Vector3(lx1, 0f, -15.42f),
                        new Vector3(lx1, 0f, -16.18f),
                        -2.55f, -2.352f + (StrataHash01(lSeed) - 0.5f) * 0.012f, 0.024f, lSeed, 0.35f);
                }

                // 双侧低矮残断错缝条石阶梯护边（宽0.40m，高出踏步0.28~0.42m，与哥特废墟挡土墙同材质自然风化咬合，绝不外扩穿模！）
                const float curbW = 0.40f;
                const int curbBlocks = 6;
                for (int side = -1; side <= 1; side += 2)
                {
                    float cxCenter = scx + side * (stairHalfW + curbW * 0.5f + 0.015f);
                    for (int cb = 0; cb < curbBlocks; cb++)
                    {
                        float cz0 = Mathf.Lerp(stairTopZ + 0.05f, stairTopZ - stairTotalRun - 0.05f, cb / (float)curbBlocks);
                        float cz1 = Mathf.Lerp(stairTopZ + 0.05f, stairTopZ - stairTotalRun - 0.05f, (cb + 1) / (float)curbBlocks) + 0.02f;
                        float midT = (cb + 0.45f) / curbBlocks;
                        float stepRefY = 0.036f - midT * stairTotalDrop;
                        int cbSeed = stSeedBase + 750 + (side + 1) * 37 + cb * 19;
                        float curbRaise = (cb == 0 ? 0.42f : (cb == curbBlocks - 1 ? 0.34f : 0.28f)) + (StrataHash01(cbSeed) - 0.5f) * 0.06f;
                        float curbTopY = stepRefY + curbRaise;
                        float curbBotY = Mathf.Min(-2.48f, stepRefY - 0.85f);
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(cxCenter - curbW * 0.5f, 0f, cz1),
                            new Vector3(cxCenter - curbW * 0.5f, 0f, cz0),
                            new Vector3(cxCenter + curbW * 0.5f, 0f, cz0),
                            new Vector3(cxCenter + curbW * 0.5f, 0f, cz1),
                            curbBotY, curbTopY, 0.024f, cbSeed, 0.34f);
                    }
                }

                // 挡土墙端头与石阶内侧护边之间的齐平收口条石垛（填实0.44m构造缝且零重叠）
                float pierX0 = (st == 0) ? (scx + stairHalfW + curbW + 0.03f) : -15.08f;
                float pierX1 = (st == 0) ? -49.52f : (scx - stairHalfW - curbW - 0.03f);
                if (pierX1 - pierX0 > 0.08f)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone,
                        new Vector3((pierX0 + pierX1) * 0.5f, -1.14f, retZ - 0.34f),
                        Quaternion.identity,
                        new Vector3(pierX1 - pierX0, 2.62f, 0.96f),
                        0.30f);
                }

                // 阶梯东西两侧护边外肩上层地面封口石板（Z=-11.10..-8.27），与顶部过渡板及主网格严格分区零重叠
                (float sx0, float sx1)[] shoulderSpans = (st == 0)
                    ? new[] { (-56.15f, scx - stairHalfW - curbW - 0.02f), (scx + stairHalfW + curbW + 0.02f, -49.48f) }
                    : new[] { (-15.24f, scx - stairHalfW - curbW - 0.02f), (scx + stairHalfW + curbW + 0.02f, -8.40f) };
                for (int sh = 0; sh < shoulderSpans.Length; sh++)
                {
                    float sx0 = shoulderSpans[sh].sx0;
                    float sx1 = shoulderSpans[sh].sx1;
                    if (sx1 - sx0 < 0.18f) continue;

                    AppendQuadOutward(verts, norms, uvs, trisMortar,
                        new Vector3(sx0, 0.008f, retZ + 0.10f),
                        new Vector3(sx0, 0.008f, stairTopZ + 0.01f),
                        new Vector3(sx1, 0.008f, stairTopZ + 0.01f),
                        new Vector3(sx1, 0.008f, retZ + 0.10f),
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);

                    const int shRows = 2;
                    for (int sr = 0; sr < shRows; sr++)
                    {
                        float sz0 = Mathf.Lerp(retZ + 0.12f, stairTopZ + 0.01f, sr / (float)shRows) + 0.015f;
                        float sz1 = Mathf.Lerp(retZ + 0.12f, stairTopZ + 0.01f, (sr + 1) / (float)shRows) - 0.015f;
                        int shSeed = stSeedBase + 840 + sh * 31 + sr * 17;
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(sx0 + 0.015f, 0f, sz0),
                            new Vector3(sx0 + 0.015f, 0f, sz1),
                            new Vector3(sx1 - 0.015f, 0f, sz1),
                            new Vector3(sx1 - 0.015f, 0f, sz0),
                            -0.36f, 0.048f + (StrataHash01(shSeed) - 0.5f) * 0.010f, 0.020f, shSeed, 0.35f);
                    }
                }
            }

            // 挡土墙压顶条石后侧至回廊石板南缘之间的连续封口石带（X=-49.46..-22.28, Z=-11.10..-10.38），与主网格Z>=-10.34严格错开不重叠
            AppendQuadOutward(verts, norms, uvs, trisMortar,
                new Vector3(-49.46f, 0.008f, -11.12f),
                new Vector3(-49.46f, 0.008f, -10.35f),
                new Vector3(-22.28f, 0.008f, -10.35f),
                new Vector3(-22.28f, 0.008f, -11.12f),
                Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);
            for (float rx = -49.44f; rx < -22.35f; rx += 1.42f)
            {
                float rx1 = Mathf.Min(-22.28f, rx + 1.39f);
                if (rx1 - rx < 0.30f) continue;
                int rCapSeed = 15920 + Mathf.Abs(Mathf.RoundToInt(rx * 29f));
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(rx + 0.015f, 0f, -11.08f),
                    new Vector3(rx + 0.015f, 0f, -10.40f),
                    new Vector3(rx1 - 0.015f, 0f, -10.40f),
                    new Vector3(rx1 - 0.015f, 0f, -11.08f),
                    -0.26f, 0.049f + (StrataHash01(rCapSeed) - 0.5f) * 0.010f, 0.022f, rCapSeed, 0.34f);
            }

            // 4. 下层区域A2南缘浅水悬崖台地（Y=-2.40m）：连续无锯齿暗缝底衬 + 错缝不等大裂石板地面 + 双层多边形悬挑崖口裂石大板 + 直折段残断厚条石矮护墙（1:1对齐目标边缘概念图1！）
            const float mortarStepX = 0.60f;
            for (float lx = -55.0f; lx < -9.8f; lx += mortarStepX)
            {
                float lxNext = Mathf.Min(-9.8f, lx + mortarStepX);
                float zSouthL = EvaluateCentralSouthBrinkZ(lx) + 0.34f;
                float zSouthR = EvaluateCentralSouthBrinkZ(lxNext) + 0.34f;
                bool underStairWell = (lx < -49.6f || lxNext > -15.0f);
                float zNorthCap = underStairWell ? -15.42f : -11.32f;
                Vector3 m0 = new Vector3(lx, -2.418f, zSouthL);
                Vector3 m1 = new Vector3(lx, -2.418f, zNorthCap);
                Vector3 m2 = new Vector3(lxNext, -2.418f, zNorthCap);
                Vector3 m3 = new Vector3(lxNext, -2.418f, zSouthR);
                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    m0, m1, m2, m3,
                    new Vector2(m0.x * 0.36f, m0.z * 0.36f),
                    new Vector2(m1.x * 0.36f, m1.z * 0.36f),
                    new Vector2(m2.x * 0.36f, m2.z * 0.36f),
                    new Vector2(m3.x * 0.36f, m3.z * 0.36f),
                    Vector3.up);
            }

            // (4a) 台地内部错缝不等大碎裂古石板（采用工字错缝打破十字棋盘网格，南缘精确停在悬挑崖口大板内缘之外，彻底消除1.3m双层石板重叠闪烁！）
            int zRowIdx = 0;
            for (float lz = -32.2f; lz < -11.55f; lz += 1.32f, zRowIdx++)
            {
                float rowStagger = (zRowIdx % 2) * 0.68f;
                for (float lx = -54.8f + rowStagger; lx < -10.1f; lx += 1.38f)
                {
                    float cx = lx + 0.69f;
                    float cz = lz + 0.66f;
                    float localBrinkZ = EvaluateCentralSouthBrinkZ(cx);
                    if (lz < localBrinkZ + 1.92f)
                    {
                        continue;
                    }
                    // 精确避开东西两侧直跑石阶及底部落地过渡板（杜绝任何一块地面石板切入石阶踏步或侧护边！）
                    if ((lx < -49.75f && lz + 1.32f > -16.22f) || (lx + 1.38f > -14.85f && lz + 1.32f > -16.22f))
                    {
                        continue;
                    }

                    Vector2 mc = new Vector2(cx, cz);
                    int sHash = 16200 + Mathf.Abs(Mathf.RoundToInt(cx * 37f + cz * 79f));
                    float dPoolA = Vector2.Distance(mc, new Vector2(-38.5f, -19.2f)) / 3.8f;
                    float dPoolB = Vector2.Distance(mc, new Vector2(-26.5f, -18.8f)) / 4.2f;
                    float dPoolC = Vector2.Distance(mc, new Vector2(-32.5f, -22.5f)) / 2.8f;
                    float submerge = Mathf.Max(Smoothstep(1.1f, 0.25f, dPoolA), Mathf.Max(Smoothstep(1.1f, 0.25f, dPoolB), Smoothstep(1.1f, 0.25f, dPoolC)));
                    if (submerge > 0.78f && StrataHash01(sHash + 9) > 0.42f)
                    {
                        continue;
                    }

                    float slabTop = Mathf.Lerp(-2.345f, -2.392f, submerge) + (StrataHash01(sHash) - 0.5f) * 0.020f;
                    Vector2 jA = new Vector2((StrataHash01(sHash + 1) - 0.5f) * 0.14f, (StrataHash01(sHash + 2) - 0.5f) * 0.14f);
                    Vector2 jB = new Vector2((StrataHash01(sHash + 3) - 0.5f) * 0.14f, (StrataHash01(sHash + 4) - 0.5f) * 0.14f);

                    // 约42%的石格自然裂分为两块大小不一的错缝条石，彻底消除整齐方砖感
                    if (StrataHash01(sHash + 15) < 0.42f)
                    {
                        float splitFrac = Mathf.Lerp(0.38f, 0.62f, StrataHash01(sHash + 21));
                        float midX = Mathf.Lerp(lx + 0.04f, lx + 1.34f, splitFrac);
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(lx + 0.03f + jA.x * 0.6f, 0f, lz + 0.03f + jA.y),
                            new Vector3(lx + 0.03f - jB.x * 0.6f, 0f, lz + 1.29f + jA.y),
                            new Vector3(midX - 0.025f, 0f, lz + 1.29f + jB.y * 0.6f),
                            new Vector3(midX - 0.025f, 0f, lz + 0.03f - jB.y * 0.6f),
                            -2.54f, slabTop, 0.024f, sHash + 31, 0.35f);
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(midX + 0.025f, 0f, lz + 0.03f - jB.y * 0.6f),
                            new Vector3(midX + 0.025f, 0f, lz + 1.29f + jB.y * 0.6f),
                            new Vector3(lx + 1.35f + jB.x * 0.6f, 0f, lz + 1.29f + jB.y),
                            new Vector3(lx + 1.35f + jA.x * 0.6f, 0f, lz + 0.03f - jB.y),
                            -2.54f, slabTop + (StrataHash01(sHash + 41) - 0.5f) * 0.016f, 0.024f, sHash + 53, 0.35f);
                    }
                    else
                    {
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                            new Vector3(lx + 0.03f + jA.x, 0f, lz + 0.03f + jA.y),
                            new Vector3(lx + 0.03f - jB.x, 0f, lz + 1.29f + jA.y),
                            new Vector3(lx + 1.35f + jB.x, 0f, lz + 1.29f + jB.y),
                            new Vector3(lx + 1.35f + jA.x, 0f, lz + 0.03f - jB.y),
                            -2.54f, slabTop, 0.026f, sHash, 0.35f);
                    }
                }
            }

            // (4b) 沿南崖唇口全线（X=-55.0..-9.8）按共享平滑内法线铺筑无缝咬合的双层错落悬挑多边形裂石大板 + 崖口碎裂小楔石（彻底消除相邻石板内侧三角黑缝，还原图1探出深渊的厚重层叠石板边缘！）
            var rimXs = new List<float> { -55.0f };
            int rimStepSeed = 0;
            while (rimXs[rimXs.Count - 1] < -9.85f)
            {
                float stepW = Mathf.Lerp(1.24f, 1.84f, StrataHash01(17100 + rimStepSeed * 43 + 3));
                float nx = Mathf.Min(-9.8f, rimXs[rimXs.Count - 1] + stepW);
                if (-9.8f - nx < 0.65f)
                {
                    nx = -9.8f;
                }
                rimXs.Add(nx);
                rimStepSeed++;
            }

            int rimNodeCount = rimXs.Count;
            var rimPts = new Vector3[rimNodeCount];
            var rimVertexOutN = new Vector3[rimNodeCount];
            var rimVertexUpIn = new float[rimNodeCount];
            for (int k = 0; k < rimNodeCount; k++)
            {
                float kx = rimXs[k];
                rimPts[k] = new Vector3(kx, 0f, EvaluateCentralSouthBrinkZ(kx));
                float xPrev = Mathf.Max(-56.0f, kx - 1.1f);
                float xNext = Mathf.Min(-9.0f, kx + 1.1f);
                Vector3 tDir = new Vector3(xNext - xPrev, 0f, EvaluateCentralSouthBrinkZ(xNext) - EvaluateCentralSouthBrinkZ(xPrev)).normalized;
                // 限制内法线偏转角幅度，防止凹湾处内侧顶点交叉自交或张开黑缝
                Vector3 rawOut = new Vector3(tDir.z, 0f, -tDir.x).normalized;
                rimVertexOutN[k] = Vector3.Lerp(Vector3.back, rawOut, 0.42f).normalized;
                rimVertexUpIn[k] = Mathf.Lerp(1.76f, 1.92f, StrataHash01(17300 + k * 29));
            }

            for (int rimIdx = 0; rimIdx < rimNodeCount - 1; rimIdx++)
            {
                int rSeed = 17100 + rimIdx * 43;
                Vector3 pL = rimPts[rimIdx];
                Vector3 pR = rimPts[rimIdx + 1];
                float midRimX = (pL.x + pR.x) * 0.5f;
                Vector3 pM = new Vector3(midRimX, 0f, EvaluateCentralSouthBrinkZ(midRimX));

                Vector3 outNL = rimVertexOutN[rimIdx];
                Vector3 outNR = rimVertexOutN[rimIdx + 1];
                Vector3 outNM = (outNL + outNR).normalized;
                Vector3 inNL = -outNL;
                Vector3 inNR = -outNR;
                Vector3 inNM = -outNM;
                Vector3 tang = (pR - pL);
                tang.y = 0f;
                tang = tang.sqrMagnitude > 1e-5f ? tang.normalized : Vector3.right;

                // 下层外挑承托厚岩板（探出崖口0.28~0.64米，在石板下方形成图1标志性的二级层叠挑石嘴！）
                float lowOutL = Mathf.Lerp(0.24f, 0.48f, StrataHash01(rSeed + 7));
                float lowOutM = Mathf.Lerp(0.38f, 0.66f, StrataHash01(rSeed + 11));
                float lowOutR = Mathf.Lerp(0.22f, 0.46f, StrataHash01(rSeed + 13));
                float lowTopY = -2.53f - StrataHash01(rSeed + 17) * 0.06f;
                Vector3[] lowerShelfPoly =
                {
                    pL + inNL * 0.95f + tang * 0.02f,
                    pR + inNR * 0.95f - tang * 0.02f,
                    pR + outNR * lowOutR - tang * 0.02f,
                    pM + outNM * lowOutM + tang * ((StrataHash01(rSeed + 19) - 0.5f) * 0.20f),
                    pL + outNL * lowOutL + tang * 0.02f
                };
                AppendChiseledOverhangingRimPolygon(
                    verts, norms, uvs, trisStone,
                    lowerShelfPoly, inNM,
                    corbelBottomY: -3.28f,
                    lipBottomY: lowTopY - 0.26f,
                    topY: lowTopY,
                    bevelInset: 0.035f,
                    hashSeed: rSeed + 23,
                    uvScale: 0.34f);

                // 上层与地面齐平的多边形悬挑主裂石大板（左右相邻大板共享节点内法线，接缝严丝合缝仅留2cm天然石缝，向外探出0.14~0.44米形成折线崩裂悬崖边！）
                float upOutL = Mathf.Lerp(0.12f, 0.30f, StrataHash01(rSeed + 37));
                float upOutM1 = Mathf.Lerp(0.22f, 0.45f, StrataHash01(rSeed + 41));
                float upOutM2 = Mathf.Lerp(0.18f, 0.42f, StrataHash01(rSeed + 43));
                float upOutR = Mathf.Lerp(0.12f, 0.30f, StrataHash01(rSeed + 47));
                float capTopY = -2.338f + (StrataHash01(rSeed + 53) - 0.5f) * 0.018f;

                Vector3 q35 = Vector3.Lerp(pL, pR, 0.36f);
                q35.z = EvaluateCentralSouthBrinkZ(q35.x);
                Vector3 q70 = Vector3.Lerp(pL, pR, 0.70f);
                q70.z = EvaluateCentralSouthBrinkZ(q70.x);

                Vector3[] upperCapPoly =
                {
                    pL + inNL * rimVertexUpIn[rimIdx] + tang * 0.012f,
                    pR + inNR * rimVertexUpIn[rimIdx + 1] - tang * 0.012f,
                    pR + outNR * upOutR - tang * 0.012f,
                    q70 + outNM * upOutM2,
                    q35 + outNM * upOutM1,
                    pL + outNL * upOutL + tang * 0.012f
                };
                AppendChiseledOverhangingRimPolygon(
                    verts, norms, uvs, trisStone,
                    upperCapPoly, inNM,
                    corbelBottomY: -2.92f,
                    lipBottomY: capTopY - 0.22f,
                    topY: capTopY,
                    bevelInset: 0.030f,
                    hashSeed: rSeed + 59,
                    uvScale: 0.35f);

                // 在大板内侧接缝处点缀1~2块不规则扁平碎裂小石片（1:1还原图1大悬挑板后侧散落的碎石片细节！）
                int spallCount = 1 + (rimIdx % 2);
                for (int sp = 0; sp < spallCount; sp++)
                {
                    int spSeed = rSeed + 101 + sp * 29;
                    float tAlong = (sp == 0) ? Mathf.Lerp(0.18f, 0.46f, StrataHash01(spSeed)) : Mathf.Lerp(0.56f, 0.84f, StrataHash01(spSeed));
                    Vector3 spBase = Vector3.Lerp(pL, pR, tAlong) + inNM * Mathf.Lerp(0.75f, 1.58f, StrataHash01(spSeed + 3));
                    float rW = Mathf.Lerp(0.22f, 0.36f, StrataHash01(spSeed + 7));
                    float rD = Mathf.Lerp(0.18f, 0.30f, StrataHash01(spSeed + 11));
                    float yawRad = StrataHash01(spSeed + 13) * Mathf.PI;
                    Vector3 uDir = new Vector3(Mathf.Cos(yawRad), 0f, Mathf.Sin(yawRad));
                    Vector3 vDir = new Vector3(-uDir.z, 0f, uDir.x);
                    AppendBeveledQuadSlab(
                        verts, norms, uvs, trisStone,
                        spBase - uDir * rW - vDir * rD,
                        spBase - uDir * (rW * 0.82f) + vDir * rD,
                        spBase + uDir * rW + vDir * (rD * 0.86f),
                        spBase + uDir * (rW * 0.90f) - vDir * (rD * 0.92f),
                        capTopY - 0.015f,
                        capTopY + 0.036f + StrataHash01(spSeed + 17) * 0.014f,
                        0.020f,
                        spSeed + 19,
                        0.36f);
                }
            }

            // (4c) 下层南缘临渊4段直折弦线残断厚条石矮护墙（紧贴崖口石板外缘砌筑3~5层厚重条石与阶梯断口，还原图1残断护墙体量！）
            (float xStart, float xMid, float xEnd, int maxCourses)[] a2BrinkParapets =
            {
                (-51.8f, -48.5f, -45.2f, 5),
                (-41.0f, -38.1f, -35.2f, 4),
                (-29.8f, -27.2f, -24.6f, 4),
                (-19.8f, -16.9f, -14.0f, 5)
            };
            for (int bp = 0; bp < a2BrinkParapets.Length; bp++)
            {
                var spec = a2BrinkParapets[bp];
                Vector3[] chordNodes =
                {
                    new Vector3(spec.xStart, -2.34f, EvaluateCentralSouthBrinkZ(spec.xStart) + 0.36f),
                    new Vector3(spec.xMid, -2.34f, EvaluateCentralSouthBrinkZ(spec.xMid) + 0.40f),
                    new Vector3(spec.xEnd, -2.34f, EvaluateCentralSouthBrinkZ(spec.xEnd) + 0.36f)
                };
                for (int ch = 0; ch < 2; ch++)
                {
                    Vector3 cA = chordNodes[ch];
                    Vector3 cB = chordNodes[ch + 1];
                    float chordLen = Vector3.Distance(cA, cB);
                    Vector3 cDir = (cB - cA).normalized;
                    Quaternion cRot = Quaternion.LookRotation(cDir, Vector3.up);
                    const float blockLen = 0.78f;

                    for (int course = 0; course < spec.maxCourses; course++)
                    {
                        float stagger = (course % 2) * (blockLen * 0.48f);
                        int bCount = Mathf.Max(1, Mathf.FloorToInt((chordLen - stagger) / blockLen));
                        for (int bi = 0; bi < bCount; bi++)
                        {
                            float sAlong = stagger + (bi + 0.5f) * blockLen;
                            float globalT = (ch * 0.5f) + (sAlong / Mathf.Max(0.5f, chordLen)) * 0.5f;
                            float endDrop = Mathf.Min(globalT * 4.2f, (1f - globalT) * 4.2f);
                            int allowC = Mathf.Clamp(Mathf.RoundToInt(spec.maxCourses * Mathf.Clamp01(endDrop)), 1, spec.maxCourses);
                            int bSeed = 17800 + bp * 97 + ch * 41 + course * 19 + bi;
                            if (course >= allowC || (course == allowC - 1 && StrataHash01(bSeed + 5) > 0.80f))
                            {
                                continue;
                            }
                            Vector3 bPos = Vector3.Lerp(cA, cB, Mathf.Clamp01(sAlong / chordLen));
                            bPos.y = -2.34f + (course + 0.5f) * 0.21f;
                            Quaternion jRot = cRot * Quaternion.Euler((StrataHash01(bSeed) - 0.5f) * 2.0f, (StrataHash01(bSeed + 1) - 0.5f) * 2.4f, (StrataHash01(bSeed + 2) - 0.5f) * 1.6f);
                            AppendOrientedStoneBox(verts, norms, uvs, trisStone, bPos, jRot, new Vector3(0.56f, 0.205f, blockLen - 0.025f), 0.32f);
                        }
                    }
                }
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, chordNodes[0] + new Vector3(-0.42f, 0.10f, 0.22f), Quaternion.Euler(8f, 28f, -11f), new Vector3(0.48f, 0.19f, 0.68f), 0.32f);
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, chordNodes[2] + new Vector3(0.44f, 0.10f, 0.26f), Quaternion.Euler(-7f, -34f, 9f), new Vector3(0.46f, 0.19f, 0.64f), 0.32f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMortar, 0);
            mesh.SetTriangles(trisStone, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>构建区块二双层中央谷地石板地面、2.4米挡土墙及三处阶梯斜坡节点。</summary>
        private static GameObject CreateCentralValleyChiseledFloorsAndRetainingWall(Transform parent, string objName)
        {
            Mesh mesh = RebuildCentralValleyChiseledFloorMeshAsset();

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            rootGo.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateDarkCreviceMortarMaterial(), GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false) };
            rootGo.AddComponent<MeshCollider>().sharedMesh = mesh;

            // 西石台6级宽台阶与区域A2东西两侧14级直跑石阶的平顺行走斜坡碰撞体
            var pRamp = new GameObject("西石台入谷6级宽石阶平顺斜坡");
            pRamp.transform.SetParent(rootGo.transform, false);
            pRamp.transform.localPosition = new Vector3(-57.1f, 0.40f, -0.5f);
            pRamp.transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(0.85f, 3.0f) * Mathf.Rad2Deg);
            pRamp.AddComponent<BoxCollider>().size = new Vector3(3.35f, 0.14f, 6.0f);

            float a2StairDiag = Mathf.Sqrt(7.14f * 7.14f + 2.38f * 2.38f);
            Quaternion a2StairRot = Quaternion.LookRotation(new Vector3(0f, -2.38f, -7.14f).normalized, Vector3.up);
            var westStairRamp = new GameObject("区域A2西侧北向南下沉直跑石阶平顺斜坡");
            westStairRamp.transform.SetParent(rootGo.transform, false);
            westStairRamp.transform.localPosition = new Vector3(-52.65f, -1.21f, -11.85f);
            westStairRamp.transform.localRotation = a2StairRot;
            westStairRamp.AddComponent<BoxCollider>().size = new Vector3(4.36f, 0.16f, a2StairDiag + 0.25f);

            var eastStairRamp = new GameObject("区域A2东侧南向北回升直跑石阶平顺斜坡");
            eastStairRamp.transform.SetParent(rootGo.transform, false);
            eastStairRamp.transform.localPosition = new Vector3(-11.95f, -1.21f, -11.85f);
            eastStairRamp.transform.localRotation = a2StairRot;
            eastStairRamp.AddComponent<BoxCollider>().size = new Vector3(4.36f, 0.16f, a2StairDiag + 0.25f);

            return rootGo;
        }

        /// <summary>
        /// 按重新绘制的四视角100%同步“上下双层中央谷地”概念图完整组装区块二全部上层与下层建筑、三维湿裂石板、镜面水洼与三级嶙峋雕刻南崖。
        /// </summary>
        private static void BuildRefinedBlock2TwoTierCentralValley(Transform root)
        {
            Material coldRimRockMat = GetOrCreateSculptedCliffModuleMaterial();

            // =========================================================================
            // 0. 上下双层一体式三维雕凿湿裂石板路、西石台宽阶、2.4m齐平条石挡土墙与下层4段临渊残砖护墙
            // =========================================================================
            var floorGrp = CreateChildGroup(root, "双层中央谷地_全3D雕凿湿裂古石板与2.4米挡土墙");
            CreateCentralValleyChiseledFloorsAndRetainingWall(floorGrp, "双层谷地三维碎裂石板与连续条石挡土墙");

            CreateOrganicShallowWaterSheet(floorGrp, "中央主石道镜面浅雨水_西段", "AreaB1_RoadWest", new Vector3(-39.5f, 0f, -0.8f), Quaternion.identity, new Vector2(28.0f, 9.5f), 0.032f, 6101, 0.16f);
            CreateOrganicShallowWaterSheet(floorGrp, "中央主石道镜面浅雨水_东段", "AreaB1_RoadEast", new Vector3(-7.5f, 0f, -0.5f), Quaternion.identity, new Vector2(30.0f, 8.5f), 0.032f, 6102, 0.14f);
            CreateOrganicShallowWaterSheet(floorGrp, "北侧无顶大殿室内镜面浅雨水", "AreaB1_NavePool", new Vector3(-35.8f, 0f, 11.5f), Quaternion.identity, new Vector2(20.5f, 9.8f), 0.032f, 6103, 0.12f);

            // =========================================================================
            // 1. 上层北侧：西山墙单玫瑰圆窗无顶哥特大教堂 + 4道露骨弯曲石拱肋 + 东北八角弯肋洗礼堂 + 铁栅栏尖拱短残墙与枯树
            // =========================================================================
            var northCathedral = CreateChildGroup(root, "上层北侧_玫瑰圆窗露骨石肋无顶哥特大殿与八角洗礼堂");
            PopulateRuinedInteriorFloorAndRubble(northCathedral, new Vector3(-46.2f, 0f, 6.4f), new Vector3(-25.2f, 0f, 16.6f), 101);

            // 1a. 一体式1:1米制等比UV无重叠哥特大殿西立面（消除左右窗墙0.45倍挤压、扶壁柱2.38倍纵向拉伸、玫瑰窗长方形漏空与崭新三角山墙）
            CreateRuinedCathedralWestFacade(northCathedral, "大教堂西立面_等比无重叠残损玫瑰窗山墙", new Vector3(-47.00f, 0.0f, 11.50f));
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", northCathedral, new Vector3(-47.62f, 0.48f, 14.35f), Quaternion.Euler(8f, -90f, 0f), Vector3.one * 0.48f, 0.0f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", northCathedral, new Vector3(-47.62f, 0.52f, 8.85f), Quaternion.Euler(6f, -88f, -10f), Vector3.one * 0.46f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", northCathedral, new Vector3(-48.35f, 0.02f, 6.35f), Quaternion.Euler(0f, 42f, 0f), Vector3.one * 0.94f, 0.05f);
            PlaceAlignedPrefab(GE + "SM_Chunk_02a.prefab", northCathedral, new Vector3(-48.05f, 0.04f, 8.25f), Quaternion.Euler(7f, -28f, 5f), Vector3.one * 0.78f, 0.06f);

            // 1b. 中殿南北3跨花窗侧墙（严格等比缩放且留出4cm间隔，杜绝相邻墙段及与西立面的模型重叠，顶部加装1:1阶梯崩裂残垛）
            for (int bay = 0; bay < 3; bay++)
            {
                float bayCenterX = -43.20f + bay * 7.48f;
                string southPrefab = GE + (bay == 1 ? "SM_WindowWall_02a.prefab" : "SM_WindowWall_01a.prefab");
                string northPrefab = GE + (bay == 1 ? "SM_WindowWall_01a.prefab" : "SM_WindowWall_02a.prefab");
                GameObject sWall = PlaceWallSegment(southPrefab, northCathedral, new Vector3(bayCenterX, 0.0f, 5.85f), Vector3.right, new Vector3(0.95f, 1.00f, 0.930f), 0.14f);
                GameObject nWall = PlaceWallSegment(northPrefab, northCathedral, new Vector3(bayCenterX, 0.0f, 17.15f), Vector3.right, new Vector3(0.95f, 1.00f, 0.930f), 0.14f, true);
                CreateSteppedBrokenWallCrest(northCathedral, sWall, Vector3.right, 110 + bay, deeperCollapse: bay == 2);
                CreateSteppedBrokenWallCrest(northCathedral, nWall, Vector3.right, 120 + bay, deeperCollapse: bay == 1);
            }

            // 1c. 南北两侧飞扶壁与1:1无拉伸三退阶外扶壁柱（实测飞扶壁外沿精准贴合零穿插，南侧东端第4榀飞券坍塌仅留断墩与坠地碎石！）
            float[] pierHeightsSouth = { 7.65f, 7.95f, 7.35f, 4.75f };
            float[] pierHeightsNorth = { 7.85f, 7.45f, 8.05f, 6.85f };
            for (int fb = 0; fb < 4; fb++)
            {
                float fbx = -46.72f + fb * 7.42f;
                if (fb < 3)
                {
                    GameObject sFly = PlaceAlignedPrefab(GE + "SM_FlyingButtress_01.prefab", northCathedral, new Vector3(fbx, 0.0f, 4.02f), Quaternion.Euler(0f, -90f, 0f), new Vector3(0.54f, 0.68f, 0.60f), 0.12f, true);
                    float sOuterZ = (sFly != null && TryComputeMeshWorldBounds(sFly, out Bounds sfb)) ? (sfb.min.z - 0.50f) : 2.28f;
                    CreateRuinedOuterButtressPier(northCathedral, $"大殿南侧外扶壁柱_{fb + 1}", $"CathSouthPier_{fb}", new Vector3(fbx, 0.0f, sOuterZ), Quaternion.Euler(0f, 180f, 0f), pierHeightsSouth[fb], ruinCapMode: fb % 3);
                }
                else
                {
                    // 东端南侧飞扶壁已坍塌坠落：保留半截断墩并在地面散落断券碎块
                    CreateRuinedOuterButtressPier(northCathedral, "大殿南侧东端坍塌断扶壁墩", "CathSouthPier_Collapsed3", new Vector3(fbx, 0.0f, 2.38f), Quaternion.Euler(0f, 180f, 0f), pierHeightsSouth[fb], ruinCapMode: 0);
                    PlaceAlignedPrefab(GE + "SM_Debris_02a.prefab", northCathedral, new Vector3(fbx - 0.35f, 0.02f, 3.85f), Quaternion.Euler(0f, 64f, 0f), Vector3.one * 0.88f, 0.05f);
                    PlaceAlignedPrefab(GE + "SM_Chunk_03a.prefab", northCathedral, new Vector3(fbx + 0.55f, 0.04f, 3.25f), Quaternion.Euler(9f, -35f, -6f), Vector3.one * 0.82f, 0.06f);
                }

                GameObject nFly = PlaceAlignedPrefab(GE + "SM_FlyingButtress_01.prefab", northCathedral, new Vector3(fbx, 0.0f, 18.98f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.54f, 0.68f, 0.60f), 0.12f, true);
                float nOuterZ = (nFly != null && TryComputeMeshWorldBounds(nFly, out Bounds nfb)) ? (nfb.max.z + 0.50f) : 20.72f;
                CreateRuinedOuterButtressPier(northCathedral, $"大殿北侧外扶壁柱_{fb + 1}", $"CathNorthPier_{fb}", new Vector3(fbx, 0.0f, nOuterZ), Quaternion.identity, pierHeightsNorth[fb], ruinCapMode: (fb + 1) % 3);
            }
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", northCathedral, new Vector3(-39.30f, 0.45f, 1.95f), Quaternion.Euler(6f, 180f, 0f), Vector3.one * 0.45f, 0.0f, false);

            // 1d. 东墙下部1:1无挤压阶梯坍塌残翼墙 + 4道带中段崩断缺口的敞口露骨弯曲石拱肋 + 中殿地面坠落石肋残段
            CreateSteppedRuinedWingWall(northCathedral, "大殿东端南侧阶梯崩塌残翼", "CathEastSouthWing", new Vector3(-24.34f, 0.0f, 5.95f), Vector3.forward, totalLength: 2.95f, highEndY: 7.35f, lowEndY: 2.15f, wallThickness: 0.66f, seed: 301);
            CreateSteppedRuinedWingWall(northCathedral, "大殿东端北侧阶梯崩塌残翼", "CathEastNorthWing", new Vector3(-24.34f, 0.0f, 17.05f), Vector3.back, totalLength: 3.15f, highEndY: 7.75f, lowEndY: 2.75f, wallThickness: 0.66f, seed: 302);
            CreateExposedCathedralVaultRibs(northCathedral, "大教堂中殿敞口露骨弯曲石拱肋");
            CreateCarvedStoneColumnSegment(northCathedral, "中殿坠落石拱肋残段_1", "NaveFallenRibA", new Vector3(-32.4f, 0.26f, 10.8f), Quaternion.Euler(86f, 34f, 12f), shaftLength: 2.45f, shaftRadius: 0.24f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(northCathedral, "中殿坠落石拱肋残段_2", "NaveFallenRibB", new Vector3(-27.2f, 0.24f, 8.8f), Quaternion.Euler(88f, -52f, -8f), shaftLength: 2.15f, shaftRadius: 0.23f, hasBaseAndCapital: false);

            // 紧贴大教堂东北侧的“八角形露骨弯肋洗礼堂”（中心X=-19.4, Z=+13.4）
            CreateOctagonalOpenRibbedBaptistery(northCathedral, "八角形露骨弯肋哥特洗礼堂_四视角同步", new Vector3(-19.4f, 0.0f, 13.4f));
            PopulateRuinedInteriorFloorAndRubble(northCathedral, new Vector3(-22.2f, 0f, 10.6f), new Vector3(-16.6f, 0f, 16.2f), 203);

            // 洗礼堂南前方的“1段带锻铁栅栏尖拱短残墙 + 孤立苍劲枯树”（中心X=-13.6, Z=+5.3）
            CreateIronGratedRuinedArchWall(northCathedral, "带锻铁栅栏尖拱阶梯短残墙_四视角同步", new Vector3(-13.6f, 0.0f, 5.35f), Quaternion.Euler(0f, -10f, 0f));
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", northCathedral, new Vector3(-15.5f, 0.0f, 7.25f), Quaternion.Euler(0f, 38f, -5f), Vector3.one * 1.06f, 0.35f, false, "铁栅栏短残墙旁孤立枯树");
            PlaceAlignedPrefab(GE + "SM_Chunk_01a.prefab", northCathedral, new Vector3(-11.2f, 0.04f, 4.85f), Quaternion.Euler(6f, 72f, -5f), Vector3.one * 0.85f, 0.06f);

            // =========================================================================
            // 2. 上层东山湾：紧凑4级半圆弧形雕凿石阶台 + 3跨参差崩缺弧形哥特尖拱残廊 + 2截倾倒凹槽断石柱（中心X=+5.8, Z=+10.8）
            // =========================================================================
            var eastBayGrp = CreateChildGroup(root, "上层东山湾_四级弧形石阶与三跨尖拱残廊");
            Vector3 eastBayCenter = new Vector3(5.8f, 0.0f, 10.8f);
            Vector3 eastBayFaceDir = new Vector3(-0.84f, 0f, -0.54f).normalized;
            Quaternion eastBayRot = Quaternion.LookRotation(eastBayFaceDir, Vector3.up);
            CreateCurvedEastBayArcadeAndSteps(eastBayGrp, "东山湾四级弧形石阶与三跨尖拱残廊_四视角同步", eastBayCenter, eastBayFaceDir);
            CreateCarvedStoneColumnSegment(eastBayGrp, "东山湾倾倒凹槽石柱_台面", "EastBay_FallenColA", eastBayCenter + eastBayRot * new Vector3(-0.8f, 1.18f, 1.45f), eastBayRot * Quaternion.Euler(88f, 62f, 0f), shaftLength: 3.15f, shaftRadius: 0.31f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(eastBayGrp, "东山湾倾倒凹槽石柱_阶前", "EastBay_FallenColB", eastBayCenter + eastBayRot * new Vector3(1.65f, 0.32f, 5.55f), eastBayRot * Quaternion.Euler(86f, -48f, 0f), shaftLength: 2.85f, shaftRadius: 0.30f, hasBaseAndCapital: false);
            CreateOrganicShallowWaterSheet(eastBayGrp, "东山湾弧形石阶前镜面浅水洼", "EastBay_Puddle", eastBayCenter + eastBayFaceDir * 5.2f, eastBayRot, new Vector2(6.5f, 4.2f), 0.032f, 6188, 0.16f);

            // =========================================================================
            // 3. 上层南侧：4跨差异化崩塌无重叠哥特尖拱残破回廊 + 18.2m残破方钟楼 + 坍塌断柱与盘根
            // =========================================================================
            var southCloisterAndTower = CreateChildGroup(root, "上层南侧_四山花哥特尖拱回廊与18米残损方钟楼");
            CreateRuinedGothicCloisterArcade(southCloisterAndTower, "南侧四跨差异化残破无重叠哥特尖拱回廊");
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", southCloisterAndTower, new Vector3(-41.97f, 0.45f, -9.52f), Quaternion.Euler(6f, 0f, 0f), Vector3.one * 0.46f, 0.0f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", southCloisterAndTower, new Vector3(-35.42f, 0.48f, -9.52f), Quaternion.Euler(8f, 12f, -8f), Vector3.one * 0.48f, 0.0f, false);
            // 第3跨（X=-32.15）山花崩落处的坠地残石与断柱段（避开中央石道行进区）
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", southCloisterAndTower, new Vector3(-32.25f, 0.02f, -8.85f), Quaternion.Euler(0f, -35f, 0f), Vector3.one * 0.86f, 0.05f);
            CreateCarvedStoneColumnSegment(southCloisterAndTower, "南回廊第3跨崩落石构件", "CloisterFallenSeg", new Vector3(-33.45f, 0.25f, -8.95f), Quaternion.Euler(87f, 24f, 0f), shaftLength: 2.05f, shaftRadius: 0.24f, hasBaseAndCapital: false);

            CreateTwinButtressGothicBellTower(
                southCloisterAndTower,
                "区域B1南侧18米双扶壁无顶残损哥特钟楼",
                new Vector3(-18.7f, 0.0f, -7.4f),
                Quaternion.identity,
                widthX: 6.8f,
                depthZ: 6.6f,
                plinthHeight: 6.8f,
                maxTowerHeight: 18.2f);

            // =========================================================================
            // 4. 下层区域A2（Y=-2.40m）：东西对称北向南直跑石阶与双枯树 + 严格3座独立尖拱门框 + 方柱础 + 靠墙歪碑 + 骷髅冷白遗魂 + 三级嶙峋雕刻南崖与西南尖岩岬！
            // =========================================================================
            var areaA2 = CreateChildGroup(root, "下层区域A2_南缘浅水三尖拱悬崖台地与双直跑石阶");

            // 西石台矮墙衔接段与东西双石阶口对称苍劲无叶枯树（避开左右雕凿石阶侧护边，零穿模！）
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", areaA2, new Vector3(-56.45f, 0.45f, -5.85f), Vector3.forward, new Vector3(0.95f, 1.05f, 0.95f), 0.16f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", areaA2, new Vector3(-56.25f, -2.38f, -17.05f), Quaternion.Euler(0f, 38f, -7f), Vector3.one * 1.02f, 0.36f, false, "下层西石阶口苍劲枯树");
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", areaA2, new Vector3(-8.45f, -2.38f, -16.95f), Quaternion.Euler(0f, -42f, 6f), Vector3.one * 0.98f, 0.36f, false, "下层东石阶口苍劲枯树");

            CreateOrganicShallowWaterSheet(areaA2, "区域A2下沉悬崖盆地主镜面浅水池", "AreaA2_MainBasinPool", new Vector3(-32.4f, 0f, -19.8f), Quaternion.identity, new Vector2(40.5f, 13.8f), -2.374f, 6201, 0.22f);

            // 严格仅设3座独立风化哥特尖拱门框（彻底移除贴靠挡土墙的第4座拱门，且避开(-32.5,-18.5)巡检采样点正上方净空！）
            (Vector3 pos, float yaw, float h)[] threeArches =
            {
                (new Vector3(-41.8f, -2.40f, -17.6f),  6f, 5.75f),
                (new Vector3(-32.5f, -2.40f, -15.6f),  0f, 6.10f),
                (new Vector3(-23.2f, -2.40f, -17.6f), -6f, 5.70f)
            };
            for (int a = 0; a < threeArches.Length; a++)
            {
                var ba = threeArches[a];
                CreateRuinedFreestandingGothicArch(areaA2, $"下层浅水台地独立哥特尖拱_{a + 1}", $"BasinArch_{a}", ba.pos, Quaternion.Euler(0f, ba.yaw, 0f), ba.h, ruinVariant: a);
            }

            // 台地前侧两座雕花方形石柱础（1:1对应视角1/2/3/4三尖拱前方的两座方石座！）
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", areaA2, new Vector3(-37.2f, -2.40f, -20.8f), Quaternion.Euler(0f, 8f, 0f), 1.95f, 1.18f, 0.06f, true, "下层台地西侧雕花方柱础");
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", areaA2, new Vector3(-27.8f, -2.40f, -20.8f), Quaternion.Euler(0f, -8f, 0f), 1.95f, 1.18f, 0.06f, true, "下层台地东侧雕花方柱础");

            // 沿2.4m连续挡土墙脚排布歪斜风化古墓碑
            float[] wallGraveXs = { -46.8f, -44.2f, -38.5f, -35.8f, -28.8f, -26.2f, -19.2f, -16.8f };
            string[] wallGraves = { GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab", GE + "SM_Grave_02a.prefab", GE + "SM_Grave_01a.prefab" };
            for (int g = 0; g < wallGraveXs.Length; g++)
            {
                PlaceAlignedPrefab(wallGraves[g % wallGraves.Length], areaA2, new Vector3(wallGraveXs[g], -2.40f, -12.15f - (g % 2) * 0.28f), Quaternion.Euler((g % 2 == 0 ? 5f : -4f), (g * 23f) % 24f - 12f, (g % 3 - 1) * 6f), Vector3.one * 0.98f, 0.06f);
            }

            // 将下层区域A2全部浅水台地废墟构件的墙根返潮起算高度对齐至-2.40m水面高程，呈现真实水线返潮黑苔！
            ApplyElevationWeatheringToHierarchy(areaA2.gameObject, "BasinNeg24", -2.40f);

            // 西南侧高耸刀削嶙峋尖岩岬（X=-58..-63, Z=-20..-26，对应四视角概念图左下角尖耸黑岩岬！）
            (string path, Vector3 pos, float yaw, Vector3 sc)[] swSpurSpecs =
            {
                (DFE + "Nature/SM_cliff_03.prefab", new Vector3(-58.8f, -4.8f, -22.2f),  25f, new Vector3(0.55f, 0.78f, 0.58f)),
                (DFE + "Nature/SM_cliff_01.prefab", new Vector3(-61.5f, -3.5f, -24.5f), 115f, new Vector3(0.52f, 0.85f, 0.54f)),
                (DFE + "Modular Pieces/SM_rock_02.prefab", new Vector3(-56.6f, -2.5f, -21.8f), -35f, new Vector3(0.95f, 1.18f, 0.92f))
            };
            for (int sp = 0; sp < swSpurSpecs.Length; sp++)
            {
                var s = swSpurSpecs[sp];
                GameObject spur = PlaceAlignedPrefab(s.path, areaA2, s.pos, Quaternion.Euler(0f, s.yaw, (sp % 2 == 0 ? -6f : 6f)), s.sc, 0.0f, true, $"崖唇嵌合岩_A2西南嶙峋尖岩岬_{sp + 1}");
                if (spur != null)
                {
                    foreach (MeshRenderer mr in spur.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldRimRockMat;
                    }
                }
            }

            // 南侧高空雕刻断崖：在区域A2（X>=-57.2）彻底移除发白带绿苔斑的圆包石头prefab_Big_rock，将冷炭灰SM_cliff扶壁严密退收至双层悬挑裂石板正下方承托（零外鼓白石台！）
            var craggyCliffRim = CreateChildGroup(areaA2, "区域A2与西石台三级嶙峋三维雕刻断崖边缘");
            Material darkBrinkSlateMat = GetOrCreateAbyssBrinkDarkSlateMaterial();
            string[] sculptedButtresses =
            {
                DFE + "Nature/SM_cliff_02.prefab",
                DFE + "Nature/SM_cliff_03.prefab",
                DFE + "Nature/SM_cliff_01.prefab",
                DFE + "Nature/SM_cliff_02.prefab"
            };

            const int rimCount = 24;
            for (int r = 0; r < rimCount; r++)
            {
                float rx = Mathf.Lerp(-68.5f, -9.6f, r / (float)(rimCount - 1));
                float rz = EvaluateCentralSouthBrinkZ(rx);
                float rzNext = EvaluateCentralSouthBrinkZ(rx + 1.5f);
                Vector3 rimTang = new Vector3(1.5f, 0f, rzNext - rz).normalized;
                Vector3 rimOut = new Vector3(rimTang.z, 0f, -rimTang.x).normalized;

                bool inA2Basin = (rx >= -57.2f);
                float a2T = Smoothstep(-58.2f, -54.2f, rx) * Smoothstep(-6.2f, -9.2f, rx);
                float rimTopY = Mathf.Lerp(0.82f, -2.40f, a2T);
                Material useRimMat = inA2Basin ? darkBrinkSlateMat : coldRimRockMat;

                // 仅在西石台遗魂岬角（X<-57.2）保留棱角SM_cliff冠石；区域A2边缘完全由上方的双层悬挑裂石大板定义轮廓！
                if (!inA2Basin)
                {
                    Quaternion crownRot = Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler((r % 2 == 0 ? 4f : -5f), (r % 3 - 1) * 16f, (r % 2 == 0 ? -3f : 4f));
                    GameObject crownRock = PlaceAlignedPrefab(DFE + "Nature/SM_cliff_03.prefab", craggyCliffRim, new Vector3(rx, rimTopY - 2.2f, rz - 0.45f), crownRot, new Vector3(0.82f, 0.78f, 0.85f), 0.0f, true, $"崖唇嵌合岩_西岬冠部裂石_{r + 1}");
                    if (crownRock != null)
                    {
                        foreach (MeshRenderer mr in crownRock.GetComponentsInChildren<MeshRenderer>(true)) mr.sharedMaterial = coldRimRockMat;
                        if (TryComputeMeshWorldBounds(crownRock, out Bounds cb))
                        {
                            float crownTop = rimTopY - 0.04f - (r % 3) * 0.08f;
                            crownRock.transform.position += new Vector3(0f, crownTop - cb.max.y, 0f);
                        }
                    }
                }

                Quaternion buttressRot = Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler(0f, (r % 4) * 90f + (r % 2 == 0 ? 9f : -12f), 0f);
                Vector3 bScale = inA2Basin ? new Vector3(0.88f, 1.18f, 0.84f) : new Vector3(1.06f, 1.15f, 1.12f);
                float initZ = inA2Basin ? (rz + 1.25f) : (rz - 1.85f - (r % 2) * 0.45f);
                GameObject mainButtress = PlaceAlignedPrefab(sculptedButtresses[r % sculptedButtresses.Length], craggyCliffRim, new Vector3(rx, rimTopY - 5.5f, initZ), buttressRot, bScale, 0.0f, true, $"崖唇嵌合岩_A2主雕刻扶壁_{r + 1}");
                if (mainButtress != null)
                {
                    foreach (MeshRenderer mr in mainButtress.GetComponentsInChildren<MeshRenderer>(true)) mr.sharedMaterial = useRimMat;
                    if (TryComputeMeshWorldBounds(mainButtress, out Bounds tb))
                    {
                        float desiredTop = inA2Basin ? (rimTopY - 0.48f - (r % 3) * 0.22f) : (rimTopY - 0.65f - (r % 3) * 0.55f);
                        mainButtress.transform.position += new Vector3(0f, desiredTop - tb.max.y, 0f);
                    }
                    // 在区域A2严格限制上部6米岩面恰好承托在双层悬挑裂石板内侧（rz+0.02m，退后于外探0.45~0.62m的石板唇口，同时100%遮蔽内部山核）！
                    if (inA2Basin && TryComputeUpperBandDirectionalMax(mainButtress, Vector3.back, rimTopY - 6.2f, rimTopY + 0.5f, out float curSouthMaxProj, out _, out _))
                    {
                        float allowSouthProj = -(rz + 0.02f);
                        if (curSouthMaxProj > allowSouthProj)
                        {
                            mainButtress.transform.position -= Vector3.back * (curSouthMaxProj - allowSouthProj);
                        }
                    }
                }
            }

            // 1) 沿西石台遗魂岬角与区域A2南缘叠筑三层深渊高模雕刻山壁直贯Y=-66m（在区域A2紧贴悬挑板底brinkZ+0.12m并换用冷炭灰无顶苔材质！）
            var deepSouthAbyssBrink = new Vector3[24];
            for (int ds = 0; ds < deepSouthAbyssBrink.Length; ds++)
            {
                float sx = Mathf.Lerp(-74.8f, -8.2f, ds / (float)(deepSouthAbyssBrink.Length - 1));
                bool inA2 = (sx >= -57.2f);
                float sz = EvaluateCentralSouthBrinkZ(sx) + (inA2 ? 0.12f : -0.28f);
                float a2Mask = Smoothstep(-58.2f, -54.2f, sx) * Smoothstep(-6.2f, -9.2f, sx);
                float topRimY = Mathf.Lerp(0.65f, -2.54f, a2Mask);
                deepSouthAbyssBrink[ds] = new Vector3(sx, topRimY, sz);
            }
            GameObject southDeepAbyssObj = BuildSculptedAbyssDropCliffRim(
                craggyCliffRim,
                "CoA_Cliff_CentralValleySouthDeepAbyss",
                deepSouthAbyssBrink,
                Vector3.back,
                stepMeters: 2.55f,
                topClearanceBelowBrink: 0.24f,
                dropDepth: 68.0f,
                seed: 9249);
            if (southDeepAbyssObj != null)
            {
                foreach (MeshRenderer mr in southDeepAbyssObj.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.bounds.center.x >= -57.5f)
                    {
                        mr.sharedMaterial = darkBrinkSlateMat;
                    }
                }
            }

            // 东南至西南全线山脊深渊现由水密闭合实心块状层理山体CoA_Cliff_UnifiedSouthwestAndGolemMassif完整构成，取消旧分段SouthwestRidgeDeepAbyss避免侧壁重叠！

            // 南崖正中央残砖护栏豁口处的倚坐骷髅与冷白遗魂光团（1:1对应四视角概念图！）
            PlaceAlignedPrefab(DFE + "Props/SM_skeleton_sitting.prefab", areaA2, new Vector3(-32.5f, -2.38f, -25.4f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.18f, 0.02f, false, "区域A2悬崖边凭吊遗骸");
            SpawnScenePickup(areaA2, "区域A2下沉浅水台地南崖拾取点_楔形石", new Vector3(-32.0f, -1.85f, -25.0f), "Assets/Data/Inventory/UpgradeStone_Test.asset", 2, "coa_area_a2_south_basin_soul_01", new Color(0.92f, 0.97f, 1.0f));

            // 5. 窄山口前三岔口地标方柱与矮石护墙（保持S形山道与窄峡谷双入口100%畅通！）
            var junction = CreateChildGroup(root, "窄山口前右拐石像深谷三岔口");
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", junction, new Vector3(6.8f, 0.0f, -3.85f), Quaternion.identity, 4.45f, 0.98f, 0.08f, true, "三岔口哥特矩形方石柱");
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", junction, new Vector3(15.6f, 0.0f, -3.85f), Vector3.right, new Vector3(0.95f, 0.96f, 0.95f), 0.18f);
        }
    }
}
