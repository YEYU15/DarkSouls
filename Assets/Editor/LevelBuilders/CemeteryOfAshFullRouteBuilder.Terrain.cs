using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 构建《灰烬墓地》完整六区块场景的地形高程计算、地下墓室门洞开孔、世界空间三平面无拉伸地形材质绑定、3D草丛细节与等高比例预制体对齐工具分部类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>目标场景在Assets下的相对路径。</summary>
        private const string TargetScenePath = "Assets/Scenes/Levels/Cemetery_Of_Ash.unity";

        /// <summary>备用主教堂来源场景在Assets下的相对路径；若目标场景缺失北教堂节点时从中复制。</summary>
        private const string FallbackNaveScenePath = "Assets/Scenes/Levels/Cemetery_Nave.unity";

        /// <summary>主地形资产保存路径。</summary>
        private const string TerrainAssetPath = "Assets/Art/Environment/Cemetery_Of_Ash/AshCemeteryTerrain.asset";

        /// <summary>新建全流程扩建几何体在场景中的统一根节点名称，重复执行构建时先清理同名旧节点。</summary>
        private const string GeneratedRootName = "灰烬墓地_全流程六区场景";

        /// <summary>地形世界坐标左下角起点X（米），已紧凑裁剪至包裹西山地下出生墓室山背。</summary>
        private const float TerrainOriginX = -126f;

        /// <summary>地形世界坐标最低基准高度Y（米），预留万丈迷雾深谷空间。</summary>
        private const float TerrainOriginY = -68f;

        /// <summary>地形世界坐标左下角起点Z（米），已紧凑裁剪至包裹南端石像战区后山。</summary>
        private const float TerrainOriginZ = -114f;

        /// <summary>地形东西方向总宽度（米），紧凑覆盖X=-126..+86主地图范围。</summary>
        private const float TerrainSizeX = 212f;

        /// <summary>地形垂直方向总高差上限（米）。</summary>
        private const float TerrainSizeY = 168f;

        /// <summary>地形南北方向总深度（米），紧凑覆盖Z=-114..+190主地图范围。</summary>
        private const float TerrainSizeZ = 304f;

        /// <summary>山巅无篝火圆广场与北教堂所在断崖孤峰台地的水平基准高度（米），与概念图5平直C形悬崖路等高衔接。</summary>
        private const float SummitPlateauY = 1.50f;

        /// <summary>双壁S形石像山道折线的三维控制点数组（首尾完整连通三岔路口与石像战区平底，确保全程无山体阻断）。</summary>
        private static readonly Vector3[] SCanyonPolyline =
        {
            new Vector3(10.5f, 0.00f, -4.8f),
            new Vector3(11.6f, -0.22f, -13.5f),
            new Vector3(12.2f, -0.48f, -22.2f),
            new Vector3(3.8f, -0.78f, -31.0f),
            new Vector3(-2.8f, -1.05f, -40.0f),
            new Vector3(2.2f, -1.32f, -51.8f),
            new Vector3(-3.5f, -1.58f, -63.8f),
            new Vector3(-4.22f, -1.58f, -67.36f)
        };

        /// <summary>东侧两山窄山口至C形贴山悬崖路的平直三维控制点数组（仅在概念图5前景设一级3踏步矮石阶升至+1.50m，其后全程水平无坡度）。</summary>
        private static readonly Vector3[] CCurvePolyline =
        {
            new Vector3(14.0f, 0.06f, -0.5f),
            new Vector3(31.0f, 0.24f, -0.5f),
            new Vector3(48.5f, 0.55f, 0.6f),
            new Vector3(59.5f, 0.76f, 8.2f),
            new Vector3(67.8f, 0.85f, 22.8f),
            new Vector3(69.6f, SummitPlateauY, 28.6f),
            new Vector3(70.2f, SummitPlateauY, 38.5f),
            new Vector3(66.2f, SummitPlateauY, 52.5f),
            new Vector3(56.5f, SummitPlateauY, 65.5f),
            new Vector3(47.0f, SummitPlateauY, 73.5f)
        };

        /// <summary>西侧出生石板平台南侧遗魂拾取岩缝死胡同支路的三维控制点数组。</summary>
        private static readonly Vector3[] SouthSoulAlcovePolyline =
        {
            new Vector3(-64.8f, 0.85f, -8.2f),
            new Vector3(-67.6f, 1.05f, -14.8f),
            new Vector3(-69.6f, 1.28f, -19.8f),
            new Vector3(-70.6f, 1.45f, -24.2f)
        };

        /// <summary>预制体资源缓存字典，避免同一轮构建期间反复调用AssetDatabase读取同一路径。</summary>
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        /// <summary>平滑阶梯插值函数，使地形分区过渡自然无生硬折角。</summary>
        private static float Smoothstep(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f)
            {
                return x >= edge1 ? 1f : 0f;
            }
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        /// <summary>计算平面坐标(px, pz)到三维折线段的最近水平距离、带符号左侧法向偏移（左正右负）、插值高程以及归一化弧长进度。</summary>
        private static void SignedDistanceToPolylineXZ(
            float px,
            float pz,
            Vector3[] pts,
            out float minDist,
            out float signedLeftDist,
            out float interpY,
            out float normArc)
        {
            float bestD2 = 1e12f;
            float bestY = 0f;
            float bestSignedLeft = 0f;
            float bestArc = 0f;
            float totalLen = 0f;

            for (int i = 0; i < pts.Length - 1; i++)
            {
                float dx = pts[i + 1].x - pts[i].x;
                float dz = pts[i + 1].z - pts[i].z;
                totalLen += Mathf.Sqrt(dx * dx + dz * dz);
            }
            totalLen = Mathf.Max(0.01f, totalLen);

            float accumLen = 0f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                float dx = b.x - a.x;
                float dz = b.z - a.z;
                float segLen = Mathf.Sqrt(dx * dx + dz * dz);
                float len2 = dx * dx + dz * dz + 1e-6f;
                float t = Mathf.Clamp01(((px - a.x) * dx + (pz - a.z) * dz) / len2);
                float cx = a.x + t * dx;
                float cz = a.z + t * dz;
                float vx = px - cx;
                float vz = pz - cz;
                float d2 = vx * vx + vz * vz;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    bestY = Mathf.Lerp(a.y, b.y, t);
                    if (segLen > 1e-4f)
                    {
                        // 沿折线前进方向的左侧单位法线为 (-dz/segLen, dx/segLen)
                        bestSignedLeft = (vx * (-dz) + vz * dx) / segLen;
                    }
                    bestArc = (accumLen + t * segLen) / totalLen;
                }
                accumLen += segLen;
            }

            minDist = Mathf.Sqrt(bestD2);
            signedLeftDist = bestSignedLeft;
            interpY = bestY;
            normArc = bestArc;
        }

        /// <summary>计算平面坐标(px, pz)到三维折线段的最近水平距离以及对应插值高程。</summary>
        private static void DistanceToPolylineXZ(float px, float pz, Vector3[] pts, out float minDist, out float interpY)
        {
            SignedDistanceToPolylineXZ(px, pz, pts, out minDist, out _, out interpY, out _);
        }

        /// <summary>生成模拟概念图4柱状节理岩壁前后错落凸台的块状折线波形（返回值范围约-1.15至+1.15）。</summary>
        private static float ColumnarButtressWave(float u)
        {
            float s1 = Mathf.Sin(u);
            float blocky1 = Mathf.Sign(s1) * (1f - Mathf.Pow(1f - Mathf.Abs(s1), 2.4f));
            float s2 = Mathf.Sin(u * 2.35f + 1.1f);
            return Mathf.Clamp(blocky1 * 0.82f + s2 * 0.36f, -1.15f, 1.15f);
        }

        /// <summary>生成带棱角山脊折痕的自然山脉起伏函数，消除远山光滑圆馒头感。</summary>
        private static float RidgedMountainNoise(float x, float z)
        {
            float r1 = 1.0f - Mathf.Abs(Mathf.Sin(x * 0.028f + z * 0.021f + 0.5f));
            float r2 = 1.0f - Mathf.Abs(Mathf.Cos(x * 0.053f - z * 0.044f - 0.8f));
            float r3 = 1.0f - Mathf.Abs(Mathf.Sin(x * 0.112f + z * 0.089f + 1.3f));
            return (r1 * r1 * 13.5f) + (r2 * r2 * 6.0f) + (r3 * 2.2f) - 8.0f;
        }

        /// <summary>
        /// 计算世界坐标(x, z)处的连续闭合实体地形高度（米）：
        /// 1. 彻底消除窄峡谷两侧与中央谷地周边的-56m地面虚空，将北山脊与东南峡谷峰连接为实心山体并仅从中劈出5.2m宽的幽深窄峡谷；
        /// 2. 将C形平直悬崖路内侧完整并入+32m实心山体、外侧作为连续实体峭壁直坠深渊，彻底消除窄条悬空地形；
        /// 3. 将山巅圆广场左侧的生硬矩形台地改为与C形路内山自然弧形过渡的起伏松林山肩；
        /// 4. 将中央谷地北侧山壁改为带柱状凸台的陡立平顶森林岩崖，对齐概念图4山壁轮廓。
        /// </summary>
        public static float EvaluateWorldHeight(float x, float z)
        {
            float nRidge = RidgedMountainNoise(x, z);
            float nFine = 0.36f * Mathf.Sin(x * 0.35f - z * 0.27f) * Mathf.Cos(x * 0.21f + z * 0.39f);

            // 万丈迷雾深谷基底（仅分布在东侧C形路外渊、北教堂深渊裂谷以及东南石像外渊：-55m ~ -44m）
            float canyonBench = Smoothstep(0.45f, 0.85f, Mathf.Sin(x * 0.045f) * Mathf.Cos(z * 0.038f));
            float h = -55.0f + 10.5f * canyonBench + 0.32f * nRidge;

            // 1. 已移除主地图外围全部隔海真山，四周深渊保持-55m..-44m云海谷底
            // 2. 西山紧凑实心山体：仅保留包裹西墓门立面与地下出生墓室顶盖的山背（X: -77.2..-116.5, Z: -52.5..+34.5），裁除多余大片平顶绿地
            float westCrag = 0.55f * ColumnarButtressWave(z * 0.22f + 0.4f);
            float westEdgeX = -77.2f + westCrag;
            float portalRecess = Smoothstep(4.2f, 2.0f, Mathf.Abs(z + 0.5f)) * Smoothstep(-66f, -72.5f, x);
            westEdgeX = Mathf.Lerp(westEdgeX, -77.2f, portalRecess);

            float westPlateau = Smoothstep(westEdgeX + 1.1f, westEdgeX - 3.8f, x)
                              * Smoothstep(-116.5f, -96.5f, x)
                              * Smoothstep(-52.5f, -34.0f, z)
                              * Smoothstep(34.5f, 22.0f, z);
            float westH = 28.5f + 2.2f * Smoothstep(-80f, -96f, x) + 0.32f * nRidge + nFine;
            h = Mathf.Max(h, -55f + (westH + 55f) * westPlateau);

            // 3. 中央哥特废墟谷地实心平底台地与区域A2南侧悬崖下沉2.40m浅水石台地：
            // - 北侧岩壁后退至Z=28.0m（留出7m宽碎石积水缓冲沟，使无顶哥特大殿与北飞扶壁100%零穿模）；
            // - 南侧X=-56.2..-8.8向外挑出区域A2下沉浅水盆地（Y=-2.40m，南崖参差唇口达Z≈-28.4m），东西两端预留同步南北向直跑石阶斜坡！
            float southCliffBrinkZ = EvaluateCentralSouthBrinkZ(x);
            float patioRaise = 0.85f * Smoothstep(-56.2f, -59.6f, x);
            float valleyUndul = 0.03f * Mathf.Sin(x * 0.17f) * Mathf.Cos(z * 0.21f) * Smoothstep(-58f, -52f, x);
            float roadCenterMask = Smoothstep(4.2f, 2.2f, Mathf.Abs(z + 0.5f));
            float targetValleyY = patioRaise + valleyUndul * (1f - roadCenterMask);

            // 在中央谷地上层三维雕凿石板覆盖区将底层Terrain适度下沉（连续主路与挡土墙前沿下沉0.22m，留有破损石隙的内院下沉0.068m），彻底根除远近视角下Terrain与三维石板底衬共面闪烁
            float upperMainRoadDepress = 0.22f
                * Smoothstep(-56.3f, -55.1f, x)
                * Smoothstep(15.3f, 14.1f, x)
                * Smoothstep(3.35f, 2.45f, Mathf.Abs(z + 0.55f));
            float upperRetainingBandDepress = 0.22f
                * Smoothstep(-56.4f, -55.3f, x)
                * Smoothstep(-7.9f, -8.8f, x)
                * Smoothstep(-6.95f, -7.70f, z)
                * Smoothstep(-11.5f, -10.8f, z);
            float upperCourtyardRecess = 0.068f
                * Smoothstep(-56.0f, -54.6f, x)
                * Smoothstep(15.0f, 13.5f, x)
                * Smoothstep(-11.4f, -10.2f, z)
                * Smoothstep(12.2f, 10.6f, z);
            float upperPavedRecess = Mathf.Max(upperCourtyardRecess, Mathf.Max(upperMainRoadDepress, upperRetainingBandDepress));
            targetValleyY -= upperPavedRecess * Smoothstep(-57.2f, -55.4f, x);

            // 区域A2下沉2.40m台地高度调制：全区已有实心三维暗缝底衬（-2.418m）与裂石板全覆盖，将底层Terrain压低至-2.82m（低于底衬40厘米），彻底消除三尖拱台地地面闪烁
            float inA2SpanX = Smoothstep(-56.8f, -55.4f, x) * Smoothstep(-8.2f, -9.2f, x);
            if (inA2SpanX > 0.001f)
            {
                bool inWestStair = (x >= -56.1f && x <= -49.2f);
                bool inEastStair = (x >= -15.3f && x <= -8.4f);
                if (inWestStair || inEastStair)
                {
                    float linDropT = Mathf.Clamp01((-7.85f - z) / 7.60f);
                    float stairWellRecess = 0.72f * Smoothstep(-7.55f, -8.45f, z) * Smoothstep(-16.45f, -15.35f, z);
                    float a2FloorY = -2.82f + 0.015f * Mathf.Sin(x * 0.31f + z * 0.27f);
                    targetValleyY = Mathf.Lerp(targetValleyY, a2FloorY, inA2SpanX * linDropT) - stairWellRecess * inA2SpanX;
                }
                else
                {
                    float dropT = Smoothstep(-10.9f, -11.6f, z);
                    float a2FloorY = -2.82f + 0.015f * Mathf.Sin(x * 0.31f + z * 0.27f);
                    targetValleyY = Mathf.Lerp(targetValleyY, a2FloorY, inA2SpanX * dropT);
                }
            }

            // 将单层Terrain南边缘严格内收至三维悬崖立面以内（在区域A2全3D石板覆盖区内收2.85m~4.10m深藏于高模SM_cliff山核内部，彻底杜绝图1石板下方露出垂直拉伸地形高度图切面！）
            float southTerrainInsetNear = Mathf.Lerp(0.25f, 2.85f, inA2SpanX);
            float southTerrainInsetFar = Mathf.Lerp(1.30f, 4.10f, inA2SpanX);
            float centralBasinMask = Smoothstep(-86f, -74f, x)
                                   * Smoothstep(36f, 26f, x)
                                   * Smoothstep(southCliffBrinkZ + southTerrainInsetNear, southCliffBrinkZ + southTerrainInsetFar, z)
                                   * Smoothstep(33.5f, 26.2f, z);
            h = Mathf.Max(h, -55f + (targetValleyY + 55f) * centralBasinMask);

            // 4. 中央北山脊 + 窄峡谷北壁 + C形悬崖路内侧实心大山 + 山巅广场西南自然松林山肩
            SignedDistanceToPolylineXZ(x, z, CCurvePolyline, out float dCCurve, out float signedLeftCCurve, out float yCCurve, out float arcCCurve);
            SignedDistanceToPolylineXZ(x, z, SCanyonPolyline, out float dSc, out float signedLeftSc, out float ySc, out _);

            // 中央谷地北侧Terrain实体前沿设于Z=29.2m（紧贴Z=27.4m实心背核后方，与前侧高模雕刻断崖顶缘无缝合拢！）
            float northButtress = 1.05f * ColumnarButtressWave(x * 0.145f + 0.6f);
            float gorgeFunnelT = Smoothstep(13.2f, 19.2f, x);
            float targetNorthBrinkZ = Mathf.Lerp(29.2f + northButtress, 7.85f + 0.20f * northButtress, gorgeFunnelT);

            float dxP = x - 52.0f;
            float dzP = z - 70.0f;
            float uP = -0.80f * dxP + 0.60f * dzP;
            float vP = 0.60f * dxP + 0.80f * dzP;

            float northCliffRise = Smoothstep(targetNorthBrinkZ - 1.15f, targetNorthBrinkZ + 1.45f, z);
            // 东侧窄峡谷至C形悬崖路半岛（X>22m）现已完全由360度水密闭合实心块状层理山体CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif构成，将底层单面Terrain收于X<=24m以内以彻底根除图3山顶悬空三角黑薄片！
            float northEastPeninsulaRetract = Smoothstep(24.5f, 17.5f, x);
            float northBackLimitZ = Mathf.Lerp(42.0f, 46.5f, Smoothstep(-35f, 25f, x));
            float northBackDrop = Smoothstep(northBackLimitZ + 2.2f, northBackLimitZ - 4.5f, z + Mathf.Max(0f, -x - 14f) * 0.26f);
            float mainNorthMassif = Smoothstep(-96f, -80f, x) * northEastPeninsulaRetract * northCliffRise * northBackDrop;
            float northPlateauY = 30.2f + 1.8f * Smoothstep(17f, 34f, z) + 0.85f * Mathf.Sin(x * 0.075f - z * 0.065f) + nFine;
            h = Mathf.Max(h, -55f + (northPlateauY + 55f) * mainNorthMassif);

            // C形贴山悬崖路中北段（uP>=-15m）内侧山顶青苔松林平缓延伸至3D立体石壁唇口后方1.1m（signedLeftCCurve>=4.45m），
            // 既消除上方8米高的裸露平滑陡坡，又避免石壁顶部留下宽阔裸灰岩石平顶台
            float horseshoeCliffV = EvaluateSummitHorseshoeCliffV(uP);
            float outerPineBrinkV = EvaluateSummitPineHillOuterCliffV(uP);
            float smoothCCurveClear = Mathf.Lerp(Smoothstep(4.25f, 5.35f, signedLeftCCurve), 1.0f, Smoothstep(-1.5f, 3.8f, uP));
            float cToShoulderBridge = Smoothstep(-16.5f, -8.5f, uP)
                                    * Smoothstep(20.0f, 8.0f, uP)
                                    * Smoothstep(outerPineBrinkV + 2.65f, outerPineBrinkV + 5.25f, vP)
                                    * Smoothstep(horseshoeCliffV + 0.15f, horseshoeCliffV - 1.15f, vP)
                                    * smoothCCurveClear;
            if (cToShoulderBridge > 0.005f)
            {
                float cRimTargetY = Mathf.Lerp(16.85f, SummitPlateauY + 11.46f, Smoothstep(-14.5f, -0.5f, uP)) + 0.18f * nRidge + nFine;
                h = Mathf.Max(h, -55f + (cRimTargetY + 55f) * cToShoulderBridge);
            }

            // 5. 东南侧整片高山体（窄峡谷南壁 + 三岔口东南山鼻 + S形山道东壁）现已完全由360度水密闭合实心块状层理大山体CoA_Cliff_UnifiedSoutheastGorgeAndSCanyonMassif构成：
            // 将底层单面Terrain严格内收于X=35..58, Z=-52..-18且压低至Y<=30.2m（低于33.2m实心岩冠3米），100%根除三岔口东南山鼻上方的单层悬空三角黑色地形薄片！
            float seMassifMask = Smoothstep(33.5f, 38.5f, x)
                               * Smoothstep(61.5f, 56.5f, x)
                               * Smoothstep(-15.5f, -20.5f, z)
                               * Smoothstep(-54.5f, -49.5f, z);
            float sePlateauY = 30.2f + 0.35f * nRidge + nFine;
            h = Mathf.Max(h, -55f + (sePlateauY + 55f) * seMassifMask);

            // 6. 东南至西南全线山脊现已完全由水密闭合三维块状层理山体CoA_Cliff_UnifiedSouthwestAndGolemMassif构成，取消底层unifiedSwRidgeMask高度图凸起以杜绝山顶薄片穿模！

            // 西侧出生平台南侧遗魂岩缝支路（移除过薄的saEastHill地形刀片墙，改为内收厚实暗岩台核并由外围高模雕刻岩块包覆成10米厚实岩岬！）
            DistanceToPolylineXZ(x, z, SouthSoulAlcovePolyline, out float dSa, out float ySa);
            float saThickBluffCore = Smoothstep(-66.2f, -63.5f, x)
                                   * Smoothstep(-57.2f, -60.2f, x)
                                   * Smoothstep(-11.8f, -15.2f, z)
                                   * Smoothstep(-27.8f, -23.5f, z)
                                   * Smoothstep(3.8f, 6.4f, dSa);
            if (saThickBluffCore > 0.01f)
            {
                h = Mathf.Max(h, -55f + (7.8f + 0.25f * nRidge + 55f) * saThickBluffCore);
            }
            float saCarve = Smoothstep(5.4f, 2.8f, dSa);
            h = Mathf.Lerp(h, ySa, saCarve);

            // 7. 石像竞技场（按视角3唯一标准扩建为20m×23m半圆临渊石坪：gCenter=(-9.5,-2.20,-76.5)，前进方向fwd=(-0.50,-0.866)，左侧临渊left=(+0.866,-0.50)）
            float dxG = x + 9.5f;
            float dzG = z + 76.5f;
            float uF = -0.50f * dxG - 0.8660254f * dzG;
            float lF = 0.8660254f * dxG - 0.50f * dzG;

            // 石像战场后山与右肩彻底取消裸露方形绿顶Terrain摩天柱（图2左）与1.3m薄片刀刃墙（图1中），100%改由RefinedBuilders中的六面封闭图4同款高凹凸块状层理山体构成！

            // 8. 区域C1北方山巅非矩形湿石岬角（前段顺C形路弧形崩塌岩湾渐变展宽消除直角，外缘向内微收1.5m彻底杜绝斜向Terrain网格三角锯齿穿出悬崖外唇！）
            float promCrag = 0.85f * ColumnarButtressWave(uP * 0.21f + 0.7f);
            EvaluateSummitPromontoryHalfWidths(uP, out float leftPromBrinkV, out float rightPromBrinkV);
            float promU = Smoothstep(-3.5f, 2.5f, uP) * Smoothstep(158.0f + promCrag, 151.5f, uP);
            float rightTuck = (uP < 42.5f) ? 2.45f : 0.35f;
            float promV = Smoothstep(leftPromBrinkV + 0.45f, leftPromBrinkV + 1.55f, vP)
                        * Smoothstep(rightPromBrinkV - rightTuck, rightPromBrinkV - (rightTuck + 1.35f), vP);
            float promMask = promU * promV;

            // 右侧（+vP侧，uP=48.5, vP=+14.6）半圆观景台地形内收于7.15m三维石雕圆鼓内部（distLookout<=6.5m），绝不超出圆鼓石壁
            float duLookout = uP - 48.5f;
            float dvLookout = vP - 14.6f;
            float distLookout = Mathf.Sqrt(duLookout * duLookout + dvLookout * dvLookout);
            float lookoutShelfMask = Smoothstep(6.55f, 5.15f, distLookout) * Smoothstep(8.0f, 10.5f, vP);

            float cathRaiseMask = Smoothstep(68.5f, 74.5f, uP) * Smoothstep(10.5f, 8.2f, Mathf.Abs(vP));
            float cathPlatformY = Mathf.Lerp(SummitPlateauY - 0.04f, SummitPlateauY + 1.78f, cathRaiseMask);
            float lookoutRecessT = Smoothstep(6.8f, 4.4f, distLookout) * Smoothstep(9.5f, 11.8f, vP);
            float targetPromY = Mathf.Lerp(cathPlatformY, SummitPlateauY - 1.34f, lookoutRecessT);

            if (promMask > 0.01f)
            {
                h = Mathf.Max(h, -55f + (targetPromY + 55f) * promMask);
            }
            if (lookoutShelfMask > 0.01f)
            {
                h = Mathf.Max(h, -55f + ((SummitPlateauY - 1.32f) + 55f) * lookoutShelfMask);
            }

            // 概念图B1核心：深色青苔冷杉林高原前侧直接延伸至马蹄形层状板岩崖唇（horseshoeCliffV+0.15m，潜入崖唇顶边上方彻底消除任何银灰岩石过渡条带！），外侧严格内收于三维块状层理外崖以内！
            float leftShoulderMask = Smoothstep(-14.5f, -5.5f, uP)
                                   * Smoothstep(65.8f, 60.2f, uP)
                                   * Smoothstep(outerPineBrinkV + 2.65f, outerPineBrinkV + 5.35f, vP)
                                   * Smoothstep(horseshoeCliffV + 0.15f, horseshoeCliffV - 1.15f, vP)
                                   * smoothCCurveClear;
            if (leftShoulderMask > 0.01f)
            {
                // 平缓松林草顶坡度（<=14度），确保可见林地顶面全部呈现深绿苔草皮，杜绝陡坡裸露平滑黑灰地形面
                float innerDome = Smoothstep(horseshoeCliffV - 2.5f, horseshoeCliffV - 16.5f, vP)
                                * Smoothstep(outerPineBrinkV + 3.5f, outerPineBrinkV + 14.5f, vP)
                                * Smoothstep(-2.0f, 9.0f, uP);
                float shoulderY = SummitPlateauY + 11.48f + 2.35f * innerDome + 0.30f * nRidge + nFine;
                h = Mathf.Max(h, -55f + (shoulderY + 55f) * leftShoulderMask);
            }

            float promCore = Smoothstep(0.0f, 3.2f, uP)
                           * Smoothstep(155.0f, 150.5f, uP)
                           * Smoothstep(leftPromBrinkV + 1.15f, leftPromBrinkV + 2.45f, vP)
                           * Smoothstep(rightPromBrinkV - (rightTuck + 0.45f), rightPromBrinkV - (rightTuck + 1.85f), vP);
            h = Mathf.Lerp(h, targetPromY, promCore);

            // 9. 按S形山道变体A挖通并托底双壁峡谷：两侧有高山合围处（Z>=-52.5m或西侧靠山侧）将托底延伸至山壁基座内部，东南临渊敞口处（Z<-51.5m东侧）严格内收于三维泥床与层岩悬崖裙边以内（<=2.35m），且在石像圆台边界前平滑收止，彻底根除高度图垂直拉伸条纹与压盖石像放射石板问题
            float golemRx = lF > 0f ? 9.65f : 8.35f;
            float golemRz = uF > 0f ? 11.55f : 10.85f;
            float golemEllipRatio = Mathf.Sqrt((lF * lF) / (golemRx * golemRx) + (uF * uF) / (golemRz * golemRz));
            float notInGolemCourt = Smoothstep(0.92f, 1.08f, golemEllipRatio);

            if (dSc < 15.0f)
            {
                float eastAbyssT = (signedLeftSc > 0f)
                    ? (Smoothstep(-50.8f, -54.5f, z) * Smoothstep(0.0f, 1.4f, signedLeftSc))
                    : 0f;
                float suppInner = Mathf.Lerp(10.4f, 1.55f, eastAbyssT);
                float suppOuter = Mathf.Lerp(14.6f, 2.45f, eastAbyssT);
                float carveInner = Mathf.Lerp(9.2f, 1.50f, eastAbyssT);
                float carveOuter = Mathf.Lerp(12.0f, 2.35f, eastAbyssT);
                float targetScBedY = Mathf.Lerp(ySc - 0.14f, ySc - 0.36f, eastAbyssT);

                float scSupp = Smoothstep(suppOuter, suppInner, dSc) * Mathf.Lerp(notInGolemCourt, 1f, Smoothstep(0.5f, -2.5f, lF));
                h = Mathf.Max(h, -55f + (targetScBedY + 55f) * scSupp);
                float scCarve = Smoothstep(carveOuter, carveInner, dSc) * notInGolemCourt;
                h = Mathf.Lerp(h, targetScBedY, scCarve);
            }

            // 石像半圆临渊石坪地形托底严格按椭圆内缩至三维石裙内部（ellipRatio<=0.94且高程<=-2.85m），彻底杜绝矩形地形角伸出圆台外悬崖造成拉伸条纹或盖住放射石砖
            float gaEllipSupp = Smoothstep(0.95f, 0.82f, golemEllipRatio);
            if (gaEllipSupp > 0.01f)
            {
                h = Mathf.Max(h, -55f + (-2.88f + 55f) * gaEllipSupp);
            }
            float gaEllipFlat = Smoothstep(1.04f, 0.90f, golemEllipRatio) * Smoothstep(-8.0f, -6.2f, lF);
            if (gaEllipFlat > 0.01f)
            {
                h = Mathf.Lerp(h, Mathf.Min(h, -2.88f), gaEllipFlat);
            }

            // 窄峡谷与C形贴山悬崖路连续实心托底（路面三维石板底座下沉0.16m，彻底避免光滑地形穿出石缝或泥水洼！）
            if (x <= 53.5f && z < 8.5f)
            {
                float gorgeSupport = Smoothstep(54.5f, 49.5f, x) * Smoothstep(8.2f, 4.2f, dCCurve);
                if (gorgeSupport > 0.01f)
                {
                    h = Mathf.Max(h, -55f + (yCCurve + 55f) * gorgeSupport);
                }
                float gorgeCarve = Smoothstep(53.5f, 48.0f, x) * Smoothstep(4.75f, 2.40f, dCCurve);
                h = Mathf.Lerp(h, yCCurve, gorgeCarve);
            }
            if (x >= 47.0f && dCCurve < 14.0f && uP < 3.5f)
            {
                float cEndFade = Smoothstep(3.5f, 0.5f, uP) * Smoothstep(14.0f, 8.5f, dCCurve);
                float outerCrag = 0.45f * ColumnarButtressWave(arcCCurve * 28.0f + 1.3f);
                // C形路已有全宽自带MeshCollider的三维古石板桥体（外伸至-2.62..-4.17m），将底层Terrain高度图断崖内收至-0.65m，彻底杜绝光滑地形斜坡越过SM_cliff雕刻深渊岩柱外露！
                float outerBrink = -0.65f - 0.15f * outerCrag;

                // 内侧直接连入实心高山（不再切割内侧深渊缺口！），仅将道路带宽[-2.4m, +3.1m]压平至石板层下方-0.22m
                float benchSupport = Smoothstep(outerBrink - 0.35f, outerBrink + 0.65f, signedLeftCCurve)
                                   * Smoothstep(5.5f, 3.2f, signedLeftCCurve)
                                   * cEndFade;
                if (benchSupport > 0.01f)
                {
                    h = Mathf.Max(h, -55f + ((yCCurve - 0.22f) + 55f) * benchSupport);
                }

                float roadBand = Smoothstep(outerBrink - 0.25f, outerBrink + 0.45f, signedLeftCCurve)
                               * Smoothstep(3.65f, 2.55f, signedLeftCCurve)
                               * Smoothstep(5.2f, 3.2f, dCCurve)
                               * Smoothstep(3.2f, 0.2f, uP)
                               * Smoothstep(47.0f, 50.5f, x);
                h = Mathf.Lerp(h, yCCurve - 0.22f, roadBand);
            }

            return h;
        }

        /// <summary>
        /// 计算山巅B1冷杉林高地外侧（西南至西北临渊背山面）的连续弧形悬崖前沿vP坐标，供地形内收边界与全高度三维块状层理外崖共用，彻底消除图1上半部裸露光滑地形山壁。
        /// </summary>
        private static float EvaluateSummitPineHillOuterCliffV(float uP)
        {
            float crag = 0.95f * ColumnarButtressWave(uP * 0.17f + 1.4f);
            if (uP <= 30.0f)
            {
                float t = Smoothstep(-25.0f, 30.0f, uP);
                return Mathf.Lerp(-33.5f, -53.8f, Mathf.Sin(t * Mathf.PI * 0.5f)) + crag;
            }
            float tNorth = Smoothstep(30.0f, 64.5f, uP);
            return Mathf.Lerp(-53.8f, -19.2f, tNorth * tNorth) + crag * (1f - tNorth * 0.5f);
        }

        /// <summary>
        /// 计算山巅圆广场精修版B1概念图的统一连续马蹄形山崖前沿vP坐标（自C形悬崖路出口vP=-3.35m连续包绕左入口山咀、以uP=33.5m为对称轴饱满半圆形深凹环抱B1双层祭祀台至vP=-29.4m，在uP=54.8m收拢右侧山咀后再贴合北教堂左钟塔外后壁vP=-18.2m，全程零内侧空洞、零右侧天光断口！）。
        /// </summary>
        private static float EvaluateSummitHorseshoeCliffV(float uP)
        {
            if (uP <= 3.6f)
            {
                return -3.35f;
            }
            if (uP < 12.2f)
            {
                float t = Smoothstep(3.6f, 12.2f, uP);
                return Mathf.Lerp(-3.35f, -14.6f, t);
            }
            if (uP <= 54.8f)
            {
                float norm = Mathf.Clamp01((uP - 12.2f) / (54.8f - 12.2f));
                float uBowl = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(norm * Mathf.PI)), 0.76f);
                return -14.6f - 14.8f * uBowl;
            }
            float tTower = Smoothstep(54.8f, 75.5f, uP);
            return Mathf.Lerp(-14.6f, -18.2f, tTower);
        }

        /// <summary>计算中央谷地与区域A2下沉浅水石台地南缘的嶙峋岩岬唇口Z坐标，供地形内缩边界与南渊三维层岩绝壁共用。</summary>
        private static float EvaluateCentralSouthBrinkZ(float x)
        {
            float rimCrag = 1.75f * ColumnarButtressWave(x * 0.16f + 1.2f)
                          + 0.95f * Mathf.Sin(x * 0.35f + 0.5f)
                          + 0.45f * Mathf.Cos(x * 0.71f - 0.3f);
            // 向西一气贯通包裹南侧遗魂支路外缘（X=-73.5..-6.2），使三维雕刻南崖完整托住整个西南岬角，彻底根除薄壳弧形墙！
            float southPromontorySpan = Smoothstep(-73.8f, -69.5f, x) * Smoothstep(-6.2f, -9.6f, x);
            return Mathf.Lerp(-16.2f, -29.2f, southPromontorySpan) + rimCrag;
        }

        /// <summary>计算区域C1山巅主教堂前庭岬角在局部uP坐标处的左右非矩形参差岩湾半宽（方案2：入口弧形崩塌岩湾渐变展宽消除长方形直角，左上方拓展承托B1祭祀副台）。</summary>
        private static void EvaluateSummitPromontoryHalfWidths(float uP, out float leftNegBrinkV, out float rightPosBrinkV)
        {
            float waveR = 1.65f * ColumnarButtressWave(uP * 0.16f + 0.7f) + 0.95f * Mathf.Sin(uP * 0.23f + 0.4f);
            float waveL = 1.45f * ColumnarButtressWave(uP * 0.18f + 2.1f) + 0.85f * Mathf.Cos(uP * 0.21f - 0.5f);

            // 方案2：自C形悬崖路出口（uP=0，窄道半宽3.2m）经内凹崩塌岩湾有机展宽至24m同心圆广场（uP=22..44），彻底消除标准长方形切角！
            float entryFlareR = Smoothstep(1.5f, 21.5f, uP);
            float collapsedBayScoop = -2.85f * Smoothstep(4.0f, 12.5f, uP) * Smoothstep(23.5f, 13.5f, uP);
            float foreRight = Mathf.Lerp(3.35f, 15.2f, entryFlareR) + collapsedBayScoop + waveR * entryFlareR
                            + 1.8f * Smoothstep(21f, 33f, uP) * Smoothstep(46f, 34f, uP);

            // 左上方（-vP侧）：严格贴合EvaluateSummitHorseshoeCliffV马蹄形山崖轮廓，并在B1右翼与北教堂左前角交界（uP=53..75）外扩至-19.6m扎实托底，彻底封死图3地面空隙！
            float foreLeft = EvaluateSummitHorseshoeCliffV(Mathf.Max(0f, uP)) - 0.85f
                           - 2.15f * Smoothstep(52.0f, 56.5f, uP) * Smoothstep(78.0f, 73.0f, uP);

            float cathBodyT = Smoothstep(68.0f, 74.5f, uP);
            rightPosBrinkV = Mathf.Lerp(foreRight, 26.2f + 0.45f * waveR, cathBodyT);
            leftNegBrinkV = Mathf.Lerp(foreLeft, -26.4f - 0.45f * waveL, cathBodyT);
        }

        /// <summary>生成或更新1025分辨率主地形网格、地下墓门精确窄孔、绑定三平面防拉伸地形材质以及高处松林3D荒草细节。</summary>
        private static Terrain BuildOrUpdateMainTerrain(Scene scene)
        {
            Directory.CreateDirectory("Assets/Art/Environment/Cemetery_Of_Ash");
            Directory.CreateDirectory(GeneratedMatDir);

            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainAssetPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, TerrainAssetPath);
            }

            const int hmRes = 513;
            td.heightmapResolution = hmRes;
            td.size = new Vector3(TerrainSizeX, TerrainSizeY, TerrainSizeZ);

            float[,] heights = new float[hmRes, hmRes];
            for (int iz = 0; iz < hmRes; iz++)
            {
                float wz = TerrainOriginZ + (iz / (float)(hmRes - 1)) * TerrainSizeZ;
                for (int ix = 0; ix < hmRes; ix++)
                {
                    float wx = TerrainOriginX + (ix / (float)(hmRes - 1)) * TerrainSizeX;
                    float wy = EvaluateWorldHeight(wx, wz);
                    heights[iz, ix] = Mathf.Clamp01((wy - TerrainOriginY) / TerrainSizeY);
                }
            }
            td.SetHeights(0, 0, heights);

            // 仅在地下石阶窄道正上方（X: -89.8..-70.6, Z: -2.25..+1.25）开启精确窄孔，配合上方22m厚门顶封闭山岩帽完全消除墓门上方缺口
            int holeRes = hmRes - 1;
            bool[,] holes = new bool[holeRes, holeRes];
            for (int hz = 0; hz < holeRes; hz++)
            {
                float wz = TerrainOriginZ + ((hz + 0.5f) / holeRes) * TerrainSizeZ;
                for (int hx = 0; hx < holeRes; hx++)
                {
                    float wx = TerrainOriginX + ((hx + 0.5f) / holeRes) * TerrainSizeX;
                    // 完整覆盖地下阶梯与墓门内腔宽度（X: -91.5..-70.45, Z: -3.35..+2.35），彻底杜绝西山原草地斜坡穿入地下墓道或门洞尖拱！
                    bool isCryptMouth = (wx >= -91.5f && wx <= -70.45f && wz >= -3.35f && wz <= 2.35f);
                    holes[hz, hx] = !isCryptMouth;
                }
            }
            td.SetHoles(0, 0, holes);

            TerrainLayer[] layers = GetOrCreateCustomTerrainLayers();
            const int alphaRes = 256;
            td.terrainLayers = layers;
            td.alphamapResolution = alphaRes;
            float[,,] alpha = new float[alphaRes, alphaRes, layers.Length];

            for (int az = 0; az < alphaRes; az++)
            {
                float wz = TerrainOriginZ + ((az + 0.5f) / alphaRes) * TerrainSizeZ;
                for (int ax = 0; ax < alphaRes; ax++)
                {
                    float wx = TerrainOriginX + ((ax + 0.5f) / alphaRes) * TerrainSizeX;
                    float wy = EvaluateWorldHeight(wx, wz);
                    float dhdx = (EvaluateWorldHeight(wx + 0.8f, wz) - EvaluateWorldHeight(wx - 0.8f, wz)) / 1.6f;
                    float dhdz = (EvaluateWorldHeight(wx, wz + 0.8f) - EvaluateWorldHeight(wx, wz - 0.8f)) / 1.6f;
                    Vector3 nrm = new Vector3(-dhdx, 1f, -dhdz).normalized;

                    float wSlope = Smoothstep(0.78f, 0.48f, nrm.y);
                    DistanceToPolylineXZ(wx, wz, SCanyonPolyline, out float dSc, out _);
                    DistanceToPolylineXZ(wx, wz, CCurvePolyline, out float dCc, out _);
                    float dMainRoad = (wx >= -74f && wx <= 48f) ? Mathf.Abs(wz + 0.5f) : 99f;

                    float dxP = wx - 52f;
                    float dzP = wz - 70f;
                    float uP = -0.80f * dxP + 0.60f * dzP;
                    float vP = 0.60f * dxP + 0.80f * dzP;
                    float dUpperRoad = (uP >= -2f && uP <= 70f) ? Mathf.Abs(vP) : 99f;

                    float minRoadDist = Mathf.Min(Mathf.Min(dMainRoad, dSc * 0.38f), Mathf.Min(dCc * 0.50f, dUpperRoad));
                    float wRoad = Smoothstep(3.4f, 1.9f, minRoadDist) * (1f - wSlope);

                    // 浅水石地全局覆盖（彻底移除废墟谷地、山巅圆广场+B1祭祀副台、C形路崖口、S形石像峡谷及石像战斗场地的绿草坪与黄泥）：
                    float valleyWetSlateMask = Smoothstep(-74.0f, -70.5f, wx)
                                             * Smoothstep(52.5f, 48.0f, wx)
                                             * Smoothstep(-32.0f, -29.0f, wz)
                                             * Smoothstep(28.5f, 25.5f, wz)
                                             * Smoothstep(10.5f, 7.2f, wy);
                    float summitWetSlateMask = Smoothstep(-5.0f, -1.5f, uP)
                                             * Smoothstep(162.5f, 157.0f, uP)
                                             * Smoothstep(-26.5f, -23.0f, vP)
                                             * Smoothstep(24.5f, 21.5f, vP)
                                             * Smoothstep(SummitPlateauY + 4.4f, SummitPlateauY + 2.4f, wy);

                    float dxG = wx + 9.5f;
                    float dzG = wz + 76.5f;
                    float uF = -0.50f * dxG - 0.8660254f * dzG;
                    float lF = 0.8660254f * dxG - 0.50f * dzG;
                    float golemWetSlateMask = Smoothstep(-24.0f, -16.0f, uF)
                                            * Smoothstep(17.5f, 13.5f, uF)
                                            * Smoothstep(-13.0f, -9.5f, lF)
                                            * Smoothstep(13.0f, 9.5f, lF)
                                            * Smoothstep(4.5f, 1.8f, wy);
                    wRoad = Mathf.Max(wRoad, Mathf.Max(valleyWetSlateMask, Mathf.Max(summitWetSlateMask, golemWetSlateMask)) * (1f - wSlope));

                    DistanceToPolylineXZ(wx, wz, SouthSoulAlcovePolyline, out float dSa, out _);
                    float wDirt = Smoothstep(3.8f, 1.6f, dSa) * (1f - wSlope) * (1f - golemWetSlateMask);

                    float rem = Mathf.Max(0f, 1f - wRoad - wDirt);
                    float forestPatch = 0.5f + 0.5f * Mathf.Sin(wx * 0.11f + wz * 0.09f) * Mathf.Cos(wx * 0.06f - wz * 0.07f);
                    float wGrass0 = rem * (0.48f + 0.34f * forestPatch);
                    float wGrass1 = rem * (0.52f - 0.34f * forestPatch);

                    float sum = Mathf.Max(1e-5f, wGrass0 + wGrass1 + wDirt + wRoad);
                    wGrass0 /= sum;
                    wGrass1 /= sum;
                    wDirt /= sum;
                    wRoad /= sum;

                    alpha[az, ax, 0] = wGrass0 * (1f - wSlope);
                    alpha[az, ax, 1] = wGrass1 * (1f - wSlope);
                    alpha[az, ax, 2] = wDirt * (1f - wSlope);
                    alpha[az, ax, 3] = wRoad * (1f - wSlope) + wSlope;
                }
            }

            td.SetAlphamaps(0, 0, alpha);
            PopulateTerrainGrassDetails(td, alpha, alphaRes);

            Material triplanarTerrainMat = GetOrCreateStandardUrpTerrainMaterial();
            EditorUtility.SetDirty(td);

            GameObject terrainGo = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "灰烬墓地_山岳台地主地形")
                {
                    terrainGo = root;
                    break;
                }
            }

            if (terrainGo == null)
            {
                terrainGo = Terrain.CreateTerrainGameObject(td);
                terrainGo.name = "灰烬墓地_山岳台地主地形";
                SceneManager.MoveGameObjectToScene(terrainGo, scene);
            }

            terrainGo.transform.position = new Vector3(TerrainOriginX, TerrainOriginY, TerrainOriginZ);
            terrainGo.transform.rotation = Quaternion.identity;
            terrainGo.transform.localScale = Vector3.one;

            Terrain ter = terrainGo.GetComponent<Terrain>();
            ter.terrainData = td;
            ter.drawInstanced = false;
            if (triplanarTerrainMat != null)
            {
                ter.materialTemplate = triplanarTerrainMat;
            }
            // 将basemapDistance提升至2000m（大于相机远裁剪面1600m），使远近全部山体侧面100%走三平面层岩着色，零拉伸！
            ter.basemapDistance = 2000f;
            ter.heightmapPixelError = 2f;
            ter.detailObjectDistance = 200f;
            ter.detailObjectDensity = 0.92f;
            ter.shadowCastingMode = ShadowCastingMode.On;

            TerrainCollider tc = terrainGo.GetComponent<TerrainCollider>();
            if (tc == null)
            {
                tc = terrainGo.AddComponent<TerrainCollider>();
            }
            tc.terrainData = td;

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0)
            {
                terrainGo.layer = groundLayer;
            }

            return ter;
        }

        /// <summary>从缓存或AssetDatabase加载指定路径的预制体资源。</summary>
        private static GameObject LoadPrefab(string assetPath)
        {
            if (PrefabCache.TryGetValue(assetPath, out GameObject cached) && cached != null)
            {
                return cached;
            }
            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (loaded != null)
            {
                PrefabCache[assetPath] = loaded;
            }
            else
            {
                Debug.LogWarning("[CemeteryOfAshFullRouteBuilder] 未找到预制体: " + assetPath);
            }
            return loaded;
        }

        /// <summary>计算物体下所有网格渲染器的世界包围盒，忽略粒子渲染器以保证建筑与山石精确定位。</summary>
        private static bool TryComputeMeshWorldBounds(GameObject go, out Bounds bounds)
        {
            MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            bounds = default(Bounds);
            bool initialized = false;
            foreach (MeshRenderer mr in renderers)
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (!initialized)
                {
                    bounds = mr.bounds;
                    initialized = true;
                }
                else
                {
                    bounds.Encapsulate(mr.bounds);
                }
            }
            return initialized;
        }

        /// <summary>将误带金属反射的石壁/石板以及暖褐岩石统一替换为冷灰层岩或非金属石材，并为静态构件补齐MeshCollider。</summary>
        private static void EnsureMaterialsAndCollider(GameObject instance, bool ensureCollider)
        {
            Shader fallbackLit = Shader.Find("Universal Render Pipeline/Lit");
            MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                Material[] mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null)
                    {
                        continue;
                    }
                    if ((m.shader == null || m.shader.name == "Hidden/InternalErrorShader") && fallbackLit != null)
                    {
                        m.shader = fallbackLit;
                        EditorUtility.SetDirty(m);
                    }
                    Material sanitized = GetSanitizedNonMetallicStoneMaterial(m);
                    if (sanitized != m)
                    {
                        mats[i] = sanitized;
                        changed = true;
                    }
                }
                if (changed)
                {
                    mr.sharedMaterials = mats;
                }
            }

            ParticleSystemRenderer[] particleRenderers = instance.GetComponentsInChildren<ParticleSystemRenderer>(true);
            foreach (ParticleSystemRenderer psr in particleRenderers)
            {
                Material[] pMats = psr.sharedMaterials;
                if (pMats != null && pMats.Length > 1 && pMats[0] != null && pMats[1] == null)
                {
                    psr.sharedMaterials = new[] { pMats[0] };
                }
            }

            Light[] propLights = instance.GetComponentsInChildren<Light>(true);
            foreach (Light pl in propLights)
            {
                pl.shadows = LightShadows.None;
            }

            if (!ensureCollider || instance.GetComponentInChildren<Collider>(true) != null)
            {
                return;
            }

            LODGroup lod = instance.GetComponentInChildren<LODGroup>();
            if (lod != null)
            {
                LOD[] lods = lod.GetLODs();
                if (lods.Length > 0 && lods[0].renderers != null)
                {
                    foreach (Renderer r in lods[0].renderers)
                    {
                        if (r != null)
                        {
                            Collider2D col2d = r.GetComponent<Collider2D>();
                            if (col2d != null)
                            {
                                UnityEngine.Object.DestroyImmediate(col2d);
                            }
                            MeshFilter mf = r.GetComponent<MeshFilter>();
                            if (mf != null && mf.sharedMesh != null && r.GetComponent<Collider>() == null)
                            {
                                MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
                                if (mc != null)
                                {
                                    mc.sharedMesh = mf.sharedMesh;
                                }
                            }
                        }
                    }
                    return;
                }
            }

            MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(false);
            foreach (MeshFilter mf in filters)
            {
                Collider2D col2d = mf.GetComponent<Collider2D>();
                if (col2d != null)
                {
                    UnityEngine.Object.DestroyImmediate(col2d);
                }
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                {
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    if (mc != null)
                    {
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }
        }

        /// <summary>按实际世界网格包围盒底面中心摆放预制体实例，同时保留预制体自带的Z-up根轴转换旋转。</summary>
        private static GameObject PlaceAlignedPrefab(
            string assetPath,
            Transform parent,
            Vector3 targetBottomCenter,
            Quaternion rotation,
            Vector3 scale,
            float sinkY = 0.12f,
            bool ensureCollider = true,
            string overrideName = null)
        {
            GameObject prefab = LoadPrefab(assetPath);
            if (prefab == null)
            {
                return null;
            }

            Quaternion baseLocalRot = prefab.transform.localRotation;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (!string.IsNullOrEmpty(overrideName))
            {
                inst.name = overrideName;
            }
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = rotation * baseLocalRot;
            inst.transform.localScale = scale;

            if (TryComputeMeshWorldBounds(inst, out Bounds b))
            {
                inst.transform.position += new Vector3(
                    targetBottomCenter.x - b.center.x,
                    (targetBottomCenter.y - sinkY) - b.min.y,
                    targetBottomCenter.z - b.center.z);
            }
            else
            {
                inst.transform.position = targetBottomCenter - new Vector3(0f, sinkY, 0f);
            }

            EnsureMaterialsAndCollider(inst, ensureCollider);
            return inst;
        }

        /// <summary>实测预制体在默认缩放下的世界网格高度，并按精确目标米制高度等比例缩放摆放，消除FBX英寸单位换算导致的石柱矮化。</summary>
        private static GameObject PlacePrefabScaledToHeight(
            string assetPath,
            Transform parent,
            Vector3 targetBottomCenter,
            Quaternion rotation,
            float targetHeightMeters,
            float widthMultiplier = 1.0f,
            float sinkY = 0.10f,
            bool ensureCollider = true,
            string overrideName = null)
        {
            GameObject inst = PlaceAlignedPrefab(assetPath, parent, targetBottomCenter, rotation, Vector3.one, 0f, ensureCollider, overrideName);
            if (inst == null)
            {
                return null;
            }

            if (TryComputeMeshWorldBounds(inst, out Bounds unitBounds) && unitBounds.size.y > 0.05f)
            {
                float ratio = targetHeightMeters / unitBounds.size.y;
                // 注意部分FBX预制体含-90度X轴旋转，此时世界Y高度对应本地Z轴或Y轴，统一按等比基准再微调水平粗细最安全
                Quaternion savedRot = inst.transform.rotation;
                inst.transform.rotation = PrefabUtility.GetCorrespondingObjectFromSource(inst)?.transform.localRotation ?? savedRot;
                bool zUpPrefab = Mathf.Abs(Mathf.Abs(inst.transform.eulerAngles.x) - 270f) < 15f || Mathf.Abs(Mathf.Abs(inst.transform.eulerAngles.x) - 90f) < 15f;
                inst.transform.rotation = savedRot;

                inst.transform.localScale = zUpPrefab
                    ? new Vector3(ratio * widthMultiplier, ratio * widthMultiplier, ratio)
                    : new Vector3(ratio * widthMultiplier, ratio, ratio * widthMultiplier);

                if (TryComputeMeshWorldBounds(inst, out Bounds b))
                {
                    inst.transform.position += new Vector3(
                        targetBottomCenter.x - b.center.x,
                        (targetBottomCenter.y - sinkY) - b.min.y,
                        targetBottomCenter.z - b.center.z);
                }
            }
            return inst;
        }

        /// <summary>自动识别墙体模块的长边水平轴并旋转对齐到指定墙线方向，再按底面中心严丝合缝落盘。</summary>
        private static GameObject PlaceWallSegment(
            string assetPath,
            Transform parent,
            Vector3 targetBottomCenter,
            Vector3 wallForwardXZ,
            Vector3 scale,
            float sinkY = 0.16f,
            bool flipThicknessSide = false,
            string overrideName = null)
        {
            GameObject prefab = LoadPrefab(assetPath);
            if (prefab == null)
            {
                return null;
            }

            Quaternion baseLocalRot = prefab.transform.localRotation;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (!string.IsNullOrEmpty(overrideName))
            {
                inst.name = overrideName;
            }
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = baseLocalRot;
            inst.transform.localScale = scale;

            Vector3 dir3D = wallForwardXZ;
            if (flipThicknessSide)
            {
                dir3D = -dir3D;
            }
            Vector3 dirXZ = new Vector3(dir3D.x, 0f, dir3D.z);
            if (dirXZ.sqrMagnitude < 1e-6f)
            {
                dirXZ = Vector3.forward;
                dir3D = Vector3.forward;
            }
            float horizMag = dirXZ.magnitude;
            float pitchDeg = -Mathf.Atan2(dir3D.y, horizMag) * Mathf.Rad2Deg;
            dirXZ /= horizMag;

            Quaternion rot = Quaternion.LookRotation(dirXZ, Vector3.up) * Quaternion.Euler(pitchDeg, 0f, 0f);
            if (TryComputeMeshWorldBounds(inst, out Bounds unrotBounds))
            {
                if (unrotBounds.size.x > unrotBounds.size.z * 1.18f)
                {
                    rot *= Quaternion.Euler(0f, 90f, 0f);
                }
            }

            inst.transform.rotation = rot * baseLocalRot;
            if (TryComputeMeshWorldBounds(inst, out Bounds b))
            {
                inst.transform.position += new Vector3(
                    targetBottomCenter.x - b.center.x,
                    (targetBottomCenter.y - sinkY) - b.min.y,
                    targetBottomCenter.z - b.center.z);
            }
            else
            {
                inst.transform.position = targetBottomCenter - new Vector3(0f, sinkY, 0f);
            }

            EnsureMaterialsAndCollider(inst, true);
            return inst;
        }
    }
}
