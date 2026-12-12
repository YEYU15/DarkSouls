using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责生成《灰烬墓地》专用的阴冷灰白全景天空球、世界空间三平面水平层岩与地形材质、三维阶梯沉积岩断崖网格、哥特三角山墙网格、地形3D草丛细节以及首领待机姿态采样的辅助分部类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>场景专用生成材质目录。</summary>
        private const string GeneratedMatDir = "Assets/Art/Environment/Cemetery_Of_Ash/Materials";

        /// <summary>场景专用生成网格目录。</summary>
        private const string GeneratedMeshDir = "Assets/Art/Environment/Cemetery_Of_Ash/Meshes";

        /// <summary>运行期缓存从第三方石材或褐石转换得到的冷灰非金属石材副本。</summary>
        private static readonly Dictionary<Material, Material> NonMetallicStoneCache = new Dictionary<Material, Material>();

        /// <summary>缓存等比例三平面断崖内衬基底材质。</summary>
        private static Material s_AshCliffLimestoneMat;

        /// <summary>缓存东侧窄峡谷专用的幽暗湿润水平层理板岩材质。</summary>
        private static Material s_WetGorgeStrataMat;

        /// <summary>缓存主地形专用的世界空间三平面无拉伸地形材质。</summary>
        private static Material s_TriplanarTerrainMat;

        /// <summary>缓存第一组4K照片扫描冷灰青苔巨石材质（保留原生1:1烘焙UV与微表面细节）。</summary>
        private static Material s_PhotoRock1MossMat;

        /// <summary>缓存第二组4K照片扫描冷灰青苔巨石材质（保留原生1:1烘焙UV与微表面细节）。</summary>
        private static Material s_PhotoRock2MossMat;

        /// <summary>缓存高模雕刻山崖模块（SM_cliff）去金属等比例石材材质。</summary>
        private static Material s_SculptedCliffMat;

        /// <summary>缓存仅用于单层开口悬崖裙边的双面无背面剔除层岩材质，避免全图实心大山体承受双面光栅化开销。</summary>
        private static Material s_SculptedCliffDoubleSidedMat;

        /// <summary>缓存浅水石地专用的阴云天光镜面反射浅雨水材质。</summary>
        private static Material s_ShallowWaterMat;

        /// <summary>缓存雨水浸润后的深冷灰湿石板地面与台阶材质。</summary>
        private static Material s_WetDarkSlateFloorMat;

        /// <summary>缓存全场景哥特废墟墙体统一使用的冷灰风化做旧条石主材质。</summary>
        private static Material s_WeatheredRuinAshlarMat;

        /// <summary>缓存哥特废墟内凹尖拱线脚、花窗棂与崩塌断口使用的深冷灰雕花做旧材质。</summary>
        private static Material s_WeatheredRuinCarvedTrimMat;

        /// <summary>缓存下沉悬崖台地临渊石板正下方贴合承托的冷炭灰无顶苔层岩材质，消除外侧发白圆石与绿苔斑色差。</summary>
        private static Material s_AbyssBrinkDarkSlateMat;

        /// <summary>按原材质与地面高程键值缓存已附着地面返潮高程参数的做旧石材材质副本。</summary>
        private static readonly Dictionary<string, Material> ElevationWeatheredMatCache = new Dictionary<string, Material>();

        /// <summary>加载并强制按8192分辨率与BC7高保真格式导入增强版360度无缝全景天空盒贴图（保留原4096天空盒贴图不覆盖），创建或更新AshOvercastSky全景天空材质以与HeightFogController银灰雾海无缝衔接。</summary>
        private static Material GetOrCreateOvercastSkyboxMaterial()
        {
            Directory.CreateDirectory(GeneratedMatDir);
            string texDir = "Assets/Art/Environment/Cemetery_Of_Ash/Textures";
            Directory.CreateDirectory(texDir);
            string sky8KTiledPath = texDir + "/CoA_SilverOvercastSky_8K_Tiled.png";
            string sky8KPath = texDir + "/CoA_SilverOvercastSky_8K.png";
            string skyLegacy4KPath = texDir + "/CoA_SilverOvercastSky.png";
            string skyTexPath = File.Exists(sky8KTiledPath)
                ? sky8KTiledPath
                : (File.Exists(sky8KPath) ? sky8KPath : skyLegacy4KPath);
            bool use8K = skyTexPath != skyLegacy4KPath;
            int targetMaxSize = use8K ? 8192 : 4096;

            if (!File.Exists(skyTexPath))
            {
                const int w = 512;
                const int h = 256;
                var gen = new Texture2D(w, h, TextureFormat.RGB24, false);
                var fallbackCol = new Color(0.73f, 0.77f, 0.82f, 1f);
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        gen.SetPixel(x, y, fallbackCol);
                    }
                }
                gen.Apply();
                File.WriteAllBytes(skyTexPath, gen.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(gen);
            }

            AssetDatabase.ImportAsset(skyTexPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(skyTexPath) as TextureImporter;
            if (ti != null)
            {
                TextureImporterPlatformSettings defaultPlatform = ti.GetDefaultPlatformTextureSettings();
                TextureImporterPlatformSettings standalonePlatform = ti.GetPlatformTextureSettings("Standalone");

                bool needsReimport = ti.maxTextureSize != targetMaxSize
                                  || ti.mipmapEnabled
                                  || ti.wrapModeU != TextureWrapMode.Repeat
                                  || ti.wrapModeV != TextureWrapMode.Clamp
                                  || !ti.sRGBTexture
                                  || ti.textureCompression != TextureImporterCompression.CompressedHQ
                                  || ti.filterMode != FilterMode.Bilinear
                                  || defaultPlatform.maxTextureSize != targetMaxSize
                                  || !standalonePlatform.overridden
                                  || standalonePlatform.maxTextureSize != targetMaxSize
                                  || standalonePlatform.format != TextureImporterFormat.BC7;

                if (needsReimport)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.textureShape = TextureImporterShape.Texture2D;
                    ti.sRGBTexture = true;
                    ti.mipmapEnabled = false;
                    ti.maxTextureSize = targetMaxSize;
                    ti.wrapModeU = TextureWrapMode.Repeat;
                    ti.wrapModeV = TextureWrapMode.Clamp;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.anisoLevel = 8;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;

                    defaultPlatform.maxTextureSize = targetMaxSize;
                    defaultPlatform.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SetPlatformTextureSettings(defaultPlatform);

                    standalonePlatform.name = "Standalone";
                    standalonePlatform.overridden = true;
                    standalonePlatform.maxTextureSize = targetMaxSize;
                    standalonePlatform.format = TextureImporterFormat.BC7;
                    standalonePlatform.compressionQuality = 100;
                    standalonePlatform.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SetPlatformTextureSettings(standalonePlatform);

                    ti.SaveAndReimport();
                }
            }

            Texture2D overcastTex = AssetDatabase.LoadAssetAtPath<Texture2D>(skyTexPath);

            string matPath = GeneratedMatDir + "/AshOvercastSky.mat";
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader skyShader = Shader.Find("Skybox/Panoramic");
            if (skyShader == null)
            {
                return RenderSettings.skybox;
            }

            if (skyMat == null)
            {
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, matPath);
            }
            else
            {
                skyMat.shader = skyShader;
            }

            if (overcastTex != null)
            {
                skyMat.SetTexture("_MainTex", overcastTex);
            }
            // Linear空间下中性灰0.5乘以unity_ColorSpaceDouble(4.5948)再配合Exposure=1.017恰好1:1输出贴图原始色值，使地平线下方(0.73,0.77,0.82)与HeightFog零色差衔接
            skyMat.SetColor("_Tint", new Color(0.50f, 0.50f, 0.50f, 1f));
            skyMat.SetFloat("_Exposure", 1.017f);
            skyMat.SetFloat("_Rotation", 0f);
            if (skyMat.HasProperty("_Mapping"))
            {
                skyMat.SetFloat("_Mapping", 1f);
            }
            if (skyMat.HasProperty("_ImageType"))
            {
                skyMat.SetFloat("_ImageType", 0f);
            }
            ConfigureDynamicPanoramicSkyboxProperties(skyMat, overcastTex);
            EditorUtility.SetDirty(skyMat);
            return skyMat;
        }

        /// <summary>创建或更新采用AshStrataCliff着色器的世界空间三平面水平沉积层岩峭壁材质。</summary>
        private static Material GetOrCreateAshCliffLimestoneMaterial()
        {
            if (s_AshCliffLimestoneMat != null)
            {
                return s_AshCliffLimestoneMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/AshCliffLimestone.mat";
            Shader strataShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshStrataCliff.shader");
            if (strataShader == null)
            {
                strataShader = Shader.Find("DarkSouls/Environment/AshStrataCliff");
            }
            if (strataShader == null)
            {
                strataShader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(strataShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = strataShader;
            }

            Texture rockDiff1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
            Texture rockNrm1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");
            Texture rockDiff2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture rockNrm2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            Texture microDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_BC.TGA");
            Texture detailNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            Texture mossDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_BC.TGA");
            Texture mossNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_N.TGA");

            if (rockDiff1 != null)
            {
                mat.SetTexture("_RockMap", rockDiff1);
            }
            if (rockNrm1 != null)
            {
                mat.SetTexture("_RockNormalMap", rockNrm1);
            }
            if (rockDiff2 != null && mat.HasProperty("_RockMap2"))
            {
                mat.SetTexture("_RockMap2", rockDiff2);
            }
            if (rockNrm2 != null && mat.HasProperty("_RockNormalMap2"))
            {
                mat.SetTexture("_RockNormalMap2", rockNrm2);
            }
            if (microDiff != null && mat.HasProperty("_MicroRockMap"))
            {
                mat.SetTexture("_MicroRockMap", microDiff);
            }
            if (detailNrm != null && mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", detailNrm);
            }
            if (mossDiff != null)
            {
                mat.SetTexture("_MossMap", mossDiff);
            }
            if (mossNrm != null && mat.HasProperty("_MossNormalMap"))
            {
                mat.SetTexture("_MossNormalMap", mossNrm);
            }

            mat.SetColor("_RockColor", new Color(0.30f, 0.33f, 0.37f, 1f));
            if (mat.HasProperty("_WarmRockColor"))
            {
                mat.SetColor("_WarmRockColor", new Color(0.41f, 0.44f, 0.48f, 1f));
            }
            mat.SetColor("_RockShadowTint", new Color(0.025f, 0.032f, 0.042f, 1f));
            mat.SetColor("_MossColor", new Color(0.17f, 0.22f, 0.14f, 1f));
            mat.SetFloat("_RockScaleH", 0.18f);
            mat.SetFloat("_RockScaleV", 0.26f);
            mat.SetFloat("_StrataStrength", 0.86f);
            mat.SetFloat("_MossThreshold", 0.86f);
            mat.SetFloat("_Smoothness", 0.12f);
            if (mat.HasProperty("_WetSheen"))
            {
                mat.SetFloat("_WetSheen", 0.07f);
            }
            EditorUtility.SetDirty(mat);
            s_AshCliffLimestoneMat = mat;
            return mat;
        }

        /// <summary>创建或更新概念图4（东侧幽暗窄峡谷）专用的湿润深炭灰水平层理板岩材质，绑定无缝Repeat扫描岩石贴图呈现渗水反光与高对比度层缝。</summary>
        private static Material GetOrCreateWetGorgeStrataMaterial()
        {
            if (s_WetGorgeStrataMat != null)
            {
                return s_WetGorgeStrataMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_WetGorgeStrata.mat";
            Shader strataShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshStrataCliff.shader");
            if (strataShader == null)
            {
                strataShader = Shader.Find("DarkSouls/Environment/AshStrataCliff");
            }
            if (strataShader == null)
            {
                return GetOrCreateAshCliffLimestoneMaterial();
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(strataShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = strataShader;
            }

            Texture rockDiff1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
            Texture rockNrm1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");
            Texture rockDiff2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture rockNrm2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            Texture microDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_BC.TGA");
            Texture detailNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            Texture mossDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_BC.TGA");
            Texture mossNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_N.TGA");
            if (rockDiff1 != null)
            {
                mat.SetTexture("_RockMap", rockDiff1);
            }
            if (rockNrm1 != null)
            {
                mat.SetTexture("_RockNormalMap", rockNrm1);
            }
            if (rockDiff2 != null && mat.HasProperty("_RockMap2"))
            {
                mat.SetTexture("_RockMap2", rockDiff2);
            }
            if (rockNrm2 != null && mat.HasProperty("_RockNormalMap2"))
            {
                mat.SetTexture("_RockNormalMap2", rockNrm2);
            }
            if (microDiff != null && mat.HasProperty("_MicroRockMap"))
            {
                mat.SetTexture("_MicroRockMap", microDiff);
            }
            if (detailNrm != null && mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", detailNrm);
            }
            if (mossDiff != null)
            {
                mat.SetTexture("_MossMap", mossDiff);
            }
            if (mossNrm != null && mat.HasProperty("_MossNormalMap"))
            {
                mat.SetTexture("_MossNormalMap", mossNrm);
            }

            mat.SetColor("_RockColor", new Color(0.20f, 0.23f, 0.26f, 1f));
            if (mat.HasProperty("_WarmRockColor"))
            {
                mat.SetColor("_WarmRockColor", new Color(0.33f, 0.37f, 0.42f, 1f));
            }
            mat.SetColor("_RockShadowTint", new Color(0.012f, 0.016f, 0.022f, 1f));
            mat.SetColor("_MossColor", new Color(0.18f, 0.28f, 0.13f, 1f));
            mat.SetFloat("_RockScaleH", 0.24f);
            mat.SetFloat("_RockScaleV", 0.38f);
            mat.SetFloat("_StrataStrength", 1.48f);
            mat.SetFloat("_MossThreshold", 0.76f);
            mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_WetSheen"))
            {
                mat.SetFloat("_WetSheen", 0.40f);
            }
            if (mat.HasProperty("_CreviceMossStrength"))
            {
                mat.SetFloat("_CreviceMossStrength", 0.94f);
            }
            EditorUtility.SetDirty(mat);
            s_WetGorgeStrataMat = mat;
            return mat;
        }

        /// <summary>创建或获取区域A2下沉台地临渊悬挑石板下方的冷炭灰无苔层岩材质，使板底断崖与上方深冷灰裂石板色调自然衔接且不产生顶面绿苔斑点。</summary>
        private static Material GetOrCreateAbyssBrinkDarkSlateMaterial()
        {
            if (s_AbyssBrinkDarkSlateMat != null)
            {
                return s_AbyssBrinkDarkSlateMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            const string dstPath = GeneratedMatDir + "/CoA_AbyssBrinkDarkSlate.mat";
            Material baseCliff = GetOrCreateSculptedCliffModuleMaterial();
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = new Material(baseCliff);
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else
            {
                mat.shader = baseCliff.shader;
                mat.CopyPropertiesFromMaterial(baseCliff);
            }

            mat.SetColor("_RockColor", new Color(0.22f, 0.25f, 0.28f, 1f));
            if (mat.HasProperty("_WarmRockColor"))
            {
                mat.SetColor("_WarmRockColor", new Color(0.34f, 0.37f, 0.41f, 1f));
            }
            mat.SetColor("_RockShadowTint", new Color(0.018f, 0.024f, 0.032f, 1f));
            mat.SetColor("_MossColor", new Color(0.23f, 0.26f, 0.29f, 1f));
            mat.SetFloat("_StrataStrength", 1.24f);
            mat.SetFloat("_MossThreshold", 0.90f);
            mat.SetFloat("_Smoothness", 0.14f);
            if (mat.HasProperty("_WetSheen"))
            {
                mat.SetFloat("_WetSheen", 0.10f);
            }
            if (mat.HasProperty("_CreviceMossStrength"))
            {
                mat.SetFloat("_CreviceMossStrength", 0.0f);
            }
            EditorUtility.SetDirty(mat);
            s_AbyssBrinkDarkSlateMat = mat;
            return mat;
        }

        /// <summary>基于NatureManufacture原生4K扫描岩石与Top Cover青苔着色器创建冷灰青苔巨石材质，补齐高精青苔反照率与法线贴图以对齐概念图3岩石精度。</summary>
        private static Material GetOrCreatePhotoscannedMossRockMaterial(bool secondSet)
        {
            if (!secondSet && s_PhotoRock1MossMat != null)
            {
                return s_PhotoRock1MossMat;
            }
            if (secondSet && s_PhotoRock2MossMat != null)
            {
                return s_PhotoRock2MossMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string srcPath = secondSet
                ? "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Materials/M_Big_rock_2.v.2.mat"
                : "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Materials/M_Big_rock_1.v.2.mat";
            string dstPath = GeneratedMatDir + (secondSet ? "/CoA_PhotoRock2_MossSlate.mat" : "/CoA_PhotoRock1_MossSlate.mat");

            Material srcMat = AssetDatabase.LoadAssetAtPath<Material>(srcPath);
            if (srcMat == null)
            {
                return GetOrCreateAshCliffLimestoneMaterial();
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = new Material(srcMat);
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else
            {
                mat.shader = srcMat.shader;
                mat.CopyPropertiesFromMaterial(srcMat);
            }

            Texture mossCoverDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_BC.TGA");
            Texture mossCoverNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_N.TGA");
            Texture microRockNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");

            // 对齐AshStrataCliff深炭灰层岩峭壁明度与冷石色相，彻底消除扫描石块发白脱节感！
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(0.50f, 0.54f, 0.60f, 1f));
            }
            if (mat.HasProperty("_BaseMetallic"))
            {
                mat.SetFloat("_BaseMetallic", 0.0f);
            }
            if (mat.HasProperty("_BaseSmoothnessRemapMax"))
            {
                mat.SetFloat("_BaseSmoothnessRemapMax", 0.14f);
            }
            if (mat.HasProperty("_BaseNormalScale"))
            {
                mat.SetFloat("_BaseNormalScale", 1.48f);
            }
            if (microRockNrm != null && mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", microRockNrm);
                mat.SetTextureScale("_DetailNormalMap", new Vector2(4.5f, 4.5f));
            }
            if (mat.HasProperty("_DetailNormalScale"))
            {
                mat.SetFloat("_DetailNormalScale", 1.35f);
            }
            if (mossCoverDiff != null && mat.HasProperty("_CoverBaseColorMap"))
            {
                mat.SetTexture("_CoverBaseColorMap", mossCoverDiff);
                mat.SetTextureScale("_CoverBaseColorMap", new Vector2(0.65f, 0.65f));
            }
            if (mossCoverNrm != null && mat.HasProperty("_CoverNormalMap"))
            {
                mat.SetTexture("_CoverNormalMap", mossCoverNrm);
                mat.SetTextureScale("_CoverNormalMap", new Vector2(0.65f, 0.65f));
            }
            if (mat.HasProperty("_CoverNormalScale"))
            {
                mat.SetFloat("_CoverNormalScale", 1.15f);
            }
            if (mat.HasProperty("_Cover_Amount"))
            {
                mat.SetFloat("_Cover_Amount", 0.24f);
            }
            if (mat.HasProperty("_Cover_Max_Angle"))
            {
                mat.SetFloat("_Cover_Max_Angle", 28f);
            }
            if (mat.HasProperty("_CoverBaseColor"))
            {
                mat.SetColor("_CoverBaseColor", new Color(0.20f, 0.24f, 0.19f, 1f));
            }
            if (mat.HasProperty("_CoverMetallic"))
            {
                mat.SetFloat("_CoverMetallic", 0.0f);
            }
            if (mat.HasProperty("_CoverSmoothnessRemapMax"))
            {
                mat.SetFloat("_CoverSmoothnessRemapMax", 0.12f);
            }
            EditorUtility.SetDirty(mat);

            if (secondSet)
            {
                s_PhotoRock2MossMat = mat;
            }
            else
            {
                s_PhotoRock1MossMat = mat;
            }
            return mat;
        }

        /// <summary>创建闭合高模雕刻山崖模块专用的世界空间三平面高精度扫描层岩材质，绑定无缝Repeat的2K岩石与青苔贴图组，杜绝任何拉伸或Clamp纯色模糊。</summary>
        private static Material GetOrCreateSculptedCliffModuleMaterial()
        {
            if (s_SculptedCliffMat != null)
            {
                return s_SculptedCliffMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string dstPath = GeneratedMatDir + "/CoA_SculptedCliffSlate.mat";
            Shader strataShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshStrataCliff.shader");
            if (strataShader == null)
            {
                strataShader = Shader.Find("DarkSouls/Environment/AshStrataCliff");
            }
            if (strataShader == null)
            {
                return GetOrCreateAshCliffLimestoneMaterial();
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = new Material(strataShader);
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else
            {
                mat.shader = strataShader;
            }

            Texture rockDiff1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
            Texture rockNrm1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");
            Texture rockDiff2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture rockNrm2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            Texture microDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_BC.TGA");
            Texture detailNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            Texture mossDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_BC.TGA");
            Texture mossNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_N.TGA");
            if (rockDiff1 != null)
            {
                mat.SetTexture("_RockMap", rockDiff1);
            }
            if (rockNrm1 != null)
            {
                mat.SetTexture("_RockNormalMap", rockNrm1);
            }
            if (rockDiff2 != null && mat.HasProperty("_RockMap2"))
            {
                mat.SetTexture("_RockMap2", rockDiff2);
            }
            if (rockNrm2 != null && mat.HasProperty("_RockNormalMap2"))
            {
                mat.SetTexture("_RockNormalMap2", rockNrm2);
            }
            if (microDiff != null && mat.HasProperty("_MicroRockMap"))
            {
                mat.SetTexture("_MicroRockMap", microDiff);
            }
            if (detailNrm != null && mat.HasProperty("_DetailNormalMap"))
            {
                mat.SetTexture("_DetailNormalMap", detailNrm);
            }
            if (mossDiff != null)
            {
                mat.SetTexture("_MossMap", mossDiff);
            }
            if (mossNrm != null && mat.HasProperty("_MossNormalMap"))
            {
                mat.SetTexture("_MossNormalMap", mossNrm);
            }

            mat.SetColor("_RockColor", new Color(0.30f, 0.33f, 0.37f, 1f));
            if (mat.HasProperty("_WarmRockColor"))
            {
                mat.SetColor("_WarmRockColor", new Color(0.41f, 0.44f, 0.48f, 1f));
            }
            mat.SetColor("_RockShadowTint", new Color(0.025f, 0.032f, 0.042f, 1f));
            mat.SetColor("_MossColor", new Color(0.20f, 0.23f, 0.20f, 1f));
            mat.SetFloat("_RockScaleH", 0.18f);
            mat.SetFloat("_RockScaleV", 0.26f);
            mat.SetFloat("_StrataStrength", 0.88f);
            mat.SetFloat("_MossThreshold", 0.94f);
            mat.SetFloat("_Smoothness", 0.13f);
            if (mat.HasProperty("_WetSheen"))
            {
                mat.SetFloat("_WetSheen", 0.08f);
            }
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 2f);
            }
            EditorUtility.SetDirty(mat);
            s_SculptedCliffMat = mat;
            return mat;
        }

        /// <summary>创建或更新仅供单层未封口薄片悬崖裙边使用的双面层岩材质（_Cull=0），与主山体单面层岩材质分离以消除实心山体的背面光栅化与阴影开销。</summary>
        internal static Material GetOrCreateSculptedCliffDoubleSidedMaterial()
        {
            if (s_SculptedCliffDoubleSidedMat != null)
            {
                return s_SculptedCliffDoubleSidedMat;
            }

            Material singleSidedBase = GetOrCreateSculptedCliffModuleMaterial();
            if (singleSidedBase == null)
            {
                return null;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            const string dstPath = GeneratedMatDir + "/CoA_SculptedCliffSlate_DoubleSided.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (mat == null)
            {
                mat = new Material(singleSidedBase.shader) { name = "CoA_SculptedCliffSlate_DoubleSided" };
                AssetDatabase.CreateAsset(mat, dstPath);
            }
            else if (mat.shader != singleSidedBase.shader)
            {
                mat.shader = singleSidedBase.shader;
            }

            mat.CopyPropertiesFromMaterial(singleSidedBase);
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 0f);
            }
            EditorUtility.SetDirty(mat);
            s_SculptedCliffDoubleSidedMat = mat;
            return mat;
        }

        /// <summary>创建或更新与《黑暗之魂3》深青苔墨绿草地、黄褐战区泥地及冷灰远山匹配的4层原生TerrainLayer资产。</summary>
        private static TerrainLayer[] GetOrCreateCustomTerrainLayers()
        {
            Directory.CreateDirectory(GeneratedMatDir);

            (string fileName, string diffPath, string nrmPath, Vector2 tile, Color tint)[] specs =
            {
                (
                    "CoA_TL0_DeepMossGrass.terrainlayer",
                    "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Terrain Textures/GroundTexture1_d.tga",
                    "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Terrain Textures/GroundTexture1_n.png",
                    new Vector2(8.5f, 8.5f),
                    new Color(0.25f, 0.36f, 0.20f, 1f)
                ),
                (
                    "CoA_TL1_DarkForestTurf.terrainlayer",
                    "Assets/ThirdParty/Dark Fantasy Environment/Materials/Textures/M_ground_earth_01_BaseColor.png",
                    "Assets/ThirdParty/Dark Fantasy Environment/Materials/Textures/M_ground_earth_01_Normal.png",
                    new Vector2(7.5f, 7.5f),
                    new Color(0.19f, 0.28f, 0.15f, 1f)
                ),
                (
                    "CoA_TL2_ArenaDirt.terrainlayer",
                    "Assets/ThirdParty/Dark Fantasy Environment/Materials/Textures/M_ground_earth_02_BaseColor.png.png",
                    "Assets/ThirdParty/Dark Fantasy Environment/Materials/Textures/M_ground_earth_02_Normal.png",
                    new Vector2(7f, 7f),
                    new Color(0.42f, 0.35f, 0.26f, 1f)
                ),
                (
                    "CoA_TL3_SlateRock.terrainlayer",
                    "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA",
                    "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA",
                    new Vector2(6.5f, 6.5f),
                    new Color(0.28f, 0.31f, 0.35f, 1f)
                )
            };

            var result = new TerrainLayer[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string path = GeneratedMatDir + "/" + specs[i].fileName;
                TerrainLayer tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if (tl == null)
                {
                    tl = new TerrainLayer();
                    AssetDatabase.CreateAsset(tl, path);
                }
                tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(specs[i].diffPath);
                tl.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(specs[i].nrmPath);
                tl.tileSize = specs[i].tile;
                tl.diffuseRemapMin = Color.black;
                tl.diffuseRemapMax = specs[i].tint;
                tl.metallic = 0f;
                tl.smoothness = (i == 3) ? 0.32f : 0.08f;
                tl.normalScale = (i == 3) ? 1.22f : 1.0f;
                EditorUtility.SetDirty(tl);
                result[i] = tl;
            }
            return result;
        }

        /// <summary>创建或更新绑定AshTriplanarTerrain着色器的主地形材质，绑定无缝Repeat的2K扫描岩石贴图组，彻底根除远近地形侧面Clamp灰面与拉伸。</summary>
        private static Material GetOrCreateStandardUrpTerrainMaterial()
        {
            if (s_TriplanarTerrainMat != null)
            {
                return s_TriplanarTerrainMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_TriplanarTerrain.mat";
            Shader terShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshTriplanarTerrain.shader");
            if (terShader == null)
            {
                terShader = Shader.Find("DarkSouls/Environment/AshTriplanarTerrain");
            }
            if (terShader == null)
            {
                terShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            }
            if (terShader == null)
            {
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(terShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = terShader;
            }

            Texture cliffDiff1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_BC.TGA");
            Texture cliffNrm1 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail_N.TGA");
            Texture cliffDiff2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_BC.TGA");
            Texture cliffNrm2 = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__02_N.TGA");
            if (cliffDiff1 != null && mat.HasProperty("_CliffRockMap"))
            {
                mat.SetTexture("_CliffRockMap", cliffDiff1);
            }
            if (cliffNrm1 != null && mat.HasProperty("_CliffNormalMap"))
            {
                mat.SetTexture("_CliffNormalMap", cliffNrm1);
            }
            if (cliffDiff2 != null && mat.HasProperty("_CliffRockMap2"))
            {
                mat.SetTexture("_CliffRockMap2", cliffDiff2);
            }
            if (cliffNrm2 != null && mat.HasProperty("_CliffNormalMap2"))
            {
                mat.SetTexture("_CliffNormalMap2", cliffNrm2);
            }
            if (mat.HasProperty("_CliffRockColor"))
            {
                mat.SetColor("_CliffRockColor", new Color(0.30f, 0.33f, 0.37f, 1f));
                if (mat.HasProperty("_CliffWarmColor"))
                {
                    mat.SetColor("_CliffWarmColor", new Color(0.41f, 0.44f, 0.48f, 1f));
                }
                mat.SetColor("_CliffShadowTint", new Color(0.025f, 0.032f, 0.042f, 1f));
                mat.SetColor("_CliffMossColor", new Color(0.17f, 0.22f, 0.14f, 1f));
                mat.SetFloat("_CliffScaleH", 0.18f);
                mat.SetFloat("_CliffScaleV", 0.26f);
                mat.SetFloat("_CliffStrataStrength", 0.85f);
                mat.SetFloat("_CliffSlopeStart", 0.88f);
                mat.SetFloat("_CliffSlopeFull", 0.58f);
                mat.SetFloat("_CliffSmoothness", 0.12f);
            }
            EditorUtility.SetDirty(mat);
            s_TriplanarTerrainMat = mat;
            return mat;
        }

        /// <summary>获取程序化哥特废墟砌体统一使用的冷灰风化做旧条石主材质，自带墙根返潮青苔、雨水竖向乌痕、烟熏斑驳与表皮剥落细节。</summary>
        private static Material GetOrCreateWeatheredRuinAshlarMaterial()
        {
            if (s_WeatheredRuinAshlarMat != null)
            {
                return s_WeatheredRuinAshlarMat;
            }

            Texture baseDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_01a_D.PNG");
            Texture baseNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_01a_N.PNG");
            s_WeatheredRuinAshlarMat = CreateOrUpdateWeatheredRuinMaterialAsset(
                "CoA_WeatheredRuinAshlar_Main.mat",
                baseDiff,
                baseNrm,
                new Color(0.24f, 0.26f, 0.29f, 1f),
                new Color(0.43f, 0.46f, 0.50f, 1f),
                new Color(0.53f, 0.56f, 0.60f, 1f),
                groundRefY: 0.0f,
                spallBlend: 0.50f,
                weatheringIntensity: 1.32f);
            return s_WeatheredRuinAshlarMat;
        }

        /// <summary>获取程序化哥特废墟内凹尖拱线脚、玫瑰窗棂与断口凹槽使用的深冷灰雕花做旧材质，与主条石保持同一套灰烬风化色谱并拉开浮雕层次。</summary>
        private static Material GetOrCreateWeatheredRuinCarvedTrimMaterial()
        {
            if (s_WeatheredRuinCarvedTrimMat != null)
            {
                return s_WeatheredRuinCarvedTrimMat;
            }

            Texture baseDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_D.PNG");
            Texture baseNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_N.PNG");
            s_WeatheredRuinCarvedTrimMat = CreateOrUpdateWeatheredRuinMaterialAsset(
                "CoA_WeatheredRuinCarved_Trim.mat",
                baseDiff,
                baseNrm,
                new Color(0.20f, 0.22f, 0.25f, 1f),
                new Color(0.36f, 0.39f, 0.43f, 1f),
                new Color(0.47f, 0.50f, 0.54f, 1f),
                groundRefY: 0.0f,
                spallBlend: 0.54f,
                weatheringIntensity: 1.36f);
            return s_WeatheredRuinCarvedTrimMat;
        }

        /// <summary>创建或更新采用AshWeatheredRuinMasonry着色器的冷灰做旧石材材质资产，绑定原构件法线与世界空间破损石纹贴图。</summary>
        private static Material CreateOrUpdateWeatheredRuinMaterialAsset(
            string fileName,
            Texture baseDiff,
            Texture baseNrm,
            Color shadowCol,
            Color midCol,
            Color highlightCol,
            float groundRefY,
            float spallBlend,
            float weatheringIntensity)
        {
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/" + fileName;
            Shader ruinShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshWeatheredRuinMasonry.shader");
            if (ruinShader == null)
            {
                ruinShader = Shader.Find("DarkSouls/Environment/AshWeatheredRuinMasonry");
            }
            if (ruinShader == null)
            {
                ruinShader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(ruinShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = ruinShader;
            }

            Texture dmgDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_D.PNG");
            Texture dmgNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Textures/T_BrickWall_Damaged_01b_N.PNG");
            Texture crackNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            Texture mossDiff = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_Moss_detail_01_BC.TGA");

            Texture finalBase = baseDiff != null ? baseDiff : dmgDiff;
            Texture finalBump = baseNrm != null ? baseNrm : dmgNrm;

            if (finalBase != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", finalBase);
            }
            if (finalBump != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", finalBump);
            }
            if (dmgDiff != null && mat.HasProperty("_DamagedMap"))
            {
                mat.SetTexture("_DamagedMap", dmgDiff);
            }
            if (dmgNrm != null && mat.HasProperty("_DamagedNormalMap"))
            {
                mat.SetTexture("_DamagedNormalMap", dmgNrm);
            }
            if (crackNrm != null && mat.HasProperty("_CrackNormalMap"))
            {
                mat.SetTexture("_CrackNormalMap", crackNrm);
            }
            if (mossDiff != null && mat.HasProperty("_MossMap"))
            {
                mat.SetTexture("_MossMap", mossDiff);
            }

            if (mat.HasProperty("_StoneShadowColor"))
            {
                mat.SetColor("_StoneShadowColor", shadowCol);
                mat.SetColor("_StoneMidColor", midCol);
                mat.SetColor("_StoneHighlightColor", highlightCol);
                mat.SetColor("_DampBaseColor", new Color(0.13f, 0.16f, 0.14f, 1f));
                mat.SetColor("_SootStainColor", new Color(0.20f, 0.22f, 0.25f, 1f));
                mat.SetColor("_LichenAshColor", new Color(0.69f, 0.71f, 0.69f, 1f));
                mat.SetFloat("_BaseUVScale", 1.0f);
                mat.SetFloat("_WorldDamageScale", 0.28f);
                mat.SetFloat("_GroundRefY", groundRefY);
                mat.SetFloat("_DampHeight", 2.15f);
                mat.SetFloat("_WeatheringIntensity", weatheringIntensity);
                mat.SetFloat("_SpallBlend", spallBlend);
                mat.SetFloat("_BumpStrength", 1.42f);
                mat.SetFloat("_Smoothness", 0.12f);
            }
            else if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", midCol);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>从任意第三方石材材质中自动提取烘焙漫反射贴图与法线贴图，使转换到做旧着色器后仍保留原构件的浮雕线脚凹凸。</summary>
        private static void ExtractBakedDiffuseAndNormalTextures(Material original, out Texture foundDiff, out Texture foundNrm)
        {
            foundDiff = null;
            foundNrm = null;
            if (original == null)
            {
                return;
            }

            if (original.HasProperty("_BaseMap") && original.GetTexture("_BaseMap") != null)
            {
                foundDiff = original.GetTexture("_BaseMap");
            }
            else if (original.HasProperty("_MainTex") && original.GetTexture("_MainTex") != null)
            {
                foundDiff = original.GetTexture("_MainTex");
            }
            else if (original.HasProperty("Texture2D_2A1A8040") && original.GetTexture("Texture2D_2A1A8040") != null)
            {
                foundDiff = original.GetTexture("Texture2D_2A1A8040");
            }

            if (original.HasProperty("_BumpMap") && original.GetTexture("_BumpMap") != null)
            {
                foundNrm = original.GetTexture("_BumpMap");
            }
            else if (original.HasProperty("_NormalMap") && original.GetTexture("_NormalMap") != null)
            {
                foundNrm = original.GetTexture("_NormalMap");
            }

            string[] texProps = original.GetTexturePropertyNames();
            for (int i = 0; i < texProps.Length; i++)
            {
                Texture tex = original.GetTexture(texProps[i]);
                if (tex == null)
                {
                    continue;
                }
                string tPath = AssetDatabase.GetAssetPath(tex).ToLowerInvariant();
                if (foundNrm == null && (tPath.Contains("_n.") || tPath.Contains("_normal") || tPath.Contains("_nrm")))
                {
                    foundNrm = tex;
                }
                else if (foundDiff == null && (tPath.Contains("_d.") || tPath.Contains("_diffuse") || tPath.Contains("_bc.") || tPath.Contains("_albedo")))
                {
                    foundDiff = tex;
                }
            }
        }

        /// <summary>为处在不同台地高程（如下层-2.40m浅水盆地或+0.85m西侧出生石台）的废墟层级绑定匹配的墙根返潮起算高度材质副本。</summary>
        private static void ApplyElevationWeatheringToHierarchy(GameObject rootGo, string elevationKey, float groundRefY)
        {
            if (rootGo == null)
            {
                return;
            }

            MeshRenderer[] renderers = rootGo.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                Material[] mats = mr.sharedMaterials;
                bool modified = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null || src.shader == null || src.shader.name != "DarkSouls/Environment/AshWeatheredRuinMasonry")
                    {
                        continue;
                    }

                    string cacheKey = src.name + "_" + elevationKey;
                    if (!ElevationWeatheredMatCache.TryGetValue(cacheKey, out Material elevMat) || elevMat == null)
                    {
                        string path = GeneratedMatDir + "/" + cacheKey + ".mat";
                        elevMat = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (elevMat == null)
                        {
                            elevMat = new Material(src);
                            AssetDatabase.CreateAsset(elevMat, path);
                        }
                        else
                        {
                            elevMat.shader = src.shader;
                            elevMat.CopyPropertiesFromMaterial(src);
                        }
                        elevMat.SetFloat("_GroundRefY", groundRefY);
                        EditorUtility.SetDirty(elevMat);
                        ElevationWeatheredMatCache[cacheKey] = elevMat;
                    }

                    mats[i] = elevMat;
                    modified = true;
                }
                if (modified)
                {
                    mr.sharedMaterials = mats;
                }
            }
        }

        /// <summary>将不同第三方素材包（GothicExterior暖黄砂岩、Dark Fantasy Environment冷蓝砖石、PBR Graveyard褐石）的废墟建筑材质统一转换为同一套冷灰风化做旧石材材质。</summary>
        private static Material GetSanitizedNonMetallicStoneMaterial(Material original)
        {
            if (original == null)
            {
                return null;
            }
            if (NonMetallicStoneCache.TryGetValue(original, out Material cached) && cached != null)
            {
                return cached;
            }

            string origPath = AssetDatabase.GetAssetPath(original);
            if (string.IsNullOrEmpty(origPath))
            {
                return original;
            }

            string matName = Path.GetFileNameWithoutExtension(origPath).ToLowerInvariant();
            if (matName.Contains("m_big_rock"))
            {
                bool isSet2 = matName.Contains("rock_2") || matName.Contains("rock_3");
                Material photoRock = GetOrCreatePhotoscannedMossRockMaterial(isSet2);
                NonMetallicStoneCache[original] = photoRock;
                return photoRock;
            }

            // 1. GothicExterior全系材质：除火焰、水洼、云片与枯树干外，攀爬藤蔓压暗为枯败灰褐，其余全部哥特建筑石材/扶壁/檐口/浮雕/墓碑/碎石统一转入AshWeatheredRuinMasonry做旧着色器！
            if (origPath.StartsWith("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/"))
            {
                if (matName.Contains("fire") || matName.Contains("cloud") || matName.Contains("puddle") || matName.Contains("torch") || matName.Contains("deadtree") || matName.Contains("windowglass"))
                {
                    return original;
                }

                // 将鲜黄绿色攀爬常春藤（M_ClimberLeaf / M_Climber）压暗去饱和为灰烬墓地枯死暗褐藤蔓，供攀附废墟残墙做旧使用
                if (matName.Contains("climber") || matName.Contains("driedgrass"))
                {
                    Directory.CreateDirectory(GeneratedMatDir);
                    string vinePath = GeneratedMatDir + "/CoA_Withered_" + Path.GetFileNameWithoutExtension(origPath) + ".mat";
                    Material vineClone = AssetDatabase.LoadAssetAtPath<Material>(vinePath);
                    if (vineClone == null)
                    {
                        vineClone = new Material(original);
                        AssetDatabase.CreateAsset(vineClone, vinePath);
                    }
                    else
                    {
                        vineClone.shader = original.shader;
                        vineClone.CopyPropertiesFromMaterial(original);
                    }

                    Color deadTint = matName.Contains("driedgrass")
                        ? new Color(0.38f, 0.37f, 0.32f, 0f)
                        : new Color(0.22f, 0.23f, 0.19f, 0f);
                    if (vineClone.HasProperty("_Color_Multiply"))
                    {
                        vineClone.SetFloat("_Color_Multiply", matName.Contains("driedgrass") ? 0.62f : 0.36f);
                    }
                    if (vineClone.HasProperty("Color_AF14EE56"))
                    {
                        vineClone.SetColor("Color_AF14EE56", deadTint);
                    }
                    if (vineClone.HasProperty("_BaseColor"))
                    {
                        vineClone.SetColor("_BaseColor", new Color(deadTint.r, deadTint.g, deadTint.b, 1f));
                    }
                    EditorUtility.SetDirty(vineClone);
                    NonMetallicStoneCache[original] = vineClone;
                    return vineClone;
                }

                ExtractBakedDiffuseAndNormalTextures(original, out Texture geDiff, out Texture geNrm);
                bool isDebrisOrGrave = matName.Contains("debris") || matName.Contains("rubble") || matName.Contains("chunk") || matName.Contains("ruins") || matName.Contains("grave");
                bool isTrimOrOrnament = matName.Contains("trim") || matName.Contains("ornament") || matName.Contains("ledge") || matName.Contains("buttress") || matName.Contains("pillar") || matName.Contains("statue");
                Color midCol = isDebrisOrGrave
                    ? new Color(0.38f, 0.41f, 0.45f, 1f)
                    : (isTrimOrOrnament ? new Color(0.41f, 0.44f, 0.48f, 1f) : new Color(0.43f, 0.46f, 0.50f, 1f));
                Color hiCol = isDebrisOrGrave
                    ? new Color(0.49f, 0.52f, 0.55f, 1f)
                    : new Color(0.53f, 0.56f, 0.60f, 1f);

                Material geWeathered = CreateOrUpdateWeatheredRuinMaterialAsset(
                    "CoA_RuinGE_" + Path.GetFileNameWithoutExtension(origPath) + ".mat",
                    geDiff,
                    geNrm,
                    new Color(0.24f, 0.26f, 0.29f, 1f),
                    midCol,
                    hiCol,
                    groundRefY: 0.0f,
                    spallBlend: isDebrisOrGrave ? 0.58f : 0.48f,
                    weatheringIntensity: isDebrisOrGrave ? 1.38f : 1.30f);
                NonMetallicStoneCache[original] = geWeathered;
                return geWeathered;
            }

            // 2. PBR Graveyard石质建筑、柱础、石棺与墓碑统一转入同一套冷灰风化做旧着色器（严格跳过枯树LOD十字片M_deadtree_02_cross与树皮材质！）
            if (origPath.StartsWith("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/"))
            {
                if (matName.Contains("tree") || matName.Contains("bark") || matName.Contains("branch") || matName.Contains("leaf") || matName.Contains("root") || matName.Contains("foliage") || matName.Contains("moss"))
                {
                    return original;
                }

                if (matName.Contains("tile"))
                {
                    ExtractBakedDiffuseAndNormalTextures(original, out Texture tileDiff, out Texture tileNrm);
                    Material gyTile = CreateOrUpdateWeatheredRuinMaterialAsset(
                        "CoA_GY_" + Path.GetFileNameWithoutExtension(origPath) + ".mat",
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
                    NonMetallicStoneCache[original] = gyTile;
                    return gyTile;
                }

                if (matName.Contains("wall_rock") || matName.Contains("column") || matName.Contains("grave") || matName.Contains("sockle") || matName.Contains("cross") || matName.Contains("sarcophagus") || matName.Contains("statue"))
                {
                    ExtractBakedDiffuseAndNormalTextures(original, out Texture gyDiff, out Texture gyNrm);
                    Material gyWeathered = CreateOrUpdateWeatheredRuinMaterialAsset(
                        "CoA_RuinGY_" + Path.GetFileNameWithoutExtension(origPath) + ".mat",
                        gyDiff,
                        gyNrm,
                        new Color(0.16f, 0.18f, 0.21f, 1f),
                        new Color(0.44f, 0.47f, 0.51f, 1f),
                        new Color(0.62f, 0.65f, 0.68f, 1f),
                        groundRefY: 0.0f,
                        spallBlend: 0.50f,
                        weatheringIntensity: 1.30f);
                    NonMetallicStoneCache[original] = gyWeathered;
                    return gyWeathered;
                }
                return original;
            }

            if (!origPath.StartsWith("Assets/ThirdParty/Dark Fantasy Environment/Materials/"))
            {
                return original;
            }

            if (matName.Contains("glass") || matName.Contains("metal") || matName.Contains("iron") || matName.Contains("gold") || matName.Contains("wood") || matName.Contains("candle") || matName.Contains("bone") || matName.Contains("fire") || matName.Contains("grass") || matName.Contains("plant") || matName.Contains("tree"))
            {
                return original;
            }

            if (matName.Contains("m_cliff") || matName.Contains("m_rocks"))
            {
                Material cliffMat = GetOrCreateSculptedCliffModuleMaterial();
                NonMetallicStoneCache[original] = cliffMat;
                return cliffMat;
            }

            // 3. Dark Fantasy Environment哥特尖拱、柱墩、碎石与雕像全部转入同一套AshWeatheredRuinMasonry冷灰做旧着色器，彻底消除冷蓝砖石与暖黄砂岩的素材包割裂感！
            ExtractBakedDiffuseAndNormalTextures(original, out Texture dfeDiff, out Texture dfeNrm);
            Material dfeWeathered = CreateOrUpdateWeatheredRuinMaterialAsset(
                "CoA_RuinDFE_" + Path.GetFileNameWithoutExtension(origPath) + ".mat",
                dfeDiff,
                dfeNrm,
                new Color(0.17f, 0.19f, 0.22f, 1f),
                new Color(0.47f, 0.50f, 0.54f, 1f),
                new Color(0.65f, 0.68f, 0.71f, 1f),
                groundRefY: 0.0f,
                spallBlend: 0.48f,
                weatheringIntensity: 1.32f);
            NonMetallicStoneCache[original] = dfeWeathered;
            return dfeWeathered;
        }

        /// <summary>伪随机哈希函数，返回0到1之间的确定性浮点数供岩层块状节理位移计算使用。</summary>
        private static float StrataHash01(int n)
        {
            int x = (n << 13) ^ n;
            int m = (x * (x * x * 15731 + 789221) + 1376312589) & 0x7fffffff;
            return m / 2147483647.0f;
        }

        /// <summary>向三维网格缓冲区追加一个带精确平面外法线与米制UV的单面闭合四边形，确保无重叠双层三角面。</summary>
        private static void AppendSolidQuad(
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
            Vector2 uv3)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-8f)
            {
                return;
            }
            n.Normalize();
            int baseIdx = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);
            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
            tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
        }

        /// <summary>向三维网格缓冲区追加一个带精确平面外法线与米制UV的单个三角形。</summary>
        private static void AppendSolidTri(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector2 uv0,
            Vector2 uv1,
            Vector2 uv2)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-8f)
            {
                return;
            }
            n.Normalize();
            int baseIdx = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2);
            norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2);
            tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
        }

        /// <summary>
        /// 创建完全闭合双侧厚体三维石砌哥特三角山墙网格（彻底取消单层纸片网格与重叠双面，支持右侧残损阶梯断口以及山墙尖顶真实的贯通矩形通风窗洞）。
        /// </summary>
        private static Mesh GetOrCreateGothicGableMesh(
            string assetName,
            float width,
            float height,
            float thickness,
            bool brokenRightSlope,
            bool hasThroughRectWindow)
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

            float hw = width * 0.5f;
            float ht = thickness * 0.5f;
            const float uvScale = 0.24f;

            // 注意：当山墙以Euler(0,-90,0)面向-X相机摆放时，本地+X对应屏幕左侧（北），本地-X对应屏幕右侧（南侧临路残口）
            Vector2[] poly = brokenRightSlope
                ? new[]
                {
                    new Vector2(-hw, 0f),
                    new Vector2(hw, 0f),
                    new Vector2(hw, height * 0.12f),
                    new Vector2(0f, height),
                    new Vector2(-hw * 0.42f, height * 0.62f),
                    new Vector2(-hw * 0.58f, height * 0.48f),
                    new Vector2(-hw * 0.78f, height * 0.30f),
                    new Vector2(-hw, height * 0.16f)
                }
                : new[]
                {
                    new Vector2(-hw, 0f),
                    new Vector2(hw, 0f),
                    new Vector2(0f, height)
                };

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            if (!hasThroughRectWindow)
            {
                for (int i = 1; i < poly.Length - 1; i++)
                {
                    Vector2 a = poly[0];
                    Vector2 b = poly[i + 1];
                    Vector2 c = poly[i];
                    AppendSolidTri(
                        verts, norms, uvs, tris,
                        new Vector3(a.x, a.y, ht), new Vector3(c.x, c.y, ht), new Vector3(b.x, b.y, ht),
                        a * uvScale, c * uvScale, b * uvScale);
                    AppendSolidTri(
                        verts, norms, uvs, tris,
                        new Vector3(a.x, a.y, -ht), new Vector3(b.x, b.y, -ht), new Vector3(c.x, c.y, -ht),
                        new Vector2(-a.x, a.y) * uvScale, new Vector2(-b.x, b.y) * uvScale, new Vector2(-c.x, c.y) * uvScale);
                }
            }
            else
            {
                // 贯通山墙正反两面的真实三维石砌小矩形窗洞（对标概念图2/图4山墙尖顶正中偏下的镂空方窗！）
                float wx0 = -0.44f;
                float wx1 = 0.44f;
                float wy0 = height * 0.24f;
                float wy1 = height * 0.56f;
                Vector2[] win =
                {
                    new Vector2(wx0, wy0),
                    new Vector2(wx1, wy0),
                    new Vector2(wx1, wy1),
                    new Vector2(wx0, wy1)
                };

                // 外轮廓每条有向边与内窗洞对应角点构成严丝合缝的环形三角剖分（零重叠、零裂缝）
                int ClosestWinCorner(Vector2 pt)
                {
                    if (pt.x >= 0f && pt.y <= (wy0 + wy1) * 0.5f) return 1;
                    if (pt.x >= 0f) return 2;
                    if (pt.y > (wy0 + wy1) * 0.5f) return 3;
                    return 0;
                }

                for (int i = 0; i < poly.Length; i++)
                {
                    Vector2 pA = poly[i];
                    Vector2 pB = poly[(i + 1) % poly.Length];
                    int wA = ClosestWinCorner(pA);
                    int wB = ClosestWinCorner(pB);

                    Vector2 rA = win[wA];
                    AppendSolidTri(
                        verts, norms, uvs, tris,
                        new Vector3(pA.x, pA.y, ht), new Vector3(rA.x, rA.y, ht), new Vector3(pB.x, pB.y, ht),
                        pA * uvScale, rA * uvScale, pB * uvScale);
                    AppendSolidTri(
                        verts, norms, uvs, tris,
                        new Vector3(pA.x, pA.y, -ht), new Vector3(pB.x, pB.y, -ht), new Vector3(rA.x, rA.y, -ht),
                        new Vector2(-pA.x, pA.y) * uvScale, new Vector2(-pB.x, pB.y) * uvScale, new Vector2(-rA.x, rA.y) * uvScale);

                    int curW = wA;
                    while (curW != wB)
                    {
                        int nextW = (curW + 1) % 4;
                        Vector2 c0 = win[curW];
                        Vector2 c1 = win[nextW];
                        AppendSolidTri(
                            verts, norms, uvs, tris,
                            new Vector3(pB.x, pB.y, ht), new Vector3(c0.x, c0.y, ht), new Vector3(c1.x, c1.y, ht),
                            pB * uvScale, c0 * uvScale, c1 * uvScale);
                        AppendSolidTri(
                            verts, norms, uvs, tris,
                            new Vector3(pB.x, pB.y, -ht), new Vector3(c1.x, c1.y, -ht), new Vector3(c0.x, c0.y, -ht),
                            new Vector2(-pB.x, pB.y) * uvScale, new Vector2(-c1.x, c1.y) * uvScale, new Vector2(-c0.x, c0.y) * uvScale);
                        curW = nextW;
                    }
                }

                // 补齐矩形窗洞内部的四面石窗框厚度内壁（窗台、窗楣与左右窗侧壁）
                for (int w = 0; w < 4; w++)
                {
                    Vector2 cA = win[w];
                    Vector2 cB = win[(w + 1) % 4];
                    float eLen = Vector2.Distance(cA, cB);
                    AppendSolidQuad(
                        verts, norms, uvs, tris,
                        new Vector3(cA.x, cA.y, ht),
                        new Vector3(cA.x, cA.y, -ht),
                        new Vector3(cB.x, cB.y, -ht),
                        new Vector3(cB.x, cB.y, ht),
                        new Vector2(0f, 0f),
                        new Vector2(thickness * uvScale, 0f),
                        new Vector2(thickness * uvScale, eLen * uvScale),
                        new Vector2(0f, eLen * uvScale));
                }
            }

            // 外周侧面厚度实心封边（法线严格朝向多边形外侧）
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Length];
                float edgeLen = Vector2.Distance(a, b);
                AppendSolidQuad(
                    verts, norms, uvs, tris,
                    new Vector3(a.x, a.y, ht),
                    new Vector3(a.x, a.y, -ht),
                    new Vector3(b.x, b.y, -ht),
                    new Vector3(b.x, b.y, ht),
                    new Vector2(0f, 0f),
                    new Vector2(0f, thickness * uvScale),
                    new Vector2(edgeLen * uvScale, thickness * uvScale),
                    new Vector2(edgeLen * uvScale, 0f));
            }

            // 在山墙斜坡顶面直接一体生成精确贴合坡顶、不超出尖峰交叉的实心三维石压顶条（厚度0.20m，前后挑檐0.09m）
            void AppendGableCopingCap(Vector2 sA, Vector2 sB)
            {
                Vector2 dir = (sB - sA).normalized;
                Vector2 upN = new Vector2(-dir.y, dir.x);
                if (upN.y < 0f)
                {
                    upN = -upN;
                }
                const float capThick = 0.20f;
                float hz = ht + 0.09f;
                Vector2 tA = sA + upN * capThick;
                Vector2 tB = sB + upN * capThick;
                float len = Vector2.Distance(sA, sB);

                // 正反立面
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(sA.x, sA.y, hz), new Vector3(sB.x, sB.y, hz), new Vector3(tB.x, tB.y, hz), new Vector3(tA.x, tA.y, hz),
                    Vector2.zero, new Vector2(len * uvScale, 0f), new Vector2(len * uvScale, 0.08f), new Vector2(0f, 0.08f));
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(sB.x, sB.y, -hz), new Vector3(sA.x, sA.y, -hz), new Vector3(tA.x, tA.y, -hz), new Vector3(tB.x, tB.y, -hz),
                    Vector2.zero, new Vector2(len * uvScale, 0f), new Vector2(len * uvScale, 0.08f), new Vector2(0f, 0.08f));
                // 顶面与底挑檐面
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(tA.x, tA.y, hz), new Vector3(tB.x, tB.y, hz), new Vector3(tB.x, tB.y, -hz), new Vector3(tA.x, tA.y, -hz),
                    Vector2.zero, new Vector2(len * uvScale, 0f), new Vector2(len * uvScale, 0.25f), new Vector2(0f, 0.25f));
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(sB.x, sB.y, hz), new Vector3(sA.x, sA.y, hz), new Vector3(sA.x, sA.y, -hz), new Vector3(sB.x, sB.y, -hz),
                    Vector2.zero, new Vector2(len * uvScale, 0f), new Vector2(len * uvScale, 0.25f), new Vector2(0f, 0.25f));
                // 两端堵头
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(sA.x, sA.y, -hz), new Vector3(sA.x, sA.y, hz), new Vector3(tA.x, tA.y, hz), new Vector3(tA.x, tA.y, -hz),
                    Vector2.zero, new Vector2(0.25f, 0f), new Vector2(0.25f, 0.08f), new Vector2(0f, 0.08f));
                AppendSolidQuad(verts, norms, uvs, tris,
                    new Vector3(sB.x, sB.y, hz), new Vector3(sB.x, sB.y, -hz), new Vector3(tB.x, tB.y, -hz), new Vector3(tB.x, tB.y, hz),
                    Vector2.zero, new Vector2(0.25f, 0f), new Vector2(0.25f, 0.08f), new Vector2(0f, 0.08f));
            }

            float leftEaveH = brokenRightSlope ? height * 0.12f : 0f;
            AppendGableCopingCap(new Vector2(hw, leftEaveH), new Vector2(0f, height));
            if (brokenRightSlope)
            {
                AppendGableCopingCap(new Vector2(0f, height), new Vector2(-hw * 0.42f, height * 0.62f));
            }
            else
            {
                AppendGableCopingCap(new Vector2(0f, height), new Vector2(-hw, 0f));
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

        /// <summary>在指定父节点下创建与GothicExterior石砖材质一致的双侧实心哥特三角山墙（含一体成型斜坡压顶石条与残口散砖）。</summary>
        private static GameObject CreateGothicGablePediment(
            Transform parent,
            string objName,
            Vector3 bottomCenter,
            Quaternion rotation,
            float width,
            float height,
            float thickness,
            bool brokenRightSlope,
            bool hasThroughRectWindow = false)
        {
            Mesh gableMesh = GetOrCreateGothicGableMesh(
                assetName: objName.Replace(" ", "_"),
                width: width,
                height: height,
                thickness: thickness,
                brokenRightSlope: brokenRightSlope,
                hasThroughRectWindow: hasThroughRectWindow);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = bottomCenter;
            go.transform.rotation = rotation;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = gableMesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material brickMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/M_BrickWall_01a.mat");
            if (brickMat != null)
            {
                mr.sharedMaterial = GetSanitizedNonMetallicStoneMaterial(brickMat);
            }
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = gableMesh;

            float hw = width * 0.5f;
            if (brokenRightSlope)
            {
                string[] bricks = { GE + "SM_Brick_02a.prefab", GE + "SM_Brick_07a.prefab", GE + "SM_Brick_10a.prefab" };
                Vector3[] stepLocals =
                {
                    new Vector3(-hw * 0.52f, height * 0.50f, 0f),
                    new Vector3(-hw * 0.68f, height * 0.36f, 0f),
                    new Vector3(-hw * 0.85f, height * 0.20f, 0f)
                };
                for (int b = 0; b < stepLocals.Length; b++)
                {
                    PlaceAlignedPrefab(bricks[b % bricks.Length], go.transform, bottomCenter + rotation * stepLocals[b], rotation * Quaternion.Euler(0f, b * 90f, 0f), Vector3.one * 1.18f, 0.04f, false);
                }
            }
            else
            {
                PlaceAlignedPrefab(
                    DFE + "Modular Pieces/SM_finial_01.prefab",
                    go.transform,
                    bottomCenter + rotation * new Vector3(0f, height + 0.12f, 0f),
                    rotation,
                    Vector3.one * 1.15f,
                    0.02f);
            }

            return go;
        }

        /// <summary>生成概念图6（山巅主教堂前直径24m无篝火圆广场）专用的同心环楔形风化石砖三维网格，呈现放射灰缝与微微起伏的古石块边缘。</summary>
        private static GameObject CreateConcentricStonePlaza(
            Transform parent,
            string objName,
            Vector3 center,
            Quaternion rotation,
            float outerRadius)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = "CoA_ConcentricStonePlaza";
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

            const int ringCount = 9;
            const float gapRadial = 0.045f;
            const float blockHeight = 0.11f;
            const float uvScale = 0.28f;

            // 1. 底层深灰砂浆圆底盘（填实石砖灰缝底部，防止透空）
            const int baseSegs = 48;
            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, 0.015f, 0f));
            norms.Add(Vector3.up);
            uvs.Add(Vector2.zero);
            for (int s = 0; s <= baseSegs; s++)
            {
                float a = (s / (float)baseSegs) * Mathf.PI * 2f;
                float bx = Mathf.Cos(a) * (outerRadius + 0.08f);
                float bz = Mathf.Sin(a) * (outerRadius + 0.08f);
                verts.Add(new Vector3(bx, 0.015f, bz));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(bx, bz) * uvScale);
            }
            for (int s = 0; s < baseSegs; s++)
            {
                tris.Add(centerIdx);
                tris.Add(centerIdx + s + 2);
                tris.Add(centerIdx + s + 1);
            }

            // 2. 九圈同心楔形古石砖（每块石砖具备独立微高差、倒角顶面与四壁立面，使侧逆天光清晰勾勒同心圆环缝隙）
            for (int r = 0; r < ringCount; r++)
            {
                float r0 = (r / (float)ringCount) * outerRadius + (r == 0 ? 0.02f : gapRadial * 0.5f);
                float r1 = ((r + 1) / (float)ringCount) * outerRadius - gapRadial * 0.5f;
                int segs = 10 + r * 6;
                float angleOffset = (r % 2) * (Mathf.PI / segs);

                for (int s = 0; s < segs; s++)
                {
                    float aSpan = (Mathf.PI * 2f) / segs;
                    float angGap = Mathf.Min(aSpan * 0.06f, 0.035f / Mathf.Max(0.6f, (r0 + r1) * 0.5f));
                    float a0 = angleOffset + s * aSpan + angGap;
                    float a1 = angleOffset + (s + 1) * aSpan - angGap;

                    float hHash = StrataHash01(r * 131 + s * 37 + 19);
                    float topY = blockHeight + (hHash - 0.5f) * 0.024f;
                    float bevel = 0.025f;

                    Vector3 b00 = new Vector3(Mathf.Cos(a0) * r0, 0f, Mathf.Sin(a0) * r0);
                    Vector3 b10 = new Vector3(Mathf.Cos(a1) * r0, 0f, Mathf.Sin(a1) * r0);
                    Vector3 b11 = new Vector3(Mathf.Cos(a1) * r1, 0f, Mathf.Sin(a1) * r1);
                    Vector3 b01 = new Vector3(Mathf.Cos(a0) * r1, 0f, Mathf.Sin(a0) * r1);

                    float tr0 = r0 + bevel;
                    float tr1 = Mathf.Max(tr0 + 0.05f, r1 - bevel);
                    Vector3 t00 = new Vector3(Mathf.Cos(a0) * tr0, topY, Mathf.Sin(a0) * tr0);
                    Vector3 t10 = new Vector3(Mathf.Cos(a1) * tr0, topY, Mathf.Sin(a1) * tr0);
                    Vector3 t11 = new Vector3(Mathf.Cos(a1) * tr1, topY, Mathf.Sin(a1) * tr1);
                    Vector3 t01 = new Vector3(Mathf.Cos(a0) * tr1, topY, Mathf.Sin(a0) * tr1);

                    Vector2 uvShift = new Vector2((hHash * 3.7f) % 1f, ((hHash * 7.3f) % 1f));
                    int vt = verts.Count;
                    verts.Add(t00); verts.Add(t10); verts.Add(t11); verts.Add(t01);
                    Vector3 topN = new Vector3((hHash - 0.5f) * 0.04f, 1f, ((StrataHash01(r * 53 + s) - 0.5f) * 0.04f)).normalized;
                    for (int k = 0; k < 4; k++)
                    {
                        norms.Add(topN);
                    }
                    uvs.Add(new Vector2(t00.x, t00.z) * uvScale + uvShift);
                    uvs.Add(new Vector2(t10.x, t10.z) * uvScale + uvShift);
                    uvs.Add(new Vector2(t11.x, t11.z) * uvScale + uvShift);
                    uvs.Add(new Vector2(t01.x, t01.z) * uvScale + uvShift);
                    tris.Add(vt); tris.Add(vt + 2); tris.Add(vt + 1);
                    tris.Add(vt); tris.Add(vt + 3); tris.Add(vt + 2);

                    (Vector3 pA, Vector3 pB, Vector3 qB, Vector3 qA)[] sides =
                    {
                        (b01, b11, t11, t01),
                        (b10, b00, t00, t10),
                        (b11, b10, t10, t11),
                        (b00, b01, t01, t00)
                    };
                    foreach (var sd in sides)
                    {
                        int vs = verts.Count;
                        Vector3 sn = Vector3.Cross(sd.qA - sd.pA, sd.pB - sd.pA).normalized;
                        verts.Add(sd.pA); verts.Add(sd.pB); verts.Add(sd.qB); verts.Add(sd.qA);
                        for (int k = 0; k < 4; k++)
                        {
                            norms.Add(sn);
                        }
                        uvs.Add(new Vector2(0f, 0f));
                        uvs.Add(new Vector2(0.4f, 0f));
                        uvs.Add(new Vector2(0.4f, 0.08f));
                        uvs.Add(new Vector2(0f, 0.08f));
                        tris.Add(vs); tris.Add(vs + 1); tris.Add(vs + 2);
                        tris.Add(vs); tris.Add(vs + 2); tris.Add(vs + 3);
                    }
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
            go.transform.position = center;
            go.transform.rotation = rotation;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateSanctuaryWeatheredFlagstoneMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        /// <summary>为地形配置4种深色调《黑暗之魂3》荒草与石楠3D细节原型，并在谷地、崖顶与墓园草皮上刷出自然草丛。</summary>
        private static void PopulateTerrainGrassDetails(TerrainData td, float[,,] alphaWeights, int alphaRes)
        {
            string[] detailPrefabPaths =
            {
                FT + "prefab_Trial_grass_02_1.prefab",
                FT + "prefab_Trial_grass_03_3.prefab",
                FT + "prefab_Trial_herb_03.prefab",
                FT + "prefab_Trial_grass_forest_heather_01.prefab"
            };

            var prototypes = new List<DetailPrototype>();
            Color[] healthyCols =
            {
                new Color(0.32f, 0.42f, 0.25f, 1f),
                new Color(0.38f, 0.46f, 0.28f, 1f),
                new Color(0.28f, 0.36f, 0.22f, 1f),
                new Color(0.36f, 0.40f, 0.27f, 1f)
            };
            Color[] dryCols =
            {
                new Color(0.26f, 0.31f, 0.19f, 1f),
                new Color(0.34f, 0.36f, 0.23f, 1f),
                new Color(0.22f, 0.27f, 0.17f, 1f),
                new Color(0.30f, 0.31f, 0.21f, 1f)
            };

            for (int i = 0; i < detailPrefabPaths.Length; i++)
            {
                GameObject gp = AssetDatabase.LoadAssetAtPath<GameObject>(detailPrefabPaths[i]);
                if (gp == null)
                {
                    continue;
                }
                prototypes.Add(new DetailPrototype
                {
                    prototype = gp,
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.80f,
                    maxWidth = 1.40f,
                    minHeight = 0.55f,
                    maxHeight = 1.15f,
                    healthyColor = healthyCols[i],
                    dryColor = dryCols[i]
                });
            }

            if (prototypes.Count == 0)
            {
                return;
            }

            const int detailRes = 512;
            td.SetDetailResolution(detailRes, 16);
            td.detailPrototypes = prototypes.ToArray();

            for (int p = 0; p < prototypes.Count; p++)
            {
                int[,] map = new int[detailRes, detailRes];
                for (int dz = 0; dz < detailRes; dz++)
                {
                    int az = Mathf.Clamp(dz * alphaRes / detailRes, 0, alphaRes - 1);
                    float wz = TerrainOriginZ + ((dz + 0.5f) / detailRes) * TerrainSizeZ;
                    for (int dx = 0; dx < detailRes; dx++)
                    {
                        float wx = TerrainOriginX + ((dx + 0.5f) / detailRes) * TerrainSizeX;
                        if (wx < -145f || wx > 155f || wz < -145f || wz > 215f)
                        {
                            continue;
                        }
                        float dxProm = wx - 52f;
                        float dzProm = wz - 70f;
                        float uProm = -0.80f * dxProm + 0.60f * dzProm;
                        float vProm = 0.60f * dxProm + 0.80f * dzProm;
                        if ((uProm - 32.5f) * (uProm - 32.5f) + vProm * vProm < 13.5f * 13.5f)
                        {
                            continue;
                        }
                        if (uProm > 72f && uProm < 156f && Mathf.Abs(vProm) < 19.5f)
                        {
                            continue;
                        }

                        int ax = Mathf.Clamp(dx * alphaRes / detailRes, 0, alphaRes - 1);
                        float grassWeight = alphaWeights[az, ax, 0] + alphaWeights[az, ax, 1];
                        if (grassWeight < 0.30f)
                        {
                            continue;
                        }

                        float hash = Mathf.Abs(Mathf.Sin(wx * 1.73f + wz * 2.19f + p * 3.7f));
                        if (p == 0 && grassWeight > 0.35f)
                        {
                            map[dz, dx] = hash > 0.32f ? 5 : 2;
                        }
                        else if (p == 1 && grassWeight > 0.45f && hash > 0.48f)
                        {
                            map[dz, dx] = 3;
                        }
                        else if (p >= 2 && grassWeight > 0.50f && hash > 0.68f)
                        {
                            map[dz, dx] = 2;
                        }
                    }
                }
                td.SetDetailLayer(0, 0, p, map);
            }
        }

        /// <summary>在编辑器模式下对敌人实例采样第一条待机（idle）动画片段，消除T-Pose双臂平伸现象。</summary>
        private static void SampleEnemyIdlePoseInEditor(GameObject enemyInstance)
        {
            if (enemyInstance == null)
            {
                return;
            }
            Animator anim = enemyInstance.GetComponentInChildren<Animator>();
            if (anim == null || anim.runtimeAnimatorController == null)
            {
                return;
            }

            AnimationClip chosen = null;
            foreach (AnimationClip clip in anim.runtimeAnimatorController.animationClips)
            {
                if (clip == null)
                {
                    continue;
                }
                string low = clip.name.ToLowerInvariant();
                if (low.Contains("idle") || low.Contains("stand"))
                {
                    chosen = clip;
                    break;
                }
            }
            if (chosen != null)
            {
                chosen.SampleAnimation(anim.gameObject, Mathf.Min(0.25f, chosen.length * 0.25f));
            }
        }

        /// <summary>
        /// 沿给定崖脚三维折线嵌入整块闭合三维柱状层理岩崖模块（SM_cliff_01~03），严格对齐后方实心山顶高度（消除图3灰色秃山包与圆馒头石堆，零悬空石块）。
        /// </summary>
        private static void PlaceMonolithicCliffWallAlongPolyline(
            Transform parent,
            string groupName,
            Vector3[] basePts,
            Vector3 outwardHintXZ,
            float spacingMeters,
            float widthScale,
            int seed,
            bool addBaseRoots = false,
            Vector3 skipSphereCenter = default(Vector3),
            float skipSphereRadius = 0f,
            Material overrideMaterial = null,
            float frontProtrusion = 4.2f)
        {
            if (basePts == null || basePts.Length < 2)
            {
                return;
            }

            Transform grp = CreateChildGroup(parent, groupName);
            string[] cliffPrefabs =
            {
                DFE + "Nature/SM_cliff_01.prefab",
                DFE + "Nature/SM_cliff_02.prefab",
                DFE + "Nature/SM_cliff_03.prefab"
            };
            string[] rootPrefabs =
            {
                GY + "Trees/Prefabs/Prefab_Roots_2.prefab",
                GY + "Trees/Prefabs/Prefab_Roots_3.prefab"
            };

            Vector3 hint = new Vector3(outwardHintXZ.x, 0f, outwardHintXZ.z);
            if (hint.sqrMagnitude < 1e-4f)
            {
                hint = Vector3.forward;
            }
            hint.Normalize();

            var rng = new System.Random(seed);
            Vector3 prevOut = hint;
            int idx = 0;

            for (int seg = 0; seg < basePts.Length - 1; seg++)
            {
                Vector3 a = basePts[seg];
                Vector3 b = basePts[seg + 1];
                Vector3 diffXZ = new Vector3(b.x - a.x, 0f, b.z - a.z);
                float segLen = diffXZ.magnitude;
                if (segLen < 0.8f)
                {
                    continue;
                }
                Vector3 tang = diffXZ / segLen;
                Vector3 nrmA = new Vector3(-tang.z, 0f, tang.x);
                Vector3 outN = Vector3.Dot(nrmA, prevOut) >= 0f ? nrmA : -nrmA;
                prevOut = outN;

                int steps = Mathf.Max(1, Mathf.RoundToInt(segLen / Mathf.Max(5.5f, spacingMeters)));
                for (int s = 0; s < steps; s++)
                {
                    float t = (s + 0.5f) / steps;
                    Vector3 foot = Vector3.Lerp(a, b, t);

                    if (skipSphereRadius > 0.1f)
                    {
                        float distXZ = Vector2.Distance(new Vector2(foot.x, foot.z), new Vector2(skipSphereCenter.x, skipSphereCenter.z));
                        if (distXZ < skipSphereRadius)
                        {
                            idx++;
                            continue;
                        }
                    }

                    // 向后方实心山体采样真实崖顶森林平台高程，使闭合岩崖顶面与山顶森林齐平，彻底消除山顶裸露圆包或岩块悬空冒顶
                    float crestY = foot.y + 18.0f;
                    float[] backProbes = { 5.0f, 9.5f, 14.5f };
                    foreach (float pd in backProbes)
                    {
                        Vector3 probe = foot - outN * pd;
                        float ty = EvaluateWorldHeight(probe.x, probe.z);
                        if (ty > crestY)
                        {
                            crestY = ty;
                        }
                    }

                    float desiredTotalHeight = Mathf.Clamp((crestY - foot.y) + 2.8f, 14.0f, 39.0f);
                    string modPath = cliffPrefabs[(idx + seed) % cliffPrefabs.Length];
                    float yawFlip = ((idx % 2) * 180f) + Mathf.Lerp(-12f, 12f, (float)rng.NextDouble());
                    Quaternion rot = Quaternion.LookRotation(outN, Vector3.up) * Quaternion.Euler(0f, yawFlip, 0f);

                    GameObject inst = PlacePrefabScaledToHeight(
                        modPath,
                        grp,
                        foot,
                        rot,
                        desiredTotalHeight,
                        widthMultiplier: widthScale * Mathf.Lerp(0.92f, 1.08f, (float)rng.NextDouble()),
                        sinkY: 2.6f,
                        ensureCollider: true);

                    if (inst != null)
                    {
                        if (overrideMaterial != null)
                        {
                            foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                mr.sharedMaterial = overrideMaterial;
                            }
                        }

                        if (TryComputeMeshWorldBounds(inst, out Bounds cb))
                        {
                            // 由于SM_cliff锥台上窄下宽，适度前移frontProtrusion使其棱角柱状岩面饱满凸出实心Terrain崖壁，同时将80%山体深埋入山内！
                            float halfOut = Mathf.Abs(outN.x) * cb.extents.x + Mathf.Abs(outN.z) * cb.extents.z;
                            Vector3 centerXZ = new Vector3(cb.center.x, 0f, cb.center.z);
                            Vector3 footXZ = new Vector3(foot.x, 0f, foot.z);
                            float curProj = Vector3.Dot(centerXZ - footXZ, outN);
                            float targetProj = frontProtrusion - halfOut;
                            inst.transform.position += outN * (targetProj - curProj);
                        }
                    }

                    if (addBaseRoots && (idx % 2 == 0))
                    {
                        Vector3 rootPos = foot - outN * 0.45f + new Vector3(0f, 1.35f + (idx % 3) * 0.55f, 0f);
                        Quaternion rootRot = Quaternion.LookRotation(outN, Vector3.up) * Quaternion.Euler(0f, Mathf.Lerp(-18f, 18f, (float)rng.NextDouble()), 0f);
                        PlaceAlignedPrefab(rootPrefabs[idx % rootPrefabs.Length], grp, rootPos, rootRot, Vector3.one * 1.15f, 0.0f, false);
                    }
                    idx++;
                }
            }
        }

        /// <summary>按期望外法线方向自动判定顶点绕序并追加索引四边形，确保六面体岩体在任意折线走向上均100%朝外闭合。</summary>
        private static void AppendIndexedQuadAutoWinding(
            List<int> tris,
            List<Vector3> verts,
            int i00,
            int i10,
            int i11,
            int i01,
            Vector3 desiredOutward)
        {
            Vector3 cross = Vector3.Cross(verts[i10] - verts[i00], verts[i11] - verts[i00]);
            if (Vector3.Dot(cross, desiredOutward) >= 0f)
            {
                tris.Add(i00); tris.Add(i10); tris.Add(i11);
                tris.Add(i00); tris.Add(i11); tris.Add(i01);
            }
            else
            {
                tris.Add(i00); tris.Add(i11); tris.Add(i10);
                tris.Add(i00); tris.Add(i01); tris.Add(i11);
            }
        }

        /// <summary>计算二维平滑值噪声，供三维岩体断层裂缝与棱角块面雕刻使用。</summary>
        private static float CliffValueNoise2D(float x, float y, int seedOffset)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);

            float v00 = StrataHash01(ix * 73856093 ^ iy * 19349663 ^ seedOffset);
            float v10 = StrataHash01((ix + 1) * 73856093 ^ iy * 19349663 ^ seedOffset);
            float v01 = StrataHash01(ix * 73856093 ^ (iy + 1) * 19349663 ^ seedOffset);
            float v11 = StrataHash01((ix + 1) * 73856093 ^ (iy + 1) * 19349663 ^ seedOffset);
            return Mathf.Lerp(Mathf.Lerp(v00, v10, fx), Mathf.Lerp(v01, v11, fx), fy);
        }

        /// <summary>
        /// 计算西墓门斜向尖拱石阶甬道外壁在任意世界平面坐标(worldX, worldZ)处的山体底面嵌合包络高程：
        /// 全局底界严格不低于地表平台下沿0.72m（从根源上杜绝门顶山体向下探入地下石阶与出生墓室），
        /// 且在地表出口甬道尖拱壳体范围内精确贴合外拱背曲面（比内部天花板拱腹高出至少0.17m，轻咬合外壁石壳0.03m实现严密卡合）。
        /// </summary>
        private static float EvaluateWestCryptTunnelOuterArchLockY(float worldX, float worldZ)
        {
            const float zCenter = -0.50f;
            const float tunnelHalfW = 2.50f;
            const float minGroundSafeY = 0.72f;
            if (worldX < -91.50f || worldX > -69.20f)
            {
                return minGroundSafeY;
            }

            float stairT = Mathf.Clamp01((worldX - (-89.60f)) / 17.00f);
            float floorY = Mathf.Lerp(-9.00f, 0.84f, stairT);
            float springY = Mathf.Min(3.65f, floorY + 4.05f);
            float archRise = Mathf.Lerp(2.10f, 2.12f, stairT);
            float segShellThick = Mathf.Lerp(1.45f, 0.20f, Mathf.Clamp01((worldX - (-75.20f)) / 4.20f));
            float segWallThick = Mathf.Lerp(1.50f, 0.36f, Mathf.Clamp01((worldX - (-75.20f)) / 4.20f));

            float lockShellOffset = Mathf.Max(0.17f, segShellThick - 0.03f);
            float outerVaultHalfW = tunnelHalfW + lockShellOffset;
            float outerWallHalfW = tunnelHalfW + Mathf.Max(0.32f, segWallThick - 0.03f);
            float absDz = Mathf.Abs(worldZ - zCenter);

            if (absDz < outerVaultHalfW)
            {
                float u = absDz / outerVaultHalfW;
                float profile = Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (u + 0.25f) * (u + 0.25f)));
                float maxProfile = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                float normRise = Mathf.Clamp01(profile / maxProfile);
                return Mathf.Max(minGroundSafeY, springY + (archRise + lockShellOffset) * normRise);
            }

            if (absDz < outerWallHalfW + 0.10f)
            {
                float wallDropT = Smoothstep(outerVaultHalfW - 0.02f, outerWallHalfW + 0.10f, absDz);
                return Mathf.Max(minGroundSafeY, Mathf.Lerp(Mathf.Max(minGroundSafeY, springY), minGroundSafeY, wallDropT));
            }

            return minGroundSafeY;
        }

        /// <summary>
        /// 计算西墓门上方及两翼嵌合山体在世界坐标(worldX, worldY, worldZ)处允许向东伸出的最大X边界，
        /// 保证山岩严密贴靠在哥特尖拱外门框与两侧阶梯崩塌挡土残翼背面，绝不穿出门框正面或门楣线脚。
        /// </summary>
        private static float EvaluateWestCryptPortalMaxRockX(float worldX, float worldY, float worldZ)
        {
            // 正置哥特尖拱门框背面（Z∈[-3.18, +2.18], Y<=6.08m）严格收于X<=-70.76m
            if (worldZ >= -3.18f && worldZ <= 2.18f && worldY <= 6.08f)
            {
                return -70.76f;
            }
            // 南北两侧阶梯崩塌挡土残翼背面（Z∈[-6.35, -3.18) 或 (2.18, +5.35], Y<=5.30m）严格收于X<=-70.92m
            if (worldZ >= -6.35f && worldZ <= 5.35f && worldY <= 5.30f)
            {
                return -70.92f;
            }
            return worldX;
        }

        /// <summary>
        /// 生成100%六面全封闭实体三维块状断层岩壁网格（含前侧高密度错层挑台与竖向深裂谷、崖顶厚实青苔封顶台面、后侧封闭背墙、底封板与左右两端实心封头），
        /// 彻底解决Terrain高度场侧面平滑重复与拉高预制体呈圆锥形的问题，并可选按指定底部曲面包络线（如地下拱道尖拱外廓）精确裁切卡合山体底界。
        /// </summary>
        private static GameObject CreateClosedVolumetricCliffMassif(
            Transform parent,
            string assetName,
            Vector3[] basePath,
            Vector3 outwardHintXZ,
            float defaultCrestHeight,
            bool sampleTerrainBackCrest,
            float maxProtrusionMeters,
            float backingDepthMeters,
            float bottomExtendMeters,
            int seed,
            Material overrideMaterial = null,
            bool spawnLedgeTreesAndBoulders = false,
            bool clampCrestToDefaultHeight = false,
            Func<float, float, float> customBottomProfileYAtXZ = null,
            Func<float, float, float, float> customMaxWorldXAtXYZ = null)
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

            // 1. 计算折线总弧长并以约0.36m高精度间距均匀重采样崖脚控制点与平滑外法线
            float totalLen = 0f;
            var cumLens = new float[basePath.Length];
            for (int i = 1; i < basePath.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(basePath[i - 1].x, basePath[i - 1].z), new Vector2(basePath[i].x, basePath[i].z));
                totalLen += Mathf.Max(0.05f, d);
                cumLens[i] = totalLen;
            }
            if (totalLen < 1.2f)
            {
                return null;
            }

            float targetStepU = customBottomProfileYAtXZ != null ? 0.14f : 0.36f;
            int nu = Mathf.Clamp(Mathf.RoundToInt(totalLen / targetStepU), 16, 380);
            var footPts = new Vector3[nu + 1];
            var rawOut = new Vector3[nu + 1];
            Vector3 hint = new Vector3(outwardHintXZ.x, 0f, outwardHintXZ.z);
            if (hint.sqrMagnitude < 1e-4f)
            {
                hint = Vector3.back;
            }
            hint.Normalize();
            Vector3 runningOut = hint;

            int segCursor = 0;
            for (int i = 0; i <= nu; i++)
            {
                float s = (i / (float)nu) * totalLen;
                while (segCursor < basePath.Length - 2 && cumLens[segCursor + 1] < s)
                {
                    segCursor++;
                }
                float segStart = cumLens[segCursor];
                float segEnd = Mathf.Max(segStart + 0.01f, cumLens[segCursor + 1]);
                float t = Mathf.Clamp01((s - segStart) / (segEnd - segStart));
                footPts[i] = Vector3.Lerp(basePath[segCursor], basePath[segCursor + 1], t);

                Vector3 diff = basePath[segCursor + 1] - basePath[segCursor];
                diff.y = 0f;
                if (diff.sqrMagnitude < 1e-5f)
                {
                    diff = Vector3.right;
                }
                diff.Normalize();
                Vector3 candN = new Vector3(-diff.z, 0f, diff.x);
                if (Vector3.Dot(candN, runningOut) < 0f)
                {
                    candN = -candN;
                }
                runningOut = candN;
                rawOut[i] = candN;
            }

            var outNormals = new Vector3[nu + 1];
            for (int i = 0; i <= nu; i++)
            {
                Vector3 sum = Vector3.zero;
                for (int k = Mathf.Max(0, i - 7); k <= Mathf.Min(nu, i + 7); k++)
                {
                    sum += rawOut[k];
                }
                sum.y = 0f;
                outNormals[i] = sum.sqrMagnitude > 1e-5f ? sum.normalized : rawOut[i];
            }

            // 2. 构建不等宽棱柱状垂直山岩柱单元（宽5.8m~13.2m参差错落，配合锋利立面折角与深竖向岩缝，塑造图2与图3强烈的三维凹凸棱角石壁质感！）
            var cellCenters = new List<float>();
            float cursorS = -10.0f;
            int cSeedIdx = 0;
            while (cursorS < totalLen + 16.0f)
            {
                float w = Mathf.Lerp(5.8f, 13.2f, StrataHash01(seed + cSeedIdx * 97 + 13));
                cursorS += w * 0.5f;
                cellCenters.Add(cursorS);
                cursorS += w * 0.5f;
                cSeedIdx++;
            }

            float effProtrusion = Mathf.Max(0.12f, maxProtrusionMeters);
            int cellCount = cellCenters.Count;
            var cellProtrusion = new float[cellCount];
            var cellBrowDelta = new float[cellCount];
            var cellFaultY = new float[cellCount];
            float browAmp = Mathf.Min(2.85f, defaultCrestHeight * 0.12f);
            for (int c = 0; c < cellCount; c++)
            {
                // 相邻竖向岩柱前后错落幅度达-0.38..+1.15倍effProtrusion（约2.5m~4.5m前后凹凸落差！）
                cellProtrusion[c] = Mathf.Lerp(-0.38f, 1.15f, StrataHash01(seed + c * 37 + 5)) * effProtrusion;
                cellBrowDelta[c] = (StrataHash01(seed + c * 61 + 7) - 0.48f) * 2f * browAmp;
                // 赋予山体岩柱单元±2.6m自然地质断层高差，打断水平直通横线
                cellFaultY[c] = (StrataHash01(seed + c * 83 + 19) - 0.5f) * 5.20f;
            }

            // 3. 计算每列真实崖顶高程与后方实心山体衔接高程（区分平坦高台崖唇与斜坡外侧绝壁，彻底消除斜坡外侧悬空水泥盖板！）
            var crestYs = new float[nu + 1];
            var backTopYs = new float[nu + 1];
            var bottomYs = new float[nu + 1];
            float avgHeightSpan = 0f;
            float globalMinY = float.MaxValue;
            float globalMaxY = float.MinValue;

            for (int i = 0; i <= nu; i++)
            {
                float s = (i / (float)nu) * totalLen;
                int bestC = 0;
                float bestDist = float.MaxValue;
                for (int c = 0; c < cellCount; c++)
                {
                    float d = Mathf.Abs(s - cellCenters[c]);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestC = c;
                    }
                }

                float baseCrest = footPts[i].y + defaultCrestHeight;
                float backTerrainY = baseCrest;
                float nearLipTerrainY = baseCrest;
                if (sampleTerrainBackCrest)
                {
                    float maxProbeY = footPts[i].y + 2.2f;
                    float[] probes = { 3.2f, 6.8f, backingDepthMeters };
                    foreach (float pd in probes)
                    {
                        Vector3 pp = footPts[i] - outNormals[i] * pd;
                        float ty = EvaluateWorldHeight(pp.x, pp.z);
                        if (ty > maxProbeY)
                        {
                            maxProbeY = ty;
                        }
                    }
                    baseCrest = Mathf.Max(footPts[i].y + 2.5f, maxProbeY);
                    Vector3 nearPt = footPts[i] - outNormals[i] * Mathf.Min(2.4f, backingDepthMeters * 0.45f);
                    nearLipTerrainY = Mathf.Max(footPts[i].y + 1.8f, EvaluateWorldHeight(nearPt.x, nearPt.z));
                    Vector3 backPt = footPts[i] - outNormals[i] * backingDepthMeters;
                    backTerrainY = Mathf.Max(footPts[i].y + 1.8f, EvaluateWorldHeight(backPt.x, backPt.z) - 0.25f);
                }
                else
                {
                    backTerrainY = baseCrest - 0.45f;
                }

                if (clampCrestToDefaultHeight)
                {
                    if (sampleTerrainBackCrest)
                    {
                        // 斜坡山体外侧深渊绝壁：前冠收在近岸真实地形以下0.65m，顶盖向内顺坡插入山体，100%消除外露平顶盖板！
                        crestYs[i] = nearLipTerrainY - 0.65f - Mathf.Abs(CliffValueNoise2D(s * 0.28f, 1.7f, seed) - 0.5f) * 0.45f;
                        backTopYs[i] = Mathf.Max(crestYs[i] + 0.25f, backTerrainY - 0.15f);
                    }
                    else
                    {
                        // 平坦石台外侧绝壁（区域A2/C1）：冠顶微高于内缩Terrain坡口（+0.04m）并在背侧下收（-0.14m），掩埋网格锯齿！
                        float refCrest = footPts[i].y + defaultCrestHeight;
                        crestYs[i] = refCrest + 0.04f - Mathf.Abs(CliffValueNoise2D(s * 0.34f, 1.7f, seed) - 0.5f) * 0.16f;
                        backTopYs[i] = refCrest - 0.14f;
                    }
                }
                else
                {
                    float endTaper = 0.72f + 0.28f * Smoothstep(0f, Mathf.Min(2.4f, totalLen * 0.10f), s) * Smoothstep(totalLen, totalLen - Mathf.Min(2.4f, totalLen * 0.10f), s);
                    float cragWave = (CliffValueNoise2D(s * 0.18f, 1.7f, seed) - 0.5f) * 1.45f * endTaper;
                    crestYs[i] = baseCrest + cellBrowDelta[bestC] * 0.55f * endTaper + cragWave;
                    backTopYs[i] = sampleTerrainBackCrest ? Mathf.Min(crestYs[i] + 0.5f, backTerrainY) : (crestYs[i] - 0.4f);
                }
                bottomYs[i] = customBottomProfileYAtXZ != null
                    ? (footPts[i].y - Mathf.Max(0.05f, bottomExtendMeters))
                    : (footPts[i].y - Mathf.Max(2.5f, bottomExtendMeters));
                if (bottomYs[i] < globalMinY) globalMinY = bottomYs[i];
                if (crestYs[i] > globalMaxY) globalMaxY = crestYs[i];
            }
            for (int i = 0; i <= nu; i++)
            {
                bottomYs[i] = globalMinY;
            }
            avgHeightSpan = Mathf.Max(4.0f, globalMaxY - globalMinY);
            int nv = Mathf.Clamp(Mathf.RoundToInt(avgHeightSpan / 0.22f), 34, 185);

            // 3b. 预生成不等厚水平沉积板岩层高程表（厚2.6m~4.0m主岩盘与0.85m~1.6m薄页岩层交替，每层独立错缝分块）
            var bedBoundsY = new List<float>(96);
            float curBedY = globalMinY - 22.0f;
            float limitBedY = globalMaxY + 22.0f;
            int bSeed = 0;
            bedBoundsY.Add(curBedY);
            while (curBedY < limitBedY)
            {
                float rType = StrataHash01(seed + bSeed * 131 + 17);
                float bedH;
                if (rType < 0.38f)
                {
                    bedH = Mathf.Lerp(3.00f, 4.30f, StrataHash01(seed + bSeed * 157 + 31));
                }
                else if (rType < 0.82f)
                {
                    bedH = Mathf.Lerp(2.10f, 3.00f, StrataHash01(seed + bSeed * 179 + 43));
                }
                else
                {
                    bedH = Mathf.Lerp(1.55f, 2.10f, StrataHash01(seed + bSeed * 199 + 59));
                }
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
                // 相邻岩层采用大幅度阶梯凹凸挑台与斜倾劈理折面，呈现概念图图2中硬朗鲜明的凹凸层岩墙面！
                float deltaStep = (StrataHash01(seed + b * 227 + 11) - 0.48f) * (0.64f * effProtrusion);
                runningShelf = Mathf.Clamp(runningShelf * 0.68f + deltaStep, -0.62f * effProtrusion, 0.78f * effProtrusion);
                bedShelfStep[b] = runningShelf;
                bedBlockWidth[b] = Mathf.Lerp(4.8f, 11.5f, StrataHash01(seed + b * 251 + 23));
                bedBlockShift[b] = StrataHash01(seed + b * 283 + 47) * 43.0f;
                bedJointSlope[b] = (StrataHash01(seed + b * 311 + 61) - 0.5f) * 0.68f;
            }
            float regionalDipSlope = (StrataHash01(seed + 991) - 0.5f) * 0.048f;

            // 计算指定沉积岩层b与横向弧长s处的自然断裂岩块外凸值、斜倾角、块体色调及距最近斜向节理的米数
            void EvalBedBlock(int b, int macroCell, float sVal, float yInBedLocal, float bFracLocal, float bedThick, out float totalStep, out float jointDistM, out float tone01)
            {
                int safeB = Mathf.Clamp(b, 0, bedCount - 1);
                float wBlk = bedBlockWidth[safeB];
                float sWarped = sVal + bedBlockShift[safeB] + yInBedLocal * bedJointSlope[safeB] + (CliffValueNoise2D(sVal * 0.09f, safeB * 1.7f, seed + 331) - 0.5f) * 2.6f;
                float uCoord = sWarped / wBlk;
                int blkIdx = Mathf.FloorToInt(uCoord);
                float blkU = uCoord - blkIdx;

                float curDelta = (StrataHash01(seed + safeB * 389 + blkIdx * 73 + macroCell * 19) - 0.46f) * (0.56f * effProtrusion);
                int neighborIdx = blkU < 0.5f ? (blkIdx - 1) : (blkIdx + 1);
                float adjDelta = (StrataHash01(seed + safeB * 389 + neighborIdx * 73 + macroCell * 19) - 0.46f) * (0.56f * effProtrusion);

                jointDistM = Mathf.Min(blkU, 1f - blkU) * wBlk;
                float edgeBlend = 0.5f * (1f - Smoothstep(0f, 0.30f, jointDistM));
                float blendedDelta = Mathf.Lerp(curDelta, adjDelta, edgeBlend);

                float tiltU = (StrataHash01(seed + safeB * 431 + blkIdx * 89) - 0.5f) * 0.62f;
                float tiltV = Mathf.Lerp(-0.14f, 0.42f, StrataHash01(seed + safeB * 463 + blkIdx * 107));
                float planarTilt = tiltU * (blkU - 0.5f) + tiltV * (bFracLocal - 0.35f) * Mathf.Min(bedThick, 3.2f) * 0.65f;

                totalStep = bedShelfStep[safeB] + blendedDelta + planarTilt;
                tone01 = StrataHash01(seed + safeB * 509 + blkIdx * 127);
            }

            // 4. 生成前侧高密度三维水平块状板岩顶点（全列统一水平网格行wy，彻底根除跨列高差引发的45度梳齿斜阴影！）
            Vector3 origin = footPts[0];
            var verts = new List<Vector3>((nu + 3) * (nv + 9));
            var uvs = new List<Vector2>((nu + 3) * (nv + 9));
            var strataUVs = new List<Vector4>((nu + 3) * (nv + 9));
            var colors = new List<Color>((nu + 3) * (nv + 9));
            var tris = new List<int>((nu + 2) * (nv + 8) * 6 + 768);

            var ledgeTreeCandidates = new List<(Vector3 pos, Vector3 outN, int hash)>();
            var toeCleftCandidates = new List<(Vector3 pos, Vector3 outN, int hash)>();
            var midShelfRockCandidates = new List<(Vector3 pos, Vector3 outN, int hash)>();

            float uStepMeters = Mathf.Max(0.2f, totalLen / nu);
            int treeColStride = Mathf.Max(18, Mathf.RoundToInt(14.5f / uStepMeters));
            int toeColStride = Mathf.Max(14, Mathf.RoundToInt(9.6f / uStepMeters));
            int shelfColStride = Mathf.Max(16, Mathf.RoundToInt(12.2f / uStepMeters));

            for (int i = 0; i <= nu; i++)
            {
                float s = (i / (float)nu) * totalLen;
                float endMask = 0.46f + 0.54f * Smoothstep(0f, Mathf.Min(1.6f, totalLen * 0.08f), s) * Smoothstep(totalLen, totalLen - Mathf.Min(1.6f, totalLen * 0.08f), s);
                Vector3 fPt = footPts[i];
                Vector3 outN = outNormals[i];
                float yTop = crestYs[i];

                for (int j = 0; j <= nv; j++)
                {
                    float v = j / (float)nv;
                    float rawWy = Mathf.Lerp(globalMinY, globalMaxY, v);
                    float crestSoftFloor = yTop - 0.55f;
                    float wy = (rawWy <= crestSoftFloor)
                        ? rawWy
                        : Mathf.Min(yTop, crestSoftFloor + (rawWy - crestSoftFloor) * 0.10f);

                    // 竖向棱角岩柱每14.5m大段产生适度错动（±2.6m），既保留图3清晰的竖直柱状断裂节理，又避免人工尺子刻画的机械通缝！
                    float tierCoord = wy / 14.5f;
                    int tierIdx = Mathf.FloorToInt(tierCoord);
                    float tierFrac = Smoothstep(0.84f, 0.99f, tierCoord - tierIdx);
                    float shiftA = (StrataHash01(seed + tierIdx * 173 + 29) - 0.5f) * 5.2f;
                    float shiftB = (StrataHash01(seed + (tierIdx + 1) * 173 + 29) - 0.5f) * 5.2f;
                    float tierJitter = Mathf.Lerp(shiftA, shiftB, tierFrac);
                    float sMacro = s + tierJitter + (CliffValueNoise2D(s * 0.09f, wy * 0.05f, seed + 101) - 0.5f) * 1.4f;

                    int c1 = 0;
                    int c2 = 0;
                    float d1 = float.MaxValue;
                    float d2 = float.MaxValue;
                    for (int c = 0; c < cellCount; c++)
                    {
                        float d = Mathf.Abs(sMacro - cellCenters[c]);
                        if (d < d1)
                        {
                            d2 = d1; c2 = c1;
                            d1 = d; c1 = c;
                        }
                        else if (d < d2)
                        {
                            d2 = d; c2 = c;
                        }
                    }

                    float macroEdgeDist = Mathf.Abs(d2 - d1) * 0.5f;
                    // 收紧柱间过渡带至0.68m，使相邻竖向岩柱形成65~80度硬朗棱角切面，并刻入1.35m深的竖向裂隙阴影！
                    const float macroBlendZone = 0.68f;
                    float macroBlendT = 0.5f * (1f - Smoothstep(0f, macroBlendZone, macroEdgeDist));
                    float baseProj = Mathf.Lerp(cellProtrusion[c1], cellProtrusion[c2], macroBlendT);
                    float faultY = Mathf.Lerp(cellFaultY[c1], cellFaultY[c2], macroBlendT);

                    float cleftShow = 0.45f + 0.55f * CliffValueNoise2D(s * 0.07f, wy * 0.08f, seed + 211);
                    float majorFaultCleft = (1f - Smoothstep(0f, 0.78f, macroEdgeDist)) * cleftShow * (0.42f * effProtrusion);

                    // 查询当前高度所属的不等厚沉积岩层（叠加图2同款斜向折面断层与深内凹挑檐阴影）
                    float seamUndul = (CliffValueNoise2D(s * 0.095f, wy * 0.052f, seed + 409) - 0.5f) * 1.65f
                                    + (CliffValueNoise2D(s * 0.24f, wy * 0.11f, seed + 467) - 0.5f) * 0.48f;
                    float yf = wy + s * regionalDipSlope + faultY + seamUndul;

                    int lo = 0;
                    int hi = bedCount - 1;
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

                    float seamPinch = Smoothstep(0.24f, 0.74f, CliffValueNoise2D(s * 0.065f + bIdx * 1.9f, bIdx * 0.9f, seed + 499));
                    float underCutGroove = Smoothstep(0.36f, 0.0f, yInBedMeters) * seamPinch * 0.68f;

                    float jointShow = Smoothstep(0.32f, 0.78f, CliffValueNoise2D(s * 0.09f, wy * 0.14f, seed + 547));
                    float jointEndFade = Smoothstep(0.06f, 0.24f, yInBedMeters) * Smoothstep(0.06f, 0.24f, yToTopMeters) * jointShow;
                    float blkJointCut = (1f - Smoothstep(0f, 0.42f, jointDistM)) * jointEndFade * 0.55f;

                    // 多尺度尖锐折面山岩扶壁棱脊（无论窄道壁或巨崖均在3m以上高度充分展开深浅凹凸折面！）
                    float cragScale = effProtrusion * 0.56f;
                    float macroSpur1 = 1f - Mathf.Abs(CliffValueNoise2D(s * 0.088f + wy * 0.026f, wy * 0.045f, seed + 641) * 2f - 1f);
                    float macroSpur2 = 1f - Mathf.Abs(CliffValueNoise2D(s * 0.195f - wy * 0.042f, wy * 0.095f, seed + 677) * 2f - 1f);
                    float rockRidge1 = 1f - Mathf.Abs(CliffValueNoise2D(s * 0.35f, wy * 0.30f, seed + 521) * 2f - 1f);
                    float slateCleavageDisp = ((macroSpur1 - 0.46f) * 1.05f + (macroSpur2 - 0.48f) * 0.55f + (rockRidge1 - 0.50f) * 0.28f) * cragScale;

                    float heightAboveFoot = wy - fPt.y;
                    float footClearTaper = maxProtrusionMeters < 2.2f
                        ? (0.35f * (maxProtrusionMeters / effProtrusion) + (1f - 0.35f * (maxProtrusionMeters / effProtrusion)) * Smoothstep(1.8f, 4.8f, heightAboveFoot))
                        : (0.65f + 0.35f * Smoothstep(-1.0f, 2.5f, heightAboveFoot));
                    float topBrowRound = clampCrestToDefaultHeight
                        ? (1f - 0.22f * Smoothstep(yTop - 0.22f, yTop, wy))
                        : (1f - 0.30f * Smoothstep(yTop - 0.42f, yTop, wy));
                    float batter = -Mathf.Clamp01((wy - fPt.y) / Mathf.Max(8f, yTop - fPt.y)) * (0.10f * effProtrusion);

                    float disp = (baseProj + bedStepDisp - majorFaultCleft - underCutGroove - blkJointCut + slateCleavageDisp + batter)
                               * footClearTaper * topBrowRound * endMask;
                    disp = Mathf.Clamp(disp, -Mathf.Min(2.35f, backingDepthMeters * 0.55f), effProtrusion * 1.35f);
                    if (clampCrestToDefaultHeight && j == nv)
                    {
                        disp = Mathf.Clamp(disp, -0.45f, 0.85f);
                    }

                    // 严格保持wy关于j单调递增，配合全网格统一拓扑绕序，100%杜绝悬挑切面翻转产生背向剔除空洞！
                    Vector3 worldPos = new Vector3(fPt.x, wy, fPt.z) + outN * disp;
                    if (customMaxWorldXAtXYZ != null)
                    {
                        worldPos.x = Mathf.Min(worldPos.x, customMaxWorldXAtXYZ(worldPos.x, worldPos.y, worldPos.z));
                    }
                    if (customBottomProfileYAtXZ != null)
                    {
                        float archLockMinY = customBottomProfileYAtXZ(worldPos.x, worldPos.z);
                        if (worldPos.y < archLockMinY)
                        {
                            worldPos.y = archLockMinY;
                            if (customMaxWorldXAtXYZ != null)
                            {
                                worldPos.x = Mathf.Min(worldPos.x, customMaxWorldXAtXYZ(worldPos.x, worldPos.y, worldPos.z));
                            }
                        }
                    }

                    float seamAO = Smoothstep(0.30f, 0.0f, yInBedMeters) * (0.38f + 0.62f * seamPinch) * 0.42f + Smoothstep(0.10f, 0.0f, yToTopMeters) * 0.20f;
                    float jointAO = (1f - Smoothstep(0f, 0.38f, jointDistM)) * jointEndFade * 0.28f;
                    float faultAO = (1f - Smoothstep(0f, 1.10f, macroEdgeDist)) * 0.28f;
                    float cavityAO = Mathf.Clamp(1.0f - seamAO - jointAO - faultAO, 0.20f, 1.0f);

                    verts.Add(worldPos - origin);
                    uvs.Add(new Vector2(s * 0.20f, wy * 0.20f));
                    strataUVs.Add(new Vector4(s, yInBedMeters, yToTopMeters, 2.0f + jointDistM));
                    // alpha通道严格写入0f，标识此处为垂直层岩石壁，禁止着色器在立面挑台刷出墨绿苔藓横条！
                    colors.Add(new Color(cavityAO, blockTone01, bFrac, 0f));

                    if (spawnLedgeTreesAndBoulders && endMask > 0.45f)
                    {
                        if (i % treeColStride == (treeColStride / 2) && j == Mathf.RoundToInt(nv * 0.64f) && macroEdgeDist < 2.2f && (yTop - fPt.y) > 16f)
                        {
                            ledgeTreeCandidates.Add((worldPos - outN * 0.65f, outN, i * 31 + seed));
                        }
                        if (i % toeColStride == (toeColStride / 3) && Mathf.Abs(wy - fPt.y) < 0.16f)
                        {
                            toeCleftCandidates.Add((new Vector3(worldPos.x, fPt.y, worldPos.z), outN, i * 47 + seed));
                        }
                    }
                }
            }

            int strideFront = nv + 1;
            // 在参数化连续曲面上按整体切向与外法线一次性锁定全局一致的三角面绕序，防止深悬挑挑台底面发生单格绕序翻转！
            Vector3 initTang = (footPts[Mathf.Min(2, nu)] - footPts[0]);
            initTang.y = 0f;
            bool standardFrontOrder = Vector3.Dot(Vector3.Cross(initTang, Vector3.up), outNormals[0]) >= 0f;
            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int i00 = i * strideFront + j;
                    int i10 = (i + 1) * strideFront + j;
                    int i11 = (i + 1) * strideFront + (j + 1);
                    int i01 = i * strideFront + (j + 1);
                    if (standardFrontOrder)
                    {
                        tris.Add(i00); tris.Add(i10); tris.Add(i11);
                        tris.Add(i00); tris.Add(i11); tris.Add(i01);
                    }
                    else
                    {
                        tris.Add(i00); tris.Add(i11); tris.Add(i10);
                        tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    }
                }
            }

            // 5. 生成顶部厚实青苔封顶台面（向山体内部延伸backingDepthMeters）、后侧实心背墙与底封板，构成100%闭合六面体！
            const int capRings = 3;
            int capStartIdx = verts.Count;
            var backTopIndices = new int[nu + 1];
            var backBotIndices = new int[nu + 1];

            for (int i = 0; i <= nu; i++)
            {
                float s = (i / (float)nu) * totalLen;
                Vector3 frontCrestWorld = verts[i * strideFront + nv] + origin;
                Vector3 outN = outNormals[i];
                Vector3 backCrestWorld = new Vector3(footPts[i].x, backTopYs[i], footPts[i].z) - outN * backingDepthMeters;

                for (int r = 1; r <= capRings; r++)
                {
                    float rt = r / (float)capRings;
                    Vector3 p = Vector3.Lerp(frontCrestWorld, backCrestWorld, rt);
                    if (!clampCrestToDefaultHeight)
                    {
                        p.y += Mathf.Sin(rt * Mathf.PI) * 0.38f + (CliffValueNoise2D(s * 0.25f, rt * 3.1f, seed + 701) - 0.5f) * 0.28f * (1f - rt);
                    }
                    else if (!sampleTerrainBackCrest && r < capRings)
                    {
                        // 仅平坦石台外侧绝壁前两环保持高于内缩Terrain坡口（+0.04m），斜坡山体绝壁顺坡自然爬升不外露平板！
                        float stepTier = Mathf.Floor(CliffValueNoise2D(s * 0.22f, rt * 2.4f, seed + 719) * 3.0f) * 0.04f + 0.04f;
                        p.y = Mathf.Max(frontCrestWorld.y, backCrestWorld.y + 0.16f) + stepTier * (1f - rt * 0.5f);
                    }
                    if (r == capRings)
                    {
                        backTopIndices[i] = verts.Count;
                    }
                    verts.Add(p - origin);
                    uvs.Add(new Vector2(s * 0.16f, rt * backingDepthMeters * 0.16f));
                    strataUVs.Add(new Vector4(s, 2.0f, 2.0f, 2.0f));
                    bool allowTopMoss = !clampCrestToDefaultHeight || (sampleTerrainBackCrest && r >= 2);
                    colors.Add(new Color(0.96f, 0.5f, 0.5f, allowTopMoss ? 1f : 0f));
                }

                float backBotY = customBottomProfileYAtXZ != null
                    ? Mathf.Max(bottomYs[i], customBottomProfileYAtXZ(backCrestWorld.x, backCrestWorld.z))
                    : bottomYs[i];
                Vector3 backBotWorld = new Vector3(backCrestWorld.x, backBotY, backCrestWorld.z);
                backBotIndices[i] = verts.Count;
                verts.Add(backBotWorld - origin);
                uvs.Add(new Vector2(s * 0.16f, backBotY * 0.16f));
                strataUVs.Add(new Vector4(s, 2.0f, 2.0f, 2.0f));
                colors.Add(new Color(0.45f, 0.5f, 0.5f, 0f));
            }

            int capStride = capRings + 1; // 3个顶盖环点 + 1个后底点
            for (int i = 0; i < nu; i++)
            {
                Vector3 backOut = -(outNormals[i] + outNormals[i + 1]).normalized;

                // 顶盖第1环（连接前岩面顶边）
                int f0 = i * strideFront + nv;
                int f1 = (i + 1) * strideFront + nv;
                int c0 = capStartIdx + i * capStride;
                int c1 = capStartIdx + (i + 1) * capStride;
                AppendIndexedQuadAutoWinding(tris, verts, f0, f1, c1, c0, Vector3.up);

                // 顶盖后续环
                for (int r = 0; r < capRings - 1; r++)
                {
                    int a0 = capStartIdx + i * capStride + r;
                    int a1 = capStartIdx + (i + 1) * capStride + r;
                    int b1 = capStartIdx + (i + 1) * capStride + (r + 1);
                    int b0 = capStartIdx + i * capStride + (r + 1);
                    AppendIndexedQuadAutoWinding(tris, verts, a0, a1, b1, b0, Vector3.up);
                }

                // 后侧封闭实心背墙
                AppendIndexedQuadAutoWinding(tris, verts, backBotIndices[i], backBotIndices[i + 1], backTopIndices[i + 1], backTopIndices[i], backOut);

                // 底部封闭底板（当存在地下通道尖拱底廓包络时拆分为8段深度环逐段贴合拱背折坡，彻底避免单条长弦切入斜坡拱顶）
                int frontBot0 = i * strideFront;
                int frontBot1 = (i + 1) * strideFront;
                if (customBottomProfileYAtXZ == null)
                {
                    AppendIndexedQuadAutoWinding(tris, verts, backBotIndices[i], frontBot0, frontBot1, backBotIndices[i + 1], Vector3.down);
                }
                else
                {
                    const int botDepthSegs = 8;
                    int prevL = frontBot0;
                    int prevR = frontBot1;
                    Vector3 fWorld0 = verts[frontBot0] + origin;
                    Vector3 fWorld1 = verts[frontBot1] + origin;
                    Vector3 bWorld0 = verts[backBotIndices[i]] + origin;
                    Vector3 bWorld1 = verts[backBotIndices[i + 1]] + origin;

                    for (int bd = 1; bd <= botDepthSegs; bd++)
                    {
                        int curL;
                        int curR;
                        if (bd == botDepthSegs)
                        {
                            curL = backBotIndices[i];
                            curR = backBotIndices[i + 1];
                        }
                        else
                        {
                            float bt = bd / (float)botDepthSegs;
                            Vector3 pL = Vector3.Lerp(fWorld0, bWorld0, bt);
                            pL.y = Mathf.Max(pL.y, customBottomProfileYAtXZ(pL.x, pL.z));
                            curL = verts.Count;
                            verts.Add(pL - origin);
                            uvs.Add(new Vector2(pL.z * 0.16f, pL.x * 0.16f));
                            strataUVs.Add(new Vector4(0f, 2.0f, 2.0f, 2.0f));
                            colors.Add(new Color(0.45f, 0.5f, 0.5f, 0f));

                            Vector3 pR = Vector3.Lerp(fWorld1, bWorld1, bt);
                            pR.y = Mathf.Max(pR.y, customBottomProfileYAtXZ(pR.x, pR.z));
                            curR = verts.Count;
                            verts.Add(pR - origin);
                            uvs.Add(new Vector2(pR.z * 0.16f, pR.x * 0.16f));
                            strataUVs.Add(new Vector4(0f, 2.0f, 2.0f, 2.0f));
                            colors.Add(new Color(0.45f, 0.5f, 0.5f, 0f));
                        }

                        AppendIndexedQuadAutoWinding(tris, verts, curL, prevL, prevR, curR, Vector3.down);
                        prevL = curL;
                        prevR = curR;
                    }
                }
            }

            // 6. 左右两端侧面采用逐层水平对齐四边形封头（彻底根除两顶点三角扇产生的45度斜向切痕！）
            int[] endCols = { 0, nu };
            foreach (int ei in endCols)
            {
                Vector3 sideTang = (ei == 0) ? (footPts[0] - footPts[1]) : (footPts[nu] - footPts[nu - 1]);
                sideTang.y = 0f;
                if (sideTang.sqrMagnitude < 1e-5f)
                {
                    sideTang = Vector3.right;
                }
                sideTang.Normalize();

                int bBot = backBotIndices[ei];
                int bTop = backTopIndices[ei];
                Vector3 pBackBot = verts[bBot];
                Vector3 pBackTop = verts[bTop];
                float endArc = (ei == 0) ? 0f : totalLen;

                var endBackRow = new int[nv + 1];
                endBackRow[0] = bBot;
                endBackRow[nv] = bTop;
                for (int j = 1; j < nv; j++)
                {
                    float vt = j / (float)nv;
                    Vector3 bp = Vector3.Lerp(pBackBot, pBackTop, vt);
                    float fY = verts[ei * strideFront + j].y;
                    bp.y = Mathf.Min(pBackTop.y, fY);
                    endBackRow[j] = verts.Count;
                    verts.Add(bp);
                    uvs.Add(new Vector2((endArc + backingDepthMeters) * 0.18f, (bp.y + origin.y) * 0.20f));
                    strataUVs.Add(new Vector4(endArc + backingDepthMeters, 1.2f, 1.2f, 0.5f));
                    colors.Add(new Color(0.78f, 0.5f, 0.5f, 0f));
                }

                for (int j = 0; j < nv; j++)
                {
                    int fA = ei * strideFront + j;
                    int fB = ei * strideFront + (j + 1);
                    AppendIndexedQuadAutoWinding(tris, verts, endBackRow[j], fA, fB, endBackRow[j + 1], sideTang);
                }

                // 补齐顶盖拱度小三角扇
                int fCrest = ei * strideFront + nv;
                int prevCap = fCrest;
                for (int r = 0; r < capRings; r++)
                {
                    int curCap = capStartIdx + ei * capStride + r;
                    Vector3 cCap = Vector3.Cross(verts[prevCap] - verts[bTop], verts[curCap] - verts[bTop]);
                    if (cCap.sqrMagnitude > 1e-7f)
                    {
                        if (Vector3.Dot(cCap, sideTang) >= 0f)
                        {
                            tris.Add(bTop); tris.Add(prevCap); tris.Add(curCap);
                        }
                        else
                        {
                            tris.Add(bTop); tris.Add(curCap); tris.Add(prevCap);
                        }
                    }
                    prevCap = curCap;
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

            var go = new GameObject(assetName);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.transform.rotation = Quaternion.identity;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = overrideMaterial != null ? overrideMaterial : GetOrCreateSculptedCliffModuleMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            if (spawnLedgeTreesAndBoulders)
            {
                string[] cliffConifers =
                {
                    FT + "prefab_Trial_Fir_03_Medium.prefab",
                    FT + "prefab_Trial_Fir_05_cheap.prefab",
                    GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab"
                };
                string[] toeRocks =
                {
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_00.prefab",
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_01.prefab",
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_02.prefab",
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_2_01.prefab",
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_2_02.prefab",
                    GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_01.prefab"
                };

                foreach (var lt in ledgeTreeCandidates)
                {
                    float sc = Mathf.Lerp(0.58f, 0.85f, StrataHash01(lt.hash));
                    Quaternion rot = Quaternion.LookRotation(lt.outN, Vector3.up) * Quaternion.Euler(6f, StrataHash01(lt.hash + 11) * 360f, 0f);
                    PlaceAlignedPrefab(cliffConifers[Mathf.Abs(lt.hash) % cliffConifers.Length], go.transform, lt.pos, rot, Vector3.one * sc, 0.65f, false);
                }

                foreach (var tc in toeCleftCandidates)
                {
                    float sc = Mathf.Lerp(1.02f, 1.42f, StrataHash01(tc.hash + 23));
                    Quaternion rot = Quaternion.LookRotation(tc.outN, Vector3.up) * Quaternion.Euler(0f, StrataHash01(tc.hash + 37) * 360f, 0f);
                    PlaceAlignedPrefab(toeRocks[Mathf.Abs(tc.hash) % toeRocks.Length], go.transform, tc.pos - tc.outN * 0.45f, rot, Vector3.one * sc, 1.25f, true);
                }

                foreach (var ms in midShelfRockCandidates)
                {
                    float sc = Mathf.Lerp(1.02f, 1.35f, StrataHash01(ms.hash + 41));
                    Quaternion rot = Quaternion.LookRotation(ms.outN, Vector3.up) * Quaternion.Euler((StrataHash01(ms.hash + 53) - 0.5f) * 8f, StrataHash01(ms.hash + 71) * 360f, 0f);
                    PlaceAlignedPrefab(toeRocks[Mathf.Abs(ms.hash + 2) % toeRocks.Length], go.transform, ms.pos - ms.outN * 2.15f, rot, Vector3.one * sc, 1.15f, true);
                }
            }

            return go;
        }

        /// <summary>
        /// 创建四面围合、中空有壁厚且顶部呈不对称V字参差崩塌断口的哥特残破石方塔（同时满足概念图2右前景高耸断塔剪影与图5高空俯视的真实中空残塔结构）。
        /// </summary>
        private static GameObject CreateBrokenGothicSquareTower(
            Transform parent,
            string objName,
            Vector3 bottomCenter,
            Quaternion rotation,
            float outerWidth = 3.55f,
            float wallThickness = 0.62f,
            float maxTowerHeight = 12.8f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string assetName = "CoA_BrokenGothicSquareTower";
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

            float hw = outerWidth * 0.5f;
            float iw = hw - wallThickness;
            const float uvScale = 0.24f;
            const int segsPerWall = 12;

            // 四面石壁各自的参差崩裂高度曲线（0:西壁正对概念图2相机带深V字断口，1:北壁临路高耸，2:东壁阶梯残损，3:南壁连接尖拱石墙）
            float EvalWallTopY(int wallIdx, float t)
            {
                float stepQuant = Mathf.Floor(t * 7f) / 7f;
                float jag = (StrataHash01(wallIdx * 97 + Mathf.RoundToInt(stepQuant * 23f)) - 0.5f) * 0.55f;
                switch (wallIdx)
                {
                    case 0: // 西壁（面向概念图2镜头：左北角12.8m高，中部深V崩口9.6m，右南角12.3m高，1:1对应概念图2右前景断塔！）
                        float vNotch = 1f - Mathf.Sin(Mathf.Clamp01((t - 0.12f) / 0.76f) * Mathf.PI);
                        return Mathf.Lerp(maxTowerHeight * 0.74f, maxTowerHeight, vNotch * vNotch) + jag * 0.45f;
                    case 1: // 北壁（临路侧）
                        return Mathf.Lerp(maxTowerHeight, maxTowerHeight * 0.68f, Smoothstep(0.18f, 0.92f, t)) + jag;
                    case 2: // 东壁（背侧向内院阶梯坍塌）
                        return Mathf.Lerp(maxTowerHeight * 0.68f, maxTowerHeight * 0.86f, Mathf.Abs(t - 0.5f) * 1.6f) + jag;
                    default: // 南壁
                        return Mathf.Lerp(maxTowerHeight * 0.95f, maxTowerHeight * 0.72f, Smoothstep(0.15f, 0.85f, 1f - t)) + jag;
                }
            }

            Vector2[] outCorners =
            {
                new Vector2(-hw, hw),   // 西北
                new Vector2(-hw, -hw),  // 西南
                new Vector2(hw, -hw),   // 东南
                new Vector2(hw, hw)     // 东北
            };
            Vector2[] inCorners =
            {
                new Vector2(-iw, iw),
                new Vector2(-iw, -iw),
                new Vector2(iw, -iw),
                new Vector2(iw, iw)
            };
            // 调整顺序使wallIdx=0为西壁(-hw,hw)->(-hw,-hw)，1为南壁，2为东壁，3为北壁
            int[] wallProfileMap = { 0, 3, 2, 1 };

            for (int w = 0; w < 4; w++)
            {
                Vector2 oA = outCorners[w];
                Vector2 oB = outCorners[(w + 1) % 4];
                Vector2 iA = inCorners[w];
                Vector2 iB = inCorners[(w + 1) % 4];
                int profId = wallProfileMap[w];

                for (int s = 0; s < segsPerWall; s++)
                {
                    float t0 = s / (float)segsPerWall;
                    float t1 = (s + 1) / (float)segsPerWall;
                    float y0 = EvalWallTopY(profId, t0);
                    float y1 = EvalWallTopY(profId, t1);
                    // 阶梯状块石断口高度
                    float yMid = (s % 2 == 0) ? y0 : y1;

                    Vector2 op0 = Vector2.Lerp(oA, oB, t0);
                    Vector2 op1 = Vector2.Lerp(oA, oB, t1);
                    Vector2 ip0 = Vector2.Lerp(iA, iB, t0);
                    Vector2 ip1 = Vector2.Lerp(iA, iB, t1);
                    float u0 = t0 * outerWidth * uvScale;
                    float u1 = t1 * outerWidth * uvScale;

                    // 外立面
                    AppendSolidQuad(verts, norms, uvs, tris,
                        new Vector3(op0.x, 0f, op0.y),
                        new Vector3(op1.x, 0f, op1.y),
                        new Vector3(op1.x, yMid, op1.y),
                        new Vector3(op0.x, y0, op0.y),
                        new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, yMid * uvScale), new Vector2(u0, y0 * uvScale));

                    // 中空内井立面
                    AppendSolidQuad(verts, norms, uvs, tris,
                        new Vector3(ip1.x, 0f, ip1.y),
                        new Vector3(ip0.x, 0f, ip0.y),
                        new Vector3(ip0.x, y0, ip0.y),
                        new Vector3(ip1.x, yMid, ip1.y),
                        new Vector2(u1, 0f), new Vector2(u0, 0f), new Vector2(u0, y0 * uvScale), new Vector2(u1, yMid * uvScale));

                    // 顶部参差残墙厚度封顶面
                    AppendSolidQuad(verts, norms, uvs, tris,
                        new Vector3(op0.x, y0, op0.y),
                        new Vector3(op1.x, yMid, op1.y),
                        new Vector3(ip1.x, yMid, ip1.y),
                        new Vector3(ip0.x, y0, ip0.y),
                        new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, wallThickness * uvScale), new Vector2(u0, wallThickness * uvScale));

                    // 相邻阶梯高度落差侧立封口
                    if (Mathf.Abs(y1 - yMid) > 0.02f)
                    {
                        float yLow = Mathf.Min(y1, yMid);
                        float yHigh = Mathf.Max(y1, yMid);
                        if (yMid > y1)
                        {
                            AppendSolidQuad(verts, norms, uvs, tris,
                                new Vector3(op1.x, yLow, op1.y),
                                new Vector3(ip1.x, yLow, ip1.y),
                                new Vector3(ip1.x, yHigh, ip1.y),
                                new Vector3(op1.x, yHigh, op1.y),
                                Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, (yHigh - yLow) * uvScale), new Vector2(0f, (yHigh - yLow) * uvScale));
                        }
                        else
                        {
                            AppendSolidQuad(verts, norms, uvs, tris,
                                new Vector3(ip1.x, yLow, ip1.y),
                                new Vector3(op1.x, yLow, op1.y),
                                new Vector3(op1.x, yHigh, op1.y),
                                new Vector3(ip1.x, yHigh, ip1.y),
                                Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, (yHigh - yLow) * uvScale), new Vector2(0f, (yHigh - yLow) * uvScale));
                        }
                    }
                }
            }

            // 在四角一体生成纤细三维哥特阶梯角扶壁柱（宽0.38m，彻底取消拉高预制体产生的大方形蘑菇帽顶，保证俯视完整呈现中空四壁断塔！）
            float pilW = 0.36f;
            float pilProj = 0.18f;
            float[] cornerPillarHeights = { maxTowerHeight * 0.88f, maxTowerHeight * 0.84f, maxTowerHeight * 0.66f, maxTowerHeight * 0.72f };
            for (int c = 0; c < 4; c++)
            {
                Vector2 oc = outCorners[c];
                float sx = Mathf.Sign(oc.x);
                float sz = Mathf.Sign(oc.y);
                float ph = cornerPillarHeights[c];
                float xMin = sx > 0f ? oc.x - pilW : oc.x - pilProj;
                float xMax = sx > 0f ? oc.x + pilProj : oc.x + pilW;
                float zMin = sz > 0f ? oc.y - pilW : oc.y - pilProj;
                float zMax = sz > 0f ? oc.y + pilProj : oc.y + pilW;

                Vector3 b0 = new Vector3(xMin, 0f, zMin);
                Vector3 b1 = new Vector3(xMax, 0f, zMin);
                Vector3 b2 = new Vector3(xMax, 0f, zMax);
                Vector3 b3 = new Vector3(xMin, 0f, zMax);
                Vector3 t0 = new Vector3(xMin, ph, zMin);
                Vector3 t1 = new Vector3(xMax, ph, zMin);
                Vector3 t2 = new Vector3(xMax, ph, zMax);
                Vector3 t3 = new Vector3(xMin, ph, zMax);

                AppendSolidQuad(verts, norms, uvs, tris, b1, b0, t0, t1, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, ph * uvScale), new Vector2(0f, ph * uvScale));
                AppendSolidQuad(verts, norms, uvs, tris, b2, b1, t1, t2, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, ph * uvScale), new Vector2(0f, ph * uvScale));
                AppendSolidQuad(verts, norms, uvs, tris, b3, b2, t2, t3, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, ph * uvScale), new Vector2(0f, ph * uvScale));
                AppendSolidQuad(verts, norms, uvs, tris, b0, b3, t3, t0, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, ph * uvScale), new Vector2(0f, ph * uvScale));
                AppendSolidQuad(verts, norms, uvs, tris, t0, t3, t2, t1, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0.2f, 0.2f), new Vector2(0f, 0.2f));
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = bottomCenter;
            rootGo.transform.rotation = rotation;

            var bodyGo = new GameObject("方塔四壁中空砌体网格");
            bodyGo.transform.SetParent(rootGo.transform, false);
            var mf = bodyGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = bodyGo.AddComponent<MeshRenderer>();
            Material brickMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/M_BrickWall_01a.mat");
            if (brickMat != null)
            {
                mr.sharedMaterial = GetSanitizedNonMetallicStoneMaterial(brickMat);
            }
            var mc = bodyGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            PlaceAlignedPrefab(GE + "SM_PillarBase_01a.prefab", rootGo.transform, bottomCenter, rotation, new Vector3(0.84f, 0.58f, 0.84f), 0.08f);
            PlaceAlignedPrefab(GE + "SM_Ornament_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hw - 0.04f, 2.05f, 0f), rotation * Quaternion.Euler(0f, -90f, 0f), Vector3.one * 0.78f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", rootGo.transform, bottomCenter + new Vector3(0f, 0.05f, 0f), rotation * Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.72f, 0.05f);
            PlaceAlignedPrefab(GE + "SM_Brick_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hw + 0.2f, maxTowerHeight * 0.75f, -0.15f), rotation, Vector3.one * 0.95f, 0.02f, false);
            PlaceAlignedPrefab(GE + "SM_Brick_07a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hw + 0.2f, maxTowerHeight * 0.95f, hw * 0.62f), rotation * Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.95f, 0.02f, false);

            return rootGo;
        }

        /// <summary>创建或更新采用AshShallowWater着色器的阴云镜面反射浅雨水材质，绑定全景阴云天空与微涟漪法线贴图。</summary>
        private static Material GetOrCreateShallowWaterMaterial()
        {
            if (s_ShallowWaterMat != null)
            {
                return s_ShallowWaterMat;
            }

            GetOrCreateOvercastSkyboxMaterial();
            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_ShallowRainWater.mat";
            Shader waterShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/AshShallowWater.shader");
            if (waterShader == null)
            {
                waterShader = Shader.Find("DarkSouls/Environment/AshShallowWater");
            }
            if (waterShader == null)
            {
                waterShader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(waterShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = waterShader;
            }

            string puddleSkyPath = File.Exists("Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K_Tiled.png")
                ? "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K_Tiled.png"
                : (File.Exists("Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K.png")
                    ? "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K.png"
                    : "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky.png");
            Texture skyTex = AssetDatabase.LoadAssetAtPath<Texture>(puddleSkyPath);
            Texture rippleNrm = AssetDatabase.LoadAssetAtPath<Texture>("Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/Models/Textures/T_rock_detail__03_N.TGA");
            if (skyTex != null && mat.HasProperty("_SkyTex"))
            {
                mat.SetTexture("_SkyTex", skyTex);
            }
            if (rippleNrm != null && mat.HasProperty("_NormalMap"))
            {
                mat.SetTexture("_NormalMap", rippleNrm);
            }
            if (mat.HasProperty("_DeepWaterColor"))
            {
                mat.SetColor("_DeepWaterColor", new Color(0.024f, 0.030f, 0.038f, 1f));
                mat.SetColor("_WetEdgeColor", new Color(0.042f, 0.048f, 0.058f, 1f));
                mat.SetColor("_SkyReflectTint", new Color(0.82f, 0.86f, 0.91f, 1f));
                mat.SetFloat("_RippleScale", 0.48f);
                mat.SetFloat("_RippleStrength", 0.048f);
                mat.SetFloat("_RippleSpeed", 0.14f);
                mat.SetFloat("_FresnelPower", 3.1f);
                mat.SetFloat("_MinReflectivity", 0.13f);
                mat.SetFloat("_MaxOpacity", 0.82f);
            }

            EditorUtility.SetDirty(mat);
            s_ShallowWaterMat = mat;
            return mat;
        }

        /// <summary>创建或更新雨水浸润后的深冷灰无缝石砌地面与台阶材质（基于GothicExterior无缝石砌贴图压暗为深冷灰板岩色，彻底避免TopCover青苔将水平面染成黑褐色）。</summary>
        private static Material GetOrCreateWetDarkSlateFloorMaterial()
        {
            if (s_WetDarkSlateFloorMat != null)
            {
                return s_WetDarkSlateFloorMat;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            string matPath = GeneratedMatDir + "/CoA_WetDarkSlateStone_v2.mat";
            Material srcBrickMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/M_BrickWall_01a.mat");
            if (srcBrickMat == null)
            {
                return GetOrCreateSculptedCliffModuleMaterial();
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(srcBrickMat);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = srcBrickMat.shader;
                mat.CopyPropertiesFromMaterial(srcBrickMat);
            }

            if (mat.HasProperty("Color_AF14EE56"))
            {
                mat.SetColor("Color_AF14EE56", new Color(0.45f, 0.49f, 0.54f, 0f));
            }
            if (mat.HasProperty("Color_fcf0d71d110b460c9a774db2f4ef67b1"))
            {
                mat.SetColor("Color_fcf0d71d110b460c9a774db2f4ef67b1", new Color(0.33f, 0.37f, 0.42f, 0f));
            }
            if (mat.HasProperty("Color_fcf0d71d110b460c9a774db2f4ef67b1_1"))
            {
                mat.SetColor("Color_fcf0d71d110b460c9a774db2f4ef67b1_1", new Color(0.39f, 0.43f, 0.48f, 1f));
            }
            if (mat.HasProperty("Color_fcf0d71d110b460c9a774db2f4ef67b1_2"))
            {
                mat.SetColor("Color_fcf0d71d110b460c9a774db2f4ef67b1_2", new Color(0.26f, 0.30f, 0.35f, 0f));
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", new Color(0.45f, 0.49f, 0.54f, 1f));
            }

            EditorUtility.SetDirty(mat);
            s_WetDarkSlateFloorMat = mat;
            return mat;
        }

        /// <summary>
        /// 生成带自然椭圆形曲岸与内部碎石干岛羽化（彻底消除长方形灰块感）的有机浅水石地积水薄片网格，支持绕指定圆形广场自动退让羽化。
        /// </summary>
        private static GameObject CreateOrganicShallowWaterSheet(
            Transform parent,
            string objName,
            string meshAssetKey,
            Vector3 centerXZ,
            Quaternion rotation,
            Vector2 sizeXZ,
            float waterY,
            int seed,
            float fillBias = 0.02f,
            Vector3? dryCutoutCenterWorld = null,
            float dryCutoutRadius = 0f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_Water_" + meshAssetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_Water_" + meshAssetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            int nx = Mathf.Clamp(Mathf.RoundToInt(sizeXZ.x / 0.55f), 10, 130);
            int nz = Mathf.Clamp(Mathf.RoundToInt(sizeXZ.y / 0.55f), 10, 130);

            var verts = new List<Vector3>((nx + 1) * (nz + 1));
            var norms = new List<Vector3>((nx + 1) * (nz + 1));
            var uvs = new List<Vector2>((nx + 1) * (nz + 1));
            var cols = new List<Color>((nx + 1) * (nz + 1));
            var tris = new List<int>(nx * nz * 6);

            Vector3 origin = new Vector3(centerXZ.x, waterY, centerXZ.z);
            float hx = sizeXZ.x * 0.5f;
            float hz = sizeXZ.y * 0.5f;

            for (int iz = 0; iz <= nz; iz++)
            {
                float vz = iz / (float)nz;
                float lz = Mathf.Lerp(-hz, hz, vz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float vx = ix / (float)nx;
                    float lx = Mathf.Lerp(-hx, hx, vx);

                    Vector3 lp = new Vector3(lx, 0f, lz);
                    Vector3 wp = origin + rotation * lp;

                    float normX = lx / Mathf.Max(0.5f, hx);
                    float normZ = lz / Mathf.Max(0.5f, hz);
                    float radialDist = Mathf.Sqrt(normX * normX * 0.72f + normZ * normZ * 0.88f);
                    float warp = (CliffValueNoise2D(wp.x * 0.16f, wp.z * 0.16f, seed + 7) - 0.5f) * 0.34f;
                    float organicEnvelope = Smoothstep(1.02f, 0.56f, radialDist + warp);

                    float n1 = CliffValueNoise2D(wp.x * 0.15f, wp.z * 0.15f, seed + 13);
                    float n2 = CliffValueNoise2D(wp.x * 0.36f + 7.1f, wp.z * 0.36f - 3.4f, seed + 59);
                    float n3 = CliffValueNoise2D(wp.x * 0.82f, wp.z * 0.82f, seed + 107);
                    float puddleField = (n1 * 0.52f + n2 * 0.33f + n3 * 0.15f) + (fillBias - 0.10f);

                    float dryCutMask = 1f;
                    if (dryCutoutCenterWorld.HasValue && dryCutoutRadius > 0.1f)
                    {
                        float dx = wp.x - dryCutoutCenterWorld.Value.x;
                        float dz = wp.z - dryCutoutCenterWorld.Value.z;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        dryCutMask = Smoothstep(dryCutoutRadius - 0.15f, dryCutoutRadius + 1.65f, dist);
                    }

                    float rawAlpha = Smoothstep(0.36f, 0.64f, puddleField * organicEnvelope) * organicEnvelope * dryCutMask;
                    verts.Add(lp);
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(wp.x * 0.25f, wp.z * 0.25f));
                    cols.Add(new Color(1f, 1f, 1f, rawAlpha));
                }
            }

            int stride = nx + 1;
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int i00 = iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = (iz + 1) * stride + ix;
                    int i11 = i01 + 1;
                    if (cols[i00].a <= 0.002f && cols[i10].a <= 0.002f && cols[i01].a <= 0.002f && cols[i11].a <= 0.002f)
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
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.transform.rotation = rotation;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateShallowWaterMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        /// <summary>
        /// 创建一体成型的厚重冷灰风化石砌直跑阶梯（含每级倒角踏步石砖、双侧阶梯状干砌护栏侧墙、首尾方石望柱，以及供角色平顺上下通行的隐藏斜坡碰撞体）。
        /// </summary>
        private static GameObject CreateMonumentalStoneStaircase(
            Transform parent,
            string objName,
            string meshAssetKey,
            Vector3 topCenter,
            Vector3 downDirXZ,
            float clearWidth,
            float totalDrop,
            float totalRun,
            int stepCount,
            bool buildSideCheekWalls = true)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_Stair_" + meshAssetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_Stair_" + meshAssetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            PopulateMonumentalStoneStaircaseMesh(mesh, clearWidth, totalDrop, totalRun, stepCount, buildSideCheekWalls);

            Vector3 flatDir = new Vector3(downDirXZ.x, 0f, downDirXZ.z);
            if (flatDir.sqrMagnitude < 1e-5f)
            {
                flatDir = Vector3.back;
            }
            Quaternion rot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = topCenter;
            rootGo.transform.rotation = rot;

            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateWetDarkSlateFloorMaterial();

            // 为双侧阶梯护墙配置精确物理碰撞，并为中央通道配置平顺无卡顿的斜坡BoxCollider
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            var rampGo = new GameObject("阶梯平顺行走斜坡碰撞体");
            rampGo.transform.SetParent(rootGo.transform, false);
            float diagLen = Mathf.Sqrt(totalRun * totalRun + totalDrop * totalDrop);
            float pitchDeg = Mathf.Atan2(totalDrop, totalRun) * Mathf.Rad2Deg;
            rampGo.transform.localPosition = new Vector3(0f, -totalDrop * 0.5f - 0.06f, totalRun * 0.5f);
            rampGo.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);
            var box = rampGo.AddComponent<BoxCollider>();
            box.size = new Vector3(clearWidth, 0.16f, diagLen + 0.35f);

            return rootGo;
        }

        /// <summary>生成或刷新庄严大石阶的三维实心踏步、正面踢脚立面与两侧深埋封底石基网格，全部外表面强制校准为朝外法线，杜绝背面剔除透空。</summary>
        private static void PopulateMonumentalStoneStaircaseMesh(
            Mesh mesh,
            float clearWidth,
            float totalDrop,
            float totalRun,
            int stepCount,
            bool buildSideCheekWalls)
        {
            if (mesh == null) return;
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = clearWidth * 0.5f;
            float stepRise = totalDrop / Mathf.Max(1, stepCount);
            float stepRun = totalRun / Mathf.Max(1, stepCount);
            const float uvScale = 0.26f;
            float underBaseY = -totalDrop - 2.40f;

            for (int s = 0; s < stepCount; s++)
            {
                float z0 = s * stepRun - (s == 0 ? 0.25f : 0.03f);
                float z1 = (s + 1) * stepRun + 0.025f;
                float yTop = -s * stepRise;
                float yBot = -(s + 1) * stepRise;

                const int subBlocks = 3;
                float ytLeft = yTop;
                float ytRight = yTop;
                for (int b = 0; b < subBlocks; b++)
                {
                    float bx0 = Mathf.Lerp(-hw, hw, b / (float)subBlocks);
                    float bx1 = Mathf.Lerp(-hw, hw, (b + 1) / (float)subBlocks);
                    float microJit = (StrataHash01(s * 31 + b * 17 + 5) - 0.5f) * 0.016f;
                    float yt = yTop + microJit;
                    if (b == 0) ytLeft = yt;
                    if (b == subBlocks - 1) ytRight = yt;

                    // 踏步顶面与前立面踢脚采用连续展开UV叠加单块石砖随机偏移，消除每级踢脚重复采样同一条贴图底边造成的斑马斜纹
                    Vector2 blockUvShift = new Vector2(
                        StrataHash01(s * 53 + b * 29 + 11) * 0.73f,
                        StrataHash01(s * 71 + b * 41 + 19) * 0.67f);
                    float vRiserBot = (s * (stepRun + stepRise)) * uvScale + blockUvShift.y;
                    float vRiserTop = vRiserBot + stepRise * uvScale;
                    float vTreadBack = vRiserTop + (z1 - z0) * uvScale;
                    float u0 = bx0 * uvScale + blockUvShift.x;
                    float u1 = bx1 * uvScale + blockUvShift.x;

                    // 踏步顶面（强制朝向+Y）
                    AppendQuadOutward(verts, norms, uvs, tris,
                        new Vector3(bx0, yt, z0),
                        new Vector3(bx0, yt, z1),
                        new Vector3(bx1, yt, z1),
                        new Vector3(bx1, yt, z0),
                        new Vector2(u0, vTreadBack), new Vector2(u0, vRiserTop),
                        new Vector2(u1, vRiserTop), new Vector2(u1, vTreadBack),
                        Vector3.up);

                    // 踏步前立面踢脚（强制朝向+Z，面向石阶下方仰视视角）
                    AppendQuadOutward(verts, norms, uvs, tris,
                        new Vector3(bx0, yBot - 0.05f, z1),
                        new Vector3(bx1, yBot - 0.05f, z1),
                        new Vector3(bx1, yt, z1),
                        new Vector3(bx0, yt, z1),
                        new Vector2(u0, vRiserBot), new Vector2(u1, vRiserBot),
                        new Vector2(u1, vRiserTop), new Vector2(u0, vRiserTop),
                        Vector3.forward);
                }

                // 台阶左外侧(-X)与右外侧(+X)实心石基封板（与首尾踏步顶面严丝合缝，强制朝向两侧外部）
                AppendQuadOutward(verts, norms, uvs, tris,
                    new Vector3(-hw, underBaseY, z0), new Vector3(-hw, underBaseY, z1),
                    new Vector3(-hw, ytLeft, z1), new Vector3(-hw, ytLeft, z0),
                    new Vector2(z0, underBaseY) * uvScale, new Vector2(z1, underBaseY) * uvScale,
                    new Vector2(z1, ytLeft) * uvScale, new Vector2(z0, ytLeft) * uvScale,
                    Vector3.left);
                AppendQuadOutward(verts, norms, uvs, tris,
                    new Vector3(hw, underBaseY, z0), new Vector3(hw, underBaseY, z1),
                    new Vector3(hw, ytRight, z1), new Vector3(hw, ytRight, z0),
                    new Vector2(z0, underBaseY) * uvScale, new Vector2(z1, underBaseY) * uvScale,
                    new Vector2(z1, ytRight) * uvScale, new Vector2(z0, ytRight) * uvScale,
                    Vector3.right);
            }

            // 后背(-Z)与最下级前底座(+Z)实心封板
            float zEndBottom = stepCount * stepRun + 0.025f;
            float yLastStepBot = -stepCount * stepRise - 0.04f;
            AppendQuadOutward(verts, norms, uvs, tris,
                new Vector3(-hw, underBaseY, -0.25f), new Vector3(hw, underBaseY, -0.25f),
                new Vector3(hw, 0.01f, -0.25f), new Vector3(-hw, 0.01f, -0.25f),
                Vector2.zero, new Vector2(clearWidth * uvScale, 0f),
                new Vector2(clearWidth * uvScale, totalDrop * uvScale), new Vector2(0f, totalDrop * uvScale),
                Vector3.back);
            AppendQuadOutward(verts, norms, uvs, tris,
                new Vector3(-hw, underBaseY, zEndBottom), new Vector3(hw, underBaseY, zEndBottom),
                new Vector3(hw, yLastStepBot, zEndBottom), new Vector3(-hw, yLastStepBot, zEndBottom),
                Vector2.zero, new Vector2(clearWidth * uvScale, 0f),
                new Vector2(clearWidth * uvScale, 2.4f * uvScale), new Vector2(0f, 2.4f * uvScale),
                Vector3.forward);

            if (buildSideCheekWalls)
            {
                const float cheekW = 0.56f;
                const int cheekTiers = 7;
                for (int side = -1; side <= 1; side += 2)
                {
                    float xIn = side < 0 ? -hw - cheekW : hw - 0.02f;
                    float xOut = side < 0 ? -hw + 0.02f : hw + cheekW;
                    for (int t = 0; t < cheekTiers; t++)
                    {
                        float tz0 = Mathf.Lerp(-0.32f, totalRun + 0.24f, t / (float)cheekTiers);
                        float tz1 = Mathf.Lerp(-0.32f, totalRun + 0.24f, (t + 1) / (float)cheekTiers);
                        float slopeY = -Mathf.Clamp01((t + 0.35f) / cheekTiers) * totalDrop;
                        float wallTopY = slopeY + (t == 0 ? 0.82f : (t == cheekTiers - 1 ? 0.72f : 0.58f));

                        Vector3 b00 = new Vector3(xIn, underBaseY, tz0);
                        Vector3 b10 = new Vector3(xOut, underBaseY, tz0);
                        Vector3 b11 = new Vector3(xOut, underBaseY, tz1);
                        Vector3 b01 = new Vector3(xIn, underBaseY, tz1);
                        Vector3 t00 = new Vector3(xIn, wallTopY, tz0);
                        Vector3 t10 = new Vector3(xOut, wallTopY, tz0);
                        Vector3 t11 = new Vector3(xOut, wallTopY, tz1);
                        Vector3 t01 = new Vector3(xIn, wallTopY, tz1);

                        AppendQuadOutward(verts, norms, uvs, tris, t00, t01, t11, t10,
                            new Vector2(xIn, tz0) * uvScale, new Vector2(xIn, tz1) * uvScale,
                            new Vector2(xOut, tz1) * uvScale, new Vector2(xOut, tz0) * uvScale, Vector3.up);
                        AppendQuadOutward(verts, norms, uvs, tris, b01, b00, t00, t01,
                            new Vector2(tz1, underBaseY) * uvScale, new Vector2(tz0, underBaseY) * uvScale,
                            new Vector2(tz0, wallTopY) * uvScale, new Vector2(tz1, wallTopY) * uvScale, Vector3.left);
                        AppendQuadOutward(verts, norms, uvs, tris, b10, b11, t11, t10,
                            new Vector2(tz0, underBaseY) * uvScale, new Vector2(tz1, underBaseY) * uvScale,
                            new Vector2(tz1, wallTopY) * uvScale, new Vector2(tz0, wallTopY) * uvScale, Vector3.right);
                        AppendQuadOutward(verts, norms, uvs, tris, b11, b01, t01, t11,
                            new Vector2(xOut, underBaseY) * uvScale, new Vector2(xIn, underBaseY) * uvScale,
                            new Vector2(xIn, wallTopY) * uvScale, new Vector2(xOut, wallTopY) * uvScale, Vector3.forward);
                        AppendQuadOutward(verts, norms, uvs, tris, b00, b10, t10, t00,
                            new Vector2(xIn, underBaseY) * uvScale, new Vector2(xOut, underBaseY) * uvScale,
                            new Vector2(xOut, wallTopY) * uvScale, new Vector2(xIn, wallTopY) * uvScale, Vector3.back);
                    }
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        /// <summary>
        /// 构建四张同步概念图同款的18米高实心封闭石砌底座、上部四面双竖向束柱扶壁与中央高挑透空钟室、顶部无顶参差崩裂的哥特钟楼遗址。
        /// </summary>
        private static GameObject CreateTwinButtressGothicBellTower(
            Transform parent,
            string objName,
            Vector3 bottomCenter,
            Quaternion rotation,
            float widthX = 6.8f,
            float depthZ = 6.6f,
            float plinthHeight = 6.8f,
            float maxTowerHeight = 18.2f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_TwinButtressGothicBellTower";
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
            const float uvScale = 0.22f;

            void AddSolidBox(float xMin, float xMax, float yMin, float yMax, float zMin, float zMax)
            {
                Vector3 b0 = new Vector3(xMin, yMin, zMin);
                Vector3 b1 = new Vector3(xMax, yMin, zMin);
                Vector3 b2 = new Vector3(xMax, yMin, zMax);
                Vector3 b3 = new Vector3(xMin, yMin, zMax);
                Vector3 t0 = new Vector3(xMin, yMax, zMin);
                Vector3 t1 = new Vector3(xMax, yMax, zMin);
                Vector3 t2 = new Vector3(xMax, yMax, zMax);
                Vector3 t3 = new Vector3(xMin, yMax, zMax);
                float dx = (xMax - xMin) * uvScale;
                float dy = (yMax - yMin) * uvScale;
                float dz = (zMax - zMin) * uvScale;

                AppendSolidQuad(verts, norms, uvs, tris, b1, b0, t0, t1, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy)); // -Z 外立面
                AppendSolidQuad(verts, norms, uvs, tris, b3, b2, t2, t3, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy)); // +Z 外立面
                AppendSolidQuad(verts, norms, uvs, tris, b0, b3, t3, t0, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy)); // -X 外立面
                AppendSolidQuad(verts, norms, uvs, tris, b2, b1, t1, t2, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy)); // +X 外立面
                AppendSolidQuad(verts, norms, uvs, tris, t0, t3, t2, t1, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f)); // +Y 顶面
                AppendSolidQuad(verts, norms, uvs, tris, b1, b2, b3, b0, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f)); // -Y 底面
            }

            float hx = widthX * 0.5f;
            float hz = depthZ * 0.5f;
            float baseSink = -2.6f; // 深入地下2.6m，使东侧紧贴-2.4m下沉阶梯侧面时也呈现完整实心石砌侧基！

            // 1. 下部6.8m全封闭厚重石砌方台座 + 三道水平哥特挑檐弦线脚
            AddSolidBox(-hx - 0.22f, hx + 0.22f, baseSink, 0.90f, -hz - 0.22f, hz + 0.22f);
            AddSolidBox(-hx, hx, 0.90f, plinthHeight, -hz, hz);
            AddSolidBox(-hx - 0.12f, hx + 0.12f, 3.45f, 3.72f, -hz - 0.12f, hz + 0.12f);
            AddSolidBox(-hx - 0.18f, hx + 0.18f, plinthHeight - 0.28f, plinthHeight + 0.06f, -hz - 0.18f, hz + 0.18f);

            // 2. 上部6.8m..18.2m四座L形高耸角墩与外凸双竖向哥特束柱肋（四面正中均留出2.35m宽直通苍穹的透空钟室竖槽！）
            float pierSpanX = (widthX - 2.36f) * 0.5f;
            float pierSpanZ = (depthZ - 2.26f) * 0.5f;
            float wallT = 0.88f;
            float[,] cornerHeights =
            {
                { maxTowerHeight * 0.99f, maxTowerHeight * 0.93f }, // 西北(-X,+Z)、西南(-X,-Z)
                { maxTowerHeight * 0.96f, maxTowerHeight * 0.88f }  // 东北(+X,+Z)、东南(+X,-Z)
            };

            for (int ix = 0; ix < 2; ix++)
            {
                int sx = ix == 0 ? -1 : 1;
                for (int iz = 0; iz < 2; iz++)
                {
                    int sz = iz == 0 ? 1 : -1;
                    float topH = cornerHeights[ix, iz];

                    float cxOuter = sx * hx;
                    float cxInner = sx * (hx - pierSpanX);
                    float cxWall = sx * (hx - wallT);
                    float czOuter = sz * hz;
                    float czInner = sz * (hz - pierSpanZ);
                    float czWall = sz * (hz - wallT);

                    // 沿X方向的角翼墙（分成4级参差崩裂条石阶梯断口，消除齐平长方体箱顶感）
                    float xA0 = Mathf.Min(cxOuter, cxInner);
                    float xA1 = Mathf.Max(cxOuter, cxInner);
                    float zW0 = Mathf.Min(czOuter, czWall);
                    float zW1 = Mathf.Max(czOuter, czWall);
                    const int wingSteps = 4;
                    for (int ws = 0; ws < wingSteps; ws++)
                    {
                        float t0 = ws / (float)wingSteps;
                        float t1 = (ws + 1) / (float)wingSteps;
                        float sx0 = Mathf.Lerp(xA0, xA1, t0);
                        float sx1 = Mathf.Lerp(xA0, xA1, t1);
                        float distFromCorner = sx < 0 ? t0 : (1f - t1);
                        float stepDrop = distFromCorner * 1.45f + ((ws + ix + iz) % 2) * 0.34f;
                        AddSolidBox(sx0, sx1, plinthHeight, topH - stepDrop, zW0, zW1);
                    }

                    // 沿Z方向的角翼墙（4级参差阶梯崩塌断口）
                    float xW0 = Mathf.Min(cxOuter, cxWall);
                    float xW1 = Mathf.Max(cxOuter, cxWall);
                    float zA0 = Mathf.Min(czOuter, czInner);
                    float zA1 = Mathf.Max(czOuter, czInner);
                    for (int ws = 0; ws < wingSteps; ws++)
                    {
                        float t0 = ws / (float)wingSteps;
                        float t1 = (ws + 1) / (float)wingSteps;
                        float sz0 = Mathf.Lerp(zA0, zA1, t0);
                        float sz1 = Mathf.Lerp(zA0, zA1, t1);
                        float distFromCorner = sz < 0 ? t0 : (1f - t1);
                        float stepDrop = 0.28f + distFromCorner * 1.55f + ((ws + ix) % 2) * 0.36f;
                        AddSolidBox(xW0, xW1, plinthHeight, topH - stepDrop, sz0, sz1);
                    }

                    // 贯通全高（自底座直达塔冠）的双竖向哥特外凸阶梯扶壁束柱（顶部高低错落崩缺）
                    float buttOut = 0.34f;
                    float buttW = 0.50f;
                    float outerButtTop = topH + ((ix == 0 && iz == 0) ? 0.32f : -0.24f);
                    float innerButtTop = topH - (0.75f + ix * 0.38f + iz * 0.26f);
                    // X立面外凸双竖肋（面向西/东）
                    AddSolidBox(Mathf.Min(cxOuter, cxOuter + sx * buttOut), Mathf.Max(cxOuter, cxOuter + sx * buttOut),
                        baseSink + 0.9f, outerButtTop,
                        Mathf.Min(czOuter - sz * 0.14f, czOuter - sz * (0.14f + buttW)),
                        Mathf.Max(czOuter - sz * 0.14f, czOuter - sz * (0.14f + buttW)));
                    AddSolidBox(Mathf.Min(cxOuter, cxOuter + sx * (buttOut * 0.85f)), Mathf.Max(cxOuter, cxOuter + sx * (buttOut * 0.85f)),
                        plinthHeight - 0.2f, innerButtTop,
                        Mathf.Min(czInner + sz * 0.04f, czInner + sz * (0.04f + buttW * 0.85f)),
                        Mathf.Max(czInner + sz * 0.04f, czInner + sz * (0.04f + buttW * 0.85f)));

                    // Z立面外凸双竖肋（面向北/南）
                    AddSolidBox(Mathf.Min(cxOuter - sx * 0.14f, cxOuter - sx * (0.14f + buttW)),
                        Mathf.Max(cxOuter - sx * 0.14f, cxOuter - sx * (0.14f + buttW)),
                        baseSink + 0.9f, outerButtTop - 0.18f,
                        Mathf.Min(czOuter, czOuter + sz * buttOut), Mathf.Max(czOuter, czOuter + sz * buttOut));
                    AddSolidBox(Mathf.Min(cxInner + sx * 0.04f, cxInner + sx * (0.04f + buttW * 0.85f)),
                        Mathf.Max(cxInner + sx * 0.04f, cxInner + sx * (0.04f + buttW * 0.85f)),
                        plinthHeight - 0.2f, innerButtTop - 0.22f,
                        Mathf.Min(czOuter, czOuter + sz * (buttOut * 0.85f)), Mathf.Max(czOuter, czOuter + sz * (buttOut * 0.85f)));
                }
            }

            // 在上部12.6m处增加细长石横系梁与局部坍塌起拱残根，体现钟室上部拱券崩落后的真实残骸结构
            AddSolidBox(-hx + 0.10f, -hx + 0.72f, 12.50f, 12.86f, -1.16f, 1.16f);
            AddSolidBox(hx - 0.72f, hx - 0.10f, 12.50f, 12.86f, -1.16f, 0.35f);
            AddSolidBox(-1.18f, 0.42f, 12.50f, 12.86f, hz - 0.72f, hz - 0.10f);
            AddSolidBox(-hx + 0.08f, -hx + 0.74f, 14.85f, 15.32f, 0.52f, 1.16f);
            AddSolidBox(0.48f, 1.18f, 14.65f, 15.12f, hz - 0.74f, hz - 0.08f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = bottomCenter;
            rootGo.transform.rotation = rotation;

            var bodyGo = new GameObject("双扶壁破损哥特钟楼砌体网格");
            bodyGo.transform.SetParent(rootGo.transform, false);
            var mf = bodyGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = bodyGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateWeatheredRuinAshlarMaterial();
            var mc = bodyGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // 在底座西立面与北立面中央2.26m凹槽内等比例嵌入0.72倍哥特尖拱盲窗（与两侧外凸扶壁留足净距零重叠），并加装枯败攀爬藤蔓与坍塌碎石
            PlaceWallSegment(GE + "SM_Window_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hx - 0.08f, 2.25f, 0f), rotation * Vector3.forward, Vector3.one * 0.72f, 0.0f);
            PlaceWallSegment(GE + "SM_Window_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(0f, 2.25f, hz + 0.08f), rotation * Vector3.right, Vector3.one * 0.72f, 0.0f);
            PlaceAlignedPrefab(GE + "SM_Ornament_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(0f, 4.35f, -hz - 0.10f), rotation * Quaternion.Euler(0f, 180f, 0f), Vector3.one * 0.86f, 0.0f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hx - 0.24f, 0.55f, 1.85f), rotation * Quaternion.Euler(8f, -90f, 0f), Vector3.one * 0.52f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_Debris_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(-hx - 0.85f, 0.02f, hz * 0.58f), rotation * Quaternion.Euler(0f, 28f, 0f), Vector3.one * 0.92f, 0.04f);
            PlaceAlignedPrefab(GE + "SM_Chunk_02a.prefab", rootGo.transform, bottomCenter + rotation * new Vector3(1.15f, 0.04f, hz + 0.95f), rotation * Quaternion.Euler(8f, -42f, 5f), Vector3.one * 0.84f, 0.06f);

            return rootGo;
        }

        /// <summary>
        /// 构建区域C1右侧悬挑于云海之上的下沉1.20m半圆形哥特石雕栏杆观景台（含厚实弧形条石鼓座、内弧五级同心圆石阶、外弧SM_Banister_01a石雕宝瓶栏杆与方石望柱，以及台内浅水洼）。
        /// </summary>
        private static GameObject CreateSemicircularBalustradeLookout(
            Transform parent,
            string objName,
            Vector3 centerDeckWorld,
            Vector3 outwardDirXZ,
            float outerRadius = 7.2f,
            float riseToMainPlaza = 1.20f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SemicircularBalustradeLookout";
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
            const float uvScale = 0.25f;

            // 本地坐标系：+Z朝向东南万丈云海（outwardDirXZ），-Z朝向山巅主圆广场，Y=0对应下沉1.20m后的观景台面（+0.30m）
            const int arcSegs = 36;
            const float drumBottomY = -5.2f;

            // 1. 半圆形厚重石砌悬挑鼓座外立面、外挑石檐口与放射状古石板地面
            int topCenterIdx = verts.Count;
            verts.Add(new Vector3(0f, 0.0f, 0f));
            norms.Add(Vector3.up);
            uvs.Add(Vector2.zero);

            for (int i = 0; i <= arcSegs; i++)
            {
                float a = (i / (float)arcSegs) * Mathf.PI * 2f;
                float cx = Mathf.Sin(a) * outerRadius;
                float cz = Mathf.Cos(a) * outerRadius;
                verts.Add(new Vector3(cx, 0.0f, cz));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(cx, cz) * uvScale);
            }
            for (int i = 0; i < arcSegs; i++)
            {
                tris.Add(topCenterIdx);
                tris.Add(topCenterIdx + i + 1);
                tris.Add(topCenterIdx + i + 2);
            }

            // 外侧临渊220度（-110°..+110°）弧形厚石鼓壁与双层挑檐线脚
            const int wallSegs = 24;
            for (int i = 0; i < wallSegs; i++)
            {
                float a0 = Mathf.Lerp(-110f, 110f, i / (float)wallSegs) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(-110f, 110f, (i + 1) / (float)wallSegs) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                Vector3 d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
                float u0 = (i / (float)wallSegs) * outerRadius * 3.8f * uvScale;
                float u1 = ((i + 1) / (float)wallSegs) * outerRadius * 3.8f * uvScale;

                // 鼓壁主石砌立面
                AppendSolidQuad(verts, norms, uvs, tris,
                    d1 * outerRadius + new Vector3(0f, drumBottomY, 0f),
                    d0 * outerRadius + new Vector3(0f, drumBottomY, 0f),
                    d0 * outerRadius,
                    d1 * outerRadius,
                    new Vector2(u1, drumBottomY * uvScale), new Vector2(u0, drumBottomY * uvScale),
                    new Vector2(u0, 0f), new Vector2(u1, 0f));

                // 顶缘外挑0.22m厚石檐带（Y=-0.34..+0.06）
                float rCornice = outerRadius + 0.22f;
                AppendSolidQuad(verts, norms, uvs, tris,
                    d1 * rCornice + new Vector3(0f, -0.34f, 0f),
                    d0 * rCornice + new Vector3(0f, -0.34f, 0f),
                    d0 * rCornice + new Vector3(0f, 0.06f, 0f),
                    d1 * rCornice + new Vector3(0f, 0.06f, 0f),
                    new Vector2(u1, 0f), new Vector2(u0, 0f), new Vector2(u0, 0.12f), new Vector2(u1, 0.12f));
                AppendSolidQuad(verts, norms, uvs, tris,
                    d0 * (outerRadius - 0.45f) + new Vector3(0f, 0.06f, 0f),
                    d0 * rCornice + new Vector3(0f, 0.06f, 0f),
                    d1 * rCornice + new Vector3(0f, 0.06f, 0f),
                    d1 * (outerRadius - 0.45f) + new Vector3(0f, 0.06f, 0f),
                    new Vector2(u0, 0f), new Vector2(u0, 0.2f), new Vector2(u1, 0.2f), new Vector2(u1, 0f));
            }

            // 2. 内侧半圆弧（105°..255°，面向主圆广场与教堂前庭）五级同心弧形石阶，由Y=0平滑升回Y=+1.20m主台面！
            const int curvedSteps = 5;
            const int stepArcSegs = 20;
            float innerStepR0 = outerRadius * 0.48f;
            float innerStepR1 = outerRadius * 1.02f;
            for (int s = 0; s < curvedSteps; s++)
            {
                float rIn = Mathf.Lerp(innerStepR0, innerStepR1, s / (float)curvedSteps);
                float rOut = Mathf.Lerp(innerStepR0, innerStepR1, (s + 1) / (float)curvedSteps) + 0.04f;
                float yBot = (s / (float)curvedSteps) * riseToMainPlaza;
                float yTop = ((s + 1) / (float)curvedSteps) * riseToMainPlaza;

                for (int k = 0; k < stepArcSegs; k++)
                {
                    float a0 = Mathf.Lerp(98f, 262f, k / (float)stepArcSegs) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(98f, 262f, (k + 1) / (float)stepArcSegs) * Mathf.Deg2Rad;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                    Vector3 d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));

                    // 弧形踏面（朝+Y）
                    AppendSolidQuad(verts, norms, uvs, tris,
                        d0 * rIn + new Vector3(0f, yTop, 0f),
                        d0 * rOut + new Vector3(0f, yTop, 0f),
                        d1 * rOut + new Vector3(0f, yTop, 0f),
                        d1 * rIn + new Vector3(0f, yTop, 0f),
                        new Vector2(d0.x * rIn, d0.z * rIn) * uvScale,
                        new Vector2(d0.x * rOut, d0.z * rOut) * uvScale,
                        new Vector2(d1.x * rOut, d1.z * rOut) * uvScale,
                        new Vector2(d1.x * rIn, d1.z * rIn) * uvScale);

                    // 弧形内向踢脚立面（朝向台心0,0,0）
                    AppendSolidQuad(verts, norms, uvs, tris,
                        d0 * rIn + new Vector3(0f, yBot - 0.05f, 0f),
                        d1 * rIn + new Vector3(0f, yBot - 0.05f, 0f),
                        d1 * rIn + new Vector3(0f, yTop, 0f),
                        d0 * rIn + new Vector3(0f, yTop, 0f),
                        Vector2.zero, new Vector2(0.3f, 0f), new Vector2(0.3f, 0.08f), new Vector2(0f, 0.08f));
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Vector3 flatOut = new Vector3(outwardDirXZ.x, 0f, outwardDirXZ.z).normalized;
            Quaternion rot = Quaternion.LookRotation(flatOut, Vector3.up);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = centerDeckWorld;
            rootGo.transform.rotation = rot;

            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false);
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // 3. 沿外侧临渊半圆弧（-96°..+96°）环绕排布8跨哥特石雕宝瓶栏杆（SM_Banister_01a长轴为局部X轴，按弦长精准缩放杜绝鱼鳞状外伸穿插！）与9座方石望柱（SM_Banister_Block_02a）！
            const int railSpans = 8;
            float railRadius = outerRadius - 0.22f;
            for (int r = 0; r <= railSpans; r++)
            {
                float deg = Mathf.Lerp(-96f, 96f, r / (float)railSpans);
                float rad = deg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 postWorld = centerDeckWorld + rot * (dir * railRadius + new Vector3(0f, 0.06f, 0f));
                Quaternion postRot = rot * Quaternion.Euler(0f, deg, 0f);
                Vector3 postScale = (r == 0 || r == railSpans) ? new Vector3(1.16f, 1.00f, 1.16f) : new Vector3(0.92f, 0.86f, 0.92f);
                PlaceAlignedPrefab(GE + "SM_Banister_Block_02a.prefab", rootGo.transform, postWorld, postRot, postScale, 0.02f, true);

                if (r < railSpans)
                {
                    float nextDeg = Mathf.Lerp(-96f, 96f, (r + 1) / (float)railSpans);
                    Vector3 pA = dir * railRadius;
                    Vector3 pB = new Vector3(Mathf.Sin(nextDeg * Mathf.Deg2Rad), 0f, Mathf.Cos(nextDeg * Mathf.Deg2Rad)) * railRadius;
                    Vector3 midLocal = (pA + pB) * 0.5f + new Vector3(0f, 0.06f, 0f);
                    Vector3 chordWorld = (rot * (pB - pA)).normalized;
                    float chordLen = Vector3.Distance(pA, pB);
                    PlaceWallSegment(
                        GE + "SM_Banister_01a.prefab",
                        rootGo.transform,
                        centerDeckWorld + rot * midLocal,
                        chordWorld,
                        new Vector3(Mathf.Clamp((chordLen - 0.36f) / 4.08f, 0.36f, 0.82f), 1.02f, 0.94f),
                        0.02f);
                }
            }

            // 4. 观景台内部积水浅洼与散落碎裂古石板（1:1对齐区域C1四张概念图的台内镜面积水与碎石！）
            CreateOrganicShallowWaterSheet(
                rootGo.transform,
                "半圆观景台下沉浅水洼",
                "AreaC1_LookoutPuddle",
                centerDeckWorld + rot * new Vector3(-0.35f, 0f, 1.35f),
                rot,
                new Vector2(outerRadius * 1.38f, outerRadius * 0.92f),
                centerDeckWorld.y + 0.032f,
                seed: 7711,
                fillBias: 0.22f);

            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_tile_set_04.prefab", rootGo.transform, centerDeckWorld + rot * new Vector3(1.2f, 0.015f, 2.2f), rot * Quaternion.Euler(0f, 24f, 0f), new Vector3(1.45f, 1.45f, 1f), 0.02f, false);

            return rootGo;
        }

        /// <summary>
        /// 构建100%六面全闭合、零共面重叠的一体式三跨哥特地下石棺墓室与29.8度连续斜向尖拱石阶甬道双子网格：
        /// 1. Submesh 0 为冷灰哥特条石拱顶、两侧六座内凹壁龛、四对附壁柱墩、精确尖拱拱肩隔墙与34级整石台阶（相邻段严格以精确断面首尾衔接，彻底根除0.16m重叠引发的移动视角闪烁，且外壁全封闭绝不漏风）；
        /// 2. Submesh 1 为全地面三维倒角冷灰湿石板、中轴仪式石道、西端玩家觉醒主石棺两级祭台及两侧壁龛石棺台面压顶石，彻底取代绿苔室外方砖。
        /// </summary>
        private static GameObject CreateHermeticVaultedCryptStructure(Transform parent, string objName)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_HermeticVaultedCryptMesh";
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

            var verts = new List<Vector3>(16384);
            var norms = new List<Vector3>(16384);
            var uvs = new List<Vector2>(16384);
            var trisWall = new List<int>(24576);
            var trisSlab = new List<int>(16384);
            const float uvScale = 0.24f;
            const float zCenter = -0.50f;

            // 使用连续世界空间UV生成六面体石块，使相邻分段拼缝处砖石纹理连续对齐
            void AddSolidBoxTo(List<int> targetTris, float xMin, float xMax, float yMin, float yMax, float zMin, float zMax)
            {
                Vector3 b0 = new Vector3(xMin, yMin, zMin);
                Vector3 b1 = new Vector3(xMax, yMin, zMin);
                Vector3 b2 = new Vector3(xMax, yMin, zMax);
                Vector3 b3 = new Vector3(xMin, yMin, zMax);
                Vector3 t0 = new Vector3(xMin, yMax, zMin);
                Vector3 t1 = new Vector3(xMax, yMax, zMin);
                Vector3 t2 = new Vector3(xMax, yMax, zMax);
                Vector3 t3 = new Vector3(xMin, yMax, zMax);

                float uX0 = xMin * uvScale;
                float uX1 = xMax * uvScale;
                float uY0 = yMin * uvScale;
                float uY1 = yMax * uvScale;
                float uZ0 = zMin * uvScale;
                float uZ1 = zMax * uvScale;

                AppendSolidQuad(verts, norms, uvs, targetTris, b1, b0, t0, t1,
                    new Vector2(uX1, uY0), new Vector2(uX0, uY0), new Vector2(uX0, uY1), new Vector2(uX1, uY1));
                AppendSolidQuad(verts, norms, uvs, targetTris, b3, b2, t2, t3,
                    new Vector2(uX0, uY0), new Vector2(uX1, uY0), new Vector2(uX1, uY1), new Vector2(uX0, uY1));
                AppendSolidQuad(verts, norms, uvs, targetTris, b0, b3, t3, t0,
                    new Vector2(uZ0, uY0), new Vector2(uZ1, uY0), new Vector2(uZ1, uY1), new Vector2(uZ0, uY1));
                AppendSolidQuad(verts, norms, uvs, targetTris, b2, b1, t1, t2,
                    new Vector2(uZ1, uY0), new Vector2(uZ0, uY0), new Vector2(uZ0, uY1), new Vector2(uZ1, uY1));
                AppendSolidQuad(verts, norms, uvs, targetTris, t0, t3, t2, t1,
                    new Vector2(uX0, uZ0), new Vector2(uX0, uZ1), new Vector2(uX1, uZ1), new Vector2(uX1, uZ0));
                AppendSolidQuad(verts, norms, uvs, targetTris, b1, b2, b3, b0,
                    new Vector2(uX1, uZ0), new Vector2(uX1, uZ1), new Vector2(uX0, uZ1), new Vector2(uX0, uZ0));
            }

            void AddSolidBox(float xMin, float xMax, float yMin, float yMax, float zMin, float zMax)
            {
                AddSolidBoxTo(trisWall, xMin, xMax, yMin, yMax, zMin, zMax);
            }

            // 计算哥特尖拱在归一化横坐标u∈[-1, +1]（-1对应南壁，+1对应北壁，0对应拱顶尖峰）处的拱内缘坐标
            Vector2 EvaluatePointedArchYZ(float u, float halfW, float springY, float archRise)
            {
                float absU = Mathf.Abs(u);
                float profile = Mathf.Sqrt(Mathf.Max(0f, 1.25f * 1.25f - (absU + 0.25f) * (absU + 0.25f))) - Mathf.Sqrt(1.25f * 1.25f - 1.25f * 1.25f);
                float maxProfile = Mathf.Sqrt(1.25f * 1.25f - 0.25f * 0.25f);
                float normRise = Mathf.Clamp01(profile / maxProfile);
                return new Vector2(springY + archRise * normRise, zCenter + u * halfW);
            }

            // 生成从x0断面到x1断面的连续斜向或水平哥特尖拱筒顶（严格按x0..x1精确对接，零共面重叠）
            void AddPointedVaultSegment(
                float x0, float springY0, float archRise0,
                float x1, float springY1, float archRise1,
                float halfW, float shellThickness, bool closeWestEnd, bool closeEastEnd)
            {
                const int archSteps = 16;
                float uX0 = x0 * uvScale;
                float uX1 = x1 * uvScale;
                float arcCursor = 0f;

                for (int i = 0; i < archSteps; i++)
                {
                    float uA = Mathf.Lerp(-1f, 1f, i / (float)archSteps);
                    float uB = Mathf.Lerp(-1f, 1f, (i + 1) / (float)archSteps);

                    Vector2 in0A = EvaluatePointedArchYZ(uA, halfW, springY0, archRise0);
                    Vector2 in0B = EvaluatePointedArchYZ(uB, halfW, springY0, archRise0);
                    Vector2 in1A = EvaluatePointedArchYZ(uA, halfW, springY1, archRise1);
                    Vector2 in1B = EvaluatePointedArchYZ(uB, halfW, springY1, archRise1);

                    Vector2 out0A = EvaluatePointedArchYZ(uA, halfW + shellThickness, springY0, archRise0 + shellThickness);
                    Vector2 out0B = EvaluatePointedArchYZ(uB, halfW + shellThickness, springY0, archRise0 + shellThickness);
                    Vector2 out1A = EvaluatePointedArchYZ(uA, halfW + shellThickness, springY1, archRise1 + shellThickness);
                    Vector2 out1B = EvaluatePointedArchYZ(uB, halfW + shellThickness, springY1, archRise1 + shellThickness);

                    Vector3 s00 = new Vector3(x0, in0A.x, in0A.y);
                    Vector3 s01 = new Vector3(x0, in0B.x, in0B.y);
                    Vector3 s10 = new Vector3(x1, in1A.x, in1A.y);
                    Vector3 s11 = new Vector3(x1, in1B.x, in1B.y);

                    Vector3 o00 = new Vector3(x0, out0A.x, out0A.y);
                    Vector3 o01 = new Vector3(x0, out0B.x, out0B.y);
                    Vector3 o10 = new Vector3(x1, out1A.x, out1A.y);
                    Vector3 o11 = new Vector3(x1, out1B.x, out1B.y);

                    float arcStep = Vector3.Distance(s00, s01) * uvScale;
                    float v0 = arcCursor;
                    float v1 = arcCursor + arcStep;
                    arcCursor = v1;

                    AppendSolidQuad(verts, norms, uvs, trisWall, s00, s10, s11, s01,
                        new Vector2(uX0, v0), new Vector2(uX1, v0), new Vector2(uX1, v1), new Vector2(uX0, v1));
                    AppendSolidQuad(verts, norms, uvs, trisWall, o00, o01, o11, o10,
                        new Vector2(uX0, v0), new Vector2(uX0, v1), new Vector2(uX1, v1), new Vector2(uX1, v0));

                    if (closeWestEnd)
                    {
                        AppendSolidQuad(verts, norms, uvs, trisWall, s00, s01, o01, o00,
                            new Vector2(s00.z * uvScale, s00.y * uvScale),
                            new Vector2(s01.z * uvScale, s01.y * uvScale),
                            new Vector2(o01.z * uvScale, o01.y * uvScale),
                            new Vector2(o00.z * uvScale, o00.y * uvScale));
                    }
                    if (closeEastEnd)
                    {
                        AppendSolidQuad(verts, norms, uvs, trisWall, s11, s10, o10, o11,
                            new Vector2(s11.z * uvScale, s11.y * uvScale),
                            new Vector2(s10.z * uvScale, s10.y * uvScale),
                            new Vector2(o10.z * uvScale, o10.y * uvScale),
                            new Vector2(o11.z * uvScale, o11.y * uvScale));
                    }
                }
            }

            // 在X=[xWest, xEast]断面构建连接小尖拱内口（inHalfW/inSpringY/inRise）与大尖拱外廓（outHalfW/outSpringY/outRise）的严密拱肩封堵石墙（零水平横板截顶、零漏光）
            void AddPointedArchSpandrelCollar(
                float xWest, float xEast,
                float inHalfW, float inSpringY, float inRise,
                float outHalfW, float outSpringY, float outRise)
            {
                const int archSteps = 16;
                float uXW = xWest * uvScale;
                float uXE = xEast * uvScale;

                for (int i = 0; i < archSteps; i++)
                {
                    float uA = Mathf.Lerp(-1f, 1f, i / (float)archSteps);
                    float uB = Mathf.Lerp(-1f, 1f, (i + 1) / (float)archSteps);

                    Vector2 inA = EvaluatePointedArchYZ(uA, inHalfW, inSpringY, inRise);
                    Vector2 inB = EvaluatePointedArchYZ(uB, inHalfW, inSpringY, inRise);
                    Vector2 outA = EvaluatePointedArchYZ(uA, outHalfW, outSpringY, outRise);
                    Vector2 outB = EvaluatePointedArchYZ(uB, outHalfW, outSpringY, outRise);

                    Vector3 wInA = new Vector3(xWest, inA.x, inA.y);
                    Vector3 wInB = new Vector3(xWest, inB.x, inB.y);
                    Vector3 eInA = new Vector3(xEast, inA.x, inA.y);
                    Vector3 eInB = new Vector3(xEast, inB.x, inB.y);

                    Vector3 wOutA = new Vector3(xWest, outA.x, outA.y);
                    Vector3 wOutB = new Vector3(xWest, outB.x, outB.y);
                    Vector3 eOutA = new Vector3(xEast, outA.x, outA.y);
                    Vector3 eOutB = new Vector3(xEast, outB.x, outB.y);

                    float arcStep = Vector3.Distance(wInA, wInB) * uvScale;
                    // 内拱腹面
                    AppendSolidQuad(verts, norms, uvs, trisWall, wInA, eInA, eInB, wInB,
                        new Vector2(uXW, 0f), new Vector2(uXE, 0f), new Vector2(uXE, arcStep), new Vector2(uXW, arcStep));
                    // 外拱背面
                    AppendSolidQuad(verts, norms, uvs, trisWall, wOutA, wOutB, eOutB, eOutA,
                        new Vector2(uXW, 0f), new Vector2(uXW, arcStep), new Vector2(uXE, arcStep), new Vector2(uXE, 0f));
                    // 朝西（朝向墓室内部）的尖拱拱肩立面
                    AppendSolidQuad(verts, norms, uvs, trisWall, wInA, wInB, wOutB, wOutA,
                        new Vector2(wInA.z * uvScale, wInA.y * uvScale),
                        new Vector2(wInB.z * uvScale, wInB.y * uvScale),
                        new Vector2(wOutB.z * uvScale, wOutB.y * uvScale),
                        new Vector2(wOutA.z * uvScale, wOutA.y * uvScale));
                    // 朝东（朝向阶梯外侧）的尖拱拱肩背面
                    AppendSolidQuad(verts, norms, uvs, trisWall, eInB, eInA, eOutA, eOutB,
                        new Vector2(eInB.z * uvScale, eInB.y * uvScale),
                        new Vector2(eInA.z * uvScale, eInA.y * uvScale),
                        new Vector2(eOutA.z * uvScale, eOutA.y * uvScale),
                        new Vector2(eOutB.z * uvScale, eOutB.y * uvScale));
                }
            }

            // =========================================================================
            // 1. 三跨哥特地下石棺主墓室（X = -104.50 .. -90.05，主净宽9.00m：Z = -5.00 .. +4.00，两侧壁龛外凹1.20m以完整承托0.92m宽顺放石棺）
            // =========================================================================
            const float hallWestInnerX = -104.50f;
            const float hallEastInnerX = -90.05f;
            const float tunnelStartX = -89.60f;
            const float hallHalfW = 4.50f;
            const float alcoveDepth = 1.20f;
            const float outerSealThick = 1.25f;
            const float hallOuterHalfW = hallHalfW + alcoveDepth + outerSealThick; // 6.95m
            const float hallFloorY = -8.96f;
            const float hallSpringY = -4.55f;
            const float hallArchRise = 2.65f; // 拱顶内冠高 = -1.90m

            // 1a. 厚1.80m全封闭暗石泥缝底板（顶面严格设于hallFloorY - 0.032m，与上方浮起的三维倒角古石板保持3.6cm高差，彻底消除共面闪烁）
            AddSolidBox(-106.45f, tunnelStartX, -10.80f, hallFloorY - 0.032f, zCenter - hallOuterHalfW, zCenter + hallOuterHalfW);

            // 1b. 墓室全地面三维倒角深冷灰石板（Submesh 1）+ 中轴仪式长条石道 + 玩家觉醒主石棺两级雕凿石祭台（彻底取代室外绿苔方砖！）
            const int floorRowsX = 12;
            const int floorColsZ = 8;
            for (int ix = 0; ix < floorRowsX; ix++)
            {
                float fx0 = Mathf.Lerp(hallWestInnerX + 0.02f, tunnelStartX - 0.02f, ix / (float)floorRowsX);
                float fx1 = Mathf.Lerp(hallWestInnerX + 0.02f, tunnelStartX - 0.02f, (ix + 1) / (float)floorRowsX);
                for (int iz = 0; iz < floorColsZ; iz++)
                {
                    int fSeed = 31001 + ix * 37 + iz * 13;
                    float fz0 = Mathf.Lerp(zCenter - hallHalfW + 0.03f, zCenter + hallHalfW - 0.03f, iz / (float)floorColsZ);
                    float fz1 = Mathf.Lerp(zCenter - hallHalfW + 0.03f, zCenter + hallHalfW - 0.03f, (iz + 1) / (float)floorColsZ);
                    float shiftX = (iz % 2 == 1 && ix > 0 && ix < floorRowsX - 1) ? 0.14f : 0f;
                    float topY = hallFloorY + 0.004f + (StrataHash01(fSeed) - 0.5f) * 0.010f;
                    AppendBeveledQuadSlab(
                        verts, norms, uvs, trisSlab,
                        new Vector3(fx0 + shiftX + 0.018f, 0f, fz0 + 0.018f),
                        new Vector3(fx0 + shiftX + 0.018f, 0f, fz1 - 0.018f),
                        new Vector3(fx1 + shiftX - 0.018f, 0f, fz1 - 0.018f),
                        new Vector3(fx1 + shiftX - 0.018f, 0f, fz0 + 0.018f),
                        hallFloorY - 0.046f,
                        topY,
                        0.018f,
                        fSeed,
                        0.36f);
                }
            }

            // 中轴线自玩家觉醒石棺祭台直通东侧石阶口的整齐仪式引导厚石板（高出普通地砖1.2cm，零重叠）
            for (int ar = 0; ar < 9; ar++)
            {
                float ax0 = Mathf.Lerp(-100.30f, tunnelStartX - 0.03f, ar / 9f) + 0.014f;
                float ax1 = Mathf.Lerp(-100.30f, tunnelStartX - 0.03f, (ar + 1) / 9f) - 0.014f;
                AppendBeveledQuadSlab(
                    verts, norms, uvs, trisSlab,
                    new Vector3(ax0, 0f, zCenter - 0.72f),
                    new Vector3(ax0, 0f, zCenter + 0.72f),
                    new Vector3(ax1, 0f, zCenter + 0.72f),
                    new Vector3(ax1, 0f, zCenter - 0.72f),
                    hallFloorY - 0.02f,
                    hallFloorY + 0.018f,
                    0.016f,
                    31501 + ar,
                    0.35f);
            }

            // 西端中央“玩家觉醒主石棺两级雕凿石祭台”（顺东西中轴纵向承托2.36m×0.98m主石棺：一级3.72m×2.48m顶高-8.82m，二级3.12m×1.84m顶高-8.68m）
            AppendBeveledQuadSlab(
                verts, norms, uvs, trisSlab,
                new Vector3(-104.06f, 0f, zCenter - 1.24f),
                new Vector3(-104.06f, 0f, zCenter + 1.24f),
                new Vector3(-100.34f, 0f, zCenter + 1.24f),
                new Vector3(-100.34f, 0f, zCenter - 1.24f),
                hallFloorY - 0.02f,
                hallFloorY + 0.14f,
                0.024f,
                31601,
                0.35f);
            AppendBeveledQuadSlab(
                verts, norms, uvs, trisSlab,
                new Vector3(-103.76f, 0f, zCenter - 0.92f),
                new Vector3(-103.76f, 0f, zCenter + 0.92f),
                new Vector3(-100.64f, 0f, zCenter + 0.92f),
                new Vector3(-100.64f, 0f, zCenter - 0.92f),
                hallFloorY + 0.11f,
                hallFloorY + 0.28f,
                0.024f,
                31617,
                0.35f);

            // 1c. 西端全封闭厚石后墙与中央内凹0.85m哥特尖拱守墓神龛（无外部重叠SM_arch预制体，完全一体严密封合）
            const float westNicheBackX = -105.35f;
            const float westNicheHalfW = 1.65f;
            const float westNicheSpringY = -5.85f;
            const float westNicheRise = 1.38f;

            AddSolidBox(-106.45f, westNicheBackX, -10.80f, 0.35f, zCenter - hallOuterHalfW, zCenter + hallOuterHalfW);
            AddSolidBox(westNicheBackX, hallWestInnerX, -10.75f, westNicheSpringY, zCenter - hallOuterHalfW, zCenter - westNicheHalfW);
            AddSolidBox(westNicheBackX, hallWestInnerX, -10.75f, westNicheSpringY, zCenter + westNicheHalfW, zCenter + hallOuterHalfW);
            AddPointedArchSpandrelCollar(
                westNicheBackX, hallWestInnerX,
                westNicheHalfW, westNicheSpringY, westNicheRise,
                hallOuterHalfW, hallSpringY, hallArchRise + alcoveDepth + outerSealThick);

            // 西壁龛内部守墓雕像石台（顶高-8.32m）及凸出墙面16cm的哥特尖拱石门套
            AddSolidBox(westNicheBackX + 0.02f, hallWestInnerX - 0.04f, hallFloorY - 0.03f, hallFloorY + 0.58f, zCenter - westNicheHalfW + 0.04f, zCenter + westNicheHalfW - 0.04f);
            AppendBeveledQuadSlab(
                verts, norms, uvs, trisSlab,
                new Vector3(westNicheBackX + 0.03f, 0f, zCenter - westNicheHalfW + 0.06f),
                new Vector3(westNicheBackX + 0.03f, 0f, zCenter + westNicheHalfW - 0.06f),
                new Vector3(hallWestInnerX - 0.02f, 0f, zCenter + westNicheHalfW - 0.06f),
                new Vector3(hallWestInnerX - 0.02f, 0f, zCenter - westNicheHalfW + 0.06f),
                hallFloorY + 0.55f,
                hallFloorY + 0.64f,
                0.02f,
                31633,
                0.35f);
            AddSolidBox(hallWestInnerX - 0.04f, hallWestInnerX + 0.16f, hallFloorY - 0.03f, westNicheSpringY + 0.02f, zCenter - westNicheHalfW - 0.26f, zCenter - westNicheHalfW);
            AddSolidBox(hallWestInnerX - 0.04f, hallWestInnerX + 0.16f, hallFloorY - 0.03f, westNicheSpringY + 0.02f, zCenter + westNicheHalfW, zCenter + westNicheHalfW + 0.26f);
            AddPointedVaultSegment(hallWestInnerX - 0.04f, westNicheSpringY, westNicheRise, hallWestInnerX + 0.16f, westNicheSpringY, westNicheRise, westNicheHalfW, 0.26f, false, true);

            // 1d. 南北两侧全封闭外背墙 + 互不重叠的“4对附壁哥特石柱墩 + 6座内凹石棺葬仪壁龛”分区砌筑
            AddSolidBox(-106.40f, tunnelStartX, -10.75f, hallSpringY + 0.45f, zCenter + hallHalfW + alcoveDepth, zCenter + hallOuterHalfW);
            AddSolidBox(-106.40f, tunnelStartX, -10.75f, hallSpringY + 0.45f, zCenter - hallOuterHalfW, zCenter - hallHalfW - alcoveDepth);

            (float x0, float x1)[] pierSpans =
            {
                (-104.50f, -103.82f),
                (-100.18f,  -99.38f),
                ( -95.32f,  -94.52f),
                ( -90.75f,  -90.05f)
            };
            (float x0, float x1)[] alcoveBays =
            {
                (-103.82f, -100.18f),
                ( -99.38f,  -95.32f),
                ( -94.52f,  -90.75f)
            };

            // 四对凸出墙面24cm的附壁哥特承重石柱墩与柱础/柱头线脚（X区间与壁龛严格分离，零共面）
            for (int p = 0; p < pierSpans.Length; p++)
            {
                float px0 = pierSpans[p].x0;
                float px1 = pierSpans[p].x1;
                float pMid = (px0 + px1) * 0.5f;

                // 北柱墩 + 柱础 + 柱头
                AddSolidBox(px0, px1, hallFloorY - 0.04f, hallSpringY + 0.12f, zCenter + hallHalfW - 0.24f, zCenter + hallHalfW + alcoveDepth + 0.04f);
                AddSolidBox(px0 + 0.03f, px1 - 0.03f, hallFloorY - 0.03f, hallFloorY + 0.36f, zCenter + hallHalfW - 0.32f, zCenter + hallHalfW - 0.20f);
                AddSolidBox(px0 + 0.02f, px1 - 0.02f, hallSpringY - 0.30f, hallSpringY + 0.04f, zCenter + hallHalfW - 0.32f, zCenter + hallHalfW - 0.20f);

                // 南柱墩 + 柱础 + 柱头
                AddSolidBox(px0, px1, hallFloorY - 0.04f, hallSpringY + 0.12f, zCenter - hallHalfW - alcoveDepth - 0.04f, zCenter - hallHalfW + 0.24f);
                AddSolidBox(px0 + 0.03f, px1 - 0.03f, hallFloorY - 0.03f, hallFloorY + 0.36f, zCenter - hallHalfW + 0.20f, zCenter - hallHalfW + 0.32f);
                AddSolidBox(px0 + 0.02f, px1 - 0.02f, hallSpringY - 0.30f, hallSpringY + 0.04f, zCenter - hallHalfW + 0.20f, zCenter - hallHalfW + 0.32f);

                // 贯通主墓室尖拱顶的横向哥特石券肋（内凸22cm）
                AddPointedVaultSegment(
                    pMid - 0.22f, hallSpringY, hallArchRise - 0.22f,
                    pMid + 0.22f, hallSpringY, hallArchRise - 0.22f,
                    hallHalfW - 0.22f, 0.28f, true, true);
            }

            // 六座内凹1.20m的哥特阶梯挑拱葬仪石棺壁龛（台座前后总深达1.36m：北壁龛Z=+3.84..+5.20m，南壁龛Z=-6.20..-4.84m，0.92m宽石棺顺放居中后前后各留22cm宽裕石阶余量！）
            for (int b = 0; b < alcoveBays.Length; b++)
            {
                float bx0 = alcoveBays[b].x0;
                float bx1 = alcoveBays[b].x1;

                // 北侧壁龛石棺台座 + 深冷灰压顶台板（顶高-8.44m）+ 上部哥特阶梯挑券拱楣
                AddSolidBox(bx0 + 0.01f, bx1 - 0.01f, hallFloorY - 0.03f, hallFloorY + 0.45f, zCenter + hallHalfW - 0.12f, zCenter + hallHalfW + alcoveDepth + 0.03f);
                AppendBeveledQuadSlab(
                    verts, norms, uvs, trisSlab,
                    new Vector3(bx0 + 0.02f, 0f, zCenter + hallHalfW - 0.16f),
                    new Vector3(bx0 + 0.02f, 0f, zCenter + hallHalfW + alcoveDepth - 0.01f),
                    new Vector3(bx1 - 0.02f, 0f, zCenter + hallHalfW + alcoveDepth - 0.01f),
                    new Vector3(bx1 - 0.02f, 0f, zCenter + hallHalfW - 0.16f),
                    hallFloorY + 0.43f,
                    hallFloorY + 0.52f,
                    0.02f,
                    31701 + b * 17,
                    0.35f);
                AddSolidBox(bx0 + 0.01f, bx1 - 0.01f, -5.28f, hallSpringY + 0.22f, zCenter + hallHalfW, zCenter + hallHalfW + alcoveDepth + 0.03f);
                for (int cs = 0; cs < 3; cs++)
                {
                    float stepW = 0.46f - cs * 0.13f;
                    float cy0 = -5.82f + cs * 0.18f;
                    float cy1 = cy0 + 0.18f;
                    AddSolidBox(bx0 + 0.01f, bx0 + stepW, cy0, cy1, zCenter + hallHalfW - 0.04f, zCenter + hallHalfW + alcoveDepth + 0.02f);
                    AddSolidBox(bx1 - stepW, bx1 - 0.01f, cy0, cy1, zCenter + hallHalfW - 0.04f, zCenter + hallHalfW + alcoveDepth + 0.02f);
                }

                // 南侧壁龛石棺台座 + 深冷灰压顶台板（顶高-8.44m）+ 上部哥特阶梯挑券拱楣
                AddSolidBox(bx0 + 0.01f, bx1 - 0.01f, hallFloorY - 0.03f, hallFloorY + 0.45f, zCenter - hallHalfW - alcoveDepth - 0.03f, zCenter - hallHalfW + 0.12f);
                AppendBeveledQuadSlab(
                    verts, norms, uvs, trisSlab,
                    new Vector3(bx0 + 0.02f, 0f, zCenter - hallHalfW - alcoveDepth + 0.01f),
                    new Vector3(bx0 + 0.02f, 0f, zCenter - hallHalfW + 0.16f),
                    new Vector3(bx1 - 0.02f, 0f, zCenter - hallHalfW + 0.16f),
                    new Vector3(bx1 - 0.02f, 0f, zCenter - hallHalfW - alcoveDepth + 0.01f),
                    hallFloorY + 0.43f,
                    hallFloorY + 0.52f,
                    0.02f,
                    31801 + b * 19,
                    0.35f);
                AddSolidBox(bx0 + 0.01f, bx1 - 0.01f, -5.28f, hallSpringY + 0.22f, zCenter - hallHalfW - alcoveDepth - 0.03f, zCenter - hallHalfW);
                for (int cs = 0; cs < 3; cs++)
                {
                    float stepW = 0.46f - cs * 0.13f;
                    float cy0 = -5.82f + cs * 0.18f;
                    float cy1 = cy0 + 0.18f;
                    AddSolidBox(bx0 + 0.01f, bx0 + stepW, cy0, cy1, zCenter - hallHalfW - alcoveDepth - 0.02f, zCenter - hallHalfW + 0.04f);
                    AddSolidBox(bx1 - stepW, bx1 - 0.01f, cy0, cy1, zCenter - hallHalfW - alcoveDepth - 0.02f, zCenter - hallHalfW + 0.04f);
                }
            }

            // 1e. 主墓室全封闭尖拱石筒顶（壳厚达2.10m，严密覆盖两侧0.85m深壁龛顶盖，从任何仰视角度均100%密封不漏风！）
            AddPointedVaultSegment(
                -106.40f, hallSpringY, hallArchRise,
                tunnelStartX, hallSpringY, hallArchRise,
                hallHalfW, alcoveDepth + outerSealThick, true, true);

            // =========================================================================
            // 2. 主墓室东端收窄至5.0m阶梯甬道的全闭合哥特尖拱门洞隔墙（X = -90.05 .. -89.60，与第1段甬道X=-89.60零重叠严密对接）
            // =========================================================================
            const float tunnelHalfW = 2.50f;
            AddSolidBox(hallEastInnerX, tunnelStartX, -10.75f, -4.95f, zCenter + tunnelHalfW, zCenter + hallOuterHalfW);
            AddSolidBox(hallEastInnerX, tunnelStartX, -10.75f, -4.95f, zCenter - hallOuterHalfW, zCenter - tunnelHalfW);
            AddPointedArchSpandrelCollar(
                hallEastInnerX, tunnelStartX,
                tunnelHalfW, -4.95f, 2.10f,
                hallOuterHalfW, hallSpringY, hallArchRise + alcoveDepth + outerSealThick);

            // =========================================================================
            // 3. 29.8度连续斜向尖拱石阶甬道（X = -89.60 .. -70.62，净宽5.00m：Z = -3.00 .. +2.00）
            // 相邻段严格按精确x0..x1无缝拼接（取消原先导致内壁闪烁的±0.08m重叠外扩！）
            // =========================================================================
            const int tunnelSegs = 14;
            const float tunnelEndX = -70.62f;

            void EvalTunnelProfile(float tx, out float floorY, out float springY, out float archRise)
            {
                float stairT = Mathf.Clamp01((tx - (-89.60f)) / 17.00f);
                floorY = Mathf.Lerp(-9.00f, 0.84f, stairT);
                springY = Mathf.Min(3.65f, floorY + 4.05f);
                archRise = Mathf.Lerp(2.10f, 2.12f, stairT);
            }

            for (int s = 0; s < tunnelSegs; s++)
            {
                float x0 = Mathf.Lerp(tunnelStartX, tunnelEndX, s / (float)tunnelSegs);
                float x1 = Mathf.Lerp(tunnelStartX, tunnelEndX, (s + 1) / (float)tunnelSegs);
                EvalTunnelProfile(x0, out float f0, out float sp0, out float ar0);
                EvalTunnelProfile(x1, out float f1, out float sp1, out float ar1);

                float yBot = Mathf.Min(f0, f1) - 2.60f;
                float yWallTop = Mathf.Max(sp0, sp1) + 0.16f;
                float segMidX = (x0 + x1) * 0.5f;
                float segShellThick = Mathf.Lerp(1.45f, 0.20f, Mathf.Clamp01((segMidX - (-75.20f)) / 4.20f));
                float segWallThick = Mathf.Lerp(1.50f, 0.36f, Mathf.Clamp01((segMidX - (-75.20f)) / 4.20f));

                // 阶梯下方实心石基托底（顶面低于第st级石阶底面stepBotY，零共面）
                AddSolidBox(x0, x1, yBot, Mathf.Min(f0, f1) - 0.56f, zCenter - (tunnelHalfW + segWallThick), zCenter + (tunnelHalfW + segWallThick));
                // 左右两侧连续实心石壁（严格按[x0, x1]首尾相接，零Z=±2.50共面重叠！）
                AddSolidBox(x0, x1, yBot, yWallTop, zCenter + tunnelHalfW, zCenter + tunnelHalfW + segWallThick);
                AddSolidBox(x0, x1, yBot, yWallTop, zCenter - tunnelHalfW - segWallThick, zCenter - tunnelHalfW);
                // 连续斜向哥特尖拱筒顶
                AddPointedVaultSegment(x0, sp0, ar0, x1, sp1, ar1, tunnelHalfW, segShellThick, false, s == tunnelSegs - 1);
            }

            // 3b. 一体雕刻的34级整石台阶（X=-89.60..-72.60，自-8.96m匀速抬升至+0.85m，Z侧微退2mm杜绝与甬道侧壁共面）
            const int monolithicStepCount = 34;
            const float stepStartX = -89.60f;
            const float stepEndX = -72.60f;
            float treadDepth = (stepEndX - stepStartX) / monolithicStepCount;
            for (int st = 0; st < monolithicStepCount; st++)
            {
                float sx0 = stepStartX + st * treadDepth;
                float sx1 = (st == monolithicStepCount - 1) ? stepEndX : (sx0 + treadDepth);
                float treadTopY = Mathf.Lerp(hallFloorY, 0.85f, (st + 1f) / monolithicStepCount);
                float prevTopY = Mathf.Lerp(hallFloorY, 0.85f, st / (float)monolithicStepCount);
                float stepBotY = prevTopY - 0.58f;
                AddSolidBox(sx0, sx1, stepBotY, treadTopY, zCenter - tunnelHalfW + 0.004f, zCenter + tunnelHalfW - 0.004f);
            }

            // 3c. 甬道内部每隔3.80m设置一道高处悬挑牛腿托座与尖拱石券肋（内凸18cm，绝不与侧墙共面）
            float[] tunnelRibXs = { -86.2f, -82.4f, -78.6f, -74.8f };
            for (int tr = 0; tr < tunnelRibXs.Length; tr++)
            {
                float rx = tunnelRibXs[tr];
                EvalTunnelProfile(rx - 0.22f, out float rf0, out float rsp0, out float rar0);
                EvalTunnelProfile(rx + 0.22f, out float rf1, out float rsp1, out float rar1);
                float corbelBaseY = Mathf.Max(rf0, rf1) + 1.65f;
                float springTopY = Mathf.Max(rsp0, rsp1) + 0.08f;
                if (corbelBaseY < springTopY - 0.35f)
                {
                    AddSolidBox(rx - 0.20f, rx + 0.20f, corbelBaseY - 0.24f, corbelBaseY, zCenter + tunnelHalfW - 0.14f, zCenter + tunnelHalfW + 0.08f);
                    AddSolidBox(rx - 0.20f, rx + 0.20f, corbelBaseY - 0.24f, corbelBaseY, zCenter - tunnelHalfW - 0.08f, zCenter - tunnelHalfW + 0.14f);
                    AddSolidBox(rx - 0.24f, rx + 0.24f, corbelBaseY, springTopY, zCenter + tunnelHalfW - 0.22f, zCenter + tunnelHalfW + 0.10f);
                    AddSolidBox(rx - 0.24f, rx + 0.24f, corbelBaseY, springTopY, zCenter - tunnelHalfW - 0.10f, zCenter - tunnelHalfW + 0.22f);
                }
                AddPointedVaultSegment(rx - 0.22f, rsp0, rar0 - 0.18f, rx + 0.22f, rsp1, rar1 - 0.18f, tunnelHalfW - 0.18f, 0.26f, true, true);
            }

            // 墓门门槛延伸实心石台（X=-72.60..-69.20，与第34级台阶sx1=-72.60首尾相接，内侧密封圈Z从±2.52m外起算，绝不与Z=±2.50m侧壁共面！）
            AddSolidBox(-72.60f, -69.20f, -1.80f, 0.845f, zCenter - 3.15f, zCenter + 3.15f);
            AddSolidBox(-71.15f, -70.65f, 0.845f, 5.86f, zCenter + 2.52f, zCenter + 2.86f);
            AddSolidBox(-71.15f, -70.65f, 0.845f, 5.86f, zCenter - 2.86f, zCenter - 2.52f);
            AddSolidBox(-71.15f, -70.65f, 5.80f, 5.95f, zCenter - 2.86f, zCenter + 2.86f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisWall, 0);
            mesh.SetTriangles(trisSlab, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            Material brickMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/M_BrickWall_01a.mat");
            Material wallMat = brickMat != null ? GetSanitizedNonMetallicStoneMaterial(brickMat) : GetOrCreateGothicAshlarStoneMaterial();
            mr.sharedMaterials = new[]
            {
                wallMat,
                GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false)
            };
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            return rootGo;
        }

        /// <summary>
        /// 构建山巅圆广场精修版B1专用的抬高1.75m一体式石棺祭祀副台网格（含厚重条石挡土基座、前缘挑檐压顶线脚、中央5.6m宽七级石阶与双阶梯望柱墩、以及中央两级雕花石棺祭坛阶座，100%闭合零重叠）。
        /// </summary>
        private static GameObject CreateRaisedGothicSanctuaryTerraceB1(
            Transform parent,
            string objName,
            Vector3 frontCenterAtPlazaLevel,
            Vector3 frontOutNormalXZ,
            float terraceWidth = 26.0f,
            float terraceDepth = 10.2f,
            float riseHeight = 1.75f)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitSanctuaryTerraceB1";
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
            const float uvScale = 0.24f;

            void AddBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Vector3 b0 = new Vector3(x0, y0, z0);
                Vector3 b1 = new Vector3(x1, y0, z0);
                Vector3 b2 = new Vector3(x1, y0, z1);
                Vector3 b3 = new Vector3(x0, y0, z1);
                Vector3 t0 = new Vector3(x0, y1, z0);
                Vector3 t1 = new Vector3(x1, y1, z0);
                Vector3 t2 = new Vector3(x1, y1, z1);
                Vector3 t3 = new Vector3(x0, y1, z1);
                float dx = (x1 - x0) * uvScale;
                float dy = (y1 - y0) * uvScale;
                float dz = (z1 - z0) * uvScale;

                AppendSolidQuad(verts, norms, uvs, tris, b1, b0, t0, t1, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b3, b2, t2, t3, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b0, b3, t3, t0, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b2, b1, t1, t2, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, t0, t3, t2, t1, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
                AppendSolidQuad(verts, norms, uvs, tris, b1, b2, b3, b0, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
            }

            float hw = terraceWidth * 0.5f;
            const float sinkY = -3.20f;
            const float stairHalfW = 2.80f;
            const float stairRun = 3.15f;
            const int stepCount = 7;

            // 1. 副台实心石砌主台体（本地+Z朝向圆广场，Z=-terraceDepth..0 为台面，向后深入岩壁1.5m）
            AddBox(-hw, hw, sinkY, riseHeight, -terraceDepth - 1.5f, 0f);
            // 前缘左右两翼挑檐压顶线脚与中部弦线
            AddBox(-hw - 0.14f, -stairHalfW - 0.02f, riseHeight - 0.20f, riseHeight + 0.04f, -0.45f, 0.16f);
            AddBox(stairHalfW + 0.02f, hw + 0.14f, riseHeight - 0.20f, riseHeight + 0.04f, -0.45f, 0.16f);
            AddBox(-hw - 0.08f, -stairHalfW - 0.02f, 0.72f, 0.90f, -0.20f, 0.10f);
            AddBox(stairHalfW + 0.02f, hw + 0.08f, 0.72f, 0.90f, -0.20f, 0.10f);

            // 2. 中央7级宽风化石阶（Z=0..+stairRun，每级严格首尾相接无重叠）与两侧阶梯厚石护帮墩
            for (int s = 0; s < stepCount; s++)
            {
                float z0 = s * (stairRun / stepCount);
                float z1 = (s + 1) * (stairRun / stepCount);
                float yTop = Mathf.Lerp(riseHeight, riseHeight / stepCount, s / (float)(stepCount - 1));
                AddBox(-stairHalfW, stairHalfW, -0.60f, yTop, z0, z1);
            }
            AddBox(-stairHalfW - 0.72f, -stairHalfW, -0.60f, riseHeight + 0.52f, -0.55f, 0.85f);
            AddBox(stairHalfW, stairHalfW + 0.72f, -0.60f, riseHeight + 0.52f, -0.55f, 0.85f);
            AddBox(-stairHalfW - 0.68f, -stairHalfW, -0.60f, 1.05f, 0.85f, stairRun + 0.28f);
            AddBox(stairHalfW, stairHalfW + 0.68f, -0.60f, 1.05f, 0.85f, stairRun + 0.28f);

            // 3. 副台正中央两级雕花石棺祭坛阶座（承托主骑士石棺，高出副台+0.42m）
            AddBox(-2.95f, 2.95f, riseHeight, riseHeight + 0.21f, -6.95f, -3.15f);
            AddBox(-2.45f, 2.45f, riseHeight + 0.21f, riseHeight + 0.42f, -6.55f, -3.55f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Quaternion rot = Quaternion.LookRotation(new Vector3(frontOutNormalXZ.x, 0f, frontOutNormalXZ.z).normalized, Vector3.up);
            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = frontCenterAtPlazaLevel;
            rootGo.transform.rotation = rot;

            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateWetDarkSlateFloorMaterial();
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            // 中央石阶平顺行走斜坡碰撞体
            var ramp = new GameObject("祭祀台石阶平顺斜坡碰撞体");
            ramp.transform.SetParent(rootGo.transform, false);
            float diag = Mathf.Sqrt(stairRun * stairRun + riseHeight * riseHeight);
            ramp.transform.localPosition = new Vector3(0f, riseHeight * 0.5f - 0.04f, stairRun * 0.5f);
            ramp.transform.localRotation = Quaternion.Euler(Mathf.Atan2(riseHeight, stairRun) * Mathf.Rad2Deg, 0f, 0f);
            var bc = ramp.AddComponent<BoxCollider>();
            bc.size = new Vector3(stairHalfW * 2f, 0.14f, diag + 0.25f);

            return rootGo;
        }

        /// <summary>
        /// 按视角3唯一标准构建石像战斗场地的一体式深冷灰湿石板地面、直径13.6m双圈下沉同心石环圆台、后方+0.56m宝箱石台及紧贴右十字架外侧的7级窄石阶与枯树岩台，彻底消除草地与黄泥露底。
        /// </summary>
        private static GameObject CreateSunkenDoubleRingArenaFloor(
            Transform parent,
            string objName,
            Vector3 arenaCenterWorld,
            Vector3 fwdToChestXZ,
            Vector3 leftAbyssXZ)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_GolemDoubleRingArena_V3Std";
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
            const float uvScale = 0.25f;

            // 本地坐标系：+Z = fwdToChestXZ（朝向后方宝箱台），-X = leftAbyssXZ（注意：LookRotation(fwd, up)下，local +X = Cross(up, fwd) = -leftAbyssXZ 即朝向右侧三盲龛岩壁，local -X = 朝向左侧悬崖！）
            void AddBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Vector3 b0 = new Vector3(x0, y0, z0);
                Vector3 b1 = new Vector3(x1, y0, z0);
                Vector3 b2 = new Vector3(x1, y0, z1);
                Vector3 b3 = new Vector3(x0, y0, z1);
                Vector3 t0 = new Vector3(x0, y1, z0);
                Vector3 t1 = new Vector3(x1, y1, z0);
                Vector3 t2 = new Vector3(x1, y1, z1);
                Vector3 t3 = new Vector3(x0, y1, z1);
                float dx = (x1 - x0) * uvScale;
                float dy = (y1 - y0) * uvScale;
                float dz = (z1 - z0) * uvScale;

                AppendSolidQuad(verts, norms, uvs, tris, b1, b0, t0, t1, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b3, b2, t2, t3, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b0, b3, t3, t0, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b2, b1, t1, t2, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, t0, t3, t2, t1, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
                AppendSolidQuad(verts, norms, uvs, tris, b1, b2, b3, b0, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
            }

            // 1. 半圆形临渊外坪与右侧贴崖石坪：采用72段放射环扇精确拼合：
            //    - 内盘 r=0..4.95m：下沉-0.14m战斗内圆盘
            //    - 第一道内凸石圈 r=4.95..5.48m：高程-0.05m
            //    - 环槽 r=5.48..6.22m：高程-0.10m
            //    - 第二道外石圈 r=6.22..6.80m：高程+0.02m
            //    - 外圈不规则半圆石板坪 r=6.80..R_outer(theta)：高程0.00m（彻底封死地面泥草露底！）
            const int segs = 72;
            (float r0, float r1, float yTop)[] rings =
            {
                (0.00f, 4.95f, -0.14f),
                (4.95f, 5.48f, -0.04f),
                (5.48f, 6.22f, -0.10f),
                (6.22f, 6.80f, +0.03f)
            };

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));

                for (int rg = 0; rg < rings.Length; rg++)
                {
                    var spec = rings[rg];
                    float jit = (StrataHash01(i * 19 + rg * 43) - 0.5f) * 0.012f;
                    float yt = spec.yTop + jit;
                    Vector3 p00 = new Vector3(d0.x * spec.r0, yt, d0.y * spec.r0);
                    Vector3 p10 = new Vector3(d1.x * spec.r0, yt, d1.y * spec.r0);
                    Vector3 p11 = new Vector3(d1.x * spec.r1, yt, d1.y * spec.r1);
                    Vector3 p01 = new Vector3(d0.x * spec.r1, yt, d0.y * spec.r1);

                    // 顶面（Unity左手系下 p00->p10->p11->p01 叉积朝向+Y正上方！）
                    AppendSolidQuad(verts, norms, uvs, tris, p00, p10, p11, p01,
                        new Vector2(p00.x, p00.z) * uvScale, new Vector2(p10.x, p10.z) * uvScale,
                        new Vector2(p11.x, p11.z) * uvScale, new Vector2(p01.x, p01.z) * uvScale);

                    // 环与环之间的垂直石阶立边封口（确保外法线朝向槽内侧可见）
                    if (rg > 0)
                    {
                        float prevY = rings[rg - 1].yTop - 0.06f;
                        Vector3 b0 = new Vector3(d0.x * spec.r0, prevY, d0.y * spec.r0);
                        Vector3 b1 = new Vector3(d1.x * spec.r0, prevY, d1.y * spec.r0);
                        if (yt > prevY)
                        {
                            AppendSolidQuad(verts, norms, uvs, tris, b0, b1, p10, p00,
                                Vector2.zero, new Vector2(0.4f, 0f), new Vector2(0.4f, 0.1f), new Vector2(0f, 0.1f));
                        }
                    }
                    if (rg < rings.Length - 1 && spec.yTop > rings[rg + 1].yTop)
                    {
                        float nextY = rings[rg + 1].yTop - 0.06f;
                        Vector3 b0 = new Vector3(d0.x * spec.r1, nextY, d0.y * spec.r1);
                        Vector3 b1 = new Vector3(d1.x * spec.r1, nextY, d1.y * spec.r1);
                        AppendSolidQuad(verts, norms, uvs, tris, b1, b0, p01, p11,
                            Vector2.zero, new Vector2(0.4f, 0f), new Vector2(0.4f, 0.1f), new Vector2(0f, 0.1f));
                    }
                }

                // 外圈半圆形悬崖石坪（local -X 为左悬崖 r≈9.9m，local +X 为右侧岩壁伸入8.4m，local ±Z 延伸至±11.5m，彻底遮蔽边缘浅灰地形裙边）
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

                float ro0 = EvalOuterRadius(a0);
                float ro1 = EvalOuterRadius(a1);
                Vector3 q00 = new Vector3(d0.x * 6.78f, 0.0f, d0.y * 6.78f);
                Vector3 q10 = new Vector3(d1.x * 6.78f, 0.0f, d1.y * 6.78f);
                Vector3 q11 = new Vector3(d1.x * ro1, 0.0f, d1.y * ro1);
                Vector3 q01 = new Vector3(d0.x * ro0, 0.0f, d0.y * ro0);
                AppendSolidQuad(verts, norms, uvs, tris, q00, q10, q11, q01,
                    new Vector2(q00.x, q00.z) * uvScale, new Vector2(q10.x, q10.z) * uvScale,
                    new Vector2(q11.x, q11.z) * uvScale, new Vector2(q01.x, q01.z) * uvScale);

                // 外崖唇厚1.85m下垂石裙封边（外法线朝向悬崖外侧）
                const float skirtBotY = -2.20f;
                Vector3 s0 = new Vector3(q01.x, skirtBotY, q01.z);
                Vector3 s1 = new Vector3(q11.x, skirtBotY, q11.z);
                AppendSolidQuad(verts, norms, uvs, tris, s1, s0, q01, q11,
                    new Vector2((i + 1) * 0.35f, skirtBotY * uvScale), new Vector2(i * 0.35f, skirtBotY * uvScale),
                    new Vector2(i * 0.35f, 0f), new Vector2((i + 1) * 0.35f, 0f));
            }

            // 2. 视角3前景核心：后方偏左（local X=-4.85..+1.15, Z=+8.15..+11.65）抬高+0.56m的矩形宝箱石台、前侧3级宽石阶与0.68m高平顶雕花宝箱石基座（取代2.5m尖顶墓龛！）
            AddBox(-4.85f, 1.15f, -2.20f, 0.56f, 8.15f, 11.65f);
            AddBox(-5.00f, 1.30f, 0.42f, 0.58f, 8.05f, 11.75f); // 台口石挑檐
            // 平顶矩形宝箱承托石座（local X=-2.85..-0.85, Z=+8.85..+10.05, 顶高+1.24m，1:1对应图3右下角矩形平顶石台座！）
            AddBox(-2.96f, -0.74f, 0.56f, 0.72f, 8.74f, 10.16f);
            AddBox(-2.82f, -0.88f, 0.72f, 1.14f, 8.86f, 10.04f);
            AddBox(-2.94f, -0.76f, 1.14f, 1.26f, 8.76f, 10.14f);
            for (int ds = 0; ds < 3; ds++)
            {
                float z0 = 7.10f + ds * 0.35f;
                float z1 = 7.10f + (ds + 1) * 0.35f;
                float yt = (ds + 1) * (0.56f / 3f) - 0.01f;
                AddBox(-4.55f, 0.95f, -0.50f, yt, z0, z1);
            }

            // 3. 视角3标志性细节：紧贴右侧十字架靠岩壁一侧（local X=+1.20..+3.15, Z=+7.25..+10.85）的7级窄石阶，通向+2.15m枯树岩阶台！
            const int narrowSteps = 7;
            for (int ns = 0; ns < narrowSteps; ns++)
            {
                float z0 = 7.25f + ns * 0.50f;
                float z1 = 7.25f + (ns + 1) * 0.50f;
                float yt = (ns + 1) * (2.15f / narrowSteps);
                AddBox(1.20f, 3.18f, -1.20f, yt, z0, z1);
            }
            // 窄石阶顶部的承树风化石岩台（local X=-1.2..+4.2, Z=+10.75..+13.8, Y=+2.15m）
            AddBox(-0.85f, 4.35f, -2.20f, 2.15f, 10.75f, 13.85f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            Quaternion rot = Quaternion.LookRotation(new Vector3(fwdToChestXZ.x, 0f, fwdToChestXZ.z).normalized, Vector3.up);
            var rootGo = new GameObject(objName);
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = arenaCenterWorld;
            rootGo.transform.rotation = rot;

            var mf = rootGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = rootGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateWetDarkSlateFloorMaterial();
            var mc = rootGo.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            return rootGo;
        }

        /// <summary>
        /// 构建比例精准的16棱凹槽古典石柱或倾倒断柱残段网格（直径约0.64m，可选方形柱础与柱头线脚，彻底避免第三方柱头预制体按高度缩放时横向膨胀变形）。
        /// </summary>
        private static GameObject CreateCarvedStoneColumnSegment(
            Transform parent,
            string objName,
            string assetKey,
            Vector3 bottomOrCenterPos,
            Quaternion rotation,
            float shaftLength,
            float shaftRadius = 0.31f,
            bool hasBaseAndCapital = true)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            string meshPath = GeneratedMeshDir + "/CoA_Col_" + assetKey + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CoA_Col_" + assetKey };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float uvScale = 0.35f;

            void AddBox(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                Vector3 b0 = new Vector3(x0, y0, z0);
                Vector3 b1 = new Vector3(x1, y0, z0);
                Vector3 b2 = new Vector3(x1, y0, z1);
                Vector3 b3 = new Vector3(x0, y0, z1);
                Vector3 t0 = new Vector3(x0, y1, z0);
                Vector3 t1 = new Vector3(x1, y1, z0);
                Vector3 t2 = new Vector3(x1, y1, z1);
                Vector3 t3 = new Vector3(x0, y1, z1);
                float dx = (x1 - x0) * uvScale;
                float dy = (y1 - y0) * uvScale;
                float dz = (z1 - z0) * uvScale;

                AppendSolidQuad(verts, norms, uvs, tris, b1, b0, t0, t1, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b3, b2, t2, t3, Vector2.zero, new Vector2(dx, 0f), new Vector2(dx, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b0, b3, t3, t0, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, b2, b1, t1, t2, Vector2.zero, new Vector2(dz, 0f), new Vector2(dz, dy), new Vector2(0f, dy));
                AppendSolidQuad(verts, norms, uvs, tris, t0, t3, t2, t1, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
                AppendSolidQuad(verts, norms, uvs, tris, b1, b2, b3, b0, Vector2.zero, new Vector2(0f, dz), new Vector2(dx, dz), new Vector2(dx, 0f));
            }

            float y0 = hasBaseAndCapital ? 0.42f : 0f;
            float y1 = hasBaseAndCapital ? (shaftLength - 0.36f) : shaftLength;
            if (hasBaseAndCapital)
            {
                float bw = shaftRadius * 1.62f;
                float mw = shaftRadius * 1.32f;
                AddBox(-bw, bw, -0.08f, 0.24f, -bw, bw);
                AddBox(-mw, mw, 0.24f, 0.44f, -mw, mw);
                AddBox(-mw, mw, y1 - 0.02f, y1 + 0.16f, -mw, mw);
                AddBox(-bw * 1.05f, bw * 1.05f, y1 + 0.16f, shaftLength, -bw * 1.05f, bw * 1.05f);
            }

            const int sides = 16;
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                float rTop = hasBaseAndCapital ? shaftRadius * 0.90f : shaftRadius * (0.94f + 0.06f * Mathf.Sin(s * 2.3f));
                Vector3 bA = new Vector3(Mathf.Cos(a0) * shaftRadius, y0, Mathf.Sin(a0) * shaftRadius);
                Vector3 bB = new Vector3(Mathf.Cos(a1) * shaftRadius, y0, Mathf.Sin(a1) * shaftRadius);
                Vector3 tB = new Vector3(Mathf.Cos(a1) * rTop, y1, Mathf.Sin(a1) * rTop);
                Vector3 tA = new Vector3(Mathf.Cos(a0) * rTop, y1, Mathf.Sin(a0) * rTop);
                AppendSolidQuad(verts, norms, uvs, tris, bB, bA, tA, tB,
                    new Vector2((s + 1f) / sides * 2f, 0f), new Vector2(s / (float)sides * 2f, 0f),
                    new Vector2(s / (float)sides * 2f, (y1 - y0) * uvScale), new Vector2((s + 1f) / sides * 2f, (y1 - y0) * uvScale));

                if (!hasBaseAndCapital)
                {
                    AppendSolidTri(verts, norms, uvs, tris, new Vector3(0f, y1, 0f), tB, tA, Vector2.zero, new Vector2(0.2f, 0f), new Vector2(0f, 0.2f));
                    AppendSolidTri(verts, norms, uvs, tris, new Vector3(0f, y0, 0f), bA, bB, Vector2.zero, new Vector2(0f, 0.2f), new Vector2(0.2f, 0f));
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
            go.transform.position = bottomOrCenterPos;
            go.transform.rotation = rotation;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material brickMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Materials/M_BrickWall_01a.mat");
            mr.sharedMaterial = brickMat != null ? GetSanitizedNonMetallicStoneMaterial(brickMat) : GetOrCreateWetDarkSlateFloorMaterial();
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }
    }
}
