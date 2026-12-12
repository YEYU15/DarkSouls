using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 承载《灰烬墓地》山巅双层祭祀台圆广场、石像双圈湿裂石板战斗场地与C形贴山悬崖路三处1:1高细节组装逻辑的分部类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        // =========================================================================
        // 一、山巅圆广场与双层折角石棺祭祀高台（1:1 对齐精修版 B1 概念图）
        // =========================================================================

        /// <summary>
        /// 构建山巅圆广场精修版B1专用的“双材质实心盲壁三尖拱哥特雕花祭坛壁”网格：
        /// 子网格0为后退0.38米的深冷灰错缝条石实心盲壁（彻底消除镂空细铁丝感），子网格1为浅冷灰多层尖拱石券、子尖券直棂、四叶玫瑰圆花窗、陡峭哥特山花、内侧双尖塔扶壁柱、外侧双平顶残冠扶壁柱及嵌入马蹄形岩壁的阶梯残翼墙。
        /// </summary>
        private static GameObject CreateTripleTraceryGothicAltarScreen(
            Transform parent,
            string objName,
            Vector3 baseCenterWorld,
            Quaternion faceFrontRot)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitB1_TripleTraceryScreen";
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
            var trisNiche = new List<int>();
            var trisCarved = new List<int>();

            void CarvedBox(float x, float y, float z, float sx, float sy, float sz)
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisCarved, new Vector3(x, y, z), Quaternion.identity, new Vector3(sx, sy, sz), 0.30f);
            }

            void NicheBox(float x, float y, float z, float sx, float sy, float sz)
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisNiche, new Vector3(x, y, z), Quaternion.identity, new Vector3(sx, sy, sz), 0.34f);
            }

            // 生成单跨带深灰条石实心盲壁、多层尖拱线脚、哥特分券直棂与四叶圆花窗的祭坛龛湾
            void BuildSolidBackedGothicBay(float cx, float clearW, float springH, float archRise, float wallTopH, int subLancets, bool withSteepGable)
            {
                float hw = clearW * 0.5f;
                const float wallThick = 0.88f;

                Vector2 EvalPointedArch(float u, float radAdd, float riseAdd)
                {
                    float au = Mathf.Abs(u);
                    float maxP = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                    float p = Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (au + 0.25f) * (au + 0.25f)));
                    float ny = Mathf.Clamp01(p / maxP);
                    return new Vector2(cx + u * (hw + radAdd), springH + (archRise + riseAdd) * ny);
                }

                // 1. 拱洞内部仅浅退0.18m的错缝风化冷灰条石盲墙与竖向浅浮雕盲窗肋（Submesh 0，1:1对齐原概念图灰石盲窗质感，彻底根除纯黑深洞感！）
                int bRows = Mathf.RoundToInt((springH + archRise + 0.2f) / 0.34f);
                for (int r = 0; r < bRows; r++)
                {
                    float ry = 0.45f + (r + 0.5f) * 0.34f;
                    float spanHalfW = hw + 0.14f;
                    if (ry > springH)
                    {
                        float ny = Mathf.Clamp01((ry - springH) / (archRise + 0.15f));
                        spanHalfW = (hw + 0.12f) * Mathf.Max(0.14f, 1f - ny * ny * 0.86f);
                    }
                    int cols = Mathf.Max(1, Mathf.RoundToInt((spanHalfW * 2f) / 0.64f));
                    for (int c = 0; c < cols; c++)
                    {
                        float bx0 = Mathf.Lerp(-spanHalfW, spanHalfW, c / (float)cols) + 0.008f;
                        float bx1 = Mathf.Lerp(-spanHalfW, spanHalfW, (c + 1) / (float)cols) - 0.008f;
                        float zJit = (StrataHash01(r * 29 + c * 13 + Mathf.RoundToInt(cx * 10f)) - 0.5f) * 0.024f;
                        NicheBox(cx + (bx0 + bx1) * 0.5f, ry, -0.18f + zJit, bx1 - bx0, 0.325f, 0.52f);
                    }
                }
                // 盲窗内壁浅浮雕细竖肋，增强灰石盲龛受光纹理层次
                for (int sl = 0; sl < subLancets; sl++)
                {
                    float rx = cx - hw + (sl + 0.5f) * (clearW / subLancets);
                    CarvedBox(rx, (0.68f + springH * 0.86f) * 0.5f, -0.05f, 0.11f, springH * 0.86f - 0.68f, 0.18f);
                }

                // 2. 下部厚重雕花基座胸墙与压顶台口石（高0.68m）
                CarvedBox(cx, 0.31f, -0.02f, clearW + 0.44f, 0.62f, wallThick + 0.16f);
                CarvedBox(cx, 0.66f, 0.06f, clearW + 0.52f, 0.12f, wallThick + 0.26f);

                // 3. 两侧多层退阶哥特门框束柱
                for (int side = -1; side <= 1; side += 2)
                {
                    CarvedBox(cx + side * (hw + 0.16f), (springH + 0.62f) * 0.5f, 0.02f, 0.34f, springH + 0.62f, wallThick + 0.12f);
                    CarvedBox(cx + side * (hw + 0.34f), (springH + 0.62f) * 0.5f, 0.10f, 0.28f, springH + 0.62f, wallThick + 0.22f);
                    CarvedBox(cx + side * (hw + 0.25f), springH + 0.08f, 0.14f, 0.62f, 0.18f, wallThick + 0.30f);
                }

                // 4. 三层凸出尖拱石券环 + 拱肩实心砌体填墙
                const int archSegs = 18;
                for (int i = 0; i < archSegs; i++)
                {
                    float u0 = Mathf.Lerp(-1f, 1f, i / (float)archSegs);
                    float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)archSegs);
                    float uMid = (u0 + u1) * 0.5f;

                    Vector2 inA = EvalPointedArch(u0, 0f, 0f);
                    Vector2 inB = EvalPointedArch(u1, 0f, 0f);
                    Vector2 midM = (inA + inB) * 0.5f;
                    Vector2 tang = (inB - inA).normalized;
                    float segLen = Vector2.Distance(inA, inB) + 0.04f;
                    float rollDeg = Mathf.Atan2(tang.y, tang.x) * Mathf.Rad2Deg;

                    AppendOrientedStoneBox(verts, norms, uvs, trisCarved,
                        new Vector3(midM.x, midM.y + 0.12f, 0.02f),
                        Quaternion.Euler(0f, 0f, rollDeg),
                        new Vector3(segLen, 0.26f, wallThick + 0.16f), 0.32f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisCarved,
                        new Vector3(midM.x, midM.y + 0.34f, 0.10f),
                        Quaternion.Euler(0f, 0f, rollDeg),
                        new Vector3(segLen + 0.05f, 0.22f, wallThick + 0.28f), 0.32f);

                    float spandrelBot = Mathf.Max(inA.y, inB.y) + 0.36f;
                    float targetTop = withSteepGable
                        ? (wallTopH + (1f - Mathf.Abs(uMid)) * 1.92f)
                        : (wallTopH - (i % 4 == 0 ? 0.14f : 0f));
                    if (targetTop > spandrelBot + 0.06f)
                    {
                        float colW = (clearW / archSegs) + 0.05f;
                        CarvedBox(cx + uMid * hw, (spandrelBot + targetTop) * 0.5f, -0.04f, colW, targetTop - spandrelBot, wallThick);
                    }
                }

                // 5. 侧翼水平雕花檐口或中央陡峭哥特山花斜脊与顶端十字尖花饰
                if (withSteepGable)
                {
                    float peakY = wallTopH + 2.02f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 sA = new Vector2(cx, peakY);
                        Vector2 sB = new Vector2(cx + side * (hw + 0.46f), wallTopH - 0.04f);
                        Vector2 mid = (sA + sB) * 0.5f;
                        float len = Vector2.Distance(sA, sB) + 0.14f;
                        float ang = Mathf.Atan2(sB.y - sA.y, sB.x - sA.x) * Mathf.Rad2Deg;
                        AppendOrientedStoneBox(verts, norms, uvs, trisCarved, new Vector3(mid.x, mid.y + 0.14f, 0.10f), Quaternion.Euler(0f, 0f, ang), new Vector3(len, 0.28f, wallThick + 0.32f), 0.32f);
                    }
                    CarvedBox(cx, peakY + 0.38f, 0.10f, 0.36f, 0.58f, 0.36f);
                    CarvedBox(cx, peakY + 0.72f, 0.10f, 0.56f, 0.16f, 0.28f);
                }
                else
                {
                    CarvedBox(cx, wallTopH + 0.08f, 0.08f, clearW + 0.55f, 0.22f, wallThick + 0.24f);
                }

                // 6. 盲龛正前方高浮雕哥特直棂柱（Mullions）与顶部尖分小拱券（Sub-Lancet Archlets，前凸至z=+0.05m呈现深邃明暗立体感！）
                float subSpringY = springH * 0.90f;
                float subSpanW = clearW / subLancets;
                for (int m = 1; m < subLancets; m++)
                {
                    float mx = cx - hw + m * subSpanW;
                    CarvedBox(mx, (0.68f + subSpringY + 0.25f) * 0.5f, 0.04f, 0.25f, subSpringY + 0.25f - 0.68f, 0.42f);
                }
                for (int sl = 0; sl < subLancets; sl++)
                {
                    float scx = cx - hw + (sl + 0.5f) * subSpanW;
                    float shw = subSpanW * 0.46f;
                    for (int k = 0; k < 8; k++)
                    {
                        float su0 = Mathf.Lerp(-1f, 1f, k / 8f);
                        float su1 = Mathf.Lerp(-1f, 1f, (k + 1) / 8f);
                        Vector2 p0 = new Vector2(scx + su0 * shw, subSpringY + 0.58f * (1f - su0 * su0 * 0.85f));
                        Vector2 p1 = new Vector2(scx + su1 * shw, subSpringY + 0.58f * (1f - su1 * su1 * 0.85f));
                        Vector2 pm = (p0 + p1) * 0.5f;
                        float plen = Vector2.Distance(p0, p1) + 0.04f;
                        float pang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                        AppendOrientedStoneBox(verts, norms, uvs, trisCarved, new Vector3(pm.x, pm.y, 0.06f), Quaternion.Euler(0f, 0f, pang), new Vector3(plen, 0.19f, 0.40f), 0.35f);
                    }
                }

                // 7. 尖拱额墙中央精致内敛哥特尖叶圆花窗（缩小外径避免粗笨车轮感，1:1还原原概念图修长尖拱比例）
                float ringRad = clearW * (withSteepGable ? 0.165f : 0.145f);
                float ringCy = springH + archRise * 0.48f;
                const int rSegs = 16;
                for (int r = 0; r < rSegs; r++)
                {
                    float a0 = (r / (float)rSegs) * Mathf.PI * 2f;
                    float a1 = ((r + 1) / (float)rSegs) * Mathf.PI * 2f;
                    Vector2 pA = new Vector2(cx + Mathf.Cos(a0) * ringRad, ringCy + Mathf.Sin(a0) * ringRad);
                    Vector2 pB = new Vector2(cx + Mathf.Cos(a1) * ringRad, ringCy + Mathf.Sin(a1) * ringRad);
                    Vector2 pM = (pA + pB) * 0.5f;
                    float rLen = Vector2.Distance(pA, pB) + 0.03f;
                    float rAng = Mathf.Atan2(pB.y - pA.y, pB.x - pA.x) * Mathf.Rad2Deg;
                    AppendOrientedStoneBox(verts, norms, uvs, trisCarved, new Vector3(pM.x, pM.y, 0.05f), Quaternion.Euler(0f, 0f, rAng), new Vector3(rLen, 0.16f, 0.34f), 0.35f);
                }
                for (int sp = 0; sp < 3; sp++)
                {
                    float ang = sp * 60f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisCarved, new Vector3(cx, ringCy, 0.03f), Quaternion.Euler(0f, 0f, ang), new Vector3(ringRad * 1.82f, 0.11f, 0.26f), 0.35f);
                }
            }

            // 按原概念图B1修长紧凑比例：中央高耸陡山花主尖拱（宽3.92m，总高10.15m）+ 左右紧凑双分券侧尖拱（宽2.18m，檐高6.95m）
            BuildSolidBackedGothicBay(0f, 3.92f, 5.05f, 3.15f, 8.15f, subLancets: 3, withSteepGable: true);
            BuildSolidBackedGothicBay(-3.82f, 2.18f, 4.25f, 2.10f, 6.95f, subLancets: 2, withSteepGable: false);
            BuildSolidBackedGothicBay(+3.82f, 2.18f, 4.25f, 2.10f, 6.95f, subLancets: 2, withSteepGable: false);

            // 4座紧凑修长哥特扶壁柱收口（彻底移除原6级宽大阶梯翼墙，仅在外侧扶壁柱脚保留两块小型风化残石自然嵌入深炭灰层状板岩壁！）
            (float px, float ph, float pw, bool spireCap)[] piers =
            {
                (-5.32f, 7.25f, 1.08f, false),
                (-2.32f, 8.95f, 0.88f, true),
                (+2.32f, 8.95f, 0.88f, true),
                (+5.32f, 7.25f, 1.08f, false)
            };
            foreach (var pr in piers)
            {
                CarvedBox(pr.px, pr.ph * 0.22f, 0.18f, pr.pw, pr.ph * 0.44f, 1.44f);
                CarvedBox(pr.px, pr.ph * 0.60f, 0.10f, pr.pw * 0.88f, pr.ph * 0.36f, 1.22f);
                CarvedBox(pr.px, pr.ph * 0.88f, 0.04f, pr.pw * 0.78f, pr.ph * 0.24f, 1.04f);
                if (pr.spireCap)
                {
                    for (int t = 0; t < 6; t++)
                    {
                        float s = Mathf.Lerp(0.62f, 0.12f, t / 5f);
                        CarvedBox(pr.px, pr.ph + 0.15f + t * 0.25f, 0.04f, s, 0.27f, s);
                    }
                }
                else
                {
                    CarvedBox(pr.px, pr.ph + 0.15f, 0.05f, pr.pw * 0.96f, 0.28f, 1.16f);
                    CarvedBox(pr.px, pr.ph + 0.42f, 0.05f, pr.pw * 0.78f, 0.28f, 0.96f);
                }
            }

            // 外侧扶壁柱脚仅保留两块低矮风化残断基石（替代原先突兀的6级宽阶梯翼墙）
            CarvedBox(-6.12f, 0.72f, 0.12f, 0.78f, 1.44f, 0.92f);
            CarvedBox(-6.75f, 0.36f, 0.24f, 0.66f, 0.72f, 0.82f);
            CarvedBox(+6.12f, 0.68f, 0.12f, 0.78f, 1.36f, 0.92f);
            CarvedBox(+6.75f, 0.34f, 0.24f, 0.66f, 0.68f, 0.82f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisNiche, 0);
            mesh.SetTriangles(trisCarved, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = baseCenterWorld;
            go.transform.rotation = faceFrontRot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { GetOrCreateRecessedDarkStoneNicheMaterial(), GetOrCreateWeatheredPaleGothicStoneMaterial() };
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建精修版B1概念图第二层圣坛正中央的1:1大尺度横向哥特雕花领主巨石棺与水平斜滑14度半启厚重浮雕石棺盖（宽3.92米×深1.84米×高1.26米，露深暗石棺内腔，彻底替代过小发黄的预制体小棺！）。
        /// </summary>
        private static GameObject CreateMonumentalGothicSarcophagus(
            Transform parent,
            string objName,
            Vector3 bottomCenterWorld,
            Quaternion faceFrontRot)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitB1_MonumentalGothicSarcophagus";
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
            var trisDark = new List<int>();
            var trisPale = new List<int>();

            void PaleBox(Vector3 c, Quaternion r, Vector3 sz) => AppendOrientedStoneBox(verts, norms, uvs, trisPale, c, r, sz, 0.36f);
            void DarkBox(Vector3 c, Quaternion r, Vector3 sz) => AppendOrientedStoneBox(verts, norms, uvs, trisDark, c, r, sz, 0.36f);

            const float w = 3.92f;
            const float d = 1.84f;
            const float chestH = 1.06f;
            const float wallT = 0.24f;

            // 1. 多层线脚厚重石棺底座与四壁箱体（中空露深暗石棺内壁！）
            PaleBox(new Vector3(0f, 0.11f, 0f), Quaternion.identity, new Vector3(w + 0.34f, 0.22f, d + 0.32f));
            PaleBox(new Vector3(0f, 0.26f, 0f), Quaternion.identity, new Vector3(w + 0.16f, 0.12f, d + 0.16f));
            DarkBox(new Vector3(0f, 0.56f, 0f), Quaternion.identity, new Vector3(w - wallT * 1.4f, 0.52f, d - wallT * 1.4f));

            // 前后长壁与左右端壁（顶口高chestH=1.06m）
            PaleBox(new Vector3(0f, 0.66f, +(d * 0.5f - wallT * 0.5f)), Quaternion.identity, new Vector3(w, chestH - 0.26f, wallT));
            PaleBox(new Vector3(0f, 0.66f, -(d * 0.5f - wallT * 0.5f)), Quaternion.identity, new Vector3(w, chestH - 0.26f, wallT));
            PaleBox(new Vector3(-(w * 0.5f - wallT * 0.5f), 0.66f, 0f), Quaternion.identity, new Vector3(wallT, chestH - 0.26f, d - wallT * 1.8f));
            PaleBox(new Vector3(+(w * 0.5f - wallT * 0.5f), 0.66f, 0f), Quaternion.identity, new Vector3(wallT, chestH - 0.26f, d - wallT * 1.8f));

            // 上口外挑台口石檐圈（留出中央3.36m×1.28m深黑内腔开口！）
            PaleBox(new Vector3(0f, chestH + 0.05f, +(d * 0.5f - 0.11f)), Quaternion.identity, new Vector3(w + 0.18f, 0.12f, 0.30f));
            PaleBox(new Vector3(0f, chestH + 0.05f, -(d * 0.5f - 0.11f)), Quaternion.identity, new Vector3(w + 0.18f, 0.12f, 0.30f));
            PaleBox(new Vector3(-(w * 0.5f - 0.11f), chestH + 0.05f, 0f), Quaternion.identity, new Vector3(0.30f, 0.12f, d + 0.18f));
            PaleBox(new Vector3(+(w * 0.5f - 0.11f), chestH + 0.05f, 0f), Quaternion.identity, new Vector3(0.30f, 0.12f, d + 0.18f));

            // 前后长立面5跨内凹深灰哥特盲龛与6根雕花壁柱（赋予正立面精致哥特石雕层次！）
            for (int p = 0; p < 5; p++)
            {
                float px = Mathf.Lerp(-1.44f, 1.44f, p / 4f);
                DarkBox(new Vector3(px, 0.68f, +(d * 0.5f + 0.01f)), Quaternion.identity, new Vector3(0.50f, 0.56f, 0.06f));
                DarkBox(new Vector3(px, 0.68f, -(d * 0.5f + 0.01f)), Quaternion.identity, new Vector3(0.50f, 0.56f, 0.06f));
            }
            for (int col = 0; col < 6; col++)
            {
                float cx = Mathf.Lerp(-1.82f, 1.82f, col / 5f);
                PaleBox(new Vector3(cx, 0.68f, +(d * 0.5f + 0.04f)), Quaternion.identity, new Vector3(0.18f, 0.68f, 0.12f));
                PaleBox(new Vector3(cx, 0.68f, -(d * 0.5f + 0.04f)), Quaternion.identity, new Vector3(0.18f, 0.68f, 0.12f));
            }

            // 2. 水平平放并斜推14度半启的厚重浮雕石棺大盖（露出左后方深黑墓穴内腔缝隙，1:1对齐概念图B1！）
            Quaternion lidRot = Quaternion.Euler(0f, 14.5f, 0f);
            Vector3 lidCenter = new Vector3(0.42f, chestH + 0.19f, 0.24f);
            PaleBox(lidCenter, lidRot, new Vector3(w + 0.14f, 0.16f, d + 0.12f));
            PaleBox(lidCenter + new Vector3(0f, 0.11f, 0f), lidRot, new Vector3(w - 0.24f, 0.10f, d - 0.24f));
            PaleBox(lidCenter + new Vector3(0f, 0.18f, 0f), lidRot, new Vector3(w - 0.95f, 0.07f, 0.24f));
            PaleBox(lidCenter + lidRot * new Vector3(-0.55f, 0.18f, 0f), lidRot, new Vector3(0.24f, 0.07f, d - 0.62f));

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisDark, 0);
            mesh.SetTriangles(trisPale, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenterWorld;
            go.transform.rotation = faceFrontRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateRecessedDarkStoneNicheMaterial(), GetOrCreateWeatheredPaleGothicStoneMaterial() };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建环绕山巅24米同心圆广场前庭与四角墓碑洼地的不规则深暗湿板岩古石铺装底坪（彻底覆盖原始Terrain高对比白噪点贴图，使圆广场与四周墓地石板浑然一体！）。
        /// </summary>
        private static GameObject CreateSummitForecourtWeatheredSlateApron(
            Transform parent,
            string objName,
            Vector3 promOrig,
            Vector3 uAx,
            Vector3 vAx,
            Vector3 plazaCenter)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitForecourtSlateApron";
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
            var trisMud = new List<int>();
            var trisSlab = new List<int>();

            const int nu = 78;
            const int nv = 44;
            var grid = new Vector2[nu + 1, nv + 1];
            for (int iu = 0; iu <= nu; iu++)
            {
                for (int iv = 0; iv <= nv; iv++)
                {
                    float u = Mathf.Lerp(1.6f, 75.4f, iu / (float)nu);
                    float v = Mathf.Lerp(-20.8f, 18.6f, iv / (float)nv);
                    int hs = 29100 + iu * 41 + iv * 73;
                    float ju = (iu == 0 || iu == nu) ? 0f : ((StrataHash01(hs) - 0.5f) * 0.40f + (iv % 2) * 0.24f);
                    float jv = (iv == 0 || iv == nv) ? 0f : ((StrataHash01(hs + 5) - 0.5f) * 0.34f);
                    grid[iu, iv] = new Vector2(u + ju, v + jv);
                }
            }

            Vector3 ToWorld(Vector2 uv, float y) => promOrig + uv.x * uAx + uv.y * vAx + new Vector3(0f, y - SummitPlateauY, 0f);

            for (int iu = 0; iu < nu; iu++)
            {
                for (int iv = 0; iv < nv; iv++)
                {
                    Vector2 p00 = grid[iu, iv];
                    Vector2 p01 = grid[iu, iv + 1];
                    Vector2 p11 = grid[iu + 1, iv + 1];
                    Vector2 p10 = grid[iu + 1, iv];
                    Vector2 mid = (p00 + p01 + p11 + p10) * 0.25f;

                    EvaluateSummitPromontoryHalfWidths(mid.x, out float lBrink, out float rBrink);
                    float hsV = EvaluateSummitHorseshoeCliffV(mid.x);
                    float minV = (mid.x >= 52.0f) ? (Mathf.Min(lBrink + 0.12f, hsV - 0.95f)) : Mathf.Max(lBrink + 0.25f, hsV - 0.55f);
                    float maxV = rBrink - 0.45f;
                    if (mid.y < minV || mid.y > maxV)
                    {
                        continue;
                    }

                    // 避让半圆下沉观景台（u=48.5, v=14.6, R=7.25）
                    if (Vector2.Distance(mid, new Vector2(48.5f, 14.6f)) < 7.25f)
                    {
                        continue;
                    }
                    // 避让B1祭祀高台实心区（向内微探0.45m潜入B1实心石基下方，零交界白缝！）
                    if (mid.x > 14.6f && mid.x < 53.65f && mid.y < -13.95f)
                    {
                        continue;
                    }
                    // 避让北教堂正门11级全宽石阶腹地（u∈[65.5, 72.9], |v|<7.95），石阶两侧与双钟塔前地面全数密铺雕凿古石板！
                    if (mid.x > 65.5f && mid.x < 72.9f && Mathf.Abs(mid.y) < 7.95f)
                    {
                        continue;
                    }

                    Vector3 w00 = ToWorld(p00, SummitPlateauY - 0.012f);
                    Vector3 w01 = ToWorld(p01, SummitPlateauY - 0.012f);
                    Vector3 w11 = ToWorld(p11, SummitPlateauY - 0.012f);
                    Vector3 w10 = ToWorld(p10, SummitPlateauY - 0.012f);
                    AppendQuadOutward(verts, norms, uvs, trisMud, w00, w01, w11, w10, Vector2.zero, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), Vector3.up);

                    // 避让24m圆广场本体内部，仅铺装外围墓碑、水洼前庭及北教堂两侧交界台面！
                    Vector3 midW = ToWorld(mid, SummitPlateauY);
                    if (Vector2.Distance(new Vector2(midW.x, midW.z), new Vector2(plazaCenter.x, plazaCenter.z)) < 11.85f)
                    {
                        continue;
                    }

                    int sSeed = 31200 + iu * 31 + iv * 19;
                    bool nearEdgeOrGapZone = (mid.x > 51.5f) || (mid.y < minV + 3.0f) || (mid.y > maxV - 2.4f);
                    if (!nearEdgeOrGapZone && StrataHash01(sSeed + 11) < 0.16f)
                    {
                        continue;
                    }
                    bool atOuterLip = (mid.y < minV + 1.35f) || (mid.y > maxV - 1.25f);
                    float botY = atOuterLip ? (SummitPlateauY - 0.42f) : (SummitPlateauY - 0.08f);
                    float topY = SummitPlateauY + 0.018f + (StrataHash01(sSeed) - 0.5f) * 0.020f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisSlab,
                        ToWorld(Vector2.Lerp(p00, mid, 0.04f), 0f),
                        ToWorld(Vector2.Lerp(p01, mid, 0.04f), 0f),
                        ToWorld(Vector2.Lerp(p11, mid, 0.04f), 0f),
                        ToWorld(Vector2.Lerp(p10, mid, 0.04f), 0f),
                        botY, topY, 0.022f, sSeed, 0.30f);
                }
            }

            // 在图3交界崖唇（B1右翼u=53.4至北教堂左钟塔u=73.6外侧）增铺悬挑裂石大板与风化残断护边条石，与周围雕凿古石板美术风格100%统一！
            for (int rb = 0; rb < 14; rb++)
            {
                float u0 = Mathf.Lerp(53.4f, 73.6f, rb / 14f);
                float u1 = Mathf.Lerp(53.4f, 73.6f, (rb + 1) / 14f) + 0.08f;
                float uMid = (u0 + u1) * 0.5f;
                EvaluateSummitPromontoryHalfWidths(uMid, out float lbMid, out _);
                float hsMid = EvaluateSummitHorseshoeCliffV(uMid);
                float rimV = Mathf.Min(lbMid + 0.25f, hsMid - 0.55f);
                int rSeed = 34900 + rb * 29;
                float outJut = 0.45f + StrataHash01(rSeed) * 0.55f;
                AppendBeveledQuadSlab(verts, norms, uvs, trisSlab,
                    ToWorld(new Vector2(u0, rimV - outJut), 0f),
                    ToWorld(new Vector2(u0, rimV + 1.45f), 0f),
                    ToWorld(new Vector2(u1, rimV + 1.45f), 0f),
                    ToWorld(new Vector2(u1, rimV - outJut * 0.85f), 0f),
                    SummitPlateauY - 0.38f,
                    SummitPlateauY + 0.012f + (StrataHash01(rSeed + 3) - 0.5f) * 0.022f,
                    0.026f, rSeed, 0.32f);

                if (rb % 2 == 0)
                {
                    Vector3 kerbPos = ToWorld(new Vector2(uMid, rimV + 0.28f), SummitPlateauY + 0.14f);
                    Quaternion kerbRot = Quaternion.LookRotation(uAx, Vector3.up) * Quaternion.Euler(
                        (StrataHash01(rSeed + 7) - 0.5f) * 8f,
                        (StrataHash01(rSeed + 11) - 0.5f) * 18f,
                        (StrataHash01(rSeed + 13) - 0.5f) * 7f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisSlab, kerbPos, kerbRot, new Vector3(0.62f, 0.26f, 1.28f), 0.32f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMud, 0);
            mesh.SetTriangles(trisSlab, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateDarkCreviceMortarMaterial(), GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false) };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建山巅圆广场精修版B1专用的“对称深凹马蹄形双层高差祭祀台 + 12级纪念碑大石阶 + 第二层抬高石棺圣坛 + 不规则风化碎裂古石板”双子网格：
        /// 左右宽度严格对称收拢于马蹄形山咀（x=-20.6m..+19.2m，彻底消除右侧过长跑道与悬空直角！），前墙外翼后退留出墓碑前庭并呈V字折角深凹汇入主石阶。
        /// </summary>
        private static GameObject CreateTwoTierChamferedSanctuaryMesh(
            Transform parent,
            string objName,
            Vector3 plazaRimAnchorWorld,
            Vector3 frontOutNormalXZ,
            float anchorUP = 33.5f,
            float anchorVP = -12.35f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitB1_TwoTierSanctuary";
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

            const float tier1Y = 2.55f;
            const float tier2Y = 3.45f;
            const float sinkBotY = -3.80f;
            const float stairHalfW = 3.65f;
            const float stairFrontZ = 0.35f;
            const float stairTopZ = -5.25f;
            const int grandSteps = 12;

            float EvalFrontWallZ(float lx)
            {
                float ax = Mathf.Abs(lx);
                if (ax <= stairHalfW)
                {
                    return stairTopZ;
                }
                if (ax <= 9.65f)
                {
                    float t = (ax - stairHalfW) / (9.65f - stairHalfW);
                    return Mathf.Lerp(stairTopZ, -1.25f, t);
                }
                return -1.25f;
            }

            float EvalRearCliffZ(float lx)
            {
                float uP = anchorUP - lx;
                float cliffVP = EvaluateSummitHorseshoeCliffV(uP);
                return (cliffVP - anchorVP) - 0.95f;
            }

            // 1. 第一层对称马蹄形裁剪折角实心条石挡土台基（x=-20.6m..+19.2m对称嵌入左右弧形板岩山咀，100%对齐精修版B1构图比例！）
            const int wallCols = 38;
            const float xMin = -20.6f;
            const float xMax = 19.2f;
            for (int sc = 0; sc < wallCols; sc++)
            {
                float sx0 = Mathf.Lerp(xMin, xMax, sc / (float)wallCols);
                float sx1 = Mathf.Lerp(xMin, xMax, (sc + 1) / (float)wallCols);
                float zf0 = EvalFrontWallZ(sx0);
                float zf1 = EvalFrontWallZ(sx1);
                float zb0 = Mathf.Min(zf0 - 0.95f, EvalRearCliffZ(sx0));
                float zb1 = Mathf.Min(zf1 - 0.95f, EvalRearCliffZ(sx1));

                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(sx0, tier1Y - 0.032f, zb0),
                    new Vector3(sx0, tier1Y - 0.032f, zf0 - 0.12f),
                    new Vector3(sx1, tier1Y - 0.032f, zf1 - 0.12f),
                    new Vector3(sx1, tier1Y - 0.032f, zb1),
                    Vector2.zero, new Vector2(0f, 3f), new Vector2(1f, 3f), new Vector2(1f, 0f), Vector3.up);

                Vector3 tang = new Vector3(sx1 - sx0, 0f, zf1 - zf0).normalized;
                Vector3 outN = new Vector3(tang.z, 0f, -tang.x);
                if (outN.z < 0f)
                {
                    outN = -outN;
                }
                float segW = Vector2.Distance(new Vector2(sx0, zf0), new Vector2(sx1, zf1));
                AppendQuadOutward(verts, norms, uvs, trisStone,
                    new Vector3(sx0, sinkBotY, zf0),
                    new Vector3(sx1, sinkBotY, zf1),
                    new Vector3(sx1, tier1Y, zf1),
                    new Vector3(sx0, tier1Y, zf0),
                    Vector2.zero, new Vector2(segW * 0.28f, 0f), new Vector2(segW * 0.28f, (tier1Y - sinkBotY) * 0.28f), new Vector2(0f, (tier1Y - sinkBotY) * 0.28f),
                    outN);

                float midX = (sx0 + sx1) * 0.5f;
                if (Mathf.Abs(midX) > stairHalfW + 0.08f)
                {
                    bool inLeftBrokenGap = (midX > 6.8f && midX < 9.7f);
                    Quaternion cRot = Quaternion.LookRotation(tang, Vector3.up);
                    if (!inLeftBrokenGap)
                    {
                        Vector3 midTop = new Vector3(midX, tier1Y - 0.10f, (zf0 + zf1) * 0.5f) + outN * 0.06f;
                        AppendOrientedStoneBox(verts, norms, uvs, trisStone, midTop, cRot, new Vector3(0.56f, 0.24f, segW + 0.04f), 0.30f);
                    }
                    Vector3 midBelt = new Vector3(midX, tier1Y * 0.52f, (zf0 + zf1) * 0.5f) + outN * 0.04f;
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, midBelt, cRot, new Vector3(0.42f, 0.18f, segW + 0.04f), 0.30f);
                }
            }
            // 左右端封闭挡墙（嵌入两侧岩壁，零侧面裂缝！）
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(xMin + 0.25f, (tier1Y + sinkBotY) * 0.5f, -2.5f), Quaternion.identity, new Vector3(0.6f, tier1Y - sinkBotY, 3.2f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(xMax - 0.25f, (tier1Y + sinkBotY) * 0.5f, -2.5f), Quaternion.identity, new Vector3(0.6f, tier1Y - sinkBotY, 3.2f));

            // 2. 正中央7.3m宽12级纪念碑风化条石大石阶与两侧阶梯厚石护栏侧墙
            for (int s = 0; s < grandSteps; s++)
            {
                float zFront = Mathf.Lerp(stairFrontZ, stairTopZ, s / (float)grandSteps);
                float zBackStep = Mathf.Lerp(stairFrontZ, stairTopZ, (s + 1) / (float)grandSteps) - 0.04f;
                float yTop = ((s + 1) / (float)grandSteps) * tier1Y;
                float yBot = Mathf.Max(-0.6f, (s / (float)grandSteps) * tier1Y - 0.35f);

                const int stepBlocks = 6;
                for (int sb = 0; sb < stepBlocks; sb++)
                {
                    float bx0 = Mathf.Lerp(-stairHalfW, stairHalfW, sb / (float)stepBlocks) + 0.010f;
                    float bx1 = Mathf.Lerp(-stairHalfW, stairHalfW, (sb + 1) / (float)stepBlocks) - 0.010f;
                    int hSeed = 4100 + s * 19 + sb * 7;
                    float jitY = (StrataHash01(hSeed) - 0.5f) * 0.014f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(bx0, 0f, zBackStep),
                        new Vector3(bx0, 0f, zFront),
                        new Vector3(bx1, 0f, zFront),
                        new Vector3(bx1, 0f, zBackStep),
                        yBot, yTop + jitY, 0.018f, hSeed, 0.34f);
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * (stairHalfW + 0.38f);
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cx, 0.60f, stairFrontZ - 0.25f), Quaternion.identity, new Vector3(0.82f, 1.40f, 0.90f));
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cx, (tier1Y + 0.70f) * 0.5f, stairTopZ - 0.25f), Quaternion.identity, new Vector3(0.88f, tier1Y + 0.70f, 0.94f));
                for (int t = 0; t < 7; t++)
                {
                    float tz = Mathf.Lerp(stairFrontZ - 0.50f, stairTopZ + 0.15f, (t + 0.5f) / 7f);
                    float tyTop = Mathf.Lerp(1.08f, tier1Y + 0.54f, (t + 0.5f) / 7f);
                    AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(cx, (tyTop - 0.4f) * 0.5f, tz), Quaternion.identity, new Vector3(0.76f, tyTop + 0.4f, 0.92f));
                }
            }

            // 3. 第二层抬高+0.90m石棺圣坛高台（Level 2 = +3.45m，x=-5.3..+5.3, z=-7.6..-14.6）+ 前方4级宽圣坛台阶 + 中央双阶雕花石棺座
            const float aHalfW = 5.30f;
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, (tier1Y + tier2Y - 0.03f) * 0.5f, -11.1f), Quaternion.identity, new Vector3(aHalfW * 2f, tier2Y - tier1Y + 0.06f, 7.0f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-aHalfW + 0.42f, tier2Y - 0.08f, -11.1f), Quaternion.identity, new Vector3(0.88f, 0.20f, 7.15f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(+aHalfW - 0.42f, tier2Y - 0.08f, -11.1f), Quaternion.identity, new Vector3(0.88f, 0.20f, 7.15f));

            for (int asIdx = 0; asIdx < 4; asIdx++)
            {
                float az0 = Mathf.Lerp(-6.05f, -7.60f, asIdx / 4f);
                float az1 = Mathf.Lerp(-6.05f, -7.60f, (asIdx + 1) / 4f) - 0.025f;
                float aTop = tier1Y + ((asIdx + 1) / 4f) * (tier2Y - tier1Y);
                for (int ab = 0; ab < 5; ab++)
                {
                    float ax0 = Mathf.Lerp(-3.65f, 3.65f, ab / 5f) + 0.010f;
                    float ax1 = Mathf.Lerp(-3.65f, 3.65f, (ab + 1) / 5f) - 0.010f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(ax0, 0f, az1), new Vector3(ax0, 0f, az0),
                        new Vector3(ax1, 0f, az0), new Vector3(ax1, 0f, az1),
                        tier1Y - 0.05f, aTop, 0.016f, 5200 + asIdx * 13 + ab, 0.34f);
                }
            }

            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, tier2Y + 0.11f, -10.65f), Quaternion.identity, new Vector3(5.35f, 0.24f, 3.35f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(0f, tier2Y + 0.33f, -10.65f), Quaternion.identity, new Vector3(4.65f, 0.22f, 2.75f));

            // 4. 采用大幅扰动非正交不规则古石板晶格铺装深凹马蹄形台面（彻底消灭正方形棋盘格，并留出概念图同款雨水镜面池！）
            const int nx = 32;
            const int nz = 14;
            var lat = new Vector2[nx + 1, nz + 1];
            for (int ix = 0; ix <= nx; ix++)
            {
                for (int iz = 0; iz <= nz; iz++)
                {
                    float bx = Mathf.Lerp(-20.2f, 18.8f, ix / (float)nx);
                    float bz = Mathf.Lerp(-17.2f, -1.35f, iz / (float)nz);
                    int vSeed = 15200 + ix * 53 + iz * 97;
                    float rowShift = (iz % 2 == 1) ? 0.60f : 0f;
                    float jx = (ix == 0 || ix == nx) ? 0f : ((StrataHash01(vSeed) - 0.5f) * 0.62f + rowShift * 0.48f);
                    float jz = (iz == 0 || iz == nz) ? 0f : ((StrataHash01(vSeed + 7) - 0.5f) * 0.50f);
                    lat[ix, iz] = new Vector2(bx + jx, bz + jz);
                }
            }

            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    Vector2 p00 = lat[ix, iz];
                    Vector2 p01 = lat[ix, iz + 1];
                    Vector2 p11 = lat[ix + 1, iz + 1];
                    Vector2 p10 = lat[ix + 1, iz];
                    Vector2 mid = (p00 + p01 + p11 + p10) * 0.25f;

                    float fz = EvalFrontWallZ(mid.x);
                    float rz = EvalRearCliffZ(mid.x);
                    if (Mathf.Max(Mathf.Max(p00.y, p01.y), Mathf.Max(p11.y, p10.y)) > fz - 0.20f)
                    {
                        continue;
                    }
                    if (Mathf.Min(Mathf.Min(p00.y, p01.y), Mathf.Min(p11.y, p10.y)) < rz + 0.15f)
                    {
                        continue;
                    }

                    bool onTier2 = (Mathf.Abs(mid.x) < aHalfW - 0.25f && mid.y < -7.65f && mid.y > -14.3f);
                    bool inTier2Stair = (Mathf.Abs(mid.x) < 4.1f && mid.y >= -7.70f && mid.y <= -5.90f);
                    if (inTier2Stair)
                    {
                        continue;
                    }

                    int sHash = 16100 + ix * 41 + iz * 23;
                    float dLP1 = Vector2.Distance(mid, new Vector2(8.2f, -3.2f));
                    float dLP2 = Vector2.Distance(mid, new Vector2(5.1f, -6.2f));
                    float dRP1 = Vector2.Distance(mid, new Vector2(-8.6f, -3.4f));
                    float dRP2 = Vector2.Distance(mid, new Vector2(-6.4f, -5.8f));
                    if ((dLP1 < 2.35f || dLP2 < 1.85f || dRP1 < 2.15f || dRP2 < 1.65f) && StrataHash01(sHash + 17) > 0.16f)
                    {
                        continue;
                    }

                    float baseDeckY = onTier2 ? tier2Y : tier1Y;
                    Vector2 c00 = Vector2.Lerp(p00, mid, 0.045f);
                    Vector2 c01 = Vector2.Lerp(p01, mid, 0.045f);
                    Vector2 c11 = Vector2.Lerp(p11, mid, 0.045f);
                    Vector2 c10 = Vector2.Lerp(p10, mid, 0.045f);

                    float slabTop = baseDeckY + 0.020f + (StrataHash01(sHash + 9) - 0.5f) * 0.026f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(c00.x, 0f, c00.y),
                        new Vector3(c01.x, 0f, c01.y),
                        new Vector3(c11.x, 0f, c11.y),
                        new Vector3(c10.x, 0f, c10.y),
                        baseDeckY - 0.036f, slabTop, 0.018f, sHash, 0.32f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMortar, 0);
            mesh.SetTriangles(trisStone, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Quaternion rot = Quaternion.LookRotation(new Vector3(frontOutNormalXZ.x, 0f, frontOutNormalXZ.z).normalized, Vector3.up);
            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = plazaRimAnchorWorld;
            rootGo.transform.rotation = rot;

            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { GetOrCreateDarkCreviceMortarMaterial(), GetOrCreateSanctuaryWeatheredFlagstoneMaterial() };
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            var ramp1 = new GameObject("B1第一层12级大石阶平顺行走斜坡");
            ramp1.transform.SetParent(rootGo.transform, false);
            float run1 = stairFrontZ - stairTopZ;
            ramp1.transform.localPosition = new Vector3(0f, tier1Y * 0.5f - 0.04f, (stairFrontZ + stairTopZ) * 0.5f);
            ramp1.transform.localRotation = Quaternion.Euler(Mathf.Atan2(tier1Y, run1) * Mathf.Rad2Deg, 0f, 0f);
            ramp1.AddComponent<BoxCollider>().size = new Vector3(stairHalfW * 2f, 0.14f, Mathf.Sqrt(run1 * run1 + tier1Y * tier1Y) + 0.3f);

            var ramp2 = new GameObject("B1第二层4级圣坛石阶平顺行走斜坡");
            ramp2.transform.SetParent(rootGo.transform, false);
            ramp2.transform.localPosition = new Vector3(0f, (tier1Y + tier2Y) * 0.5f - 0.03f, -6.82f);
            ramp2.transform.localRotation = Quaternion.Euler(Mathf.Atan2(tier2Y - tier1Y, 1.55f) * Mathf.Rad2Deg, 0f, 0f);
            ramp2.AddComponent<BoxCollider>().size = new Vector3(7.3f, 0.12f, 1.95f);

            return rootGo;
        }

        /// <summary>生成山巅圆广场入口4级弧形扇展过渡石阶网格（替代发白反光的预制体方台阶，1:1对齐精修版B1概念图左下角弧形入口石阶！）。</summary>
        private static GameObject CreateCurvedPlazaEntranceFanSteps(
            Transform parent,
            string objName,
            Vector3 centerWorld,
            Vector3 intoPlazaDirXZ)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitCurvedEntranceFanSteps";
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

            const int steps = 3;
            const int arcSegs = 12;
            const float baseRadius = 5.2f;
            for (int s = 0; s < steps; s++)
            {
                float rIn = baseRadius + s * 0.64f;
                float rOut = rIn + 0.60f;
                float yTop = Mathf.Lerp(0.030f, 0.018f, s / (float)(steps - 1));
                for (int a = 0; a < arcSegs; a++)
                {
                    float ang0 = Mathf.Lerp(-34f, 34f, a / (float)arcSegs) * Mathf.Deg2Rad;
                    float ang1 = Mathf.Lerp(-34f, 34f, (a + 1) / (float)arcSegs) * Mathf.Deg2Rad;
                    Vector3 d0 = new Vector3(Mathf.Sin(ang0), 0f, -Mathf.Cos(ang0));
                    Vector3 d1 = new Vector3(Mathf.Sin(ang1), 0f, -Mathf.Cos(ang1));
                    Vector3 offset = new Vector3(0f, 0f, baseRadius + 1.2f);
                    AppendBeveledQuadSlab(verts, norms, uvs, tris,
                        offset + d0 * rIn, offset + d0 * rOut, offset + d1 * rOut, offset + d1 * rIn,
                        -0.45f, yTop, 0.020f, 6100 + s * 17 + a, 0.36f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = centerWorld;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(intoPlazaDirXZ.x, 0f, intoPlazaDirXZ.z).normalized, Vector3.up);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 完整组装1:1高细节山巅圆广场、对称深凹马蹄形双层石棺祭祀高台、高耸三尖拱雕花哥特祭坛壁、半启浮雕巨石棺、斜向阶梯板岩松岭、盘虬垂落巨根、浅灰雕凿残石堆与右侧暖火半圆观景台。
        /// </summary>
        private static void BuildRefinedBlock5SummitPlazaAndTwoTierSanctuary(Transform root, Transform rockGrp, Transform enemyRoot)
        {
            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            Quaternion promRot = Quaternion.LookRotation(uAx, Vector3.up);
            Quaternion facePlazaRot = Quaternion.LookRotation(vAx, Vector3.up);

            // 1. 入口平齐弧形扇展过渡石坎 + 全幅同款三维雕凿深炭灰湿板岩前庭底坪 + 直径24m同心圆楔形古石砖广场（彻底移除突兀笔直路缘栏与异色方砖条！）
            CreateCurvedPlazaEntranceFanSteps(root, "山巅圆广场入口弧形扇展过渡石坎_概念图B1", promOrig + 3.6f * uAx, uAx);

            const float centerAxisUP = 33.5f;
            Vector3 plazaCenter = promOrig + centerAxisUP * uAx;
            plazaCenter.y = SummitPlateauY;
            CreateSummitForecourtWeatheredSlateApron(root, "山巅前庭深炭灰湿板岩碎裂石铺装底坪", promOrig, uAx, vAx, plazaCenter);
            CreateConcentricStonePlaza(root, "山巅直径24m同心圆楔形古石砖无篝火广场_概念图6", plazaCenter, promRot, 12.0f);

            var wetPromGrp = CreateChildGroup(root, "区域C1山巅前庭湿石板与环广场镜面浅雨水池");
            CreateOrganicShallowWaterSheet(wetPromGrp, "山巅圆广场南入口两侧镜面浅水池", "AreaC1_SouthForecourtWater", promOrig + 18.8f * uAx + 1.5f * vAx, promRot, new Vector2(22.5f, 21.5f), SummitPlateauY + 0.036f, 7101, 0.15f, plazaCenter, 12.35f);
            CreateOrganicShallowWaterSheet(wetPromGrp, "山巅圆广场北侧教堂前庭镜面浅水池", "AreaC1_NorthForecourtWater", promOrig + 52.8f * uAx + 2.5f * vAx, promRot, new Vector2(20.5f, 18.5f), SummitPlateauY + 0.036f, 7102, 0.14f, plazaCenter, 12.35f);

            // =========================================================================
            // 2. 核心地标：对称深凹马蹄形双层折角石棺祭祀高台（+2.55m 第一层 / +3.45m 第二层圣坛）
            // =========================================================================
            var sanctuaryGrp = CreateChildGroup(root, "山巅圆广场精修版B1_马蹄形双层折角石棺祭祀高台");
            const float anchorVP = -12.35f;
            Vector3 sancAnchor = promOrig + centerAxisUP * uAx + anchorVP * vAx;
            sancAnchor.y = SummitPlateauY;
            const float tier1Rise = 2.55f;
            const float tier2Rise = 3.45f;

            Vector3 sancRightWorld = Vector3.Cross(Vector3.up, vAx).normalized;
            Vector3 SancWorld(float lx, float ly, float lz) => sancAnchor + sancRightWorld * lx + Vector3.up * ly + vAx * lz;

            CreateTwoTierChamferedSanctuaryMesh(sanctuaryGrp, "B1马蹄形双层折角石砌高台与不规则风化碎石板", sancAnchor, vAx, centerAxisUP, anchorVP);

            // 沿对称折角前墙（x=-20.6..+19.2, lz=-1.25）排布哥特石雕宝瓶栏杆（左折角处精准留出崩塌缺口与明亮雨水洼！）
            float[] leftOuterRailX = { 11.4f, 14.8f, 18.0f };
            foreach (float lx in leftOuterRailX)
            {
                PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, SancWorld(lx, tier1Rise, -1.32f), sancRightWorld, new Vector3(0.84f, 0.92f, 0.90f), 0.03f);
            }
            Vector3 leftDiagDir = new Vector3(9.65f - 3.65f, 0f, -1.25f - (-5.25f));
            Vector3 leftDiagWorld = (sancRightWorld * leftDiagDir.x + vAx * leftDiagDir.z).normalized;
            PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, SancWorld(5.35f, tier1Rise, -4.12f), leftDiagWorld, new Vector3(0.76f, 0.92f, 0.88f), 0.03f);

            Vector3 rightDiagWorld = (-sancRightWorld * leftDiagDir.x + vAx * leftDiagDir.z).normalized;
            PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, SancWorld(-5.30f, tier1Rise, -4.15f), rightDiagWorld, new Vector3(0.76f, 0.92f, 0.88f), 0.03f);
            PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, SancWorld(-8.15f, tier1Rise, -2.25f), rightDiagWorld, new Vector3(0.76f, 0.92f, 0.88f), 0.03f);
            float[] rightOuterRailX = { -11.4f, -14.8f, -18.2f };
            foreach (float lx in rightOuterRailX)
            {
                PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, SancWorld(lx, tier1Rise, -1.32f), sancRightWorld, new Vector3(0.84f, 0.92f, 0.90f), 0.03f);
            }

            // 第一层台面左右两翼独立镜面浅雨水洼（严格分列于主石阶两侧|lx|>4.2m，100%杜绝水面穿过中央12级石阶造成半透明灰影！）
            CreateOrganicShallowWaterSheet(sanctuaryGrp, "B1高台第一层左翼镜面浅雨水洼", "SummitB1_Tier1LeftPuddle", SancWorld(7.2f, 0f, -4.6f), facePlazaRot, new Vector2(6.4f, 5.2f), SummitPlateauY + tier1Rise + 0.012f, 7291, 0.26f);
            CreateOrganicShallowWaterSheet(sanctuaryGrp, "B1高台第一层右翼镜面浅雨水洼", "SummitB1_Tier1RightPuddle", SancWorld(-7.5f, 0f, -4.6f), facePlazaRot, new Vector2(6.2f, 4.8f), SummitPlateauY + tier1Rise + 0.012f, 7295, 0.24f);

            // 第二层圣坛后方（lz=-13.85m, ly=+3.45m）：高耸三尖拱雕花哥特祭坛壁（尖顶海拔=1.50+3.45+9.45=14.40m，与后方13.35m板岩崖唇齐眉耸立！）
            CreateTripleTraceryGothicAltarScreen(sanctuaryGrp, "B1第二层实心盲壁三尖拱哥特祭坛壁", SancWorld(0f, tier2Rise, -13.85f), facePlazaRot);

            // 第二层中央双阶雕花石棺座上的1:1横向哥特雕花领主巨石棺与水平斜滑14度半启厚重浮雕石盖！
            Vector3 mainSarcWorld = SancWorld(0f, tier2Rise + 0.44f, -10.65f);
            CreateMonumentalGothicSarcophagus(sanctuaryGrp, "B1第二层圣坛横向雕花领主巨石棺与半启厚石盖", mainSarcWorld, facePlazaRot);

            Vector3[] candleSpots =
            {
                SancWorld( 2.15f, tier2Rise + 0.02f, -9.35f),
                SancWorld(-2.15f, tier2Rise + 0.02f, -9.35f),
                SancWorld( 2.55f, tier2Rise + 0.02f, -10.65f),
                SancWorld(-2.55f, tier2Rise + 0.02f, -10.65f),
                SancWorld( 1.75f, tier2Rise + 0.02f, -8.55f),
                SancWorld(-1.75f, tier2Rise + 0.02f, -8.55f),
                SancWorld( 2.35f, tier1Rise + 0.02f, -6.25f),
                SancWorld(-2.35f, tier1Rise + 0.02f, -6.25f),
                SancWorld(-4.65f, tier2Rise + 0.02f, -12.05f)
            };
            for (int cs = 0; cs < candleSpots.Length; cs++)
            {
                string cPref = DFE + (cs % 2 == 0 ? "Props/SM_candle_set_01.prefab" : "Props/SM_candle_set_02.prefab");
                PlaceAlignedPrefab(cPref, sanctuaryGrp, candleSpots[cs], facePlazaRot * Quaternion.Euler(0f, cs * 47f, 0f), Vector3.one * 1.18f, 0.01f, false);
            }
            // 柔和克制的烛群暖金点光（既温暖照亮烛台与前阶，又完整保留领主石棺浅冷灰石雕本色，绝不过曝发黄！）
            CreateWarmPointLight(sanctuaryGrp, "B1圣坛石棺金黄烛群主暖光", mainSarcWorld + vAx * 1.65f + Vector3.up * 1.15f, 10.5f, 1.42f, new Color(1.0f, 0.74f, 0.38f));
            CreateWarmPointLight(sanctuaryGrp, "B1圣坛前阶与右龛烛火暖光", SancWorld(-1.8f, tier1Rise + 1.1f, -6.5f), 8.5f, 1.25f, new Color(1.0f, 0.68f, 0.32f));

            // 概念图左侧翼（+lx侧）：大尺度骑士副石棺、粗壮方形断柱墩、5.35m高挑方柱头凹槽立柱、2截粗壮倾倒凹槽断柱、双石十字架与密集浅灰雕凿残断条石堆！
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sarcophagus_stone_knight.prefab", sanctuaryGrp, SancWorld(6.05f, tier1Rise + 0.02f, -9.45f), facePlazaRot * Quaternion.Euler(0f, 14f, 0f), Vector3.one * 1.32f, 0.02f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", sanctuaryGrp, SancWorld(7.65f, tier1Rise + 0.02f, -11.45f), facePlazaRot * Quaternion.Euler(0f, -8f, 0f), 2.65f, 1.08f, 0.03f);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼高挑方冠凹槽古典立柱", "B1_LeftTallCol", SancWorld(13.6f, tier1Rise + 0.02f, -7.2f), facePlazaRot, shaftLength: 5.35f, shaftRadius: 0.42f, hasBaseAndCapital: true);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼倾倒凹槽断柱_后段", "B1_LeftFallenA", SancWorld(10.6f, tier1Rise + 0.38f, -9.2f), facePlazaRot * Quaternion.Euler(88f, 54f, 0f), shaftLength: 3.75f, shaftRadius: 0.40f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼倾倒凹槽断柱_前段", "B1_LeftFallenB", SancWorld(9.6f, tier1Rise + 0.37f, -4.8f), facePlazaRot * Quaternion.Euler(86f, -52f, 0f), shaftLength: 3.15f, shaftRadius: 0.39f, hasBaseAndCapital: false);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", sanctuaryGrp, SancWorld(8.6f, tier1Rise + 0.02f, -6.9f), facePlazaRot * Quaternion.Euler(4f, -14f, 5f), 2.15f, 1.04f, 0.04f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", sanctuaryGrp, SancWorld(6.7f, tier1Rise + 0.02f, -6.3f), facePlazaRot * Quaternion.Euler(-3f, 11f, -4f), 1.96f, 1.02f, 0.04f);

            var leftAshlarSpecs = new (Vector3, Vector3, Vector3)[]
            {
                (new Vector3( 8.2f, tier1Rise + 0.14f, -10.8f), new Vector3(1.38f, 0.42f, 0.78f), new Vector3(14f,  24f, -9f)),
                (new Vector3( 9.2f, tier1Rise + 0.22f, -11.4f), new Vector3(0.95f, 0.48f, 0.82f), new Vector3(-16f, -18f, 11f)),
                (new Vector3( 8.8f, tier1Rise + 0.10f, -8.4f),  new Vector3(1.12f, 0.30f, 0.68f), new Vector3( 8f,  48f,  6f)),
                (new Vector3( 9.9f, tier1Rise + 0.12f, -7.4f),  new Vector3(0.86f, 0.32f, 0.64f), new Vector3(-9f,  15f, -10f)),
                (new Vector3(11.6f, tier1Rise + 0.14f, -6.6f),  new Vector3(1.42f, 0.36f, 0.76f), new Vector3(12f, -35f,  8f)),
                (new Vector3(12.6f, tier1Rise + 0.08f, -5.4f),  new Vector3(0.92f, 0.26f, 0.64f), new Vector3(-6f,  62f, -7f)),
                (new Vector3(11.4f, tier1Rise + 0.09f, -3.6f),  new Vector3(1.15f, 0.28f, 0.62f), new Vector3( 9f,  18f,  8f)),
                (new Vector3(12.8f, tier1Rise + 0.16f, -9.2f),  new Vector3(1.28f, 0.38f, 0.72f), new Vector3(-14f, 40f, -9f)),
                (new Vector3(14.8f, tier1Rise + 0.12f, -5.8f),  new Vector3(1.04f, 0.32f, 0.68f), new Vector3( 9f, -28f,  7f)),
                (new Vector3(15.6f, tier1Rise + 0.16f, -4.2f),  new Vector3(1.22f, 0.38f, 0.70f), new Vector3(-11f, 52f, -8f)),
                (new Vector3(16.6f, tier1Rise + 0.09f, -2.9f),  new Vector3(0.88f, 0.26f, 0.58f), new Vector3( 7f, -15f,  6f)),
                (new Vector3( 7.3f, tier1Rise + 0.08f, -7.8f),  new Vector3(0.78f, 0.24f, 0.56f), new Vector3(-7f,  33f,  8f)),
                (new Vector3(10.5f, tier1Rise + 0.11f, -10.4f), new Vector3(0.96f, 0.30f, 0.64f), new Vector3(10f, -44f, -7f)),
                (new Vector3(14.2f, tier1Rise + 0.08f, -3.8f),  new Vector3(0.84f, 0.25f, 0.58f), new Vector3(-8f,  21f,  6f)),
                (new Vector3( 9.5f, tier1Rise + 0.26f, -10.9f), new Vector3(0.74f, 0.36f, 0.62f), new Vector3(22f,  12f, -15f)),
                (new Vector3(11.9f, tier1Rise + 0.24f, -7.1f),  new Vector3(0.82f, 0.34f, 0.58f), new Vector3(-18f, 29f, 14f))
            };
            CreateScatteredAshlarRubbleCluster(sanctuaryGrp, "B1左翼散落浅冷灰雕凿残断条石群", "B1_LeftWingAshlar", sancAnchor, facePlazaRot, leftAshlarSpecs);

            // 概念图右侧翼（-lx侧）：雕花柱座披风哀悼石像、青铜余烬火盆、粗壮残断凹槽立柱+双倾倒断柱、歪碑与密集浅灰残断条石群！
            GameObject rStatueSockle = PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sockle.prefab", sanctuaryGrp, SancWorld(-5.95f, tier1Rise + 0.02f, -9.35f), facePlazaRot, new Vector3(0.84f, 0.64f, 0.84f), 0.04f);
            float rStatTop = SummitPlateauY + tier1Rise + 0.68f;
            if (rStatueSockle != null && TryComputeMeshWorldBounds(rStatueSockle, out Bounds rsb))
            {
                rStatTop = rsb.max.y - 0.02f;
            }
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_death_statue.prefab", sanctuaryGrp, new Vector3(SancWorld(-5.95f, 0f, -9.35f).x, rStatTop, SancWorld(-5.95f, 0f, -9.35f).z), facePlazaRot * Quaternion.Euler(0f, 24f, 0f), 2.32f, 0.98f, 0.02f);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_goblet_fire.prefab", sanctuaryGrp, SancWorld(-4.65f, tier1Rise + 0.02f, -6.45f), Quaternion.identity, Vector3.one * 1.05f, 0.02f);
            CreateWarmPointLight(sanctuaryGrp, "B1右翼青铜火盆暖光", SancWorld(-4.65f, tier1Rise + 1.15f, -6.45f), 7.8f, 1.85f, new Color(1.0f, 0.58f, 0.22f));

            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1右翼残断凹槽石柱", "B1_RightBrokenCol", SancWorld(-12.6f, tier1Rise + 0.02f, -6.2f), facePlazaRot, shaftLength: 4.55f, shaftRadius: 0.40f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1右翼斜靠凹槽断柱_后段", "B1_RightFallenA", SancWorld(-10.4f, tier1Rise + 0.52f, -9.0f), facePlazaRot * Quaternion.Euler(68f, -42f, 0f), shaftLength: 3.45f, shaftRadius: 0.38f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1右翼倾倒凹槽断柱_前段", "B1_RightFallenB", SancWorld(-11.2f, tier1Rise + 0.36f, -4.5f), facePlazaRot * Quaternion.Euler(87f, 46f, 0f), shaftLength: 2.85f, shaftRadius: 0.37f, hasBaseAndCapital: false);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_Grave_3.prefab", sanctuaryGrp, SancWorld(-15.0f, tier1Rise + 0.02f, -5.2f), facePlazaRot * Quaternion.Euler(6f, -18f, 5f), Vector3.one * 1.02f, 0.05f);

            var rightAshlarSpecs = new (Vector3, Vector3, Vector3)[]
            {
                (new Vector3( -7.8f, tier1Rise + 0.14f, -10.2f), new Vector3(1.32f, 0.38f, 0.72f), new Vector3(11f, -26f,  8f)),
                (new Vector3( -8.9f, tier1Rise + 0.20f, -10.9f), new Vector3(0.92f, 0.44f, 0.76f), new Vector3(-14f, 32f, -11f)),
                (new Vector3( -8.4f, tier1Rise + 0.10f, -7.6f),  new Vector3(1.08f, 0.28f, 0.64f), new Vector3( 8f, -48f, -6f)),
                (new Vector3( -9.6f, tier1Rise + 0.12f, -6.2f),  new Vector3(1.28f, 0.34f, 0.72f), new Vector3(-9f,  19f,  9f)),
                (new Vector3( -7.4f, tier1Rise + 0.08f, -4.4f),  new Vector3(0.88f, 0.25f, 0.58f), new Vector3( 6f,  55f, -7f)),
                (new Vector3(-11.8f, tier1Rise + 0.14f, -7.4f),  new Vector3(1.20f, 0.36f, 0.68f), new Vector3(-11f,-34f,  8f)),
                (new Vector3(-13.8f, tier1Rise + 0.09f, -4.3f),  new Vector3(1.02f, 0.28f, 0.62f), new Vector3( 8f,  28f, -7f)),
                (new Vector3(-14.4f, tier1Rise + 0.15f, -7.8f),  new Vector3(1.28f, 0.38f, 0.74f), new Vector3(-14f,-22f, 10f)),
                (new Vector3(-15.8f, tier1Rise + 0.09f, -3.6f),  new Vector3(0.92f, 0.26f, 0.60f), new Vector3( 7f,  41f, -6f)),
                (new Vector3(-17.0f, tier1Rise + 0.11f, -2.9f),  new Vector3(1.06f, 0.30f, 0.64f), new Vector3(-9f, -16f,  7f)),
                (new Vector3( -6.4f, tier1Rise + 0.08f, -7.6f),  new Vector3(0.78f, 0.24f, 0.55f), new Vector3( 8f,  37f, -7f)),
                (new Vector3(-10.1f, tier1Rise + 0.09f, -3.2f),  new Vector3(0.84f, 0.25f, 0.56f), new Vector3(-7f, -29f,  6f)),
                (new Vector3( -9.2f, tier1Rise + 0.25f, -10.4f), new Vector3(0.76f, 0.35f, 0.62f), new Vector3(19f, -15f, 13f)),
                (new Vector3(-12.2f, tier1Rise + 0.22f, -6.9f),  new Vector3(0.82f, 0.32f, 0.58f), new Vector3(-16f, 24f,-12f))
            };
            CreateScatteredAshlarRubbleCluster(sanctuaryGrp, "B1右翼散落浅冷灰雕凿残断条石群", "B1_RightWingAshlar", sancAnchor, facePlazaRot, rightAshlarSpecs);

            // =========================================================================
            // 3. 图2方案A定稿实装：统一左右山壁为同材质冷炭灰块状凹凸层理岩体，在B1左栏杆后方折角形成自然深凹竖向断层岩槽，
            //    自松林草缘垂落粗壮苍劲盘根并在槽底堆积崩落棱角黑石块，彻底消除左右异质岩石竖缝与上方暗色断阶
            // =========================================================================
            const int hsSamples = 40;
            var hsPts = new Vector3[hsSamples + 1];
            for (int hs = 0; hs <= hsSamples; hs++)
            {
                float uS = Mathf.Lerp(10.6f, 73.8f, hs / (float)hsSamples);
                float triptychGuard = Smoothstep(24.0f, 27.5f, uS) * Smoothstep(43.0f, 39.5f, uS);
                float faultRecess = 1.65f * Smoothstep(14.8f, 10.6f, uS);
                float rightEndTuck = 1.15f * Smoothstep(58.0f, 73.8f, uS);
                float vS = EvaluateSummitHorseshoeCliffV(uS) - 0.50f - faultRecess - rightEndTuck - 0.55f * triptychGuard;
                float inBowl = Smoothstep(12.2f, 15.6f, uS) * Smoothstep(55.5f, 52.0f, uS);
                float footY = Mathf.Lerp(SummitPlateauY - 0.15f, SummitPlateauY + tier1Rise - 0.12f, inBowl);
                hsPts[hs] = promOrig + uS * uAx + vS * vAx + new Vector3(0f, footY - SummitPlateauY, 0f);
            }

            CreateSlotCanyonStrataWall(
                rockGrp,
                "CoA_Cliff_B1HorseshoeStratifiedSlate",
                hsPts,
                vAx,
                defaultCrestHeight: 11.42f,
                backingDepthMeters: 4.80f,
                bottomExtendMeters: 28.0f,
                seed: 9645,
                wallMat: GetOrCreateSculptedCliffModuleMaterial(),
                targetAbsoluteCrestY: SummitPlateauY + 11.40f,
                mossyForestTopCap: true,
                crestWaveScale: 0.34f);

            BuildB1LeftCornerOptionAFaultRootsAndPillars(sanctuaryGrp, rockGrp, promOrig, uAx, vAx, tier1Rise);

            // 概念图B1左下角入口甬道下方与圆广场前缘嶙峋冷灰护崖岩岬（uP=8.5..40.5，彻底覆盖外缘交界并复刻概念图左下嶙峋黑灰岩角！）
            float[] southRimRockUs = { 8.8f, 12.2f, 15.6f, 19.0f, 22.5f, 34.5f, 38.2f };
            for (int lc = 0; lc < southRimRockUs.Length; lc++)
            {
                float lu = southRimRockUs[lc];
                EvaluateSummitPromontoryHalfWidths(lu, out _, out float rBrink);
                float raiseH = (lu >= 11.5f && lu <= 20.5f) ? (1.85f + (lc % 2) * 0.65f) : 1.15f;
                Vector3 lp = promOrig + lu * uAx + (rBrink - 1.25f) * vAx + Vector3.down * 0.45f;
                CreateAngularFacetedCragBoulder(
                    root,
                    $"山巅左下入口崩塌岩湾护崖尖岩_{lc + 1}",
                    $"PlazaSWCrag_{lc}",
                    lp,
                    Quaternion.LookRotation(vAx, Vector3.up) * Quaternion.Euler(0f, lc * 53f, 0f),
                    new Vector3(3.8f, raiseH, 3.0f),
                    seed: 20400 + lc * 31,
                    allowTopMoss: false);
            }

            // 4. 三尖拱祭坛壁左右两侧：自崖顶深青苔林地紧贴深炭灰层状板岩壁斜向自然分叉蔓延至扶壁外肩的盘虬古树根（1:1对齐原概念图B1！）
            Physics.SyncTransforms();
            float[] rootLXs = { +8.8f, +6.0f, -6.0f, -9.0f };
            for (int ri = 0; ri < rootLXs.Length; ri++)
            {
                float rLx = rootLXs[ri];
                float rUP = centerAxisUP - rLx;
                float rVP = EvaluateSummitHorseshoeCliffV(rUP) - 0.65f;
                Vector3 lipProbe = promOrig + rUP * uAx + (rVP - 0.85f) * vAx + new Vector3(0f, 15.5f, 0f);
                Vector3 lipWorld = promOrig + rUP * uAx + rVP * vAx + new Vector3(0f, 11.42f, 0f);
                if (Physics.Raycast(lipProbe, Vector3.down, out RaycastHit lipHit, 6.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    lipWorld.y = lipHit.point.y + 0.04f;
                }
                float vPlus = EvaluateSummitHorseshoeCliffV(rUP + 1.0f);
                float vMinus = EvaluateSummitHorseshoeCliffV(rUP - 1.0f);
                Vector3 cliffTang = (uAx * 2.0f + vAx * (vPlus - vMinus)).normalized;
                Vector3 cliffOut = Vector3.Cross(cliffTang, Vector3.up).normalized;
                if (Vector3.Dot(cliffOut, vAx) < 0f)
                {
                    cliffOut = -cliffOut;
                }
                CreateOverRimDrapingTreeRoots(
                    sanctuaryGrp,
                    $"B1崖顶翻唇贴壁垂落巨树根_{ri + 1}",
                    $"B1OverRim_{ri}",
                    lipWorld,
                    Quaternion.LookRotation(cliffOut, Vector3.up),
                    dropHeight: (ri == 1 || ri == 2) ? 6.4f : 7.4f,
                    lateralSpread: 4.1f,
                    mainRootCount: 5,
                    seed: 7710 + ri * 37);
            }
            CreateWarmPointLight(sanctuaryGrp, "B1高台与马蹄形板岩山壁阴云天光漫射补光", SancWorld(0f, tier2Rise + 8.5f, -4.5f), 38.0f, 1.65f, new Color(0.76f, 0.82f, 0.90f));

            // 5. 概念图B1左上与正上方浓密北方冷杉林高地：前排冷杉与常青青苔灌丛直接推进至崖唇苔地（backDist=1.15..2.8m），呈现原概念图无灰边自然衔接！
            string[] highlandFirs =
            {
                FT + "prefab_Trial_Fir_03_Medium.prefab",
                FT + "prefab_Trial_Fir_03_Medium.prefab",
                FT + "prefab_Trial_Fir_05_cheap.prefab"
            };
            var forestCrownGrp = CreateChildGroup(sanctuaryGrp, "B1马蹄形崖顶浓密冷杉林高地");
            for (int row = 0; row < 4; row++)
            {
                int treesInRow = (row < 2) ? 20 : 16;
                float uStart = (row == 0) ? 4.8f : (-3.5f - row * 2.5f);
                float uEnd = (row == 0) ? 62.5f : (59.5f - row * 2.0f);
                for (int tf = 0; tf < treesInRow; tf++)
                {
                    int fSeed = 18300 + row * 53 + tf * 19;
                    float uF = Mathf.Lerp(uStart, uEnd, tf / (float)(treesInRow - 1)) + (StrataHash01(fSeed) - 0.5f) * 1.9f;
                    float cliffV = EvaluateSummitHorseshoeCliffV(Mathf.Max(0f, uF));
                    float backDist = 1.75f + row * 4.6f + StrataHash01(fSeed + 3) * 2.1f;
                    float vF = cliffV - backDist;
                    Vector3 fPos = promOrig + uF * uAx + vF * vAx;
                    float terrainH = EvaluateWorldHeight(fPos.x, fPos.z);
                    if (terrainH < SummitPlateauY + 8.5f)
                    {
                        continue;
                    }
                    fPos.y = Mathf.Max(SummitPlateauY + 11.38f, terrainH);
                    float sc = Mathf.Lerp(0.95f, 1.38f, StrataHash01(fSeed + 7));
                    PlaceAlignedPrefab(
                        highlandFirs[(tf + row) % highlandFirs.Length],
                        forestCrownGrp,
                        fPos,
                        Quaternion.Euler(0f, StrataHash01(fSeed + 11) * 360f, 0f),
                        Vector3.one * sc,
                        0.95f,
                        false);
                }
            }
            // 沿崖口深青苔林缘加密38株低矮常青冷杉苔原灌丛（backDist=0.95..3.6m），彻底柔化岩顶与松林草地边界！
            for (int sap = 0; sap < 38; sap++)
            {
                int sSeed = 19800 + sap * 29;
                float uS = Mathf.Lerp(-5.0f, 61.5f, sap / 37f) + (StrataHash01(sSeed) - 0.5f) * 1.5f;
                float cliffV = EvaluateSummitHorseshoeCliffV(Mathf.Max(0f, uS));
                float vS = cliffV - (0.95f + StrataHash01(sSeed + 5) * 2.85f);
                Vector3 sPos = promOrig + uS * uAx + vS * vAx;
                float sapTerrainH = EvaluateWorldHeight(sPos.x, sPos.z);
                if (sapTerrainH < SummitPlateauY + 8.5f)
                {
                    continue;
                }
                sPos.y = Mathf.Max(SummitPlateauY + 11.36f, sapTerrainH);
                PlaceAlignedPrefab(
                    FT + "prefab_Trial_Fir_01_Plant.prefab",
                    forestCrownGrp,
                    sPos,
                    Quaternion.Euler(0f, StrataHash01(sSeed + 9) * 360f, 0f),
                    Vector3.one * Mathf.Lerp(1.25f, 1.85f, StrataHash01(sSeed + 13)),
                    0.35f,
                    false);
            }

            // 6. 广场前庭外缘与右侧下沉1.2m半圆石栏暖火观景台
            Vector3 lookoutDeckWorld = promOrig + 48.5f * uAx + 14.6f * vAx;
            lookoutDeckWorld.y = SummitPlateauY - 1.20f;
            CreateSemicircularBalustradeLookout(root, "区域C1右侧下沉1.2米半圆石雕栏杆观景台", lookoutDeckWorld, vAx, outerRadius: 7.15f, riseToMainPlaza: 1.20f);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_goblet_fire.prefab", root, lookoutDeckWorld + vAx * 2.2f + Vector3.up * 0.04f, Quaternion.identity, Vector3.one * 1.15f, 0.02f, true, "半圆观景台暖橙篝火盆_概念图B1");
            CreateWarmPointLight(root, "半圆观景台火盆暖橙光", lookoutDeckWorld + vAx * 2.2f + Vector3.up * 1.35f, 10.5f, 2.8f, new Color(1.0f, 0.56f, 0.18f));
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", root, promOrig + 39.8f * uAx + 10.8f * vAx, promRot * Quaternion.Euler(0f, 38f, -8f), Vector3.one * 0.98f, 0.32f, false, "区域C1圆广场右缘孤立扭曲枯树");

            // 7. 北教堂正门全宽庄严大石阶 + 四角成排风化歪斜古墓碑群 + 拾取物与北教堂内部GreatswordBoss
            GameObject cathStepsGo = CreateMonumentalStoneStaircase(root, "区域C1北教堂正门全宽庄严石阶", "AreaC1_CathedralWideFrontSteps", promOrig + 72.8f * uAx + new Vector3(0f, 1.81f, 0f), -uAx, clearWidth: 16.4f, totalDrop: 1.81f, totalRun: 7.60f, stepCount: 11, buildSideCheekWalls: false);
            if (cathStepsGo != null)
            {
                MeshRenderer csmr = cathStepsGo.GetComponent<MeshRenderer>();
                if (csmr != null)
                {
                    csmr.sharedMaterial = GetOrCreateSanctuaryWeatheredFlagstoneMaterial();
                }
            }

            string[] graves = { GE + "SM_Grave_01a.prefab", GE + "SM_Grave_02a.prefab", GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab" };
            (float gu, float gv, float yaw)[] graveSpots =
            {
                (14.8f, -6.2f,  9f), (16.8f, -7.2f, -7f), (18.8f, -8.2f, 11f), (20.8f, -9.5f, -12f),
                (15.2f,  6.2f, 14f), (17.4f,  7.6f, -9f), (19.6f,  9.2f,  8f), (22.0f, 10.6f, -11f),
                (25.2f, 12.0f, 12f), (28.2f, 12.8f, -8f),
                (47.2f, -7.2f, -6f), (50.4f, -8.5f, 13f), (53.6f, -9.2f, -9f), (56.8f, -9.8f, 8f),
                (47.8f,  5.6f, -11f),(51.6f,  6.6f,  9f), (55.4f,  6.2f, -7f), (59.0f,  5.6f, 10f)
            };
            for (int g = 0; g < graveSpots.Length; g++)
            {
                var gs = graveSpots[g];
                Vector3 gp = promOrig + gs.gu * uAx + gs.gv * vAx;
                gp.y = SummitPlateauY + 0.02f;
                PlaceAlignedPrefab(graves[g % graves.Length], root, gp, Quaternion.LookRotation(-uAx, Vector3.up) * Quaternion.Euler((g % 2 == 0 ? 5f : -5f), gs.yaw, 0f), Vector3.one * 0.98f, 0.08f);
            }

            SpawnScenePickup(root, "山巅B1左翼骑士石棺后拾取点_楔形石", SancWorld(6.25f, tier1Rise + 0.12f, -10.85f), "Assets/Data/Inventory/UpgradeStone_Test.asset", 1, "coa_upper_plaza_west_ledge_01", new Color(0.92f, 0.96f, 1f));
            SpawnScenePickup(root, "山巅右侧半圆石栏观景台拾取点", lookoutDeckWorld + vAx * 4.8f + Vector3.up * 0.55f, "Assets/Data/Inventory/UpgradeStone_Test.asset", 2, "coa_upper_plaza_east_trail_01", new Color(0.95f, 0.85f, 0.65f));

            Vector3 naveEntry = new Vector3(-8.40f, SummitPlateauY + 1.81f, 115.30f);
            Vector3 seamBack = naveEntry + 69.12f * uAx;
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", root, seamBack - 9.8f * vAx, vAx, new Vector3(1.1f, 3.2f, 1.8f), 0.25f);
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", root, seamBack + 9.8f * vAx, vAx, new Vector3(1.1f, 3.2f, 1.8f), 0.25f);

            GameObject bossPrefab = LoadPrefab("Assets/Art/Prefabs/Enemies/GreatswordBoss.prefab");
            if (bossPrefab != null)
            {
                Vector3 bossPos = naveEntry + 41.5f * uAx;
                var boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, enemyRoot);
                boss.name = "GreatswordBoss_灰烬审判者";
                boss.transform.position = bossPos;
                boss.transform.rotation = Quaternion.LookRotation(-uAx, Vector3.up);
                SampleEnemyIdlePoseInEditor(boss);
            }
        }

        /// <summary>
        /// 按用户选定的图2方案A（统一岩层+断层垂根）精修C形路上段至山巅B1左入口转角山壁：
        /// 1. 沿(45.8,69.2)->(36.6,65.3)真实前岩面排布4座底部深埋地下的高模竖向棱柱块岩（SM_cliff_01/02/03），顶高精确贴合后方松林草坡；
        /// 2. 在(35.4,64.8)转角折弯处留出自然深凹竖向地质断层沟，自上方林缘垂落多股苍劲黑树根网；
        /// 3. 在断层沟坡脚（紧靠B1左栏杆端头后外侧、避开主入口石道）堆叠崩落棱角黑灰板岩碎石堆。
        /// </summary>
        private static void BuildB1LeftCornerOptionAFaultRootsAndPillars(
            Transform sanctuaryGrp,
            Transform rockGrp,
            Vector3 promOrig,
            Vector3 uAx,
            Vector3 vAx,
            float tier1Rise)
        {
            Transform seamGrp = CreateChildGroup(rockGrp, "B1左转角方案A_统一块状岩柱与断层垂根乱石衔接");
            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();

            // 沿图2左侧全段山壁外轮廓（自C形路上弯(51.8,65.2)经山鼻(45.8,69.3)至断层口(36.8,65.5)）由外向内射线探测真实岩面，
            // 使6座高低错落竖向块状SM_cliff岩柱100%覆于水平挤压带外侧（突出真实岩面0.55~1.05m，绝不被内部山核吞没！）
            Physics.SyncTransforms();
            (string prefab, Vector3 anchorXZ, Vector3 inwardDirXZ, float outRelief, float yawOff, Vector3 targetDims)[] leftBlockyPillars =
            {
                (DFE + "Nature/SM_cliff_02.prefab", new Vector3(51.4f, SummitPlateauY, 65.5f), new Vector3(-0.76f, 0f, -0.65f), 0.72f,  12f, new Vector3(3.8f, 16.2f, 4.4f)),
                (DFE + "Nature/SM_cliff_01.prefab", new Vector3(48.6f, SummitPlateauY, 67.8f), new Vector3(-0.62f, 0f, -0.78f), 0.96f,  94f, new Vector3(3.6f, 16.4f, 4.5f)),
                (DFE + "Nature/SM_cliff_03.prefab", new Vector3(45.6f, SummitPlateauY, 69.3f), new Vector3(-0.22f, 0f, -0.97f), 0.84f, 182f, new Vector3(3.7f, 16.0f, 4.4f)),
                (DFE + "Nature/SM_cliff_01.prefab", new Vector3(42.5f, SummitPlateauY, 68.1f), new Vector3( 0.39f, 0f, -0.92f), 1.02f, 272f, new Vector3(3.5f, 16.3f, 4.5f)),
                (DFE + "Nature/SM_cliff_03.prefab", new Vector3(39.6f, SummitPlateauY, 66.8f), new Vector3( 0.39f, 0f, -0.92f), 0.68f,  88f, new Vector3(3.4f, 15.9f, 4.3f)),
                (DFE + "Nature/SM_cliff_02.prefab", new Vector3(36.9f, SummitPlateauY, 65.6f), new Vector3( 0.39f, 0f, -0.92f), 0.88f, 178f, new Vector3(3.2f, 16.1f, 4.4f))
            };

            for (int p = 0; p < leftBlockyPillars.Length; p++)
            {
                var spec = leftBlockyPillars[p];
                Vector3 inDir = spec.inwardDirXZ.normalized;
                Vector3 pillarOutN = -inDir;

                // 从岩壁外侧7.5m水平射向山体，锁定CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif真实外凸表面
                Vector3 surfacePt = spec.anchorXZ + pillarOutN * 2.35f;
                Vector3 rayOrigin = spec.anchorXZ + pillarOutN * 7.8f + new Vector3(0f, 5.2f, 0f);
                if (Physics.Raycast(rayOrigin, inDir, out RaycastHit wallHit, 12.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    surfacePt = new Vector3(wallHit.point.x, SummitPlateauY, wallHit.point.z);
                }
                Vector3 targetFront = surfacePt + pillarOutN * spec.outRelief;

                // 向岩壁后方采样真实青苔松林地形高度，把岩柱顶冠锁在草皮缘处，彻底消除平顶灰线与暗沟
                float th1 = EvaluateWorldHeight(spec.anchorXZ.x + inDir.x * 2.2f, spec.anchorXZ.z + inDir.z * 2.2f);
                float th2 = EvaluateWorldHeight(spec.anchorXZ.x + inDir.x * 3.8f, spec.anchorXZ.z + inDir.z * 3.8f);
                float forestTopY = Mathf.Clamp(Mathf.Max(th1, th2) + 0.05f, SummitPlateauY + 10.4f, SummitPlateauY + 11.55f);

                GameObject probe = PlaceAlignedPrefab(spec.prefab, seamGrp, Vector3.zero, Quaternion.identity, Vector3.one, 0f, false);
                Vector3 rawSz = new Vector3(10f, 12f, 10f);
                if (probe != null)
                {
                    if (TryComputeMeshWorldBounds(probe, out Bounds pb) && pb.size.x > 0.2f && pb.size.y > 0.2f && pb.size.z > 0.2f)
                    {
                        rawSz = pb.size;
                    }
                    UnityEngine.Object.DestroyImmediate(probe);
                }

                bool quarter = Mathf.Abs(Mathf.DeltaAngle(spec.yawOff, 90f)) < 45f || Mathf.Abs(Mathf.DeltaAngle(spec.yawOff, 270f)) < 45f;
                Vector3 scale = quarter
                    ? new Vector3(spec.targetDims.z / rawSz.x, spec.targetDims.y / rawSz.y, spec.targetDims.x / rawSz.z)
                    : new Vector3(spec.targetDims.x / rawSz.x, spec.targetDims.y / rawSz.y, spec.targetDims.z / rawSz.z);

                // 反向补偿SM_cliff自带的锥形后仰角（向前微倾11度使其正面呈陡直块状柱面，底部深埋不侵入道路，顶部完整覆盖水平岩檐）
                Quaternion rot = Quaternion.LookRotation(pillarOutN, Vector3.up)
                               * Quaternion.Euler(11.5f, 0f, (p % 2 == 0 ? 1.8f : -1.8f))
                               * Quaternion.Euler(0f, spec.yawOff, 0f);
                GameObject pillar = PlaceAlignedPrefab(
                    spec.prefab,
                    seamGrp,
                    targetFront - pillarOutN * (spec.targetDims.z * 0.45f) + new Vector3(0f, forestTopY - spec.targetDims.y * 0.5f, 0f),
                    rot,
                    scale,
                    0.0f,
                    true,
                    $"崖唇嵌合岩_B1左转角方案A竖向块岩柱_{p + 1}");
                if (pillar != null)
                {
                    foreach (MeshRenderer mr in pillar.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateMat;
                    }
                    if (TryComputeMeshWorldBounds(pillar, out Bounds b))
                    {
                        float shiftY = (forestTopY + 0.35f) - b.max.y;
                        pillar.transform.position += new Vector3(0f, shiftY, 0f);
                        // 按顶部岩檐区段（Y∈[forestTopY-3.6, forestTopY-0.4]）对齐外凸前缘，彻底包覆上方两条水平挤压横带
                        if (TryComputeUpperBandDirectionalMax(pillar, pillarOutN, forestTopY - 3.6f, forestTopY - 0.4f, out float crownProj, out _, out _))
                        {
                            Vector3 crownWant = surfacePt + pillarOutN * (spec.outRelief + 0.55f);
                            float wantProj = crownWant.x * pillarOutN.x + crownWant.z * pillarOutN.z;
                            pillar.transform.position += pillarOutN * (wantProj - crownProj);
                        }
                    }
                }
            }

            // 2. 深凹竖向地质断层岩槽（紧贴第6根块岩柱右侧与B1层理山壁交界凹口）：自松林草缘垂落苍劲主根束并向内收贴岩面，坡脚紧堆崩落棱角黑碎石
            Physics.SyncTransforms();
            Vector3 cleftAnchor = new Vector3(35.35f, SummitPlateauY, 64.75f);
            Vector3 cleftOutDir = new Vector3(-0.22f, 0f, 0.975f).normalized;
            if (Physics.Raycast(cleftAnchor + cleftOutDir * 7.5f + new Vector3(0f, 5.5f, 0f), -cleftOutDir, out RaycastHit cleftHit, 12.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                cleftAnchor = new Vector3(cleftHit.point.x, SummitPlateauY, cleftHit.point.z);
            }
            float cleftTopY = Mathf.Clamp(
                EvaluateWorldHeight(cleftAnchor.x + 0.6f, cleftAnchor.z - 2.4f),
                SummitPlateauY + 10.6f,
                SummitPlateauY + 11.48f);
            Vector3 cleftTopWorld = new Vector3(cleftAnchor.x, cleftTopY, cleftAnchor.z) - cleftOutDir * 0.25f;
            Quaternion cleftOutRot = Quaternion.LookRotation(cleftOutDir, Vector3.up);
            Vector3 cleftFootWorld = cleftAnchor + cleftOutDir * 0.45f;

            CreateOverRimDrapingTreeRoots(
                sanctuaryGrp,
                "B1左转角断层岩槽主垂落盘根网",
                "B1CornerFaultMainRoots",
                cleftTopWorld,
                cleftOutRot,
                dropHeight: cleftTopY - SummitPlateauY - 0.35f,
                lateralSpread: 3.25f,
                mainRootCount: 7,
                seed: 8913);

            PlaceAlignedPrefab(
                GY + "Trees/Prefabs/Prefab_Roots_3.prefab",
                seamGrp,
                cleftFootWorld + cleftOutDir * 0.35f + new Vector3(0f, 7.65f, 0f),
                cleftOutRot * Quaternion.Euler(14f, 0f, -8f),
                new Vector3(1.18f, 1.35f, 1.12f),
                0.0f,
                false);
            PlaceAlignedPrefab(
                GY + "Trees/Prefabs/Prefab_Roots_2.prefab",
                seamGrp,
                cleftFootWorld + cleftOutDir * 0.48f + new Vector3(-0.35f, 4.35f, -0.15f),
                cleftOutRot * Quaternion.Euler(8f, 18f, 10f),
                new Vector3(1.12f, 1.24f, 1.08f),
                0.0f,
                false);

            // 3. 断层沟底部紧靠B1左栏杆端头后外侧的三角形崩落棱角黑灰板岩碎石堆（严格退在C形路入广场通道内侧山脚）
            (Vector3 worldOffset, Vector3 dims, Vector3 rotDeg, int seed)[] faultToeTalus =
            {
                (new Vector3( 0.85f, 0.36f,  0.55f), new Vector3(1.55f, 0.98f, 1.28f), new Vector3( 14f,  28f, -12f), 51101),
                (new Vector3( 0.05f, 1.05f,  0.25f), new Vector3(1.75f, 1.26f, 1.38f), new Vector3(-18f,  64f,  15f), 51117),
                (new Vector3(-0.85f, 0.78f,  0.05f), new Vector3(1.48f, 1.08f, 1.24f), new Vector3( 22f, 118f,  -9f), 51133),
                (new Vector3( 0.35f, 0.22f,  1.10f), new Vector3(1.32f, 0.68f, 1.10f), new Vector3( -9f, 152f,  18f), 51149),
                (new Vector3(-1.55f, 0.58f, -0.15f), new Vector3(1.45f, 0.86f, 1.18f), new Vector3( 16f, 206f, -14f), 51163),
                (new Vector3(-2.35f, 1.24f, -0.45f), new Vector3(1.52f, 1.12f, 1.26f), new Vector3(-12f, 248f,  11f), 51179),
                (new Vector3( 1.55f, 0.18f,  0.95f), new Vector3(1.14f, 0.50f, 0.92f), new Vector3( 11f,  84f, -16f), 51197),
                (new Vector3(-0.65f, 0.22f,  0.88f), new Vector3(1.08f, 0.46f, 0.88f), new Vector3(-14f, 302f,   8f), 51211),
                (new Vector3(-1.75f, 0.34f,  0.65f), new Vector3(1.20f, 0.54f, 0.98f), new Vector3( 19f,  42f, -11f), 51229)
            };

            for (int t = 0; t < faultToeTalus.Length; t++)
            {
                var ts = faultToeTalus[t];
                Vector3 tp = cleftFootWorld + ts.worldOffset;
                GameObject rock = CreateAngularFacetedCragBoulder(
                    seamGrp,
                    $"崖唇嵌合岩_B1断层坡脚崩落棱角乱石_{t + 1}",
                    $"B1FaultTalus_{t}",
                    tp,
                    Quaternion.Euler(ts.rotDeg),
                    ts.dims,
                    ts.seed,
                    allowTopMoss: false);
                if (rock != null)
                {
                    foreach (MeshRenderer mr in rock.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateMat;
                    }
                }
            }
        }

        // =========================================================================
        // 二、石像战斗场地（1:1 对齐视角 3 唯一标准及全部四视角概念图）
        // =========================================================================

        /// <summary>
        /// 构建石像战斗场地右侧竖向岩壁嵌入式“三跨哥特尖拱盲龛群与参差残损砖砌山花”三维网格（含内凹条石盲墙、三层凸出尖拱石券、双束柱墩及顶部阶梯状崩裂残砖）。
        /// </summary>
        private static GameObject CreateGolemTripleBlindArchFacade(
            Transform parent,
            string objName,
            Vector3 wallCenterAtFloor,
            Quaternion faceArenaRot)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_Golem_TripleBlindArchFacade";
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

            void BuildBlindArch(float cx, float clearW, float springH, float archRise)
            {
                float hw = clearW * 0.5f;
                // 拱洞内部后退0.42m的错缝条石盲壁（逐层条石凸凹，告别光滑平板！）
                int brickRows = Mathf.RoundToInt((springH + archRise) / 0.34f);
                for (int r = 0; r < brickRows; r++)
                {
                    float ry = (r + 0.5f) * 0.34f;
                    float rowMaxHalfW = hw + 0.08f;
                    if (ry > springH)
                    {
                        float ny = Mathf.Clamp01((ry - springH) / archRise);
                        rowMaxHalfW = hw * Mathf.Max(0.12f, 1f - ny * ny * 0.85f);
                    }
                    int colsInRow = Mathf.Max(1, Mathf.RoundToInt((rowMaxHalfW * 2f) / 0.68f));
                    for (int c = 0; c < colsInRow; c++)
                    {
                        float bx0 = Mathf.Lerp(-rowMaxHalfW, rowMaxHalfW, c / (float)colsInRow) + 0.01f;
                        float bx1 = Mathf.Lerp(-rowMaxHalfW, rowMaxHalfW, (c + 1) / (float)colsInRow) - 0.01f;
                        float zJit = (StrataHash01(r * 31 + c * 17 + Mathf.RoundToInt(cx * 10)) - 0.5f) * 0.035f;
                        AppendOrientedStoneBox(verts, norms, uvs, tris,
                            new Vector3(cx + (bx0 + bx1) * 0.5f, ry, -0.44f + zJit),
                            Quaternion.identity,
                            new Vector3(bx1 - bx0, 0.32f, 0.52f), 0.34f);
                    }
                }

                // 两侧多层退阶哥特门框柱与柱头线脚
                for (int side = -1; side <= 1; side += 2)
                {
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(cx + side * (hw + 0.14f), springH * 0.5f, -0.08f), Quaternion.identity, new Vector3(0.28f, springH, 0.56f), 0.32f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(cx + side * (hw + 0.34f), springH * 0.5f, 0.06f), Quaternion.identity, new Vector3(0.32f, springH, 0.72f), 0.32f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(cx + side * (hw + 0.25f), springH + 0.08f, 0.10f), Quaternion.identity, new Vector3(0.66f, 0.20f, 0.84f), 0.32f);
                }

                // 三层阶梯凸出哥特尖拱石券环（Triple-Molded Pointed Archivolt）
                const int segs = 16;
                for (int i = 0; i < segs; i++)
                {
                    float u0 = Mathf.Lerp(-1f, 1f, i / (float)segs);
                    float u1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)segs);

                    Vector2 Pt(float u, float rAdd, float hAdd)
                    {
                        float au = Mathf.Abs(u);
                        float maxP = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                        float ny = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (au + 0.25f) * (au + 0.25f))) / maxP);
                        return new Vector2(cx + u * (hw + rAdd), springH + (archRise + hAdd) * ny);
                    }

                    Vector2 a = Pt(u0, 0.14f, 0.12f);
                    Vector2 b = Pt(u1, 0.14f, 0.12f);
                    Vector2 m = (a + b) * 0.5f;
                    float len = Vector2.Distance(a, b) + 0.04f;
                    float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;

                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(m.x, m.y, -0.06f), Quaternion.Euler(0f, 0f, ang), new Vector3(len, 0.24f, 0.58f), 0.32f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(m.x, m.y + 0.20f, 0.08f), Quaternion.Euler(0f, 0f, ang), new Vector3(len + 0.05f, 0.22f, 0.76f), 0.32f);
                    AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(m.x, m.y + 0.38f, 0.15f), Quaternion.Euler(0f, 0f, ang), new Vector3(len + 0.08f, 0.16f, 0.86f), 0.32f);
                }
            }

            // 中央高挑主尖拱盲龛（高6.35m）+ 左右略低对称尖拱盲龛（高4.85m）
            BuildBlindArch(0f, 2.75f, 3.65f, 2.25f);
            BuildBlindArch(-3.95f, 2.15f, 2.85f, 1.65f);
            BuildBlindArch(+3.95f, 2.15f, 2.85f, 1.65f);

            // 中跨与侧跨之间的两座方形雕花束柱墩（高5.35m，带柱础与柱冠线脚，1:1对应图3！）
            foreach (float px in new[] { -2.18f, +2.18f })
            {
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(px, 0.28f, 0.22f), Quaternion.identity, new Vector3(0.84f, 0.56f, 0.96f), 0.32f);
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(px, 2.65f, 0.18f), Quaternion.identity, new Vector3(0.66f, 4.45f, 0.82f), 0.32f);
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(px, 2.85f, 0.20f), Quaternion.identity, new Vector3(0.78f, 0.22f, 0.90f), 0.32f);
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(px, 5.02f, 0.22f), Quaternion.identity, new Vector3(0.84f, 0.32f, 0.96f), 0.32f);
            }

            // 中央尖拱上方参差阶梯状崩裂残砖山花（逐皮砌筑，绝非光滑三角板，1:1复刻图3与图2中央拱顶残砖垛！）
            for (int row = 0; row < 9; row++)
            {
                float ry = 4.65f + row * 0.34f;
                float halfSpan = Mathf.Max(0.35f, 2.45f - row * 0.27f);
                int bCount = Mathf.Max(1, Mathf.RoundToInt((halfSpan * 2f) / 0.64f));
                for (int b = 0; b < bCount; b++)
                {
                    float bx = Mathf.Lerp(-halfSpan + 0.28f, halfSpan - 0.28f, bCount == 1 ? 0.5f : b / (float)(bCount - 1));
                    // 拱洞内部区域不填砖，仅在尖拱外轮廓以上砌筑残砖山花
                    float archClearY = 3.65f + 2.55f * Mathf.Clamp01(1f - Mathf.Abs(bx) / 1.65f);
                    if (ry < archClearY)
                    {
                        continue;
                    }
                    AppendOrientedStoneBox(verts, norms, uvs, tris,
                        new Vector3(bx + (row % 2) * 0.12f, ry, -0.02f),
                        Quaternion.identity,
                        new Vector3(0.60f, 0.31f, 0.72f), 0.34f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = wallCenterAtFloor;
            go.transform.rotation = faceArenaRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateGothicAshlarStoneMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>生成石像右壁脚下半埋于碎石中的三维弧形断石拱圈残段网格（1:1还原视角3左下近景与远端两道半圆断拱圈！）。</summary>
        private static GameObject CreateBrokenStoneArchRingFragment(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 worldPos,
            Quaternion worldRot,
            float radius = 1.45f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_BrokenArch_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_BrokenArch_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int segs = 10;
            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.Lerp(12f, 152f, i / (float)segs) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(12f, 152f, (i + 1) / (float)segs) * Mathf.Deg2Rad;
                Vector2 p0 = new Vector2(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius);
                Vector2 p1 = new Vector2(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius);
                Vector2 mid = (p0 + p1) * 0.5f;
                float len = Vector2.Distance(p0, p1) - 0.015f;
                float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(mid.x, mid.y, 0f), Quaternion.Euler(0f, 0f, ang), new Vector3(len, 0.28f, 0.42f), 0.35f);
                AppendOrientedStoneBox(verts, norms, uvs, tris, new Vector3(mid.x * 1.08f, mid.y * 1.08f, 0f), Quaternion.Euler(0f, 0f, ang), new Vector3(len + 0.02f, 0.16f, 0.52f), 0.35f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateGothicAshlarStoneMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建石像战斗场地1:1核心地面双子网格（全部采用真实三维倒角碎裂深灰石板、48/56块凸起同心双石圈与积水环槽、外扩弧形石砖护栏入口5级石阶、5段沿崖弧形残断砖墙、3级后方宝箱台+雕花石座+右侧7级窄石阶！）。
        /// </summary>
        private static GameObject CreateRefinedGolemArenaMesh(
            Transform parent,
            string objName,
            Vector3 arenaCenterWorld,
            Vector3 fwdToChestXZ)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_GolemArena_1to1_ChiseledCourt";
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

            // 本地坐标系：+Z = fwdToChestXZ（朝后方宝箱），-Z = 朝入口石阶，-X = 朝左侧万丈深渊（图3右侧），+X = 朝右侧三盲龛岩壁（图3左侧）
            float EvalOuterRadius(float ang)
            {
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                float rx = cx < 0f ? 9.65f : 8.35f;
                float rz = cz > 0f ? 11.55f : 10.85f;
                float ellip = 1f / Mathf.Sqrt((cx * cx) / (rx * rx) + (cz * cz) / (rz * rz));
                return Mathf.Max(7.35f, ellip);
            }

            // 1. 底层全封闭深暗潮湿石缝圆盘与2.6m厚悬崖外垂石裙（Submesh 0 泥缝底 + Submesh 1 悬崖外挑檐压顶圈）
            const int rimSegs = 72;
            for (int i = 0; i < rimSegs; i++)
            {
                float a0 = (i / (float)rimSegs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)rimSegs) * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                float ro0 = EvalOuterRadius(a0);
                float ro1 = EvalOuterRadius(a1);

                // 内盘泥缝底（r=0..6.86m, y=-0.20m）
                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    Vector3.zero + Vector3.up * -0.205f,
                    new Vector3(d0.x * 6.88f, -0.205f, d0.y * 6.88f),
                    new Vector3(d1.x * 6.88f, -0.205f, d1.y * 6.88f),
                    Vector3.zero + Vector3.up * -0.205f,
                    Vector2.zero, d0 * 2f, d1 * 2f, Vector2.zero, Vector3.up);

                // 外坪泥缝底（r=6.82..ro, y=-0.04m）
                Vector3 q00 = new Vector3(d0.x * 6.82f, -0.042f, d0.y * 6.82f);
                Vector3 q10 = new Vector3(d1.x * 6.82f, -0.042f, d1.y * 6.82f);
                Vector3 q11 = new Vector3(d1.x * ro1, -0.042f, d1.y * ro1);
                Vector3 q01 = new Vector3(d0.x * ro0, -0.042f, d0.y * ro0);
                AppendQuadOutward(verts, norms, uvs, trisMortar, q00, q01, q11, q10, d0 * 2f, d0 * 3f, d1 * 3f, d1 * 2f, Vector3.up);

                // 悬崖外缘连续弧形条石檐口与2.6m下垂石壁裙边（Submesh 1）
                Vector3 outDir = new Vector3((d0.x + d1.x) * 0.5f, 0f, (d0.y + d1.y) * 0.5f).normalized;
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(d0.x * (ro0 - 0.52f), 0f, d0.y * (ro0 - 0.52f)),
                    new Vector3(d0.x * (ro0 + 0.08f), 0f, d0.y * (ro0 + 0.08f)),
                    new Vector3(d1.x * (ro1 + 0.08f), 0f, d1.y * (ro1 + 0.08f)),
                    new Vector3(d1.x * (ro1 - 0.52f), 0f, d1.y * (ro1 - 0.52f)),
                    -0.38f, 0.03f, 0.024f, 9100 + i, 0.34f);

                AppendQuadOutward(verts, norms, uvs, trisStone,
                    new Vector3(d0.x * ro0, -2.65f, d0.y * ro0),
                    new Vector3(d1.x * ro1, -2.65f, d1.y * ro1),
                    new Vector3(d1.x * ro1, -0.02f, d1.y * ro1),
                    new Vector3(d0.x * ro0, -0.02f, d0.y * ro0),
                    new Vector2(i * 0.3f, 0f), new Vector2((i + 1) * 0.3f, 0f), new Vector2((i + 1) * 0.3f, 0.8f), new Vector2(i * 0.3f, 0.8f),
                    outDir);
            }

            // 2. 中央直径13.7m双圈下沉同心石环与内圆盘有机多边形碎裂古石板：
            // (a) 内圆盘采用11x11扰动不规则石砌网格并严密收边于r=4.76m（彻底根除几何扇形披萨水坑切块，使中央3处浅雨水洼呈天然曲折石缝岸线！）
            const int innerGridN = 11;
            const float innerSpan = 4.95f;
            var lattice = new Vector2[innerGridN + 1, innerGridN + 1];
            for (int ix = 0; ix <= innerGridN; ix++)
            {
                for (int iz = 0; iz <= innerGridN; iz++)
                {
                    float bx = Mathf.Lerp(-innerSpan, innerSpan, ix / (float)innerGridN);
                    float bz = Mathf.Lerp(-innerSpan, innerSpan, iz / (float)innerGridN);
                    int vSeed = 9210 + ix * 43 + iz * 97;
                    Vector2 p = new Vector2(
                        bx + (StrataHash01(vSeed) - 0.5f) * 0.42f,
                        bz + (StrataHash01(vSeed + 5) - 0.5f) * 0.42f);
                    if (p.magnitude > 4.76f)
                    {
                        p = p.normalized * 4.76f;
                    }
                    lattice[ix, iz] = p;
                }
            }
            for (int ix = 0; ix < innerGridN; ix++)
            {
                for (int iz = 0; iz < innerGridN; iz++)
                {
                    Vector2 p00 = lattice[ix, iz];
                    Vector2 p01 = lattice[ix, iz + 1];
                    Vector2 p11 = lattice[ix + 1, iz + 1];
                    Vector2 p10 = lattice[ix + 1, iz];
                    float area2 = Mathf.Abs((p01.x - p00.x) * (p10.y - p00.y) - (p01.y - p00.y) * (p10.x - p00.x))
                                + Mathf.Abs((p11.x - p01.x) * (p10.y - p01.y) - (p11.y - p01.y) * (p10.x - p01.x));
                    if (area2 < 0.16f)
                    {
                        continue;
                    }
                    Vector2 midXZ = (p00 + p01 + p11 + p10) * 0.25f;
                    if (midXZ.magnitude > 4.62f)
                    {
                        continue;
                    }
                    int hSeed = 9300 + ix * 71 + iz * 29;
                    float dP1 = Vector2.Distance(midXZ, new Vector2(-1.15f, 0.45f)) / 1.65f;
                    float dP2 = Vector2.Distance(midXZ, new Vector2(1.85f, -1.55f)) / 1.40f;
                    float dP3 = Vector2.Distance(midXZ, new Vector2(-2.15f, -2.05f)) / 1.25f;
                    float basin = Mathf.Max(Smoothstep(1.15f, 0.22f, dP1), Mathf.Max(Smoothstep(1.15f, 0.22f, dP2), Smoothstep(1.15f, 0.22f, dP3)));
                    if (basin > 0.72f && StrataHash01(hSeed + 11) > 0.45f)
                    {
                        continue;
                    }
                    float topY = Mathf.Lerp(-0.146f, -0.196f, basin) + (StrataHash01(hSeed) - 0.5f) * 0.018f;
                    Vector2 c00 = Vector2.Lerp(p00, midXZ, 0.06f);
                    Vector2 c01 = Vector2.Lerp(p01, midXZ, 0.06f);
                    Vector2 c11 = Vector2.Lerp(p11, midXZ, 0.06f);
                    Vector2 c10 = Vector2.Lerp(p10, midXZ, 0.06f);
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(c00.x, 0f, c00.y),
                        new Vector3(c01.x, 0f, c01.y),
                        new Vector3(c11.x, 0f, c11.y),
                        new Vector3(c10.x, 0f, c10.y),
                        -0.21f, topY, 0.026f, hSeed, 0.36f);
                }
            }

            // (b) 第一道高凸雕凿同心石圈（r=4.82..5.40m, 高程-0.015m，高出内圆盘15cm，48块厚重楔形护圈石！）
            const int innerCurbBlocks = 48;
            for (int c = 0; c < innerCurbBlocks; c++)
            {
                float a0 = (c / (float)innerCurbBlocks) * Mathf.PI * 2f + 0.006f;
                float a1 = ((c + 1) / (float)innerCurbBlocks) * Mathf.PI * 2f - 0.006f;
                int hSeed = 9500 + c * 13;
                float topY = -0.015f + (StrataHash01(hSeed) - 0.5f) * 0.014f;
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(Mathf.Cos(a0) * 4.82f, 0f, Mathf.Sin(a0) * 4.82f),
                    new Vector3(Mathf.Cos(a0) * 5.40f, 0f, Mathf.Sin(a0) * 5.40f),
                    new Vector3(Mathf.Cos(a1) * 5.40f, 0f, Mathf.Sin(a1) * 5.40f),
                    new Vector3(Mathf.Cos(a1) * 4.82f, 0f, Mathf.Sin(a1) * 4.82f),
                    -0.21f, topY, 0.032f, hSeed, 0.36f);
            }

            // (c) 积水环槽底部碎裂石板（r=5.44..6.24m，交替露出水面与潜入积水，1:1还原四图同心环槽浅水！）
            const int moatSegs = 44;
            for (int m = 0; m < moatSegs; m++)
            {
                float a0 = (m / (float)moatSegs) * Mathf.PI * 2f + 0.01f;
                float a1 = ((m + 1) / (float)moatSegs) * Mathf.PI * 2f - 0.01f;
                int hSeed = 9600 + m * 17;
                bool submerged = Mathf.Sin(a0 * 2.5f + 0.8f) > -0.15f;
                float topY = submerged ? -0.188f : -0.138f;
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(Mathf.Cos(a0) * 5.44f, 0f, Mathf.Sin(a0) * 5.44f),
                    new Vector3(Mathf.Cos(a0) * 6.24f, 0f, Mathf.Sin(a0) * 6.24f),
                    new Vector3(Mathf.Cos(a1) * 6.24f, 0f, Mathf.Sin(a1) * 6.24f),
                    new Vector3(Mathf.Cos(a1) * 5.44f, 0f, Mathf.Sin(a1) * 5.44f),
                    -0.21f, topY, 0.025f, hSeed, 0.36f);
            }

            // (d) 第二道外圈高凸雕凿同心石圈（r=6.28..6.88m, 高程+0.045m，56块厚重楔形石！）
            const int outerCurbBlocks = 56;
            for (int c = 0; c < outerCurbBlocks; c++)
            {
                float a0 = (c / (float)outerCurbBlocks) * Mathf.PI * 2f + 0.005f;
                float a1 = ((c + 1) / (float)outerCurbBlocks) * Mathf.PI * 2f - 0.005f;
                int hSeed = 9700 + c * 11;
                float topY = 0.045f + (StrataHash01(hSeed) - 0.5f) * 0.014f;
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(Mathf.Cos(a0) * 6.28f, 0f, Mathf.Sin(a0) * 6.28f),
                    new Vector3(Mathf.Cos(a0) * 6.88f, 0f, Mathf.Sin(a0) * 6.88f),
                    new Vector3(Mathf.Cos(a1) * 6.88f, 0f, Mathf.Sin(a1) * 6.88f),
                    new Vector3(Mathf.Cos(a1) * 6.28f, 0f, Mathf.Sin(a1) * 6.28f),
                    -0.21f, topY, 0.032f, hSeed, 0.36f);
            }

            // 3. 外圈半圆形临渊石坪全部密铺3圈放射错缝三维雕凿碎裂古石板（r=6.92..EvalOuterRadius-0.52m，彻底消灭光滑贴图地面与棕绿青苔方块！）
            int[] courtRingSegs = { 48, 56, 60 };
            for (int cr = 0; cr < courtRingSegs.Length; cr++)
            {
                int sc = courtRingSegs[cr];
                float angOff = (cr % 2) * (Mathf.PI / sc);
                for (int s = 0; s < sc; s++)
                {
                    float a0 = angOff + (s / (float)sc) * Mathf.PI * 2f + 0.008f;
                    float a1 = angOff + ((s + 1) / (float)sc) * Mathf.PI * 2f - 0.008f;
                    float aMid = (a0 + a1) * 0.5f;
                    float maxR = EvalOuterRadius(aMid) - 0.48f;
                    float r0 = Mathf.Lerp(6.92f, maxR, cr / (float)courtRingSegs.Length) + 0.02f;
                    float r1 = Mathf.Lerp(6.92f, maxR, (cr + 1) / (float)courtRingSegs.Length) - 0.02f;
                    if (r1 <= r0 + 0.18f)
                    {
                        continue;
                    }
                    int hSeed = 9800 + cr * 83 + s * 23;
                    float jit0 = (StrataHash01(hSeed + 1) - 0.5f) * 0.10f;
                    float jit1 = (StrataHash01(hSeed + 5) - 0.5f) * 0.10f;
                    float topY = 0.018f + (StrataHash01(hSeed + 9) - 0.5f) * 0.026f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(Mathf.Cos(a0) * (r0 + jit0), 0f, Mathf.Sin(a0) * (r0 + jit0)),
                        new Vector3(Mathf.Cos(a0) * (r1 + jit1), 0f, Mathf.Sin(a0) * (r1 + jit1)),
                        new Vector3(Mathf.Cos(a1) * (r1 - jit0), 0f, Mathf.Sin(a1) * (r1 - jit0)),
                        new Vector3(Mathf.Cos(a1) * (r0 - jit1), 0f, Mathf.Sin(a1) * (r0 - jit1)),
                        -0.045f, topY, 0.028f, hSeed, 0.36f);
                }
            }

            // 4. 入口5级雕凿宽石阶（z=-10.65..-8.05，自+0.62m降至0.0m）与向左右弧形外撇的阶梯状残砖护墙（1:1对应视角1与视角2前景弧形砖石护栏！）
            for (int es = 0; es < 5; es++)
            {
                float z0 = Mathf.Lerp(-10.65f, -8.05f, es / 5f);
                float z1 = Mathf.Lerp(-10.65f, -8.05f, (es + 1) / 5f) - 0.02f;
                float yt = (5 - es) * (0.62f / 5f);
                for (int eb = 0; eb < 5; eb++)
                {
                    float x0 = Mathf.Lerp(-2.65f, 2.65f, eb / 5f) + 0.012f;
                    float x1 = Mathf.Lerp(-2.65f, 2.65f, (eb + 1) / 5f) - 0.012f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1),
                        new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0),
                        -0.45f, yt, 0.022f, 8100 + es * 11 + eb, 0.35f);
                }
            }
            // 入口左侧弧形外撇残砖护墙（自楼梯口x=-2.85, z=-10.8流畅弯入悬崖边x=-7.8, z=-6.2！）
            var leftFlarePts = new Vector3[9];
            for (int f = 0; f < leftFlarePts.Length; f++)
            {
                float t = f / (float)(leftFlarePts.Length - 1);
                float fx = Mathf.Lerp(-2.85f, -8.25f, Smoothstep(0f, 1f, t));
                float fz = Mathf.Lerp(-10.85f, -5.65f, t * t * (3f - 2f * t));
                float fy = Mathf.Lerp(0.62f, 0.03f, Mathf.Clamp01(t * 1.45f));
                leftFlarePts[f] = new Vector3(fx, fy, fz);
            }
            AppendCoursedBrokenBrickParapet(verts, norms, uvs, trisStone, leftFlarePts, 0.52f, maxCourses: 5, courseHeight: 0.21f, seed: 8201);

            // 入口右侧弧形外撇残砖护墙（自楼梯口x=+2.85, z=-10.8弯向右侧断柱）
            var rightFlarePts = new Vector3[6];
            for (int f = 0; f < rightFlarePts.Length; f++)
            {
                float t = f / (float)(rightFlarePts.Length - 1);
                rightFlarePts[f] = new Vector3(Mathf.Lerp(2.85f, 5.45f, t), Mathf.Lerp(0.62f, 0.03f, Mathf.Clamp01(t * 1.6f)), Mathf.Lerp(-10.85f, -7.85f, t));
            }
            AppendCoursedBrokenBrickParapet(verts, norms, uvs, trisStone, rightFlarePts, 0.52f, maxCourses: 4, courseHeight: 0.21f, seed: 8202);

            // 5. 左侧半圆悬崖边缘（local -X 半圆）5段沿弧线砌筑的阶梯残断条石矮护墙（1:1对应四张概念图悬崖边弧形残断砖墙！）
            (float degStart, float degEnd, int courses)[] brinkArcs =
            {
                (152f, 172f, 4),
                (180f, 198f, 4),
                (206f, 224f, 5),
                (232f, 248f, 4)
            };
            for (int ba = 0; ba < brinkArcs.Length; ba++)
            {
                var spec = brinkArcs[ba];
                var arcPts = new Vector3[7];
                for (int k = 0; k < arcPts.Length; k++)
                {
                    float a = Mathf.Lerp(spec.degStart, spec.degEnd, k / (float)(arcPts.Length - 1)) * Mathf.Deg2Rad;
                    float r = EvalOuterRadius(a) - 0.26f;
                    arcPts[k] = new Vector3(Mathf.Cos(a) * r, 0.03f, Mathf.Sin(a) * r);
                }
                AppendCoursedBrokenBrickParapet(verts, norms, uvs, trisStone, arcPts, 0.48f, spec.courses, 0.20f, 8300 + ba * 19);
            }

            // 6. 后方（+Z端）3级雕凿宝箱石台（local X=-4.95..+1.15, Z=+8.15..+11.85, 高+0.58m）+ 哥特浮雕凹龛平顶宝箱石座 + 右侧7级窄石阶！
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.90f, -0.82f, 10.05f), Quaternion.identity, new Vector3(6.15f, 2.78f, 3.80f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.90f, 0.50f, 10.05f), Quaternion.identity, new Vector3(6.35f, 0.16f, 3.96f));
            for (int tx = 0; tx < 5; tx++)
            {
                for (int tz = 0; tz < 3; tz++)
                {
                    float bx0 = Mathf.Lerp(-4.88f, 1.08f, tx / 5f) + 0.015f;
                    float bx1 = Mathf.Lerp(-4.88f, 1.08f, (tx + 1) / 5f) - 0.015f;
                    float bz0 = Mathf.Lerp(8.20f, 11.78f, tz / 3f) + 0.015f;
                    float bz1 = Mathf.Lerp(8.20f, 11.78f, (tz + 1) / 3f) - 0.015f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(bx0, 0f, bz0), new Vector3(bx0, 0f, bz1),
                        new Vector3(bx1, 0f, bz1), new Vector3(bx1, 0f, bz0),
                        0.54f, 0.59f, 0.022f, 8500 + tx * 7 + tz, 0.35f);
                }
            }
            for (int ds = 0; ds < 3; ds++)
            {
                float z0 = 7.05f + ds * 0.38f;
                float z1 = 7.05f + (ds + 1) * 0.38f - 0.015f;
                float yt = (ds + 1) * (0.58f / 3f);
                for (int db = 0; db < 5; db++)
                {
                    float x0 = Mathf.Lerp(-4.65f, 1.05f, db / 5f) + 0.012f;
                    float x1 = Mathf.Lerp(-4.65f, 1.05f, (db + 1) / 5f) - 0.012f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                        new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1),
                        new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0),
                        -0.15f, yt, 0.02f, 8600 + ds * 9 + db, 0.35f);
                }
            }

            // 精致雕花凹壁龛平顶宝箱石座（中心x=-1.85, z=+9.55，顶高+1.30m）及左右十字架三阶方柱础！
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.85f, 0.66f, 9.55f), Quaternion.identity, new Vector3(2.26f, 0.16f, 1.46f));
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.85f, 0.94f, 9.55f), Quaternion.identity, new Vector3(1.92f, 0.44f, 1.16f));
            for (int np = -1; np <= 1; np++)
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.85f + np * 0.62f, 0.94f, 8.94f), Quaternion.identity, new Vector3(0.14f, 0.44f, 0.10f));
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.85f + np * 0.62f, 0.94f, 10.16f), Quaternion.identity, new Vector3(0.14f, 0.44f, 0.10f));
            }
            AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(-1.85f, 1.23f, 9.55f), Quaternion.identity, new Vector3(2.22f, 0.15f, 1.42f));

            foreach (float crossX in new[] { -3.85f, +0.15f })
            {
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(crossX, 0.66f, 9.25f), Quaternion.identity, new Vector3(0.96f, 0.16f, 0.96f));
                AppendOrientedStoneBox(verts, norms, uvs, trisStone, new Vector3(crossX, 0.82f, 9.25f), Quaternion.identity, new Vector3(0.72f, 0.18f, 0.72f));
            }

            // 紧贴右十字架右侧（local X=+1.18..+3.18, Z=+7.25..+10.85）的7级窄雕凿石阶（通往后方多级棱角黑岩丘，彻底移除丑陋方形白盒！）
            for (int ns = 0; ns < 7; ns++)
            {
                float z0 = 7.25f + ns * 0.51f;
                float z1 = 7.25f + (ns + 1) * 0.51f - 0.015f;
                float yt = (ns + 1) * (2.15f / 7f);
                AppendBeveledQuadSlab(verts, norms, uvs, trisStone,
                    new Vector3(1.18f, 0f, z0), new Vector3(1.18f, 0f, z1),
                    new Vector3(3.18f, 0f, z1), new Vector3(3.18f, 0f, z0),
                    -0.5f, yt, 0.022f, 8700 + ns, 0.35f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisMortar, 0);
            mesh.SetTriangles(trisStone, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Quaternion rot = Quaternion.LookRotation(new Vector3(fwdToChestXZ.x, 0f, fwdToChestXZ.z).normalized, Vector3.up);
            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = arenaCenterWorld;
            rootGo.transform.rotation = rot;

            rootGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            rootGo.AddComponent<MeshRenderer>().sharedMaterials = new[] { GetOrCreateDarkCreviceMortarMaterial(), GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false) };
            rootGo.AddComponent<MeshCollider>().sharedMesh = mesh;

            // 入口5级石阶平顺行走斜坡碰撞体
            var entryRamp = new GameObject("石像入口5级石阶平顺行走斜坡");
            entryRamp.transform.SetParent(rootGo.transform, false);
            entryRamp.transform.localPosition = new Vector3(0f, 0.28f, -9.35f);
            entryRamp.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(0.62f, 2.60f) * Mathf.Rad2Deg, 0f, 0f);
            entryRamp.AddComponent<BoxCollider>().size = new Vector3(5.2f, 0.14f, 2.95f);

            return rootGo;
        }

        /// <summary>
        /// 完整组装1:1高细节石像战斗场地、真竖向棱柱玄武岩绝壁、对岸云海孤峰松台、三盲龛残砖山花立面、双圈雕凿碎石板水洼圆台与多级枯树黑岩台。
        /// </summary>
        private static void BuildRefinedBlock3GolemArena(Transform root, Transform rockGrp, Transform enemyRoot)
        {
            BuildSCanyonVariantAMessyGraveyardRoad(root);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(14.2f, 3.2f, -13.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 1.25f, 0.1f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(6.8f, 3.0f, -13.2f), Quaternion.Euler(0f, 80f, 0f), Vector3.one * 1.18f, 0.1f, false);

            var arena = CreateChildGroup(root, "石像战斗场地_1比1高精度三维雕凿实装");
            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Vector3 fwdAx = new Vector3(-0.50f, 0f, -0.8660254f);
            Vector3 leftAbyssAx = new Vector3(0.8660254f, 0f, -0.50f);
            Quaternion arenaRot = Quaternion.LookRotation(fwdAx, Vector3.up);
            Quaternion faceEntranceRot = Quaternion.LookRotation(-fwdAx, Vector3.up);
            Quaternion faceArenaFromRightWall = Quaternion.LookRotation(leftAbyssAx, Vector3.up);
            Vector3 LocalToWorld(float lx, float ly, float lz) => gCenter + arenaRot * new Vector3(lx, ly, lz);

            // 1. 全3D雕凿碎裂古石板半圆场地、凸起双同心石圈、弧形外撇砖护栏与雕花宝箱座（入口阶顶直接与S形山道三维石板衔接，不再重复叠铺悬空预制体地砖组）
            CreateRefinedGolemArenaMesh(arena, "石像全3D雕凿碎裂古石板双圈圆台_视角3标准", gCenter, fwdAx);

            // 双圈内圆盘与积水环槽的阴云镜面浅雨水层（精准设在y=-2.370m，仅在低洼石块缺口与环槽内形成镜面浅水洼，保留约76%凸起干裂黑灰石板！）
            CreateOrganicShallowWaterSheet(
                arena,
                "石像双圈圆盘与环槽镜面浅雨水洼",
                "GolemArena_1to1_RingWater",
                gCenter,
                arenaRot,
                new Vector2(13.2f, 13.2f),
                -2.370f,
                seed: 8429,
                fillBias: 0.34f);

            // 2. 右侧岩壁（local +X，视角3左侧）：一体式三跨哥特尖拱盲龛与参差残砖山花 + 前后断方柱、半埋三维弧形断石拱圈与散落石块！
            CreateGolemTripleBlindArchFacade(arena, "石像右壁三跨哥特尖拱盲龛与残砖山花_视角3", LocalToWorld(7.15f, 0.0f, 0.35f), faceArenaFromRightWall);
            CreateWarmPointLight(arena, "石像场地阴云天穹柔和漫射补光", LocalToWorld(-1.0f, 9.5f, 0.0f), 26.0f, 1.35f, new Color(0.76f, 0.83f, 0.92f));

            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", arena, LocalToWorld(5.65f, 0.0f, 5.55f), faceEntranceRot, 2.35f, 0.92f, 0.04f, true, "石像右壁近宝箱端断方石柱_图3");
            CreateBrokenStoneArchRingFragment(arena, "石像右壁近宝箱端半埋弧形断石拱圈_图3", "GolemFrontArchRing", LocalToWorld(6.25f, -0.18f, 4.55f), faceArenaFromRightWall * Quaternion.Euler(14f, 18f, -24f), 1.48f);

            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", arena, LocalToWorld(5.85f, 0.0f, -5.85f), faceEntranceRot, 1.98f, 0.90f, 0.04f, true, "石像右壁近入口端断方石柱_图3");
            CreateBrokenStoneArchRingFragment(arena, "石像右壁近入口端半埋弧形断石拱圈_图3", "GolemBackArchRing", LocalToWorld(6.30f, -0.22f, -4.65f), faceArenaFromRightWall * Quaternion.Euler(-12f, -16f, 28f), 1.42f);

            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", arena, LocalToWorld(6.55f, 0.02f, 4.95f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.95f, 0.04f);
            PlaceAlignedPrefab(GE + "SM_Debris_02a.prefab", arena, LocalToWorld(6.45f, 0.02f, -4.95f), Quaternion.Euler(0f, 145f, 0f), Vector3.one * 0.92f, 0.04f);
            PlaceAlignedPrefab(GE + "SM_Chunk_01a.prefab", arena, LocalToWorld(6.15f, 0.03f, 2.85f), Quaternion.Euler(8f, 75f, -6f), Vector3.one * 0.82f, 0.06f);
            PlaceAlignedPrefab(GE + "SM_Chunk_03a.prefab", arena, LocalToWorld(6.20f, 0.03f, -2.95f), Quaternion.Euler(-6f, 195f, 8f), Vector3.one * 0.80f, 0.06f);

            // 3. 左侧弧形临渊边缘（local -X）：5座直立圆拱顶风化古墓碑 + 3块硬边多面体棱角护崖黑岩（1:1对应四视角！）
            float[] graveDegs = { 142f, 168f, 194f, 220f, 242f };
            string[] headstones = { GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab", GE + "SM_Grave_02a.prefab", GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab" };
            for (int g = 0; g < graveDegs.Length; g++)
            {
                float rad = graveDegs[g] * Mathf.Deg2Rad;
                Vector3 gp = LocalToWorld(Mathf.Cos(rad) * 8.65f, 0.03f, Mathf.Sin(rad) * 9.55f);
                Quaternion gr = Quaternion.LookRotation(LocalToWorld(0f, 0.03f, 0f) - gp, Vector3.up) * Quaternion.Euler((g % 2 == 0 ? 4f : -3f), (g - 2) * 6f, 0f);
                PlaceAlignedPrefab(headstones[g], arena, gp, gr, Vector3.one * 1.02f, 0.06f);
            }

            float[] brinkCragDegs = { 136f, 188f, 234f };
            for (int bc = 0; bc < brinkCragDegs.Length; bc++)
            {
                float rad = brinkCragDegs[bc] * Mathf.Deg2Rad;
                // 严格收于悬崖石台边缘内侧并向下深植1.25m实心棱角岩块，彻底杜绝扁平预制体岩石伸出崖外露出平底石脚
                Vector3 cp = LocalToWorld(Mathf.Cos(rad) * 8.10f, -0.55f, Mathf.Sin(rad) * 9.05f);
                CreateAngularFacetedCragBoulder(
                    arena,
                    $"石像嵌合岩_悬崖棱角护石_{bc + 1}",
                    $"GolemBrinkFacetedCrag_{bc}",
                    cp,
                    Quaternion.Euler(0f, bc * 97f, 0f),
                    new Vector3(1.85f, 2.05f, 1.75f),
                    seed: 28611 + bc * 43,
                    allowTopMoss: false);
            }

            // 4. 后方平顶雕花石座上的铁箍木宝箱 + 左右石十字架 + 紧贴后侧实心崖壁扎根的棱角枯树岩座（零悬空平底石脚）
            GameObject chestGo = PlaceAlignedPrefab(DFE + "Props/SM_chest_wood.prefab", arena, LocalToWorld(-1.85f, 1.30f, 9.55f), faceEntranceRot, Vector3.one * 1.16f, 0.01f, true, "石像战区铁箍拱盖宝箱");
            if (chestGo != null && chestGo.GetComponentInChildren<EventCasterManager>() == null)
            {
                var ec = chestGo.AddComponent<EventCasterManager>();
                ec.EventName = "OpenBox";
                ec.Active = true;
                ec.chestSaveId = "coa_golem_chest_01";
            }
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", arena, LocalToWorld(-3.85f, 0.90f, 9.25f), faceEntranceRot * Quaternion.Euler(0f, -3f, 1f), 1.95f, 1.0f, 0.03f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", arena, LocalToWorld(+0.15f, 0.90f, 9.25f), faceEntranceRot * Quaternion.Euler(0f, 3f, -1f), 1.95f, 1.0f, 0.03f);

            // 窄石阶顶部右侧：使用向下深扎入石台与后方实心山壁的一体棱角岩座承托无叶枯树，彻底移除伸向深渊外露出平底的SM_rock_02/03悬挑石块
            CreateAngularFacetedCragBoulder(
                arena,
                "石像嵌合岩_枯树实心深根岩座_主块",
                "GolemDeadTreeRootedPedestalA",
                LocalToWorld(2.35f, -0.45f, 11.45f),
                arenaRot * Quaternion.Euler(0f, 22f, 0f),
                new Vector3(3.65f, 4.35f, 3.15f),
                seed: 28751,
                allowTopMoss: false);
            CreateAngularFacetedCragBoulder(
                arena,
                "石像嵌合岩_枯树实心深根岩座_侧块",
                "GolemDeadTreeRootedPedestalB",
                LocalToWorld(3.55f, -0.65f, 10.65f),
                arenaRot * Quaternion.Euler(0f, -38f, 0f),
                new Vector3(2.65f, 3.25f, 2.55f),
                seed: 28783,
                allowTopMoss: false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", arena, LocalToWorld(2.35f, 1.45f, 11.45f), faceEntranceRot * Quaternion.Euler(0f, 18f, -4f), Vector3.one * 1.15f, 0.45f, false, "石像窄阶顶黑岩台无叶枯树_视角3标准");

            // 5. 中央双圈圆盘内的石像守卫（面向入口石阶）
            GameObject golemPrefab = LoadPrefab("Assets/Art/Prefabs/Enemies/GolemBoss.prefab");
            if (golemPrefab != null)
            {
                Vector3 gPos = LocalToWorld(0.55f, -0.15f, 0.45f);
                var golem = (GameObject)PrefabUtility.InstantiatePrefab(golemPrefab, enemyRoot);
                golem.name = "GolemBoss_石像支线守卫";
                golem.transform.position = gPos;
                golem.transform.rotation = faceEntranceRot;
                SampleEnemyIdlePoseInEditor(golem);
            }

            // =========================================================================
            // 6. 石像战场四周“高细节四向错落竖向雕刻石壁（SM_cliff_01/02/03）”与多层雕刻深渊基座（彻底取代光滑棱柱筒！）
            // =========================================================================
            var cliffGrp = CreateChildGroup(rockGrp, "石像战场1比1高细节竖向雕刻绝壁与远景云海孤峰");

            var golemKeepOut = new List<Bounds>
            {
                // 严格保护石像主战斗圆台、右侧三座哥特尖拱盲龛、宝箱台回望相机走廊与S形入口通道（严禁任何山壁岩石侵入战场！）
                new Bounds(LocalToWorld(-0.5f, 3.2f, 0.5f), new Vector3(16.8f, 12.0f, 19.6f)),
                new Bounds(LocalToWorld(6.8f, 3.6f, 0.35f), new Vector3(4.4f, 9.5f, 14.0f)),
                new Bounds(LocalToWorld(-1.5f, 2.8f, 10.5f), new Vector3(10.2f, 8.5f, 10.2f)),
                new Bounds(LocalToWorld(-2.5f, 2.5f, -15.5f), new Vector3(9.0f, 8.0f, 15.0f))
            };

            // 西南外侧层理屏风壁已外扩至X=-31.2m，仅做整体微移收纳（严禁横向压缩X/Z导致高模岩柱变成图2中央突兀的细长扁石针！）
            void ClampGolemWestRidgeBackside(GameObject go)
            {
                if (go == null || !TryComputeMeshWorldBounds(go, out Bounds b))
                {
                    return;
                }
                float allowMinX = Mathf.Lerp(-24.5f, -36.5f, Smoothstep(-58.0f, -96.0f, b.center.z));
                if (b.min.x < allowMinX)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // (a+b) 石像右侧三盲龛背壁至正后方高崖现已并入Zones.cs中的360度水密闭合实心块状层理大山体CoA_Cliff_UnifiedSouthwestAndGolemMassif：
            // 彻底根除分段山壁造成的图2背部平板暗墙与竖缝、图4山顶薄片与中央大空缺、以及图5右侧突兀方头断口与横刺锥形尖石！
            Physics.SyncTransforms();
            Transform unifiedRidgeParent = cliffGrp;
            (float lx, float lz, Vector3 dims, int seed)[] rearCrestCrags =
            {
                (-6.2f, 22.4f, new Vector3(8.2f, 3.4f, 6.4f), 29101),
                ( 0.6f, 23.8f, new Vector3(9.0f, 4.0f, 7.2f), 29117),
                ( 7.4f, 21.6f, new Vector3(7.8f, 3.3f, 6.4f), 29133),
                (15.2f, 10.5f, new Vector3(7.4f, 3.2f, 8.4f), 29149),
                (15.6f, -1.5f, new Vector3(7.2f, 3.0f, 8.0f), 29163)
            };
            for (int rc = 0; rc < rearCrestCrags.Length; rc++)
            {
                var sp = rearCrestCrags[rc];
                Vector3 cProbe = LocalToWorld(sp.lx, 44.0f, sp.lz);
                if (Physics.Raycast(cProbe, Vector3.down, out RaycastHit cHit, 24.0f, ~0, QueryTriggerInteraction.Ignore) && cHit.point.y >= 26.0f)
                {
                    CreateAngularFacetedCragBoulder(unifiedRidgeParent, $"石像后山顶自然起伏岩脊_{rc + 1}", $"GolemRearCrownCrag_{rc}", cHit.point + Vector3.down * 0.75f, arenaRot * Quaternion.Euler(0f, rc * 41f, 0f), sp.dims, sp.seed, allowTopMoss: false);
                }
            }
            Physics.SyncTransforms();
            (float lx, float lz, float sc)[] rearSummitFirs =
            {
                (-5.8f, 23.4f, 1.18f), (-0.8f, 24.6f, 1.26f), ( 4.6f, 23.6f, 1.20f),
                (-3.2f, 27.4f, 1.22f), ( 2.6f, 27.8f, 1.24f), ( 8.8f, 22.2f, 1.16f),
                (15.2f, 12.2f, 1.18f), (15.8f,  3.8f, 1.20f)
            };
            for (int rf = 0; rf < rearSummitFirs.Length; rf++)
            {
                Vector3 probe = LocalToWorld(rearSummitFirs[rf].lx, 46.0f, rearSummitFirs[rf].lz);
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit rHit, 26.0f, ~0, QueryTriggerInteraction.Ignore)
                    && rHit.point.y >= 26.5f
                    && rHit.normal.y >= 0.52f)
                {
                    PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", unifiedRidgeParent, rHit.point, Quaternion.Euler(0f, rf * 71f, 0f), Vector3.one * rearSummitFirs[rf].sc, 1.05f, false);
                }
            }

            // 在石像围合山湾中上空补充两盏柔和冷灰天光漫射补光灯（无硬阴影），使背阴北向块状层理岩壁在俯视与平视中均呈现清晰立体的岩石块面层次（消除图5死黑暗墙感）！
            (Vector3 lPos, float range, float intensity)[] amphitheaterSkyFills =
            {
                (LocalToWorld(-0.8f, 15.2f, 9.6f), 38.0f, 1.55f),
                (LocalToWorld( 4.8f, 16.4f, 1.2f), 36.0f, 1.35f)
            };
            for (int lf = 0; lf < amphitheaterSkyFills.Length; lf++)
            {
                var fillGo = new GameObject($"石像山湾层岩天光漫射补光_{lf + 1}");
                fillGo.transform.SetParent(cliffGrp, false);
                fillGo.transform.position = amphitheaterSkyFills[lf].lPos;
                var ptLight = fillGo.AddComponent<Light>();
                ptLight.type = LightType.Point;
                ptLight.color = new Color(0.76f, 0.81f, 0.88f);
                ptLight.range = amphitheaterSkyFills[lf].range;
                ptLight.intensity = amphitheaterSkyFills[lf].intensity;
                ptLight.shadows = LightShadows.None;
            }

            // (c) 入口东外侧门阙孤峰：合并为单一360度水密闭合竖向棱柱大块面山体（直贯Y=-68m深渊底，彻底消除旧双网格水平横纹与三层叠放SM_cliff平底石头脚）
            CreateSolidSpineMountainRidgeMassif(
                cliffGrp,
                "CoA_Cliff_GolemPortalUnifiedMassif",
                LocalToWorld(-18.2f, 0.8f, -26.8f),
                new[]
                {
                    LocalToWorld(-14.6f, 0.6f, -21.2f),
                    LocalToWorld(-13.8f, 0.5f, -16.2f),
                    LocalToWorld(-14.4f, 0.3f, -11.4f),
                    LocalToWorld(-16.8f, 0.2f,  -7.6f)
                },
                new[]
                {
                    LocalToWorld(-26.4f, 0.6f, -22.8f),
                    LocalToWorld(-28.8f, 0.5f, -17.0f),
                    LocalToWorld(-28.6f, 0.3f, -11.6f),
                    LocalToWorld(-26.2f, 0.2f,  -7.6f)
                },
                LocalToWorld(-19.8f, 0.1f, -5.8f),
                baseCrestY: 28.2f,
                bottomY: -68.0f,
                seed: 9437,
                allSidesCorridorSafe: true);

            // (d) 半圆战斗场地及宝箱后侧枯树台正下方三层高模雕刻深渊悬崖基座（扩展包绕至76..254度直贯Y=-66m深渊底部，彻底封合宝箱台与后山之间的白雾底缝！）
            var underArcPts = new Vector3[21];
            for (int ua = 0; ua < underArcPts.Length; ua++)
            {
                float ang = Mathf.Lerp(76f, 254f, ua / (float)(underArcPts.Length - 1)) * Mathf.Deg2Rad;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                float rx = cx < 0f ? 9.65f : 8.85f;
                float rz = cz > 0f ? 14.85f : 10.85f;
                float rOuter = Mathf.Max(7.35f, 1f / Mathf.Sqrt((cx * cx) / (rx * rx) + (cz * cz) / (rz * rz))) - 0.25f;
                float yBase = (ang < 114f * Mathf.Deg2Rad) ? -1.45f : 0.0f;
                underArcPts[ua] = LocalToWorld(cx * rOuter, yBase, cz * rOuter);
            }
            BuildSculptedAbyssDropCliffRim(
                cliffGrp,
                "CoA_Cliff_GolemSemiSculptedAbyss",
                underArcPts,
                leftAbyssAx,
                stepMeters: 4.8f,
                topClearanceBelowBrink: 0.26f,
                dropDepth: 65.0f,
                seed: 9424,
                buildAbyssCore: false);

            // 主岛外围石像深渊对岸的独立岩台与孤峰已撤除，使石像半圆临渊台外侧呈现开阔云海与全景天空盒远景。

            // 终检：严禁任何山崖石柱越过三盲龛立面（lx=+6.8m）闯入石像双圈圆台内部上空！
            Physics.SyncTransforms();
            Collider[] arenaAirHits = Physics.OverlapBox(LocalToWorld(-0.2f, 9.5f, 0.2f), new Vector3(6.7f, 8.8f, 8.2f), arenaRot, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider ac in arenaAirHits)
            {
                if (ac != null && ac.gameObject != null && ac.name.Contains("崖唇嵌合岩_"))
                {
                    UnityEngine.Object.DestroyImmediate(ac.gameObject);
                }
            }
        }

        // =========================================================================
        // 三、C 形贴山悬崖路（1:1 对齐方案 2 四视角概念图）
        // =========================================================================

        /// <summary>
        /// 按定稿方案2四视角原概念图生成窄峡谷至C形贴山悬崖路的潮湿泥土砂砾路基、不规则散落斜裂古石板、蜿蜒雨水洼岸线与4段浅冷灰干砌断垣网格，
        /// 并同步输出全线平滑采样轨迹、外侧深渊崖口折线及守望者石像外凸窄岩嘴坐标，使道路、厚实层岩崖台与万丈深渊绝壁严丝合缝咬合。
        /// </summary>
        /// <summary>生成或原地刷新窄峡谷至C形贴山悬崖路的路基、石板与干砌断垣Mesh资产，并在北端u=1.58m处与山巅前庭铺装精准平接零重叠。</summary>
        internal static Mesh RebuildRefinedCCurveRoadDeckMeshAsset(
            out List<Vector3> outDensePts,
            out List<Vector3> outDenseTang,
            out List<float> outBaseOuterWidths,
            out List<float> outSpurExtras,
            out int outLastRoadIdx,
            out Vector3[] outAbyssCliffBrinkPts,
            out Vector3 outWatcherSpurWorldPos)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CCurve_1to1_ChiseledRoadDeck";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = 4;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisGorgeMortar = new List<int>();
            var trisCCurveMud = new List<int>();
            var trisSlabs = new List<int>();
            var trisParapet = new List<int>();

            // 自窄峡谷西口（X=14.80，衔接中央谷地石板路）贯通至山巅圆广场南入口，执行2轮Chaikin圆角平滑消除折线生硬拐角
            var smoothCtrl = new List<Vector3>
            {
                new Vector3(14.80f, 0.018f, -0.52f),
                new Vector3(26.50f, 0.175f, -0.52f),
                new Vector3(38.50f, 0.360f, -0.32f)
            };
            for (int seg = 2; seg < CCurvePolyline.Length; seg++)
            {
                Vector3 cp = CCurvePolyline[seg];
                if (seg >= 5)
                {
                    cp.y = SummitPlateauY;
                }
                smoothCtrl.Add(cp);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                var next = new List<Vector3>(smoothCtrl.Count * 2) { smoothCtrl[0] };
                for (int i = 0; i < smoothCtrl.Count - 1; i++)
                {
                    Vector3 a = smoothCtrl[i];
                    Vector3 b = smoothCtrl[i + 1];
                    if (i > 0)
                    {
                        next.Add(Vector3.Lerp(a, b, 0.25f));
                    }
                    if (i < smoothCtrl.Count - 2)
                    {
                        next.Add(Vector3.Lerp(a, b, 0.75f));
                    }
                }
                next.Add(smoothCtrl[smoothCtrl.Count - 1]);
                smoothCtrl = next;
            }

            var densePts = new List<Vector3>();
            var denseTang = new List<Vector3>();
            for (int seg = 0; seg < smoothCtrl.Count - 1; seg++)
            {
                Vector3 a = smoothCtrl[seg];
                Vector3 b = smoothCtrl[seg + 1];
                float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                int steps = Mathf.Max(1, Mathf.RoundToInt(len / 0.84f));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    if (p.z > 26.5f)
                    {
                        p.y = SummitPlateauY;
                    }
                    else if (p.z > 19.5f)
                    {
                        p.y = Mathf.Lerp(0.85f, SummitPlateauY, Smoothstep(19.5f, 26.5f, p.z));
                    }
                    densePts.Add(p);
                    Vector3 dir = b - a;
                    dir.y = 0f;
                    denseTang.Add(dir.sqrMagnitude > 1e-5f ? dir.normalized : Vector3.forward);
                }
            }
            densePts.Add(new Vector3(smoothCtrl[smoothCtrl.Count - 1].x, SummitPlateauY, smoothCtrl[smoothCtrl.Count - 1].z));
            denseTang.Add(denseTang[denseTang.Count - 1]);

            // 对相邻采样切线做3点滑动平均，保证弯道法线连续无折缝
            var smoothTang = new List<Vector3>(denseTang.Count);
            for (int i = 0; i < denseTang.Count; i++)
            {
                Vector3 sum = denseTang[i];
                if (i > 0) sum += denseTang[i - 1];
                if (i < denseTang.Count - 1) sum += denseTang[i + 1];
                sum.y = 0f;
                smoothTang.Add(sum.sqrMagnitude > 1e-5f ? sum.normalized : denseTang[i]);
            }
            denseTang = smoothTang;

            float EvalGorgeBlend(Vector3 p)
            {
                return Smoothstep(54.0f, 45.5f, p.x) * Smoothstep(9.0f, 2.2f, p.z);
            }

            var baseOuterWidths = new List<float>(densePts.Count);
            var spurExtras = new List<float>(densePts.Count);
            for (int i = 0; i < densePts.Count; i++)
            {
                Vector3 p = densePts[i];
                float bendSwell = 0.44f * Smoothstep(24.0f, 34.0f, p.z) * Smoothstep(62.5f, 50.0f, p.z);
                float jag = 0.13f * Mathf.Sin(i * 0.48f) + 0.07f * Mathf.Cos(i * 1.15f);
                float baseCliffOut = 3.46f + bendSwell + jag;

                // Z≈41.4m处向外挑出定稿概念图标志性的守望者石像窄岩嘴岬角（突出+1.72m，纵向跨度4.3m）
                float dzSpur = Mathf.Abs(p.z - 41.40f);
                float spur = dzSpur < 2.18f ? (1.72f * Mathf.Pow(1f - dzSpur / 2.18f, 1.32f)) : 0f;

                float gb = EvalGorgeBlend(p);
                baseOuterWidths.Add(Mathf.Lerp(baseCliffOut, 5.15f, gb));
                spurExtras.Add(spur * (1f - gb));
            }

            float EvalInnerHalfWidth(int idx)
            {
                return Mathf.Lerp(4.08f, 4.65f, EvalGorgeBlend(densePts[idx]));
            }

            // 计算C形路面上天然蜿蜒雨水泥槽的连续强度（0为石板密铺区，>0.58为裸露湿泥与浅水洼槽，彻底根除90度矩形黑洞！）
            float EvalCCurveMudChannel(Vector3 wp, float signedLeft)
            {
                if (wp.z < 11.5f)
                {
                    return 0f;
                }
                float nOrganic = (CliffValueNoise2D(wp.x * 0.78f, wp.z * 0.78f, 14301) - 0.5f) * 0.34f;

                // 入弯前段偏内侧蜿蜒泥水沟（自Z=15m连贯延伸至Z=33.5m平直台面，1:1对应视角2左前景与中景湿泥浅水带）
                float zMaskA = Smoothstep(14.5f, 17.2f, wp.z) * Smoothstep(34.5f, 31.2f, wp.z);
                float centerA = 1.08f + 0.40f * Mathf.Sin(wp.z * 0.36f) + (CliffValueNoise2D(wp.z * 0.26f, 1.3f, 14101) - 0.5f) * 0.48f;
                float halfWA = 0.84f + 0.28f * CliffValueNoise2D(wp.z * 0.39f, 2.7f, 14107);
                float chanA = zMaskA * Smoothstep(halfWA + 0.38f, Mathf.Max(0.12f, halfWA - 0.32f), Mathf.Abs(signedLeft - centerA));

                // 鹰嘴巨岩正下方中央偏内侧蜿蜒雨水洼槽（对应视角1中下与视角3前景镜面雨水洼）
                float zMaskB = Smoothstep(32.6f, 35.2f, wp.z) * Smoothstep(48.2f, 45.4f, wp.z);
                float centerB = 0.46f + 0.45f * Mathf.Sin((wp.z - 33.0f) * 0.37f) + (CliffValueNoise2D(wp.z * 0.29f, 4.1f, 14203) - 0.5f) * 0.46f;
                float halfWB = 0.96f + 0.34f * CliffValueNoise2D(wp.z * 0.35f, 5.3f, 14209);
                float chanB = zMaskB * Smoothstep(halfWB + 0.42f, Mathf.Max(0.15f, halfWB - 0.34f), Mathf.Abs(signedLeft - centerB));

                // 出弯北段零星自然泥缝浅洼（对应视角4近中景）
                float zMaskC = Smoothstep(50.8f, 53.0f, wp.z) * Smoothstep(61.5f, 58.8f, wp.z);
                float centerC = 0.62f + 0.48f * Mathf.Cos(wp.z * 0.44f);
                float chanC = zMaskC * 0.86f * Smoothstep(0.92f, 0.24f, Mathf.Abs(signedLeft - centerC));

                return Mathf.Clamp01(Mathf.Max(chanA, Mathf.Max(chanB, chanC)) + nOrganic * 0.55f);
            }

            Vector3 plazaPromOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 plazaUAx = new Vector3(-0.80f, 0f, 0.60f);
            int lastRoadIdx = densePts.Count - 1;
            for (int i = 0; i < densePts.Count - 1; i++)
            {
                if (Vector3.Dot(densePts[i] - plazaPromOrig, plazaUAx) > 3.55f)
                {
                    lastRoadIdx = i;
                    break;
                }
            }

            // 1. 构建全段连续起伏泥土砂砾路基（横向细分14格，在雨水槽内自然微凹2.4厘米供浅水洼蓄水；靠山泥坡严格从石板内缘外侧sLeft>=2.58m才起坡，彻底消除泥面斜穿内排石板顶面的对角闪烁）
            const int mudLatSegs = 14;
            for (int i = 0; i < lastRoadIdx; i++)
            {
                Vector3 p0 = densePts[i];
                Vector3 p1 = densePts[i + 1];
                if (Vector3.Dot(0.5f * (p0 + p1) - plazaPromOrig, plazaUAx) >= 1.58f)
                {
                    continue;
                }
                Vector3 left0 = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                Vector3 left1 = new Vector3(-denseTang[i + 1].z, 0f, denseTang[i + 1].x);
                float gb = EvalGorgeBlend(p0);
                bool inGorge = gb > 0.45f;
                List<int> targetMudTris = inGorge ? trisGorgeMortar : trisCCurveMud;

                float inW0 = EvalInnerHalfWidth(i);
                float inW1 = EvalInnerHalfWidth(i + 1);
                float mudOut0 = inGorge ? baseOuterWidths[i] : (baseOuterWidths[i] - 0.42f);
                float mudOut1 = inGorge ? baseOuterWidths[i + 1] : (baseOuterWidths[i + 1] - 0.42f);

                for (int m = 0; m < mudLatSegs; m++)
                {
                    float f0 = m / (float)mudLatSegs;
                    float f1 = (m + 1) / (float)mudLatSegs;
                    float lat00 = Mathf.Lerp(inW0, -mudOut0, f0);
                    float lat10 = Mathf.Lerp(inW0, -mudOut0, f1);
                    float lat11 = Mathf.Lerp(inW1, -mudOut1, f1);
                    float lat01 = Mathf.Lerp(inW1, -mudOut1, f0);

                    Vector3 q00 = p0 + left0 * lat00;
                    Vector3 q10 = p0 + left0 * lat10;
                    Vector3 q11 = p1 + left1 * lat11;
                    Vector3 q01 = p1 + left1 * lat01;

                    if (inGorge)
                    {
                        q00.y -= 0.024f; q10.y -= 0.024f; q11.y -= 0.024f; q01.y -= 0.024f;
                    }
                    else
                    {
                        float EvalMudY(Vector3 wp, float sLeft)
                        {
                            float ch = EvalCCurveMudChannel(wp, sLeft);
                            float und = (CliffValueNoise2D(wp.x * 0.95f, wp.z * 0.95f, 14411) - 0.5f) * 0.014f;
                            // 仅在全部路面石板内缘外侧（sLeft>=2.58m）平滑抬起泥坡衔接垂直岩壁，保证石板覆盖区内泥面恒低于石板顶面至少2.4厘米
                            float wallToeBank = 0.16f * Smoothstep(2.58f, 4.02f, sLeft);
                            return wp.y - 0.015f - ch * 0.025f + wallToeBank + und * (1f - ch * 0.5f);
                        }
                        q00.y = EvalMudY(q00, lat00);
                        q10.y = EvalMudY(q10, lat10);
                        q11.y = EvalMudY(q11, lat11);
                        q01.y = EvalMudY(q01, lat01);
                    }

                    AppendQuadOutward(
                        verts, norms, uvs, targetMudTris,
                        q00, q10, q11, q01,
                        new Vector2(q00.x, q00.z) * 0.28f,
                        new Vector2(q10.x, q10.z) * 0.28f,
                        new Vector2(q11.x, q11.z) * 0.28f,
                        new Vector2(q01.x, q01.z) * 0.28f,
                        Vector3.up);
                }

                // 内侧路基向下垂落0.55米潜入靠山岩壁基座，窄峡谷段外侧同步收边
                Vector3 inEdgeA = p0 + left0 * inW0;
                Vector3 inEdgeB = p1 + left1 * inW1;
                AppendQuadOutward(
                    verts, norms, uvs, targetMudTris,
                    inEdgeB + Vector3.down * 0.55f, inEdgeA + Vector3.down * 0.55f, inEdgeA, inEdgeB,
                    Vector2.zero, new Vector2(0.4f, 0f), new Vector2(0.4f, 0.24f), new Vector2(0f, 0.24f), left0);
                if (inGorge)
                {
                    Vector3 outEdgeA = p0 - left0 * mudOut0;
                    Vector3 outEdgeB = p1 - left1 * mudOut1;
                    AppendQuadOutward(
                        verts, norms, uvs, trisSlabs,
                        outEdgeA + Vector3.down * 0.45f, outEdgeB + Vector3.down * 0.45f, outEdgeB, outEdgeA,
                        Vector2.zero, new Vector2(0.4f, 0f), new Vector2(0.4f, 0.22f), new Vector2(0f, 0.22f), -left0);
                }
            }

            // 2. 铺设窄峡谷湿黑板岩大板与C形悬崖路有机错缝、大小交错、斜向碎裂古石板（避让外侧裸露基岩崖唇与内侧5级折裂岩阶）
            const int ccurveCells = 6;
            var jitterGrid = new Vector2[lastRoadIdx + 1, ccurveCells + 1];
            for (int i = 0; i <= lastRoadIdx; i++)
            {
                Vector3 p = densePts[i];
                // 鹰嘴岩下方（Z=33.8..48.5）内侧留给5级层状黑岩矮阶，其余路段内侧收敛至1.98m以内留给墙根碎石堆与湿泥缘
                float shelfIndent = Smoothstep(33.2f, 35.0f, p.z) * Smoothstep(49.0f, 47.2f, p.z);
                float slabInLim = Mathf.Lerp(1.98f, 1.66f, shelfIndent);
                // 守望者岩嘴颈部（Z=39.6..43.2）向外多铺半步残石衔接石像基座，其余外缘留出0.74m裸露层状崖唇基岩
                float spurPave = Smoothstep(39.4f, 40.8f, p.z) * Smoothstep(43.4f, 42.0f, p.z) * 0.48f;
                float slabOutLim = -(baseOuterWidths[i] - 0.74f + spurPave);

                for (int c = 0; c <= ccurveCells; c++)
                {
                    int jSeed = 15200 + i * 37 + c * 73;
                    float f = c / (float)ccurveCells;
                    float baseLat = Mathf.Lerp(slabInLim, slabOutLim, f);
                    float latJit = (c == 0 || c == ccurveCells)
                        ? ((StrataHash01(jSeed) - 0.5f) * 0.16f)
                        : ((StrataHash01(jSeed) - 0.5f) * 0.26f);
                    float alongJit = (i == 0 || i == lastRoadIdx)
                        ? 0f
                        : ((StrataHash01(jSeed + 7) - 0.5f) * 0.26f + (c % 2 == 1 ? 0.18f : -0.10f));
                    jitterGrid[i, c] = new Vector2(alongJit, baseLat + latJit);
                }
            }

            Vector3 EvalTrackOffsetWorld(int idx, float alongOff, float latOff, out float roadBaseY)
            {
                Vector3 p = densePts[idx];
                Vector3 tang = denseTang[idx];
                Vector3 left = new Vector3(-tang.z, 0f, tang.x);
                roadBaseY = p.y;
                return p + tang * alongOff + left * latOff;
            }

            for (int i = 0; i < lastRoadIdx; i++)
            {
                Vector3 p0 = densePts[i];
                Vector3 p1 = densePts[i + 1];
                if (Vector3.Dot(0.5f * (p0 + p1) - plazaPromOrig, plazaUAx) >= 1.58f)
                {
                    continue;
                }
                bool inGorge = EvalGorgeBlend(p0) > 0.45f;
                if (inGorge)
                {
                    Vector3 left0 = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                    Vector3 left1 = new Vector3(-denseTang[i + 1].z, 0f, denseTang[i + 1].x);
                    float inW0 = EvalInnerHalfWidth(i);
                    float inW1 = EvalInnerHalfWidth(i + 1);
                    float out0 = baseOuterWidths[i];
                    float out1 = baseOuterWidths[i + 1];
                    int lanes = (i % 2 == 0) ? 7 : 6;
                    for (int ln = 0; ln < lanes; ln++)
                    {
                        int hSeed = 11200 + i * 29 + ln * 13;
                        float f0 = Mathf.Clamp01(ln / (float)lanes + (StrataHash01(hSeed + 1) - 0.5f) * 0.04f);
                        float f1 = Mathf.Clamp01((ln + 1) / (float)lanes + (StrataHash01(hSeed + 2) - 0.5f) * 0.04f);
                        if (f1 - f0 < 0.08f) continue;
                        if ((ln == 2 || ln == 3) && p0.x > 22.0f && p0.x < 44.0f && StrataHash01(hSeed + 5) > 0.74f) continue;

                        Vector3 c00 = Vector3.Lerp(p0 + left0 * (inW0 - 0.08f), p0 - left0 * (out0 - 0.08f), f0);
                        Vector3 c10 = Vector3.Lerp(p0 + left0 * (inW0 - 0.08f), p0 - left0 * (out0 - 0.08f), f1);
                        Vector3 c11 = Vector3.Lerp(p1 + left1 * (inW1 - 0.08f), p1 - left1 * (out1 - 0.08f), f1);
                        Vector3 c01 = Vector3.Lerp(p1 + left1 * (inW1 - 0.08f), p1 - left1 * (out1 - 0.08f), f0);
                        float avgY = Mathf.Max(p0.y, p1.y);
                        float topY = avgY + 0.024f + (StrataHash01(hSeed + 7) - 0.5f) * 0.018f;
                        AppendBeveledQuadSlab(verts, norms, uvs, trisSlabs, c00, c01, c11, c10, avgY - 0.22f, topY, 0.020f, hSeed, 0.36f);
                    }
                    continue;
                }

                // C形悬崖路段：有机的大小不规则斜裂古石板与泥水岸线碎石片
                for (int c = 0; c < ccurveCells; c++)
                {
                    int sSeed = 16400 + i * 53 + c * 19;
                    Vector2 g00 = jitterGrid[i, c];
                    Vector2 g10 = jitterGrid[i, c + 1];
                    Vector2 g11 = jitterGrid[i + 1, c + 1];
                    Vector2 g01 = jitterGrid[i + 1, c];

                    Vector3 w00 = EvalTrackOffsetWorld(i, g00.x, g00.y, out float y0);
                    Vector3 w10 = EvalTrackOffsetWorld(i, g10.x, g10.y, out _);
                    Vector3 w11 = EvalTrackOffsetWorld(i + 1, g11.x, g11.y, out float y1);
                    Vector3 w01 = EvalTrackOffsetWorld(i + 1, g01.x, g01.y, out _);

                    Vector3 midW = (w00 + w10 + w11 + w01) * 0.25f;
                    float midLat = (g00.y + g10.y + g11.y + g01.y) * 0.25f;
                    float baseY = (y0 + y1) * 0.5f;

                    float mudMid = EvalCCurveMudChannel(midW, midLat);
                    float mud00 = EvalCCurveMudChannel(w00, g00.y);
                    float mud10 = EvalCCurveMudChannel(w10, g10.y);
                    float mud11 = EvalCCurveMudChannel(w11, g11.y);
                    float mud01 = EvalCCurveMudChannel(w01, g01.y);

                    // 位于蜿蜒泥水槽内部：不铺大石板，仅随机散落小型扁平碎石残片露出浅泥水面（1:1对齐视角2与视角3水洼中零星碎石！）
                    if (mudMid > 0.57f)
                    {
                        if (StrataHash01(sSeed + 3) < 0.42f)
                        {
                            Quaternion shRot = Quaternion.Euler(0f, StrataHash01(sSeed + 5) * 360f, 0f);
                            float sx = Mathf.Lerp(0.14f, 0.30f, StrataHash01(sSeed + 7));
                            float sz = Mathf.Lerp(0.10f, 0.22f, StrataHash01(sSeed + 9));
                            Vector3 shC = midW + new Vector3((StrataHash01(sSeed + 11) - 0.5f) * 0.30f, 0f, (StrataHash01(sSeed + 13) - 0.5f) * 0.30f);
                            // 非对称楔形碎裂残石片（避免水坑内出现规整小方片）
                            Vector3 a0 = shC + shRot * new Vector3(-sx * 1.25f, 0f, -sz * 0.45f);
                            Vector3 a1 = shC + shRot * new Vector3(-sx * 0.38f, 0f, sz * 1.15f);
                            Vector3 a2 = shC + shRot * new Vector3(sx * 1.10f, 0f, sz * 0.55f);
                            Vector3 a3 = shC + shRot * new Vector3(sx * 0.52f, 0f, -sz * 1.08f);
                            float shardTop = baseY + Mathf.Lerp(-0.003f, 0.013f, StrataHash01(sSeed + 15));
                            AppendBeveledQuadSlab(verts, norms, uvs, trisSlabs, a0, a1, a2, a3, baseY - 0.10f, shardTop, 0.015f, sSeed + 17, 0.38f);
                        }
                        continue;
                    }

                    // 泥土路面上自然散落的缺损石隙（留出小型不规则碎块而非整格留黑方洞）
                    float edgeSparse = (c == 0 || c == ccurveCells - 1) ? 0.28f : 0.13f;
                    if (StrataHash01(sSeed + 21) < edgeSparse)
                    {
                        if (StrataHash01(sSeed + 23) < 0.62f)
                        {
                            Vector3 subMid = Vector3.Lerp(midW, w00, 0.38f);
                            Vector3 s0 = Vector3.Lerp(w00, subMid, 0.18f);
                            Vector3 s1 = Vector3.Lerp(Vector3.Lerp(w00, w01, 0.58f), subMid, 0.18f);
                            Vector3 s2 = Vector3.Lerp(midW, subMid, 0.12f);
                            Vector3 s3 = Vector3.Lerp(Vector3.Lerp(w00, w10, 0.56f), subMid, 0.18f);
                            AppendBeveledQuadSlab(verts, norms, uvs, trisSlabs, s0, s1, s2, s3, baseY - 0.12f, baseY + 0.017f, 0.018f, sSeed + 29, 0.36f);
                        }
                        continue;
                    }

                    // 按四角各自的泥槽强度非对称内缩（泥岸一侧角点自动大步退让圆化岸线，干路一侧保持7~22厘米自然泥缝）
                    float basePull = Mathf.Lerp(0.06f, 0.16f, StrataHash01(sSeed + 31));
                    Quaternion yawRot = Quaternion.Euler(0f, (StrataHash01(sSeed + 37) - 0.5f) * 13.5f, 0f);
                    Vector3 PullAndSkewCorner(Vector3 corner, float cMud)
                    {
                        float pull = Mathf.Clamp(basePull + Smoothstep(0.28f, 0.62f, cMud) * 0.30f, 0.05f, 0.44f);
                        Vector3 local = Vector3.Lerp(corner - midW, Vector3.zero, pull);
                        local.y = 0f;
                        return midW + yawRot * local;
                    }

                    Vector3 cA = PullAndSkewCorner(w00, mud00);
                    Vector3 cB = PullAndSkewCorner(w01, mud01);
                    Vector3 cC = PullAndSkewCorner(w11, mud11);
                    Vector3 cD = PullAndSkewCorner(w10, mud10);

                    float areaApprox = Vector3.Cross(cB - cA, cD - cA).magnitude + Vector3.Cross(cB - cC, cD - cC).magnitude;
                    if (areaApprox < 0.09f)
                    {
                        continue;
                    }

                    float shoreDip = Smoothstep(0.26f, 0.56f, mudMid) * 0.009f;
                    float slabTopY = baseY + 0.022f - shoreDip + (StrataHash01(sSeed + 41) - 0.5f) * 0.018f;

                    // 约36%的古石板沿斜向裂纹劈裂为两块高低微错的残石板，彻底打破矩形砖格感
                    if (StrataHash01(sSeed + 43) < 0.36f && areaApprox > 0.24f)
                    {
                        bool diagAC = StrataHash01(sSeed + 47) > 0.5f;
                        Vector3 pStart = diagAC ? cA : cB;
                        Vector3 pEnd = diagAC ? cC : cD;
                        Vector3 pLeft = diagAC ? cB : cC;
                        Vector3 pRight = diagAC ? cD : cA;

                        Vector3 crackMid = Vector3.Lerp(pStart, pEnd, 0.5f)
                                         + (pLeft - pRight) * ((StrataHash01(sSeed + 53) - 0.5f) * 0.14f);
                        Vector3 gapVec = (pLeft - pRight).normalized * 0.026f;

                        AppendBeveledQuadSlab(
                            verts, norms, uvs, trisSlabs,
                            pStart + gapVec * 0.5f, pLeft, pEnd + gapVec * 0.5f, crackMid + gapVec,
                            baseY - 0.16f, slabTopY + 0.003f, 0.018f, sSeed + 59, 0.36f);
                        AppendBeveledQuadSlab(
                            verts, norms, uvs, trisSlabs,
                            pStart - gapVec * 0.5f, crackMid - gapVec, pEnd - gapVec * 0.5f, pRight,
                            baseY - 0.16f, slabTopY - 0.004f, 0.018f, sSeed + 61, 0.36f);
                    }
                    else
                    {
                        AppendBeveledQuadSlab(verts, norms, uvs, trisSlabs, cA, cB, cC, cD, baseY - 0.16f, slabTopY, 0.020f, sSeed, 0.36f);
                    }
                }
            }

            // 3. 沿外侧裸露基岩崖口砌筑定稿方案2的4段高细节干砌风化残垣（多折面倒角凿切毛石 + 双层劈裂薄板石 + 塞缝垫片石 + 斜立压顶毛石 + 崩塌滚石，彻底告别低模六面体方砖！）
            void AppendChiseledDryFieldstone(Vector3 center, Quaternion rot, Vector3 size, int stoneSeed, float uvScale = 0.38f)
            {
                float hx = Mathf.Max(0.06f, size.x * 0.5f);
                float hy = Mathf.Max(0.018f, size.y * 0.5f);
                float hz = Mathf.Max(0.06f, size.z * 0.5f);
                float bevXZ = Mathf.Min(Mathf.Min(hx, hz) * 0.24f, 0.045f);
                float bevY = Mathf.Min(hy * 0.34f, 0.028f);

                // 四个角点独立梯形偏斜与中腰凿切凸棱，使每块毛石均呈不规则多折面自然劈裂轮廓
                Vector2[] baseCorners =
                {
                    new Vector2(-hx * Mathf.Lerp(0.84f, 1.05f, StrataHash01(stoneSeed + 1)), -hz * Mathf.Lerp(0.86f, 1.04f, StrataHash01(stoneSeed + 2))),
                    new Vector2( hx * Mathf.Lerp(0.84f, 1.05f, StrataHash01(stoneSeed + 3)), -hz * Mathf.Lerp(0.85f, 1.05f, StrataHash01(stoneSeed + 4))),
                    new Vector2( hx * Mathf.Lerp(0.85f, 1.05f, StrataHash01(stoneSeed + 5)),  hz * Mathf.Lerp(0.84f, 1.05f, StrataHash01(stoneSeed + 6))),
                    new Vector2(-hx * Mathf.Lerp(0.85f, 1.05f, StrataHash01(stoneSeed + 7)),  hz * Mathf.Lerp(0.85f, 1.04f, StrataHash01(stoneSeed + 8)))
                };

                var ringBot = new Vector3[4];
                var ringMid = new Vector3[4];
                var ringTop = new Vector3[4];
                Vector2 uvOff = new Vector2(StrataHash01(stoneSeed + 19), StrataHash01(stoneSeed + 23));

                for (int k = 0; k < 4; k++)
                {
                    Vector2 c = baseCorners[k];
                    Vector2 inward = -c.normalized * bevXZ;
                    float bulge = 1.0f + (StrataHash01(stoneSeed + 31 + k) - 0.35f) * 0.14f;
                    float topDrop = (StrataHash01(stoneSeed + 41 + k) - 0.5f) * (hy * 0.18f);
                    ringBot[k] = center + rot * new Vector3(c.x + inward.x * 0.85f, -hy, c.y + inward.y * 0.85f);
                    ringMid[k] = center + rot * new Vector3(c.x * bulge, (StrataHash01(stoneSeed + 51 + k) - 0.5f) * (hy * 0.22f), c.y * bulge);
                    ringTop[k] = center + rot * new Vector3(c.x + inward.x, hy - bevY * 0.35f + topDrop, c.y + inward.y);
                }

                for (int k = 0; k < 4; k++)
                {
                    int nk = (k + 1) & 3;
                    float edgeW = Vector3.Distance(ringMid[k], ringMid[nk]) * uvScale;
                    float hHalf = hy * uvScale;
                    Vector3 sideOutward = ((ringMid[k] + ringMid[nk]) * 0.5f) - center;
                    AppendQuadOutward(
                        verts, norms, uvs, trisParapet,
                        ringBot[k], ringBot[nk], ringMid[nk], ringMid[k],
                        uvOff, uvOff + new Vector2(edgeW, 0f), uvOff + new Vector2(edgeW, hHalf), uvOff + new Vector2(0f, hHalf),
                        sideOutward);
                    AppendQuadOutward(
                        verts, norms, uvs, trisParapet,
                        ringMid[k], ringMid[nk], ringTop[nk], ringTop[k],
                        uvOff + new Vector2(0f, hHalf), uvOff + new Vector2(edgeW, hHalf), uvOff + new Vector2(edgeW, hHalf * 2f), uvOff + new Vector2(0f, hHalf * 2f),
                        sideOutward);
                }

                float topU = size.x * uvScale;
                float topV = size.z * uvScale;
                AppendQuadOutward(
                    verts, norms, uvs, trisParapet,
                    ringTop[0], ringTop[3], ringTop[2], ringTop[1],
                    uvOff, uvOff + new Vector2(0f, topV), uvOff + new Vector2(topU, topV), uvOff + new Vector2(topU, 0f),
                    rot * Vector3.up);
                AppendQuadOutward(
                    verts, norms, uvs, trisParapet,
                    ringBot[0], ringBot[1], ringBot[2], ringBot[3],
                    uvOff, uvOff + new Vector2(topU, 0f), uvOff + new Vector2(topU, topV), uvOff + new Vector2(0f, topV),
                    rot * Vector3.down);
            }

            void BuildDryStoneRuinedParapetZRange(float zMin, float zMax, int maxCourses, float dipCenterZ, int pSeed)
            {
                var pts = new List<Vector3>();
                var outNormals = new List<Vector3>();
                for (int i = 0; i <= lastRoadIdx; i++)
                {
                    Vector3 p = densePts[i];
                    if (p.z >= zMin && p.z <= zMax && Vector3.Dot(p - plazaPromOrig, plazaUAx) <= 2.35f)
                    {
                        Vector3 left = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                        float outW = baseOuterWidths[i] - 0.34f;
                        Vector3 bp = p - left * outW;
                        bp.y += 0.028f;
                        pts.Add(bp);
                        outNormals.Add(-left);
                    }
                }
                if (pts.Count < 2)
                {
                    return;
                }

                float totalLen = 0f;
                for (int i = 1; i < pts.Count; i++)
                {
                    totalLen += Vector3.Distance(pts[i - 1], pts[i]);
                }
                if (totalLen < 0.6f)
                {
                    return;
                }

                void SampleParapetCurve(float sAlong, out Vector3 pos, out Vector3 tang, out Vector3 outN)
                {
                    float acc = 0f;
                    pos = pts[0];
                    tang = (pts[1] - pts[0]).normalized;
                    outN = outNormals[0];
                    for (int seg = 0; seg < pts.Count - 1; seg++)
                    {
                        float d = Vector3.Distance(pts[seg], pts[seg + 1]);
                        if (acc + d >= sAlong || seg == pts.Count - 2)
                        {
                            float t = d > 1e-4f ? Mathf.Clamp01((sAlong - acc) / d) : 0f;
                            pos = Vector3.Lerp(pts[seg], pts[seg + 1], t);
                            Vector3 td = pts[seg + 1] - pts[seg];
                            td.y = 0f;
                            tang = td.sqrMagnitude > 1e-5f ? td.normalized : Vector3.forward;
                            outN = Vector3.Lerp(outNormals[seg], outNormals[seg + 1], t).normalized;
                            return;
                        }
                        acc += d;
                    }
                }

                const float courseH = 0.164f;
                const float wallThick = 0.56f;
                for (int c = 0; c < maxCourses; c++)
                {
                    float cursor = (c % 2) * 0.24f + StrataHash01(pSeed * 31 + c) * 0.12f;
                    int bIdx = 0;
                    while (cursor < totalLen - 0.14f)
                    {
                        int hSeed = pSeed * 103 + c * 37 + bIdx * 17;
                        // 大小悬殊的不规则毛石长度（短丁石0.30m ~ 长顺石0.82m交替）
                        float blkLen = (bIdx % 3 == 1)
                            ? Mathf.Lerp(0.28f, 0.42f, StrataHash01(hSeed + 3))
                            : Mathf.Lerp(0.48f, 0.82f, StrataHash01(hSeed + 3));
                        if (cursor + blkLen > totalLen)
                        {
                            blkLen = totalLen - cursor;
                        }
                        if (blkLen < 0.22f)
                        {
                            break;
                        }
                        float sMid = cursor + blkLen * 0.5f;
                        float jointGap = Mathf.Lerp(0.016f, 0.034f, StrataHash01(hSeed + 5));
                        cursor += blkLen + jointGap;
                        bIdx++;

                        float normPos = sMid / totalLen;
                        float endRamp = Mathf.Min(normPos * 3.35f, (1f - normPos) * 3.35f);
                        SampleParapetCurve(sMid, out Vector3 pos, out Vector3 tang, out Vector3 outN);

                        float saddleDip = dipCenterZ > 0f
                            ? (0.54f * Smoothstep(2.65f, 0.25f, Mathf.Abs(pos.z - dipCenterZ)))
                            : 0f;
                        float wave = 0.78f + 0.22f * Mathf.Sin(normPos * Mathf.PI * 2.6f + pSeed * 0.5f);
                        float profile01 = Mathf.Clamp01(Mathf.Min(endRamp, wave) - saddleDip);
                        int allowed = Mathf.Clamp(Mathf.RoundToInt(maxCourses * profile01), 0, maxCourses);
                        if (c >= allowed)
                        {
                            continue;
                        }

                        // 内缩防透光窄干砌暗芯（退于外壁内侧14cm，使外层毛石之间呈现4~6cm深黑立体干缝而绝不漏出天空）
                        if (c < allowed - 1)
                        {
                            AppendOrientedStoneBox(
                                verts, norms, uvs, trisParapet,
                                pos + new Vector3(0f, (c + 0.5f) * courseH - 0.025f, 0f),
                                Quaternion.LookRotation(tang, Vector3.up),
                                new Vector3(wallThick * 0.50f, courseH + 0.01f, blkLen + jointGap),
                                0.34f);
                        }

                        bool isTopCoping = (c == allowed - 1);
                        float yawJit = (StrataHash01(hSeed + 7) - 0.5f) * (isTopCoping ? 11.5f : 6.8f);
                        float rollJit = (StrataHash01(hSeed + 11) - 0.5f) * (isTopCoping ? 9.5f : 4.2f);
                        float pitchJit = (StrataHash01(hSeed + 15) - 0.5f) * (isTopCoping ? 12.0f : 3.6f);
                        float latJit = (StrataHash01(hSeed + 13) - 0.5f) * 0.068f;
                        float hJit = (StrataHash01(hSeed + 19) - 0.5f) * 0.022f;
                        float wJit = (StrataHash01(hSeed + 23) - 0.5f) * 0.085f;

                        // 压顶层（isTopCoping）穿插定稿概念图标志性的半竖立压顶块石与斜坍薄毛石；中间层36%劈裂为上下双薄板石叠压
                        if (isTopCoping && StrataHash01(hSeed + 27) < 0.42f && blkLen >= 0.34f)
                        {
                            int subCopings = Mathf.Clamp(Mathf.RoundToInt(blkLen / 0.22f), 2, 3);
                            float subSpan = blkLen / subCopings;
                            for (int sc = 0; sc < subCopings; sc++)
                            {
                                int cSeed = hSeed + 211 + sc * 29;
                                float subOff = (sc - (subCopings - 1) * 0.5f) * subSpan;
                                float standH = Mathf.Lerp(courseH * 1.15f, courseH * 1.62f, StrataHash01(cSeed + 3));
                                Vector3 cPos = pos + tang * subOff + outN * ((StrataHash01(cSeed + 5) - 0.5f) * 0.06f)
                                             + new Vector3(0f, c * courseH + standH * 0.44f - 0.03f, 0f);
                                Quaternion cRot = Quaternion.LookRotation(tang, Vector3.up)
                                                * Quaternion.Euler(
                                                    (StrataHash01(cSeed + 7) - 0.5f) * 18f,
                                                    (StrataHash01(cSeed + 11) - 0.5f) * 14f,
                                                    (StrataHash01(cSeed + 13) - 0.5f) * 12f);
                                AppendChiseledDryFieldstone(
                                    cPos, cRot,
                                    new Vector3(wallThick * Mathf.Lerp(0.86f, 1.04f, StrataHash01(cSeed + 17)), standH, subSpan * 0.90f),
                                    cSeed);
                            }
                        }
                        else if (!isTopCoping && StrataHash01(hSeed + 29) < 0.38f)
                        {
                            // 双层错缝扁平薄片毛石 + 灰缝间塞缝垫片小石楔（Chinking Wedge）
                            float splitRatio = Mathf.Lerp(0.42f, 0.58f, StrataHash01(hSeed + 31));
                            float hLow = courseH * splitRatio;
                            float hHigh = courseH - hLow;
                            Vector3 lowCenter = pos + outN * latJit + new Vector3(0f, c * courseH + hLow * 0.5f - 0.03f, 0f);
                            Vector3 highCenter = pos - outN * (latJit * 0.8f) + tang * 0.035f + new Vector3(0f, c * courseH + hLow + hHigh * 0.5f - 0.028f, 0f);
                            Quaternion rotA = Quaternion.LookRotation(tang, Vector3.up) * Quaternion.Euler(pitchJit, yawJit, rollJit);
                            Quaternion rotB = Quaternion.LookRotation(tang, Vector3.up) * Quaternion.Euler(-pitchJit * 0.8f, -yawJit * 0.9f, -rollJit * 0.7f);
                            AppendChiseledDryFieldstone(lowCenter, rotA, new Vector3(wallThick + wJit, hLow * 0.94f, blkLen * 0.96f), hSeed + 101);
                            AppendChiseledDryFieldstone(highCenter, rotB, new Vector3(wallThick - wJit * 0.5f, hHigh * 0.93f, blkLen * 0.90f), hSeed + 149);
                        }
                        else
                        {
                            Vector3 bCenter = pos + outN * latJit + new Vector3(0f, (c + 0.5f) * courseH - 0.03f + hJit, 0f);
                            Quaternion bRot = Quaternion.LookRotation(tang, Vector3.up) * Quaternion.Euler(pitchJit, yawJit, rollJit);
                            AppendChiseledDryFieldstone(
                                bCenter,
                                bRot,
                                new Vector3(wallThick + wJit, courseH * Mathf.Lerp(0.92f, 1.12f, StrataHash01(hSeed + 37)), blkLen - 0.012f),
                                hSeed);
                        }

                        // 在45%的竖向干缝外露口塞入薄片垫缝小石楔（还原概念图1古墙塞缝碎石颗粒感）
                        if (StrataHash01(hSeed + 61) < 0.45f && cursor < totalLen - 0.25f)
                        {
                            int wSeed = hSeed + 307;
                            bool innerSide = (bIdx + c) % 2 == 0;
                            Vector3 wPos = pos + tang * (blkLen * 0.5f + jointGap * 0.35f)
                                         + outN * ((innerSide ? -1f : 1f) * (wallThick * 0.36f))
                                         + new Vector3(0f, (c + 0.22f) * courseH - 0.02f, 0f);
                            Quaternion wRot = Quaternion.LookRotation(tang, Vector3.up)
                                            * Quaternion.Euler((StrataHash01(wSeed + 3) - 0.5f) * 14f, (StrataHash01(wSeed + 5) - 0.5f) * 22f, (StrataHash01(wSeed + 7) - 0.5f) * 16f);
                            AppendChiseledDryFieldstone(wPos, wRot, new Vector3(0.18f, 0.052f, Mathf.Lerp(0.14f, 0.24f, StrataHash01(wSeed + 11))), wSeed);
                        }
                    }
                }

                // 在断垣首尾坍塌斜阶、鞍口缺口与内侧墙脚散落多折面倒角崩落毛石与薄石片（贴靠外缘基岩内侧，绝不侵入中央主走道）
                int[] endIndices = { 0, pts.Count - 1 };
                for (int ei = 0; ei < endIndices.Length; ei++)
                {
                    int idx = endIndices[ei];
                    Vector3 baseP = pts[idx];
                    Vector3 outN = outNormals[idx];
                    Vector3 tang = (idx == 0 ? (pts[0] - pts[1]) : (pts[pts.Count - 1] - pts[pts.Count - 2]));
                    tang.y = 0f;
                    tang = tang.sqrMagnitude > 1e-5f ? tang.normalized : Vector3.forward;
                    for (int fb = 0; fb < 7; fb++)
                    {
                        int fSeed = pSeed * 191 + ei * 43 + fb * 13;
                        float along = (fb * 0.26f - 0.32f) + (StrataHash01(fSeed) - 0.5f) * 0.34f;
                        float inward = 0.14f + StrataHash01(fSeed + 3) * 0.64f;
                        Vector3 fp = baseP + tang * along - outN * inward + new Vector3(0f, 0.048f + (fb % 3 == 1 ? 0.095f : 0f), 0f);
                        Quaternion fRot = Quaternion.Euler(
                            (StrataHash01(fSeed + 5) - 0.5f) * 32f,
                            StrataHash01(fSeed + 7) * 180f,
                            (StrataHash01(fSeed + 11) - 0.5f) * 30f);
                        Vector3 fSz = new Vector3(
                            Mathf.Lerp(0.24f, 0.48f, StrataHash01(fSeed + 13)),
                            Mathf.Lerp(0.085f, 0.19f, StrataHash01(fSeed + 17)),
                            Mathf.Lerp(0.30f, 0.60f, StrataHash01(fSeed + 19)));
                        AppendChiseledDryFieldstone(fp, fRot, fSz, fSeed);
                    }
                }

                // 沿墙根内侧湿泥路缘零星散落崩落扁石块
                int toeChips = Mathf.Clamp(Mathf.RoundToInt(totalLen / 1.45f), 3, 9);
                for (int tc = 0; tc < toeChips; tc++)
                {
                    int tSeed = pSeed * 257 + tc * 31;
                    float sPos = Mathf.Lerp(0.45f, totalLen - 0.45f, (tc + 0.4f) / toeChips) + (StrataHash01(tSeed) - 0.5f) * 0.35f;
                    SampleParapetCurve(Mathf.Clamp(sPos, 0.1f, totalLen - 0.1f), out Vector3 tp, out Vector3 tt, out Vector3 tn);
                    Vector3 chipP = tp - tn * Mathf.Lerp(0.28f, 0.58f, StrataHash01(tSeed + 3)) + new Vector3(0f, 0.038f, 0f);
                    Quaternion chipRot = Quaternion.LookRotation(tt, Vector3.up)
                                       * Quaternion.Euler((StrataHash01(tSeed + 5) - 0.5f) * 22f, StrataHash01(tSeed + 7) * 180f, (StrataHash01(tSeed + 11) - 0.5f) * 24f);
                    AppendChiseledDryFieldstone(
                        chipP, chipRot,
                        new Vector3(Mathf.Lerp(0.20f, 0.36f, StrataHash01(tSeed + 13)), Mathf.Lerp(0.065f, 0.13f, StrataHash01(tSeed + 17)), Mathf.Lerp(0.24f, 0.44f, StrataHash01(tSeed + 19))),
                        tSeed);
                }
            }

            BuildDryStoneRuinedParapetZRange(10.4f, 18.2f, 7, -1f, 12101);
            BuildDryStoneRuinedParapetZRange(20.6f, 27.6f, 8, -1f, 12102);
            BuildDryStoneRuinedParapetZRange(29.8f, 39.1f, 9, 35.2f, 12103);
            BuildDryStoneRuinedParapetZRange(48.8f, 63.2f, 8, 55.6f, 12104);

            // 4. 导出与道路外缘精确锁定的万丈深渊层岩绝壁顶线与守望者石像岩嘴中心坐标
            var abyssBrinkList = new List<Vector3>();
            Vector3 bestSpurWorld = new Vector3(74.8f, SummitPlateauY + 0.04f, 41.4f);
            float maxSpurFound = -1f;
            for (int i = 0; i <= lastRoadIdx; i++)
            {
                Vector3 p = densePts[i];
                Vector3 left = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                if (spurExtras[i] > maxSpurFound)
                {
                    maxSpurFound = spurExtras[i];
                    bestSpurWorld = p - left * (baseOuterWidths[i] + spurExtras[i] - 0.72f);
                    bestSpurWorld.y = p.y + 0.045f;
                }
                if (p.x >= 49.0f && (i % 2 == 0 || i == lastRoadIdx))
                {
                    // 深渊主圆柱岩体紧贴崖口基岩裙边下方（轻微随岩嘴根部外鼓0.55m，岩嘴尖端由专属12.5m斜托岩肋承托）
                    Vector3 bp = p - left * (baseOuterWidths[i] + spurExtras[i] * 0.32f - 0.22f);
                    bp.y = p.y;
                    abyssBrinkList.Add(bp);
                }
            }

            outDensePts = densePts;
            outDenseTang = denseTang;
            outBaseOuterWidths = baseOuterWidths;
            outSpurExtras = spurExtras;
            outLastRoadIdx = lastRoadIdx;
            outAbyssCliffBrinkPts = abyssBrinkList.ToArray();
            outWatcherSpurWorldPos = bestSpurWorld;

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisGorgeMortar, 0);
            mesh.SetTriangles(trisCCurveMud, 1);
            mesh.SetTriangles(trisSlabs, 2);
            mesh.SetTriangles(trisParapet, 3);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>构建窄峡谷至C形贴山悬崖路的三维石板泥路与干砌断垣场景节点。</summary>
        private static GameObject CreateRefinedCCurveRoadDeck(
            Transform parent,
            string objName,
            out List<Vector3> outDensePts,
            out List<Vector3> outDenseTang,
            out List<float> outBaseOuterWidths,
            out List<float> outSpurExtras,
            out int outLastRoadIdx,
            out Vector3[] outAbyssCliffBrinkPts,
            out Vector3 outWatcherSpurWorldPos)
        {
            Mesh mesh = RebuildRefinedCCurveRoadDeckMeshAsset(
                out outDensePts,
                out outDenseTang,
                out outBaseOuterWidths,
                out outSpurExtras,
                out outLastRoadIdx,
                out outAbyssCliffBrinkPts,
                out outWatcherSpurWorldPos);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateDarkCreviceMortarMaterial(),
                GetOrCreateCCurveWetMudGroundMaterial(),
                GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false),
                GetOrCreateCCurveDryStoneParapetMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建C形贴山悬崖路定稿方案2的一体化层状基岩崖台与内侧5级折裂黑岩矮阶网格（绑定AshStrataCliff层理岩石着色器）：
        /// 1. 外侧整圈0.95米宽裸露折裂黑岩崖唇及向下4.4米厚的4级粗犷水平层岩挑台，并在Z≈41.4m守望者岩嘴正下方延伸12.5米深62度斜收竖向承托岩肋（零浮空薄桥板、零平底石脚）；
        /// 2. 鹰嘴悬岩正下方（Z=33.8..48.5m）靠山内侧5级参差错缝的层状折裂黑板岩矮阶（1:1还原定稿视角1、视角3与视角4内侧岩阶地标）。
        /// </summary>
        private static GameObject CreateCCurveMonolithicBedrockLedgeAndShelves(
            Transform parent,
            string objName,
            List<Vector3> densePts,
            List<Vector3> denseTang,
            List<float> baseOuterWidths,
            List<float> spurExtras,
            int lastRoadIdx)
        {
            Mesh mesh = RebuildCCurveMonolithicBedrockLedgeMeshAsset(
                densePts,
                denseTang,
                baseOuterWidths,
                spurExtras,
                lastRoadIdx);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffDoubleSidedMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>生成或原地刷新C形贴山悬崖路外侧厚实层岩崖台与内侧5级黑岩矮阶网格资产，补齐崖台底面深嵌回封板与首尾实心端盖以消除斜视薄壳感。</summary>
        internal static Mesh RebuildCCurveMonolithicBedrockLedgeMeshAsset(
            List<Vector3> densePts,
            List<Vector3> denseTang,
            List<float> baseOuterWidths,
            List<float> spurExtras,
            int lastRoadIdx)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CCurve_1to1_MonolithicBedrockLedge";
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
            var uvs = new List<Vector2>();
            var strata = new List<Vector4>();
            var colors = new List<Color>();
            var tris = new List<int>();

            void AddRockQuadHard(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredOut, float arcS, float bedH, float aoTop, float aoBot, float tone01)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-9f)
                {
                    return;
                }
                bool flip = Vector3.Dot(cross, desiredOut) < 0f;
                Vector3 v0 = p0;
                Vector3 v1 = flip ? p3 : p1;
                Vector3 v2 = p2;
                Vector3 v3 = flip ? p1 : p3;

                int baseIdx = verts.Count;
                Vector3[] quadV = { v0, v1, v2, v3 };
                float minY = Mathf.Min(Mathf.Min(v0.y, v1.y), Mathf.Min(v2.y, v3.y));
                float maxY = Mathf.Max(Mathf.Max(v0.y, v1.y), Mathf.Max(v2.y, v3.y));
                float spanY = Mathf.Max(0.18f, maxY - minY);

                for (int k = 0; k < 4; k++)
                {
                    Vector3 vp = quadV[k];
                    float frac = Mathf.Clamp01((vp.y - minY) / spanY);
                    float ao = Mathf.Lerp(aoBot, aoTop, frac);
                    verts.Add(vp);
                    uvs.Add(new Vector2(arcS * 0.22f + (k == 1 || k == 2 ? 0.35f : 0f), vp.y * 0.24f));
                    strata.Add(new Vector4(arcS, frac * bedH, (1f - frac) * bedH, bedH));
                    colors.Add(new Color(ao, tone01, frac, 0f));
                }
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
            }

            // 1. 外侧裸露基岩崖唇、厚实岩凿层岩崖台、深嵌底面回封岩腹与守望者窄岩嘴下方深斜托岩肋
            int startIdx = 0;
            for (int i = 0; i <= lastRoadIdx; i++)
            {
                if (densePts[i].x >= 48.5f && densePts[i].z >= 3.5f)
                {
                    startIdx = i;
                    break;
                }
            }

            int count = lastRoadIdx - startIdx + 1;
            if (count >= 3)
            {
                const int ringCount = 8; // 0:泥内底封, 1:崖唇内缘, 2:崖口折棱, 3..5:三级层岩阶唇, 6:斜收下缘, 7:向山体内缩深嵌底封根部
                var gridPts = new Vector3[count, ringCount];
                var arcArr = new float[count];
                float runArc = 0f;

                for (int k = 0; k < count; k++)
                {
                    int idx = startIdx + k;
                    Vector3 p = densePts[idx];
                    if (k > 0)
                    {
                        runArc += Vector3.Distance(densePts[idx - 1], p);
                    }
                    arcArr[k] = runArc;

                    Vector3 left = new Vector3(-denseTang[idx].z, 0f, denseTang[idx].x);
                    Vector3 outDir = -left;
                    float baseOut = baseOuterWidths[idx];
                    float spur = spurExtras[idx];
                    float spur01 = Mathf.Clamp01(spur / 1.72f);

                    float n1 = (CliffValueNoise2D(runArc * 0.55f, 1.4f, 18101) - 0.5f) * 0.24f;
                    float n2 = (CliffValueNoise2D(runArc * 1.15f, 3.2f, 18127) - 0.5f) * 0.18f;
                    float lipTopY = p.y + 0.036f + n2 * 0.16f + spur01 * 0.015f;
                    if (spur01 > 0.65f)
                    {
                        lipTopY = p.y + 0.045f;
                    }

                    float innerStartOut = baseOut - 0.86f;
                    float brinkOut = baseOut + spur + n1 * (1f - spur01 * 0.6f);
                    // 正常崖段向下厚凿6.85米并向山体内部回折2.65米封底，彻底覆盖下方深渊岩壁起伏顶口，杜绝任何仰视/斜视薄边空隙
                    float totalDrop = Mathf.Lerp(6.85f, 13.20f, spur01);

                    gridPts[k, 0] = p + outDir * (innerStartOut - 0.45f) + new Vector3(0f, -0.85f, 0f);
                    gridPts[k, 1] = p + outDir * innerStartOut + new Vector3(0f, -0.020f, 0f);
                    gridPts[k, 2] = p + outDir * brinkOut + new Vector3(0f, lipTopY - p.y, 0f);
                    gridPts[k, 3] = p + outDir * (brinkOut + 0.16f + n2 * 0.5f - spur01 * 0.22f) + new Vector3(0f, -totalDrop * 0.20f, 0f);
                    gridPts[k, 4] = p + outDir * (brinkOut + 0.28f - n1 * 0.6f - spur01 * 0.58f) + new Vector3(0f, -totalDrop * 0.44f, 0f);
                    gridPts[k, 5] = p + outDir * (brinkOut - 0.06f + n2 * 0.6f - spur01 * 1.05f) + new Vector3(0f, -totalDrop * 0.70f, 0f);
                    gridPts[k, 6] = p + outDir * (baseOut - 0.88f) + new Vector3(0f, -totalDrop, 0f);
                    gridPts[k, 7] = p + outDir * (baseOut - 2.65f) + new Vector3(0f, -totalDrop - 0.65f, 0f);
                }

                for (int k = 0; k < count - 1; k++)
                {
                    int idx = startIdx + k;
                    Vector3 outDir = new Vector3(denseTang[idx].z, 0f, -denseTang[idx].x);
                    float sMid = (arcArr[k] + arcArr[k + 1]) * 0.5f;
                    float tone = StrataHash01(18200 + (k / 3) * 29);

                    AddRockQuadHard(gridPts[k, 0], gridPts[k + 1, 0], gridPts[k + 1, 1], gridPts[k, 1], Vector3.up - outDir * 0.5f, sMid, 1.1f, 0.85f, 0.55f, tone);
                    AddRockQuadHard(gridPts[k, 1], gridPts[k + 1, 1], gridPts[k + 1, 2], gridPts[k, 2], Vector3.up, sMid, 1.2f, 0.96f, 0.84f, tone);
                    AddRockQuadHard(gridPts[k, 2], gridPts[k + 1, 2], gridPts[k + 1, 3], gridPts[k, 3], outDir, sMid, 1.25f, 0.94f, 0.52f, tone);
                    AddRockQuadHard(gridPts[k, 3], gridPts[k + 1, 3], gridPts[k + 1, 4], gridPts[k, 4], outDir, sMid, 1.35f, 0.90f, 0.46f, StrataHash01(18300 + (k / 2) * 31));
                    AddRockQuadHard(gridPts[k, 4], gridPts[k + 1, 4], gridPts[k + 1, 5], gridPts[k, 5], outDir, sMid, 1.45f, 0.88f, 0.44f, StrataHash01(18400 + (k / 3) * 37));
                    AddRockQuadHard(gridPts[k, 5], gridPts[k + 1, 5], gridPts[k + 1, 6], gridPts[k, 6], outDir + Vector3.down * 0.45f, sMid, 1.45f, 0.82f, 0.38f, tone);
                    AddRockQuadHard(gridPts[k, 6], gridPts[k + 1, 6], gridPts[k + 1, 7], gridPts[k, 7], Vector3.down - outDir * 0.35f, sMid, 1.35f, 0.55f, 0.25f, tone);
                }

                // 首尾两端实心岩石断面封口，彻底杜绝从峡谷口或广场交界斜看时露出空心断面
                int[] capEnds = { 0, count - 1 };
                for (int ce = 0; ce < capEnds.Length; ce++)
                {
                    int ek = capEnds[ce];
                    Vector3 capDir = (ek == 0) ? -denseTang[startIdx] : denseTang[startIdx + ek];
                    float capArc = arcArr[ek];
                    AddRockQuadHard(gridPts[ek, 0], gridPts[ek, 1], gridPts[ek, 2], gridPts[ek, 7], capDir, capArc, 1.4f, 0.80f, 0.35f, 0.45f);
                    AddRockQuadHard(gridPts[ek, 7], gridPts[ek, 2], gridPts[ek, 4], gridPts[ek, 6], capDir, capArc, 1.4f, 0.78f, 0.32f, 0.45f);
                    AddRockQuadHard(gridPts[ek, 2], gridPts[ek, 3], gridPts[ek, 5], gridPts[ek, 4], capDir, capArc, 1.4f, 0.82f, 0.40f, 0.45f);
                }
            }

            // 2. 鹰嘴悬岩正下方（Z=33.8..48.5m）靠山内侧5级层状折裂黑板岩矮阶（1:1对齐定稿方案2视角1、视角3与视角4！）
            (float zMin, float zMax, float frontLeftIn, float topRise)[] shelfTiers =
            {
                (33.8f, 48.5f, 1.78f, 0.34f),
                (34.6f, 47.8f, 2.10f, 0.72f),
                (35.4f, 47.0f, 2.42f, 1.12f),
                (36.2f, 46.2f, 2.74f, 1.54f),
                (37.1f, 45.3f, 3.06f, 1.98f)
            };

            for (int t = 0; t < shelfTiers.Length; t++)
            {
                var st = shelfTiers[t];
                float botRise = (t == 0) ? -0.18f : (shelfTiers[t - 1].topRise - 0.06f);
                var fTop = new List<Vector3>();
                var fBot = new List<Vector3>();
                var bTop = new List<Vector3>();
                var bBot = new List<Vector3>();
                var outDirs = new List<Vector3>();
                var sVals = new List<float>();

                float tierArc = 0f;
                for (int i = 0; i <= lastRoadIdx; i++)
                {
                    Vector3 p = densePts[i];
                    if (p.z < st.zMin || p.z > st.zMax)
                    {
                        continue;
                    }
                    if (fTop.Count > 0)
                    {
                        tierArc += Vector3.Distance(densePts[i - 1], p);
                    }
                    Vector3 leftIn = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                    int nSeed = 18600 + t * 131 + i * 23;
                    // 每级岩阶前唇带天然折裂锯齿与斜向层板倾角，首尾向山壁自然退收避免方盒感
                    float endTuck = 0.48f * (1f - Smoothstep(st.zMin, st.zMin + 1.35f, p.z) * Smoothstep(st.zMax, st.zMax - 1.35f, p.z));
                    float frontJag = (StrataHash01(nSeed) - 0.5f) * 0.28f + Mathf.Sin(i * 0.85f + t * 1.4f) * 0.10f;
                    float yJag = (StrataHash01(nSeed + 7) - 0.5f) * 0.07f;

                    float frontIn = st.frontLeftIn + endTuck + frontJag;
                    const float backIn = 4.06f;

                    fTop.Add(p + leftIn * frontIn + new Vector3(0f, st.topRise + yJag, 0f));
                    fBot.Add(p + leftIn * (frontIn + 0.07f) + new Vector3(0f, botRise, 0f));
                    bTop.Add(p + leftIn * backIn + new Vector3(0f, st.topRise + 0.04f, 0f));
                    bBot.Add(p + leftIn * backIn + new Vector3(0f, botRise, 0f));
                    outDirs.Add(-leftIn);
                    sVals.Add(tierArc);
                }

                if (fTop.Count < 2)
                {
                    continue;
                }
                float tierTone = StrataHash01(18800 + t * 47);
                for (int k = 0; k < fTop.Count - 1; k++)
                {
                    float sM = (sVals[k] + sVals[k + 1]) * 0.5f;
                    Vector3 roadFacing = outDirs[k];
                    // 台阶顶面（朝上）与折裂前立面（朝路心）
                    AddRockQuadHard(bTop[k], bTop[k + 1], fTop[k + 1], fTop[k], Vector3.up, sM, 0.45f, 0.94f, 0.78f, tierTone);
                    AddRockQuadHard(fTop[k], fTop[k + 1], fBot[k + 1], fBot[k], roadFacing, sM, 0.45f, 0.90f, 0.36f, tierTone);
                }
                // 首尾两侧封闭断面
                Vector3 startTang = (fTop[0] - fTop[1]).normalized;
                Vector3 endTang = (fTop[fTop.Count - 1] - fTop[fTop.Count - 2]).normalized;
                int last = fTop.Count - 1;
                AddRockQuadHard(bTop[0], fTop[0], fBot[0], bBot[0], startTang, 0f, 0.45f, 0.85f, 0.40f, tierTone);
                AddRockQuadHard(fTop[last], bTop[last], bBot[last], fBot[last], endTang, sVals[last], 0.45f, 0.85f, 0.40f, tierTone);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, strata);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 构建C形悬崖路靠山墙根崩落堆积的多棱角劈裂黑灰板岩碎石群（对应定稿视角2左前景与视角4右前景墙根乱石堆，使用同款AshStrataCliff层岩材质）。
        /// </summary>
        /// <summary>生成或原地刷新C形悬崖路靠山墙根多棱角劈裂黑灰板岩碎石群Mesh资产，保证各劈裂切面平整且块体错落不重叠。</summary>
        internal static Mesh RebuildCCurveAngularSlateTalusClusterMeshAsset(
            string assetSuffix,
            (Vector3 worldCenter, Vector3 dims, Vector3 eulerDeg)[] rockSpecs)
        {
            if (rockSpecs == null || rockSpecs.Length == 0)
            {
                return null;
            }
            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = "CoA_CCurve_Talus_" + assetSuffix;
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            var verts = new List<Vector3>(rockSpecs.Length * 24);
            var uvs = new List<Vector2>(rockSpecs.Length * 24);
            var strata = new List<Vector4>(rockSpecs.Length * 24);
            var colors = new List<Color>(rockSpecs.Length * 24);
            var tris = new List<int>(rockSpecs.Length * 36);

            void AddFacet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outDir, float sVal, float tone)
            {
                Vector3 cr = Vector3.Cross(b - a, c - a);
                if (cr.sqrMagnitude < 1e-9f) return;
                bool flip = Vector3.Dot(cr, outDir) < 0f;
                Vector3[] q = { a, flip ? d : b, c, flip ? b : d };
                int bi = verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(q[k]);
                    uvs.Add(new Vector2(q[k].x * 0.35f, q[k].z * 0.35f));
                    strata.Add(new Vector4(sVal + k * 0.2f, 0.35f, 0.35f, 0.75f));
                    colors.Add(new Color(k >= 2 ? 0.92f : 0.64f, tone, 0.5f, 0f));
                }
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2);
                tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
            }

            for (int r = 0; r < rockSpecs.Length; r++)
            {
                var sp = rockSpecs[r];
                int hSeed = 19700 + r * 37;
                Quaternion rot = Quaternion.Euler(sp.eulerDeg);
                float hx = sp.dims.x * 0.5f;
                float hy = sp.dims.y * 0.5f;
                float hz = sp.dims.z * 0.5f;
                float tone = StrataHash01(hSeed + 3);
                float topTaper = Mathf.Lerp(0.64f, 0.88f, StrataHash01(hSeed + 5));
                float tiltSlopeX = (StrataHash01(hSeed + 7) - 0.5f) * (hy * 0.32f) / Mathf.Max(0.15f, hx);
                float tiltSlopeZ = (StrataHash01(hSeed + 9) - 0.5f) * (hy * 0.32f) / Mathf.Max(0.15f, hz);

                // 采用严格共面顶底斜切平面与凸四边形底轮廓，避免单角随机高度造成扭曲折面闪烁
                Vector2 BaseCornerXZ(float sx, float sz, int cIdx)
                {
                    float rx = sx * hx * Mathf.Lerp(0.84f, 1.08f, StrataHash01(hSeed + cIdx * 11 + 1));
                    float rz = sz * hz * Mathf.Lerp(0.84f, 1.08f, StrataHash01(hSeed + cIdx * 17 + 5));
                    return new Vector2(rx, rz);
                }

                Vector2 c0 = BaseCornerXZ(-1f, -1f, 0);
                Vector2 c1 = BaseCornerXZ( 1f, -1f, 1);
                Vector2 c2 = BaseCornerXZ( 1f,  1f, 2);
                Vector2 c3 = BaseCornerXZ(-1f,  1f, 3);

                Vector3 EvalBot(Vector2 c) => sp.worldCenter + rot * new Vector3(c.x, -hy, c.y);
                Vector3 EvalTop(Vector2 c)
                {
                    Vector2 tc = c * topTaper;
                    float ty = hy + tc.x * tiltSlopeX + tc.y * tiltSlopeZ;
                    return sp.worldCenter + rot * new Vector3(tc.x, ty, tc.y);
                }

                Vector3 b0 = EvalBot(c0);
                Vector3 b1 = EvalBot(c1);
                Vector3 b2 = EvalBot(c2);
                Vector3 b3 = EvalBot(c3);
                Vector3 t0 = EvalTop(c0);
                Vector3 t1 = EvalTop(c1);
                Vector3 t2 = EvalTop(c2);
                Vector3 t3 = EvalTop(c3);

                float sBase = r * 1.7f;
                AddFacet(t0, t3, t2, t1, rot * Vector3.up, sBase, tone);
                AddFacet(b0, b1, b2, b3, rot * Vector3.down, sBase, tone);
                AddFacet(b3, b2, t2, t3, rot * Vector3.forward, sBase, tone);
                AddFacet(b1, b0, t0, t1, rot * Vector3.back, sBase, tone);
                AddFacet(b2, b1, t1, t2, rot * Vector3.right, sBase, tone);
                AddFacet(b0, b3, t3, t0, rot * Vector3.left, sBase, tone);
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, strata);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>沿连续插值的C形悬崖路轨迹生成不扎堆、不与路面石板共面重叠的靠山墙根黑灰板岩碎石规格数组。</summary>
        internal static (Vector3 worldCenter, Vector3 dims, Vector3 eulerDeg)[] BuildCCurveInnerWallTalusSpecs(
            List<Vector3> densePts,
            List<Vector3> denseTang,
            int lastRoadIdx)
        {
            void SampleContinuousAtZ(float targetZ, out Vector3 centerPt, out Vector3 tangXZ, out Vector3 leftInXZ)
            {
                for (int i = 0; i < lastRoadIdx; i++)
                {
                    if (densePts[i].x < 48.0f && densePts[i + 1].x < 48.0f) continue;
                    float z0 = densePts[i].z;
                    float z1 = densePts[i + 1].z;
                    float zMin = Mathf.Min(z0, z1);
                    float zMax = Mathf.Max(z0, z1);
                    if (targetZ >= zMin && targetZ <= zMax && Mathf.Abs(z1 - z0) > 1e-4f)
                    {
                        float t = Mathf.Clamp01((targetZ - z0) / (z1 - z0));
                        centerPt = Vector3.Lerp(densePts[i], densePts[i + 1], t);
                        Vector3 tg = Vector3.Lerp(denseTang[i], denseTang[i + 1], t);
                        tg.y = 0f;
                        tangXZ = tg.sqrMagnitude > 1e-5f ? tg.normalized : denseTang[i];
                        leftInXZ = new Vector3(-tangXZ.z, 0f, tangXZ.x);
                        return;
                    }
                }

                int bestIdx = 0;
                float bestDz = float.MaxValue;
                for (int i = 0; i <= lastRoadIdx; i++)
                {
                    if (densePts[i].x < 48.0f) continue;
                    float dz = Mathf.Abs(densePts[i].z - targetZ);
                    if (dz < bestDz)
                    {
                        bestDz = dz;
                        bestIdx = i;
                    }
                }
                centerPt = densePts[bestIdx];
                tangXZ = denseTang[bestIdx];
                leftInXZ = new Vector3(-tangXZ.z, 0f, tangXZ.x);
            }

            var talusSpecs = new List<(Vector3, Vector3, Vector3)>();
            var placedFootprints = new List<(Vector2 xz, float radius)>();

            bool TryRegisterRock(Vector3 worldPos, Vector3 dims, Vector3 eulerDeg, float extraClearance)
            {
                // 按块体最大外接旋转半径做严格二维圆盘排斥，确保弯道内弧与前后碎石之间100%零穿插、零共面闪烁
                float radXZ = 0.5f * Mathf.Sqrt(dims.x * dims.x + dims.z * dims.z) * 1.10f;
                Vector2 candXZ = new Vector2(worldPos.x, worldPos.z);
                for (int p = 0; p < placedFootprints.Count; p++)
                {
                    float minDist = radXZ + placedFootprints[p].radius + extraClearance;
                    if ((placedFootprints[p].xz - candXZ).sqrMagnitude < minDist * minDist)
                    {
                        return false;
                    }
                }
                placedFootprints.Add((candXZ, radXZ));
                talusSpecs.Add((worldPos, dims, eulerDeg));
                return true;
            }

            void AppendBand(float zStart, float zEnd, int seedOffset)
            {
                int steps = Mathf.Max(2, Mathf.RoundToInt((zEnd - zStart) / 1.82f));
                for (int s = 0; s <= steps; s++)
                {
                    float z = Mathf.Lerp(zStart, zEnd, s / (float)steps);
                    SampleContinuousAtZ(z, out Vector3 cPt, out Vector3 cTang, out Vector3 cLeftIn);
                    int tSeed = seedOffset + s * 41;
                    float baseYaw = Mathf.Atan2(cTang.x, cTang.z) * Mathf.Rad2Deg;

                    // 紧贴靠山墙根的大中尺度棱角断岩块（外沿恒在sLeft>=2.35m泥坡区，底部深埋泥下18厘米，彼此保持不少于10厘米净距）
                    float bigIn = Mathf.Lerp(2.86f, 3.24f, StrataHash01(tSeed + 1));
                    Vector3 bigSz = new Vector3(
                        Mathf.Lerp(0.68f, 0.94f, StrataHash01(tSeed + 3)),
                        Mathf.Lerp(0.52f, 0.88f, StrataHash01(tSeed + 5)),
                        Mathf.Lerp(0.64f, 0.90f, StrataHash01(tSeed + 7)));
                    Vector3 bigPos = cPt + cLeftIn * bigIn + new Vector3(0f, 0.08f + bigSz.y * 0.32f, 0f);
                    Vector3 bigRot = new Vector3(
                        (StrataHash01(tSeed + 9) - 0.5f) * 22f,
                        baseYaw + 18f + StrataHash01(tSeed + 11) * 145f,
                        (StrataHash01(tSeed + 13) - 0.5f) * 20f);
                    TryRegisterRock(bigPos, bigSz, bigRot, 0.10f);

                    // 沿墙根空档前移错位点缀中小棱角碎石块（严格位于石板内缘1.98m之外且与大石块保持独立净距，绝不扎堆重叠）
                    for (int sub = 0; sub < 2; sub++)
                    {
                        int uSeed = tSeed + 19 + sub * 17;
                        float midIn = Mathf.Lerp(2.30f, 2.54f, StrataHash01(uSeed + 1));
                        float alongOff = (sub == 0 ? -0.58f : 0.58f) + (StrataHash01(uSeed + 3) - 0.5f) * 0.16f;
                        Vector3 candPos = cPt + cTang * alongOff + cLeftIn * midIn;
                        if (candPos.z > 33.15f && candPos.z < 49.25f)
                        {
                            continue;
                        }
                        Vector3 smSz = new Vector3(
                            Mathf.Lerp(0.30f, 0.46f, StrataHash01(uSeed + 5)),
                            Mathf.Lerp(0.24f, 0.42f, StrataHash01(uSeed + 7)),
                            Mathf.Lerp(0.28f, 0.44f, StrataHash01(uSeed + 9)));
                        candPos.y += 0.04f + smSz.y * 0.34f;
                        Vector3 smRot = new Vector3(
                            (StrataHash01(uSeed + 11) - 0.5f) * 24f,
                            StrataHash01(uSeed + 13) * 360f,
                            (StrataHash01(uSeed + 15) - 0.5f) * 24f);
                        TryRegisterRock(candPos, smSz, smRot, 0.09f);
                    }
                }
            }

            AppendBand(15.0f, 32.6f, 25100);
            AppendBand(49.55f, 61.2f, 26300);
            return talusSpecs.ToArray();
        }

        /// <summary>
        /// 构建C形悬崖路靠山墙根崩落堆积的多棱角劈裂黑灰板岩碎石群（对应定稿视角2左前景与视角4右前景墙根乱石堆，使用同款AshStrataCliff层岩材质）。
        /// </summary>
        private static GameObject CreateCCurveAngularSlateTalusCluster(
            Transform parent,
            string objName,
            string assetSuffix,
            (Vector3 worldCenter, Vector3 dims, Vector3 eulerDeg)[] rockSpecs)
        {
            Mesh mesh = RebuildCCurveAngularSlateTalusClusterMeshAsset(assetSuffix, rockSpecs);
            if (mesh == null)
            {
                return null;
            }

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            return go;
        }

        /// <summary>生成或原地刷新窄峡谷与C形悬崖路靠山水密暗板岩封底基座Mesh资产，在路面覆盖带与山巅前庭交界处严格潜伏于泥石层下方杜绝穿插闪烁。</summary>
        internal static Mesh RebuildCCurveInnerMountainBedrockApronMeshAsset()
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_CCurve_InnerMountainBedrockApron";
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
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);

            var ctrl = new List<Vector3>
            {
                new Vector3(17.0f, 0.03f, -0.52f),
                new Vector3(33.0f, 0.25f, -0.45f)
            };
            for (int seg = 2; seg < CCurvePolyline.Length; seg++)
            {
                Vector3 cp = CCurvePolyline[seg];
                if (seg >= 5) cp.y = SummitPlateauY;
                ctrl.Add(cp);
            }
            ctrl.Add(promOrig + 6.5f * uAx);
            ctrl.Add(promOrig + 11.5f * uAx);

            for (int pass = 0; pass < 2; pass++)
            {
                var next = new List<Vector3>(ctrl.Count * 2) { ctrl[0] };
                for (int i = 0; i < ctrl.Count - 1; i++)
                {
                    if (i > 0) next.Add(Vector3.Lerp(ctrl[i], ctrl[i + 1], 0.25f));
                    if (i < ctrl.Count - 2) next.Add(Vector3.Lerp(ctrl[i], ctrl[i + 1], 0.75f));
                }
                next.Add(ctrl[ctrl.Count - 1]);
                ctrl = next;
            }

            var pathPts = new List<Vector3>();
            var pathLeft = new List<Vector3>();
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector3 a = ctrl[i];
                Vector3 b = ctrl[i + 1];
                int st = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) / 1.6f));
                for (int s = 0; s < st; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, s / (float)st);
                    if (p.z > 26.5f) p.y = SummitPlateauY;
                    else if (p.z > 19.5f) p.y = Mathf.Lerp(0.85f, SummitPlateauY, Smoothstep(19.5f, 26.5f, p.z));
                    Vector3 d = b - a; d.y = 0f; d.Normalize();
                    pathPts.Add(p);
                    pathLeft.Add(new Vector3(-d.z, 0f, d.x));
                }
            }
            pathPts.Add(ctrl[ctrl.Count - 1]);
            pathLeft.Add(pathLeft[pathLeft.Count - 1]);

            // 在路面泥石层内缘（leftIn<=4.18m）及北端山巅前庭铺装交界处严格保持在路表下方16~22厘米，仅在山体内部（r>=6.4m）向上收拢封底，彻底根除全线山壁脚下双层岩石泥土交织闪烁
            int n = pathPts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pathPts[i];
                Vector3 lIn = pathLeft[i];
                float inPlaza = Smoothstep(-2.5f, 3.5f, Vector3.Dot(p - promOrig, uAx));
                float r0 = 2.55f;
                float r1 = Mathf.Lerp(4.22f, 4.85f, inPlaza);
                float r2 = Mathf.Lerp(6.40f, 10.50f, inPlaza);
                float r3 = Mathf.Lerp(11.80f, 16.20f, inPlaza);
                float rockUndul = (CliffValueNoise2D(p.x * 0.24f, p.z * 0.24f, 881) - 0.5f) * 0.10f;

                Vector3[] rowPts =
                {
                    p + lIn * r0 + new Vector3(0f, -6.5f, 0f),
                    p + lIn * r0 + new Vector3(0f, -0.36f, 0f),
                    p + lIn * r1 + new Vector3(0f, Mathf.Lerp(-0.28f, -0.32f, inPlaza), 0f),
                    p + lIn * r2 + new Vector3(0f, Mathf.Lerp(-0.14f + rockUndul * 0.5f, -0.28f, inPlaza), 0f),
                    p + lIn * r3 + new Vector3(0f, Mathf.Lerp(0.56f, -0.22f, inPlaza), 0f),
                    p + lIn * r3 + new Vector3(0f, -7.5f, 0f)
                };
                for (int k = 0; k < 6; k++)
                {
                    verts.Add(rowPts[k]);
                    uvs.Add(new Vector2(rowPts[k].x * 0.34f, rowPts[k].z * 0.34f));
                }
            }
            for (int i = 0; i < n - 1; i++)
            {
                for (int k = 0; k < 5; k++)
                {
                    int a = i * 6 + k;
                    int b = (i + 1) * 6 + k;
                    int c = (i + 1) * 6 + k + 1;
                    int d = i * 6 + k + 1;
                    Vector3 hint = (k == 0) ? (-pathLeft[i]) : ((k == 4) ? pathLeft[i] : Vector3.up);
                    AppendIndexedQuadAutoWinding(tris, verts, a, b, c, d, hint);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 沿窄峡谷双侧山根及C形悬崖路全段靠山内缘生成100%无死角封底的天然折面暗板岩山脚基座：
        /// 前缘潜入三维雕凿石板下绝不穿模上路，向山体内部延伸12米填平所有SM_cliff凹槽与山巅广场入口内角缝隙！
        /// </summary>
        private static GameObject CreateCCurveInnerMountainBedrockApron(Transform parent, string objName)
        {
            Mesh mesh = RebuildCCurveInnerMountainBedrockApronMeshAsset();

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建东侧幽暗窄峡谷与入口双山肩专用的全贯通水平沉积湿黑板岩三维雕刻峭壁：
        /// 从深渊底（Y=-68米）穿过路面连续生长至崖顶（Y≈+29米），细分0.68至1.54米厚天然水平板岩层与错缝凿切块面；
        /// 在每一列顶点向上扫描时强制执行不小于54度斜向岩托约束，使任何外凸岩层下方均由斜向生长的天然岩肩承托，从几何上彻底杜绝悬空平底“石头脚”。
        /// </summary>
        private static GameObject CreateSlotCanyonStrataWall(
            Transform parent,
            string assetName,
            Vector3[] basePath,
            Vector3 outwardHintXZ,
            float defaultCrestHeight,
            float backingDepthMeters,
            float bottomExtendMeters,
            int seed,
            Material wallMat,
            float targetAbsoluteCrestY = float.NaN,
            bool mossyForestTopCap = false,
            float crestWaveScale = 1.0f)
        {
            if (basePath == null || basePath.Length < 2)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            // 1. 先对折线转角做两轮平滑倒角，再按0.34米间距均匀重采样，使水平层缝与块间节理折面锐利干净
            var ctrl = new List<Vector3>(basePath);
            for (int pass = 0; pass < 2; pass++)
            {
                var next = new List<Vector3>(ctrl.Count * 2) { ctrl[0] };
                for (int i = 0; i < ctrl.Count - 1; i++)
                {
                    next.Add(Vector3.Lerp(ctrl[i], ctrl[i + 1], 0.25f));
                    next.Add(Vector3.Lerp(ctrl[i], ctrl[i + 1], 0.75f));
                }
                next.Add(ctrl[ctrl.Count - 1]);
                ctrl = next;
            }

            var pathPts = new List<Vector3> { ctrl[0] };
            var arcDist = new List<float> { 0f };
            float accumS = 0f;
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector3 a = ctrl[i];
                Vector3 b = ctrl[i + 1];
                float segLen = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                int steps = Mathf.Max(1, Mathf.RoundToInt(segLen / 0.34f));
                for (int st = 1; st <= steps; st++)
                {
                    Vector3 p = Vector3.Lerp(a, b, st / (float)steps);
                    accumS += segLen / steps;
                    pathPts.Add(p);
                    arcDist.Add(accumS);
                }
            }

            int nCols = pathPts.Count;
            Vector3 hintN = new Vector3(outwardHintXZ.x, 0f, outwardHintXZ.z).normalized;
            var outNormals = new Vector3[nCols];
            int midCol = nCols / 2;
            {
                Vector3 pPrev = pathPts[Mathf.Max(0, midCol - 1)];
                Vector3 pNext = pathPts[Mathf.Min(nCols - 1, midCol + 1)];
                Vector3 tang = pNext - pPrev; tang.y = 0f;
                if (tang.sqrMagnitude < 1e-5f) tang = Vector3.right;
                tang.Normalize();
                Vector3 n1 = new Vector3(-tang.z, 0f, tang.x);
                outNormals[midCol] = (Vector3.Dot(n1, hintN) >= 0f) ? n1 : -n1;
            }
            for (int i = midCol + 1; i < nCols; i++)
            {
                Vector3 tang = pathPts[Mathf.Min(nCols - 1, i + 1)] - pathPts[i - 1]; tang.y = 0f;
                if (tang.sqrMagnitude < 1e-5f) tang = Vector3.right;
                tang.Normalize();
                Vector3 n1 = new Vector3(-tang.z, 0f, tang.x);
                outNormals[i] = (Vector3.Dot(n1, outNormals[i - 1]) >= 0f) ? n1 : -n1;
            }
            for (int i = midCol - 1; i >= 0; i--)
            {
                Vector3 tang = pathPts[i + 1] - pathPts[Mathf.Max(0, i - 1)]; tang.y = 0f;
                if (tang.sqrMagnitude < 1e-5f) tang = Vector3.right;
                tang.Normalize();
                Vector3 n1 = new Vector3(-tang.z, 0f, tang.x);
                outNormals[i] = (Vector3.Dot(n1, outNormals[i + 1]) >= 0f) ? n1 : -n1;
            }
            for (int pass = 0; pass < 3; pass++)
            {
                var smoothed = new Vector3[nCols];
                smoothed[0] = outNormals[0];
                smoothed[nCols - 1] = outNormals[nCols - 1];
                for (int i = 1; i < nCols - 1; i++)
                {
                    smoothed[i] = (outNormals[i - 1] + outNormals[i] * 2f + outNormals[i + 1]).normalized;
                }
                outNormals = smoothed;
            }

            // 2. 预生成自Y=-12米至Y=+48米的不等厚沉积板岩层序（窄峡谷采用1.55~4.10m与两侧山崖体量对齐，山巅B1马蹄形板岩采用0.85~1.75m紧密错缝折裂板岩消除光滑三台阶看台感！）
            var bedEdges = new List<float> { -12.0f };
            int bedSeedCursor = 0;
            while (bedEdges[bedEdges.Count - 1] < 48.0f)
            {
                float rType = StrataHash01(seed * 31 + bedSeedCursor * 17 + 5);
                float bedH;
                if (mossyForestTopCap)
                {
                    bedH = Mathf.Lerp(0.82f, 1.78f, StrataHash01(seed * 43 + bedSeedCursor * 23 + 11));
                }
                else if (rType < 0.36f)
                {
                    bedH = Mathf.Lerp(2.90f, 4.10f, StrataHash01(seed * 43 + bedSeedCursor * 23 + 11));
                }
                else if (rType < 0.80f)
                {
                    bedH = Mathf.Lerp(2.05f, 2.95f, StrataHash01(seed * 59 + bedSeedCursor * 29 + 19));
                }
                else
                {
                    bedH = Mathf.Lerp(1.55f, 2.05f, StrataHash01(seed * 71 + bedSeedCursor * 37 + 23));
                }
                bedEdges.Add(bedEdges[bedEdges.Count - 1] + bedH);
                bedSeedCursor++;
            }
            int bedCount = bedEdges.Count - 1;

            var bedJointS = new List<float>[bedCount];
            var bedShelfOffset = new float[bedCount];
            float runShelf = 0f;
            for (int b = 0; b < bedCount; b++)
            {
                float dShelf = (StrataHash01(seed * 67 + b * 41 + 9) - 0.48f) * (mossyForestTopCap ? 0.65f : 0.95f);
                runShelf = Mathf.Clamp(runShelf * 0.66f + dShelf, -0.92f, 1.12f);
                bedShelfOffset[b] = runShelf;

                var joints = new List<float> { -10.0f + StrataHash01(seed * 53 + b * 29) * 5.2f };
                int jIdx = 0;
                while (joints[joints.Count - 1] < accumS + 16.0f)
                {
                    float wRand = StrataHash01(seed * 97 + b * 131 + jIdx * 19);
                    float minW = mossyForestTopCap ? 2.15f : 4.60f;
                    float maxW = mossyForestTopCap ? 5.20f : 10.80f;
                    joints.Add(joints[joints.Count - 1] + Mathf.Lerp(minW, maxW, wRand));
                    jIdx++;
                }
                bedJointS[b] = joints;
            }

            var macroCenters = new List<float>();
            float macroCursor = -8.0f;
            int mIdx = 0;
            while (macroCursor < accumS + 14.0f)
            {
                float mw = mossyForestTopCap
                    ? Mathf.Lerp(3.8f, 7.6f, StrataHash01(seed + mIdx * 89 + 17))
                    : Mathf.Lerp(6.0f, 12.4f, StrataHash01(seed + mIdx * 89 + 17));
                macroCursor += mw * 0.5f;
                macroCenters.Add(macroCursor);
                macroCursor += mw * 0.5f;
                mIdx++;
            }
            var macroProj = new float[macroCenters.Count];
            var macroFaultY = new float[macroCenters.Count];
            for (int c = 0; c < macroCenters.Count; c++)
            {
                macroProj[c] = Mathf.Lerp(-0.65f, 1.35f, StrataHash01(seed + c * 47 + 7));
                macroFaultY[c] = (StrataHash01(seed + c * 73 + 13) - 0.5f) * 3.80f;
            }

            // 3. 构建纵向高程分布：路面以下1.2米至-68米用8档深渊层封闭山底，路面-1.2米至崖顶按0.24米高密采样雕刻大尺度块状层岩
            float[] abyssOffsets = { -bottomExtendMeters, -50.0f, -36.0f, -24.0f, -14.0f, -7.2f, -3.2f, -1.45f };
            const int surfaceRows = 128;
            int nRows = abyssOffsets.Length + surfaceRows;

            var colY = new float[nCols, nRows];
            var colDisp = new float[nCols, nRows];
            var colStrata = new Vector4[nCols, nRows];
            var colTone = new float[nCols, nRows];
            var colBFrac = new float[nCols, nRows];
            var colSeamDepth = new float[nCols, nRows];

            for (int i = 0; i < nCols; i++)
            {
                Vector3 bp = pathPts[i];
                float s = arcDist[i];
                float crestWave = ((CliffValueNoise2D(s * 0.085f, 1.7f, seed + 11) - 0.5f) * 3.1f
                                + (CliffValueNoise2D(s * 0.22f, 5.3f, seed + 29) - 0.5f) * 1.25f) * crestWaveScale;
                float effectiveAbsCrest = targetAbsoluteCrestY;
                if (mossyForestTopCap && !float.IsNaN(targetAbsoluteCrestY))
                {
                    Vector3 backProbe = bp - outNormals[i] * 2.2f;
                    float backTerrainY = EvaluateWorldHeight(backProbe.x, backProbe.z);
                    if (backTerrainY > targetAbsoluteCrestY)
                    {
                        effectiveAbsCrest = backTerrainY - 0.06f;
                    }
                }
                float baseRelCrest = !float.IsNaN(effectiveAbsCrest)
                    ? Mathf.Max(3.5f, effectiveAbsCrest - bp.y)
                    : defaultCrestHeight;
                if (mossyForestTopCap && i > nCols * 0.82f)
                {
                    float endT = (i - nCols * 0.82f) / (nCols * 0.18f);
                    baseRelCrest -= endT * endT * 1.85f;
                }
                float crestH = baseRelCrest + crestWave;
                float inGorge = mossyForestTopCap ? 0.45f : (Smoothstep(18.0f, 22.5f, bp.x) * (1.0f - Smoothstep(46.8f, 52.8f, bp.x)));
                float startFeather = mossyForestTopCap ? Mathf.Lerp(0.12f, 1.0f, Smoothstep(0.0f, 12.5f, s)) : 1.0f;
                float reliefScale = Mathf.Lerp(1.35f, 0.88f, inGorge) * startFeather;

                float strataDip = Mathf.Sin(s * 0.075f + seed * 0.13f) * 0.48f
                                + (CliffValueNoise2D(s * 0.095f, 3.9f, seed + 47) - 0.5f) * 0.85f;

                for (int j = 0; j < nRows; j++)
                {
                    float relY;
                    if (j < abyssOffsets.Length)
                    {
                        relY = abyssOffsets[j];
                    }
                    else
                    {
                        float tSurf = (j - abyssOffsets.Length) / (float)(surfaceRows - 1);
                        relY = Mathf.Lerp(-1.20f, crestH, tSurf);
                    }
                    float wy = bp.y + relY;
                    colY[i, j] = wy;

                    // 查找所属竖向棱角岩柱单元与柱间裂谷
                    float sMacro = s + (CliffValueNoise2D(s * 0.08f, wy * 0.05f, seed + 109) - 0.5f) * 1.6f;
                    int mc1 = 0, mc2 = 0;
                    float md1 = float.MaxValue, md2 = float.MaxValue;
                    for (int c = 0; c < macroCenters.Count; c++)
                    {
                        float d = Mathf.Abs(sMacro - macroCenters[c]);
                        if (d < md1) { md2 = md1; mc2 = mc1; md1 = d; mc1 = c; }
                        else if (d < md2) { md2 = d; mc2 = c; }
                    }
                    float macroEdgeDist = Mathf.Abs(md2 - md1) * 0.5f;
                    float macroBlendT = 0.5f * (1f - Smoothstep(0f, 0.72f, macroEdgeDist));
                    float colProj = Mathf.Lerp(macroProj[mc1], macroProj[mc2], macroBlendT) * reliefScale;
                    float colFault = Mathf.Lerp(macroFaultY[mc1], macroFaultY[mc2], macroBlendT);
                    float majorFaultCleft = (1f - Smoothstep(0f, 0.76f, macroEdgeDist)) * 0.62f * reliefScale;

                    float warpedY = wy + strataDip + colFault + (CliffValueNoise2D(s * 0.11f, wy * 0.06f, seed + 61) - 0.5f) * 1.15f;
                    int bIdx = 0;
                    for (int b = 0; b < bedCount; b++)
                    {
                        if (warpedY >= bedEdges[b] && warpedY <= bedEdges[b + 1])
                        {
                            bIdx = b;
                            break;
                        }
                        if (warpedY > bedEdges[b + 1])
                        {
                            bIdx = b;
                        }
                    }

                    float bedBot = bedEdges[bIdx];
                    float bedTop = bedEdges[bIdx + 1];
                    float bedThick = Mathf.Max(0.50f, bedTop - bedBot);
                    float yInBed = Mathf.Max(0f, warpedY - bedBot);
                    float yToTop = Mathf.Max(0f, bedTop - warpedY);
                    float bFrac = Mathf.Clamp01(yInBed / bedThick);

                    List<float> joints = bedJointS[bIdx];
                    float sShifted = s + (wy - bedBot) * ((StrataHash01(seed + bIdx * 41) - 0.5f) * 0.42f);
                    int blkIdx = 0;
                    for (int k = 0; k < joints.Count - 1; k++)
                    {
                        if (sShifted >= joints[k] && sShifted <= joints[k + 1])
                        {
                            blkIdx = k;
                            break;
                        }
                    }
                    float jLeft = sShifted - joints[blkIdx];
                    float jRight = joints[Mathf.Min(joints.Count - 1, blkIdx + 1)] - sShifted;
                    float jointDist = Mathf.Max(0f, Mathf.Min(jLeft, jRight));
                    float blkCenterS = 0.5f * (joints[blkIdx] + joints[Mathf.Min(joints.Count - 1, blkIdx + 1)]);

                    int blkSeed = seed * 173 + bIdx * 389 + blkIdx * 79 + mc1 * 17;
                    float blkStep = (bedShelfOffset[bIdx] + Mathf.Lerp(-0.55f, 0.72f, StrataHash01(blkSeed + 3))) * reliefScale;
                    float strikeTilt = (StrataHash01(blkSeed + 11) - 0.5f) * 0.14f;
                    float dipTilt = Mathf.Lerp(-0.08f, 0.22f, StrataHash01(blkSeed + 19));
                    float blkTone = StrataHash01(blkSeed + 29);

                    float seamPinch = 0.52f + 0.48f * CliffValueNoise2D(s * 0.12f + bIdx * 1.9f, bIdx * 0.7f, seed + 83);
                    float hGroove = (1.0f - Smoothstep(0.0f, 0.28f, Mathf.Min(yInBed, yToTop))) * 0.48f * seamPinch * reliefScale;
                    float vGroove = (1.0f - Smoothstep(0.0f, 0.34f, jointDist)) * 0.36f * reliefScale;

                    float spur1 = 1f - Mathf.Abs(CliffValueNoise2D(s * 0.09f + wy * 0.025f, wy * 0.048f, seed + 101) * 2f - 1f);
                    float spur2 = 1f - Mathf.Abs(CliffValueNoise2D(s * 0.21f - wy * 0.040f, wy * 0.095f, seed + 137) * 2f - 1f);
                    float cleavageDisp = ((spur1 - 0.46f) * 0.85f + (spur2 - 0.48f) * 0.42f) * reliefScale;

                    // 窄峡谷内部自高程+2.6米向上微探0.92米收束一线天，同时保持脚下3.9米路面100%通畅
                    float canyonVLean = inGorge
                                      * Smoothstep(2.60f, 18.2f, relY)
                                      * (0.92f + 0.22f * (CliffValueNoise2D(s * 0.10f, wy * 0.07f, seed + 149) - 0.5f))
                                      - inGorge * Smoothstep(22.0f, 29.5f, relY) * 0.38f;

                    float rawDisp = colProj
                                  + blkStep
                                  + (sShifted - blkCenterS) * strikeTilt
                                  + (yInBed - bedThick * 0.42f) * dipTilt
                                  + cleavageDisp
                                  + canyonVLean
                                  - majorFaultCleft
                                  - hGroove
                                  - vGroove;

                    if (relY <= 2.50f)
                    {
                        float lowBlend = Smoothstep(0.45f, 2.50f, relY);
                        float groundedDisp = Mathf.Clamp(rawDisp, -0.18f, 0.32f);
                        float toeFlare = 0.24f + 0.14f * CliffValueNoise2D(s * 0.32f, 1.2f, seed + 177);
                        float rootAnchor = Mathf.Lerp(toeFlare, groundedDisp, lowBlend);
                        if (relY < -2.2f)
                        {
                            rootAnchor += (CliffValueNoise2D(s * 0.12f, wy * 0.08f, seed + 191) - 0.5f) * 0.85f;
                        }
                        rawDisp = rootAnchor;
                    }

                    float crownRetreat = Smoothstep(crestH - 1.6f, crestH, relY) * 0.55f;
                    colDisp[i, j] = rawDisp - crownRetreat;
                    colStrata[i, j] = new Vector4(s, yInBed, yToTop, 2.0f + jointDist);
                    colTone[i, j] = blkTone;
                    colBFrac[i, j] = bFrac;
                    colSeamDepth[i, j] = Mathf.Clamp01((hGroove * 1.6f) + (vGroove * 1.4f) + (majorFaultCleft * 0.65f));
                }

                // 4. 关键防“石头脚”几何约束：自下而上逐行扫描，限制任意相邻两行向外悬挑增量不超过 dy * 0.72（所有外凸岩块底部必有>=54度斜向岩肩承托，绝不出现平底石头脚！）
                for (int j = 1; j < nRows; j++)
                {
                    float dy = Mathf.Max(0.01f, colY[i, j] - colY[i, j - 1]);
                    float maxCorbelOutStep = dy * 0.72f;
                    if (colDisp[i, j] > colDisp[i, j - 1] + maxCorbelOutStep)
                    {
                        colDisp[i, j] = colDisp[i, j - 1] + maxCorbelOutStep;
                    }
                }
            }

            var finalDisp = colDisp;

            // 5. 组装前立面、后封闭背墙、顶盖、底盖与首尾端盖的完整六面体水密网格（同步写入uv0与bFrac，与两侧CoA_SculptedCliffSlate岩石着色器100%对齐！）
            var verts = new List<Vector3>(nCols * nRows + nCols * 6);
            var uvs = new List<Vector2>(nCols * nRows + nCols * 6);
            var strataUVs = new List<Vector4>(nCols * nRows + nCols * 6);
            var colors = new List<Color>(nCols * nRows + nCols * 6);
            var tris = new List<int>(nCols * nRows * 6);

            for (int i = 0; i < nCols; i++)
            {
                Vector3 bp = pathPts[i];
                Vector3 outN = outNormals[i];
                float s = arcDist[i];
                for (int j = 0; j < nRows; j++)
                {
                    float wy = colY[i, j];
                    Vector3 pos = new Vector3(bp.x, wy, bp.z) + outN * finalDisp[i, j];
                    verts.Add(pos);
                    uvs.Add(new Vector2(s * 0.20f, wy * 0.20f));
                    strataUVs.Add(colStrata[i, j]);

                    float stepInShadow = 0f;
                    if (j > 0 && j < nRows - 1)
                    {
                        stepInShadow = Mathf.Clamp01((finalDisp[i, j - 1] - finalDisp[i, j]) * 1.1f + (finalDisp[i, j + 1] - finalDisp[i, j]) * 1.4f);
                    }
                    float cavityAO = Mathf.Clamp(1.0f - colSeamDepth[i, j] * 0.36f - stepInShadow * 0.22f, 0.32f, 1.0f);
                    float topRimMoss = (mossyForestTopCap && j >= nRows - 2) ? 0.65f : 0f;
                    colors.Add(new Color(cavityAO, colTone[i, j], colBFrac[i, j], topRimMoss));
                }
            }

            for (int i = 0; i < nCols - 1; i++)
            {
                Vector3 hint = outNormals[i];
                for (int j = 0; j < nRows - 1; j++)
                {
                    int a = i * nRows + j;
                    int b = (i + 1) * nRows + j;
                    int c = (i + 1) * nRows + j + 1;
                    int d = i * nRows + j + 1;
                    AppendIndexedQuadAutoWinding(tris, verts, a, b, c, d, hint);
                }
            }

            int backBaseIdx = verts.Count;
            for (int i = 0; i < nCols; i++)
            {
                Vector3 bp = pathPts[i];
                Vector3 backXZ = new Vector3(bp.x, 0f, bp.z) - outNormals[i] * backingDepthMeters;
                float botY = colY[i, 0];
                float topY = mossyForestTopCap
                    ? (colY[i, nRows - 1] - 0.95f)
                    : (colY[i, nRows - 1] + 0.45f);

                verts.Add(new Vector3(backXZ.x, botY, backXZ.z));
                uvs.Add(new Vector2(arcDist[i] * 0.18f, botY * 0.18f));
                strataUVs.Add(new Vector4(arcDist[i], 1.5f, 1.5f, 2.8f));
                colors.Add(new Color(0.55f, 0.5f, 0.5f, 0f));

                verts.Add(new Vector3(backXZ.x, topY, backXZ.z));
                uvs.Add(new Vector2(arcDist[i] * 0.18f, topY * 0.18f));
                strataUVs.Add(new Vector4(arcDist[i], 1.5f, 1.5f, 2.8f));
                colors.Add(new Color(0.88f, 0.5f, 0.5f, mossyForestTopCap ? 1.0f : 0f));
            }

            for (int i = 0; i < nCols - 1; i++)
            {
                int fBotA = i * nRows;
                int fBotB = (i + 1) * nRows;
                int fTopA = i * nRows + (nRows - 1);
                int fTopB = (i + 1) * nRows + (nRows - 1);
                int bBotA = backBaseIdx + i * 2;
                int bTopA = backBaseIdx + i * 2 + 1;
                int bBotB = backBaseIdx + (i + 1) * 2;
                int bTopB = backBaseIdx + (i + 1) * 2 + 1;

                AppendIndexedQuadAutoWinding(tris, verts, fTopA, fTopB, bTopB, bTopA, Vector3.up);
                AppendIndexedQuadAutoWinding(tris, verts, bBotA, bBotB, bTopB, bTopA, -outNormals[i]);
                AppendIndexedQuadAutoWinding(tris, verts, fBotA, fBotB, bBotB, bBotA, Vector3.down);
            }

            Vector3 startTang = (pathPts[1] - pathPts[0]); startTang.y = 0f; startTang.Normalize();
            Vector3 endTang = (pathPts[nCols - 1] - pathPts[nCols - 2]); endTang.y = 0f; endTang.Normalize();
            int sBackBot = backBaseIdx;
            int sBackTop = backBaseIdx + 1;
            int eBackBot = backBaseIdx + (nCols - 1) * 2;
            int eBackTop = backBaseIdx + (nCols - 1) * 2 + 1;
            for (int j = 0; j < nRows - 1; j++)
            {
                int f0 = j;
                int f1 = j + 1;
                int anchorS = (j < nRows / 2) ? sBackBot : sBackTop;
                AppendIndexedQuadAutoWinding(tris, verts, f0, f1, anchorS, anchorS, -startTang);

                int e0 = (nCols - 1) * nRows + j;
                int e1 = (nCols - 1) * nRows + j + 1;
                int anchorE = (j < nRows / 2) ? eBackBot : eBackTop;
                AppendIndexedQuadAutoWinding(tris, verts, e0, e1, anchorE, anchorE, endTang);
            }
            AppendIndexedQuadAutoWinding(tris, verts, nRows / 2, sBackTop, sBackBot, sBackBot, -startTang);
            AppendIndexedQuadAutoWinding(tris, verts, (nCols - 1) * nRows + nRows / 2, eBackTop, eBackBot, eBackBot, endTang);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, strataUVs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var wallGo = new GameObject(assetName);
            wallGo.transform.SetParent(parent, false);
            wallGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            wallGo.AddComponent<MeshRenderer>().sharedMaterial = wallMat != null ? wallMat : GetOrCreateSculptedCliffModuleMaterial();
            wallGo.AddComponent<MeshCollider>().sharedMesh = mesh;
            return wallGo;
        }

        /// <summary>
        /// 对固定首尾端点的三维折线执行Chaikin平滑细分，消除90度生硬直角并生成圆润连贯的山脊轮廓曲线。
        /// </summary>
        private static List<Vector3> SubdivideOpenProfileChaikin(IList<Vector3> pts, int iterations)
        {
            var cur = new List<Vector3>(pts);
            for (int it = 0; it < iterations; it++)
            {
                if (cur.Count < 3) break;
                var next = new List<Vector3>(cur.Count * 2) { cur[0] };
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    Vector3 a = cur[i];
                    Vector3 b = cur[i + 1];
                    if (i > 0)
                    {
                        next.Add(Vector3.Lerp(a, b, 0.25f));
                    }
                    else
                    {
                        next.Add(Vector3.Lerp(a, b, 0.35f));
                    }
                    if (i < cur.Count - 2)
                    {
                        next.Add(Vector3.Lerp(a, b, 0.75f));
                    }
                    else
                    {
                        next.Add(Vector3.Lerp(a, b, 0.65f));
                    }
                }
                next.Add(cur[cur.Count - 1]);
                cur = next;
            }
            return cur;
        }

        /// <summary>
        /// 向网格三角索引列表写入单个保证法线朝上（+Y）的顶盖三角形，杜绝陡峭折角处发生单三角面背向剔除漏出天空亮缝。
        /// </summary>
        private static void AppendCrownTriGuaranteedUp(List<int> tris, List<Vector3> verts, int a, int b, int c)
        {
            if (a == b || b == c || a == c)
            {
                return;
            }
            Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (n.sqrMagnitude < 1e-9f)
            {
                return;
            }
            if (n.y >= 0f)
            {
                tris.Add(a);
                tris.Add(b);
                tris.Add(c);
            }
            else
            {
                tris.Add(a);
                tris.Add(c);
                tris.Add(b);
            }
        }

        /// <summary>
        /// 对等长配对的西外崖与东内崖控制点序列同步执行分段锁定平滑插值，确保每一横肋索引m在两侧严格正对、零相位漂移、零交叉。
        /// </summary>
        private static void BuildLockedPairedProfiles(
            IList<Vector3> rawW,
            IList<Vector3> rawE,
            out Vector3[] cwOut,
            out Vector3[] ceOut)
        {
            List<Vector3> sw = SubdivideOpenProfileChaikin(rawW, 3);
            List<Vector3> se = SubdivideOpenProfileChaikin(rawE, 3);
            int pairCount = Mathf.Min(sw.Count, se.Count);
            var listW = new List<Vector3>(pairCount * 2);
            var listE = new List<Vector3>(pairCount * 2);

            for (int i = 0; i < pairCount - 1; i++)
            {
                Vector3 w0 = sw[i];
                Vector3 w1 = sw[i + 1];
                Vector3 e0 = se[i];
                Vector3 e1 = se[i + 1];
                float avgSegLen = 0.5f * (
                    Vector2.Distance(new Vector2(w0.x, w0.z), new Vector2(w1.x, w1.z)) +
                    Vector2.Distance(new Vector2(e0.x, e0.z), new Vector2(e1.x, e1.z)));
                int sub = Mathf.Clamp(Mathf.CeilToInt(avgSegLen / 0.38f), 1, 18);
                for (int s = 0; s < sub; s++)
                {
                    float t = s / (float)sub;
                    listW.Add(Vector3.Lerp(w0, w1, t));
                    listE.Add(Vector3.Lerp(e0, e1, t));
                }
            }
            listW.Add(sw[pairCount - 1]);
            listE.Add(se[pairCount - 1]);
            cwOut = listW.ToArray();
            ceOut = listE.ToArray();
        }

        /// <summary>
        /// 构建360度全周向高凹凸块状层理闭合、山顶11列棱角阶梯岩台实心封顶的水密整体大山体（支持按坐标动态调制冠顶高度并在林缘高台下方自动下潜，彻底根除双薄壳山脊造成的山顶三角薄片、中部空洞裂谷、端头垂直切缝与顶盖翻面亮缝）。
        /// </summary>
        private static GameObject CreateSolidSpineMountainRidgeMassif(
            Transform parent,
            string assetName,
            Vector3 northApex,
            Vector3[] westProfile,
            Vector3[] eastProfile,
            Vector3 southApex,
            float baseCrestY,
            float bottomY,
            int seed,
            Func<Vector3, float> customCrestY = null,
            bool allSidesCorridorSafe = false,
            bool tuckNorthCrownUnderForest = false,
            bool rebuildMeshAssetsOnly = false)
        {
            if (westProfile == null || eastProfile == null || westProfile.Length < 2 || eastProfile.Length < 2)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            // 1. 构造自北山鼻至南山鼻的分段锁定配对平滑曲线，保证每一横肋[cw[m], ce[m]]100%横向正对、零相位错位、零翻面亮缝！
            var rawW = new List<Vector3>(westProfile.Length + 2) { northApex };
            rawW.AddRange(westProfile);
            rawW.Add(southApex);

            var rawE = new List<Vector3>(eastProfile.Length + 2) { northApex };
            rawE.AddRange(eastProfile);
            rawE.Add(southApex);

            BuildLockedPairedProfiles(rawW, rawE, out Vector3[] cw, out Vector3[] ce);
            int M = cw.Length - 1;

            // 2. 沿俯视逆时针方向拼合360度闭合山脚环线 P[0..2M]（0..M为西侧万丈外崖，M..2M为石像后山/石像右壁/S形山道西壁）
            int perimCols = 2 * M;
            var perimFoot = new Vector3[perimCols + 1];
            var perimArc = new float[perimCols + 1];
            for (int m = 0; m <= M; m++)
            {
                perimFoot[m] = cw[m];
            }
            for (int m = 1; m <= M; m++)
            {
                perimFoot[M + m] = ce[M - m];
            }
            for (int i = 1; i <= perimCols; i++)
            {
                float d = Vector2.Distance(new Vector2(perimFoot[i - 1].x, perimFoot[i - 1].z), new Vector2(perimFoot[i].x, perimFoot[i].z));
                perimArc[i] = perimArc[i - 1] + Mathf.Max(0.05f, d);
            }
            float totalPerimLen = perimArc[perimCols];

            // 逆时针闭合环线在XZ平面上的严格朝外法线：T = P[i+1] - P[i-1]，outN = (T.z, 0, -T.x).normalized
            var rawOut = new Vector3[perimCols];
            for (int i = 0; i < perimCols; i++)
            {
                int prev = (i - 1 + perimCols) % perimCols;
                int next = (i + 1) % perimCols;
                Vector3 tang = perimFoot[next] - perimFoot[prev];
                tang.y = 0f;
                Vector3 n = new Vector3(tang.z, 0f, -tang.x);
                rawOut[i] = n.sqrMagnitude > 1e-5f ? n.normalized : Vector3.left;
            }
            var outNormals = new Vector3[perimCols + 1];
            for (int i = 0; i < perimCols; i++)
            {
                Vector3 sum = Vector3.zero;
                for (int w = -5; w <= 5; w++)
                {
                    sum += rawOut[(i + w + perimCols) % perimCols];
                }
                sum.y = 0f;
                outNormals[i] = sum.sqrMagnitude > 1e-5f ? sum.normalized : rawOut[i];
            }
            outNormals[perimCols] = outNormals[0];

            // 2b. 沿每一列向内侧法线发射二维线段求交探测真实山脊横截面厚度，用于将水密背核整体内退至高模SM_cliff雕刻立面后方并约束窄山脊深度
            var interiorThickness = new float[perimCols + 1];
            var baseColCrest = new float[perimCols + 1];
            for (int i = 0; i < perimCols; i++)
            {
                Vector3 fp = perimFoot[i];
                baseColCrest[i] = customCrestY != null ? customCrestY(fp) : baseCrestY;

                Vector2 rayOrig = new Vector2(fp.x - outNormals[i].x * 0.25f, fp.z - outNormals[i].z * 0.25f);
                Vector2 rayDir = new Vector2(-outNormals[i].x, -outNormals[i].z);
                float minHitT = 26.0f;
                for (int seg = 0; seg < perimCols; seg++)
                {
                    if (seg == i || ((seg + 1) % perimCols) == i || ((seg - 1 + perimCols) % perimCols) == i)
                    {
                        continue;
                    }
                    Vector2 a = new Vector2(perimFoot[seg].x, perimFoot[seg].z);
                    Vector2 b = new Vector2(perimFoot[seg + 1].x, perimFoot[seg + 1].z);
                    Vector2 e = b - a;
                    float denom = rayDir.x * e.y - rayDir.y * e.x;
                    if (Mathf.Abs(denom) < 1e-5f)
                    {
                        continue;
                    }
                    Vector2 aoVec = a - rayOrig;
                    float tRay = (aoVec.x * e.y - aoVec.y * e.x) / denom;
                    float uSeg = (aoVec.x * rayDir.y - aoVec.y * rayDir.x) / denom;
                    if (tRay > 0.35f && uSeg >= 0f && uSeg <= 1f && tRay < minHitT)
                    {
                        minHitT = tRay;
                    }
                }
                interiorThickness[i] = Mathf.Clamp(minHitT + 0.25f, 3.6f, 26.0f);
            }
            interiorThickness[perimCols] = interiorThickness[0];
            baseColCrest[perimCols] = baseColCrest[0];

            // 预计算每列凹角外凸上限与内凹深度容量，使直壁与外凸山鼻完整呈现中央谷地北壁同款4.5m级方正块状凹凸墩台，同时防止急内弯处顶冠交叉
            var concaveMaxOut = new float[perimCols + 1];
            var coreRecessDepth = new float[perimCols + 1];
            for (int i = 0; i < perimCols; i++)
            {
                int prev3 = (i - 5 + perimCols) % perimCols;
                int next3 = (i + 5) % perimCols;
                Vector3 chordT = perimFoot[next3] - perimFoot[prev3];
                chordT.y = 0f;
                if (chordT.sqrMagnitude > 1e-5f)
                {
                    chordT.Normalize();
                }
                Vector3 dNorm = outNormals[next3] - outNormals[prev3];
                dNorm.y = 0f;
                float turnDot = Vector3.Dot(chordT, dNorm);
                concaveMaxOut[i] = Mathf.Lerp(
                    Mathf.Lerp(3.65f, 2.15f, Smoothstep(-0.04f, -0.44f, turnDot)),
                    0.88f,
                    Smoothstep(-0.46f, -0.78f, turnDot));
                float maxRec = Mathf.Clamp(interiorThickness[i] * 0.36f, 1.35f, 3.25f);
                if (tuckNorthCrownUnderForest && perimFoot[i].z > 41.0f)
                {
                    // C形路上段至B1转角后方1.05m处即山顶松林Terrain坡面，限制最大内凹为0.48m防止锯齿状Terrain黑墙穿出凹槽
                    maxRec = Mathf.Lerp(maxRec, 0.48f, Smoothstep(41.0f, 44.5f, perimFoot[i].z));
                }
                coreRecessDepth[i] = maxRec;
            }
            concaveMaxOut[perimCols] = concaveMaxOut[0];
            coreRecessDepth[perimCols] = coreRecessDepth[0];

            // 3. 1:1复刻中央谷地北壁（CoA_Cliff_CentralValleyNorth）的高凹凸方正竖向岩墩（宽5.8m~13.2m、前后凹凸落差达4.5m、柱间±2.6m地质断层跳阶）与不等厚错缝岩块体系
            const float effProtrusion = 2.95f;
            var cellCenters = new List<float>();
            var cellWidths = new List<float>();
            float cCursor = 0f;
            int cIdx = 0;
            while (cCursor < totalPerimLen - 4.2f)
            {
                float cwWidth = Mathf.Lerp(5.8f, 13.2f, StrataHash01(seed + cIdx * 97 + 13));
                if (cCursor + cwWidth > totalPerimLen)
                {
                    cwWidth = totalPerimLen - cCursor;
                }
                cellCenters.Add(cCursor + cwWidth * 0.5f);
                cellWidths.Add(cwWidth);
                cCursor += cwWidth;
                cIdx++;
            }
            int cellCount = Mathf.Max(1, cellCenters.Count);
            var cellProtrusion = new float[cellCount];
            var cellBrowDelta = new float[cellCount];
            var cellFaultY = new float[cellCount];
            float[] alternatingBastionPattern = { 1.08f, -0.38f, 0.76f, -0.44f, 1.14f, 0.18f, -0.36f, 0.92f };
            for (int c = 0; c < cellCount; c++)
            {
                float pat = alternatingBastionPattern[c % alternatingBastionPattern.Length];
                float jit = (StrataHash01(seed + c * 37 + 5) - 0.5f) * 0.34f;
                cellProtrusion[c] = Mathf.Clamp(pat + jit, -0.45f, 1.15f) * effProtrusion;
                cellBrowDelta[c] = (StrataHash01(seed + c * 61 + 7) - 0.48f) * 3.85f;
                cellFaultY[c] = (StrataHash01(seed + c * 83 + 19) - 0.5f) * 5.20f;
            }

            // 3b. 预生成与CoA_Cliff_CentralValleyNorth完全一致的不等厚水平沉积岩层高程表（1.55m~4.30m，每层独立横向错缝分块与大幅阶梯凹凸挑台）
            var bedBoundsY = new List<float>(112);
            float curBedY = bottomY - 18.0f;
            float limitBedY = baseCrestY + 26.0f;
            int bSeed = 0;
            bedBoundsY.Add(curBedY);
            while (curBedY < limitBedY)
            {
                float rType = StrataHash01(seed + bSeed * 131 + 17);
                float bedH = (rType < 0.38f)
                    ? Mathf.Lerp(3.00f, 4.30f, StrataHash01(seed + bSeed * 157 + 31))
                    : ((rType < 0.82f)
                        ? Mathf.Lerp(2.10f, 3.00f, StrataHash01(seed + bSeed * 179 + 43))
                        : Mathf.Lerp(1.55f, 2.10f, StrataHash01(seed + bSeed * 199 + 59)));
                curBedY += bedH;
                bedBoundsY.Add(curBedY);
                bSeed++;
            }

            int bedCount = bedBoundsY.Count - 1;
            var bedShelfStep = new float[bedCount];
            var bedBlockWidth = new float[bedCount];
            var bedBlockShift = new float[bedCount];
            var bedJointSlope = new float[bedCount];
            float runningShelf = 0f;
            for (int b = 0; b < bedCount; b++)
            {
                float deltaStep = (StrataHash01(seed + b * 227 + 11) - 0.48f) * (0.64f * effProtrusion);
                runningShelf = Mathf.Clamp(runningShelf * 0.68f + deltaStep, -0.62f * effProtrusion, 0.78f * effProtrusion);
                bedShelfStep[b] = runningShelf;
                bedBlockWidth[b] = Mathf.Lerp(4.8f, 11.5f, StrataHash01(seed + b * 251 + 23));
                bedBlockShift[b] = StrataHash01(seed + b * 283 + 47) * 43.0f;
                bedJointSlope[b] = (StrataHash01(seed + b * 311 + 61) - 0.5f) * 0.68f;
            }
            float regionalDipSlope = (StrataHash01(seed + 991) - 0.5f) * 0.035f;

            void EvalBedBlock(int b, int macroCell, float sVal, float yInBedLocal, float bFracLocal, float bedThick, out float totalStep, out float jointDistM, out float tone01)
            {
                int safeB = Mathf.Clamp(b, 0, bedCount - 1);
                float wBlk = bedBlockWidth[safeB];
                float anglePhase = (sVal / Mathf.Max(1f, totalPerimLen)) * Mathf.PI * 2f;
                float seamFreeWarp = Mathf.Sin(anglePhase * 3f + safeB * 1.3f) * 1.45f + Mathf.Cos(anglePhase * 5f - safeB * 0.9f) * 0.85f;
                float sWarped = sVal + bedBlockShift[safeB] + yInBedLocal * bedJointSlope[safeB] + seamFreeWarp;
                float uCoord = sWarped / wBlk;
                int blkIdx = Mathf.FloorToInt(uCoord);
                float blkU = uCoord - blkIdx;

                float curDelta = (StrataHash01(seed + safeB * 389 + blkIdx * 73 + macroCell * 19) - 0.46f) * (0.58f * effProtrusion);
                int neighborIdx = blkU < 0.5f ? (blkIdx - 1) : (blkIdx + 1);
                float adjDelta = (StrataHash01(seed + safeB * 389 + neighborIdx * 73 + macroCell * 19) - 0.46f) * (0.58f * effProtrusion);

                jointDistM = Mathf.Min(blkU, 1f - blkU) * wBlk;
                float edgeBlend = 0.5f * (1f - Smoothstep(0f, 0.28f, jointDistM));
                float blendedDelta = Mathf.Lerp(curDelta, adjDelta, edgeBlend);

                float tiltU = (StrataHash01(seed + safeB * 431 + blkIdx * 89) - 0.5f) * 0.62f;
                float tiltV = Mathf.Lerp(-0.14f, 0.42f, StrataHash01(seed + safeB * 463 + blkIdx * 107));
                float planarTilt = tiltU * (blkU - 0.5f) + tiltV * (bFracLocal - 0.35f) * Mathf.Min(bedThick, 3.2f) * 0.65f;

                totalStep = bedShelfStep[safeB] + blendedDelta + planarTilt;
                tone01 = StrataHash01(seed + safeB * 509 + blkIdx * 127);
            }

            // 4. 构建0.22m垂直高密度360度水密闭合凹凸块状石壁网格（保留完整方正悬挑岩盘与深竖向断层沟，零手风琴横纹、零平底悬空石脚）
            const int nRows = 224;
            var colY = new float[perimCols + 1, nRows];
            var colDisp = new float[perimCols + 1, nRows];
            var colStrata = new Vector4[perimCols + 1, nRows];
            var colTone = new float[perimCols + 1, nRows];
            var colBFrac = new float[perimCols + 1, nRows];
            var colAO = new float[perimCols + 1, nRows];

            for (int i = 0; i < perimCols; i++)
            {
                Vector3 fp = perimFoot[i];
                float s = perimArc[i];
                float corridorWeight = allSidesCorridorSafe
                    ? 1f
                    : ((i >= M) ? 1f : Smoothstep(-25.8f, -15.5f, fp.z));
                bool isAreaA2TerraceCol = (!allSidesCorridorSafe && i < M && fp.z >= -26.2f);

                int bestC = 0, secondC = 0;
                float bestCDist = float.MaxValue, secondCDist = float.MaxValue;
                for (int c = 0; c < cellCount; c++)
                {
                    float rawDelta = s - cellCenters[c];
                    if (rawDelta > totalPerimLen * 0.5f) rawDelta -= totalPerimLen;
                    else if (rawDelta < -totalPerimLen * 0.5f) rawDelta += totalPerimLen;
                    float dWrap = Mathf.Abs(rawDelta);
                    if (dWrap < bestCDist)
                    {
                        secondCDist = bestCDist;
                        secondC = bestC;
                        bestCDist = dWrap;
                        bestC = c;
                    }
                    else if (dWrap < secondCDist)
                    {
                        secondCDist = dWrap;
                        secondC = c;
                    }
                }
                float crestEdgeDist = Mathf.Abs(secondCDist - bestCDist) * 0.5f;
                float crestBlendT = 0.5f * (1f - Smoothstep(0f, 0.65f, crestEdgeDist));
                float steppedBrow = Mathf.Lerp(cellBrowDelta[bestC], cellBrowDelta[secondC], crestBlendT);

                float targetColCrest = baseColCrest[i];
                float waveMask = tuckNorthCrownUnderForest ? (1f - Smoothstep(42.0f, 52.0f, fp.z)) : 1f;
                float cragWave = (CliffValueNoise2D(fp.x * 0.14f, fp.z * 0.14f, seed + 57) - 0.5f) * 1.15f;
                // 复刻参考图顶部的方正阶梯平顶岩墩天际线（相邻岩墩顶台错落±1.6m，硬朗倒角收边）
                float localCrestY = targetColCrest + (steppedBrow * 0.62f + cragWave * 0.65f) * waveMask;
                float maxInwardAllow = coreRecessDepth[i];

                for (int j = 0; j < nRows; j++)
                {
                    float wy = (j < 42)
                        ? Mathf.Lerp(bottomY, -10.0f, j / 42f)
                        : Mathf.Lerp(-10.0f, localCrestY, (j - 42) / (float)(nRows - 1 - 42));
                    colY[i, j] = wy;

                    // 竖向方正岩墩每14.5m高度产生±2.5m横向错位，避免上下直通尺划线
                    float tierCoord = wy / 14.5f;
                    int tierIdx = Mathf.FloorToInt(tierCoord);
                    float tierFrac = Smoothstep(0.84f, 0.99f, tierCoord - tierIdx);
                    float shiftA = (StrataHash01(seed + tierIdx * 173 + 29) - 0.5f) * 5.0f;
                    float shiftB = (StrataHash01(seed + (tierIdx + 1) * 173 + 29) - 0.5f) * 5.0f;
                    float tierJitter = Mathf.Lerp(shiftA, shiftB, tierFrac);
                    float sJitter = (CliffValueNoise2D(fp.x * 0.08f - fp.z * 0.07f, wy * 0.05f, seed + 101) - 0.5f) * 1.4f;
                    float sMacro = Mathf.Repeat(s + tierJitter + sJitter + totalPerimLen, totalPerimLen);

                    int c1 = 0, c2 = 0;
                    float d1 = float.MaxValue, d2 = float.MaxValue;
                    for (int c = 0; c < cellCount; c++)
                    {
                        float rawD = sMacro - cellCenters[c];
                        if (rawD > totalPerimLen * 0.5f) rawD -= totalPerimLen;
                        else if (rawD < -totalPerimLen * 0.5f) rawD += totalPerimLen;
                        float dw = Mathf.Abs(rawD);
                        if (dw < d1) { d2 = d1; c2 = c1; d1 = dw; c1 = c; }
                        else if (dw < d2) { d2 = dw; c2 = c; }
                    }

                    float macroEdgeDist = Mathf.Abs(d2 - d1) * 0.5f;
                    const float macroBlendZone = 0.64f;
                    float macroBlendT = 0.5f * (1f - Smoothstep(0f, macroBlendZone, macroEdgeDist));
                    float baseProj = Mathf.Lerp(cellProtrusion[c1], cellProtrusion[c2], macroBlendT);
                    float faultY = Mathf.Lerp(cellFaultY[c1], cellFaultY[c2], macroBlendT);

                    float cleftShow = 0.45f + 0.55f * CliffValueNoise2D(fp.x * 0.07f + fp.z * 0.06f, wy * 0.08f, seed + 211);
                    float majorFaultCleft = (1f - Smoothstep(0f, 0.78f, macroEdgeDist)) * cleftShow * (0.44f * effProtrusion);

                    float seamUndul = (CliffValueNoise2D(fp.x * 0.085f + fp.z * 0.075f, wy * 0.052f, seed + 409) - 0.5f) * 1.65f
                                    + (CliffValueNoise2D(fp.x * 0.21f - fp.z * 0.19f, wy * 0.11f, seed + 467) - 0.5f) * 0.48f;
                    float yf = wy + Mathf.Sin((s / Mathf.Max(1f, totalPerimLen)) * Mathf.PI * 2f) * 8.0f * regionalDipSlope + faultY + seamUndul;

                    int lo = 0, hi = bedCount - 1;
                    while (lo < hi)
                    {
                        int mid = (lo + hi + 1) >> 1;
                        if (bedBoundsY[mid] <= yf) lo = mid;
                        else hi = mid - 1;
                    }
                    int bIdx = lo;
                    float bedBotY = bedBoundsY[bIdx];
                    float bedTopY = bedBoundsY[bIdx + 1];
                    float bedThick = Mathf.Max(0.5f, bedTopY - bedBotY);
                    float yInBedMeters = Mathf.Max(0f, yf - bedBotY);
                    float yToTopMeters = Mathf.Max(0f, bedTopY - yf);
                    float bFrac = Mathf.Clamp01(yInBedMeters / bedThick);

                    EvalBedBlock(bIdx, c1, s, yInBedMeters, bFrac, bedThick, out float stepCur, out float jointDistM, out float toneCur);
                    EvalBedBlock(bIdx + 1, c1, s, 0.0f, 0.0f, bedThick, out float stepUpper, out _, out float toneUpper);

                    float bevelSpan = Mathf.Min(0.32f, bedThick * 0.24f);
                    float bevelToUpper = Smoothstep(bevelSpan, 0.02f, yToTopMeters);
                    float bedStepDisp = Mathf.Lerp(stepCur, stepUpper, bevelToUpper);
                    float blockTone01 = Mathf.Lerp(toneCur, toneUpper, bevelToUpper);

                    float seamPinch = Smoothstep(0.24f, 0.74f, CliffValueNoise2D(fp.x * 0.06f - fp.z * 0.05f + bIdx * 1.9f, bIdx * 0.9f, seed + 499));
                    float underCutGroove = Smoothstep(0.36f, 0.0f, yInBedMeters) * seamPinch * 0.68f;

                    float jointShow = Smoothstep(0.32f, 0.78f, CliffValueNoise2D(fp.x * 0.08f + fp.z * 0.08f, wy * 0.14f, seed + 547));
                    float jointEndFade = Smoothstep(0.06f, 0.24f, yInBedMeters) * Smoothstep(0.06f, 0.24f, yToTopMeters) * jointShow;
                    float blkJointCut = (1f - Smoothstep(0f, 0.42f, jointDistM)) * jointEndFade * 0.55f;

                    float cragScale = effProtrusion * 0.56f;
                    float macroSpur1 = 1f - Mathf.Abs(CliffValueNoise2D(fp.x * 0.085f - fp.z * 0.075f, wy * 0.045f, seed + 641) * 2f - 1f);
                    float macroSpur2 = 1f - Mathf.Abs(CliffValueNoise2D(fp.x * 0.18f + fp.z * 0.17f, wy * 0.095f, seed + 677) * 2f - 1f);
                    float rockRidge1 = 1f - Mathf.Abs(CliffValueNoise2D(fp.x * 0.32f - fp.z * 0.29f, wy * 0.30f, seed + 521) * 2f - 1f);
                    float slateCleavageDisp = ((macroSpur1 - 0.46f) * 1.05f + (macroSpur2 - 0.48f) * 0.55f + (rockRidge1 - 0.50f) * 0.28f) * cragScale;

                    float topBrowRound = 1f - 0.26f * Smoothstep(localCrestY - 0.42f, localCrestY, wy);
                    float batter = -Mathf.Clamp01((wy - fp.y) / Mathf.Max(8f, localCrestY - fp.y)) * (0.10f * effProtrusion);
                    float rawDisp = (baseProj + bedStepDisp - majorFaultCleft - underCutGroove - blkJointCut + slateCleavageDisp + batter) * topBrowRound;

                    if (corridorWeight > 1e-3f)
                    {
                        // 临道侧向山体内部整体移位-1.45m：保留完整3.5m级方正块状凹凸深槽，通行高度外凸上限收至+0.15m（与外层雕刻立面的+0.34m保持19厘米净距杜绝双层岩面共面闪烁），且封底暗岩裙板严格压入路面下方0.24m~0.62m彻底消除墙根水平灰石台
                        float shiftedCorridor = rawDisp * 0.88f - Mathf.Min(1.45f, maxInwardAllow * 0.62f);
                        float walkLow = isAreaA2TerraceCol ? -2.55f : (fp.y - 0.20f);
                        float walkHigh = isAreaA2TerraceCol ? 1.85f : (fp.y + 4.45f);
                        float walkBandMask = Smoothstep(walkLow, walkLow + 0.38f, wy) * (1f - Smoothstep(walkHigh, walkHigh + 2.20f, wy));
                        float maxWalkAllow = isAreaA2TerraceCol ? 0.25f : 0.15f;
                        if (shiftedCorridor > maxWalkAllow && walkBandMask > 1e-3f)
                        {
                            shiftedCorridor = Mathf.Lerp(shiftedCorridor, maxWalkAllow, walkBandMask);
                        }
                        if (!isAreaA2TerraceCol)
                        {
                            float floorSkirtMask = 1f - Smoothstep(fp.y - 0.62f, fp.y - 0.24f, wy);
                            shiftedCorridor = Mathf.Lerp(shiftedCorridor, 0.42f, floorSkirtMask);
                        }
                        rawDisp = Mathf.Lerp(rawDisp, shiftedCorridor, corridorWeight);
                    }

                    if (tuckNorthCrownUnderForest && fp.z > 43.5f && wy > localCrestY - 0.65f)
                    {
                        float grassLipT = Smoothstep(localCrestY - 0.65f, localCrestY - 0.05f, wy);
                        rawDisp = Mathf.Lerp(rawDisp, Mathf.Clamp(rawDisp, -0.55f, 0.35f), grassLipT);
                    }

                    colDisp[i, j] = Mathf.Clamp(rawDisp, -maxInwardAllow, concaveMaxOut[i]);

                    float seamAO = Smoothstep(0.30f, 0.0f, yInBedMeters) * (0.38f + 0.62f * seamPinch) * 0.42f
                                 + Smoothstep(0.10f, 0.0f, yToTopMeters) * 0.20f;
                    float jointAO = (1f - Smoothstep(0f, 0.38f, jointDistM)) * jointEndFade * 0.28f;
                    float faultAO = (1f - Smoothstep(0f, 1.10f, macroEdgeDist)) * 0.28f;
                    float cavityAO = Mathf.Clamp(1.0f - seamAO - jointAO - faultAO, 0.20f, 1.0f);

                    colStrata[i, j] = new Vector4(s, yInBedMeters, yToTopMeters, 2.0f + jointDistM);
                    colTone[i, j] = blockTone01;
                    colBFrac[i, j] = bFrac;
                    colAO[i, j] = cavityAO;
                }
            }

            // 首尾列（北山鼻i=perimCols与i=0）精确几何闭合
            for (int j = 0; j < nRows; j++)
            {
                colY[perimCols, j] = colY[0, j];
                colDisp[perimCols, j] = colDisp[0, j];
                colStrata[perimCols, j] = new Vector4(totalPerimLen, colStrata[0, j].y, colStrata[0, j].z, colStrata[0, j].w);
                colTone[perimCols, j] = colTone[0, j];
                colBFrac[perimCols, j] = colBFrac[0, j];
                colAO[perimCols, j] = colAO[0, j];
            }

            const int crownSteps = 10;
            int estVerts = (perimCols + 1) * nRows + (M + 1) * (crownSteps - 1);
            var verts = new List<Vector3>(estVerts);
            var uvs = new List<Vector2>(estVerts);
            var strataUVs = new List<Vector4>(estVerts);
            var colors = new List<Color>(estVerts);
            var tris = new List<int>(perimCols * nRows * 6 + M * crownSteps * 12);

            for (int i = 0; i <= perimCols; i++)
            {
                Vector3 fp = perimFoot[i];
                Vector3 outN = outNormals[i];
                float s = perimArc[i];
                for (int j = 0; j < nRows; j++)
                {
                    float wy = colY[i, j];
                    Vector3 pos = (i == perimCols)
                        ? verts[j]
                        : (new Vector3(fp.x, wy, fp.z) + outN * colDisp[i, j]);
                    verts.Add(pos);
                    uvs.Add(new Vector2(s * 0.20f, wy * 0.20f));
                    strataUVs.Add(colStrata[i, j]);
                    colors.Add(new Color(colAO[i, j], colTone[i, j], colBFrac[i, j], 0f));
                }
            }

            for (int i = 0; i < perimCols; i++)
            {
                Vector3 hint = outNormals[i];
                for (int j = 0; j < nRows - 1; j++)
                {
                    int a = i * nRows + j;
                    int b = (i + 1) * nRows + j;
                    int c = (i + 1) * nRows + (j + 1);
                    int d = i * nRows + (j + 1);
                    AppendIndexedQuadAutoWinding(tris, verts, a, b, c, d, hint);
                }
            }

            // 5. 构建连接西外崖冠顶与东内崖冠顶的11列硬朗棱角阶梯岩台山冠（摒弃圆滑香肠拱顶，改为与东侧高山一致的分层断阶岩石台顶，并逐三角锁定朝上法线100%根除白色漏天亮缝！）
            var crownGrid = new int[M + 1, crownSteps + 1];
            for (int m = 0; m <= M; m++)
            {
                int westTopIdx = m * nRows + (nRows - 1);
                int eastCol = (m == 0) ? 0 : (2 * M - m);
                int eastTopIdx = eastCol * nRows + (nRows - 1);

                crownGrid[m, 0] = westTopIdx;
                crownGrid[m, crownSteps] = eastTopIdx;

                Vector3 pW = verts[westTopIdx];
                Vector3 pE = verts[eastTopIdx];
                float spanW = Vector2.Distance(new Vector2(pW.x, pW.z), new Vector2(pE.x, pE.z));

                for (int k = 1; k < crownSteps; k++)
                {
                    float u = k / (float)crownSteps;
                    Vector3 p = Vector3.Lerp(pW, pE, u);
                    float edgeDist01 = Mathf.Min(u, 1f - u);

                    // 梯形分层平顶阶梯岩台：与外周方正阶梯岩墩顶面平滑衔接，杜绝圆滑拱包或白色漏天亮缝
                    float crownRiseMask = tuckNorthCrownUnderForest ? (1f - Smoothstep(42.5f, 51.5f, p.z)) : 1f;
                    float tier1 = Smoothstep(0.04f, 0.16f, edgeDist01) * Mathf.Clamp(spanW * 0.08f, 0.15f, 1.15f);
                    float tier2 = Smoothstep(0.18f, 0.32f, edgeDist01) * Mathf.Clamp(spanW * 0.07f, 0.12f, 0.95f);
                    float rawBlockNoise = CliffValueNoise2D(p.x * 0.11f, p.z * 0.11f, seed + 811);
                    float steppedSlab = Smoothstep(0.22f, 0.78f, rawBlockNoise) * 1.35f * Smoothstep(0.06f, 0.22f, edgeDist01);
                    float sharpRidge = (1f - Mathf.Abs(CliffValueNoise2D(p.x * 0.24f, p.z * 0.24f, seed + 857) * 2f - 1f) - 0.45f)
                                     * 0.85f * Smoothstep(0.04f, 0.16f, edgeDist01);
                    p.y += (tier1 + tier2 + steppedSlab + sharpRidge) * crownRiseMask;
                    if (tuckNorthCrownUnderForest && p.z > 43.0f)
                    {
                        float th = EvaluateWorldHeight(p.x, p.z);
                        if (th > SummitPlateauY + 8.5f)
                        {
                            p.y = Mathf.Min(p.y, th - 0.24f);
                        }
                    }

                    crownGrid[m, k] = verts.Count;
                    verts.Add(p);
                    uvs.Add(new Vector2(p.x * 0.20f, p.z * 0.20f));
                    strataUVs.Add(new Vector4(p.x * 0.5f + p.z * 0.5f, p.y, 0f, 1.25f));

                    // 崖口外侧保持100%纯冷灰岩石（alpha=0），彻底杜绝崖顶灰白毛领描边；仅在腹地松林台面带微弱风化暗苔
                    float centerBand = Smoothstep(0.30f, 0.46f, edgeDist01);
                    float mossAlpha = centerBand * Smoothstep(9.5f, 13.5f, spanW) * 0.42f;
                    if (tuckNorthCrownUnderForest && p.z > 44.5f)
                    {
                        mossAlpha = Mathf.Max(mossAlpha, Smoothstep(44.5f, 53.5f, p.z) * Smoothstep(0.01f, 0.08f, edgeDist01) * 0.96f);
                    }
                    float crownTone = StrataHash01(seed + m * 31 + k * 17);
                    colors.Add(new Color(0.92f, crownTone, 0.5f, mossAlpha));
                }
            }

            // 保持冠顶网格严格流形拓扑绕序：(m: 北->南 -Z, k: 西->东 +X) => Cross(v01-v00, v10-v00) 恒朝外朝上，即使在陡立阶梯侧壁也绝不翻转背向剔除！
            for (int m = 0; m < M; m++)
            {
                for (int k = 0; k < crownSteps; k++)
                {
                    int v00 = crownGrid[m, k];
                    int v10 = crownGrid[m + 1, k];
                    int v11 = crownGrid[m + 1, k + 1];
                    int v01 = crownGrid[m, k + 1];
                    if (v00 != v01 && v01 != v11 && v00 != v11)
                    {
                        tris.Add(v00);
                        tris.Add(v01);
                        tris.Add(v11);
                    }
                    if (v00 != v11 && v11 != v10 && v00 != v10)
                    {
                        tris.Add(v00);
                        tris.Add(v11);
                        tris.Add(v10);
                    }
                }

                // Y=-68m山底水密封口（恒朝下 -Y）
                int wBot0 = m * nRows;
                int wBot1 = (m + 1) * nRows;
                int eBot0 = ((m == 0) ? 0 : (2 * M - m)) * nRows;
                int eBot1 = (2 * M - (m + 1)) * nRows;
                if (wBot0 != eBot0 && eBot0 != eBot1 && wBot0 != eBot1)
                {
                    tris.Add(wBot0);
                    tris.Add(eBot1);
                    tris.Add(eBot0);
                }
                if (wBot0 != wBot1 && wBot1 != eBot1 && wBot0 != eBot1)
                {
                    tris.Add(wBot0);
                    tris.Add(wBot1);
                    tris.Add(eBot1);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, strataUVs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            if (rebuildMeshAssetsOnly)
            {
                BuildBakedSculptedCliffFacadeForMassif(
                    null,
                    assetName,
                    M,
                    perimCols,
                    perimFoot,
                    outNormals,
                    perimArc,
                    totalPerimLen,
                    interiorThickness,
                    coreRecessDepth,
                    baseColCrest,
                    bottomY,
                    seed,
                    allSidesCorridorSafe,
                    tuckNorthCrownUnderForest);
                return null;
            }

            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = null;
            mc.sharedMesh = mesh;

            // 6. 沿整座水密山体周向烘焙与中央谷地北壁同款的高凹凸三维雕刻SM_cliff岩壁立面（前后大幅进退、高矮阶梯交替、后退高冠柱与底部倒楔形内收零平脚）
            BuildBakedSculptedCliffFacadeForMassif(
                go.transform,
                assetName,
                M,
                perimCols,
                perimFoot,
                outNormals,
                perimArc,
                totalPerimLen,
                interiorThickness,
                coreRecessDepth,
                baseColCrest,
                bottomY,
                seed,
                allSidesCorridorSafe,
                tuckNorthCrownUnderForest);

            // 直接基于实心山冠中轴顶点（crownGrid[m, 5]）精确嵌合棱角山脊露头岩块与接地冷杉，赋予山顶自然崎岖天际线且100%零浮空！
            int midK = crownSteps / 2;
            int cragIdx = 0;
            for (int m = 10; m <= M - 10; m += 14)
            {
                Vector3 pW = verts[crownGrid[m, 0]];
                Vector3 pE = verts[crownGrid[m, crownSteps]];
                float spanW = Vector2.Distance(new Vector2(pW.x, pW.z), new Vector2(pE.x, pE.z));
                if (spanW < 8.2f)
                {
                    continue;
                }
                Vector3 spinePos = verts[crownGrid[m, midK]];
                if (tuckNorthCrownUnderForest)
                {
                    continue;
                }
                Vector3 cragDims = new Vector3(
                    Mathf.Min(spanW * 0.62f, 7.6f),
                    2.6f + StrataHash01(seed + cragIdx * 31) * 1.4f,
                    6.8f + StrataHash01(seed + cragIdx * 47) * 1.8f);
                CreateAngularFacetedCragBoulder(
                    go.transform,
                    $"西南山脊实心山冠棱角岩峰_{cragIdx + 1}",
                    $"{assetName}_CrownCrag_{cragIdx}",
                    spinePos + Vector3.down * 0.95f,
                    Quaternion.Euler(0f, cragIdx * 43f, 0f),
                    cragDims,
                    seed + 1900 + cragIdx * 29,
                    allowTopMoss: false);

                if (spanW >= 9.6f && cragIdx % 2 == 0)
                {
                    int firK = (cragIdx % 4 == 0) ? (midK - 1) : (midK + 1);
                    Vector3 firPos = verts[crownGrid[Mathf.Min(M - 6, m + 5), firK]];
                    float firSc = 1.12f + StrataHash01(seed + cragIdx * 59) * 0.20f;
                    PlaceAlignedPrefab(
                        FT + "prefab_Trial_Fir_03_Medium.prefab",
                        go.transform,
                        firPos,
                        Quaternion.Euler(0f, cragIdx * 71f, 0f),
                        Vector3.one * firSc,
                        1.15f,
                        false);
                }
                cragIdx++;
            }

            return go;
        }

        /// <summary>
        /// 缓存高模雕刻山崖预制体（SM_cliff_01/02/03）最高精度LOD0网格在预制体根节点坐标系下的几何数据，用于批量构建无平底石脚的凹凸岩壁。
        /// </summary>
        private sealed class CachedSculptedCliffTemplate
        {
            /// <summary>转换到预制体根节点坐标系下的LOD0网格顶点坐标数组。</summary>
            public Vector3[] rootVerts;

            /// <summary>转换到预制体根节点坐标系下的LOD0网格顶点法线数组。</summary>
            public Vector3[] rootNormals;

            /// <summary>原始LOD0网格的第一套纹理坐标数组。</summary>
            public Vector2[] uvs;

            /// <summary>原始LOD0网格的三角形顶点索引数组。</summary>
            public int[] tris;

            /// <summary>预制体根节点坐标系下的网格包围盒三维尺寸。</summary>
            public Vector3 rawSize;
        }

        /// <summary>按预制体资源路径缓存已提取的高模雕刻山崖LOD0几何模板，避免在生成周向岩柱时重复读取资产。</summary>
        private static readonly Dictionary<string, CachedSculptedCliffTemplate> s_CachedSculptedCliffTemplates =
            new Dictionary<string, CachedSculptedCliffTemplate>();

        /// <summary>
        /// 读取指定高模雕刻山崖预制体的LOD0高精度网格，将其顶点与法线转换到预制体根节点空间并缓存包围盒尺寸。
        /// </summary>
        private static CachedSculptedCliffTemplate GetOrLoadSculptedCliffTemplate(string prefabPath)
        {
            if (s_CachedSculptedCliffTemplates.TryGetValue(prefabPath, out CachedSculptedCliffTemplate cached) && cached != null)
            {
                return cached;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                return null;
            }

            MeshFilter targetMf = null;
            if (prefab.TryGetComponent<LODGroup>(out LODGroup lg))
            {
                LOD[] lods = lg.GetLODs();
                if (lods != null && lods.Length > 0 && lods[0].renderers != null)
                {
                    foreach (Renderer r in lods[0].renderers)
                    {
                        if (r != null && r.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                        {
                            targetMf = mf;
                            break;
                        }
                    }
                }
            }
            if (targetMf == null)
            {
                foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf != null && mf.sharedMesh != null && !mf.gameObject.name.EndsWith("_lod", StringComparison.OrdinalIgnoreCase))
                    {
                        targetMf = mf;
                        break;
                    }
                }
            }
            if (targetMf == null || targetMf.sharedMesh == null)
            {
                return null;
            }

            Mesh src = targetMf.sharedMesh;
            Vector3[] srcV = src.vertices;
            Vector3[] srcN = src.normals;
            Vector2[] srcUV = src.uv;
            int[] srcT = src.triangles;
            if (srcV == null || srcV.Length == 0 || srcT == null || srcT.Length == 0)
            {
                return null;
            }

            Matrix4x4 mfToRoot = prefab.transform.worldToLocalMatrix * targetMf.transform.localToWorldMatrix;
            Matrix4x4 normalMat = mfToRoot.inverse.transpose;
            var rootV = new Vector3[srcV.Length];
            var rootN = new Vector3[srcV.Length];
            Vector3 bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int k = 0; k < srcV.Length; k++)
            {
                Vector3 p = mfToRoot.MultiplyPoint3x4(srcV[k]);
                rootV[k] = p;
                if (p.x < bMin.x) bMin.x = p.x;
                if (p.y < bMin.y) bMin.y = p.y;
                if (p.z < bMin.z) bMin.z = p.z;
                if (p.x > bMax.x) bMax.x = p.x;
                if (p.y > bMax.y) bMax.y = p.y;
                if (p.z > bMax.z) bMax.z = p.z;

                Vector3 n = (srcN != null && k < srcN.Length) ? srcN[k] : Vector3.forward;
                Vector3 rn = normalMat.MultiplyVector(n);
                rootN[k] = rn.sqrMagnitude > 1e-6f ? rn.normalized : Vector3.forward;
            }

            if (mfToRoot.determinant < 0f)
            {
                int[] flippedT = (int[])srcT.Clone();
                for (int t = 0; t < flippedT.Length; t += 3)
                {
                    int tmp = flippedT[t + 1];
                    flippedT[t + 1] = flippedT[t + 2];
                    flippedT[t + 2] = tmp;
                }
                srcT = flippedT;
            }

            Vector3 sz = bMax - bMin;
            sz.x = Mathf.Max(0.5f, sz.x);
            sz.y = Mathf.Max(0.5f, sz.y);
            sz.z = Mathf.Max(0.5f, sz.z);

            var tpl = new CachedSculptedCliffTemplate
            {
                rootVerts = rootV,
                rootNormals = rootN,
                uvs = (srcUV != null && srcUV.Length == srcV.Length) ? srcUV : new Vector2[srcV.Length],
                tris = srcT,
                rawSize = sz
            };
            s_CachedSculptedCliffTemplates[prefabPath] = tpl;
            return tpl;
        }

        /// <summary>
        /// 沿水密山体周向排布与中央谷地北壁同款的高模雕刻岩崖模块（SM_cliff_01/02/03四向轮换、前后凹凸进退、高矮交替阶梯崖台与后退高冠柱），
        /// 并对每块岩石底部施加向山体内部的陡峭倒楔形收根与窄山脊防穿透裁剪，在还原凹凸不平石壁设计的同时彻底消除任何平底石脚。
        /// </summary>
        private static void BuildBakedSculptedCliffFacadeForMassif(
            Transform massifParent,
            string baseAssetName,
            int M,
            int perimCols,
            Vector3[] perimFoot,
            Vector3[] outNormals,
            float[] perimArc,
            float totalPerimLen,
            float[] interiorThickness,
            float[] coreRecessDepth,
            float[] baseColCrest,
            float bottomY,
            int seed,
            bool allSidesCorridorSafe,
            bool tuckNorthCrownUnderForest)
        {
            (string path, float cardinalYaw)[] cliffPalette =
            {
                (DFE + "Nature/SM_cliff_01.prefab", 0f),
                (DFE + "Nature/SM_cliff_03.prefab", 90f),
                (DFE + "Nature/SM_cliff_02.prefab", 0f),
                (DFE + "Nature/SM_cliff_01.prefab", 180f),
                (DFE + "Nature/SM_cliff_03.prefab", 270f),
                (DFE + "Nature/SM_cliff_01.prefab", 90f),
                (DFE + "Nature/SM_cliff_02.prefab", 180f),
                (DFE + "Nature/SM_cliff_03.prefab", 0f),
                (DFE + "Nature/SM_cliff_01.prefab", 270f),
                (DFE + "Nature/SM_cliff_02.prefab", 90f)
            };

            var outVerts = new List<Vector3>(96000);
            var outNormalsList = new List<Vector3>(96000);
            var outUVs = new List<Vector2>(96000);
            var outStrataUVs = new List<Vector4>(96000);
            var outColors = new List<Color>(96000);
            var outTris = new List<int>(240000);

            Vector3 nePromOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 neUAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 neVAx = new Vector3(0.60f, 0f, 0.80f);
            bool isGolemPortal = baseAssetName.IndexOf("GolemPortal", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isSoutheastMassif = baseAssetName.IndexOf("SoutheastGorge", StringComparison.OrdinalIgnoreCase) >= 0;

            void AppendSculptedBlock(
                int variantIdx,
                Vector3 anchorFp,
                Vector3 outN,
                float yawJitterDeg,
                float tiltDeg,
                float targetWidth,
                float targetHeight,
                float targetDepth,
                float targetTopY,
                float targetFrontOffset,
                float localInterior,
                bool isGroundedPrimary,
                bool tuckTopIntoUpperTier,
                bool protectCorridorWalkBand,
                bool isAreaA2TerraceEdge)
            {
                var spec = cliffPalette[((variantIdx % cliffPalette.Length) + cliffPalette.Length) % cliffPalette.Length];
                CachedSculptedCliffTemplate tpl = GetOrLoadSculptedCliffTemplate(spec.path);
                if (tpl == null)
                {
                    return;
                }

                bool quarterTurn = Mathf.Abs(Mathf.DeltaAngle(spec.cardinalYaw, 90f)) < 45f
                                || Mathf.Abs(Mathf.DeltaAngle(spec.cardinalYaw, -90f)) < 45f;
                Vector3 scaleVec = quarterTurn
                    ? new Vector3(targetDepth / tpl.rawSize.x, targetHeight / tpl.rawSize.y, targetWidth / tpl.rawSize.z)
                    : new Vector3(targetWidth / tpl.rawSize.x, targetHeight / tpl.rawSize.y, targetDepth / tpl.rawSize.z);

                Vector3 nOut = new Vector3(outN.x, 0f, outN.z).normalized;
                // 与中央谷地北壁（PlaceVerticalPrismaticPillar）保持一致的直立粗壮岩块姿态，不前倾尖顶，避免产生尖锥石笋感
                Quaternion wallFrame = Quaternion.LookRotation(nOut, Vector3.up)
                                     * Quaternion.Euler(tiltDeg * 0.4f, 0f, tiltDeg);
                Quaternion rot = wallFrame * Quaternion.Euler(0f, spec.cardinalYaw + yawJitterDeg, 0f);

                int vCount = tpl.rootVerts.Length;
                var tmpV = new Vector3[vCount];
                var tmpN = new Vector3[vCount];
                float curMaxY = float.MinValue;
                float curMinY = float.MaxValue;

                for (int k = 0; k < vCount; k++)
                {
                    Vector3 sv = Vector3.Scale(tpl.rootVerts[k], scaleVec);
                    Vector3 wp = anchorFp + rot * sv;
                    tmpV[k] = wp;
                    if (wp.y > curMaxY) curMaxY = wp.y;
                    if (wp.y < curMinY) curMinY = wp.y;

                    Vector3 rn = tpl.rootNormals[k];
                    Vector3 invScaleN = new Vector3(
                        rn.x / Mathf.Max(0.05f, scaleVec.x),
                        rn.y / Mathf.Max(0.05f, scaleVec.y),
                        rn.z / Mathf.Max(0.05f, scaleVec.z));
                    Vector3 wn = rot * invScaleN;
                    tmpN[k] = wn.sqrMagnitude > 1e-6f ? wn.normalized : nOut;
                }

                // 按全高外法线包围极值半嵌合入方正块状主体石壁（与中央谷地北壁半埋嵌合方式完全一致）
                float bandLowY = curMaxY - Mathf.Max(3.5f, (curMaxY - curMinY) * 0.72f);
                float bandHighY = curMaxY - 0.15f;
                float upperMaxProj = float.MinValue;
                float fullMaxProj = float.MinValue;
                for (int k = 0; k < vCount; k++)
                {
                    float proj = tmpV[k].x * nOut.x + tmpV[k].z * nOut.z;
                    if (proj > fullMaxProj) fullMaxProj = proj;
                    if (tmpV[k].y >= bandLowY && tmpV[k].y <= bandHighY && proj > upperMaxProj)
                    {
                        upperMaxProj = proj;
                    }
                }
                if (upperMaxProj < -1e10f)
                {
                    upperMaxProj = fullMaxProj;
                }

                float deltaY = targetTopY - curMaxY;
                float desiredProj = (anchorFp.x * nOut.x + anchorFp.z * nOut.z) + targetFrontOffset;
                float shiftOut = desiredProj - upperMaxProj;
                Vector3 posShift = nOut * shiftOut + new Vector3(0f, deltaY, 0f);

                float actualMinY = curMinY + deltaY;
                float actualMaxY = targetTopY;
                float taperSpan = Mathf.Clamp((actualMaxY - actualMinY) * 0.28f, 7.2f, 10.8f);
                float taperTopY = isGroundedPrimary
                    ? Mathf.Min(anchorFp.y - 0.55f, actualMinY + 9.2f)
                    : (actualMinY + taperSpan);
                if (isAreaA2TerraceEdge && targetTopY > 0f)
                {
                    // 区域A2下沉石台高程为-2.40m，确保石台地坪以上完整保留原始垂直雕凿岩柱，仅在-3.25m地坪以下向深渊山核倒楔形收根
                    taperTopY = Mathf.Min(taperTopY, -3.25f);
                }

                Vector3 coreTargetXZ = anchorFp - nOut * Mathf.Min(4.6f, localInterior * 0.45f);
                Vector3 wedgeNormalTarget = (-nOut * 0.80f + Vector3.down * 0.60f).normalized;
                int baseVertexOffset = outVerts.Count;

                for (int k = 0; k < vCount; k++)
                {
                    Vector3 v = tmpV[k] + posShift;
                    Vector3 nrm = tmpN[k];

                    // 1. 底部陡峭倒楔形向山核收根：彻底消除任何悬空或台阶处露出平底石脚的岩石
                    if (v.y < taperTopY)
                    {
                        float uBot = Smoothstep(taperTopY, actualMinY, v.y);
                        float inwardPull = uBot * Mathf.Min(5.2f, localInterior * 0.52f);
                        v -= nOut * inwardPull;
                        v.x = Mathf.Lerp(v.x, coreTargetXZ.x, uBot * 0.36f);
                        v.z = Mathf.Lerp(v.z, coreTargetXZ.z, uBot * 0.36f);
                        nrm = Vector3.Slerp(nrm, wedgeNormalTarget, uBot * 0.76f).normalized;
                    }

                    // 2. 深渊接力下层岩柱顶端3.8m平滑内嵌于上层收根内部，实现上下层100%无缝过渡
                    if (tuckTopIntoUpperTier && v.y > actualMaxY - 3.8f)
                    {
                        float uTop = Smoothstep(actualMaxY - 3.8f, actualMaxY, v.y);
                        v -= nOut * (uTop * Mathf.Min(3.8f, localInterior * 0.42f));
                        v.x = Mathf.Lerp(v.x, coreTargetXZ.x, uTop * 0.22f);
                        v.z = Mathf.Lerp(v.z, coreTargetXZ.z, uTop * 0.22f);
                    }

                    // 3. 通行走廊、战斗场地与区域A2下沉石台行走净空带保护（保留全部内凹深槽，仅限制行走高度处外凸不侵入路面）
                    if (protectCorridorWalkBand)
                    {
                        float walkLow = isAreaA2TerraceEdge ? -2.65f : (anchorFp.y - 0.45f);
                        float walkHigh = isAreaA2TerraceEdge ? 1.85f : (anchorFp.y + 4.75f);
                        float wMask = Smoothstep(walkLow - 1.4f, walkLow + 0.15f, v.y)
                                    * (1f - Smoothstep(walkHigh, walkHigh + 2.8f, v.y));
                        if (wMask > 1e-3f)
                        {
                            float curOut = (v.x - anchorFp.x) * nOut.x + (v.z - anchorFp.z) * nOut.z;
                            float maxWalkOut = isAreaA2TerraceEdge
                                ? 0.32f
                                : Mathf.Min(Mathf.Max(targetFrontOffset, -0.15f) + 0.12f, 0.34f);
                            if (curOut > maxWalkOut)
                            {
                                v -= nOut * ((curOut - maxWalkOut) * wMask);
                            }
                        }
                    }

                    // 4. 窄山脊与山鼻转角防穿透裁剪：严禁一侧岩柱背部穿出对侧或相邻垂直山壁
                    for (int p = 0; p < perimCols; p += 3)
                    {
                        Vector3 otherN = outNormals[p];
                        if (otherN.x * nOut.x + otherN.z * nOut.z >= 0.08f)
                        {
                            continue;
                        }
                        float dx = v.x - perimFoot[p].x;
                        float dz = v.z - perimFoot[p].z;
                        if (dx * dx + dz * dz > 225f)
                        {
                            continue;
                        }
                        float dOther = dx * otherN.x + dz * otherN.z;
                        if (dOther > -0.68f)
                        {
                            v -= otherN * (dOther + 0.68f);
                        }
                    }

                    // 5. C形路上段至B1转角松林草顶保护：退入崖顶草缘1.15m后方的岩柱背部压入松林地表以下，杜绝灰石鼓包穿出草地
                    if (tuckNorthCrownUnderForest && v.z > 43.5f)
                    {
                        float curOutFromFp = (v.x - anchorFp.x) * nOut.x + (v.z - anchorFp.z) * nOut.z;
                        if (curOutFromFp < -1.15f)
                        {
                            float th = EvaluateWorldHeight(v.x, v.z);
                            if (th > SummitPlateauY + 8.2f && v.y > th - 0.22f)
                            {
                                v.y = th - 0.22f;
                            }
                        }
                    }

                    float finalOut = (v.x - anchorFp.x) * nOut.x + (v.z - anchorFp.z) * nOut.z;
                    float reliefAO = Mathf.Lerp(0.48f, 1.00f, Smoothstep(-1.85f, -0.05f, finalOut));

                    outVerts.Add(v);
                    outNormalsList.Add(nrm);
                    outUVs.Add(tpl.uvs[k]);
                    outStrataUVs.Add(new Vector4(0f, v.y, 0f, 0.50f));
                    outColors.Add(new Color(reliefAO, 0.5f, 0.5f, 0f));
                }

                int[] tArr = tpl.tris;
                for (int t = 0; t < tArr.Length; t++)
                {
                    outTris.Add(baseVertexOffset + tArr[t]);
                }
            }

            float[] reliefWave = { 1.00f, -1.00f, 0.80f, -1.12f, 0.94f, -0.88f, 0.72f, -1.05f };
            float sCursor = 0.6f;
            int stIdx = 0;
            int lastVariant = -1;

            while (sCursor < totalPerimLen - 2.2f)
            {
                int colIdx = 0;
                float segT = 0f;
                for (int i = 0; i < perimCols; i++)
                {
                    if (perimArc[i + 1] >= sCursor || i == perimCols - 1)
                    {
                        colIdx = i;
                        float dArc = Mathf.Max(0.05f, perimArc[i + 1] - perimArc[i]);
                        segT = Mathf.Clamp01((sCursor - perimArc[i]) / dArc);
                        break;
                    }
                }

                Vector3 fp = Vector3.Lerp(perimFoot[colIdx], perimFoot[colIdx + 1], segT);
                Vector3 outN = Vector3.Lerp(outNormals[colIdx], outNormals[colIdx + 1], segT);
                outN.y = 0f;
                outN = outN.sqrMagnitude > 1e-5f ? outN.normalized : outNormals[colIdx];
                Vector3 tang = new Vector3(-outN.z, 0f, outN.x);

                float localInterior = Mathf.Lerp(interiorThickness[colIdx], interiorThickness[colIdx + 1], segT);
                float localCoreRecess = Mathf.Lerp(coreRecessDepth[colIdx], coreRecessDepth[colIdx + 1], segT);
                float localTargetCrest = Mathf.Lerp(baseColCrest[colIdx], baseColCrest[colIdx + 1], segT);

                int prev4 = (colIdx - 4 + perimCols) % perimCols;
                int next4 = (colIdx + 4) % perimCols;
                Vector3 chord = perimFoot[next4] - perimFoot[prev4];
                chord.y = 0f;
                if (chord.sqrMagnitude > 1e-5f) chord.Normalize();
                Vector3 dNorm = outNormals[next4] - outNormals[prev4];
                dNorm.y = 0f;
                float turnDot = Vector3.Dot(chord, dNorm);
                bool isConvexNose = turnDot > 0.14f;

                int hSeed = seed * 53 + stIdx * 37;
                // 参照中央谷地北壁的嵌合间距（每11.5m~16.0m点缀嵌合粗壮宽幅SM_cliff奇石与崖冠岩齿，绝不密集排成尖刺篱笆）
                float stepS = isConvexNose
                    ? Mathf.Lerp(9.5f, 12.2f, StrataHash01(hSeed + 1))
                    : Mathf.Lerp(11.8f, 16.2f, StrataHash01(hSeed + 1));

                // 处理东北一体山体在山巅松林后背与B1左入口圆角处的渐隐与剔除，保持与马蹄形层状板岩壁平滑衔接
                if (tuckNorthCrownUnderForest)
                {
                    Vector3 relP = fp - nePromOrig;
                    float uLoc = Vector3.Dot(relP, neUAx);
                    float vLoc = Vector3.Dot(relP, neVAx);
                    bool isFrontCliff = vLoc >= EvaluateSummitHorseshoeCliffV(uLoc) - 2.2f;
                    if ((!isFrontCliff && uLoc > -14.5f) || (isFrontCliff && fp.z > 44.0f))
                    {
                        sCursor += stepS;
                        stIdx++;
                        continue;
                    }
                }

                if (localInterior < 8.8f)
                {
                    sCursor += stepS;
                    stIdx++;
                    continue;
                }

                int colHalf = (colIdx <= M) ? 0 : 1;
                bool isAreaA2TerraceEdge = (!allSidesCorridorSafe && colHalf == 0 && fp.z >= -26.8f);
                bool isCorridorProtected = isGolemPortal
                    ? (colHalf == 0)
                    : (!allSidesCorridorSafe
                        ? (colHalf == 1 || isAreaA2TerraceEdge)
                        : (!isSoutheastMassif || (colHalf == 0 && fp.z > -58.5f)));

                int varIdx = (stIdx * 3 + seed) % cliffPalette.Length;
                if (varIdx == lastVariant)
                {
                    varIdx = (varIdx + 1) % cliffPalette.Length;
                }
                lastVariant = varIdx;

                float hashD = StrataHash01(hSeed + 5);
                float hashH = StrataHash01(hSeed + 11);
                float hashW = StrataHash01(hSeed + 17);

                // 半埋嵌合入方正凹凸岩壁内部：仅让宽厚凿切岩肋与顶部1.2m~2.6m奇石齿自然探出阶梯崖台（1:1对应参考图顶部零星冠石与山腰竖肋）
                bool isGolemHorseshoeWall = (!allSidesCorridorSafe && colHalf == 1 && fp.z < -62.0f);
                float frontOffset = isGolemHorseshoeWall
                    ? Mathf.Lerp(0.05f, 1.05f, hashD)
                    : (isCorridorProtected
                        ? Mathf.Lerp(-0.35f, 0.48f, hashD)
                        : Mathf.Lerp(0.15f, 1.35f, hashD));
                float mainTopY = (stIdx % 2 == 0)
                    ? (localTargetCrest + Mathf.Lerp(1.05f, 2.55f, hashH))
                    : (localTargetCrest - Mathf.Lerp(2.20f, 5.80f, hashH));

                // 严格限制高宽比<=1.75（宽13.2m~16.6m、高20.5m~26.5m），根除细瘦拉长尖锥感，并将底部9m陡峭内收埋入实心山体（100%零平底石脚）
                float targetWidth = Mathf.Lerp(13.2f, 16.6f, hashW);
                float targetHeight = Mathf.Lerp(20.5f, 26.5f, hashH);
                float targetDepth = Mathf.Clamp(localInterior * 0.58f, 6.2f, 11.4f);
                float yawJit = (StrataHash01(hSeed + 23) - 0.5f) * 24f;
                float tiltDeg = ((stIdx % 3) - 1) * 1.8f;

                AppendSculptedBlock(
                    varIdx,
                    fp,
                    outN,
                    yawJit,
                    tiltDeg,
                    targetWidth,
                    targetHeight,
                    targetDepth,
                    mainTopY,
                    frontOffset,
                    localInterior,
                    isGroundedPrimary: false,
                    tuckTopIntoUpperTier: false,
                    protectCorridorWalkBand: isCorridorProtected,
                    isAreaA2TerraceEdge: isAreaA2TerraceEdge);

                sCursor += stepS;
                stIdx++;
            }

            if (outVerts.Count == 0 || outTris.Count == 0)
            {
                return;
            }

            string facadeAssetName = baseAssetName + "_SculptedFacade";
            string facadeMeshPath = GeneratedMeshDir + "/" + facadeAssetName + ".asset";
            Mesh facadeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(facadeMeshPath);
            if (facadeMesh == null)
            {
                facadeMesh = new Mesh { name = facadeAssetName };
                AssetDatabase.CreateAsset(facadeMesh, facadeMeshPath);
            }
            facadeMesh.Clear();
            facadeMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            facadeMesh.SetVertices(outVerts);
            facadeMesh.SetNormals(outNormalsList);
            facadeMesh.SetUVs(0, outUVs);
            facadeMesh.SetUVs(1, outStrataUVs);
            facadeMesh.SetColors(outColors);
            facadeMesh.SetTriangles(outTris, 0);
            facadeMesh.RecalculateTangents();
            facadeMesh.RecalculateBounds();
            EditorUtility.SetDirty(facadeMesh);

            if (massifParent == null)
            {
                return;
            }

            var facadeGo = new GameObject(facadeAssetName);
            facadeGo.transform.SetParent(massifParent, false);
            facadeGo.AddComponent<MeshFilter>().sharedMesh = facadeMesh;
            var fmr = facadeGo.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            fmr.receiveShadows = true;
            var fmc = facadeGo.AddComponent<MeshCollider>();
            fmc.sharedMesh = null;
            fmc.sharedMesh = facadeMesh;
        }

        /// <summary>
        /// 沿窄峡谷水平层理石壁表面生成紧贴岩阶蜿蜒而下并在山脚蔓延至石板路缘的三维苍劲分叉黑树根网：
        /// 通过向石壁发射水平射线采样真实岩面Z坐标，保证每一节树根100%紧贴在可见岩壁外表面（既不没入岩石内部消失，也不悬空飘浮），还原概念图2左右石壁盘根效果。
        /// </summary>
        private static GameObject CreateWallHuggingGorgeRootCluster(
            Transform parent,
            string objName,
            string assetKey,
            float centerX,
            float roadY,
            bool northWall,
            float topHeightAboveRoad,
            int seed)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_GorgeWallRoots_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_GorgeWallRoots_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float SampleWallSurfaceZ(float wx, float wy)
            {
                Vector3 rayOrigin = new Vector3(wx, wy, -0.48f);
                Vector3 rayDir = northWall ? Vector3.forward : Vector3.back;
                if (Physics.Raycast(rayOrigin, rayDir, out RaycastHit hit, 7.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    return hit.point.z;
                }
                return northWall ? 2.25f : -3.20f;
            }

            void AppendRootTube(List<Vector3> pts, float rStart, float rEnd)
            {
                if (pts.Count < 2)
                {
                    return;
                }
                const int sides = 6;
                int baseV = verts.Count;
                int count = pts.Count;
                for (int s = 0; s < count; s++)
                {
                    float t = s / (float)(count - 1);
                    float rad = Mathf.Lerp(rStart, rEnd, Mathf.Pow(t, 0.72f));
                    Vector3 tang = (s < count - 1) ? (pts[s + 1] - pts[s]).normalized : (pts[s] - pts[s - 1]).normalized;
                    if (tang.sqrMagnitude < 1e-5f)
                    {
                        tang = Vector3.down;
                    }
                    Vector3 sideA = Vector3.Cross(tang, Mathf.Abs(tang.z) < 0.85f ? Vector3.forward : Vector3.right).normalized;
                    Vector3 sideB = Vector3.Cross(tang, sideA).normalized;
                    for (int k = 0; k < sides; k++)
                    {
                        float ang = (k / (float)sides) * Mathf.PI * 2f;
                        Vector3 n = sideA * Mathf.Cos(ang) + sideB * Mathf.Sin(ang);
                        verts.Add(pts[s] + n * rad);
                        norms.Add(n);
                        uvs.Add(new Vector2(k / (float)sides, s * 0.38f));
                    }
                }
                for (int s = 0; s < count - 1; s++)
                {
                    for (int k = 0; k < sides; k++)
                    {
                        int kNext = (k + 1) % sides;
                        int i00 = baseV + s * sides + k;
                        int i01 = baseV + s * sides + kNext;
                        int i10 = baseV + (s + 1) * sides + k;
                        int i11 = baseV + (s + 1) * sides + kNext;
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    }
                }
            }

            float inSign = northWall ? -1.0f : 1.0f;
            for (int m = 0; m < 3; m++)
            {
                int mSeed = seed * 37 + m * 23;
                float startX = centerX + (m - 1) * 0.52f + (StrataHash01(mSeed) - 0.5f) * 0.28f;
                float startY = roadY + topHeightAboveRoad * Mathf.Lerp(0.82f, 1.08f, StrataHash01(mSeed + 3));
                float r0 = Mathf.Lerp(0.085f, 0.135f, StrataHash01(mSeed + 7));
                const int steps = 15;
                var mainPts = new List<Vector3>(steps + 1);
                float curX = startX;

                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    curX += Mathf.Sin(t * 6.4f + mSeed * 0.9f) * 0.14f + (StrataHash01(mSeed + s * 11) - 0.5f) * 0.08f;
                    float wy;
                    float wz;
                    if (t < 0.80f)
                    {
                        float wt = t / 0.80f;
                        wy = Mathf.Lerp(startY, roadY + 0.16f, wt);
                        float surfZ = SampleWallSurfaceZ(curX, wy);
                        wz = surfZ + inSign * (Mathf.Lerp(r0, r0 * 0.45f, wt) * 0.52f);
                    }
                    else
                    {
                        float ft = (t - 0.80f) / 0.20f;
                        wy = Mathf.Lerp(roadY + 0.16f, roadY + 0.025f, ft);
                        float baseSurfZ = SampleWallSurfaceZ(curX, roadY + 0.22f);
                        wz = baseSurfZ + inSign * Mathf.Lerp(0.08f, 0.58f + StrataHash01(mSeed + 41) * 0.34f, ft);
                    }
                    mainPts.Add(new Vector3(curX, wy, wz));
                }
                AppendRootTube(mainPts, r0, 0.020f);

                // 从主根中段分叉出斜向攀附岩缝的副根须
                for (int br = 0; br < 2; br++)
                {
                    int bSeed = mSeed + 109 + br * 31;
                    int splitIdx = 3 + br * 4;
                    Vector3 origin = mainPts[splitIdx];
                    var subPts = new List<Vector3> { origin };
                    float bx = origin.x;
                    float dirX = (br == 0 ? 1f : -1f) * Mathf.Lerp(0.18f, 0.34f, StrataHash01(bSeed + 5));
                    for (int bs = 1; bs <= 7; bs++)
                    {
                        float bt = bs / 7f;
                        bx += dirX + Mathf.Sin(bt * 4.5f + bSeed) * 0.08f;
                        float by = Mathf.Max(roadY + 0.03f, origin.y - bs * 0.34f);
                        float bSurfZ = SampleWallSurfaceZ(bx, Mathf.Max(roadY + 0.22f, by));
                        float floorOut = (by <= roadY + 0.12f) ? Mathf.Lerp(0.08f, 0.42f, 1f - (by - roadY) / 0.12f) : 0.035f;
                        subPts.Add(new Vector3(bx, by, bSurfZ + inSign * floorOut));
                    }
                    AppendRootTube(subPts, r0 * 0.56f, 0.012f);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateDarkGnarledRootBarkMaterial();
            return go;
        }

        /// <summary>
        /// 完整组装1:1高细节区块四（东侧幽暗窄峡谷 + 定稿方案2平直C形贴山悬崖路：厚实岩凿层岩崖台、不规则斜裂古石板与湿泥水洼、4段浅灰干砌断垣、内侧5级折裂黑岩矮阶与墙根乱石、29度斜挑鹰嘴巨岩垂根、外突岩嘴披风守望者石像与7座青苔歪碑）。
        /// </summary>
        private static void BuildRefinedBlock4CCurveCliffRoad(Transform root, Transform rockGrp)
        {
            // =========================================================================
            // 1. 构建窄峡谷至C形悬崖路全段泥石路面、4段干砌断垣、外侧厚实层岩崖台、守望岩嘴斜托岩肋与内侧5级折裂黑岩矮阶
            // =========================================================================
            var cRoadGrp = CreateChildGroup(root, "C形贴山悬崖路方案2_全3D碎裂石板与守望岩鼻");
            CreateRefinedCCurveRoadDeck(
                cRoadGrp,
                "窄峡谷至C形悬崖路全贯通3D雕凿碎裂古石板路面",
                out List<Vector3> densePts,
                out List<Vector3> denseTang,
                out List<float> baseOuterWidths,
                out List<float> spurExtras,
                out int lastRoadIdx,
                out Vector3[] ccurveAbyssBrinkPts,
                out Vector3 watcherSpurPos);
            CreateCCurveMonolithicBedrockLedgeAndShelves(
                cRoadGrp,
                "C形悬崖路外侧厚实层岩崖台与内侧5级折裂黑岩矮阶",
                densePts,
                denseTang,
                baseOuterWidths,
                spurExtras,
                lastRoadIdx);
            CreateCCurveInnerMountainBedrockApron(cRoadGrp, "窄峡谷与C形悬崖路靠山水密暗板岩基座");
            BuildCCurvePhotogrammetryDryStoneParapetSpans(cRoadGrp, densePts, denseTang, baseOuterWidths, lastRoadIdx);
            Physics.SyncTransforms();

            // 按目标Z坐标在平滑道路采样序列中查询最近点、切线与左内向法线
            void SampleCCurveAtZ(float targetZ, out Vector3 centerPt, out Vector3 tangXZ, out Vector3 leftInXZ, out float baseOutW)
            {
                int bestIdx = 0;
                float bestDz = float.MaxValue;
                for (int i = 0; i <= lastRoadIdx; i++)
                {
                    if (densePts[i].x < 48.0f) continue;
                    float dz = Mathf.Abs(densePts[i].z - targetZ);
                    if (dz < bestDz)
                    {
                        bestDz = dz;
                        bestIdx = i;
                    }
                }
                centerPt = densePts[bestIdx];
                tangXZ = denseTang[bestIdx];
                leftInXZ = new Vector3(-tangXZ.z, 0f, tangXZ.x);
                baseOutW = baseOuterWidths[bestIdx];
            }

            // =========================================================================
            // 2. 东侧幽暗窄峡谷（X=19.5..46.5，保留双侧湿黑板岩墙根歪斜素石残碑、贴岩盘根、路中镜面浅水洼与一线天冷银顶光）
            // =========================================================================
            var gorgeDetailGrp = CreateChildGroup(root, "东侧窄峡谷概念图2湿岩脚古墓碑与盘根细节");

            var gorgeToeSlabs = new List<(Vector3, Vector3, Vector3)>();
            float[] slabXs = { 21.2f, 24.5f, 28.2f, 31.8f, 35.4f, 39.2f, 43.0f };
            for (int si = 0; si < slabXs.Length; si++)
            {
                float sx = slabXs[si];
                float rY = Mathf.Lerp(0.04f, 0.48f, Mathf.InverseLerp(16.0f, 46.5f, sx));
                gorgeToeSlabs.Add((new Vector3(sx, rY + 0.05f, 2.04f + (si % 2) * 0.12f), new Vector3(0.92f, 0.20f, 0.58f), new Vector3(7f, si * 29f, -9f)));
                gorgeToeSlabs.Add((new Vector3(sx + 1.1f, rY + 0.05f, -2.96f - (si % 2) * 0.12f), new Vector3(0.88f, 0.20f, 0.56f), new Vector3(-7f, si * 37f + 15f, 8f)));
            }
            CreateScatteredAshlarRubbleCluster(gorgeDetailGrp, "窄峡谷双侧墙根碎裂扁平残石片", "Gorge_ToeSlabs", Vector3.zero, Quaternion.identity, gorgeToeSlabs.ToArray());

            string[] gorgeBareStoneGraves =
            {
                GY + "Prefabs/Props/prefab_Grave_1.prefab",
                GY + "Prefabs/Props/prefab_Grave_2.prefab",
                GY + "Prefabs/Props/prefab_Grave_4.prefab",
                GY + "Prefabs/Props/prefab_Grave_1.prefab"
            };
            (float gx, float gz, float yaw, float pitch, float roll, float sc)[] gorgeGraveSpecs =
            {
                (23.0f,  1.96f, 172f, -15f,  10f, 0.94f),
                (25.6f,  2.04f, 186f, -22f, -14f, 0.86f),
                (28.4f,  1.98f, 176f, -13f,   8f, 0.98f),
                (33.0f,  2.02f, 184f, -18f, -10f, 0.90f),
                (38.2f,  2.00f, 174f, -14f,  11f, 0.92f),
                (43.4f,  2.08f, 182f, -19f,  -9f, 0.88f),
                (24.2f, -2.88f,  10f, -16f, -12f, 0.92f),
                (27.2f, -2.84f,  -8f, -14f,  10f, 0.96f),
                (31.2f, -2.94f,   6f, -21f, -15f, 0.86f),
                (36.4f, -2.88f, -10f, -15f,   9f, 0.94f),
                (41.6f, -2.92f,   8f, -18f, -11f, 0.90f)
            };
            var gorgeGraveGrp = CreateChildGroup(gorgeDetailGrp, "窄峡谷双侧墙根斜倚风化古墓碑");
            for (int gg = 0; gg < gorgeGraveSpecs.Length; gg++)
            {
                var gs = gorgeGraveSpecs[gg];
                float roadY = Mathf.Lerp(0.04f, 0.50f, Mathf.InverseLerp(16.0f, 47.0f, gs.gx));
                PlaceAlignedPrefab(
                    gorgeBareStoneGraves[gg % gorgeBareStoneGraves.Length],
                    gorgeGraveGrp,
                    new Vector3(gs.gx, roadY, gs.gz),
                    Quaternion.Euler(gs.pitch, gs.yaw, gs.roll),
                    Vector3.one * gs.sc,
                    0.18f,
                    true,
                    $"窄峡谷斜倚古墓碑_{gg + 1}");
            }
            ApplyElevationWeatheringToHierarchy(gorgeGraveGrp.gameObject, "GorgeToeWet", 0.22f);

            float[] northRootXs = { 22.2f, 26.8f, 32.0f, 37.6f, 43.2f };
            for (int nr = 0; nr < northRootXs.Length; nr++)
            {
                float rx = northRootXs[nr];
                float rY = Mathf.Lerp(0.04f, 0.50f, Mathf.InverseLerp(16.0f, 47.0f, rx));
                CreateWallHuggingGorgeRootCluster(gorgeDetailGrp, $"窄峡谷北壁贴岩蜿蜒盘根_{nr + 1}", $"North_{nr}", rx, rY, northWall: true, topHeightAboveRoad: 4.35f + (nr % 2) * 0.85f, seed: 24100 + nr * 41);
            }
            float[] southRootXs = { 22.8f, 28.0f, 33.8f, 39.4f, 44.6f };
            for (int sr = 0; sr < southRootXs.Length; sr++)
            {
                float rx = southRootXs[sr];
                float rY = Mathf.Lerp(0.04f, 0.50f, Mathf.InverseLerp(16.0f, 47.0f, rx));
                CreateWallHuggingGorgeRootCluster(gorgeDetailGrp, $"窄峡谷南壁贴岩蜿蜒盘根_{sr + 1}", $"South_{sr}", rx, rY, northWall: false, topHeightAboveRoad: 4.45f + (sr % 2) * 0.80f, seed: 24500 + sr * 43);
            }

            (float dx, float dz, float sc)[] gorgeGrassTufts =
            {
                (22.6f,  1.52f, 0.65f), (24.8f, -2.36f, 0.68f), (27.4f,  1.46f, 0.62f),
                (30.2f, -2.42f, 0.66f), (34.0f,  1.54f, 0.64f), (36.8f, -2.34f, 0.66f),
                (40.8f,  1.58f, 0.62f), (43.6f, -2.30f, 0.68f)
            };
            for (int gt = 0; gt < gorgeGrassTufts.Length; gt++)
            {
                var tf = gorgeGrassTufts[gt];
                float roadY = Mathf.Lerp(0.04f, 0.50f, Mathf.InverseLerp(16.0f, 47.0f, tf.dx));
                PlaceAlignedPrefab(
                    GE + "SM_DriedGrass_01a.prefab",
                    gorgeDetailGrp,
                    new Vector3(tf.dx, roadY + 0.02f, tf.dz),
                    Quaternion.Euler(0f, gt * 47f, 0f),
                    Vector3.one * tf.sc,
                    0.04f,
                    false);
            }

            CreateWarmPointLight(gorgeDetailGrp, "窄峡谷一线天冷银天光漫射_入口段", new Vector3(16.8f, 11.4f, -0.65f), 22.0f, 1.68f, new Color(0.75f, 0.83f, 0.93f));
            CreateWarmPointLight(gorgeDetailGrp, "窄峡谷一线天冷银天光漫射_西段", new Vector3(24.2f, 11.8f, -0.48f), 22.5f, 1.85f, new Color(0.75f, 0.83f, 0.93f));
            CreateWarmPointLight(gorgeDetailGrp, "窄峡谷一线天冷银天光漫射_中段", new Vector3(34.2f, 12.0f, -0.45f), 22.5f, 1.85f, new Color(0.75f, 0.83f, 0.93f));
            CreateWarmPointLight(gorgeDetailGrp, "窄峡谷一线天冷银天光漫射_东段", new Vector3(44.5f, 12.4f, -0.25f), 22.5f, 1.72f, new Color(0.75f, 0.83f, 0.93f));

            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", root, new Vector3(51.4f, 0.62f, -2.58f), Quaternion.Euler(0f, -72f, 0f), 2.95f, 1.06f, 0.06f, true, "出窄峡谷V字裂口地标十字碑_概念图4");

            float[] gorgePuddleXs = { 23.6f, 28.8f, 34.8f, 41.2f };
            for (int gp = 0; gp < gorgePuddleXs.Length; gp++)
            {
                float px = gorgePuddleXs[gp];
                float surfY = 0.16f;
                if (Physics.Raycast(new Vector3(px, 4.0f, -0.50f), Vector3.down, out RaycastHit pHit, 8.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    surfY = pHit.point.y;
                }
                CreateOrganicShallowWaterSheet(
                    cRoadGrp,
                    $"东侧窄峡谷镜面浅雨水洼_{gp + 1}",
                    $"Gorge_Puddle_{gp}",
                    new Vector3(px, 0f, -0.50f + (gp % 2 == 0 ? -0.16f : 0.14f)),
                    Quaternion.LookRotation(Vector3.right, Vector3.up),
                    new Vector2(2.25f, 4.10f),
                    surfY + 0.012f,
                    seed: 6385 + gp * 23,
                    fillBias: 0.14f);
            }

            // =========================================================================
            // 3. 定稿方案2 C形悬崖路细节：由碎石板自然切割的连绵镜面浅雨水洼、墙根多棱角黑板岩乱石堆、岩嘴守望者石像、7座青苔歪碑与粗壮扭曲裸枝枯灌木
            // =========================================================================
            // 采用大跨度连续浅水层配合凸起古石板及碎石残片自然穿破水面，彻底消除孤立小椭圆水坑感！
            (float pz, float latOff, float w, float len, float yDelta, float bias)[] ccurvePuddleSpecs =
            {
                (17.4f, 1.05f, 1.65f,  2.80f, -0.015f, 0.22f),
                (30.2f, 0.95f, 2.75f,  8.80f, -0.008f, 0.26f),
                (40.6f, 0.48f, 3.15f, 14.60f, -0.007f, 0.28f),
                (55.0f, 0.60f, 1.95f,  5.60f, -0.010f, 0.20f)
            };
            for (int cp = 0; cp < ccurvePuddleSpecs.Length; cp++)
            {
                var ps = ccurvePuddleSpecs[cp];
                SampleCCurveAtZ(ps.pz, out Vector3 cPt, out Vector3 cTang, out Vector3 cLeftIn, out _);
                CreateOrganicShallowWaterSheet(
                    cRoadGrp,
                    $"C形悬崖路蜿蜒镜面浅雨水洼_{cp + 1}",
                    $"CCurve_Scheme2_Puddle_{cp}",
                    cPt + cLeftIn * ps.latOff,
                    Quaternion.LookRotation(cTang, Vector3.up),
                    new Vector2(ps.w, ps.len),
                    cPt.y + ps.yDelta,
                    seed: 6420 + cp * 29,
                    fillBias: ps.bias);
            }

            // 已按用户手动删减安排永久移除“C形悬崖路靠山墙根崩落棱角黑板岩碎石堆”，不再生成或恢复该碎石组。

            // 守望者外凸窄岩嘴（Z≈41.4m）：风化双层石台基座 + 朝向东南云海深渊的青苔披风守望者石像
            SampleCCurveAtZ(41.4f, out _, out Vector3 spurTang, out Vector3 spurLeftIn, out _);
            Vector3 spurOutDir = -spurLeftIn;
            float spurYaw = Mathf.Atan2(spurOutDir.x, spurOutDir.z) * Mathf.Rad2Deg;
            CreateScatteredAshlarRubbleCluster(
                cRoadGrp,
                "C形路守望者岩嘴风化双阶石基座",
                "CCurve_WatcherPlinth",
                Vector3.zero,
                Quaternion.identity,
                new[]
                {
                    (watcherSpurPos + new Vector3(0f, 0.05f, 0f), new Vector3(1.04f, 0.16f, 1.04f), new Vector3(0f, spurYaw, 0f)),
                    (watcherSpurPos + new Vector3(0f, 0.17f, 0f), new Vector3(0.86f, 0.13f, 0.86f), new Vector3(0f, spurYaw + 2f, 0f))
                });

            Quaternion statueFaceRot = Quaternion.LookRotation((spurOutDir - 0.22f * spurTang).normalized, Vector3.up);
            GameObject watcherStatue = PlacePrefabScaledToHeight(
                GY + "Prefabs/Props/prefab_death_statue.prefab",
                cRoadGrp,
                watcherSpurPos + new Vector3(0f, 0.22f, 0f),
                statueFaceRot,
                2.38f,
                0.98f,
                0.02f,
                true,
                "C形路方案2_外突岩鼻披风守望者石像");
            if (watcherStatue != null)
            {
                ApplyElevationWeatheringToHierarchy(watcherStatue, "CCurveWatcherMoss", SummitPlateauY - 0.18f);
            }

            // 守望者石像北侧紧簇斜倚的7座青苔风化圆拱素石墓碑（Z=42.2..47.4m，彻底剔除带鲜绿藤叶的prefab_Grave_3）
            string[] ccurveBareGraves =
            {
                GY + "Prefabs/Props/prefab_Grave_1.prefab",
                GY + "Prefabs/Props/prefab_Grave_2.prefab",
                GE + "SM_Grave_02a.prefab",
                GY + "Prefabs/Props/prefab_Grave_4.prefab",
                GY + "Prefabs/Props/prefab_Grave_1.prefab",
                GY + "Prefabs/Props/prefab_Grave_2.prefab",
                GE + "SM_Grave_02a.prefab"
            };
            (float gz, float inwardFromBrink, float yawOff, float pitchDeg, float rollDeg, float sc)[] headlandGraves =
            {
                (42.3f, 0.62f, -18f,  7f, -13f, 0.96f),
                (43.1f, 1.18f,  12f, -6f,  15f, 1.04f),
                (43.8f, 0.55f, -24f,  9f, -17f, 0.90f),
                (44.7f, 1.32f,   8f, -8f,  12f, 1.06f),
                (45.5f, 0.72f, -14f,  6f,  19f, 0.94f),
                (46.3f, 1.24f,  21f, -9f, -14f, 1.00f),
                (47.1f, 0.68f, -11f,  8f,  16f, 0.92f)
            };
            var headlandGraveGrp = CreateChildGroup(cRoadGrp, "C形路岩鼻北侧紧簇青苔斜倚古墓碑群");
            for (int cg = 0; cg < headlandGraves.Length; cg++)
            {
                var hg = headlandGraves[cg];
                SampleCCurveAtZ(hg.gz, out Vector3 gCenter, out _, out Vector3 gLeftIn, out float gBaseOut);
                Vector3 gp = gCenter - gLeftIn * (gBaseOut - hg.inwardFromBrink);
                gp.y = gCenter.y + 0.025f;
                Quaternion gRot = Quaternion.LookRotation(gLeftIn, Vector3.up) * Quaternion.Euler(hg.pitchDeg, hg.yawOff, hg.rollDeg);
                PlaceAlignedPrefab(ccurveBareGraves[cg], headlandGraveGrp, gp, gRot, Vector3.one * hg.sc, 0.08f, true, $"C形路岩鼻斜倚青苔墓碑_{cg + 1}");
            }
            ApplyElevationWeatheringToHierarchy(headlandGraveGrp.gameObject, "CCurveHeadlandMoss", SummitPlateauY - 0.14f);

            // 生成定稿原概念图中枝干粗壮苍劲、远近皆清晰可辨的三维扭曲裸枝黑枯灌木网格（避免普通预制体细发丝枝条在高空与雾景中消失）
            void BuildSculpturalGnarledDeadShrub(string name, string suffix, Vector3 baseWorld, Quaternion baseRot, float heightM, int limbCount, int seed)
            {
                Directory.CreateDirectory(GeneratedMeshDir);
                string assetName = "CoA_CCurve_DeadShrub_" + suffix;
                string mPath = GeneratedMeshDir + "/" + assetName + ".asset";
                Mesh sMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mPath);
                if (sMesh == null)
                {
                    sMesh = new Mesh { name = assetName };
                    AssetDatabase.CreateAsset(sMesh, mPath);
                }
                sMesh.Clear();
                var sv = new List<Vector3>();
                var su = new List<Vector2>();
                var st = new List<int>();

                void AddBranchTube(Vector3 p0, Vector3 p1, Vector3 p2, float r0, float r2, int segs)
                {
                    const int sides = 6;
                    int startV = sv.Count;
                    for (int s = 0; s <= segs; s++)
                    {
                        float t = s / (float)segs;
                        float omt = 1f - t;
                        Vector3 pos = omt * omt * p0 + 2f * omt * t * p1 + t * t * p2;
                        Vector3 tang = (2f * omt * (p1 - p0) + 2f * t * (p2 - p1));
                        if (tang.sqrMagnitude < 1e-6f) tang = Vector3.up;
                        tang.Normalize();
                        Vector3 n1 = Vector3.Cross(tang, Mathf.Abs(tang.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                        Vector3 n2 = Vector3.Cross(tang, n1).normalized;
                        float rad = Mathf.Lerp(r0, r2, Mathf.Pow(t, 0.85f));
                        for (int k = 0; k <= sides; k++)
                        {
                            float ang = (k / (float)sides) * Mathf.PI * 2f;
                            sv.Add(pos + (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) * rad);
                            su.Add(new Vector2(k / (float)sides, t * 2.5f));
                        }
                    }
                    int stride = sides + 1;
                    for (int s = 0; s < segs; s++)
                    {
                        for (int k = 0; k < sides; k++)
                        {
                            int a = startV + s * stride + k;
                            int b = startV + (s + 1) * stride + k;
                            int c = startV + (s + 1) * stride + k + 1;
                            int d = startV + s * stride + k + 1;
                            st.Add(a); st.Add(b); st.Add(c);
                            st.Add(a); st.Add(c); st.Add(d);
                        }
                    }
                }

                // 扭曲主干
                Vector3 trunkMid = new Vector3(0.10f, heightM * 0.22f, 0.14f);
                Vector3 trunkFork = new Vector3(0.16f, heightM * 0.38f, 0.22f);
                AddBranchTube(new Vector3(0f, -0.14f, 0f), trunkMid, trunkFork, 0.088f, 0.052f, 6);

                for (int b = 0; b < limbCount; b++)
                {
                    int bSeed = seed + b * 79;
                    float az = (b / (float)limbCount) * Mathf.PI * 2f + (StrataHash01(bSeed) - 0.5f) * 0.55f;
                    float spread = Mathf.Lerp(0.55f, 1.05f, StrataHash01(bSeed + 3)) * (heightM * 0.46f);
                    float limbH = heightM * Mathf.Lerp(0.76f, 1.04f, StrataHash01(bSeed + 5));
                    Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az) + 0.22f).normalized;

                    Vector3 lStart = Vector3.Lerp(trunkMid, trunkFork, StrataHash01(bSeed + 7));
                    Vector3 lMid = lStart + dir * (spread * 0.58f) + new Vector3((StrataHash01(bSeed + 9) - 0.5f) * 0.28f, (limbH - lStart.y) * 0.54f, 0f);
                    Vector3 lTip = lStart + dir * spread + new Vector3((StrataHash01(bSeed + 11) - 0.5f) * 0.22f, limbH - lStart.y, (StrataHash01(bSeed + 13) - 0.5f) * 0.22f);
                    AddBranchTube(lStart, lMid, lTip, 0.044f, 0.012f, 7);

                    // 每根主枝分叉出2根自然弯曲虬结的次级枯枝（消除笔直细棍感）
                    for (int tw = 0; tw < 2; tw++)
                    {
                        int tSeed = bSeed + 23 + tw * 19;
                        float splitT = 0.40f + tw * 0.26f;
                        Vector3 twStart = (1f - splitT) * (1f - splitT) * lStart + 2f * (1f - splitT) * splitT * lMid + splitT * splitT * lTip;
                        Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (tw == 0 ? 1f : -1f);
                        Vector3 twTip = twStart + (dir * 0.58f + side * 0.78f).normalized * (heightM * Mathf.Lerp(0.24f, 0.38f, StrataHash01(tSeed + 1)))
                                      + new Vector3(0f, heightM * Mathf.Lerp(0.12f, 0.26f, StrataHash01(tSeed + 3)), 0f);
                        Vector3 twMid = Vector3.Lerp(twStart, twTip, 0.48f) + side * 0.22f + new Vector3(0f, (StrataHash01(tSeed + 5) - 0.35f) * 0.24f, 0f);
                        AddBranchTube(twStart, twMid, twTip, 0.024f, 0.007f, 6);
                    }
                }

                sMesh.SetVertices(sv);
                sMesh.SetUVs(0, su);
                sMesh.SetTriangles(st, 0);
                sMesh.RecalculateNormals();
                sMesh.RecalculateBounds();
                EditorUtility.SetDirty(sMesh);

                var sGo = new GameObject(name);
                sGo.transform.SetParent(cRoadGrp, false);
                sGo.transform.position = baseWorld;
                sGo.transform.rotation = baseRot;
                sGo.AddComponent<MeshFilter>().sharedMesh = sMesh;
                sGo.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateDarkGnarledRootBarkMaterial();
            }

            // 第1株位于Z≈28.8m断垣豁口（对应视角1左下与视角2右近景）；第2株位于Z≈47.8m墓碑群与第4段残垣交界（对应四视角全貌）；第3株位于Z≈48.9m内侧岩阶尽头
            SampleCCurveAtZ(28.8f, out Vector3 shrub1C, out _, out Vector3 shrub1Left, out float shrub1Out);
            Vector3 shrub1Pos = shrub1C - shrub1Left * (shrub1Out - 0.50f);
            shrub1Pos.y = shrub1C.y + 0.02f;
            BuildSculpturalGnarledDeadShrub("C形路方案2_南段断垣豁口扭曲枯灌木", "SouthBreach", shrub1Pos, Quaternion.LookRotation(-shrub1Left, Vector3.up), 2.55f, 6, 27101);

            SampleCCurveAtZ(47.7f, out Vector3 shrub2C, out _, out Vector3 shrub2Left, out float shrub2Out);
            Vector3 shrub2Pos = shrub2C - shrub2Left * (shrub2Out - 0.55f);
            shrub2Pos.y = shrub2C.y + 0.02f;
            BuildSculpturalGnarledDeadShrub("C形路方案2_墓碑北侧崖口扭曲枯灌木", "HeadlandGraves", shrub2Pos, Quaternion.LookRotation(-shrub2Left, Vector3.up), 2.85f, 7, 27305);

            SampleCCurveAtZ(48.9f, out Vector3 snagC, out _, out Vector3 snagLeft, out _);
            BuildSculpturalGnarledDeadShrub("C形路方案2_内侧岩阶北端崖脚枯枝", "InnerShelfSnag", snagC + snagLeft * 2.25f + new Vector3(0f, 0.12f, 0f), Quaternion.LookRotation(-snagLeft, Vector3.up), 1.85f, 4, 27509);

            // 干砌残垣内侧墙根与歪碑石隙间的暗色荒草簇
            float[] grassZs = { 14.5f, 22.4f, 26.8f, 31.2f, 37.8f, 43.4f, 46.8f, 49.6f, 53.8f, 58.6f };
            var ccurveGrassGrp = CreateChildGroup(cRoadGrp, "C形悬崖路残垣墙根与墓碑荒草簇");
            for (int gz = 0; gz < grassZs.Length; gz++)
            {
                SampleCCurveAtZ(grassZs[gz], out Vector3 gc, out _, out Vector3 gl, out float goW);
                Vector3 gp = gc - gl * (goW - 0.88f - (gz % 2) * 0.25f);
                gp.y = gc.y + 0.02f;
                PlaceAlignedPrefab(GE + "SM_DriedGrass_01a.prefab", ccurveGrassGrp, gp, Quaternion.Euler(0f, gz * 53f, 0f), Vector3.one * (0.64f + (gz % 3) * 0.08f), 0.04f, false);
            }
            ApplyElevationWeatheringToHierarchy(ccurveGrassGrp.gameObject, "CCurveDarkWeeds", SummitPlateauY + 0.45f);

            SampleCCurveAtZ(41.0f, out Vector3 lightAnchor, out _, out Vector3 lightLeft, out _);
            CreateWarmPointLight(cRoadGrp, "C形悬崖路眉檐下阴云天光漫射补光", lightAnchor + lightLeft * 0.35f + Vector3.up * 5.4f, 28.0f, 1.42f, new Color(0.76f, 0.83f, 0.92f));

            // =========================================================================
            // 4. 29度斜挑层状折裂鹰嘴悬岩与7簇贴底垂空黑树根 + 外侧全贯通水平层岩圆柱深渊绝壁（彻底根除浮空薄桥板！）
            // =========================================================================
            var cCliffGrp = CreateChildGroup(rockGrp, "C形悬崖路方案2_天然一体悬挑岩眉与连续深渊绝壁");
            SampleCCurveAtZ(38.8f, out Vector3 browRoadCenter, out Vector3 browTang, out Vector3 browLeftIn, out _);
            Vector3 browRootWorld = browRoadCenter + browLeftIn * 2.95f + new Vector3(0f, 4.25f, 0f);
            GameObject browObj = BuildSculptedCantileverRockBrow(
                cCliffGrp,
                "CoA_Cliff_CCurveSignatureCantileverBrow",
                browRootWorld,
                -browLeftIn,
                browTang);

            Physics.SyncTransforms();
            (float outDist, float alongDist, float fallbackRiseY, float hangLen, float spread, int count)[] hangingRoots =
            {
                (1.15f, -0.6f, 1.65f, 2.35f, 0.90f, 3),
                (2.15f,  0.4f, 2.35f, 2.75f, 1.00f, 3),
                (3.25f,  1.2f, 3.10f, 3.15f, 1.05f, 4),
                (4.35f,  2.0f, 4.05f, 3.45f, 0.95f, 3),
                (5.45f,  2.8f, 4.95f, 3.65f, 0.90f, 4),
                (6.45f,  3.5f, 5.75f, 3.25f, 0.80f, 3),
                (7.25f,  3.9f, 6.25f, 2.75f, 0.65f, 2)
            };
            Quaternion rootRot = Quaternion.LookRotation(-browLeftIn, Vector3.up);
            for (int hr = 0; hr < hangingRoots.Length; hr++)
            {
                var sp = hangingRoots[hr];
                Vector3 rp = browRootWorld - browLeftIn * sp.outDist + browTang * sp.alongDist + new Vector3(0f, sp.fallbackRiseY, 0f);
                // 自路面向上发射14m垂直射线精准吸附在斜挑鹰嘴岩底面内部0.18m处，确保每簇枯根100%扎入岩石绝不悬空
                Vector3 probeStart = new Vector3(rp.x, SummitPlateauY + 1.6f, rp.z);
                RaycastHit[] upHits = Physics.RaycastAll(probeStart, Vector3.up, 14.5f, ~0, QueryTriggerInteraction.Ignore);
                float bestRockBottomY = float.MaxValue;
                foreach (RaycastHit uh in upHits)
                {
                    if (browObj != null && uh.collider != null && uh.collider.transform.IsChildOf(browObj.transform) && uh.point.y < bestRockBottomY)
                    {
                        bestRockBottomY = uh.point.y;
                    }
                }
                if (bestRockBottomY < 100f)
                {
                    rp.y = bestRockBottomY + 0.18f;
                }
                else
                {
                    continue;
                }
                CreateDanglingGnarledRootCluster(
                    cRoadGrp,
                    $"C形悬崖路眉檐垂空分叉黑树根_{hr + 1}",
                    $"CCurveBrowRoot_{hr}",
                    rp,
                    rootRot * Quaternion.Euler(0f, hr * 47f, 0f),
                    sp.hangLen,
                    sp.spread,
                    tendrilCount: sp.count,
                    seed: 6810 + hr * 29);
            }

            // (a) C形悬崖路外侧紧锁崖唇基岩裙边的70米深一体水平层理圆柱绝壁（1:1还原定稿视角1与视角4厚重层状悬崖体量！）
            if (ccurveAbyssBrinkPts != null && ccurveAbyssBrinkPts.Length >= 4)
            {
                var abyssFootPts = new Vector3[ccurveAbyssBrinkPts.Length];
                for (int i = 0; i < ccurveAbyssBrinkPts.Length; i++)
                {
                    Vector3 bp = ccurveAbyssBrinkPts[i];
                    abyssFootPts[i] = new Vector3(bp.x, bp.y - 56.20f, bp.z);
                }
                Vector3 initSeg = abyssFootPts[1] - abyssFootPts[0];
                initSeg.y = 0f;
                Vector3 initOutHint = initSeg.sqrMagnitude > 1e-5f
                    ? new Vector3(initSeg.z, 0f, -initSeg.x).normalized
                    : new Vector3(0.60f, 0f, -0.80f);

                CreateClosedVolumetricCliffMassif(
                    cCliffGrp,
                    "CoA_Cliff_CCurveOuterStratifiedAbyss",
                    abyssFootPts,
                    initOutHint,
                    defaultCrestHeight: 56.02f,
                    sampleTerrainBackCrest: false,
                    maxProtrusionMeters: 1.22f,
                    backingDepthMeters: 4.5f,
                    bottomExtendMeters: 14.0f,
                    seed: 9549,
                    spawnLedgeTreesAndBoulders: false,
                    clampCrestToDefaultHeight: true);
            }

            // (b) 山巅圆广场东侧前庭至半圆观景台南侧的三层雕刻深渊绝壁平滑续接（自u=1.6m与C形路层岩绝壁无缝咬合至u=42.5m）
            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            var plazaEastBrinkPts = new List<Vector3>(16);
            for (int r = 0; r <= 15; r++)
            {
                float ur = Mathf.Lerp(1.6f, 42.5f, r / 15f);
                EvaluateSummitPromontoryHalfWidths(ur, out _, out float rightBrinkV);
                Vector3 rp = promOrig + ur * uAx + (rightBrinkV - 0.55f) * vAx;
                rp.y = SummitPlateauY;
                plazaEastBrinkPts.Add(rp);
            }
            BuildSculptedAbyssDropCliffRim(
                cCliffGrp,
                "CoA_Cliff_PlazaForecourtEastSculptedAbyss",
                plazaEastBrinkPts.ToArray(),
                vAx,
                stepMeters: 5.4f,
                topClearanceBelowBrink: 0.18f,
                dropDepth: 65.0f,
                seed: 9548);
        }

        /// <summary>
        /// 沿C形悬崖路外侧4段干砌护栏的主体满高弧段叠合高精度扫描干砌乱石矮墙预制体（prefab_Wall_rock_1/2/3），
        /// 与两端多折面倒角崩塌毛石、塞缝薄片石及斜立压顶石自然咬合，统一为浅冷灰微苔风化质感，使护栏块石颗粒精度达到定稿概念图水平。
        /// </summary>
        private static void BuildCCurvePhotogrammetryDryStoneParapetSpans(
            Transform parent,
            List<Vector3> densePts,
            List<Vector3> denseTang,
            List<float> baseOuterWidths,
            int lastRoadIdx)
        {
            Transform wallGrp = CreateChildGroup(parent, "C形悬崖路外缘高精度扫描干砌乱石护栏主体");
            Vector3 plazaPromOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 plazaUAx = new Vector3(-0.80f, 0f, 0.60f);

            string[] rockWallPrefabs =
            {
                GY + "Prefabs/Architecture/prefab_Wall_rock_1.prefab",
                GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab",
                GY + "Prefabs/Architecture/prefab_Wall_rock_3.prefab"
            };

            // 仅在4段残垣的中部满高区间嵌入高模扫描乱石墙，避开首尾金字塔崩塌斜阶与Z=35.2/55.6低矮鞍口，让崩塌斜阶完整保留多折面散石阶梯轮廓
            (float zStart, float zEnd, float targetH, int seedOff)[] highPolySpans =
            {
                (11.6f, 17.0f, 0.96f, 101),
                (21.8f, 26.4f, 1.08f, 203),
                (30.9f, 33.7f, 1.16f, 307),
                (36.6f, 38.2f, 1.04f, 409),
                (50.2f, 54.0f, 1.08f, 503),
                (57.2f, 61.8f, 1.06f, 607)
            };

            for (int sp = 0; sp < highPolySpans.Length; sp++)
            {
                var span = highPolySpans[sp];
                var arcPts = new List<Vector3>();
                for (int i = 0; i <= lastRoadIdx; i++)
                {
                    Vector3 p = densePts[i];
                    if (p.z >= span.zStart && p.z <= span.zEnd && Vector3.Dot(p - plazaPromOrig, plazaUAx) <= 2.35f)
                    {
                        Vector3 left = new Vector3(-denseTang[i].z, 0f, denseTang[i].x);
                        float outW = baseOuterWidths[i] - 0.34f;
                        Vector3 bp = p - left * outW;
                        bp.y += 0.02f;
                        arcPts.Add(bp);
                    }
                }
                if (arcPts.Count < 2)
                {
                    continue;
                }

                float arcLen = 0f;
                for (int i = 1; i < arcPts.Count; i++)
                {
                    arcLen += Vector3.Distance(arcPts[i - 1], arcPts[i]);
                }
                if (arcLen < 1.1f)
                {
                    continue;
                }

                int segCount = Mathf.Max(1, Mathf.RoundToInt(arcLen / 2.25f));
                float segStep = arcLen / segCount;

                Vector3 SampleArc(float targetS)
                {
                    float acc = 0f;
                    for (int i = 0; i < arcPts.Count - 1; i++)
                    {
                        float d = Vector3.Distance(arcPts[i], arcPts[i + 1]);
                        if (acc + d >= targetS || i == arcPts.Count - 2)
                        {
                            float t = d > 1e-4f ? Mathf.Clamp01((targetS - acc) / d) : 0f;
                            return Vector3.Lerp(arcPts[i], arcPts[i + 1], t);
                        }
                        acc += d;
                    }
                    return arcPts[arcPts.Count - 1];
                }

                for (int s = 0; s < segCount; s++)
                {
                    Vector3 pA = SampleArc(s * segStep);
                    Vector3 pB = SampleArc((s + 1) * segStep);
                    Vector3 chord = pB - pA;
                    chord.y = 0f;
                    float chordLen = chord.magnitude;
                    if (chordLen < 0.65f)
                    {
                        continue;
                    }
                    Vector3 dir = chord / chordLen;
                    Vector3 mid = (pA + pB) * 0.5f;
                    string wallPath = rockWallPrefabs[(sp + s) % rockWallPrefabs.Length];

                    // 先以单位缩放探测预制体原始长宽高，自动对齐长轴并精确缩放到当前弧弦长度与目标墙高
                    GameObject probe = PlaceAlignedPrefab(wallPath, wallGrp, Vector3.zero, Quaternion.identity, Vector3.one, 0f, false);
                    if (probe == null)
                    {
                        continue;
                    }
                    Vector3 rawSz = new Vector3(3.6f, 1.2f, 0.6f);
                    if (TryComputeMeshWorldBounds(probe, out Bounds pb) && pb.size.x > 0.1f && pb.size.y > 0.1f && pb.size.z > 0.1f)
                    {
                        rawSz = pb.size;
                    }
                    UnityEngine.Object.DestroyImmediate(probe);

                    bool xIsLongAxis = rawSz.x >= rawSz.z;
                    float flipYaw = ((sp + s) % 2 == 1) ? 180f : 0f;
                    Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, (xIsLongAxis ? 90f : 0f) + flipYaw, 0f);
                    float wantLen = chordLen * 1.04f;
                    float wantThick = 0.60f;
                    float wantH = span.targetH * Mathf.Lerp(0.92f, 1.04f, StrataHash01(span.seedOff + s * 19));
                    Vector3 scale = xIsLongAxis
                        ? new Vector3(wantLen / rawSz.x, wantH / rawSz.y, wantThick / rawSz.z)
                        : new Vector3(wantThick / rawSz.x, wantH / rawSz.y, wantLen / rawSz.z);

                    GameObject segGo = PlaceAlignedPrefab(
                        wallPath,
                        wallGrp,
                        mid,
                        rot,
                        scale,
                        0.06f,
                        true,
                        $"高模干砌乱石护栏段_{sp + 1}_{s + 1}");
                    if (segGo != null && TryComputeMeshWorldBounds(segGo, out Bounds sb))
                    {
                        Vector3 shift = new Vector3(mid.x - sb.center.x, (mid.y - 0.05f) - sb.min.y, mid.z - sb.center.z);
                        segGo.transform.position += shift;
                    }
                }
            }

            // 保留扫描干砌石墙自带的高精度凹凸法线与AO贴图，但去除预制体原本偏黄绿的草苔偏色，统一为与C形路多折面毛石一致的冷炭灰风化石色
            EnsureMaterialsAndCollider(wallGrp.gameObject, true);
            Material coldParapetBase = GetOrCreateCCurveDryStoneParapetMaterial();
            var sanitizedPhotoCache = new Dictionary<Material, Material>();
            foreach (MeshRenderer mr in wallGrp.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] mats = mr.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null)
                    {
                        mats[m] = coldParapetBase;
                        continue;
                    }
                    if (!sanitizedPhotoCache.TryGetValue(src, out Material cleanMat))
                    {
                        string assetPath = GeneratedMatDir + "/CoA_CCurvePhotoWall_" + src.name + ".mat";
                        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                        cleanMat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if (cleanMat == null)
                        {
                            cleanMat = new Material(lit != null ? lit : src.shader);
                            AssetDatabase.CreateAsset(cleanMat, assetPath);
                        }
                        Texture bump = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : (src.HasProperty("_Normal") ? src.GetTexture("_Normal") : null);
                        Texture baseMap = coldParapetBase != null && coldParapetBase.HasProperty("_BaseMap") ? coldParapetBase.GetTexture("_BaseMap") : (src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture);
                        if (baseMap != null)
                        {
                            cleanMat.SetTexture("_BaseMap", baseMap);
                        }
                        if (bump != null)
                        {
                            cleanMat.SetTexture("_BumpMap", bump);
                            cleanMat.EnableKeyword("_NORMALMAP");
                            cleanMat.SetFloat("_BumpScale", 1.38f);
                        }
                        cleanMat.SetColor("_BaseColor", new Color(0.50f, 0.52f, 0.55f, 1f));
                        cleanMat.SetFloat("_Metallic", 0.0f);
                        cleanMat.SetFloat("_Smoothness", 0.20f);
                        if (cleanMat.HasProperty("_Cull"))
                        {
                            cleanMat.SetFloat("_Cull", 0f);
                        }
                        EditorUtility.SetDirty(cleanMat);
                        sanitizedPhotoCache[src] = cleanMat;
                    }
                    mats[m] = cleanMat;
                }
                mr.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// 按用户选定的S形山道变体A（荒冢乱碑与破碎泥石路版）构建双壁峡谷地面与山脚陈设：
        /// 1. 逐断面水平射线探测左右真实三维山壁碰撞体，将潮湿深灰泥土基底向两侧山壁内部深嵌1.65m以100%封死山脚白缝；东南临渊敞口处（Z&lt;-54.5m）紧收为参差黑灰板岩断崖裙边，绝不外扩多余平台；
        /// 2. 路面铺设无路缘石栏、边缘参差碎裂且带斜向断缝的三维湿石板，向两侧自然消融于泥土；
        /// 3. 在中央4.70m净宽可通行走廊以外的左右山脚凹窝中，杂乱散置歪斜、倾倒半埋的风化哥特墓碑、棱角碎黑石块与低饱和枯草。
        /// </summary>
        private static void BuildSCanyonVariantAMessyGraveyardRoad(Transform block3Root)
        {
            if (block3Root == null || SCanyonPolyline == null || SCanyonPolyline.Length < 2)
            {
                return;
            }

            Physics.SyncTransforms();

            Transform scGroup = CreateChildGroup(block3Root, "S形山道_变体A破碎泥石封缝与杂乱荒冢墓碑");

            // 1. 对SCanyonPolyline先做两轮Chaikin圆角平滑并均匀重采样为88个横断面（Z=-4.8..-69.2），消除折线硬拐角
            var smoothCtrl = new List<Vector3>(SCanyonPolyline);
            for (int iter = 0; iter < 2; iter++)
            {
                var next = new List<Vector3>(smoothCtrl.Count * 2) { smoothCtrl[0] };
                for (int i = 0; i < smoothCtrl.Count - 1; i++)
                {
                    Vector3 a = smoothCtrl[i];
                    Vector3 b = smoothCtrl[i + 1];
                    next.Add(Vector3.Lerp(a, b, 0.25f));
                    next.Add(Vector3.Lerp(a, b, 0.75f));
                }
                next.Add(smoothCtrl[smoothCtrl.Count - 1]);
                smoothCtrl = next;
            }

            float totalLen = 0f;
            var cumLens = new float[smoothCtrl.Count];
            for (int i = 1; i < smoothCtrl.Count; i++)
            {
                totalLen += Vector2.Distance(
                    new Vector2(smoothCtrl[i - 1].x, smoothCtrl[i - 1].z),
                    new Vector2(smoothCtrl[i].x, smoothCtrl[i].z));
                cumLens[i] = totalLen;
            }

            const int stationCount = 88;
            var centers = new Vector3[stationCount];
            var tangents = new Vector3[stationCount];
            var eastNormals = new Vector3[stationCount]; // 朝东（俯视图右侧）
            var westNormals = new Vector3[stationCount]; // 朝西（俯视图左侧）

            int cursor = 0;
            for (int i = 0; i < stationCount; i++)
            {
                float targetS = (i / (float)(stationCount - 1)) * totalLen;
                while (cursor < smoothCtrl.Count - 2 && cumLens[cursor + 1] < targetS)
                {
                    cursor++;
                }
                float s0 = cumLens[cursor];
                float s1 = Mathf.Max(s0 + 0.001f, cumLens[cursor + 1]);
                float t = Mathf.Clamp01((targetS - s0) / (s1 - s0));
                centers[i] = Vector3.Lerp(smoothCtrl[cursor], smoothCtrl[cursor + 1], t);
            }

            for (int i = 0; i < stationCount; i++)
            {
                Vector3 prev = centers[Mathf.Max(0, i - 1)];
                Vector3 next = centers[Mathf.Min(stationCount - 1, i + 1)];
                Vector3 fwd = new Vector3(next.x - prev.x, 0f, next.z - prev.z);
                if (fwd.sqrMagnitude < 1e-6f)
                {
                    fwd = Vector3.back;
                }
                fwd.Normalize();
                tangents[i] = fwd;
                // fwd朝南（z<0）时，(-fwd.z, 0, fwd.x) 朝东（+X，俯视图右侧），反方向朝西（-X，俯视图左侧）
                eastNormals[i] = new Vector3(-fwd.z, 0f, fwd.x).normalized;
                westNormals[i] = -eastNormals[i];
            }

            // 2. 在每个断面沿东西两侧水平发射双高度探测射线，精确定位两侧CoA_Cliff山壁表面距离
            var rawWestWallDist = new float[stationCount];
            var rawEastWallDist = new float[stationCount];
            var westHasCliff = new bool[stationCount];
            var eastHasCliff = new bool[stationCount];

            bool TryProbeSideCliffDistance(Vector3 center, Vector3 dirXZ, float maxProbeDist, out float hitDist)
            {
                hitDist = 0f;
                float best = float.MaxValue;
                bool any = false;
                float[] probeHeights = { 0.55f, 1.45f, 2.60f };
                for (int ph = 0; ph < probeHeights.Length; ph++)
                {
                    Vector3 origin = center + Vector3.up * probeHeights[ph];
                    RaycastHit[] hits = Physics.RaycastAll(origin, dirXZ, maxProbeDist, ~0, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits.Length; h++)
                    {
                        Collider col = hits[h].collider;
                        if (col == null || col is TerrainCollider)
                        {
                            continue;
                        }
                        if (hits[h].distance > 1.85f && hits[h].distance < best)
                        {
                            best = hits[h].distance;
                            any = true;
                        }
                    }
                }
                if (any)
                {
                    hitDist = best;
                }
                return any;
            }

            for (int i = 0; i < stationCount; i++)
            {
                if (TryProbeSideCliffDistance(centers[i], westNormals[i], 13.5f, out float wDist))
                {
                    westHasCliff[i] = true;
                    rawWestWallDist[i] = wDist;
                }
                else
                {
                    westHasCliff[i] = centers[i].z < -8.0f;
                    rawWestWallDist[i] = centers[i].z < -8.0f ? 8.8f : 4.8f;
                }

                // 东南侧在Z<-53.0m段将水平探测半径收紧为7.6m，仅吸附紧邻的东山南鼻本壁，绝不跨过深渊裂谷误命中对岸远山
                float eastMaxProbe = centers[i].z >= -53.0f ? 13.5f : 7.6f;
                if (centers[i].z >= -57.2f && TryProbeSideCliffDistance(centers[i], eastNormals[i], eastMaxProbe, out float eDist))
                {
                    eastHasCliff[i] = true;
                    rawEastWallDist[i] = eDist;
                }
                else if (centers[i].z >= -52.5f)
                {
                    eastHasCliff[i] = centers[i].z < -7.5f;
                    rawEastWallDist[i] = centers[i].z < -7.5f ? 8.4f : 4.8f;
                }
                else
                {
                    eastHasCliff[i] = false;
                    float cragJit = (CliffValueNoise2D(i * 0.42f, 3.1f, 9419) - 0.5f) * 0.78f;
                    rawEastWallDist[i] = Mathf.Clamp(3.38f + cragJit, 2.95f, 3.85f);
                }
            }

            // 查找东山南鼻最后一个命中真实山壁的断面索引，在其后5个断面内沿岩鼻南侧壁斜向平滑收束，彻底封死横向过渡三角缝
            int lastEastCliffIdx = -1;
            for (int i = 0; i < stationCount; i++)
            {
                if (eastHasCliff[i] && centers[i].z < -35.0f)
                {
                    lastEastCliffIdx = i;
                }
            }

            var westMeshReach = new float[stationCount];
            var eastMeshReach = new float[stationCount];
            for (int i = 0; i < stationCount; i++)
            {
                float wTarget = westHasCliff[i] ? (rawWestWallDist[i] + 1.85f) : rawWestWallDist[i];
                float eTarget = eastHasCliff[i] ? (rawEastWallDist[i] + 1.85f) : rawEastWallDist[i];
                if (!eastHasCliff[i] && lastEastCliffIdx >= 0 && i > lastEastCliffIdx && i <= lastEastCliffIdx + 5)
                {
                    float taperT = (i - lastEastCliffIdx) / 5.5f;
                    float noseStartReach = rawEastWallDist[lastEastCliffIdx] + 1.65f;
                    eTarget = Mathf.Max(eTarget, Mathf.Lerp(noseStartReach, rawEastWallDist[i], taperT));
                }

                // 轻量3点平滑，同时确保有山壁处永远至少深入山壁1.55m以上，100%杜绝任何细微白缝
                float wSum = wTarget;
                float eSum = eTarget;
                int cnt = 1;
                if (i > 0)
                {
                    wSum += westHasCliff[i - 1] ? (rawWestWallDist[i - 1] + 1.85f) : rawWestWallDist[i - 1];
                    eSum += eastHasCliff[i - 1] ? (rawEastWallDist[i - 1] + 1.85f) : rawEastWallDist[i - 1];
                    cnt++;
                }
                if (i < stationCount - 1)
                {
                    wSum += westHasCliff[i + 1] ? (rawWestWallDist[i + 1] + 1.85f) : rawWestWallDist[i + 1];
                    eSum += eastHasCliff[i + 1] ? (rawEastWallDist[i + 1] + 1.85f) : rawEastWallDist[i + 1];
                    cnt++;
                }

                westMeshReach[i] = westHasCliff[i] ? Mathf.Max(rawWestWallDist[i] + 1.55f, wSum / cnt) : (wSum / cnt);
                eastMeshReach[i] = eastHasCliff[i] ? Mathf.Max(rawEastWallDist[i] + 1.55f, eSum / cnt) : Mathf.Max(eTarget, eSum / cnt);
            }

            // 3. 构建三子网格一体地面：Submesh 0 潮湿灰泥封缝底床 + Submesh 1 无路缘参差裂纹三维湿石板 + Submesh 2 东南临渊断崖板岩裙边
            Directory.CreateDirectory(GeneratedMeshDir);
            const string meshAssetName = "CoA_SCanyon_VariantA_MudAndFlagstones";
            string meshPath = GeneratedMeshDir + "/" + meshAssetName + ".asset";
            Mesh roadMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (roadMesh == null)
            {
                roadMesh = new Mesh { name = meshAssetName };
                AssetDatabase.CreateAsset(roadMesh, meshPath);
            }
            roadMesh.Clear();
            roadMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            roadMesh.subMeshCount = 3;

            var verts = new List<Vector3>(16384);
            var norms = new List<Vector3>(16384);
            var uvs = new List<Vector2>(16384);
            var trisMud = new List<int>(24576);
            var trisStone = new List<int>(32768);
            var trisCliffSkirt = new List<int>(4096);

            // (a) Submesh 0：横跨两侧山壁内部的9列连续潮湿深灰泥土层（中央平坦微凹车辙，靠山脚处顺坡微抬+0.20m自然掩埋山壁底缘）
            const int mudCols = 8;
            int mudBaseVert = verts.Count;
            float accumS = 0f;
            for (int i = 0; i < stationCount; i++)
            {
                if (i > 0)
                {
                    accumS += Vector3.Distance(centers[i - 1], centers[i]);
                }

                float wR = westMeshReach[i];
                float eR = eastMeshReach[i];
                for (int c = 0; c <= mudCols; c++)
                {
                    float u = c / (float)mudCols; // 0 = 最西端（山壁内），1 = 最东端（山壁内或东南崖边）
                    float signedEast = Mathf.Lerp(-wR, eR, u);
                    float absOff = Mathf.Abs(signedEast);

                    float rutDip = -0.018f * Mathf.Exp(-Mathf.Pow((absOff - 0.95f) / 0.65f, 2f));
                    float wallTalusLift = 0f;
                    if (signedEast < -2.6f && westHasCliff[i])
                    {
                        wallTalusLift = Smoothstep(2.6f, Mathf.Max(3.6f, rawWestWallDist[i] + 0.4f), -signedEast) * 0.22f;
                    }
                    else if (signedEast > 2.6f && eastHasCliff[i])
                    {
                        wallTalusLift = Smoothstep(2.6f, Mathf.Max(3.6f, rawEastWallDist[i] + 0.4f), signedEast) * 0.22f;
                    }
                    else if (signedEast > 2.2f && !eastHasCliff[i])
                    {
                        // 东南悬崖口泥边微沉入断崖岩唇
                        wallTalusLift = -Smoothstep(2.2f, eR, signedEast) * 0.08f;
                    }

                    float fineBump = (CliffValueNoise2D(signedEast * 0.85f, accumS * 0.45f, 9511) - 0.5f) * 0.024f;
                    Vector3 wp = centers[i] + eastNormals[i] * signedEast + Vector3.up * (-0.012f + rutDip + wallTalusLift + fineBump);
                    verts.Add(wp);
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(signedEast * 0.34f, accumS * 0.34f));
                }
            }

            int mudStride = mudCols + 1;
            for (int i = 0; i < stationCount - 1; i++)
            {
                for (int c = 0; c < mudCols; c++)
                {
                    int i00 = mudBaseVert + i * mudStride + c;
                    int i10 = i00 + 1;
                    int i01 = i00 + mudStride;
                    int i11 = i01 + 1;
                    trisMud.Add(i00);
                    trisMud.Add(i10);
                    trisMud.Add(i11);
                    trisMud.Add(i00);
                    trisMud.Add(i11);
                    trisMud.Add(i01);
                }
            }

            // (b) Submesh 2：东南临渊敞口外侧直达云海下方（Y=-38m）的8级多折面三维层岩峭壁裙边，采用世界空间三平面层岩材质彻底消除高度图拉伸纹理，且不在悬崖外缘摆放任何突兀方砖
            float[] dropTiers = { 0.0f, 0.95f, 2.35f, 4.40f, 7.40f, 11.60f, 17.50f, 25.50f, 36.50f };
            float[] outBulges = { 0.0f, 0.16f, 0.34f, 0.22f, 0.44f, 0.18f, -0.15f, -0.55f, -1.15f };
            for (int i = 0; i < stationCount - 1; i++)
            {
                if (eastHasCliff[i] && eastHasCliff[i + 1] && centers[i].z > -52.5f)
                {
                    continue;
                }
                if (centers[i].z > -50.0f)
                {
                    continue;
                }

                Vector3 topA = verts[mudBaseVert + i * mudStride + mudCols];
                Vector3 topB = verts[mudBaseVert + (i + 1) * mudStride + mudCols];
                Vector3 outA = eastNormals[i];
                Vector3 outB = eastNormals[i + 1];

                for (int tr = 0; tr < dropTiers.Length - 1; tr++)
                {
                    float jA0 = tr == 0 ? 0f : (CliffValueNoise2D(i * 0.58f, tr * 1.7f, 9547) - 0.45f) * 0.42f;
                    float jB0 = tr == 0 ? 0f : (CliffValueNoise2D((i + 1) * 0.58f, tr * 1.7f, 9547) - 0.45f) * 0.42f;
                    float jA1 = (CliffValueNoise2D(i * 0.58f, (tr + 1) * 1.7f, 9547) - 0.45f) * 0.42f;
                    float jB1 = (CliffValueNoise2D((i + 1) * 0.58f, (tr + 1) * 1.7f, 9547) - 0.45f) * 0.42f;

                    Vector3 pA0 = topA + outA * (outBulges[tr] + jA0) + Vector3.down * dropTiers[tr];
                    Vector3 pB0 = topB + outB * (outBulges[tr] + jB0) + Vector3.down * dropTiers[tr];
                    Vector3 pA1 = topA + outA * (outBulges[tr + 1] + jA1) + Vector3.down * dropTiers[tr + 1];
                    Vector3 pB1 = topB + outB * (outBulges[tr + 1] + jB1) + Vector3.down * dropTiers[tr + 1];

                    Vector3 hintOut = ((outA + outB) * 0.5f + Vector3.up * (tr < 2 ? 0.10f : -0.08f)).normalized;
                    AppendQuadOutward(verts, norms, uvs, trisCliffSkirt,
                        pA1, pB1, pB0, pA0,
                        new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 0f),
                        new Vector2((i + 1) * 0.25f, 0.5f), new Vector2(i * 0.25f, 0.5f),
                        hintOut);
                }
            }

            // (c) Submesh 1：中央无路缘、边缘参差崩缺且带斜向断缝的大块三维雕凿湿石板路面（拉大单块石板尺寸与深泥缝对比，高空俯视与近景走位均清晰呈现变体A质感）
            int rowIdx = 0;
            int stCursor = 0;
            while (stCursor < stationCount - 1)
            {
                int stepSpan = (StrataHash01(9601 + rowIdx * 29) > 0.38f) ? 2 : 3;
                int nextSt = Mathf.Min(stationCount - 1, stCursor + stepSpan);

                Vector3 c0 = centers[stCursor];
                Vector3 c1 = centers[nextSt];
                Vector3 e0 = eastNormals[stCursor];
                Vector3 e1 = eastNormals[nextSt];
                Vector3 t0 = tangents[stCursor];
                Vector3 t1 = tangents[nextSt];
                float baseY = (c0.y + c1.y) * 0.5f;

                int slabCols = 3 + (rowIdx % 2); // 3~4列厚重不规则大古石板
                float rowWestStart = -2.55f + (StrataHash01(9613 + rowIdx * 37) - 0.5f) * 0.68f;
                float rowEastEnd = 2.48f + (StrataHash01(9629 + rowIdx * 41) - 0.5f) * 0.68f;
                bool nearSoutheastAbyss = !eastHasCliff[stCursor] || !eastHasCliff[nextSt] || c0.z < -50.5f || c1.z < -50.5f;
                float eastMarginFromRim = nearSoutheastAbyss ? 0.92f : 0.28f;
                rowEastEnd = Mathf.Min(rowEastEnd, Mathf.Min(eastMeshReach[stCursor], eastMeshReach[nextSt]) - eastMarginFromRim);
                if (nearSoutheastAbyss)
                {
                    rowEastEnd = Mathf.Min(rowEastEnd, 2.05f);
                }
                rowWestStart = Mathf.Max(rowWestStart, -Mathf.Min(westMeshReach[stCursor], westMeshReach[nextSt]) + 0.28f);

                // 构建参差不等宽横向分割点
                var latSplits = new float[slabCols + 1];
                latSplits[0] = rowWestStart;
                latSplits[slabCols] = rowEastEnd;
                for (int k = 1; k < slabCols; k++)
                {
                    float baseFrac = k / (float)slabCols;
                    float jitter = (StrataHash01(9643 + rowIdx * 53 + k * 17) - 0.5f) * 0.16f;
                    latSplits[k] = Mathf.Lerp(rowWestStart, rowEastEnd, Mathf.Clamp(baseFrac + jitter, 0.10f, 0.90f));
                }

                for (int k = 0; k < slabCols; k++)
                {
                    int hSeed = 9701 + rowIdx * 67 + k * 23;
                    bool isOuterCol = (k == 0 || k == slabCols - 1);

                    // 外缘石板随机残缺42%，让石板路边缘像概念图变体A一样参差破碎、自然隐入两侧深色湿灰泥中
                    if (isOuterCol && StrataHash01(hSeed + 3) < 0.42f)
                    {
                        continue;
                    }
                    // 中间偶发破损空缺露出深色湿泥底
                    if (!isOuterCol && StrataHash01(hSeed + 5) < 0.10f)
                    {
                        continue;
                    }

                    float gapL = Mathf.Lerp(0.055f, 0.115f, StrataHash01(hSeed + 7));
                    float gapR = Mathf.Lerp(0.055f, 0.115f, StrataHash01(hSeed + 11));
                    float gapF = Mathf.Lerp(0.052f, 0.105f, StrataHash01(hSeed + 13));
                    float l0 = latSplits[k] + gapL;
                    float l1 = latSplits[k + 1] - gapR;
                    if (isOuterCol && StrataHash01(hSeed + 17) < 0.48f)
                    {
                        if (k == 0) l0 = Mathf.Lerp(l0, l1, 0.38f);
                        else l1 = Mathf.Lerp(l1, l0, 0.38f);
                    }
                    if (l1 - l0 < 0.32f)
                    {
                        continue;
                    }

                    // 赋予四角斜切歪斜偏移，彻底打破整齐棋盘网格感
                    float sk00 = (StrataHash01(hSeed + 19) - 0.5f) * 0.22f;
                    float sk10 = (StrataHash01(hSeed + 23) - 0.5f) * 0.22f;
                    float sk11 = (StrataHash01(hSeed + 29) - 0.5f) * 0.22f;
                    float sk01 = (StrataHash01(hSeed + 31) - 0.5f) * 0.22f;

                    Vector3 p00 = new Vector3(c0.x, 0f, c0.z) + e0 * (l0 + sk00 * 0.5f) + t0 * (gapF + sk00 * 0.4f);
                    Vector3 p10 = new Vector3(c0.x, 0f, c0.z) + e0 * (l1 + sk10 * 0.5f) + t0 * (gapF + sk10 * 0.4f);
                    Vector3 p11 = new Vector3(c1.x, 0f, c1.z) + e1 * (l1 + sk11 * 0.5f) - t1 * (gapF - sk11 * 0.4f);
                    Vector3 p01 = new Vector3(c1.x, 0f, c1.z) + e1 * (l0 + sk01 * 0.5f) - t1 * (gapF - sk01 * 0.4f);

                    float slabTopY = baseY + 0.036f + (StrataHash01(hSeed + 37) - 0.42f) * 0.026f;
                    float slabBotY = baseY - 0.048f;

                    // 约36%的大古石板沿对角线断裂为高低微错的两块残片，中间留出醒目暗泥缝
                    if (StrataHash01(hSeed + 41) < 0.36f && (l1 - l0) > 0.65f)
                    {
                        Vector3 crackMidA = Vector3.Lerp(p00, p10, Mathf.Lerp(0.30f, 0.70f, StrataHash01(hSeed + 43)));
                        Vector3 crackMidB = Vector3.Lerp(p01, p11, Mathf.Lerp(0.30f, 0.70f, StrataHash01(hSeed + 47)));
                        Vector3 crackShift = e0 * 0.052f;

                        AppendBeveledQuadSlab(
                            verts, norms, uvs, trisStone,
                            p00, crackMidA - crackShift, crackMidB - crackShift, p01,
                            slabBotY, slabTopY, 0.028f, hSeed + 53, 0.36f);
                        AppendBeveledQuadSlab(
                            verts, norms, uvs, trisStone,
                            crackMidA + crackShift, p10, p11, crackMidB + crackShift,
                            slabBotY, slabTopY - 0.010f, 0.028f, hSeed + 59, 0.36f);
                    }
                    else
                    {
                        AppendBeveledQuadSlab(
                            verts, norms, uvs, trisStone,
                            p00, p10, p11, p01,
                            slabBotY, slabTopY, 0.030f, hSeed + 61, 0.36f);
                    }
                }

                // 在路肩泥土过渡带（|lateral|∈[2.45, 3.65]）散落崩脱孤立残石片
                for (int side = -1; side <= 1; side += 2)
                {
                    int chipSeed = 9901 + rowIdx * 31 + (side < 0 ? 3 : 17);
                    if (StrataHash01(chipSeed) > 0.46f)
                    {
                        continue;
                    }
                    // 东南悬崖敞口侧不散落外缘孤立石片，杜绝小石砖飞出悬崖边
                    if (side > 0 && (!eastHasCliff[stCursor] || c0.z < -50.0f))
                    {
                        continue;
                    }
                    float maxAllow = side < 0 ? rawWestWallDist[stCursor] : rawEastWallDist[stCursor];
                    float chipLat = Mathf.Lerp(2.45f, 3.55f, StrataHash01(chipSeed + 5));
                    if (chipLat + 0.42f >= maxAllow)
                    {
                        continue;
                    }
                    Vector3 chipC = Vector3.Lerp(c0, c1, 0.5f) + (side < 0 ? westNormals[stCursor] : eastNormals[stCursor]) * chipLat;
                    Quaternion chipRot = Quaternion.Euler(0f, StrataHash01(chipSeed + 9) * 180f, 0f);
                    Vector3 rx = chipRot * Vector3.right * Mathf.Lerp(0.28f, 0.48f, StrataHash01(chipSeed + 11));
                    Vector3 rz = chipRot * Vector3.forward * Mathf.Lerp(0.24f, 0.42f, StrataHash01(chipSeed + 13));
                    Vector3 bChip = new Vector3(chipC.x, 0f, chipC.z);
                    AppendBeveledQuadSlab(
                        verts, norms, uvs, trisStone,
                        bChip - rx - rz, bChip + rx - rz, bChip + rx + rz, bChip - rx + rz,
                        baseY - 0.045f, baseY + 0.028f, 0.024f, chipSeed + 19, 0.36f);
                }

                stCursor = nextSt;
                rowIdx++;
            }

            roadMesh.SetVertices(verts);
            roadMesh.SetNormals(norms);
            roadMesh.SetUVs(0, uvs);
            roadMesh.SetTriangles(trisMud, 0);
            roadMesh.SetTriangles(trisStone, 1);
            roadMesh.SetTriangles(trisCliffSkirt, 2);
            roadMesh.RecalculateTangents();
            roadMesh.RecalculateBounds();
            EditorUtility.SetDirty(roadMesh);

            var roadGo = new GameObject("S形山道变体A_水密封缝泥床与破碎裂纹湿石板路");
            roadGo.transform.SetParent(scGroup, false);
            roadGo.AddComponent<MeshFilter>().sharedMesh = roadMesh;
            roadGo.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateSCanyonVariantADarkWetMudMaterial(),
                GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false),
                GetOrCreateSculptedCliffDoubleSidedMaterial()
            };
            roadGo.AddComponent<MeshCollider>().sharedMesh = roadMesh;

            Physics.SyncTransforms();

            // 4. 在左右两侧山脚凹窝与泥土路肩（严格保持中央±2.38m行车/走位净宽走廊100%畅通！）杂乱散置歪斜、倾倒半埋的风化哥特墓碑、棱角碎岩块与低饱和枯草
            Transform graveAndRubbleGrp = CreateChildGroup(scGroup, "S形山道变体A_山脚杂乱歪斜荒冢墓碑与碎石群");
            string[] gravePalette =
            {
                GY + "Prefabs/Props/prefab_Grave_1.prefab",
                GY + "Prefabs/Props/prefab_Grave_2.prefab",
                GY + "Prefabs/Props/prefab_Grave_3.prefab",
                GY + "Prefabs/Props/prefab_Grave_4.prefab",
                GE + "SM_Grave_01a.prefab",
                GE + "SM_Grave_02a.prefab",
                GE + "SM_Grave_03a.prefab",
                GE + "SM_Grave_04a.prefab",
                GE + "SM_Grave_05a.prefab"
            };

            float SamplePocketFloorY(Vector3 xzPos, float fallbackY)
            {
                Vector3 probe = new Vector3(xzPos.x, fallbackY + 3.0f, xzPos.z);
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 6.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    return hit.point.y;
                }
                return fallbackY;
            }

            var placedGraveXZ = new List<Vector2>(64);
            bool IsTooCloseToPlacedGrave(Vector3 cand, float minSpacing)
            {
                Vector2 p = new Vector2(cand.x, cand.z);
                float minSq = minSpacing * minSpacing;
                for (int g = 0; g < placedGraveXZ.Count; g++)
                {
                    if ((placedGraveXZ[g] - p).sqrMagnitude < minSq)
                    {
                        return true;
                    }
                }
                return false;
            }

            const float clearWalkHalfWidth = 2.40f;
            int graveCounter = 0;
            int rubbleCounter = 0;

            for (int i = 4; i < stationCount - 4; i += 2)
            {
                Vector3 cPos = centers[i];
                Vector3 fwd = tangents[i];

                // 分别处理西侧（sideIdx=0，全线靠山凹窝）与东侧（sideIdx=1，仅在有山壁合围处布置墓碑，Z<-54.5m悬崖口不放墓碑阵列）
                for (int sideIdx = 0; sideIdx < 2; sideIdx++)
                {
                    bool isWest = (sideIdx == 0);
                    if (!isWest && !eastHasCliff[i])
                    {
                        continue;
                    }

                    Vector3 sideOut = isWest ? westNormals[i] : eastNormals[i];
                    float wallDist = isWest ? rawWestWallDist[i] : rawEastWallDist[i];
                    float maxUsable = wallDist - 0.42f;
                    float pocketSpan = maxUsable - clearWalkHalfWidth;
                    if (pocketSpan < 0.42f)
                    {
                        continue;
                    }

                    // 宽阔山脚凹窝（如俯视图左侧大弧湾与右侧山湾，pocketSpan>2.2m）自然簇拥1~2座前后错落墓碑，窄缝零星点缀1座
                    int maxHere = pocketSpan >= 2.35f ? 2 : 1;
                    for (int slot = 0; slot < maxHere; slot++)
                    {
                        int gSeed = 14101 + i * 71 + sideIdx * 29 + slot * 13;
                        float spawnChance = pocketSpan >= 2.2f ? 0.82f : 0.56f;
                        if (StrataHash01(gSeed) > spawnChance)
                        {
                            continue;
                        }

                        float latFrac = maxHere == 1
                            ? Mathf.Lerp(0.32f, 0.86f, StrataHash01(gSeed + 3))
                            : Mathf.Lerp(slot == 0 ? 0.18f : 0.58f, slot == 0 ? 0.52f : 0.92f, StrataHash01(gSeed + 3));
                        float latDist = Mathf.Lerp(clearWalkHalfWidth + 0.14f, maxUsable, latFrac);
                        float alongShift = (StrataHash01(gSeed + 7) - 0.5f) * 1.45f;

                        Vector3 gp = cPos + sideOut * latDist + fwd * alongShift;
                        if (IsTooCloseToPlacedGrave(gp, 1.32f))
                        {
                            continue;
                        }

                        gp.y = SamplePocketFloorY(gp, cPos.y);
                        placedGraveXZ.Add(new Vector2(gp.x, gp.z));

                        bool isToppledFlat = StrataHash01(gSeed + 11) < 0.24f && pocketSpan > 1.05f;
                        Vector3 faceRoadDir = (-sideOut + fwd * ((StrataHash01(gSeed + 17) - 0.5f) * 1.15f)).normalized;
                        Quaternion baseFace = Quaternion.LookRotation(faceRoadDir, Vector3.up);

                        Quaternion graveRot;
                        float sinkDepth;
                        if (isToppledFlat)
                        {
                            // 倾倒半埋于深色湿泥中的厚重破损墓碑
                            float yawJit = (StrataHash01(gSeed + 19) - 0.5f) * 88f;
                            float fallPitch = StrataHash01(gSeed + 23) > 0.5f ? 78f : -75f;
                            float fallRoll = (StrataHash01(gSeed + 29) - 0.5f) * 18f;
                            graveRot = baseFace * Quaternion.Euler(fallPitch, yawJit, fallRoll);
                            sinkDepth = 0.08f;
                        }
                        else
                        {
                            // 杂乱无序、前后俯仰（14°~26°）与左右歪斜明显的魂系大型荒冢立碑（高空俯视也能清晰看到倾斜石碑宽面与圆拱尖顶轮廓）
                            float yawJit = (StrataHash01(gSeed + 19) - 0.5f) * 86f;
                            float pitchSign = StrataHash01(gSeed + 21) >= 0.45f ? 1f : -1f;
                            float leanPitch = pitchSign * Mathf.Lerp(13f, 26f, StrataHash01(gSeed + 23));
                            float leanRoll = (StrataHash01(gSeed + 29) - 0.5f) * 36f;
                            graveRot = baseFace * Quaternion.Euler(leanPitch, yawJit, leanRoll);
                            sinkDepth = Mathf.Lerp(0.14f, 0.28f, StrataHash01(gSeed + 31));
                        }

                        string gravePath = gravePalette[(gSeed & 0x7fffffff) % gravePalette.Length];
                        float graveScale = Mathf.Lerp(1.38f, 1.82f, StrataHash01(gSeed + 37));
                        graveCounter++;
                        PlaceAlignedPrefab(
                            gravePath,
                            graveAndRubbleGrp,
                            gp,
                            graveRot,
                            new Vector3(graveScale * 1.06f, graveScale, graveScale * 1.35f),
                            sinkDepth,
                            true,
                            $"S形山道变体A_荒冢乱碑_{graveCounter}");

                        // 约45%的墓碑脚边簇拥一小丛无碰撞低饱和枯草
                        if (StrataHash01(gSeed + 41) < 0.45f)
                        {
                            Vector3 weedPos = gp - sideOut * 0.22f + fwd * ((StrataHash01(gSeed + 43) - 0.5f) * 0.36f);
                            weedPos.y = SamplePocketFloorY(weedPos, gp.y);
                            PlaceAlignedPrefab(
                                GE + "SM_DriedGrass_01a.prefab",
                                graveAndRubbleGrp,
                                weedPos,
                                Quaternion.Euler(0f, StrataHash01(gSeed + 47) * 360f, 0f),
                                Vector3.one * Mathf.Lerp(0.72f, 0.94f, StrataHash01(gSeed + 53)),
                                0.03f,
                                false);
                        }
                    }

                    // 在山脚岩缝与墓碑之间穿插散落多面体棱角暗灰碎石块
                    int rSeed = 16301 + i * 43 + sideIdx * 19;
                    if (StrataHash01(rSeed) < 0.52f)
                    {
                        float rLat = Mathf.Lerp(clearWalkHalfWidth + 0.28f, maxUsable, Mathf.Lerp(0.45f, 0.96f, StrataHash01(rSeed + 5)));
                        Vector3 rp = cPos + sideOut * rLat + fwd * ((StrataHash01(rSeed + 9) - 0.5f) * 1.35f);
                        rp.y = SamplePocketFloorY(rp, cPos.y) - 0.16f;
                        Vector3 rDims = new Vector3(
                            Mathf.Lerp(0.65f, 1.45f, StrataHash01(rSeed + 13)),
                            Mathf.Lerp(0.42f, 0.98f, StrataHash01(rSeed + 17)),
                            Mathf.Lerp(0.60f, 1.35f, StrataHash01(rSeed + 23)));
                        rubbleCounter++;
                        CreateAngularFacetedCragBoulder(
                            graveAndRubbleGrp,
                            $"S形山道变体A_山脚崩落棱角黑石_{rubbleCounter}",
                            $"SCanyonVarARubble_{rubbleCounter}",
                            rp,
                            Quaternion.Euler(
                                (StrataHash01(rSeed + 29) - 0.5f) * 22f,
                                StrataHash01(rSeed + 31) * 360f,
                                (StrataHash01(rSeed + 37) - 0.5f) * 22f),
                            rDims,
                            rSeed + 41,
                            allowTopMoss: false);
                    }
                }
            }

            // 5. 在东山南端岩鼻与东南深渊敞口交汇处（严格限定在实心路基上方，杜绝悬空飞出深渊雾区）叠置4块棱角断崖乱石，严密封合岩鼻南侧收口
            int noseBaseSt = lastEastCliffIdx >= 0 ? lastEastCliffIdx : 64;
            for (int nr = 0; nr < 4; nr++)
            {
                int stIdx = Mathf.Clamp(noseBaseSt - 2 + nr, 0, stationCount - 1);
                int nSeed = 18701 + nr * 59;
                float lat = Mathf.Clamp(eastMeshReach[stIdx] - Mathf.Lerp(0.65f, 1.45f, StrataHash01(nSeed + 3)), clearWalkHalfWidth + 0.45f, Mathf.Max(clearWalkHalfWidth + 0.55f, eastMeshReach[stIdx] - 0.55f));
                Vector3 np = centers[stIdx] + eastNormals[stIdx] * lat;
                if (!Physics.Raycast(new Vector3(np.x, centers[stIdx].y + 3.0f, np.z), Vector3.down, out RaycastHit floorHit, 4.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }
                np.y = floorHit.point.y - 0.32f;
                Vector3 nDims = new Vector3(
                    Mathf.Lerp(1.35f, 2.35f, StrataHash01(nSeed + 7)),
                    Mathf.Lerp(0.95f, 1.85f, StrataHash01(nSeed + 11)),
                    Mathf.Lerp(1.25f, 2.25f, StrataHash01(nSeed + 17)));
                CreateAngularFacetedCragBoulder(
                    graveAndRubbleGrp,
                    $"S形山道变体A_东南岩鼻收口断石_{nr + 1}",
                    $"SCanyonVarANoseCrag_{nr}",
                    np,
                    Quaternion.Euler(0f, StrataHash01(nSeed + 23) * 360f, 0f),
                    nDims,
                    nSeed + 29,
                    allowTopMoss: false);
            }

            // 统一将所有墓碑与山脚石块转换为该海拔阴湿冷灰风化石材，消除暖白或高光塑料石材跳色
            ApplyElevationWeatheringToHierarchy(graveAndRubbleGrp.gameObject, "SCanyonVariantA", -0.85f);
        }

        /// <summary>获取或创建S形山道变体A专用的冷银灰砂砾岩土底床材质，采用单面背面剔除并与周围灰烬主地形色调对齐，同时以哑光质感衬托上方湿润三维碎裂石板。</summary>
        private static Material GetOrCreateSCanyonVariantADarkWetMudMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            const string matPath = GeneratedMatDir + "/CoA_SCanyon_VariantA_DarkWetMud.mat";
            Material baseMud = GetOrCreateCCurveWetMudGroundMaterial();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? (baseMud != null ? baseMud.shader : Shader.Find("Standard"));
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit) { name = "CoA_SCanyon_VariantA_DarkWetMud" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (lit != null && mat.shader != lit)
            {
                mat.shader = lit;
            }

            if (baseMud != null)
            {
                mat.CopyPropertiesFromMaterial(baseMud);
            }

            const string ashRockAlbedoPath = "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA";
            const string ashRockNormalPath = "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA";
            Texture2D ashAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ashRockAlbedoPath);
            Texture2D ashNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(ashRockNormalPath);
            Vector2 tileScale = new Vector2(0.45f, 0.45f);

            if (ashAlbedo != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", ashAlbedo);
                    mat.SetTextureScale("_BaseMap", tileScale);
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", ashAlbedo);
                    mat.SetTextureScale("_MainTex", tileScale);
                }
            }

            if (ashNormal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", ashNormal);
                mat.SetTextureScale("_BumpMap", tileScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", 1.08f);
            }

            Color coldSilverAshBed = new Color(0.52f, 0.55f, 0.64f, 1f);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", coldSilverAshBed);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", coldSilverAshBed);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.14f);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", 0.0f);
            }
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 2f);
            }

            mat.doubleSidedGI = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
