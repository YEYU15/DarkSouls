using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责《灰烬墓地》三大核心区域（山巅双层祭祀台圆广场、石像双圈湿裂石板战斗场地、C形贴山悬崖路）的高精度1:1三维网格与竖向棱柱山岩构建分部类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>湿润深炭灰三维雕凿碎裂古石板材质缓存引用。</summary>
        private static Material s_ChiseledWetSlateSlabMat;

        /// <summary>广场同心圆与主通道偏亮冷银灰雕凿石砖材质缓存引用。</summary>
        private static Material s_ChiseledSilverPlazaSlabMat;

        /// <summary>石板缝隙底部深暗潮湿泥浆底座材质缓存引用。</summary>
        private static Material s_DarkCreviceMortarMat;

        /// <summary>悬挑岩眉与峭壁垂挂枯树根专用的深炭褐哑光枯树皮材质缓存引用。</summary>
        private static Material s_DarkGnarledRootBarkMat;

        /// <summary>B1三尖拱哥特祭坛壁内凹盲龛专用的深冷炭灰条石背壁材质缓存引用。</summary>
        private static Material s_RecessedDarkAshlarNicheMat;

        /// <summary>B1祭祀台面不规则风化冷灰碎石板专用材质缓存引用。</summary>
        private static Material s_SanctuaryWeatheredSlabMat;

        /// <summary>B1三尖拱哥特祭坛外框雕花石券与玫瑰花窗专用的浅暖灰风化条石材质缓存引用。</summary>
        private static Material s_WeatheredPaleGothicStoneMat;

        /// <summary>C形贴山悬崖路石板间隙与积水浅槽专用的潮湿冷褐灰泥土砂砾地面材质缓存引用。</summary>
        private static Material s_CCurveWetMudGroundMat;

        /// <summary>C形贴山悬崖路外侧崖口断续干砌风化浅冷灰带微苔残垣块石材质缓存引用。</summary>
        private static Material s_CCurveDryStoneParapetMat;

        /// <summary>按Mesh缓存均匀抽样加轴向极值的紧凑表面顶点集，供斜向石壁高精度计算真实立面投影边界。</summary>
        private static readonly Dictionary<Mesh, Vector3[]> s_CompactMeshVertsCache = new Dictionary<Mesh, Vector3[]>();

        /// <summary>清空本分部类的材质静态缓存，供每次完整场景重建开头调用。</summary>
        private static void ResetRefinedZoneMaterialCaches()
        {
            s_ChiseledWetSlateSlabMat = null;
            s_ChiseledSilverPlazaSlabMat = null;
            s_DarkCreviceMortarMat = null;
            s_DarkGnarledRootBarkMat = null;
            s_RecessedDarkAshlarNicheMat = null;
            s_SanctuaryWeatheredSlabMat = null;
            s_WeatheredPaleGothicStoneMat = null;
            s_CCurveWetMudGroundMat = null;
            s_CCurveDryStoneParapetMat = null;
            s_CompactMeshVertsCache.Clear();
        }

        /// <summary>
        /// 计算任意旋转角度的岩石预制体实例在指定水平法线方向dirXZ上的真实最前沿表面投影与世界Y极值，彻底消除世界AABB在斜向山壁上的1.41倍虚胖后退误差。
        /// </summary>
        private static bool TryComputeExactDirectionalExtremes(GameObject root, Vector3 dirXZ, out float maxProjXZ, out float maxY, out float minY)
        {
            maxProjXZ = float.MinValue;
            maxY = float.MinValue;
            minY = float.MaxValue;
            if (root == null)
            {
                return false;
            }

            Vector2 n = new Vector2(dirXZ.x, dirXZ.z);
            if (n.sqrMagnitude < 1e-6f)
            {
                n = Vector2.up;
            }
            n.Normalize();

            bool any = false;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf != null ? mf.sharedMesh : null;
                if (m == null)
                {
                    continue;
                }
                if (!s_CompactMeshVertsCache.TryGetValue(m, out Vector3[] samples))
                {
                    Vector3[] raw = m.vertices;
                    if (raw == null || raw.Length == 0)
                    {
                        continue;
                    }
                    int stride = Mathf.Max(1, raw.Length / 320);
                    var list = new List<Vector3>(340);
                    int minXi = 0, maxXi = 0, minYi = 0, maxYi = 0, minZi = 0, maxZi = 0;
                    for (int i = 0; i < raw.Length; i++)
                    {
                        Vector3 v = raw[i];
                        if (i % stride == 0)
                        {
                            list.Add(v);
                        }
                        if (v.x < raw[minXi].x) minXi = i;
                        if (v.x > raw[maxXi].x) maxXi = i;
                        if (v.y < raw[minYi].y) minYi = i;
                        if (v.y > raw[maxYi].y) maxYi = i;
                        if (v.z < raw[minZi].z) minZi = i;
                        if (v.z > raw[maxZi].z) maxZi = i;
                    }
                    list.Add(raw[minXi]);
                    list.Add(raw[maxXi]);
                    list.Add(raw[minYi]);
                    list.Add(raw[maxYi]);
                    list.Add(raw[minZi]);
                    list.Add(raw[maxZi]);
                    samples = list.ToArray();
                    s_CompactMeshVertsCache[m] = samples;
                }

                Transform tr = mf.transform;
                for (int s = 0; s < samples.Length; s++)
                {
                    Vector3 wp = tr.TransformPoint(samples[s]);
                    float p = wp.x * n.x + wp.z * n.y;
                    if (p > maxProjXZ) maxProjXZ = p;
                    if (wp.y > maxY) maxY = wp.y;
                    if (wp.y < minY) minY = wp.y;
                    any = true;
                }
            }
            return any;
        }

        /// <summary>
        /// 在指定高度带[bandMinY, bandMaxY]内计算岩石表面沿dirXZ的最前沿投影（避免圆锥形岩石底座外扩导致上半部可见岩壁向山体内缩被埋没！），并同步返回整体最高点Y。
        /// </summary>
        private static bool TryComputeUpperBandDirectionalMax(
            GameObject root,
            Vector3 dirXZ,
            float bandMinY,
            float bandMaxY,
            out float bandMaxProjXZ,
            out float fullMaxProjXZ,
            out float maxY)
        {
            bandMaxProjXZ = float.MinValue;
            fullMaxProjXZ = float.MinValue;
            maxY = float.MinValue;
            if (!TryComputeExactDirectionalExtremes(root, dirXZ, out fullMaxProjXZ, out maxY, out _))
            {
                return false;
            }

            Vector2 n = new Vector2(dirXZ.x, dirXZ.z);
            if (n.sqrMagnitude < 1e-6f) n = Vector2.up;
            n.Normalize();

            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf != null ? mf.sharedMesh : null;
                if (m == null || !s_CompactMeshVertsCache.TryGetValue(m, out Vector3[] samples))
                {
                    continue;
                }
                Transform tr = mf.transform;
                for (int s = 0; s < samples.Length; s++)
                {
                    Vector3 wp = tr.TransformPoint(samples[s]);
                    if (wp.y >= bandMinY && wp.y <= bandMaxY)
                    {
                        float p = wp.x * n.x + wp.z * n.y;
                        if (p > bandMaxProjXZ) bandMaxProjXZ = p;
                    }
                }
            }
            if (bandMaxProjXZ < -1e20f)
            {
                bandMaxProjXZ = fullMaxProjXZ;
            }
            return true;
        }

        /// <summary>创建或更新三维雕凿碎裂古石板专用的湿润冷炭灰PBR材质（带锐利岩石法线与阴天水面微反光，完全不含棕绿青苔覆盖）。</summary>
        private static Material GetOrCreateChiseledWetSlateSlabMaterial(bool lighterPlazaTone = false)
        {
            if (!lighterPlazaTone && s_ChiseledWetSlateSlabMat != null)
            {
                return s_ChiseledWetSlateSlabMat;
            }
            if (lighterPlazaTone && s_ChiseledSilverPlazaSlabMat != null)
            {
                return s_ChiseledSilverPlazaSlabMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + (lighterPlazaTone ? "/CoA_ChiseledSilverPlazaSlab.mat" : "/CoA_ChiseledWetSlateSlab.mat");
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

            Texture diff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
            }
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.28f);
            }

            Color col = lighterPlazaTone
                ? new Color(0.50f, 0.54f, 0.59f, 1f)
                : new Color(0.33f, 0.36f, 0.41f, 1f);
            mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", lighterPlazaTone ? 0.32f : 0.46f);
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 2f);
            }
            EditorUtility.SetDirty(mat);

            if (lighterPlazaTone)
            {
                s_ChiseledSilverPlazaSlabMat = mat;
            }
            else
            {
                s_ChiseledWetSlateSlabMat = mat;
            }
            return mat;
        }

        /// <summary>创建或更新三维碎裂石板下层3厘米深缝隙与积水湿泥槽的深暗材质，强化每块石板的立体黑缝边界。</summary>
        private static Material GetOrCreateDarkCreviceMortarMaterial()
        {
            if (s_DarkCreviceMortarMat != null)
            {
                return s_DarkCreviceMortarMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_DarkCreviceMortar.mat";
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

            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 0.9f);
            }
            mat.SetColor("_BaseColor", new Color(0.075f, 0.085f, 0.100f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.54f);
            EditorUtility.SetDirty(mat);
            s_DarkCreviceMortarMat = mat;
            return mat;
        }

        /// <summary>获取经过冷灰风化做旧处理的哥特条石砌体主材质，供拱券、扶壁柱、花窗棂与残损砖垛统一使用。</summary>
        private static Material GetOrCreateGothicAshlarStoneMaterial()
        {
            return GetOrCreateWeatheredRuinAshlarMaterial();
        }

        /// <summary>创建或更新B1三尖拱哥特祭坛壁内凹盲龛背墙专用的深冷灰条石材质，采用干净URP/Lit着色器彻底杜绝跨Shader拷贝属性导致的深度测试异常穿透。</summary>
        private static Material GetOrCreateRecessedDarkStoneNicheMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_RecessedDarkAshlarNiche.mat";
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

            Texture diff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
            }
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.25f);
            }
            mat.SetColor("_BaseColor", new Color(0.36f, 0.38f, 0.42f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.18f);
            EditorUtility.SetDirty(mat);
            s_RecessedDarkAshlarNicheMat = mat;
            return mat;
        }

        /// <summary>创建或更新B1三尖拱哥特祭坛外框扶壁柱、尖拱券、直棂与尖叶花窗专用的冷中灰风化条石材质（对齐原概念图沉稳冷灰石雕，消除发白米黄与盲窗纯黑反差）。</summary>
        private static Material GetOrCreateWeatheredPaleGothicStoneMaterial()
        {
            if (s_WeatheredPaleGothicStoneMat != null)
            {
                return s_WeatheredPaleGothicStoneMat;
            }
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_WeatheredPaleGothicStone.mat";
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
            Texture diff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
            }
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.12f);
            }
            mat.SetColor("_BaseColor", new Color(0.45f, 0.47f, 0.50f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.22f);
            EditorUtility.SetDirty(mat);
            s_WeatheredPaleGothicStoneMat = mat;
            return mat;
        }

        /// <summary>
        /// 创建或更新C形贴山悬崖路地面专用的潮湿冷褐灰泥土砂砾基底材质，消除原纯黑砖缝底色造成的方形黑洞感，对齐定稿原概念图散裂石板间的湿泥水洼肌理。
        /// </summary>
        private static Material GetOrCreateCCurveWetMudGroundMaterial()
        {
            if (s_CCurveWetMudGroundMat != null)
            {
                return s_CCurveWetMudGroundMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_CCurveWetMudGround.mat";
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

            Texture diff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_BC.TGA");
            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", new Vector2(0.55f, 0.55f));
            }
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.SetTextureScale("_BumpMap", new Vector2(0.55f, 0.55f));
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.15f);
            }
            mat.SetColor("_BaseColor", new Color(0.41f, 0.40f, 0.37f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.36f);
            EditorUtility.SetDirty(mat);
            s_CCurveWetMudGroundMat = mat;
            return mat;
        }

        /// <summary>
        /// 创建或更新C形贴山悬崖路外侧崖唇四段断续干砌残垣专用的浅冷灰风化块石材质，仅在墙脚底层25厘米保留微湿暗苔，使其与深炭灰悬崖基岩及湿石板地面清晰拉开层次。
        /// </summary>
        private static Material GetOrCreateCCurveDryStoneParapetMaterial()
        {
            if (s_CCurveDryStoneParapetMat != null)
            {
                return s_CCurveDryStoneParapetMat;
            }

            Texture baseDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_D.PNG");
            Texture baseNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_N.PNG");
            s_CCurveDryStoneParapetMat = CreateOrUpdateWeatheredRuinMaterialAsset(
                "CoA_CCurveDryStoneParapet.mat",
                baseDiff,
                baseNrm,
                new Color(0.28f, 0.30f, 0.33f, 1f),
                new Color(0.46f, 0.48f, 0.51f, 1f),
                new Color(0.56f, 0.58f, 0.61f, 1f),
                groundRefY: SummitPlateauY - 0.95f,
                spallBlend: 0.34f,
                weatheringIntensity: 0.46f);
            return s_CCurveDryStoneParapetMat;
        }

        /// <summary>创建或更新山巅B1马蹄形环抱岩壁专用的深炭灰水平层状板岩与林缘深青苔无缝衔接材质（1:1对齐原概念图深暗湿润板岩色调与无灰边苔地崖唇）。</summary>
        private static Material GetOrCreateDarkCharcoalSanctuarySlateMaterial()
        {
            Material baseSlate = GetOrCreateSculptedCliffModuleMaterial();
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_DarkCharcoalSanctuarySlate.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(baseSlate);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = baseSlate.shader;
                mat.CopyPropertiesFromMaterial(baseSlate);
            }
            mat.SetColor("_RockColor", new Color(0.21f, 0.23f, 0.26f, 1f));
            if (mat.HasProperty("_WarmRockColor"))
            {
                mat.SetColor("_WarmRockColor", new Color(0.29f, 0.32f, 0.35f, 1f));
            }
            mat.SetColor("_MossColor", new Color(0.17f, 0.25f, 0.14f, 1f));
            mat.SetFloat("_MossThreshold", 0.20f);
            mat.SetFloat("_StrataStrength", 0.94f);
            mat.SetFloat("_Smoothness", 0.17f);
            if (mat.HasProperty("_WetSheen"))
            {
                mat.SetFloat("_WetSheen", 0.14f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>创建或更新B1双层马蹄形祭祀台面与同心圆广场专用的沉稳冷中暗灰风化古石板材质（消除过亮发白感，与概念图B1湿润古石砖色调一致）。</summary>
        private static Material GetOrCreateSanctuaryWeatheredFlagstoneMaterial()
        {
            if (s_SanctuaryWeatheredSlabMat != null)
            {
                return s_SanctuaryWeatheredSlabMat;
            }
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_SanctuaryWeatheredFlagstone.mat";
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
            Texture diff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture nrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
            }
            if (nrm != null)
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.22f);
            }
            mat.SetColor("_BaseColor", new Color(0.36f, 0.39f, 0.43f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.30f);
            EditorUtility.SetDirty(mat);
            s_SanctuaryWeatheredSlabMat = mat;
            return mat;
        }

        /// <summary>按期望外法线方向自动校准顶点绕序并写入硬边平面法线四边形，100%杜绝任何背面剔除镂空。</summary>
        private static void AppendQuadOutward(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Vector2 uv0,
            Vector2 uv1,
            Vector2 uv2,
            Vector2 uv3,
            Vector3 desiredOutward)
        {
            Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
            if (cross.sqrMagnitude < 1e-9f)
            {
                return;
            }
            if (Vector3.Dot(cross, desiredOutward) >= 0f)
            {
                AppendSolidQuad(verts, norms, uvs, tris, p0, p1, p2, p3, uv0, uv1, uv2, uv3);
            }
            else
            {
                AppendSolidQuad(verts, norms, uvs, tris, p0, p3, p2, p1, uv0, uv3, uv2, uv1);
            }
        }

        /// <summary>向网格缓冲区追加一个任意局部旋转与位置的实心六面体条石块（全部六个面自动校准朝外硬边法线）。</summary>
        private static void AppendOrientedStoneBox(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Quaternion rot,
            Vector3 size,
            float uvScale = 0.28f,
            Vector2 uvOffset = default)
        {
            Vector3 hx = rot * new Vector3(size.x * 0.5f, 0f, 0f);
            Vector3 hy = rot * new Vector3(0f, size.y * 0.5f, 0f);
            Vector3 hz = rot * new Vector3(0f, 0f, size.z * 0.5f);

            Vector3 b0 = center - hx - hy - hz;
            Vector3 b1 = center + hx - hy - hz;
            Vector3 b2 = center + hx - hy + hz;
            Vector3 b3 = center - hx - hy + hz;
            Vector3 t0 = center - hx + hy - hz;
            Vector3 t1 = center + hx + hy - hz;
            Vector3 t2 = center + hx + hy + hz;
            Vector3 t3 = center - hx + hy + hz;

            float dx = size.x * uvScale;
            float dy = size.y * uvScale;
            float dz = size.z * uvScale;

            AppendQuadOutward(verts, norms, uvs, tris, t0, t3, t2, t1, uvOffset, uvOffset + new Vector2(0f, dz), uvOffset + new Vector2(dx, dz), uvOffset + new Vector2(dx, 0f), hy);
            AppendQuadOutward(verts, norms, uvs, tris, b0, b1, b2, b3, uvOffset, uvOffset + new Vector2(dx, 0f), uvOffset + new Vector2(dx, dz), uvOffset + new Vector2(0f, dz), -hy);
            AppendQuadOutward(verts, norms, uvs, tris, b3, b2, t2, t3, uvOffset, uvOffset + new Vector2(dx, 0f), uvOffset + new Vector2(dx, dy), uvOffset + new Vector2(0f, dy), hz);
            AppendQuadOutward(verts, norms, uvs, tris, b1, b0, t0, t1, uvOffset, uvOffset + new Vector2(dx, 0f), uvOffset + new Vector2(dx, dy), uvOffset + new Vector2(0f, dy), -hz);
            AppendQuadOutward(verts, norms, uvs, tris, b2, b1, t1, t2, uvOffset, uvOffset + new Vector2(dz, 0f), uvOffset + new Vector2(dz, dy), uvOffset + new Vector2(0f, dy), hx);
            AppendQuadOutward(verts, norms, uvs, tris, b0, b3, t3, t0, uvOffset, uvOffset + new Vector2(dz, 0f), uvOffset + new Vector2(dz, dy), uvOffset + new Vector2(0f, dy), -hx);
        }

        /// <summary>向网格缓冲区追加一块带45度倒角边与独立微倾角的凸四边形三维雕凿古石板（用于拼砌高细节碎裂石地面与同心石环）。</summary>
        private static void AppendBeveledQuadSlab(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 c0,
            Vector3 c1,
            Vector3 c2,
            Vector3 c3,
            float bottomY,
            float topY,
            float bevelInset,
            int hashSeed,
            float uvScale = 0.34f)
        {
            Vector3 centerXZ = (c0 + c1 + c2 + c3) * 0.25f;
            centerXZ.y = 0f;
            float tiltX = (StrataHash01(hashSeed * 17 + 3) - 0.5f) * 0.018f;
            float tiltZ = (StrataHash01(hashSeed * 31 + 11) - 0.5f) * 0.018f;
            Vector2 uvShift = new Vector2(StrataHash01(hashSeed * 43 + 7), StrataHash01(hashSeed * 71 + 19));

            Vector3 InsetPt(Vector3 p, float yBase)
            {
                Vector3 dir = new Vector3(p.x - centerXZ.x, 0f, p.z - centerXZ.z);
                float len = dir.magnitude;
                float pull = Mathf.Min(bevelInset, len * 0.28f);
                Vector3 moved = len > 1e-4f ? (p - (dir / len) * pull) : p;
                moved.y = yBase + (moved.x - centerXZ.x) * tiltX + (moved.z - centerXZ.z) * tiltZ;
                return moved;
            }

            Vector3 b0 = new Vector3(c0.x, bottomY, c0.z);
            Vector3 b1 = new Vector3(c1.x, bottomY, c1.z);
            Vector3 b2 = new Vector3(c2.x, bottomY, c2.z);
            Vector3 b3 = new Vector3(c3.x, bottomY, c3.z);

            float shoulderY = topY - Mathf.Min(0.028f, (topY - bottomY) * 0.35f);
            Vector3 m0 = new Vector3(c0.x, shoulderY, c0.z);
            Vector3 m1 = new Vector3(c1.x, shoulderY, c1.z);
            Vector3 m2 = new Vector3(c2.x, shoulderY, c2.z);
            Vector3 m3 = new Vector3(c3.x, shoulderY, c3.z);

            Vector3 t0 = InsetPt(c0, topY);
            Vector3 t1 = InsetPt(c1, topY);
            Vector3 t2 = InsetPt(c2, topY);
            Vector3 t3 = InsetPt(c3, topY);

            AppendQuadOutward(verts, norms, uvs, tris,
                t0, t1, t2, t3,
                new Vector2(t0.x, t0.z) * uvScale + uvShift,
                new Vector2(t1.x, t1.z) * uvScale + uvShift,
                new Vector2(t2.x, t2.z) * uvScale + uvShift,
                new Vector2(t3.x, t3.z) * uvScale + uvShift,
                Vector3.up);

            (Vector3 bA, Vector3 bB, Vector3 mB, Vector3 mA, Vector3 tB, Vector3 tA)[] edges =
            {
                (b0, b1, m1, m0, t1, t0),
                (b1, b2, m2, m1, t2, t1),
                (b2, b3, m3, m2, t3, t2),
                (b3, b0, m0, m3, t0, t3)
            };
            foreach (var e in edges)
            {
                Vector3 edgeMid = (e.mA + e.mB) * 0.5f;
                Vector3 outDir = new Vector3(edgeMid.x - centerXZ.x, 0.35f, edgeMid.z - centerXZ.z);
                if (outDir.sqrMagnitude < 1e-5f)
                {
                    outDir = Vector3.up;
                }
                float eLen = Vector3.Distance(e.bA, e.bB) * uvScale;
                AppendQuadOutward(verts, norms, uvs, tris, e.mA, e.mB, e.tB, e.tA, uvShift, uvShift + new Vector2(eLen, 0f), uvShift + new Vector2(eLen, 0.05f), uvShift + new Vector2(0f, 0.05f), outDir);
                AppendQuadOutward(verts, norms, uvs, tris, e.bA, e.bB, e.mB, e.mA, uvShift, uvShift + new Vector2(eLen, 0f), uvShift + new Vector2(eLen, 0.08f), uvShift + new Vector2(0f, 0.08f), new Vector3(outDir.x, 0f, outDir.z));
            }
        }

        /// <summary>沿弧线或折线砌筑残破阶梯状条石矮护墙（逐层退缩崩裂石砖，1:1对应石像悬崖边与C形悬崖路外侧残断砖石护墙）。</summary>
        private static void AppendCoursedBrokenBrickParapet(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3[] pathPts,
            float wallThickness,
            int maxCourses,
            float courseHeight,
            int seed)
        {
            if (pathPts == null || pathPts.Length < 2)
            {
                return;
            }

            float totalLen = 0f;
            for (int i = 1; i < pathPts.Length; i++)
            {
                totalLen += Vector3.Distance(pathPts[i - 1], pathPts[i]);
            }
            if (totalLen < 0.4f)
            {
                return;
            }

            const float brickLen = 0.62f;
            for (int c = 0; c < maxCourses; c++)
            {
                float stagger = (c % 2) * (brickLen * 0.5f);
                int count = Mathf.Max(1, Mathf.FloorToInt((totalLen - stagger) / brickLen));
                for (int b = 0; b < count; b++)
                {
                    float sMid = stagger + (b + 0.5f) * brickLen;
                    float normPos = sMid / totalLen;
                    // 两端呈金字塔阶梯状残损自然跌落，中部偶发缺口，精准还原概念图残断石砖护墙轮廓！
                    float endTaper = Mathf.Min(normPos * 3.1f, (1f - normPos) * 3.1f);
                    float wave = 0.55f + 0.45f * Mathf.Sin(normPos * Mathf.PI * 2.3f + seed * 0.7f);
                    int allowedCourses = Mathf.Clamp(Mathf.RoundToInt(maxCourses * Mathf.Clamp01(endTaper * 0.85f + wave * 0.35f)), 1, maxCourses);
                    if (c >= allowedCourses)
                    {
                        continue;
                    }

                    // 采样路径上sMid处的坐标与切线
                    float acc = 0f;
                    Vector3 pos = pathPts[0];
                    Vector3 tang = (pathPts[1] - pathPts[0]).normalized;
                    for (int seg = 0; seg < pathPts.Length - 1; seg++)
                    {
                        float d = Vector3.Distance(pathPts[seg], pathPts[seg + 1]);
                        if (acc + d >= sMid || seg == pathPts.Length - 2)
                        {
                            float t = d > 1e-4f ? Mathf.Clamp01((sMid - acc) / d) : 0f;
                            pos = Vector3.Lerp(pathPts[seg], pathPts[seg + 1], t);
                            tang = (pathPts[seg + 1] - pathPts[seg]);
                            tang.y = 0f;
                            tang = tang.sqrMagnitude > 1e-5f ? tang.normalized : Vector3.forward;
                            break;
                        }
                        acc += d;
                    }

                    int hSeed = seed * 97 + c * 31 + b * 13;
                    float yawJit = (StrataHash01(hSeed) - 0.5f) * 3.2f;
                    float hJit = (StrataHash01(hSeed + 5) - 0.5f) * 0.016f;
                    float wJit = (StrataHash01(hSeed + 11) - 0.5f) * 0.03f;
                    Vector3 bCenter = pos + new Vector3(0f, (c + 0.5f) * courseHeight - 0.04f + hJit, 0f);
                    Quaternion bRot = Quaternion.LookRotation(tang, Vector3.up) * Quaternion.Euler(0f, yawJit, 0f);
                    AppendOrientedStoneBox(
                        verts, norms, uvs, tris,
                        bCenter,
                        bRot,
                        new Vector3(wallThickness + wJit, courseHeight - 0.012f, brickLen - 0.026f),
                        0.32f,
                        new Vector2(StrataHash01(hSeed + 19), StrataHash01(hSeed + 29)));
                }
            }
        }

        /// <summary>
        /// 构建图3（石像战场）与C形贴山悬崖路内壁同款的“硬朗竖向棱柱状节理玄武/板岩峭壁”网格：
        /// 由宽1.35m~2.75m不等、前后深浅错落1.8m~3.8m、高矮参差交错且带次级前托断柱的五棱/六棱硬边直立石柱群无缝咬合而成，
        /// 每个石柱棱面均采用独立平面法线与AshStrataCliff裂隙参数，100%还原概念图中刀劈斧削的竖直柱状岩壁质感且零克隆重复感。
        /// </summary>
        private static GameObject CreateVerticalColumnarBasaltCliffMassif(
            Transform parent,
            string assetName,
            Vector3[] basePath,
            Vector3 outwardHintXZ,
            float baseCrestHeight,
            float crestVariation,
            float maxProtrusion,
            float backingDepth,
            float bottomExtend,
            int seed,
            bool addSteppedFrontSubColumns = true,
            bool flatPineCrownTop = false)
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

            float totalLen = 0f;
            var cum = new float[basePath.Length];
            for (int i = 1; i < basePath.Length; i++)
            {
                totalLen += Mathf.Max(0.05f, Vector2.Distance(new Vector2(basePath[i - 1].x, basePath[i - 1].z), new Vector2(basePath[i].x, basePath[i].z)));
                cum[i] = totalLen;
            }
            if (totalLen < 1.0f)
            {
                return null;
            }

            Vector3 hint = new Vector3(outwardHintXZ.x, 0f, outwardHintXZ.z);
            hint = hint.sqrMagnitude > 1e-5f ? hint.normalized : Vector3.back;

            // 预计算每段折线的连续同侧外法线，彻底杜绝大角度半圆弧（如140度石像半圆崖或C形路弯道）在中途发生法线180度翻转！
            var segTangents = new Vector3[basePath.Length - 1];
            var segNormals = new Vector3[basePath.Length - 1];
            Vector3 runningN = hint;
            for (int seg = 0; seg < basePath.Length - 1; seg++)
            {
                Vector3 d = basePath[seg + 1] - basePath[seg];
                d.y = 0f;
                Vector3 t = d.sqrMagnitude > 1e-5f ? d.normalized : Vector3.right;
                segTangents[seg] = t;
                Vector3 cand = new Vector3(-t.z, 0f, t.x);
                if (seg == 0)
                {
                    if (Vector3.Dot(cand, hint) < 0f)
                    {
                        cand = -cand;
                    }
                }
                else if (Vector3.Dot(cand, runningN) < 0f)
                {
                    cand = -cand;
                }
                runningN = cand;
                segNormals[seg] = cand;
            }

            void SamplePath(float sDist, out Vector3 footPt, out Vector3 tangXZ, out Vector3 outN)
            {
                float s = Mathf.Clamp(sDist, 0f, totalLen);
                int idx = 0;
                while (idx < basePath.Length - 2 && cum[idx + 1] < s)
                {
                    idx++;
                }
                float segLen = Mathf.Max(0.01f, cum[idx + 1] - cum[idx]);
                float t = Mathf.Clamp01((s - cum[idx]) / segLen);
                footPt = Vector3.Lerp(basePath[idx], basePath[idx + 1], t);
                tangXZ = segTangents[idx];
                outN = segNormals[idx];
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var strata = new List<Vector4>();
            var cols = new List<Color>();
            var tris = new List<int>();

            void AddCliffQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredOut, float sCoord, float bedBotY, float bedTopY, float jointDist, float ao0, float ao1, float tone, float mossAllow)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-8f)
                {
                    return;
                }
                if (Vector3.Dot(cross, desiredOut) < 0f)
                {
                    Vector3 tmp = p1; p1 = p3; p3 = tmp;
                    cross = -cross;
                }
                Vector3 n = cross.normalized;
                int bIdx = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                strata.Add(new Vector4(sCoord, Mathf.Max(0f, p0.y - bedBotY), Mathf.Max(0f, bedTopY - p0.y), 2.0f + jointDist));
                strata.Add(new Vector4(sCoord + 0.8f, Mathf.Max(0f, p1.y - bedBotY), Mathf.Max(0f, bedTopY - p1.y), 2.0f + jointDist));
                strata.Add(new Vector4(sCoord + 0.8f, Mathf.Max(0f, p2.y - bedBotY), Mathf.Max(0f, bedTopY - p2.y), 2.0f + jointDist));
                strata.Add(new Vector4(sCoord, Mathf.Max(0f, p3.y - bedBotY), Mathf.Max(0f, bedTopY - p3.y), 2.0f + jointDist));
                cols.Add(new Color(ao0, tone, 0f, mossAllow));
                cols.Add(new Color(ao0, tone, 0f, mossAllow));
                cols.Add(new Color(ao1, tone, 0f, mossAllow));
                cols.Add(new Color(ao1, tone, 0f, mossAllow));
                tris.Add(bIdx); tris.Add(bIdx + 1); tris.Add(bIdx + 2);
                tris.Add(bIdx); tris.Add(bIdx + 2); tris.Add(bIdx + 3);
            }

            // 生成单根不等宽多棱竖直石柱（分3~4段微错位水平断裂节理，保持通天竖直气势与硬朗折角！）
            void BuildPrismaticColumn(float s0, float s1, float outProtrude, float backReach, float colHeight, int colSeed, bool isFrontButtress)
            {
                float sMid = (s0 + s1) * 0.5f;
                SamplePath(s0, out Vector3 f0, out _, out Vector3 n0);
                SamplePath(sMid, out Vector3 fM, out Vector3 tM, out Vector3 nM);
                SamplePath(s1, out Vector3 f1, out _, out Vector3 n1);

                float yBot = Mathf.Min(f0.y, f1.y) - bottomExtend;
                float yTop = fM.y + colHeight;
                float tone = StrataHash01(colSeed * 37 + 11);
                float asymm = Mathf.Lerp(0.28f, 0.72f, StrataHash01(colSeed * 53 + 7));
                float ridgeTipOut = outProtrude + Mathf.Lerp(0.45f, 1.35f, StrataHash01(colSeed * 19 + 3));
                float leftShoulderOut = outProtrude * Mathf.Lerp(0.42f, 0.82f, StrataHash01(colSeed * 23 + 5));
                float rightShoulderOut = outProtrude * Mathf.Lerp(0.42f, 0.82f, StrataHash01(colSeed * 29 + 9));

                int vTiers = isFrontButtress ? 3 : 4;
                var ringPts = new Vector3[vTiers + 1, 6];
                var tierYs = new float[vTiers + 1];

                for (int vt = 0; vt <= vTiers; vt++)
                {
                    float frac = vt / (float)vTiers;
                    float y = Mathf.Lerp(yBot, yTop, frac);
                    tierYs[vt] = y;
                    float stepIn = (vt == vTiers) ? 0.22f : ((StrataHash01(colSeed * 71 + vt * 17) - 0.5f) * 0.24f);
                    float taper = 1f - frac * (isFrontButtress ? 0.14f : 0.05f);

                    Vector3 pBackL = new Vector3(f0.x, y, f0.z) - n0 * backReach;
                    Vector3 pFrontL = new Vector3(f0.x, y, f0.z) + n0 * ((leftShoulderOut + stepIn) * taper);
                    Vector3 sRidgeBase = Vector3.Lerp(new Vector3(f0.x, y, f0.z), new Vector3(f1.x, y, f1.z), asymm);
                    Vector3 pApex = sRidgeBase + nM * ((ridgeTipOut + stepIn) * taper);
                    Vector3 pFrontR = new Vector3(f1.x, y, f1.z) + n1 * ((rightShoulderOut + stepIn) * taper);
                    Vector3 pBackR = new Vector3(f1.x, y, f1.z) - n1 * backReach;
                    Vector3 pApex2 = Vector3.Lerp(pFrontL, pApex, 0.52f) + nM * (0.28f * taper) - tM * 0.12f;

                    ringPts[vt, 0] = pBackL;
                    ringPts[vt, 1] = pFrontL;
                    ringPts[vt, 2] = pApex2;
                    ringPts[vt, 3] = pApex;
                    ringPts[vt, 4] = pFrontR;
                    ringPts[vt, 5] = pBackR;
                }

                for (int vt = 0; vt < vTiers; vt++)
                {
                    float by0 = tierYs[vt];
                    float by1 = tierYs[vt + 1];
                    float aoLow = (vt == 0) ? 0.58f : 0.86f;
                    float aoHigh = (vt == vTiers - 1) ? 0.98f : 0.90f;

                    // 左深岩沟侧壁、前左折面、主棱面、前右折面、右深岩沟侧壁、后封背板
                    Vector3[] sideHints = { -tM + nM * 0.25f, nM - tM * 0.35f, nM, nM + tM * 0.35f, tM + nM * 0.25f, -nM };
                    for (int f = 0; f < 6; f++)
                    {
                        int fn = (f + 1) % 6;
                        bool isSideCleft = (f == 0 || f == 4);
                        float fAo0 = isSideCleft ? aoLow * 0.62f : aoLow;
                        float fAo1 = isSideCleft ? aoHigh * 0.68f : aoHigh;
                        float jDist = isSideCleft ? 0.03f : 0.65f;
                        AddCliffQuad(
                            ringPts[vt, f], ringPts[vt, fn], ringPts[vt + 1, fn], ringPts[vt + 1, f],
                            sideHints[f], sMid + f * 0.9f, by0, by1, jDist, fAo0, fAo1, tone, 0f);
                    }
                }

                // 柱顶斜切棱角封顶面（若是松林平顶山孤峰则收平允许植苔，若是近景断柱则斜切锋利断口！）
                float topTilt = flatPineCrownTop ? 0f : ((StrataHash01(colSeed * 89 + 13) - 0.5f) * 0.85f);
                Vector3 c0 = ringPts[vTiers, 0];
                Vector3 c1 = ringPts[vTiers, 1] + Vector3.up * (topTilt * 0.5f);
                Vector3 c2 = ringPts[vTiers, 2] + Vector3.up * topTilt;
                Vector3 c3 = ringPts[vTiers, 3] + Vector3.up * (topTilt * 0.8f);
                Vector3 c4 = ringPts[vTiers, 4] + Vector3.up * (topTilt * 0.3f);
                Vector3 c5 = ringPts[vTiers, 5];
                float mossFlag = flatPineCrownTop ? 1.0f : 0.15f;
                AddCliffQuad(c0, c1, c2, c5, Vector3.up, sMid, yTop - 1f, yTop, 0.8f, 0.96f, 0.98f, tone, mossFlag);
                AddCliffQuad(c5, c2, c3, c4, Vector3.up, sMid + 1.2f, yTop - 1f, yTop, 0.8f, 0.96f, 0.98f, tone, mossFlag);

                // 底封盖板
                AddCliffQuad(ringPts[0, 0], ringPts[0, 5], ringPts[0, 3], ringPts[0, 1], Vector3.down, sMid, yBot, yBot + 1f, 0.8f, 0.5f, 0.5f, tone, 0f);
                AddCliffQuad(ringPts[0, 5], ringPts[0, 4], ringPts[0, 3], ringPts[0, 5], Vector3.down, sMid, yBot, yBot + 1f, 0.8f, 0.5f, 0.5f, tone, 0f);
            }

            // 1. 主排通天竖向棱柱群（每根宽1.45m~2.85m，轻微重叠0.16m咬合深竖缝，绝不漏光！）
            float cursor = 0f;
            int colIdx = 0;
            while (cursor < totalLen - 0.05f)
            {
                int cSeed = seed * 131 + colIdx * 29;
                float w = Mathf.Lerp(1.48f, 2.82f, StrataHash01(cSeed));
                float sNext = Mathf.Min(totalLen, cursor + w);
                if (totalLen - sNext < 0.95f)
                {
                    sNext = totalLen;
                }

                float hVar = flatPineCrownTop
                    ? ((StrataHash01(cSeed + 7) - 0.5f) * 1.1f)
                    : ((colIdx % 2 == 0 ? 1f : -0.65f) * crestVariation * Mathf.Lerp(0.45f, 1.0f, StrataHash01(cSeed + 9)));
                float prot = Mathf.Lerp(maxProtrusion * 0.28f, maxProtrusion, StrataHash01(cSeed + 17));

                BuildPrismaticColumn(
                    Mathf.Max(0f, cursor - 0.14f),
                    Mathf.Min(totalLen, sNext + 0.14f),
                    prot,
                    backingDepth,
                    Mathf.Max(0.20f, baseCrestHeight + hVar),
                    cSeed,
                    isFrontButtress: false);

                // 2. 前排高矮错落次级风琴状竖向断柱（复刻概念图中前矮后高、层叠簇拥的玄武岩柱林！）
                if (addSteppedFrontSubColumns && (colIdx % 2 == 0 || StrataHash01(cSeed + 41) > 0.45f))
                {
                    float subH = baseCrestHeight * Mathf.Lerp(0.32f, 0.72f, StrataHash01(cSeed + 53));
                    float subProt = prot + Mathf.Lerp(0.75f, 1.65f, StrataHash01(cSeed + 61));
                    BuildPrismaticColumn(
                        Mathf.Max(0f, cursor + 0.10f),
                        Mathf.Min(totalLen, sNext - 0.05f),
                        subProt,
                        0.85f,
                        Mathf.Max(3.2f, subH),
                        cSeed + 307,
                        isFrontButtress: true);
                }

                cursor = sNext;
                colIdx++;
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(1, strata);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建山巅B1祭祀台弧形背景山壁与C形路外侧绝壁专用的“斜向叠瓦状锋利板岩断层崖”网格（16~24度倾斜层叠锐角岩盘，彻底消除水平方盒子台阶感）。
        /// </summary>
        private static GameObject CreateImbricatedDiagonalSlateCliffMassif(
            Transform parent,
            string assetName,
            Vector3[] basePath,
            Vector3 outwardHintXZ,
            float crestHeight,
            float maxShelfProtrusion,
            float backingDepth,
            float bottomExtend,
            float tiltSlopePerMeter,
            int seed)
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

            float totalLen = 0f;
            var cum = new float[basePath.Length];
            for (int i = 1; i < basePath.Length; i++)
            {
                totalLen += Mathf.Max(0.05f, Vector2.Distance(new Vector2(basePath[i - 1].x, basePath[i - 1].z), new Vector2(basePath[i].x, basePath[i].z)));
                cum[i] = totalLen;
            }
            Vector3 hint = new Vector3(outwardHintXZ.x, 0f, outwardHintXZ.z).normalized;

            // 预计算连续同向弧外法线，杜绝C形大弯道中途发生内外翻转！
            var segTangents = new Vector3[basePath.Length - 1];
            var segNormals = new Vector3[basePath.Length - 1];
            Vector3 runningN = hint;
            for (int seg = 0; seg < basePath.Length - 1; seg++)
            {
                Vector3 d = basePath[seg + 1] - basePath[seg];
                d.y = 0f;
                Vector3 t = d.sqrMagnitude > 1e-5f ? d.normalized : Vector3.right;
                segTangents[seg] = t;
                Vector3 cand = new Vector3(-t.z, 0f, t.x);
                if (seg == 0)
                {
                    if (Vector3.Dot(cand, hint) < 0f)
                    {
                        cand = -cand;
                    }
                }
                else if (Vector3.Dot(cand, runningN) < 0f)
                {
                    cand = -cand;
                }
                runningN = cand;
                segNormals[seg] = cand;
            }

            void SamplePath(float sDist, out Vector3 footPt, out Vector3 tangXZ, out Vector3 outN)
            {
                float s = Mathf.Clamp(sDist, 0f, totalLen);
                int idx = 0;
                while (idx < basePath.Length - 2 && cum[idx + 1] < s)
                {
                    idx++;
                }
                float segLen = Mathf.Max(0.01f, cum[idx + 1] - cum[idx]);
                float t = Mathf.Clamp01((s - cum[idx]) / segLen);
                footPt = Vector3.Lerp(basePath[idx], basePath[idx + 1], t);
                tangXZ = segTangents[idx];
                outN = segNormals[idx];
            }

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var strata = new List<Vector4>();
            var cols = new List<Color>();
            var tris = new List<int>();

            void AddSlabQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 desiredOut, float sCoord, float yB, float yT, float ao, float tone, float moss)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-8f)
                {
                    return;
                }
                if (Vector3.Dot(cross, desiredOut) < 0f)
                {
                    Vector3 tmp = p1; p1 = p3; p3 = tmp;
                    cross = -cross;
                }
                Vector3 n = cross.normalized;
                int bIdx = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 pk = verts[bIdx + k];
                    strata.Add(new Vector4(sCoord + k * 0.4f, Mathf.Max(0f, pk.y - yB), Mathf.Max(0f, yT - pk.y), 2.5f));
                    cols.Add(new Color(ao, tone, 0f, moss));
                }
                tris.Add(bIdx); tris.Add(bIdx + 1); tris.Add(bIdx + 2);
                tris.Add(bIdx); tris.Add(bIdx + 2); tris.Add(bIdx + 3);
            }

            // 1. 连续实心深岩背核（确保任何斜向层缝后方100%闭合不漏天光！）
            int coreSegs = Mathf.Clamp(Mathf.RoundToInt(totalLen / 2.2f), 8, 90);
            for (int i = 0; i < coreSegs; i++)
            {
                float sA = (i / (float)coreSegs) * totalLen;
                float sB = ((i + 1) / (float)coreSegs) * totalLen;
                SamplePath(sA, out Vector3 fA, out _, out Vector3 nA);
                SamplePath(sB, out Vector3 fB, out _, out Vector3 nB);
                float ybA = fA.y - bottomExtend;
                float ybB = fB.y - bottomExtend;
                float ytA = fA.y + crestHeight + (crestHeight > 5.0f ? (-0.6f + Mathf.Sin(i * 0.9f) * 0.45f) : -0.15f);
                float ytB = fB.y + crestHeight + (crestHeight > 5.0f ? (-0.6f + Mathf.Sin((i + 1) * 0.9f) * 0.45f) : -0.15f);
                float backRise = crestHeight > 5.0f ? 1.2f : -0.45f;

                Vector3 f0 = new Vector3(fA.x, ybA, fA.z) + nA * 0.25f;
                Vector3 f1 = new Vector3(fB.x, ybB, fB.z) + nB * 0.25f;
                Vector3 f2 = new Vector3(fB.x, ytB, fB.z) + nB * 0.25f;
                Vector3 f3 = new Vector3(fA.x, ytA, fA.z) + nA * 0.25f;

                Vector3 k0 = new Vector3(fA.x, ybA, fA.z) - nA * backingDepth;
                Vector3 k1 = new Vector3(fB.x, ybB, fB.z) - nB * backingDepth;
                Vector3 k2 = new Vector3(fB.x, ytB + backRise, fB.z) - nB * backingDepth;
                Vector3 k3 = new Vector3(fA.x, ytA + backRise, fA.z) - nA * backingDepth;

                AddSlabQuad(f0, f1, f2, f3, nA, sA, ybA, ytA, 0.56f, 0.4f, 0f);
                AddSlabQuad(k1, k0, k3, k2, -nA, sA, ybA, ytA, 0.72f, 0.5f, 0f);
                AddSlabQuad(f3, f2, k2, k3, Vector3.up, sA, ytA - 1f, ytA + 1.2f, 0.95f, 0.6f, 1.0f);
                AddSlabQuad(k0, k1, f1, f0, Vector3.down, sA, ybA, ybA + 1f, 0.5f, 0.4f, 0f);
                if (i == 0)
                {
                    AddSlabQuad(k0, f0, f3, k3, -(fB - fA).normalized, sA, ybA, ytA, 0.75f, 0.5f, 0f);
                }
                if (i == coreSegs - 1)
                {
                    AddSlabQuad(f1, k1, k2, f2, (fB - fA).normalized, sB, ybB, ytB, 0.75f, 0.5f, 0f);
                }
            }

            // 2. 前立面高密度斜向叠瓦状锋利楔形板岩片（复刻图2弧形山壁层层斜插、深凹凸阴影的板岩挑台！）
            int bandCount = Mathf.Clamp(Mathf.RoundToInt((crestHeight + bottomExtend * 0.35f) / 2.25f), 5, 18);
            for (int b = 0; b < bandCount; b++)
            {
                float bandFrac = b / (float)Mathf.Max(1, bandCount - 1);
                float cursor = -1.5f + (b % 2) * 2.1f;
                int plateIdx = 0;
                while (cursor < totalLen - 0.2f)
                {
                    int pSeed = seed * 173 + b * 47 + plateIdx * 19;
                    float plateLen = Mathf.Lerp(4.2f, 8.6f, StrataHash01(pSeed));
                    float s0 = Mathf.Max(0f, cursor);
                    float s1 = Mathf.Min(totalLen, cursor + plateLen);
                    if (s1 - s0 > 1.1f)
                    {
                        float sMid = (s0 + s1) * 0.5f;
                        SamplePath(s0, out Vector3 pA, out Vector3 tA, out Vector3 nA);
                        SamplePath(sMid, out Vector3 pM, out Vector3 tM, out Vector3 nM);
                        SamplePath(s1, out Vector3 pB, out _, out Vector3 nB);

                        float maxPlateTop = crestHeight - 0.15f;
                        float baseH = Mathf.Lerp(-Mathf.Min(bottomExtend * 0.55f, 18f), crestHeight - 2.15f, bandFrac);
                        float slopeRise = (crestHeight > 5.0f) ? ((s1 - s0) * tiltSlopePerMeter) : 0.18f;
                        float thick = Mathf.Lerp(1.25f, 2.25f, StrataHash01(pSeed + 5));
                        if (baseH + slopeRise + thick > maxPlateTop)
                        {
                            baseH = maxPlateTop - slopeRise - thick;
                        }
                        float prot = Mathf.Lerp(0.85f, maxShelfProtrusion, StrataHash01(pSeed + 11));
                        float apexRatio = Mathf.Lerp(0.30f, 0.70f, StrataHash01(pSeed + 17));
                        float tone = StrataHash01(pSeed + 23);

                        float y0Bot = pA.y + baseH;
                        float y1Bot = pB.y + baseH + slopeRise;
                        float yMBot = Mathf.Lerp(y0Bot, y1Bot, apexRatio);

                        Vector3 r0B = new Vector3(pA.x, y0Bot, pA.z) - nA * 0.45f;
                        Vector3 r1B = new Vector3(pB.x, y1Bot, pB.z) - nB * 0.45f;
                        Vector3 r0T = r0B + Vector3.up * thick;
                        Vector3 r1T = r1B + Vector3.up * (thick * 0.92f);

                        Vector3 f0B = new Vector3(pA.x, y0Bot + 0.18f, pA.z) + nA * (prot * 0.42f);
                        Vector3 fMB = new Vector3(pM.x, yMBot + 0.22f, pM.z) + nM * prot;
                        Vector3 f1B = new Vector3(pB.x, y1Bot + 0.18f, pB.z) + nB * (prot * 0.38f);

                        Vector3 f0T = f0B + Vector3.up * (thick * 0.78f) - nA * 0.18f;
                        Vector3 fMT = fMB + Vector3.up * (thick * 0.84f) - nM * 0.24f;
                        Vector3 f1T = f1B + Vector3.up * (thick * 0.74f) - nB * 0.18f;

                        float isCrestMoss = (b >= bandCount - 2) ? 0.55f : 0.0f;
                        // 锐角板岩双前折面、斜上受光挑台顶面、深阴影下切底面与左右端面
                        AddSlabQuad(f0B, fMB, fMT, f0T, nM - tM * 0.3f, s0, y0Bot, y0Bot + thick, 0.88f, tone, 0f);
                        AddSlabQuad(fMB, f1B, f1T, fMT, nM + tM * 0.3f, sMid, yMBot, yMBot + thick, 0.90f, tone, 0f);
                        AddSlabQuad(r0T, f0T, fMT, r1T, Vector3.up + nM * 0.25f, s0, y0Bot, y1Bot + thick, 0.96f, tone, isCrestMoss);
                        AddSlabQuad(r1T, fMT, f1T, r1T, Vector3.up + nM * 0.25f, sMid, yMBot, y1Bot + thick, 0.96f, tone, isCrestMoss);
                        AddSlabQuad(r0B, r1B, fMB, f0B, Vector3.down + nM * 0.2f, s0, y0Bot, y0Bot + 0.5f, 0.44f, tone, 0f);
                        AddSlabQuad(r1B, f1B, fMB, r1B, Vector3.down + nM * 0.2f, sMid, yMBot, yMBot + 0.5f, 0.44f, tone, 0f);
                        AddSlabQuad(r0B, f0B, f0T, r0T, -tA, s0, y0Bot, y0Bot + thick, 0.68f, tone, 0f);
                        AddSlabQuad(f1B, r1B, r1T, f1T, tM, s1, y1Bot, y1Bot + thick, 0.68f, tone, 0f);
                    }
                    cursor += plateLen * 0.84f;
                    plateIdx++;
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(1, strata);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建C形贴山悬崖路方案2标志性的“5层斜向叠涩楔形悬挑黑岩巨眉檐”网格（自内侧山壁向路面与云海上方24度锐角挑出7.4米，1:1对应C形路全部视角概念图！）。
        /// </summary>
        private static GameObject CreateJaggedCantileverRockBrow(
            Transform parent,
            string assetName,
            Vector3 wallRootWorld,
            Vector3 roadOutwardDirXZ,
            Vector3 roadForwardDirXZ)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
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
            var strata = new List<Vector4>();
            var cols = new List<Color>();
            var tris = new List<int>();

            void AddPlateQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outHint, float ao, float tone)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-8f)
                {
                    return;
                }
                if (Vector3.Dot(cross, outHint) < 0f)
                {
                    Vector3 t = p1; p1 = p3; p3 = t;
                    cross = -cross;
                }
                Vector3 n = cross.normalized;
                int b = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 pk = verts[b + k];
                    strata.Add(new Vector4(pk.z * 0.6f, Mathf.Max(0f, pk.y), Mathf.Max(0f, 7f - pk.y), 2.4f));
                    cols.Add(new Color(ao, tone, 0f, 0f));
                }
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            // 本地坐标系：+Z 朝向路外侧悬挑方向（roadOutwardDirXZ），+X 沿道路前进方向（roadForwardDirXZ），+Y 向上
            // 5块自下而上逐层外探、带24度仰角与锋利刀刃尖端的叠涩楔形黑板岩巨片！
            (float xOff, float yBase, float reachZ, float riseY, float rootHalfW, float tipHalfW, float thick)[] plates =
            {
                (-1.2f, 0.0f, 3.6f, 1.5f, 5.2f, 2.2f, 1.35f),
                (-0.4f, 0.9f, 5.1f, 2.3f, 4.9f, 1.9f, 1.25f),
                ( 0.2f, 1.8f, 6.6f, 3.3f, 4.5f, 1.5f, 1.15f),
                ( 0.8f, 2.6f, 7.6f, 4.2f, 3.9f, 0.95f, 1.02f),
                (-0.6f, 3.3f, 5.8f, 3.8f, 3.4f, 1.25f, 0.92f)
            };

            for (int p = 0; p < plates.Length; p++)
            {
                var sp = plates[p];
                float tone = 0.35f + p * 0.13f;
                Vector3 rL_B = new Vector3(sp.xOff - sp.rootHalfW, sp.yBase, -3.2f);
                Vector3 rR_B = new Vector3(sp.xOff + sp.rootHalfW, sp.yBase + 0.25f, -3.2f);
                Vector3 mL_B = new Vector3(sp.xOff - sp.rootHalfW * 0.68f, sp.yBase + sp.riseY * 0.48f, sp.reachZ * 0.52f);
                Vector3 mR_B = new Vector3(sp.xOff + sp.rootHalfW * 0.65f, sp.yBase + sp.riseY * 0.52f, sp.reachZ * 0.55f);
                Vector3 tL_B = new Vector3(sp.xOff - sp.tipHalfW, sp.yBase + sp.riseY, sp.reachZ * 0.92f);
                Vector3 tApex_B = new Vector3(sp.xOff + 0.25f, sp.yBase + sp.riseY + 0.28f, sp.reachZ);
                Vector3 tR_B = new Vector3(sp.xOff + sp.tipHalfW, sp.yBase + sp.riseY - 0.08f, sp.reachZ * 0.88f);

                Vector3 upRoot = new Vector3(0f, sp.thick, 0f);
                Vector3 upMid = new Vector3(0f, sp.thick * 0.82f, -0.15f);
                Vector3 upTip = new Vector3(0f, sp.thick * 0.46f, -0.22f);

                Vector3 rL_T = rL_B + upRoot;
                Vector3 rR_T = rR_B + upRoot;
                Vector3 mL_T = mL_B + upMid;
                Vector3 mR_T = mR_B + upMid;
                Vector3 tL_T = tL_B + upTip;
                Vector3 tApex_T = tApex_B + upTip * 0.85f;
                Vector3 tR_T = tR_B + upTip;

                // 斜上板岩顶面
                AddPlateQuad(rL_T, mL_T, mR_T, rR_T, Vector3.up, 0.95f, tone);
                AddPlateQuad(mL_T, tL_T, tR_T, mR_T, Vector3.up, 0.98f, tone);
                AddPlateQuad(tL_T, tApex_T, tR_T, tL_T, Vector3.up + Vector3.forward * 0.3f, 0.98f, tone);
                // 悬挑底面阶梯阴影面
                AddPlateQuad(rL_B, rR_B, mR_B, mL_B, Vector3.down, 0.52f, tone);
                AddPlateQuad(mL_B, mR_B, tR_B, tL_B, Vector3.down, 0.58f, tone);
                AddPlateQuad(tL_B, tR_B, tApex_B, tL_B, Vector3.down, 0.62f, tone);
                // 左右与尖端锋利折边
                AddPlateQuad(rL_B, mL_B, mL_T, rL_T, Vector3.left, 0.78f, tone);
                AddPlateQuad(mL_B, tL_B, tL_T, mL_T, Vector3.left + Vector3.forward * 0.4f, 0.84f, tone);
                AddPlateQuad(tL_B, tApex_B, tApex_T, tL_T, Vector3.forward + Vector3.left * 0.4f, 0.90f, tone);
                AddPlateQuad(tApex_B, tR_B, tR_T, tApex_T, Vector3.forward + Vector3.right * 0.4f, 0.90f, tone);
                AddPlateQuad(tR_B, mR_B, mR_T, tR_T, Vector3.right + Vector3.forward * 0.4f, 0.84f, tone);
                AddPlateQuad(mR_B, rR_B, rR_T, mR_T, Vector3.right, 0.78f, tone);
                AddPlateQuad(rR_B, rL_B, rL_T, rR_T, Vector3.back, 0.65f, tone);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(1, strata);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Vector3 outXZ = new Vector3(roadOutwardDirXZ.x, 0f, roadOutwardDirXZ.z).normalized;
            Quaternion rot = Quaternion.LookRotation(outXZ, Vector3.up);
            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            go.transform.position = wallRootWorld;
            go.transform.rotation = rot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>生成单块硬边多面体棱角黑岩巨石（供石像悬崖边缘、石像后方枯树岩丘与C形路崖脚碎石堆使用，绝不呈鹅卵圆球状）。</summary>
        private static GameObject CreateAngularFacetedCragBoulder(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 bottomCenter,
            Quaternion rotation,
            Vector3 dimensions,
            int seed,
            bool allowTopMoss = false)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_Crag_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_Crag_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var strata = new List<Vector4>();
            var cols = new List<Color>();
            var tris = new List<int>();

            const int segs = 7;
            float rx = dimensions.x * 0.5f;
            float ry = dimensions.y;
            float rz = dimensions.z * 0.5f;

            var botRing = new Vector3[segs];
            var midRing = new Vector3[segs];
            var topRing = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f + (StrataHash01(seed * 19 + i) - 0.5f) * 0.25f;
                float rMul = Mathf.Lerp(0.74f, 1.16f, StrataHash01(seed * 37 + i * 7));
                float cx = Mathf.Cos(a) * rx * rMul;
                float cz = Mathf.Sin(a) * rz * rMul;
                botRing[i] = new Vector3(cx * 1.06f, -0.25f, cz * 1.06f);
                midRing[i] = new Vector3(cx, ry * Mathf.Lerp(0.42f, 0.66f, StrataHash01(seed * 53 + i)), cz);
                topRing[i] = new Vector3(cx * 0.58f, ry * Mathf.Lerp(0.84f, 1.04f, StrataHash01(seed * 71 + i)), cz * 0.58f);
            }
            Vector3 apex = new Vector3((StrataHash01(seed + 3) - 0.5f) * rx * 0.3f, ry * 0.98f, (StrataHash01(seed + 9) - 0.5f) * rz * 0.3f);

            void AddF(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 hintOut, float moss)
            {
                Vector3 cross = Vector3.Cross(p1 - p0, p2 - p0);
                if (cross.sqrMagnitude < 1e-8f)
                {
                    return;
                }
                if (Vector3.Dot(cross, hintOut) < 0f)
                {
                    Vector3 t = p1; p1 = p3; p3 = t;
                    cross = -cross;
                }
                Vector3 n = cross.normalized;
                int b = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                for (int k = 0; k < 4; k++)
                {
                    strata.Add(new Vector4(k * 0.5f, Mathf.Max(0f, verts[b + k].y), Mathf.Max(0f, ry - verts[b + k].y), 2.5f));
                    cols.Add(new Color(0.88f, 0.5f, 0f, moss));
                }
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            for (int i = 0; i < segs; i++)
            {
                int inext = (i + 1) % segs;
                Vector3 outH = (midRing[i] + midRing[inext]) * 0.5f;
                outH.y = 0.2f;
                AddF(botRing[i], botRing[inext], midRing[inext], midRing[i], outH, 0f);
                AddF(midRing[i], midRing[inext], topRing[inext], topRing[i], outH + Vector3.up * 0.5f, allowTopMoss ? 0.35f : 0f);
                AddF(topRing[i], topRing[inext], apex, apex, Vector3.up, allowTopMoss ? 0.95f : 0f);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(1, strata);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenter;
            go.transform.rotation = rotation;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>创建或更新垂挂枯树根专用的深黑褐哑光树皮材质，使树根剪影在阴云天幕与岩壁前清晰锐利。</summary>
        private static Material GetOrCreateDarkGnarledRootBarkMaterial()
        {
            if (s_DarkGnarledRootBarkMat != null)
            {
                return s_DarkGnarledRootBarkMat;
            }
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_DarkGnarledRootBark.mat";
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
            Texture barkDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_BC.TGA");
            Texture barkNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            if (barkDiff != null)
            {
                mat.SetTexture("_BaseMap", barkDiff);
            }
            if (barkNrm != null)
            {
                mat.SetTexture("_BumpMap", barkNrm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.35f);
            }
            mat.SetColor("_BaseColor", new Color(0.28f, 0.25f, 0.22f, 1f));
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.14f);
            mat.SetFloat("_Cull", 0.0f);
            EditorUtility.SetDirty(mat);
            s_DarkGnarledRootBarkMat = mat;
            return mat;
        }

        /// <summary>生成自岩眉底面或陡峭石壁向下自然垂挂、扭曲分叉的三维深黑枯树根簇网格（根部向上嵌入岩石0.35m，根须向下自由悬垂，杜绝地面平铺树根藏入岩石内部不可见的问题）。</summary>
        private static GameObject CreateDanglingGnarledRootCluster(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 topAnchorWorld,
            Quaternion rotation,
            float hangLength,
            float spreadWidth,
            int tendrilCount,
            int seed)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_DangleRoots_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_DangleRoots_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void BuildTubeTendril(Vector3 startPt, Vector3 endGenDir, float len, float rStart, float rEnd, int segs, int tSeed)
            {
                const int sides = 5;
                var ringCenters = new Vector3[segs + 1];
                var ringRadii = new float[segs + 1];
                Vector3 cur = startPt;
                Vector3 dir = endGenDir.normalized;
                float stepLen = len / segs;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    ringCenters[s] = cur;
                    ringRadii[s] = Mathf.Lerp(rStart, rEnd, Mathf.Pow(t, 0.78f));
                    Vector3 wobble = new Vector3(
                        Mathf.Sin(t * 5.8f + tSeed * 1.7f) * 0.62f + (StrataHash01(tSeed + 19) - 0.5f) * 0.35f,
                        -0.78f,
                        Mathf.Cos(t * 5.2f + tSeed * 2.3f) * 0.62f + (StrataHash01(tSeed + 23) - 0.5f) * 0.35f);
                    dir = Vector3.Lerp(dir, wobble.normalized, 0.58f).normalized;
                    cur += dir * stepLen;
                }

                int baseVert = verts.Count;
                for (int s = 0; s <= segs; s++)
                {
                    Vector3 tang = (s < segs) ? (ringCenters[s + 1] - ringCenters[s]).normalized : (ringCenters[s] - ringCenters[s - 1]).normalized;
                    Vector3 sideA = Vector3.Cross(tang, Mathf.Abs(tang.x) < 0.8f ? Vector3.right : Vector3.forward).normalized;
                    Vector3 sideB = Vector3.Cross(tang, sideA).normalized;
                    for (int k = 0; k < sides; k++)
                    {
                        float ang = (k / (float)sides) * Mathf.PI * 2f;
                        Vector3 n = sideA * Mathf.Cos(ang) + sideB * Mathf.Sin(ang);
                        verts.Add(ringCenters[s] + n * ringRadii[s]);
                        norms.Add(n);
                        uvs.Add(new Vector2(k / (float)sides, s * 0.35f));
                    }
                }

                for (int s = 0; s < segs; s++)
                {
                    for (int k = 0; k < sides; k++)
                    {
                        int kNext = (k + 1) % sides;
                        int i00 = baseVert + s * sides + k;
                        int i01 = baseVert + s * sides + kNext;
                        int i10 = baseVert + (s + 1) * sides + k;
                        int i11 = baseVert + (s + 1) * sides + kNext;
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    }
                }
            }

            for (int t = 0; t < tendrilCount; t++)
            {
                int tSeed = seed * 31 + t * 17;
                float ox = (StrataHash01(tSeed) - 0.5f) * spreadWidth;
                float oz = (StrataHash01(tSeed + 3) - 0.5f) * (spreadWidth * 0.65f);
                float mainLen = hangLength * Mathf.Lerp(0.72f, 1.15f, StrataHash01(tSeed + 5));
                float r0 = Mathf.Lerp(0.085f, 0.145f, StrataHash01(tSeed + 7));
                Vector3 rootOrigin = new Vector3(ox, 0.45f, oz);
                Vector3 mainDir = new Vector3((StrataHash01(tSeed + 9) - 0.5f) * 0.34f, -1.0f, (StrataHash01(tSeed + 11) - 0.5f) * 0.34f);
                BuildTubeTendril(rootOrigin, mainDir, mainLen, r0, 0.016f, 9, tSeed);

                // 每条主根在中段分叉出2条斜向外张的细枯须，还原概念图分叉悬垂根网！
                for (int fk = 0; fk < 2; fk++)
                {
                    int fSeed = tSeed + 101 + fk * 29;
                    float branchFrac = Mathf.Lerp(0.28f, 0.64f, fk * 0.7f + StrataHash01(fSeed) * 0.25f);
                    Vector3 forkStart = rootOrigin + mainDir.normalized * (mainLen * branchFrac);
                    Vector3 forkDir = new Vector3(
                        (fk == 0 ? 1f : -1f) * Mathf.Lerp(0.36f, 0.68f, StrataHash01(fSeed + 2)),
                        -0.82f,
                        (StrataHash01(fSeed + 4) - 0.5f) * 0.52f);
                    BuildTubeTendril(forkStart, forkDir, mainLen * Mathf.Lerp(0.40f, 0.58f, StrataHash01(fSeed + 6)), r0 * 0.58f, 0.012f, 6, fSeed);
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
            go.transform.position = topAnchorWorld;
            go.transform.rotation = rotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateDarkGnarledRootBarkMaterial();
            return go;
        }

        /// <summary>
        /// 采用图4获认可的高细节三维扫描雕刻岩崖模块（SM_cliff_01/02/03 与 SM_rock_02/03）四向轮换、高低进退错落拼装高真实感石壁：
        /// 支持逐点自定义崖顶高度曲线、斜向倾角与深渊三层接力下探至Y=-66米，彻底消除程序化水平条带复制感、平板黑墙外露及地面外山底悬空问题。
        /// </summary>
        private static GameObject BuildSculptedMultiTierRockCliffWall(
            Transform parent,
            string groupName,
            Vector3[] frontPts,
            Vector3 outwardNormalHint,
            float baseCrestHeight,
            float crestVariation,
            float pillarStepMeters,
            float diagonalRollDeg,
            float backingDepth,
            float bottomExtend,
            int seed,
            bool buildBackingCore = true,
            bool addToeCrags = true,
            bool spawnCrownFirs = false,
            Bounds[] keepOutBoxes = null,
            float[] perPointCrestHeights = null,
            bool archTiltTowardMidpoint = false,
            Action<GameObject> postClampCallback = null)
        {
            var wallGrp = CreateChildGroup(parent, groupName);
            if (frontPts == null || frontPts.Length < 2)
            {
                return wallGrp.gameObject;
            }

            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();
            Vector3 hintOut = new Vector3(outwardNormalHint.x, 0f, outwardNormalHint.z).normalized;
            if (hintOut.sqrMagnitude < 1e-4f)
            {
                hintOut = Vector3.forward;
            }

            // 1. 生成向后深缩3.15m且压低顶高2.4m的防漏光暗岩内核（仅封堵深缝背光，100%被前景高模雕刻SM_cliff完全遮蔽，绝不外露平板黑盒！）
            if (buildBackingCore)
            {
                var corePts = new Vector3[frontPts.Length];
                Vector3 runN = hintOut;
                float minPtCrest = baseCrestHeight;
                for (int i = 0; i < frontPts.Length; i++)
                {
                    if (perPointCrestHeights != null && i < perPointCrestHeights.Length)
                    {
                        minPtCrest = Mathf.Min(minPtCrest, perPointCrestHeights[i]);
                    }
                    Vector3 segT = (i < frontPts.Length - 1) ? (frontPts[i + 1] - frontPts[i]) : (frontPts[i] - frontPts[i - 1]);
                    segT.y = 0f;
                    if (segT.sqrMagnitude > 1e-5f)
                    {
                        segT.Normalize();
                        Vector3 cand = new Vector3(-segT.z, 0f, segT.x);
                        Vector3 refD = (i == 0) ? hintOut : runN;
                        if (Vector3.Dot(cand, refD) < 0f)
                        {
                            cand = -cand;
                        }
                        runN = cand;
                    }
                    corePts[i] = frontPts[i] - runN * ((bottomExtend >= 24.0f) ? 5.65f : 3.15f);
                }
                CreateClosedVolumetricCliffMassif(
                    wallGrp,
                    "CoA_Cliff_Core_" + groupName,
                    corePts,
                    hintOut,
                    defaultCrestHeight: (bottomExtend >= 24.0f) ? 2.5f : Mathf.Max(2.0f, minPtCrest * 0.72f - 1.5f),
                    sampleTerrainBackCrest: false,
                    maxProtrusionMeters: 0.25f,
                    backingDepthMeters: Mathf.Max(4.2f, backingDepth - 2.5f),
                    bottomExtendMeters: (bottomExtend >= 24.0f) ? Mathf.Max(bottomExtend, 64.0f) : (bottomExtend + 4.0f),
                    seed: seed + 17,
                    spawnLedgeTreesAndBoulders: false,
                    clampCrestToDefaultHeight: true);
            }

            (string path, float cardinalYaw)[] cliffPalette =
            {
                (DFE + "Nature/SM_cliff_01.prefab", 0f),
                (DFE + "Nature/SM_cliff_03.prefab", 90f),
                (DFE + "Nature/SM_cliff_02.prefab", 0f),
                (DFE + "Nature/SM_cliff_01.prefab", 180f),
                (DFE + "Nature/SM_cliff_03.prefab", 270f),
                (DFE + "Nature/SM_cliff_02.prefab", 90f),
                (DFE + "Nature/SM_cliff_01.prefab", 90f),
                (DFE + "Nature/SM_cliff_02.prefab", 180f),
                (DFE + "Nature/SM_cliff_03.prefab", 0f),
                (DFE + "Nature/SM_cliff_01.prefab", 270f)
            };
            string[] toePalette =
            {
                DFE + "Modular Pieces/SM_rock_02.prefab",
                DFE + "Modular Pieces/SM_rock_03.prefab"
            };

            var rawSizeCache = new Dictionary<string, Vector3>();
            Vector3 GetRawSize(string pPath)
            {
                if (rawSizeCache.TryGetValue(pPath, out Vector3 sz))
                {
                    return sz;
                }
                GameObject probe = PlaceAlignedPrefab(pPath, wallGrp, Vector3.zero, Quaternion.identity, Vector3.one, 0f, false);
                sz = new Vector3(10f, 12f, 10f);
                if (probe != null)
                {
                    if (TryComputeMeshWorldBounds(probe, out Bounds pb) && pb.size.x > 0.2f && pb.size.y > 0.2f && pb.size.z > 0.2f)
                    {
                        sz = pb.size;
                    }
                    UnityEngine.Object.DestroyImmediate(probe);
                }
                rawSizeCache[pPath] = sz;
                return sz;
            }

            bool EnforceKeepOut(GameObject inst, Vector3 outN)
            {
                if (inst == null || keepOutBoxes == null || keepOutBoxes.Length == 0)
                {
                    return true;
                }
                for (int pass = 0; pass < 4; pass++)
                {
                    if (!TryComputeMeshWorldBounds(inst, out Bounds rb))
                    {
                        return true;
                    }
                    bool hitAny = false;
                    for (int k = 0; k < keepOutBoxes.Length; k++)
                    {
                        Bounds kb = keepOutBoxes[k];
                        if (!rb.Intersects(kb))
                        {
                            continue;
                        }
                        hitAny = true;
                        // 仅严格沿石壁背向山体内部方向(-outN)退让，绝不侧推至半空造成浮空孤石！
                        Vector3 pushDir = -outN;
                        float ox = (rb.extents.x + kb.extents.x) - Mathf.Abs(rb.center.x - kb.center.x);
                        float oz = (rb.extents.z + kb.extents.z) - Mathf.Abs(rb.center.z - kb.center.z);
                        float pushDist = Mathf.Min(ox, oz) + 0.45f;
                        inst.transform.position += pushDir * pushDist;
                    }
                    if (!hitAny)
                    {
                        return true;
                    }
                }
                if (TryComputeMeshWorldBounds(inst, out Bounds finalB))
                {
                    for (int k = 0; k < keepOutBoxes.Length; k++)
                    {
                        if (finalB.Intersects(keepOutBoxes[k]))
                        {
                            UnityEngine.Object.DestroyImmediate(inst);
                            return false;
                        }
                    }
                }
                return true;
            }

            GameObject SpawnSculptedPillar(
                (string path, float cardinalYaw) spec,
                Vector3 anchorPos,
                Vector3 outN,
                float yawJit,
                float rollDeg,
                float targetW,
                float targetH,
                float targetD,
                float targetTopY,
                string instName)
            {
                Vector3 rawSz = GetRawSize(spec.path);
                bool qTurn = Mathf.Abs(Mathf.DeltaAngle(spec.cardinalYaw, 90f)) < 45f
                          || Mathf.Abs(Mathf.DeltaAngle(spec.cardinalYaw, -90f)) < 45f;
                Vector3 lScale = qTurn
                    ? new Vector3(targetD / rawSz.x, targetH / rawSz.y, targetW / rawSz.z)
                    : new Vector3(targetW / rawSz.x, targetH / rawSz.y, targetD / rawSz.z);

                Quaternion rot = Quaternion.LookRotation(outN, Vector3.up)
                               * Quaternion.Euler(Mathf.Clamp(rollDeg * 0.18f, -5f, 5f), spec.cardinalYaw + yawJit, rollDeg);

                GameObject go = PlaceAlignedPrefab(
                    spec.path,
                    wallGrp,
                    anchorPos - outN * (targetD * 0.45f) + new Vector3(0f, targetTopY - targetH * 0.5f, 0f),
                    rot,
                    lScale,
                    0.0f,
                    true,
                    instName);
                if (go == null)
                {
                    return null;
                }
                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = coldSlateMat;
                }
                if (TryComputeExactDirectionalExtremes(go, outN, out float fullMaxProj, out float curMaxY, out _))
                {
                    go.transform.position += new Vector3(0f, targetTopY - curMaxY, 0f);
                    if (bottomExtend >= 24.0f)
                    {
                        // 深渊外侧绝壁模式：按全高最大外凸极值对齐，严禁宽底座SM_cliff在半空向外撇出5米悬空平底裙边！
                        float tgtProj = anchorPos.x * outN.x + anchorPos.z * outN.z;
                        go.transform.position += outN * (tgtProj - fullMaxProj);
                    }
                }
                if (bottomExtend < 24.0f)
                {
                    float upperSpan = Mathf.Clamp(targetH * 0.48f, 3.5f, 9.5f);
                    if (TryComputeUpperBandDirectionalMax(go, outN, targetTopY - upperSpan, targetTopY - 0.15f, out float bandProj, out _, out _))
                    {
                        float tgtProj = anchorPos.x * outN.x + anchorPos.z * outN.z;
                        go.transform.position += outN * (tgtProj - bandProj);
                    }
                }
                if (!EnforceKeepOut(go, outN))
                {
                    return null;
                }
                postClampCallback?.Invoke(go);
                return go != null ? go : null;
            }

            // 2. 沿整条石壁曲线按pillarStepMeters不等距布置多级高低进退雕刻断崖柱与山根嵌合裂岩
            float totalArc = 0f;
            for (int i = 1; i < frontPts.Length; i++)
            {
                totalArc += Vector2.Distance(new Vector2(frontPts[i - 1].x, frontPts[i - 1].z), new Vector2(frontPts[i].x, frontPts[i].z));
            }
            int stationCount = Mathf.Max(2, Mathf.RoundToInt(totalArc / Mathf.Max(3.5f, pillarStepMeters)) + 1);
            Vector3 runningN = hintOut;

            for (int st = 0; st < stationCount; st++)
            {
                float normSt = st / (float)(stationCount - 1);
                float targetDist = normSt * totalArc;
                float acc = 0f;
                Vector3 stPos = frontPts[0];
                Vector3 stTang = (frontPts[1] - frontPts[0]);
                float localBaseCrest = baseCrestHeight;
                for (int seg = 0; seg < frontPts.Length - 1; seg++)
                {
                    float d = Vector2.Distance(new Vector2(frontPts[seg].x, frontPts[seg].z), new Vector2(frontPts[seg + 1].x, frontPts[seg + 1].z));
                    if (acc + d >= targetDist || seg == frontPts.Length - 2)
                    {
                        float t = d > 1e-4f ? Mathf.Clamp01((targetDist - acc) / d) : 0f;
                        stPos = Vector3.Lerp(frontPts[seg], frontPts[seg + 1], t);
                        stTang = frontPts[seg + 1] - frontPts[seg];
                        if (perPointCrestHeights != null && seg + 1 < perPointCrestHeights.Length)
                        {
                            localBaseCrest = Mathf.Lerp(perPointCrestHeights[seg], perPointCrestHeights[seg + 1], t);
                        }
                        break;
                    }
                    acc += d;
                }
                stTang.y = 0f;
                stTang = stTang.sqrMagnitude > 1e-5f ? stTang.normalized : Vector3.right;
                Vector3 candN = new Vector3(-stTang.z, 0f, stTang.x);
                Vector3 refDir = Mathf.Abs(Vector3.Dot(candN, hintOut)) > 0.25f ? hintOut : (st == 0 ? hintOut : runningN);
                if (Vector3.Dot(candN, refDir) < 0f)
                {
                    candN = -candN;
                }
                runningN = candN;

                int hSeed = seed * 41 + st * 23;
                bool useTightRim = (perPointCrestHeights != null);
                float[] heightRhythm = useTightRim
                    ? new[] { 1.03f, 0.94f, 1.00f, 0.92f, 1.04f, 0.96f }
                    : new[] { 1.04f, 0.78f, 0.96f, 0.74f, 1.06f, 0.84f };
                float hRatio = heightRhythm[st % heightRhythm.Length];
                float mainCrest = localBaseCrest * hRatio + (StrataHash01(hSeed) - 0.5f) * crestVariation;
                float mainTopY = stPos.y + Mathf.Max(2.2f, mainCrest);
                float depthJit = ((st % 3) - 1) * (useTightRim ? 0.24f : 0.65f) + (StrataHash01(hSeed + 3) - 0.5f) * 0.25f;
                // 严格采用图4获认可的宽厚块状岩柱比例（宽11.8m~15.6m，高宽比<=1.55，彻底杜绝细瘦圆锥石笋针！）
                float widthVal = Mathf.Max(11.8f, pillarStepMeters * Mathf.Lerp(2.05f, 2.38f, StrataHash01(hSeed + 5)));
                float localDiagRoll = archTiltTowardMidpoint
                    ? Mathf.Lerp(-Mathf.Abs(diagonalRollDeg), +Mathf.Abs(diagonalRollDeg) * 0.82f, Smoothstep(0.35f, 0.72f, normSt))
                    : diagonalRollDeg;
                float rollVal = localDiagRoll + ((st % 3) - 1) * 2.8f;
                float yawJit = (StrataHash01(hSeed + 7) - 0.5f) * 16f;

                float topTierDrop = (bottomExtend >= 24.0f) ? (28.0f + (st % 3) * 4.5f) : Mathf.Min(12.5f, bottomExtend);
                float visSpan = mainTopY - stPos.y;
                var pSpec = cliffPalette[(st * 3 + seed) % cliffPalette.Length];

                if (visSpan > 15.2f)
                {
                    // 高于15.2m的峭壁（如C形路靠山内壁）上下两级岩柱均直插路面基岩以下，彻底杜绝上层冠岩柱在+8m半空露出水平平底切面！
                    float lowerTopY = stPos.y + visSpan * 0.62f + 1.4f;
                    SpawnSculptedPillar(
                        pSpec,
                        stPos + runningN * depthJit,
                        runningN,
                        yawJit,
                        rollVal,
                        widthVal * 1.04f,
                        (lowerTopY - stPos.y) + topTierDrop,
                        Mathf.Min(11.5f, backingDepth * 0.92f),
                        lowerTopY,
                        $"崖唇嵌合岩_{groupName}_下层主岩柱_{st + 1}");

                    var upperSpec = cliffPalette[(st * 3 + seed + 4) % cliffPalette.Length];
                    SpawnSculptedPillar(
                        upperSpec,
                        stPos + runningN * (depthJit - 0.95f) + stTang * ((st % 2 == 0 ? 1f : -1f) * 0.85f),
                        runningN,
                        -yawJit * 0.85f,
                        rollVal * 0.85f,
                        widthVal * 1.08f,
                        (mainTopY - stPos.y) + topTierDrop,
                        Mathf.Min(11.8f, backingDepth * 0.96f),
                        mainTopY,
                        $"崖唇嵌合岩_{groupName}_上层冠岩柱_{st + 1}");
                }
                else
                {
                    SpawnSculptedPillar(
                        pSpec,
                        stPos + runningN * depthJit,
                        runningN,
                        yawJit,
                        rollVal,
                        widthVal,
                        visSpan + topTierDrop,
                        Mathf.Min(11.2f, backingDepth * 0.90f),
                        mainTopY,
                        $"崖唇嵌合岩_{groupName}_主石柱_{st + 1}");
                }

                // 当bottomExtend>=24m（位于地面外的深渊绝壁）时，自动向下接力叠筑宽厚中层(-8.5..-42.5m)与深渊层(-31.5..-69.5m)高模雕刻断崖，下层逐级微扩完全承托上层底端，100%消除山底悬空与平底裙边！
                if (bottomExtend >= 24.0f)
                {
                    var midAbyssSpec = cliffPalette[(st * 3 + seed + 2) % cliffPalette.Length];
                    SpawnSculptedPillar(
                        midAbyssSpec,
                        stPos + runningN * (depthJit * 0.6f + 0.68f) + stTang * ((st % 2 == 0 ? 1f : -1f) * 0.85f),
                        runningN,
                        -yawJit * 0.8f,
                        rollVal * 0.5f,
                        Mathf.Max(14.8f, widthVal * 1.24f),
                        34.0f,
                        Mathf.Min(12.2f, backingDepth * 0.94f),
                        stPos.y - 8.5f,
                        $"崖唇嵌合岩_{groupName}_中深渊接力柱_{st + 1}");

                    if (bottomExtend >= 36.0f)
                    {
                        var deepAbyssSpec = cliffPalette[(st * 3 + seed + 7) % cliffPalette.Length];
                        SpawnSculptedPillar(
                            deepAbyssSpec,
                            stPos + runningN * (depthJit * 0.4f + 1.15f),
                            runningN,
                            yawJit * 0.7f,
                            -rollVal * 0.4f,
                            Mathf.Max(16.2f, widthVal * 1.34f),
                            38.0f,
                            Mathf.Min(12.8f, backingDepth * 0.98f),
                            stPos.y - 31.5f,
                            $"崖唇嵌合岩_{groupName}_万丈深渊托底柱_{st + 1}");
                    }
                }

                // 低凹槽位后方补立退台雕刻峰冠（在B1马蹄形崖唇模式下精准对齐林地边缘，绝不突兀冒高！）
                float crownTopY = stPos.y + localBaseCrest * (useTightRim ? 1.02f : 1.05f) + StrataHash01(hSeed + 11) * (crestVariation * 0.5f);
                if (hRatio < (useTightRim ? 0.98f : 0.90f))
                {
                    var backSpec = cliffPalette[(st * 3 + seed + 5) % cliffPalette.Length];
                    SpawnSculptedPillar(
                        backSpec,
                        stPos - runningN * 1.85f + stTang * 1.1f,
                        runningN,
                        -yawJit,
                        rollVal * 0.85f,
                        widthVal * 1.14f,
                        Mathf.Min(18.5f, (crownTopY - stPos.y) + 3.5f),
                        Mathf.Min(11.6f, backingDepth * 0.95f),
                        crownTopY,
                        $"崖唇嵌合岩_{groupName}_退台高冠_{st + 1}");
                }

                // 山根低处嵌合裂岩块（仅贴地半埋并内收0.25m，彻底取消半腰外凸圆石块，杜绝图1左右突兀鼓包！）
                if (addToeCrags && st > 1 && st < stationCount - 2)
                {
                    string toePath = toePalette[(st + seed) % toePalette.Length];
                    Vector3 rawToe = GetRawSize(toePath);
                    float toeH = Mathf.Clamp(localBaseCrest * 0.22f, 2.0f, 4.2f);
                    float toeW = pillarStepMeters * 0.82f;
                    Vector3 toeScale = new Vector3(toeW / rawToe.x, toeH / rawToe.y, (toeW * 0.78f) / rawToe.z);
                    Quaternion toeRot = Quaternion.LookRotation(runningN, Vector3.up) * Quaternion.Euler(rollVal * 0.25f, (st * 90f) % 360f + yawJit, rollVal * 0.55f);
                    GameObject toeGo = PlaceAlignedPrefab(toePath, wallGrp, stPos + runningN * (depthJit - 0.25f) + stTang * 1.05f, toeRot, toeScale, 0.85f, true, $"崖唇嵌合岩_{groupName}_山根裂岩_{st + 1}");
                    if (toeGo != null)
                    {
                        foreach (MeshRenderer mr in toeGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.sharedMaterial = coldSlateMat;
                        }
                        if (TryComputeExactDirectionalExtremes(toeGo, runningN, out float toeProj, out float toeMaxY, out _))
                        {
                            float tgtToeProj = (stPos.x + runningN.x * (depthJit - 0.25f)) * runningN.x + (stPos.z + runningN.z * (depthJit - 0.25f)) * runningN.z;
                            toeGo.transform.position += runningN * (tgtToeProj - toeProj);
                            if (toeMaxY > mainTopY - 1.5f)
                            {
                                toeGo.transform.position -= new Vector3(0f, toeMaxY - (mainTopY - 1.5f), 0f);
                            }
                        }
                        postClampCallback?.Invoke(toeGo);
                        EnforceKeepOut(toeGo, runningN);
                    }
                }

                if (spawnCrownFirs && st > 0 && st < stationCount - 1)
                {
                    Physics.SyncTransforms();
                    Vector3 firProbeXZ = stPos - runningN * (2.6f + (st % 2) * 1.6f);
                    float topSearchY = Mathf.Max(crownTopY, mainTopY) + 10.0f;
                    if (Physics.Raycast(new Vector3(firProbeXZ.x, topSearchY, firProbeXZ.z), Vector3.down, out RaycastHit firHit, 32.0f, ~0, QueryTriggerInteraction.Ignore)
                        && firHit.normal.y >= 0.48f)
                    {
                        PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", wallGrp, firHit.point, Quaternion.Euler(0f, st * 67f, 0f), Vector3.one * (1.08f + (st % 3) * 0.14f), 0.95f, false);
                    }
                }
            }

            return wallGrp.gameObject;
        }

        /// <summary>
        /// 沿临渊路面或石台外唇正下方构建全深度三层交错高模雕刻深渊悬崖（上层0..-22m、中层-17..-44m、深层-39..-66m全覆盖）；
        /// 当 buildAbyssCore 为 false 时跳过内侧 CoA_Cliff_AbyssCore 封闭体块生成，避免在石像圆形场地外侧探出多余外围岩石壳体。
        /// </summary>
        private static GameObject BuildSculptedAbyssDropCliffRim(
            Transform parent,
            string groupName,
            Vector3[] brinkPts,
            Vector3 outwardNormalHint,
            float stepMeters,
            float topClearanceBelowBrink,
            float dropDepth,
            int seed,
            bool buildAbyssCore = true)
        {
            var rimGrp = CreateChildGroup(parent, groupName);
            if (brinkPts == null || brinkPts.Length < 2)
            {
                return rimGrp.gameObject;
            }

            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();
            Vector3 hintOut = new Vector3(outwardNormalHint.x, 0f, outwardNormalHint.z).normalized;
            float fullAbyssDrop = Mathf.Max(dropDepth, 64.0f);
            Vector3 runN = hintOut;

            // 1. 按需生成内收4.45m并直贯Y=-72m海底的深渊防漏光实心内核；石像半圆场地已由用户确认移除该外围壳体，传入buildAbyssCore=false永久跳过
            if (buildAbyssCore)
            {
                var corePts = new Vector3[brinkPts.Length];
                for (int i = 0; i < brinkPts.Length; i++)
                {
                    Vector3 segT = (i < brinkPts.Length - 1) ? (brinkPts[i + 1] - brinkPts[i]) : (brinkPts[i] - brinkPts[i - 1]);
                    segT.y = 0f;
                    if (segT.sqrMagnitude > 1e-5f)
                    {
                        segT.Normalize();
                        Vector3 cand = new Vector3(-segT.z, 0f, segT.x);
                        if (Vector3.Dot(cand, i == 0 ? hintOut : runN) < 0f) cand = -cand;
                        runN = cand;
                    }
                    corePts[i] = brinkPts[i] - runN * 4.45f + Vector3.down * fullAbyssDrop;
                }
                CreateClosedVolumetricCliffMassif(
                    rimGrp,
                    "CoA_Cliff_AbyssCore_" + groupName,
                    corePts,
                    hintOut,
                    defaultCrestHeight: fullAbyssDrop - 1.85f,
                    sampleTerrainBackCrest: false,
                    maxProtrusionMeters: 0.25f,
                    backingDepthMeters: 8.5f,
                    bottomExtendMeters: 18.0f,
                    seed: seed + 13,
                    spawnLedgeTreesAndBoulders: false,
                    clampCrestToDefaultHeight: true);
            }

            string[] cliffMods =
            {
                DFE + "Nature/SM_cliff_02.prefab",
                DFE + "Nature/SM_cliff_03.prefab",
                DFE + "Nature/SM_cliff_01.prefab",
                DFE + "Nature/SM_cliff_03.prefab",
                DFE + "Nature/SM_cliff_02.prefab",
                DFE + "Nature/SM_cliff_01.prefab"
            };

            // 仿照左山（BuildSculptedMultiTierRockCliffWall）做法：实测每个SM_cliff预制体在90度轮换朝向下的原始包围盒尺寸并归一化为真实米制宽厚岩柱，彻底根除SM_cliff_02半空外撇平底裙边与SM_cliff_01细竹竿透光缝！
            var rawBoundsCache = new Dictionary<string, Vector3>();
            Vector3 GetRotatedRawSize(string modPath, int yawQuarter)
            {
                string key = modPath + "#" + (yawQuarter & 3);
                if (rawBoundsCache.TryGetValue(key, out Vector3 cached))
                {
                    return cached;
                }
                GameObject probe = PlaceAlignedPrefab(modPath, rimGrp, Vector3.zero, Quaternion.Euler(0f, (yawQuarter & 3) * 90f, 0f), Vector3.one, 0f, false);
                Vector3 sz = new Vector3(6f, 8f, 6f);
                if (probe != null)
                {
                    if (TryComputeMeshWorldBounds(probe, out Bounds pb) && pb.size.x > 0.2f && pb.size.y > 0.2f && pb.size.z > 0.2f)
                    {
                        sz = pb.size;
                    }
                    UnityEngine.Object.DestroyImmediate(probe);
                }
                rawBoundsCache[key] = sz;
                return sz;
            }

            float effStep = Mathf.Clamp(stepMeters, 3.2f, 4.8f);
            float totalArc = 0f;
            for (int i = 1; i < brinkPts.Length; i++)
            {
                totalArc += Vector2.Distance(new Vector2(brinkPts[i - 1].x, brinkPts[i - 1].z), new Vector2(brinkPts[i].x, brinkPts[i].z));
            }
            int count = Mathf.Max(3, Mathf.RoundToInt(totalArc / effStep) + 1);
            runN = hintOut;

            void PlaceAbyssMetricTierModule(
                string modPath,
                int yawQuarter,
                float yawJitDeg,
                float rollDeg,
                Vector3 refPt,
                Vector3 outDir,
                Vector3 targetMeters,
                float outMaxAllowOffset,
                float targetTopY,
                bool alignUpperRimBand,
                string tag)
            {
                Vector3 rawSz = GetRotatedRawSize(modPath, yawQuarter);
                Vector3 metricScale = new Vector3(
                    targetMeters.x / rawSz.x,
                    targetMeters.y / rawSz.y,
                    targetMeters.z / rawSz.z);
                Quaternion worldRot = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(0f, (yawQuarter & 3) * 90f + yawJitDeg, rollDeg);

                GameObject go = PlaceAlignedPrefab(modPath, rimGrp, refPt - outDir * (targetMeters.z * 0.45f) + Vector3.down * targetMeters.y, worldRot, metricScale, 0.0f, true, tag);
                if (go == null) return;
                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = coldSlateMat;
                }
                if (TryComputeExactDirectionalExtremes(go, outDir, out float fullMaxOut, out float curTopY, out _))
                {
                    go.transform.position += new Vector3(0f, targetTopY - curTopY, 0f);
                    float refProj = refPt.x * outDir.x + refPt.z * outDir.z;
                    if (alignUpperRimBand && TryComputeUpperBandDirectionalMax(go, outDir, targetTopY - 6.8f, targetTopY - 0.10f, out float rimBandOut, out _, out _))
                    {
                        // 上层扶壁顶部6.8m紧咬崖唇路缘呈现饱满雕刻岩棱，同时限制全高最外凸不超出+0.98m以便被第二层深渊接力柱完整包托！
                        float shift = (refProj + outMaxAllowOffset) - rimBandOut;
                        float maxAllowedFull = refProj + 0.98f;
                        if (fullMaxOut + shift > maxAllowedFull)
                        {
                            shift = maxAllowedFull - fullMaxOut;
                        }
                        go.transform.position += outDir * shift;
                    }
                    else
                    {
                        go.transform.position += outDir * ((refProj + outMaxAllowOffset) - fullMaxOut);
                    }
                }
            }

            for (int k = 0; k < count; k++)
            {
                float targetDist = (k / (float)(count - 1)) * totalArc;
                float acc = 0f;
                Vector3 bp = brinkPts[0];
                Vector3 bt = brinkPts[1] - brinkPts[0];
                for (int seg = 0; seg < brinkPts.Length - 1; seg++)
                {
                    float d = Vector2.Distance(new Vector2(brinkPts[seg].x, brinkPts[seg].z), new Vector2(brinkPts[seg + 1].x, brinkPts[seg + 1].z));
                    if (acc + d >= targetDist || seg == brinkPts.Length - 2)
                    {
                        float t = d > 1e-4f ? Mathf.Clamp01((targetDist - acc) / d) : 0f;
                        bp = Vector3.Lerp(brinkPts[seg], brinkPts[seg + 1], t);
                        bt = brinkPts[seg + 1] - brinkPts[seg];
                        break;
                    }
                    acc += d;
                }
                bt.y = 0f;
                bt = bt.sqrMagnitude > 1e-5f ? bt.normalized : Vector3.right;
                Vector3 candN = new Vector3(-bt.z, 0f, bt.x);
                if (Vector3.Dot(candN, k == 0 ? hintOut : runN) < 0f) candN = -candN;
                runN = candN;

                float wBase = Mathf.Max(12.8f, effStep * 2.60f);

                // 第一层（0..-36.5m）：顶部紧咬崖唇展现粗犷高模岩石凹凸，底端深插至-36.5m并被第二层完整包托！
                PlaceAbyssMetricTierModule(
                    cliffMods[(k + seed) % cliffMods.Length],
                    yawQuarter: k % 4,
                    yawJitDeg: (k % 2 == 0) ? 8f : -9f,
                    rollDeg: (k % 3 - 1) * 2.4f,
                    refPt: bp,
                    outDir: runN,
                    targetMeters: new Vector3(wBase + (k % 2) * 1.6f, 36.5f, 10.8f),
                    outMaxAllowOffset: 0.16f + (k % 2) * 0.16f,
                    targetTopY: bp.y - topClearanceBelowBrink - (k % 3) * 0.10f,
                    alignUpperRimBand: true,
                    tag: $"崖唇嵌合岩_{groupName}_上层扶壁_{k + 1}");

                // 第二层（-11.5..-47.5m，中深渊接力柱）：与第一层重叠25米并向外自然微扩至+1.18..1.62m，严密承托上层底端，零悬空切底！
                PlaceAbyssMetricTierModule(
                    cliffMods[(k * 2 + seed + 3) % cliffMods.Length],
                    yawQuarter: (k + 2) % 4,
                    yawJitDeg: -7f + (k % 3) * 6f,
                    rollDeg: -2.2f,
                    refPt: bp + bt * ((k % 2 == 0 ? 1f : -1f) * 0.85f),
                    outDir: runN,
                    targetMeters: new Vector3(wBase + 2.4f, 36.0f, 11.8f),
                    outMaxAllowOffset: 1.18f + (k % 3) * 0.22f,
                    targetTopY: bp.y - 11.5f - (k % 2) * 1.1f,
                    alignUpperRimBand: false,
                    tag: $"崖唇嵌合岩_{groupName}_中层深渊阶_{k + 1}");

                // 第三层（-31.5..-69.5m，万丈深渊托底柱）：与第二层重叠16米并直贯Y=-70m迷雾谷底，与左山深渊效果100%统一！
                PlaceAbyssMetricTierModule(
                    cliffMods[(k * 3 + seed + 5) % cliffMods.Length],
                    yawQuarter: (k + 1) % 4,
                    yawJitDeg: 9f - (k % 2) * 16f,
                    rollDeg: 2.2f,
                    refPt: bp,
                    outDir: runN,
                    targetMeters: new Vector3(wBase + 4.0f, 38.0f, 12.8f),
                    outMaxAllowOffset: 1.78f + (k % 2) * 0.26f,
                    targetTopY: bp.y - 31.5f - (k % 3) * 1.2f,
                    alignUpperRimBand: false,
                    tag: $"崖唇嵌合岩_{groupName}_底层万丈山根_{k + 1}");
            }

            return rimGrp.gameObject;
        }

        /// <summary>
        /// 按定稿方案2四视角原概念图构建自C形悬崖路内侧陡壁斜向上方30度挑出路面上空的天然雕刻叠层鹰嘴巨岩（CoA_Cliff_CCurveSignatureCantileverBrow）：
        /// 复用与内侧山壁完全同源的三块高模雕刻岩石（SM_cliff_01/02/03）压扁叠合为上中下三层错缝劈裂板岩楔，宽底座深埋入实心山体内部4.8米以上（100%零平底外露），天然尖削岩峰悬挑于积水弯道上空供垂空枯根吸附。
        /// </summary>
        private static GameObject BuildSculptedCantileverRockBrow(
            Transform parent,
            string objName,
            Vector3 wallRootWorld,
            Vector3 roadOutwardDirXZ,
            Vector3 roadForwardDirXZ)
        {
            Vector3 outXZ = new Vector3(roadOutwardDirXZ.x, 0f, roadOutwardDirXZ.z).normalized;
            Vector3 fwdXZ = new Vector3(roadForwardDirXZ.x, 0f, roadForwardDirXZ.z).normalized;
            if (fwdXZ.sqrMagnitude < 1e-4f)
            {
                fwdXZ = new Vector3(-outXZ.z, 0f, outXZ.x);
            }

            Vector3 thrustDir = (outXZ * 0.84f + fwdXZ * 0.45f + Vector3.up * 0.56f).normalized;
            Vector3 widthAxis = Vector3.Cross(Vector3.up, thrustDir).normalized;
            Vector3 thickAxis = Vector3.Cross(thrustDir, widthAxis).normalized;

            var holder = new GameObject(objName);
            holder.transform.SetParent(parent, false);
            holder.transform.position = Vector3.zero;
            holder.transform.rotation = Quaternion.identity;

            Material cliffMat = GetOrCreateSculptedCliffModuleMaterial();

            void AddSculptedSlateLayer(string prefabPath, string subName, float cardinalYaw, Vector3 localBaseOffset, Vector3 targetSize)
            {
                var slabNode = new GameObject(subName);
                slabNode.transform.SetParent(holder.transform, false);
                slabNode.transform.localPosition = localBaseOffset;
                slabNode.transform.localRotation = Quaternion.identity;

                GameObject rockInst = PlaceAlignedPrefab(
                    prefabPath,
                    slabNode.transform,
                    localBaseOffset,
                    Quaternion.Euler(0f, cardinalYaw, 0f),
                    Vector3.one,
                    0f,
                    true,
                    subName + "_Mesh");
                if (rockInst == null)
                {
                    return;
                }
                foreach (MeshRenderer mr in rockInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = cliffMat;
                }
                if (TryComputeMeshWorldBounds(rockInst, out Bounds rb) && rb.size.x > 0.2f && rb.size.y > 0.2f && rb.size.z > 0.2f)
                {
                    rockInst.transform.position += new Vector3(
                        localBaseOffset.x - rb.center.x,
                        localBaseOffset.y - rb.min.y,
                        localBaseOffset.z - rb.center.z);
                    slabNode.transform.localScale = new Vector3(
                        targetSize.x / rb.size.x,
                        targetSize.y / rb.size.y,
                        targetSize.z / rb.size.z);
                }
            }

            // 中层主鹰嘴巨岩（伸出山壁约9.4m，末端收束为天然雕刻鹰嘴岩尖）+ 下层斜托板岩阶 + 上层叠压裂岩冠
            AddSculptedSlateLayer(DFE + "Nature/SM_cliff_01.prefab", "CoA_Cliff_EagleBeak_MainPlate", 0f, new Vector3(0.0f, -4.8f, 0.0f), new Vector3(7.5f, 14.2f, 2.85f));
            AddSculptedSlateLayer(DFE + "Nature/SM_cliff_03.prefab", "CoA_Cliff_EagleBeak_LowerCorbel", 90f, new Vector3(0.35f, -5.2f, -0.92f), new Vector3(6.6f, 11.6f, 2.35f));
            AddSculptedSlateLayer(DFE + "Nature/SM_cliff_02.prefab", "CoA_Cliff_EagleBeak_UpperCap", 180f, new Vector3(-0.30f, -4.6f, 0.84f), new Vector3(5.8f, 10.8f, 2.05f));

            holder.transform.position = wallRootWorld;
            holder.transform.rotation = Quaternion.LookRotation(thickAxis, thrustDir);
            return holder;
        }

        /// <summary>构建内收于高模雕刻岩壁顶缘后方的青苔冷杉林地表收口桥接带（正面100%由高模SM_cliff自然岩石呈现，顶部无缝过渡至青苔林地Terrain，零漏光零双台阶！）。</summary>
        private static GameObject CreateRecessedMossForestRimBridge(
            Transform parent,
            string objName,
            string assetKey,
            Vector3[] frontPts,
            float[] absCrestYs,
            Vector3 outwardNormalHint,
            float backDepth = 8.5f)
        {
            if (frontPts == null || frontPts.Length < 2) return null;
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_MossRimBridge_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_MossRimBridge_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var strata = new List<Vector4>();
            var cols = new List<Color>();
            var tris = new List<int>();

            Vector3 hint = new Vector3(outwardNormalHint.x, 0f, outwardNormalHint.z).normalized;
            Vector3 runN = hint;
            int n = frontPts.Length;
            var outNs = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = (i < n - 1) ? (frontPts[i + 1] - frontPts[i]) : (frontPts[i] - frontPts[i - 1]);
                d.y = 0f;
                Vector3 cand = d.sqrMagnitude > 1e-5f ? new Vector3(-d.normalized.z, 0f, d.normalized.x) : hint;
                Vector3 refD = Mathf.Abs(Vector3.Dot(cand, hint)) > 0.25f ? hint : (i == 0 ? hint : runN);
                if (Vector3.Dot(cand, refD) < 0f) cand = -cand;
                runN = cand;
                outNs[i] = cand;
            }

            float arc = 0f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) arc += Vector2.Distance(new Vector2(frontPts[i - 1].x, frontPts[i - 1].z), new Vector2(frontPts[i].x, frontPts[i].z));
                Vector3 outN = outNs[i];
                float cy = (absCrestYs != null && i < absCrestYs.Length) ? absCrestYs[i] : (frontPts[i].y + 11.8f);

                Vector3 p0 = new Vector3(frontPts[i].x, cy - 0.85f, frontPts[i].z) - outN * 2.25f;
                Vector3 p1 = new Vector3(frontPts[i].x, cy + 0.04f, frontPts[i].z) - outN * 4.85f;
                p1.y = Mathf.Max(cy - 0.05f, EvaluateWorldHeight(p1.x, p1.z) + 0.06f);
                Vector3 p2 = new Vector3(frontPts[i].x, cy, frontPts[i].z) - outN * backDepth;
                p2.y = EvaluateWorldHeight(p2.x, p2.z) - 0.85f;
                Vector3 p3 = new Vector3(frontPts[i].x, frontPts[i].y - 8.0f, frontPts[i].z) - outN * backDepth;

                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                strata.Add(new Vector4(arc, 0.8f, 0.2f, 2.8f));
                strata.Add(new Vector4(arc, 1.0f, 0.4f, 2.8f));
                strata.Add(new Vector4(arc, 1.4f, 0.8f, 2.8f));
                strata.Add(new Vector4(arc, 0.5f, 0.5f, 2.6f));
                cols.Add(new Color(0.88f, 0.52f, 0f, 0.25f));
                cols.Add(new Color(0.92f, 0.52f, 0f, 1.0f));
                cols.Add(new Color(0.78f, 0.50f, 0f, 1.0f));
                cols.Add(new Color(0.55f, 0.48f, 0f, 0.0f));
            }

            for (int i = 0; i < n - 1; i++)
            {
                for (int r = 0; r < 3; r++)
                {
                    int a = i * 4 + r;
                    int b = (i + 1) * 4 + r;
                    int c = (i + 1) * 4 + r + 1;
                    int d = i * 4 + r + 1;
                    Vector3 crs = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (crs.sqrMagnitude < 1e-7f) continue;
                    if (Vector3.Dot(crs, Vector3.up - outNs[i] * 0.25f) >= 0f)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(b);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(1, strata);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 构建连续无接缝、沿倾斜地质层理自带硬边折角上挑石阶与深暗岩缝的高精度板岩峭壁网格（专用于山巅B1马蹄形环抱岩壁、C形贴山悬崖路连续靠山内壁及外侧临渊绝壁）：
        /// 水平方向共享顶点消除0.74米多边形竖棱，垂直方向沿倾斜岩层挑台唇口与底缝分离硬边法线，使每层斜向板岩台面真实朝天受光（N.y≈0.88），1:1还原概念图B1特写中的冷灰阶梯层岩质感。
        /// </summary>
        private static GameObject CreateContinuousStratifiedCliffRibbonMesh(
            Transform parent,
            string objName,
            string assetKey,
            Vector3[] controlFootPts,
            float[] controlCrestHeights,
            float fallbackCrestHeight,
            Vector3 outwardNormalHint,
            float bottomDropBelowFoot,
            float maxLedgeProtrusion,
            float crestCapDepth,
            float beddingDipPerMeter,
            bool mossOnCrestCap,
            int seed,
            float archCrestArcRatio = -1f)
        {
            if (controlFootPts == null || controlFootPts.Length < 2)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            string meshName = "CoA_StratifiedRibbon_" + assetKey;
            string meshPath = GeneratedMeshDir + "/" + meshName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = meshName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;

            // 1. 准备控制点与对应崖顶相对高度，执行2轮Chaikin圆角细分使整条悬崖弧线丝滑连续无折角
            var curPts = new List<Vector3>(controlFootPts);
            var curHeights = new List<float>(controlFootPts.Length);
            for (int i = 0; i < controlFootPts.Length; i++)
            {
                float ch = (controlCrestHeights != null && i < controlCrestHeights.Length) ? controlCrestHeights[i] : fallbackCrestHeight;
                curHeights.Add(Mathf.Max(2.0f, ch));
            }
            for (int pass = 0; pass < 2; pass++)
            {
                if (curPts.Count < 3)
                {
                    break;
                }
                var nextPts = new List<Vector3>(curPts.Count * 2) { curPts[0] };
                var nextH = new List<float>(curHeights.Count * 2) { curHeights[0] };
                for (int i = 0; i < curPts.Count - 1; i++)
                {
                    Vector3 a = curPts[i];
                    Vector3 b = curPts[i + 1];
                    float ha = curHeights[i];
                    float hb = curHeights[i + 1];
                    if (i > 0)
                    {
                        nextPts.Add(Vector3.Lerp(a, b, 0.25f));
                        nextH.Add(Mathf.Lerp(ha, hb, 0.25f));
                    }
                    if (i < curPts.Count - 2)
                    {
                        nextPts.Add(Vector3.Lerp(a, b, 0.75f));
                        nextH.Add(Mathf.Lerp(ha, hb, 0.75f));
                    }
                }
                nextPts.Add(curPts[curPts.Count - 1]);
                nextH.Add(curHeights[curHeights.Count - 1]);
                curPts = nextPts;
                curHeights = nextH;
            }

            // 2. 按0.76m均匀水平弧长采样并平滑外法线
            var cumArc = new float[curPts.Count];
            float totalLen = 0f;
            for (int i = 1; i < curPts.Count; i++)
            {
                totalLen += Mathf.Max(0.02f, Vector2.Distance(new Vector2(curPts[i - 1].x, curPts[i - 1].z), new Vector2(curPts[i].x, curPts[i].z)));
                cumArc[i] = totalLen;
            }
            if (totalLen < 0.8f)
            {
                return null;
            }

            int nCols = Mathf.Clamp(Mathf.RoundToInt(totalLen / 0.76f), 6, 480);
            var stFoot = new Vector3[nCols + 1];
            var stCrest = new float[nCols + 1];
            var stArc = new float[nCols + 1];
            var rawOutN = new Vector3[nCols + 1];

            Vector3 hintXZ = new Vector3(outwardNormalHint.x, 0f, outwardNormalHint.z);
            hintXZ = hintXZ.sqrMagnitude > 1e-5f ? hintXZ.normalized : Vector3.forward;
            Vector3 runN = hintXZ;

            int segCursor = 0;
            for (int c = 0; c <= nCols; c++)
            {
                float s = (c / (float)nCols) * totalLen;
                stArc[c] = s;
                while (segCursor < curPts.Count - 2 && cumArc[segCursor + 1] < s)
                {
                    segCursor++;
                }
                float segSpan = Mathf.Max(0.01f, cumArc[segCursor + 1] - cumArc[segCursor]);
                float t = Mathf.Clamp01((s - cumArc[segCursor]) / segSpan);
                stFoot[c] = Vector3.Lerp(curPts[segCursor], curPts[segCursor + 1], t);
                stCrest[c] = Mathf.Lerp(curHeights[segCursor], curHeights[segCursor + 1], t);

                Vector3 d = curPts[segCursor + 1] - curPts[segCursor];
                d.y = 0f;
                Vector3 tang = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.right;
                Vector3 cand = new Vector3(-tang.z, 0f, tang.x);
                if (Vector3.Dot(cand, c == 0 ? hintXZ : runN) < 0f)
                {
                    cand = -cand;
                }
                runN = cand;
                rawOutN[c] = cand;
            }

            var stOutN = new Vector3[nCols + 1];
            for (int c = 0; c <= nCols; c++)
            {
                Vector3 sum = Vector3.zero;
                for (int k = Mathf.Max(0, c - 3); k <= Mathf.Min(nCols, c + 3); k++)
                {
                    sum += rawOutN[k];
                }
                sum.y = 0f;
                stOutN[c] = sum.sqrMagnitude > 1e-5f ? sum.normalized : rawOutN[c];
            }

            float ValNoise1D(float x, int sOff)
            {
                int xi = Mathf.FloorToInt(x);
                float xf = x - xi;
                float u = xf * xf * (3f - 2f * xf);
                float a = StrataHash01(xi * 73 + sOff * 37 + seed * 13);
                float b = StrataHash01((xi + 1) * 73 + sOff * 37 + seed * 13);
                return Mathf.Lerp(a, b, u);
            }

            // 3. 计算每列的底高、崖顶高与地质倾斜层位移（当指定archCrestArcRatio时，岩层从左侧斜向上升拱起托住中央三尖拱祭坛、右侧缓倾至北教堂，1:1匹配B1特写！）
            const float bedSpacing = 2.18f;
            var colYBot = new float[nCols + 1];
            var colYTop = new float[nCols + 1];
            var colDipShift = new float[nCols + 1];
            var colMacroOut = new float[nCols + 1];

            float minRelBedY = float.MaxValue;
            float maxRelBedY = float.MinValue;
            float peakArc = archCrestArcRatio > 0f ? (totalLen * archCrestArcRatio) : -1f;

            for (int c = 0; c <= nCols; c++)
            {
                float s = stArc[c];
                float rimWave = (mossOnCrestCap ? 0.22f : 0.14f) * (ValNoise1D(s * 0.16f, 301) - 0.5f) * 2f;
                float yTop = stFoot[c].y + stCrest[c] + rimWave;
                float yBot = stFoot[c].y - bottomDropBelowFoot;
                colYBot[c] = yBot;
                colYTop[c] = yTop;

                float foldWarp = 1.15f * (ValNoise1D(s * 0.085f, 19) - 0.5f)
                               + 0.42f * (ValNoise1D(s * 0.22f, 43) - 0.5f);
                float trendShift;
                if (peakArc > 0f)
                {
                    // 左侧岩层以+0.135斜率向中央祭坛攀升（完全对应附图5左下至右上斜升层岩！），越过中央祭坛后以-0.095缓倾收向北教堂左塔
                    float ds = s - peakArc;
                    float asymDist = ds < 0f ? (-ds * 0.135f) : (ds * 0.095f);
                    float smoothArch = Mathf.Sqrt(asymDist * asymDist + 0.35f * 0.35f) - 0.35f;
                    trendShift = -smoothArch;
                }
                else
                {
                    trendShift = s * beddingDipPerMeter;
                }
                float dipShift = trendShift + foldWarp;
                colDipShift[c] = dipShift;
                colMacroOut[c] = (ValNoise1D(s * 0.10f, 107) - 0.42f) * (maxLedgeProtrusion * 0.52f)
                               + (ValNoise1D(s * 0.24f, 211) - 0.50f) * (maxLedgeProtrusion * 0.28f);

                minRelBedY = Mathf.Min(minRelBedY, yBot - dipShift);
                maxRelBedY = Mathf.Max(maxRelBedY, yTop - dipShift);
            }

            int bStart = Mathf.FloorToInt(minRelBedY / bedSpacing) - 1;
            int bEnd = Mathf.CeilToInt(maxRelBedY / bedSpacing) + 1;
            int bedCount = Mathf.Clamp(bEnd - bStart + 1, 4, 42);

            var verts = new List<Vector3>((nCols + 1) * (bedCount * 5 + 6));
            var strataList = new List<Vector4>((nCols + 1) * (bedCount * 5 + 6));
            var colorList = new List<Color>((nCols + 1) * (bedCount * 5 + 6));
            var tris = new List<int>(nCols * (bedCount * 4 + 5) * 6);

            int AddRibbonRow(Vector3[] rowPos, Vector4[] rowStrata, Color[] rowCol)
            {
                int startIdx = verts.Count;
                for (int c = 0; c <= nCols; c++)
                {
                    verts.Add(rowPos[c]);
                    strataList.Add(rowStrata[c]);
                    colorList.Add(rowCol[c]);
                }
                return startIdx;
            }

            void ConnectRibbonRows(int rowA, int rowB, bool useUpHint = false, float upBias = 1f)
            {
                for (int c = 0; c < nCols; c++)
                {
                    int i00 = rowA + c;
                    int i10 = rowA + c + 1;
                    int i11 = rowB + c + 1;
                    int i01 = rowB + c;

                    Vector3 d1 = verts[i10] - verts[i00];
                    Vector3 d2 = verts[i11] - verts[i00];
                    Vector3 d3 = verts[i01] - verts[i00];
                    Vector3 cross1 = Vector3.Cross(d1, d2);
                    Vector3 cross2 = Vector3.Cross(d2, d3);
                    if (cross1.sqrMagnitude < 1e-7f && cross2.sqrMagnitude < 1e-7f)
                    {
                        continue;
                    }

                    Vector3 outN = (stOutN[c] + stOutN[c + 1]).normalized;
                    Vector3 desired = useUpHint ? (Vector3.up * upBias + outN * 0.35f) : (outN + Vector3.up * 0.18f);
                    Vector3 sumCross = cross1 + cross2;
                    if (Vector3.Dot(sumCross, desired) >= 0f)
                    {
                        if (cross1.sqrMagnitude >= 1e-8f) { tris.Add(i00); tris.Add(i10); tris.Add(i11); }
                        if (cross2.sqrMagnitude >= 1e-8f) { tris.Add(i00); tris.Add(i11); tris.Add(i01); }
                    }
                    else
                    {
                        if (cross1.sqrMagnitude >= 1e-8f) { tris.Add(i00); tris.Add(i11); tris.Add(i10); }
                        if (cross2.sqrMagnitude >= 1e-8f) { tris.Add(i00); tris.Add(i01); tris.Add(i11); }
                    }
                }
            }

            Vector3 EvalBedPoint(int c, int bIdx, float fracInBed, out float outPinch, out float outTone)
            {
                float s = stArc[c];
                float yBot = colYBot[c];
                float yTop = colYTop[c];
                float rawY = (bIdx + fracInBed) * bedSpacing + colDipShift[c];
                float clampedY = Mathf.Clamp(rawY, yBot, yTop);
                float vFrac = Mathf.InverseLerp(yBot, yTop, clampedY);

                // 双频段天然尖灭断裂：使每道倾斜板岩阶呈3~8m不规则断裂叠瓦状交错，彻底消除整圈连续平行梯田白带感！
                float pMajor = Smoothstep(0.34f, 0.76f, ValNoise1D(s * 0.16f + bIdx * 4.3f, 89 + bIdx * 7));
                float pBreak = Smoothstep(0.22f, 0.58f, ValNoise1D(s * 0.44f - bIdx * 2.9f, 213 + bIdx * 11));
                outPinch = pMajor * pBreak;
                outTone = Mathf.Clamp01(0.44f + 0.38f * ValNoise1D(bIdx * 1.9f + s * 0.09f, 311));
                float blockJut = (ValNoise1D(s * 0.38f + bIdx * 3.1f, 151 + bIdx * 13) - 0.48f) * 0.42f
                               + (ValNoise1D(s * 0.78f - bIdx * 1.7f, 277 + bIdx * 19) - 0.50f) * 0.20f;

                float shape;
                if (fracInBed <= 0.02f)
                {
                    shape = -0.18f;
                }
                else if (fracInBed < 0.78f)
                {
                    float u = fracInBed / 0.78f;
                    shape = Mathf.Lerp(0.26f, 0.62f, u) + blockJut;
                }
                else if (fracInBed < 0.82f)
                {
                    shape = 0.65f + blockJut;
                }
                else
                {
                    shape = -0.18f;
                }

                float topFade = mossOnCrestCap
                    ? Mathf.Lerp(1.0f, 0.22f, Smoothstep(0.88f, 1.0f, vFrac))
                    : Mathf.Lerp(1.0f, 0.0f, Smoothstep(0.86f, 1.0f, vFrac));
                float botFade = Smoothstep(0.0f, 0.10f, vFrac);
                float outDisp = (colMacroOut[c] + shape * maxLedgeProtrusion * outPinch) * topFade * botFade;
                if (!mossOnCrestCap && vFrac > 0.92f)
                {
                    outDisp = Mathf.Min(outDisp, 0.05f * (1f - vFrac) * 10f);
                }

                return new Vector3(stFoot[c].x, clampedY, stFoot[c].z) + stOutN[c] * outDisp;
            }

            // 4. 逐层生成“板岩硬朗立面带”与独立分离法线的“朝天受光斜向石阶台面带”（水平共享平滑无竖棱，层阶唇口硬边分明！）
            var bufP0 = new Vector3[nCols + 1]; var bufS0 = new Vector4[nCols + 1]; var bufC0 = new Color[nCols + 1];
            var bufP1 = new Vector3[nCols + 1]; var bufS1 = new Vector4[nCols + 1]; var bufC1 = new Color[nCols + 1];
            var bufP2 = new Vector3[nCols + 1]; var bufS2 = new Vector4[nCols + 1]; var bufC2 = new Color[nCols + 1];
            var bufShelfA = new Vector3[nCols + 1]; var bufShelfSA = new Vector4[nCols + 1]; var bufShelfCA = new Color[nCols + 1];
            var bufShelfB = new Vector3[nCols + 1]; var bufShelfSB = new Vector4[nCols + 1]; var bufShelfCB = new Color[nCols + 1];

            Vector3[] lastTopPositions = new Vector3[nCols + 1];
            for (int b = 0; b < bedCount; b++)
            {
                int bIdx = bStart + b;
                for (int c = 0; c <= nCols; c++)
                {
                    float s = stArc[c];
                    Vector3 pBase = (b == 0)
                        ? new Vector3(stFoot[c].x, colYBot[c], stFoot[c].z)
                        : EvalBedPoint(c, bIdx, 0.0f, out _, out _);
                    Vector3 pLower = EvalBedPoint(c, bIdx, 0.14f, out float pinch1, out float tone1);
                    Vector3 pLip = EvalBedPoint(c, bIdx, 0.74f, out float pinch2, out float tone2);
                    Vector3 pNextBase = (b == bedCount - 1)
                        ? EvalBedPoint(c, bIdx, 1.0f, out _, out _)
                        : EvalBedPoint(c, bIdx + 1, 0.0f, out _, out _);
                    if (b == bedCount - 1)
                    {
                        pNextBase.y = colYTop[c];
                    }

                    // 保证单调不自交
                    pLower.y = Mathf.Max(pBase.y, pLower.y);
                    pLip.y = Mathf.Max(pLower.y, pLip.y);
                    pNextBase.y = Mathf.Max(pLip.y, pNextBase.y);

                    bufP0[c] = pBase;
                    bufS0[c] = new Vector4(s, 0.04f, bedSpacing * 0.72f, 2.55f);
                    bufC0[c] = new Color(Mathf.Lerp(0.55f, 0.20f, pinch1), tone1, 0f, 0f);

                    bufP1[c] = pLower;
                    bufS1[c] = new Vector4(s, bedSpacing * 0.22f, bedSpacing * 0.52f, 2.55f);
                    bufC1[c] = new Color(0.78f, tone1, 0f, 0f);

                    bufP2[c] = pLip;
                    bufS2[c] = new Vector4(s, bedSpacing * 0.70f, 0.06f, 2.55f);
                    bufC2[c] = new Color(0.98f, Mathf.Min(1f, tone2 + 0.08f), 0f, 0f);

                    // 独立法线的斜向石阶顶面（从外挑石唇pLip向内上方斜收至下一层根部pNextBase，真实法线朝向天空！）
                    bufShelfA[c] = pLip;
                    bufShelfSA[c] = new Vector4(s, bedSpacing * 0.75f, 0.04f, 2.55f);
                    bufShelfCA[c] = new Color(1.00f, Mathf.Min(1f, tone2 + 0.14f), 0f, 0f);

                    bufShelfB[c] = pNextBase;
                    bufShelfSB[c] = new Vector4(s, bedSpacing * 0.96f, 0.12f, 2.55f);
                    bufShelfCB[c] = new Color(Mathf.Lerp(0.62f, 0.22f, pinch2), tone2, 0f, 0f);

                    lastTopPositions[c] = pNextBase;
                }

                int r0 = AddRibbonRow(bufP0, bufS0, bufC0);
                int r1 = AddRibbonRow(bufP1, bufS1, bufC1);
                int r2 = AddRibbonRow(bufP2, bufS2, bufC2);
                ConnectRibbonRows(r0, r1, false);
                ConnectRibbonRows(r1, r2, false);

                int rsA = AddRibbonRow(bufShelfA, bufShelfSA, bufShelfCA);
                int rsB = AddRibbonRow(bufShelfB, bufShelfSB, bufShelfCB);
                ConnectRibbonRows(rsA, rsB, true, 1.0f);
            }

            // 5. 崖顶裸岩唇口、青苔林地无缝贴合盖板与背面锚固闭锁壳（独立分离法线，确保崖唇棱线干净利落！）
            var cap0 = new Vector3[nCols + 1]; var capS0 = new Vector4[nCols + 1]; var capC0 = new Color[nCols + 1];
            var cap1 = new Vector3[nCols + 1]; var capS1 = new Vector4[nCols + 1]; var capC1 = new Color[nCols + 1];
            var cap2 = new Vector3[nCols + 1]; var capS2 = new Vector4[nCols + 1]; var capC2 = new Color[nCols + 1];
            var cap3 = new Vector3[nCols + 1]; var capS3 = new Vector4[nCols + 1]; var capC3 = new Color[nCols + 1];
            var cap4 = new Vector3[nCols + 1]; var capS4 = new Vector4[nCols + 1]; var capC4 = new Color[nCols + 1];

            for (int c = 0; c <= nCols; c++)
            {
                float s = stArc[c];
                Vector3 outN = stOutN[c];
                Vector3 lipPos = lastTopPositions[c];
                cap0[c] = lipPos;
                capS0[c] = new Vector4(s, 0.8f, 0.08f, 2.8f);
                capC0[c] = new Color(0.98f, 0.62f, 0f, 0f);

                if (mossOnCrestCap)
                {
                    float browWidth = 1.25f + 0.22f * ValNoise1D(s * 0.21f, 401);
                    Vector3 p1 = lipPos - outN * browWidth;
                    float sumH1 = 0f, sumH2 = 0f;
                    int hCnt = 0;
                    for (int kc = Mathf.Max(0, c - 3); kc <= Mathf.Min(nCols, c + 3); kc++)
                    {
                        Vector3 kp1 = lastTopPositions[kc] - stOutN[kc] * browWidth;
                        Vector3 kp2 = lastTopPositions[kc] - stOutN[kc] * (browWidth + 2.55f);
                        sumH1 += EvaluateWorldHeight(kp1.x, kp1.z);
                        sumH2 += EvaluateWorldHeight(kp2.x, kp2.z);
                        hCnt++;
                    }
                    float smoothH1 = sumH1 / Mathf.Max(1, hCnt);
                    float smoothH2 = sumH2 / Mathf.Max(1, hCnt);

                    p1.y = Mathf.Max(lipPos.y + 0.14f, smoothH1 + 0.08f);
                    cap1[c] = p1;
                    capS1[c] = new Vector4(s, 0.9f, 0.15f, 2.8f);
                    capC1[c] = new Color(0.96f, 0.58f, 0f, 0.22f);

                    Vector3 p2 = lipPos - outN * (browWidth + 2.55f);
                    p2.y = Mathf.Max(p1.y + 0.16f, smoothH2 + 0.12f);
                    cap2[c] = p2;
                    capS2[c] = new Vector4(s, 1.2f, 0.5f, 2.8f);
                    capC2[c] = new Color(0.92f, 0.52f, 0f, 1.0f);

                    Vector3 p3 = lipPos - outN * crestCapDepth;
                    p3.y = EvaluateWorldHeight(p3.x, p3.z) - 0.95f;
                    cap3[c] = p3;
                    capS3[c] = new Vector4(s, 1.5f, 0.8f, 2.8f);
                    capC3[c] = new Color(0.78f, 0.50f, 0f, 1.0f);
                }
                else
                {
                    cap1[c] = lipPos - outN * (crestCapDepth * 0.48f) + Vector3.down * 0.04f;
                    cap2[c] = lipPos - outN * crestCapDepth + Vector3.down * 0.22f;
                    cap3[c] = new Vector3(stFoot[c].x, colYBot[c], stFoot[c].z) - outN * crestCapDepth;
                    capS1[c] = capS2[c] = capS3[c] = new Vector4(s, 0.8f, 0.4f, 2.6f);
                    capC1[c] = new Color(0.88f, 0.54f, 0f, 0f);
                    capC2[c] = new Color(0.76f, 0.50f, 0f, 0f);
                    capC3[c] = new Color(0.60f, 0.48f, 0f, 0f);
                }

                cap4[c] = new Vector3(stFoot[c].x, colYBot[c], stFoot[c].z) - outN * crestCapDepth;
                capS4[c] = new Vector4(s, 0.5f, 0.5f, 2.6f);
                capC4[c] = new Color(0.50f, 0.45f, 0f, 0f);
            }

            int rc0 = AddRibbonRow(cap0, capS0, capC0);
            int rc1 = AddRibbonRow(cap1, capS1, capC1);
            int rc2 = AddRibbonRow(cap2, capS2, capC2);
            int rc3 = AddRibbonRow(cap3, capS3, capC3);
            int rc4 = AddRibbonRow(cap4, capS4, capC4);
            ConnectRibbonRows(rc0, rc1, true, 1.0f);
            ConnectRibbonRows(rc1, rc2, true, 1.0f);
            ConnectRibbonRows(rc2, rc3, true, mossOnCrestCap ? 0.6f : -0.2f);
            ConnectRibbonRows(rc3, rc4, true, -0.5f);

            // 两端实心端盖封口
            Vector3 startEndDir = -(stFoot[1] - stFoot[0]).normalized;
            Vector3 finalEndDir = (stFoot[nCols] - stFoot[nCols - 1]).normalized;
            void AddEndCapQuad(Vector3 a0, Vector3 a1, Vector3 b1, Vector3 b0, Vector3 endDir, float sVal)
            {
                Vector3 crs = Vector3.Cross(a1 - a0, b1 - a0);
                if (crs.sqrMagnitude < 1e-7f) return;
                if (Vector3.Dot(crs, endDir) < 0f) { Vector3 t = a1; a1 = b0; b0 = t; }
                int bi = verts.Count;
                verts.Add(a0); verts.Add(a1); verts.Add(b1); verts.Add(b0);
                for (int k = 0; k < 4; k++) { strataList.Add(new Vector4(sVal, 0.5f, 0.5f, 2.5f)); colorList.Add(new Color(0.72f, 0.5f, 0f, 0f)); }
                tris.Add(bi); tris.Add(bi + 1); tris.Add(bi + 2); tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 3);
            }
            AddEndCapQuad(new Vector3(stFoot[0].x, colYBot[0], stFoot[0].z), cap0[0], cap3[0], cap4[0], startEndDir, 0f);
            AddEndCapQuad(new Vector3(stFoot[nCols].x, colYBot[nCols], stFoot[nCols].z), cap0[nCols], cap3[nCols], cap4[nCols], finalEndDir, totalLen);

            mesh.SetVertices(verts);
            mesh.SetUVs(1, strataList);
            mesh.SetColors(colorList);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        /// <summary>
        /// 生成自山巅冷杉林青苔地表向前爬越裸岩崖唇并贴着斜向阶梯板岩壁蜿蜒盘绕垂落的粗壮苍劲古树根群（1:1还原精修版B1概念图三尖拱祭坛两侧翻越崖眉的盘虬巨根，彻底消除细直铁丝感！）。
        /// </summary>
        private static GameObject CreateOverRimDrapingTreeRoots(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 cliffLipWorld,
            Quaternion faceFrontRot,
            float dropHeight,
            float lateralSpread,
            int mainRootCount,
            int seed)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_OverRimRoots_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_OverRimRoots_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void ExtrudeRootSpline(Vector3[] pts, float rStart, float rEnd, int fluteSeed)
            {
                const int sides = 8;
                int n = pts.Length;
                int baseV = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    float frac = i / (float)(n - 1);
                    float rad = Mathf.Lerp(rStart, rEnd, Mathf.Pow(frac, 0.78f));
                    Vector3 tang = (i < n - 1) ? (pts[i + 1] - pts[i]).normalized : (pts[i] - pts[i - 1]).normalized;
                    Vector3 sideA = Vector3.Cross(tang, Mathf.Abs(tang.x) < 0.85f ? Vector3.right : Vector3.forward).normalized;
                    Vector3 sideB = Vector3.Cross(tang, sideA).normalized;
                    for (int k = 0; k < sides; k++)
                    {
                        float ang = (k / (float)sides) * Mathf.PI * 2f;
                        float barkFlute = 1f + 0.20f * Mathf.Sin(k * 3f + i * 0.85f + fluteSeed);
                        Vector3 nrm = sideA * Mathf.Cos(ang) + sideB * Mathf.Sin(ang);
                        verts.Add(pts[i] + nrm * (rad * barkFlute));
                        norms.Add(nrm);
                        uvs.Add(new Vector2(k / (float)sides, i * 0.45f));
                    }
                }
                for (int i = 0; i < n - 1; i++)
                {
                    for (int k = 0; k < sides; k++)
                    {
                        int kn = (k + 1) % sides;
                        int i00 = baseV + i * sides + k;
                        int i01 = baseV + i * sides + kn;
                        int i10 = baseV + (i + 1) * sides + k;
                        int i11 = baseV + (i + 1) * sides + kn;
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    }
                }
            }

            // 本地坐标系：利用Physics.Raycast实时采样后方真实三维阶梯岩面，使每根盘虬树根100%紧贴板岩挑台与裂隙蜿蜒爬落（绝不没入岩阶背后截断，也绝不悬空！）
            Quaternion invRot = Quaternion.Inverse(faceFrontRot);
            Physics.SyncTransforms();

            Vector3 ProjectOntoCliffFace(Vector3 localCandidate, float proudOffset)
            {
                Vector3 worldCand = cliffLipWorld + faceFrontRot * localCandidate;
                Vector3 rayDir = (faceFrontRot * new Vector3(0f, -0.18f, -1f)).normalized;
                Vector3 rayOrigin = worldCand - rayDir * 6.5f;
                if (Physics.Raycast(rayOrigin, rayDir, out RaycastHit hit, 13.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Vector3 snappedWorld = hit.point + hit.normal * proudOffset;
                    return invRot * (snappedWorld - cliffLipWorld);
                }
                return localCandidate;
            }

            for (int m = 0; m < mainRootCount; m++)
            {
                int rSeed = seed * 43 + m * 19;
                float xTarget = Mathf.Lerp(-lateralSpread * 0.5f, lateralSpread * 0.5f, mainRootCount == 1 ? 0.5f : m / (float)(mainRootCount - 1))
                              + (StrataHash01(rSeed) - 0.5f) * 0.45f;
                float totalDrop = dropHeight * Mathf.Lerp(0.70f, 1.04f, StrataHash01(rSeed + 3));
                float r0 = Mathf.Lerp(0.14f, 0.22f, StrataHash01(rSeed + 5));
                float phase = StrataHash01(rSeed + 9) * Mathf.PI * 2f;

                const int segs = 20;
                var spine = new Vector3[segs];
                for (int s = 0; s < segs; s++)
                {
                    float t = s / (float)(segs - 1);
                    float proud = Mathf.Lerp(r0 * 0.42f, 0.025f, t);
                    if (t < 0.22f)
                    {
                        float u = t / 0.22f;
                        float xTop = Mathf.Lerp(xTarget * 0.16f, xTarget * 0.36f, u) + Mathf.Sin(u * 2.4f + phase) * 0.14f;
                        float zTop = Mathf.Lerp(-2.25f, -0.05f, u);
                        Vector3 cand = new Vector3(xTop, -0.15f - u * 0.18f, zTop);
                        Vector3 worldDownOrigin = cliffLipWorld + faceFrontRot * new Vector3(xTop, 2.2f, zTop);
                        if (Physics.Raycast(worldDownOrigin, Vector3.down, out RaycastHit topHit, 5.2f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            cand = invRot * (topHit.point + Vector3.up * (proud * 0.5f) - cliffLipWorld);
                            cand.y = Mathf.Min(0.08f, cand.y);
                        }
                        spine[s] = cand;
                    }
                    else
                    {
                        float u = (t - 0.22f) / 0.78f;
                        float sWeave = Mathf.Sin(u * 5.4f + phase) * 0.72f + Mathf.Cos(u * 9.1f - phase) * 0.24f;
                        float xFace = Mathf.Lerp(xTarget * 0.36f, xTarget * 1.32f, Smoothstep(0f, 0.90f, u)) + sWeave * (0.30f + 0.70f * u);
                        float yFace = -0.28f - u * totalDrop;
                        spine[s] = ProjectOntoCliffFace(new Vector3(xFace, yFace, 0.25f + u * 0.55f), proud);
                    }
                }
                ExtrudeRootSpline(spine, r0, 0.026f, rSeed);

                for (int br = 0; br < 2; br++)
                {
                    int bSeed = rSeed + 109 + br * 31;
                    int startIdx = 6 + br * 5;
                    Vector3 pStart = spine[startIdx];
                    float sideSign = ((m + br) % 2 == 0) ? 1f : -1f;
                    var bPts = new Vector3[9];
                    bPts[0] = pStart;
                    for (int k = 1; k < 9; k++)
                    {
                        float bu = k / 8f;
                        Vector3 rawB = pStart + new Vector3(
                            sideSign * bu * Mathf.Lerp(1.45f, 2.55f, StrataHash01(bSeed)) + Mathf.Sin(bu * 4.8f + bSeed) * 0.28f,
                            -bu * totalDrop * Mathf.Lerp(0.32f, 0.50f, StrataHash01(bSeed + 2)),
                            bu * 0.25f);
                        bPts[k] = ProjectOntoCliffFace(rawB, Mathf.Lerp(r0 * 0.32f, 0.018f, bu));
                    }
                    ExtrudeRootSpline(bPts, r0 * 0.54f, 0.018f, bSeed);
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
            go.transform.position = cliffLipWorld;
            go.transform.rotation = faceFrontRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateDarkGnarledRootBarkMaterial();
            return go;
        }

        /// <summary>
        /// 生成散落在B1祭祀高台两翼与C形路崖脚的“浅冷灰雕凿残断建筑条石、断檐板与倾倒方石块群”合并网格（彻底取代发黑煤球状的SM_Chunk预制体，1:1对齐精修版B1概念图两翼满地浅灰建筑残石！）。
        /// </summary>
        private static GameObject CreateScatteredAshlarRubbleCluster(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 anchorWorld,
            Quaternion basisRot,
            (Vector3 localPos, Vector3 size, Vector3 eulerDeg)[] blockSpecs)
        {
            if (blockSpecs == null || blockSpecs.Length == 0)
            {
                return null;
            }
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_AshlarRubble_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_AshlarRubble_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i < blockSpecs.Length; i++)
            {
                var sp = blockSpecs[i];
                AppendOrientedStoneBox(
                    verts, norms, uvs, tris,
                    sp.localPos,
                    Quaternion.Euler(sp.eulerDeg),
                    sp.size,
                    0.32f,
                    new Vector2(StrataHash01(i * 19 + 3), StrataHash01(i * 37 + 11)));
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = anchorWorld;
            go.transform.rotation = basisRot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateWeatheredPaleGothicStoneMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }
}
