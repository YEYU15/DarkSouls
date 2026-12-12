using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 在不改动场景现有建筑节点位置、旋转、缩放与层级的前提下，原位修复四处场景视觉与材质表现的编辑器热修部分类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>记录当前版本视觉热修（含墓道方石砖去棕转冷灰风化板岩）是否已自动执行过的偏好键名。</summary>
        private const string VisualPolishHotfixPrefKey = "DarkSouls_CoA_VisualPolishHotfix_20261211_v3_CoolSlateTiles";

        /// <summary>北教堂正门11级全宽庄严大石阶专用的精凿冷灰条石材质资产文件名。</summary>
        private const string CathedralGrandStepMatFileName = "CoA_CathedralGrandStepStone.mat";

        /// <summary>
        /// 编辑器脚本编译重载后单次自动触发四处无损视觉与材质热修的静态引导类。
        /// </summary>
        [InitializeOnLoad]
        private static class VisualPolishHotfixAutoRunner
        {
            /// <summary>在编辑器域重载完成后的首帧空闲回调中登记一次性自动热修检查。</summary>
            static VisualPolishHotfixAutoRunner()
            {
                EditorApplication.delayCall += TryRunVisualPolishHotfixOnce;
            }

            /// <summary>检查当前编辑器状态并在未处于运行或打包状态时自动执行一次无损视觉热修。</summary>
            private static void TryRunVisualPolishHotfixOnce()
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
                {
                    return;
                }
                if (EditorPrefs.GetBool(VisualPolishHotfixPrefKey, false))
                {
                    return;
                }

                EditorPrefs.SetBool(VisualPolishHotfixPrefKey, true);
                ApplyFourVisualFixesNonDestructive(logSummary: true);
            }
        }

        /// <summary>通过顶部菜单手动执行四处场景视觉与材质原位精修，不删除或移动任何已有建筑物体。</summary>
        [MenuItem("Tools/性能优化/应用四处场景视觉与材质精修 (不改建筑布局)")]
        public static void ApplyFourVisualFixesMenu()
        {
            EditorPrefs.SetBool(VisualPolishHotfixPrefKey, true);
            ApplyFourVisualFixesNonDestructive(logSummary: true);
        }

        /// <summary>
        /// 原位更新废墟分层材质、C形悬崖路护栏毛石与外侧岩台、北教堂正门大石阶及山巅半圆观景台挡土翼墙，完全保留用户对场景建筑的手动调整。
        /// </summary>
        public static void ApplyFourVisualFixesNonDestructive(bool logSummary)
        {
            s_WeatheredRuinAshlarMat = null;
            s_WeatheredRuinCarvedTrimMat = null;
            NonMetallicStoneCache.Clear();
            ElevationWeatheredMatCache.Clear();

            // 1. 将全部哥特废墟与北教堂石砌材质恢复为原先统一的冷灰风化基调与原始高程参数，并将墓道棕色方石砖去色统一为冷灰风化板岩
            int updatedRuinMatCount = RestoreOriginalCoolGrayRuinMaterialsInPlace();
            Material coolGraveyardTileMat = UpgradeGraveyardFlagstoneTileMaterialToCoolSlate();

            // 2. 修复C形悬崖路干砌护栏毛石侧面法线反绕导致的薄片透空、开启高模扫描石墙双面渲染，并封死外侧层岩崖台底面与首尾断面
            int updatedPhotoWallMatCount = EnableDoubleSidedOnCCurvePhotogrammetryWallMaterials();
            Mesh ccurveRoadMesh = RebuildRefinedCCurveRoadDeckMeshAsset(
                out List<Vector3> densePts,
                out List<Vector3> denseTang,
                out List<float> baseOuterWidths,
                out List<float> spurExtras,
                out int lastRoadIdx,
                out _,
                out _);
            Mesh ccurveLedgeMesh = RebuildCCurveMonolithicBedrockLedgeMeshAsset(
                densePts,
                denseTang,
                baseOuterWidths,
                spurExtras,
                lastRoadIdx);

            // 3. 原位重建北教堂正门11级全宽大石阶（改为双子网格错缝倒角凸缘大条石与连续展开随机偏移UV，消除远景斑马纹与大理石黑斑）
            Material darkMortarMat = GetOrCreateDarkCreviceMortarMaterial();
            Material grandStepStoneMat = GetOrCreateCathedralGrandStepStoneMaterial();
            Mesh cathedralStairMesh = RebuildNorthCathedralGrandStepsMeshAsset();

            // 4. 原位重建山巅半圆下沉观景台挡土翼墙网格（顶面改为3圈三维倒角深炭灰湿石板拼砌，立面改为错缝块石与等比米制UV）
            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            Material wetSlateSlabMat = GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false);
            Mesh lookoutCollarMesh = RebuildSummitLookoutRetainingCollarMeshAsset(promOrig, uAx, vAx);

            // 5. 在当前已打开的场景中仅刷新目标网格碰撞体与目标渲染器材质槽，绝不移动、删除或重建任何建筑节点
            int patchedSceneObjects = PatchOpenSceneTargetRenderersAndCollidersInPlace(
                ccurveRoadMesh,
                ccurveLedgeMesh,
                cathedralStairMesh,
                lookoutCollarMesh,
                darkMortarMat,
                grandStepStoneMat,
                wetSlateSlabMat,
                coolGraveyardTileMat);

            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();

            if (logSummary)
            {
                Debug.Log(
                    $"[视觉与材质精修] 已恢复废墟与北教堂原冷灰石材配色，并保留悬崖护栏/北教堂石阶/观景台翼墙三处网格修复（未改动任何建筑Transform）：" +
                    $"恢复冷灰材质 {updatedRuinMatCount} 个，扫描护栏双面材质 {updatedPhotoWallMatCount} 个，" +
                    $"同步当前打开场景目标节点 {patchedSceneObjects} 处。");
            }
        }

        /// <summary>
        /// 将西侧出生平台与墓道铺设的PBR Graveyard石砖材质（CoA_GY_M_tiles.mat）从偏棕黄的URP/Lit原贴图转换为冷灰风化板岩材质，保留裂纹法线凹凸并彻底消除棕色违和感。
        /// </summary>
        private static Material UpgradeGraveyardFlagstoneTileMaterialToCoolSlate()
        {
            Material srcOrig = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Materials/M_tiles.mat");
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(GeneratedMatDir + "/CoA_GY_M_tiles.mat");

            Texture tileDiff = null;
            Texture tileNrm = null;
            if (srcOrig != null)
            {
                ExtractBakedDiffuseAndNormalTextures(srcOrig, out tileDiff, out tileNrm);
            }
            if ((tileDiff == null || tileNrm == null) && existing != null)
            {
                ExtractBakedDiffuseAndNormalTextures(existing, out Texture exDiff, out Texture exNrm);
                if (tileDiff == null) tileDiff = exDiff;
                if (tileNrm == null) tileNrm = exNrm;
            }
            if (tileDiff == null)
            {
                tileDiff = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath("87e4768e7151d9b4a8d05d4d376131c6"));
            }
            if (tileNrm == null)
            {
                tileNrm = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath("91263a27b2c9cf34e86a18ac5c279481"));
            }

            Material gyTile = CreateOrUpdateWeatheredRuinMaterialAsset(
                "CoA_GY_M_tiles.mat",
                tileDiff,
                tileNrm,
                new Color(0.16f, 0.18f, 0.21f, 1f),
                new Color(0.37f, 0.40f, 0.445f, 1f),
                new Color(0.50f, 0.535f, 0.575f, 1f),
                groundRefY: -100.0f,
                spallBlend: 0.34f,
                weatheringIntensity: 0.24f);

            if (gyTile != null && gyTile.HasProperty("_DampBaseColor"))
            {
                Texture greyRockTex = AssetDatabase.LoadAssetAtPath<Texture>(
                    "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
                if (greyRockTex != null && gyTile.HasProperty("_MossMap"))
                {
                    gyTile.SetTexture("_MossMap", greyRockTex);
                }
                gyTile.SetColor("_DampBaseColor", new Color(0.26f, 0.29f, 0.33f, 1f));
                gyTile.SetColor("_SootStainColor", new Color(0.24f, 0.27f, 0.31f, 1f));
                gyTile.SetFloat("_Smoothness", 0.24f);
                gyTile.SetFloat("_BumpStrength", 1.36f);
                EditorUtility.SetDirty(gyTile);
            }
            return gyTile;
        }

        /// <summary>
        /// 创建或更新北教堂正门大石阶专用的精凿冷灰条石材质，采用均匀细腻的岩石颗粒贴图与温和风化色调，消除碎裂崖石贴图造成的远景黑斑。
        /// </summary>
        private static Material GetOrCreateCathedralGrandStepStoneMaterial()
        {
            Texture fineRockDiff = AssetDatabase.LoadAssetAtPath<Texture>(
                "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
            Texture fineRockNrm = AssetDatabase.LoadAssetAtPath<Texture>(
                "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");

            Material mat = CreateOrUpdateWeatheredRuinMaterialAsset(
                CathedralGrandStepMatFileName,
                fineRockDiff,
                fineRockNrm,
                new Color(0.20f, 0.22f, 0.25f, 1f),
                new Color(0.41f, 0.44f, 0.48f, 1f),
                new Color(0.53f, 0.56f, 0.60f, 1f),
                groundRefY: SummitPlateauY - 0.05f,
                spallBlend: 0.26f,
                weatheringIntensity: 0.85f);

            if (mat != null && mat.HasProperty("_DampHeight"))
            {
                mat.SetFloat("_DampHeight", 0.95f);
                mat.SetFloat("_BaseUVScale", 1.0f);
                mat.SetFloat("_BumpStrength", 1.18f);
                mat.SetFloat("_Smoothness", 0.24f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        /// <summary>
        /// 原位重建北教堂正门11级全宽庄严大石阶网格资产，保持16.4米宽、1.81米落差与7.60米进深不变，将踏步升级为带暗灰缝底衬的错缝倒角凸缘巨石块与随机展开UV。
        /// </summary>
        private static Mesh RebuildNorthCathedralGrandStepsMeshAsset()
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string meshAssetName = "CoA_Stair_AreaC1_CathedralWideFrontSteps";
            string meshPath = GeneratedMeshDir + "/" + meshAssetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = meshAssetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            const float clearWidth = 16.4f;
            const float totalDrop = 1.81f;
            const float totalRun = 7.60f;
            const int stepCount = 11;

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisMortar = new List<int>();
            var trisStone = new List<int>();

            float hw = clearWidth * 0.5f;
            float stepRise = totalDrop / stepCount;
            float stepRun = totalRun / stepCount;
            const float uvScale = 0.30f;
            float underBaseY = -totalDrop - 2.40f;

            // 1. Submesh 0：暗色砂浆内衬阶梯芯、踢脚深阴影退槽与左右后底实心封板（使每块条石之间的2.2cm灰缝呈现深邃立体暗槽而绝不漏光）
            for (int s = 0; s < stepCount; s++)
            {
                float zBack = s * stepRun - (s == 0 ? 0.25f : 0.02f);
                float zFrontRecess = (s + 1) * stepRun - 0.012f;
                float yTopMortar = -s * stepRise - 0.018f;
                float yBotMortar = -(s + 1) * stepRise - 0.03f;

                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(-hw + 0.01f, yTopMortar, zBack),
                    new Vector3(-hw + 0.01f, yTopMortar, zFrontRecess),
                    new Vector3(hw - 0.01f, yTopMortar, zFrontRecess),
                    new Vector3(hw - 0.01f, yTopMortar, zBack),
                    new Vector2(-hw, zBack) * uvScale, new Vector2(-hw, zFrontRecess) * uvScale,
                    new Vector2(hw, zFrontRecess) * uvScale, new Vector2(hw, zBack) * uvScale,
                    Vector3.up);

                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(-hw + 0.01f, yBotMortar, zFrontRecess),
                    new Vector3(hw - 0.01f, yBotMortar, zFrontRecess),
                    new Vector3(hw - 0.01f, yTopMortar + 0.01f, zFrontRecess),
                    new Vector3(-hw + 0.01f, yTopMortar + 0.01f, zFrontRecess),
                    Vector2.zero, new Vector2(clearWidth * uvScale, 0f),
                    new Vector2(clearWidth * uvScale, stepRise * uvScale), new Vector2(0f, stepRise * uvScale),
                    Vector3.forward);

                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(-hw, underBaseY, zBack), new Vector3(-hw, underBaseY, zFrontRecess + 0.035f),
                    new Vector3(-hw, -s * stepRise, zFrontRecess + 0.035f), new Vector3(-hw, -s * stepRise, zBack),
                    new Vector2(zBack, underBaseY) * uvScale, new Vector2(zFrontRecess, underBaseY) * uvScale,
                    new Vector2(zFrontRecess, -s * stepRise) * uvScale, new Vector2(zBack, -s * stepRise) * uvScale,
                    Vector3.left);

                AppendQuadOutward(verts, norms, uvs, trisMortar,
                    new Vector3(hw, underBaseY, zBack), new Vector3(hw, underBaseY, zFrontRecess + 0.035f),
                    new Vector3(hw, -s * stepRise, zFrontRecess + 0.035f), new Vector3(hw, -s * stepRise, zBack),
                    new Vector2(zBack, underBaseY) * uvScale, new Vector2(zFrontRecess, underBaseY) * uvScale,
                    new Vector2(zFrontRecess, -s * stepRise) * uvScale, new Vector2(zBack, -s * stepRise) * uvScale,
                    Vector3.right);
            }

            float zEndBottom = stepCount * stepRun + 0.025f;
            float yLastStepBot = -stepCount * stepRise - 0.04f;
            AppendQuadOutward(verts, norms, uvs, trisMortar,
                new Vector3(-hw, underBaseY, -0.25f), new Vector3(hw, underBaseY, -0.25f),
                new Vector3(hw, 0.0f, -0.25f), new Vector3(-hw, 0.0f, -0.25f),
                Vector2.zero, new Vector2(clearWidth * uvScale, 0f),
                new Vector2(clearWidth * uvScale, totalDrop * uvScale), new Vector2(0f, totalDrop * uvScale),
                Vector3.back);
            AppendQuadOutward(verts, norms, uvs, trisMortar,
                new Vector3(-hw, underBaseY, zEndBottom), new Vector3(hw, underBaseY, zEndBottom),
                new Vector3(hw, yLastStepBot, zEndBottom), new Vector3(-hw, yLastStepBot, zEndBottom),
                Vector2.zero, new Vector2(clearWidth * uvScale, 0f),
                new Vector2(clearWidth * uvScale, 2.4f * uvScale), new Vector2(0f, 2.4f * uvScale),
                Vector3.forward);

            // 2. Submesh 1：每级由9~10块上下错缝咬合的精凿大条石组成，前唇带3.2厘米外挑凸缘（Bullnose）与1.8厘米倒角，每块条石独立随机UV偏移
            const float jointHalfGap = 0.011f;
            const float bev = 0.018f;
            for (int s = 0; s < stepCount; s++)
            {
                bool oddRow = (s % 2) == 1;
                int blockCount = oddRow ? 10 : 9;
                float zBack = s * stepRun - (s == 0 ? 0.25f : 0.025f);
                float zRiserFace = (s + 1) * stepRun - 0.002f;
                float zNoseFront = (s + 1) * stepRun + 0.030f;
                float yNominalTop = -s * stepRise;
                float yNominalBot = -(s + 1) * stepRise;
                float noseThick = Mathf.Min(0.068f, stepRise * 0.44f);

                // 生成带轻微不等宽自然变化的横向分缝点，奇偶级自动错开半块砖距
                var splits = new float[blockCount + 1];
                splits[0] = -hw;
                splits[blockCount] = hw;
                for (int b = 1; b < blockCount; b++)
                {
                    float baseT = b / (float)blockCount;
                    if (oddRow)
                    {
                        // 奇数级首尾配半宽丁石，使全阶竖缝呈标准教堂条石工字错缝
                        baseT = (b - 0.5f) / (blockCount - 1f);
                        baseT = Mathf.Clamp(baseT, 0.045f, 0.955f);
                    }
                    float jitterX = (StrataHash01(3100 + s * 41 + b * 17) - 0.5f) * 0.14f;
                    splits[b] = Mathf.Lerp(-hw, hw, baseT) + jitterX;
                }

                for (int b = 0; b < blockCount; b++)
                {
                    int bSeed = 5200 + s * 73 + b * 29;
                    float x0 = splits[b] + (b == 0 ? 0f : jointHalfGap);
                    float x1 = splits[b + 1] - (b == blockCount - 1 ? 0f : jointHalfGap);
                    if (x1 - x0 < 0.18f)
                    {
                        continue;
                    }

                    float yJit = (StrataHash01(bSeed + 3) - 0.5f) * 0.009f;
                    float zJit = (StrataHash01(bSeed + 5) - 0.5f) * 0.008f;
                    float yt = yNominalTop + yJit;
                    float zf = zNoseFront + zJit;
                    float yNoseBot = yt - noseThick;
                    float yRiserBot = yNominalBot - 0.012f;

                    // 每块条石拥有独立的随机UV起点与随机水平镜像，彻底根除11级台阶纵向或横向重复纹理条带
                    float uvFlip = StrataHash01(bSeed + 11) > 0.5f ? -1f : 1f;
                    Vector2 uvOrigin = new Vector2(
                        StrataHash01(bSeed + 13) * 3.7f,
                        StrataHash01(bSeed + 19) * 3.7f);

                    Vector2 MapTopUV(float wx, float wz)
                    {
                        return new Vector2(uvOrigin.x + (wx - x0) * uvScale * uvFlip, uvOrigin.y + (zf - wz) * uvScale);
                    }

                    Vector2 MapFrontUV(float wx, float wy)
                    {
                        return new Vector2(uvOrigin.x + (wx - x0) * uvScale * uvFlip, uvOrigin.y - (yt - wy) * uvScale);
                    }

                    // (a) 踏步主顶面（内缩倒角bev）
                    float tx0 = x0 + bev;
                    float tx1 = x1 - bev;
                    float tzFront = zf - bev;
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(tx0, yt, zBack),
                        new Vector3(tx0, yt, tzFront),
                        new Vector3(tx1, yt, tzFront),
                        new Vector3(tx1, yt, zBack),
                        MapTopUV(tx0, zBack), MapTopUV(tx0, tzFront),
                        MapTopUV(tx1, tzFront), MapTopUV(tx1, zBack),
                        Vector3.up);

                    // (b) 踏步前唇45度斜倒角面（承接顶光高光棱线，远看形成清晰高雅的水平石阶分界线）
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(tx0, yt, tzFront),
                        new Vector3(x0, yt - bev, zf),
                        new Vector3(x1, yt - bev, zf),
                        new Vector3(tx1, yt, tzFront),
                        MapTopUV(tx0, tzFront), MapFrontUV(x0, yt - bev),
                        MapFrontUV(x1, yt - bev), MapTopUV(tx1, tzFront),
                        (Vector3.up + Vector3.forward).normalized);

                    // (c) 外挑凸缘（Bullnose）正面与下折底唇（在踢脚立面上方投出真实细微挑檐阴影）
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x0, yNoseBot, zf),
                        new Vector3(x1, yNoseBot, zf),
                        new Vector3(x1, yt - bev, zf),
                        new Vector3(x0, yt - bev, zf),
                        MapFrontUV(x0, yNoseBot), MapFrontUV(x1, yNoseBot),
                        MapFrontUV(x1, yt - bev), MapFrontUV(x0, yt - bev),
                        Vector3.forward);

                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x0, yNoseBot - 0.008f, zRiserFace),
                        new Vector3(x1, yNoseBot - 0.008f, zRiserFace),
                        new Vector3(x1, yNoseBot, zf),
                        new Vector3(x0, yNoseBot, zf),
                        MapFrontUV(x0, yNoseBot - 0.01f), MapFrontUV(x1, yNoseBot - 0.01f),
                        MapFrontUV(x1, yNoseBot), MapFrontUV(x0, yNoseBot),
                        Vector3.down + Vector3.forward * 0.25f);

                    // (d) 退入凸缘下方3.2厘米的踢脚主立面石块
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x0, yRiserBot, zRiserFace),
                        new Vector3(x1, yRiserBot, zRiserFace),
                        new Vector3(x1, yNoseBot - 0.008f, zRiserFace),
                        new Vector3(x0, yNoseBot - 0.008f, zRiserFace),
                        MapFrontUV(x0, yRiserBot), MapFrontUV(x1, yRiserBot),
                        MapFrontUV(x1, yNoseBot - 0.008f), MapFrontUV(x0, yNoseBot - 0.008f),
                        Vector3.forward);

                    // (e) 每块条石左右灰缝侧壁（含顶部小斜角）
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x0, yRiserBot, zBack),
                        new Vector3(x0, yRiserBot, zf),
                        new Vector3(x0, yt - bev, zf),
                        new Vector3(x0, yt - bev, zBack),
                        new Vector2(zBack, yRiserBot) * uvScale + uvOrigin,
                        new Vector2(zf, yRiserBot) * uvScale + uvOrigin,
                        new Vector2(zf, yt - bev) * uvScale + uvOrigin,
                        new Vector2(zBack, yt - bev) * uvScale + uvOrigin,
                        Vector3.left);
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x0, yt - bev, zBack),
                        new Vector3(x0, yt - bev, zf),
                        new Vector3(tx0, yt, tzFront),
                        new Vector3(tx0, yt, zBack),
                        MapTopUV(x0, zBack), MapTopUV(x0, zf),
                        MapTopUV(tx0, tzFront), MapTopUV(tx0, zBack),
                        (Vector3.left + Vector3.up).normalized);

                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x1, yRiserBot, zBack),
                        new Vector3(x1, yRiserBot, zf),
                        new Vector3(x1, yt - bev, zf),
                        new Vector3(x1, yt - bev, zBack),
                        new Vector2(zBack, yRiserBot) * uvScale + uvOrigin,
                        new Vector2(zf, yRiserBot) * uvScale + uvOrigin,
                        new Vector2(zf, yt - bev) * uvScale + uvOrigin,
                        new Vector2(zBack, yt - bev) * uvScale + uvOrigin,
                        Vector3.right);
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        new Vector3(x1, yt - bev, zBack),
                        new Vector3(x1, yt - bev, zf),
                        new Vector3(tx1, yt, tzFront),
                        new Vector3(tx1, yt, zBack),
                        MapTopUV(x1, zBack), MapTopUV(x1, zf),
                        MapTopUV(tx1, tzFront), MapTopUV(tx1, zBack),
                        (Vector3.right + Vector3.up).normalized);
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
            return mesh;
        }

        /// <summary>
        /// 将生成材质目录中所有采用AshWeatheredRuinMasonry着色器的废墟及北教堂材质资产，完整恢复为原先统一的冷灰风化配色与原始返潮高程参数。
        /// </summary>
        private static int RestoreOriginalCoolGrayRuinMaterialsInPlace()
        {
            if (!Directory.Exists(GeneratedMatDir))
            {
                return 0;
            }

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { GeneratedMatDir });
            int updatedCount = 0;

            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                string fileName = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(fileName + ".mat", CathedralGrandStepMatFileName, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(fileName, "CoA_GY_M_tiles", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null || mat.shader.name != "DarkSouls/Environment/AshWeatheredRuinMasonry")
                {
                    continue;
                }

                string lower = fileName.ToLowerInvariant();
                Color shadowCol;
                Color midCol;
                Color hiCol;
                float spall;
                float weather;

                if (lower.StartsWith("coa_weatheredruincarved_trim"))
                {
                    shadowCol = new Color(0.20f, 0.22f, 0.25f, 1f);
                    midCol = new Color(0.36f, 0.39f, 0.43f, 1f);
                    hiCol = new Color(0.47f, 0.50f, 0.54f, 1f);
                    spall = 0.54f;
                    weather = 1.36f;
                }
                else if (lower.StartsWith("coa_weatheredruinashlar_main"))
                {
                    shadowCol = new Color(0.24f, 0.26f, 0.29f, 1f);
                    midCol = new Color(0.43f, 0.46f, 0.50f, 1f);
                    hiCol = new Color(0.53f, 0.56f, 0.60f, 1f);
                    spall = 0.50f;
                    weather = 1.32f;
                }
                else if (lower.StartsWith("coa_ruingy_"))
                {
                    shadowCol = new Color(0.16f, 0.18f, 0.21f, 1f);
                    midCol = new Color(0.44f, 0.47f, 0.51f, 1f);
                    hiCol = new Color(0.62f, 0.65f, 0.68f, 1f);
                    spall = 0.50f;
                    weather = 1.30f;
                }
                else if (lower.StartsWith("coa_ruindfe_"))
                {
                    shadowCol = new Color(0.17f, 0.19f, 0.22f, 1f);
                    midCol = new Color(0.47f, 0.50f, 0.54f, 1f);
                    hiCol = new Color(0.65f, 0.68f, 0.71f, 1f);
                    spall = 0.48f;
                    weather = 1.32f;
                }
                else
                {
                    bool isDebrisOrGrave = lower.Contains("debris") || lower.Contains("rubble") || lower.Contains("chunk") || lower.Contains("ruins") || lower.Contains("grave");
                    bool isTrimOrOrnament = lower.Contains("trim") || lower.Contains("ornament") || lower.Contains("ledge") || lower.Contains("buttress") || lower.Contains("pillar") || lower.Contains("statue");
                    shadowCol = new Color(0.24f, 0.26f, 0.29f, 1f);
                    midCol = isDebrisOrGrave
                        ? new Color(0.38f, 0.41f, 0.45f, 1f)
                        : (isTrimOrOrnament ? new Color(0.41f, 0.44f, 0.48f, 1f) : new Color(0.43f, 0.46f, 0.50f, 1f));
                    hiCol = isDebrisOrGrave
                        ? new Color(0.49f, 0.52f, 0.55f, 1f)
                        : new Color(0.53f, 0.56f, 0.60f, 1f);
                    spall = isDebrisOrGrave ? 0.58f : 0.48f;
                    weather = isDebrisOrGrave ? 1.38f : 1.30f;
                }

                float groundRefY = 0.0f;
                if (lower.EndsWith("_basinneg24"))
                {
                    groundRefY = -2.40f;
                }
                else if (lower.EndsWith("_northcathedralschemec") || lower.EndsWith("_northcathedralaltarstone"))
                {
                    groundRefY = SummitPlateauY + 1.81f;
                }
                else if (lower.EndsWith("_gorgetoewet"))
                {
                    groundRefY = 0.22f;
                }
                else if (lower.EndsWith("_ccurvewatchermoss"))
                {
                    groundRefY = SummitPlateauY - 0.18f;
                }
                else if (lower.EndsWith("_ccurveheadlandmoss"))
                {
                    groundRefY = SummitPlateauY - 0.14f;
                }
                else if (lower.EndsWith("_ccurvedarkweeds"))
                {
                    groundRefY = SummitPlateauY + 0.45f;
                }
                else if (lower.EndsWith("_scanyonvarianta"))
                {
                    groundRefY = -0.85f;
                }
                else if (lower.EndsWith("_deepashenbirthcrypt"))
                {
                    groundRefY = -8.95f;
                }
                else if (lower.EndsWith("_patiopos085"))
                {
                    groundRefY = 0.85f;
                }

                mat.SetColor("_StoneShadowColor", shadowCol);
                mat.SetColor("_StoneMidColor", midCol);
                mat.SetColor("_StoneHighlightColor", hiCol);
                mat.SetColor("_DampBaseColor", new Color(0.13f, 0.16f, 0.14f, 1f));
                mat.SetColor("_SootStainColor", new Color(0.20f, 0.22f, 0.25f, 1f));
                mat.SetColor("_LichenAshColor", new Color(0.69f, 0.71f, 0.69f, 1f));
                mat.SetFloat("_BaseUVScale", 1.0f);
                mat.SetFloat("_WorldDamageScale", 0.28f);
                mat.SetFloat("_GroundRefY", groundRefY);
                mat.SetFloat("_DampHeight", 2.15f);
                mat.SetFloat("_WeatheringIntensity", weather);
                mat.SetFloat("_SpallBlend", spall);
                mat.SetFloat("_BumpStrength", 1.42f);
                mat.SetFloat("_Smoothness", 0.12f);
                EditorUtility.SetDirty(mat);
                updatedCount++;
            }

            return updatedCount;
        }

        /// <summary>为C形悬崖路外缘高精度扫描干砌石墙专用材质开启双面渲染，消除斜视或仰视时扫描网格开口背面被剔除造成的薄壳感。</summary>
        private static int EnableDoubleSidedOnCCurvePhotogrammetryWallMaterials()
        {
            if (!Directory.Exists(GeneratedMatDir))
            {
                return 0;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { GeneratedMatDir });
            int count = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith("CoA_CCurvePhotoWall_", StringComparison.OrdinalIgnoreCase)
                 && !name.EndsWith("_CCurveHighPolyParapet", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    continue;
                }
                if (mat.HasProperty("_Cull"))
                {
                    mat.SetFloat("_Cull", 0f);
                }
                EditorUtility.SetDirty(mat);
                count++;
            }
            return count;
        }

        /// <summary>
        /// 在当前已打开的灰烬墓地场景中，仅替换四处目标网格物体的材质槽与物理碰撞网格引用，不改动任何物体的位置、旋转、缩放或层级结构。
        /// </summary>
        private static int PatchOpenSceneTargetRenderersAndCollidersInPlace(
            Mesh ccurveRoadMesh,
            Mesh ccurveLedgeMesh,
            Mesh cathedralStairMesh,
            Mesh lookoutCollarMesh,
            Material darkMortarMat,
            Material grandStepStoneMat,
            Material wetSlateSlabMat,
            Material coolGraveyardTileMat)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded)
            {
                return 0;
            }

            Material ashlarMainMat = GetOrCreateWeatheredRuinAshlarMaterial();
            int patched = 0;
            bool sceneModified = false;

            foreach (GameObject root in activeScene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null)
                    {
                        continue;
                    }

                    string n = tr.name;
                    if (n == "区域C1北教堂正门全宽庄严石阶")
                    {
                        MeshFilter mf = tr.GetComponent<MeshFilter>();
                        if (mf != null && cathedralStairMesh != null)
                        {
                            mf.sharedMesh = cathedralStairMesh;
                            EditorUtility.SetDirty(mf);
                        }
                        MeshRenderer mr = tr.GetComponent<MeshRenderer>();
                        if (mr != null && darkMortarMat != null && grandStepStoneMat != null)
                        {
                            mr.sharedMaterials = new[] { darkMortarMat, grandStepStoneMat };
                            EditorUtility.SetDirty(mr);
                        }
                        MeshCollider mc = tr.GetComponent<MeshCollider>();
                        if (mc != null && cathedralStairMesh != null)
                        {
                            mc.sharedMesh = null;
                            mc.sharedMesh = cathedralStairMesh;
                            EditorUtility.SetDirty(mc);
                        }
                        patched++;
                        sceneModified = true;
                    }
                    else if (n == "山巅观景台高差石砌挡土翼墙与切口封底环")
                    {
                        MeshFilter mf = tr.GetComponent<MeshFilter>();
                        if (mf != null && lookoutCollarMesh != null)
                        {
                            mf.sharedMesh = lookoutCollarMesh;
                            EditorUtility.SetDirty(mf);
                        }
                        MeshRenderer mr = tr.GetComponent<MeshRenderer>();
                        if (mr != null && darkMortarMat != null && wetSlateSlabMat != null)
                        {
                            mr.sharedMaterials = new[] { darkMortarMat, wetSlateSlabMat };
                            EditorUtility.SetDirty(mr);
                        }
                        MeshCollider mc = tr.GetComponent<MeshCollider>();
                        if (mc != null && lookoutCollarMesh != null)
                        {
                            mc.sharedMesh = null;
                            mc.sharedMesh = lookoutCollarMesh;
                            EditorUtility.SetDirty(mc);
                        }
                        patched++;
                        sceneModified = true;
                    }
                    else if (n == "窄峡谷至C形悬崖路_手工雕凿碎裂古石板与干砌断垣" && ccurveRoadMesh != null)
                    {
                        MeshCollider mc = tr.GetComponent<MeshCollider>();
                        if (mc != null)
                        {
                            mc.sharedMesh = null;
                            mc.sharedMesh = ccurveRoadMesh;
                            EditorUtility.SetDirty(mc);
                        }
                        patched++;
                        sceneModified = true;
                    }
                    else if (n == "C形悬崖路外侧厚实层岩崖台与内侧5级折裂黑岩矮阶" && ccurveLedgeMesh != null)
                    {
                        MeshCollider mc = tr.GetComponent<MeshCollider>();
                        if (mc != null)
                        {
                            mc.sharedMesh = null;
                            mc.sharedMesh = ccurveLedgeMesh;
                            EditorUtility.SetDirty(mc);
                        }
                        patched++;
                        sceneModified = true;
                    }
                    else if (n == "C形悬崖路外缘高精度扫描干砌乱石护栏主体")
                    {
                        foreach (MeshRenderer childMr in tr.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            if (childMr == null) continue;
                            childMr.shadowCastingMode = ShadowCastingMode.TwoSided;
                            Material[] mats = childMr.sharedMaterials;
                            for (int m = 0; m < mats.Length; m++)
                            {
                                if (mats[m] != null && mats[m].HasProperty("_Cull"))
                                {
                                    mats[m].SetFloat("_Cull", 0f);
                                    EditorUtility.SetDirty(mats[m]);
                                }
                            }
                            EditorUtility.SetDirty(childMr);
                        }
                        patched++;
                        sceneModified = true;
                    }
                    else if (coolGraveyardTileMat != null && (n.StartsWith("prefab_tile", StringComparison.OrdinalIgnoreCase) || n.StartsWith("tile_", StringComparison.OrdinalIgnoreCase)))
                    {
                        MeshRenderer mr = tr.GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterial != null)
                        {
                            string mn = mr.sharedMaterial.name;
                            if ((mn == "M_tiles" || mn == "CoA_GY_M_tiles") && mr.sharedMaterial != coolGraveyardTileMat)
                            {
                                mr.sharedMaterial = coolGraveyardTileMat;
                                EditorUtility.SetDirty(mr);
                                patched++;
                                sceneModified = true;
                            }
                        }
                    }
                    else if (ashlarMainMat != null && n.Contains("露骨") && n.Contains("石肋"))
                    {
                        MeshRenderer mr = tr.GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterials.Length == 1 && mr.sharedMaterial != ashlarMainMat)
                        {
                            mr.sharedMaterial = ashlarMainMat;
                            EditorUtility.SetDirty(mr);
                            patched++;
                            sceneModified = true;
                        }
                    }
                }
            }

            if (sceneModified)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            return patched;
        }
    }
}
