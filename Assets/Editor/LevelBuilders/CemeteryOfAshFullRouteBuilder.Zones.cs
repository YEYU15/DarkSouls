using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using DarkSouls.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责《灰烬墓地》六大区块场景构件1:1拼装、全场景幕布遮挡关闭、ACES冷灰后处理质感对齐、岩石与建筑防穿模消解、平直C形悬崖路与山巅同心圆广场北教堂复用的分部实现。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>GothicExterior预制体根目录。</summary>
        private const string GE = "Assets/ThirdParty/MeshingunStudio/GothicExterior/Art/Prefabs/";

        /// <summary>Dark Fantasy Environment模块化预制体根目录。</summary>
        private const string DFE = "Assets/ThirdParty/Dark Fantasy Environment/Prefabs/";

        /// <summary>PBR Graveyard墓园预制体根目录。</summary>
        private const string GY = "Assets/ThirdParty/NatureManufacture Assets/PBR Graveyard/";

        /// <summary>Foliage Trial冷杉植被预制体根目录。</summary>
        private const string FT = "Assets/ThirdParty/NatureManufacture Assets/Foliage Trial/";

        /// <summary>场景专用的全局后处理VolumeProfile资产路径。</summary>
        private const string GlobalVolumeProfilePath = "Assets/Art/Environment/Cemetery_Of_Ash/CoA_GlobalVolumeProfile.asset";

        /// <summary>自动触发场景重构的版本标记内容，脚本重编译后若版本未执行过则自动重建一次目标场景。</summary>
        private const string AutoBuildVersionStamp = "coa_1to1_2026_12_08_v161";

        /// <summary>场景地面净空、穿模消解与材质完整性巡检报告路径。</summary>
        private static readonly string AuditReportPath = Path.Combine(Directory.GetCurrentDirectory(), "Docs", "场景验收", "Cemetery_Of_Ash", "自动巡检记录.md");

        /// <summary>在Unity编辑器完成脚本与着色器导入后检查版本标记，若当前处于非运行模式且尚未应用本版1:1重构，则自动执行一次完整场景重建与保存。</summary>
        [InitializeOnLoadMethod]
        private static void TriggerOneShotAutoRebuildAfterCompile()
        {
            string stampFile = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_AutoBuildStamp.txt");
            if (File.Exists(stampFile) && File.ReadAllText(stampFile).Trim() == AutoBuildVersionStamp)
            {
                return;
            }
            EditorApplication.update -= TryExecutePendingAutoRebuild;
            EditorApplication.update += TryExecutePendingAutoRebuild;
        }

        /// <summary>延迟等待Unity完成着色器与资源刷新后执行一次Cemetery_Of_Ash场景自动重构。</summary>
        private static void TryExecutePendingAutoRebuild()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EditorApplication.update -= TryExecutePendingAutoRebuild;
            string stampFile = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_AutoBuildStamp.txt");
            if (File.Exists(stampFile) && File.ReadAllText(stampFile).Trim() == AutoBuildVersionStamp)
            {
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            Scene active = SceneManager.GetActiveScene();
            if (active.path == TargetScenePath)
            {
                BuildFullSceneFromMenu();
            }
        }

        /// <summary>菜单入口：在Cemetery_Of_Ash.unity中按6张概念图近远景1:1重构地形、建筑、山石、光影质感并执行防穿模消解与路线巡检。</summary>
        [MenuItem("Tools/Scenes/Build Cemetery Of Ash Full Route")]
        public static void BuildFullSceneFromMenu()
        {
            PrefabCache.Clear();
            NonMetallicStoneCache.Clear();
            s_AshCliffLimestoneMat = null;
            s_WetGorgeStrataMat = null;
            s_TriplanarTerrainMat = null;
            s_PhotoRock1MossMat = null;
            s_PhotoRock2MossMat = null;
            s_SculptedCliffMat = null;
            s_ShallowWaterMat = null;
            s_WetDarkSlateFloorMat = null;
            s_WeatheredRuinAshlarMat = null;
            s_WeatheredRuinCarvedTrimMat = null;
            ElevationWeatheredMatCache.Clear();
            s_DarkWroughtIronGrateMat = null;
            ResetRefinedZoneMaterialCaches();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TargetScenePath)
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            string[] obsoleteRoots =
            {
                GeneratedRootName,
                "墓园中轴石道_圆院与双层小礼拜堂",
                "外围群山与台地边缘混交密林",
                "出生悬崖石坛与西南石像战斗山谷",
                "关卡敌人与Boss配置"
            };
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (string obs in obsoleteRoots)
                {
                    if (root.name == obs)
                    {
                        UnityEngine.Object.DestroyImmediate(root);
                        break;
                    }
                }
            }

            DisableSceneViewCurtainsAndOverlays(scene);
            EnsureAndPlaceReusedNorthCathedral(scene);
            BuildOrUpdateMainTerrain(scene);

            var masterRoot = new GameObject(GeneratedRootName);
            SceneManager.MoveGameObjectToScene(masterRoot, scene);

            var enemyRoot = new GameObject("关卡敌人与Boss配置");
            SceneManager.MoveGameObjectToScene(enemyRoot, scene);

            var fxGroup = CreateChildGroup(masterRoot.transform, "天光云海与后处理雾效系统");
            var cliffGroup = CreateChildGroup(masterRoot.transform, "全图整块三维闭合层岩山崖群");
            var block1Group = CreateChildGroup(masterRoot.transform, "区块一_地下石棺室与西侧出生石台");
            var block2Group = CreateChildGroup(masterRoot.transform, "区块二_中央哥特废墟谷地与三岔口");
            var block3Group = CreateChildGroup(masterRoot.transform, "区块三_双壁S形山道与外石内土石像崖台");
            var block4Group = CreateChildGroup(masterRoot.transform, "区块四_幽暗窄峡谷与平直C形悬崖路");
            var block5Group = CreateChildGroup(masterRoot.transform, "区块五与六_山巅同心圆广场与北教堂首领");
            var forestGroup = CreateChildGroup(masterRoot.transform, "四周高山与对岸绝壁北方冷杉林");

            ConfigureAtmosphereSkyboxAndPostProcessing(scene, fxGroup);
            Transform rockGroup = BuildAllSculptedRockCliffs(cliffGroup);
            BuildBlock1DeepCryptAndPatio(scene, block1Group);
            BuildRefinedBlock2TwoTierCentralValley(block2Group);
            BuildRefinedBlock3GolemArena(block3Group, rockGroup, enemyRoot.transform);
            BuildRefinedBlock4CCurveCliffRoad(block4Group, rockGroup);
            BuildRefinedBlock5SummitPlazaAndTwoTierSanctuary(block5Group, rockGroup, enemyRoot.transform);
            PopulateEnclosingMountainForests(forestGroup);

            int resolvedIntersections = ResolveRockArchitectureIntersections(scene, rockGroup, block2Group);

            NormalizeSceneWalkabilityFogAndEnemyTargets(scene);
            AssignGroundLayerToStaticEnvironmentColliders(scene);
            Physics.SyncTransforms();
            SnapArenaBossesOntoSmoothedGround(scene);
            Physics.SyncTransforms();
            RebuildSceneNavMesh(scene);
            RunAutomatedRouteAudit(scene, resolvedIntersections);
            CaptureSixConceptCheckViews(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string stampFile = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_AutoBuildStamp.txt");
            File.WriteAllText(stampFile, AutoBuildVersionStamp, Encoding.UTF8);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已完成《灰烬墓地》6张概念图近远景1:1重构（自动消解穿模岩石 {resolvedIntersections} 处）: {TargetScenePath}");
        }

        /// <summary>在指定父节点下创建归类用的空子节点。</summary>
        private static Transform CreateChildGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>
        /// 关闭编辑模式下横亘于Z=0平面遮挡半张地图的UI黑色幕布（SaveGameManager.menu与打开的UI面板），并在SceneView中隐藏所有Overlay画布；
        /// 运行模式下SaveGameManager.Awake仍会自动按存档逻辑启用菜单，不影响任何正式界面流程。
        /// </summary>
        private static void DisableSceneViewCurtainsAndOverlays(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (SaveGameManager saveMgr in root.GetComponentsInChildren<SaveGameManager>(true))
                {
                    if (saveMgr != null && saveMgr.menu != null && saveMgr.menu.activeSelf)
                    {
                        saveMgr.menu.SetActive(false);
                        EditorUtility.SetDirty(saveMgr.menu);
                    }
                }

                foreach (InventoryManager invMgr in root.GetComponentsInChildren<InventoryManager>(true))
                {
                    if (invMgr != null && invMgr.panelUI != null && invMgr.panelUI.gameObject.activeSelf)
                    {
                        invMgr.panelUI.gameObject.SetActive(false);
                        EditorUtility.SetDirty(invMgr.panelUI.gameObject);
                    }
                    if (invMgr != null && invMgr.mainMenuUI != null && invMgr.mainMenuUI.gameObject.activeSelf)
                    {
                        invMgr.mainMenuUI.gameObject.SetActive(false);
                        EditorUtility.SetDirty(invMgr.mainMenuUI.gameObject);
                    }
                }

                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        SceneVisibilityManager.instance.Hide(canvas.gameObject, true);
                    }
                }
            }
        }

        /// <summary>配置《黑暗之魂3》风格的苍白银灰多云天空、高对比冷调侧逆天光、ACES色调映射后处理Volume与深渊自然云海高度雾。</summary>
        private static void ConfigureAtmosphereSkyboxAndPostProcessing(Scene scene, Transform fxParent)
        {
            Light sun = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Sun")
                {
                    sun = root.GetComponent<Light>();
                    break;
                }
            }
            if (sun == null)
            {
                var sunGo = new GameObject("Sun");
                SceneManager.MoveGameObjectToScene(sunGo, scene);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // 匹配概念图2的西南偏南高斜侧光：清晰照亮中央北侧立体断层岩壁与哥特残垣立面，并在每道水平挑台与竖向岩沟内投下深邃立体阴影！
            sun.transform.rotation = Quaternion.Euler(42f, 22f, 0f);
            sun.color = new Color(0.98f, 0.97f, 0.95f, 1f);
            sun.intensity = 1.72f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.74f;

            RenderSettings.skybox = GetOrCreateOvercastSkyboxMaterial();
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.63f, 0.69f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.49f, 0.54f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.28f, 0.30f, 1f);
            RenderSettings.reflectionIntensity = 0.80f;

            // 关闭Unity原生线性距离雾并清空残留全局雾关键字，仅保留项目自研带太阳前向散射的HeightFogController屏幕空间高度雾
            RenderSettings.fog = false;
            Shader.DisableKeyword("FOG_LINEAR");
            Shader.DisableKeyword("FOG_EXP");
            Shader.DisableKeyword("FOG_EXP2");
            Shader.SetGlobalVector("unity_FogParams", Vector4.zero);

            // 使用全局高度雾同时兼顾三层高度：深渊(-30..-55m)保持浓密云海，地表(0..+3m)远眺狭窄山道呈现柔和薄雾与太阳散射，高空远景保持清晰通透
            GameObject hfPrefab = LoadPrefab("Assets/Prefabs/Rendering/HeightFogController.prefab");
            if (hfPrefab != null)
            {
                GameObject hf = (GameObject)PrefabUtility.InstantiatePrefab(hfPrefab, fxParent);
                hf.name = "深谷云海高度雾控制器";
                hf.transform.position = new Vector3(40f, -24f, 20f);
                var ctrl = hf.GetComponent<HeightFogController>();
                if (ctrl != null)
                {
                    ctrl.enableFog = true;
                    ctrl.fogColor = new Color(0.73f, 0.77f, 0.82f, 1f);
                    // 将高度雾基准面深压至悬崖底部深渊（Y=-34m，衰减4m），彻底清除主岛地表、地下墓室与教堂内的雾气，仅保留万丈深渊底部的云海托底。
                    ctrl.baseDensity = 0.018f;
                    ctrl.falloff = 4.0f;
                    ctrl.groundY = -34.0f;
                    ctrl.maxDistance = 520f;
                    ctrl.sun = sun;
                    ctrl.sunScatteringStrength = 0.05f;
                    EditorUtility.SetDirty(ctrl);
                }
            }

            CreateOrUpdateGlobalPostProcessingVolume(scene, fxParent);
            BuildDynamicAbyssCloudSeaAndFloatingAsh(fxParent);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.sceneViewState.showFog = true;
                SceneView.lastActiveSceneView.sceneViewState.showImageEffects = true;
                SceneView.lastActiveSceneView.sceneViewState.showSkybox = true;
            }

            DynamicGI.UpdateEnvironment();
        }

        /// <summary>创建或更新《灰烬墓地》专用的URP全局后处理配置（ACES电影级色调映射、冷灰低饱和高对比调色、柔和辉光与暗角），并开启主相机后处理开关。</summary>
        private static void CreateOrUpdateGlobalPostProcessingVolume(Scene scene, Transform fxParent)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GlobalVolumeProfilePath));
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GlobalVolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, GlobalVolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out ColorAdjustments colorAdj))
            {
                colorAdj = profile.Add<ColorAdjustments>(true);
            }
            colorAdj.active = true;
            colorAdj.postExposure.Override(0.34f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(-14f);
            colorAdj.colorFilter.Override(new Color(0.96f, 0.98f, 1.02f, 1f));

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.42f);

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("灰烬墓地_全局冷灰电影质感后处理Volume");
            volGo.transform.SetParent(fxParent, false);
            var volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.sharedProfile = profile;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                {
                    var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (camData == null)
                    {
                        camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                    }
                    camData.renderPostProcessing = true;
                    EditorUtility.SetDirty(camData);
                }
            }
        }

        /// <summary>沿指定起止坐标与搜索法线方向采样真实地形断崖边缘，使下垂绝壁岩体严格贴合弯曲地形轮廓而不悬空外突。</summary>
        private static Vector3[] SampleCurvedTerrainBrinkPolyline(
            Vector3 centerXZ,
            Vector3 uAxisXZ,
            Vector3 vAxisXZ,
            float startDeg,
            float endDeg,
            int sampleCount,
            float minRadU,
            float maxRadU,
            float minRadV,
            float maxRadV,
            float thresholdY,
            float footBaseY,
            float inwardTuckMeters)
        {
            var pts = new List<Vector3>(sampleCount + 1);
            for (int i = 0; i <= sampleCount; i++)
            {
                float deg = Mathf.Lerp(startDeg, endDeg, i / (float)sampleCount);
                float rad = deg * Mathf.Deg2Rad;
                float cu = Mathf.Cos(rad);
                float sv = Mathf.Sin(rad);

                float lo = 0f;
                float hi = 1f;
                for (int it = 0; it < 14; it++)
                {
                    float mid = (lo + hi) * 0.5f;
                    float ru = Mathf.Lerp(minRadU, maxRadU, mid);
                    float rv = Mathf.Lerp(minRadV, maxRadV, mid);
                    Vector3 probe = centerXZ + (cu * ru) * uAxisXZ + (sv * rv) * vAxisXZ;
                    if (EvaluateWorldHeight(probe.x, probe.z) >= thresholdY)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                float finalRu = Mathf.Lerp(minRadU, maxRadU, lo);
                float finalRv = Mathf.Lerp(minRadV, maxRadV, lo);
                Vector3 dirOut = (cu * uAxisXZ + sv * vAxisXZ).normalized;
                Vector3 brink = centerXZ + (cu * finalRu) * uAxisXZ + (sv * finalRv) * vAxisXZ - dirOut * inwardTuckMeters;
                pts.Add(new Vector3(brink.x, footBaseY, brink.z));
            }
            return pts.ToArray();
        }

        /// <summary>
        /// 使用0.36m×0.28m高密度六面封闭三维断层岩体（CreateClosedVolumetricCliffMassif）与4K扫描青苔巨石全面包覆全场景近远景高山与高处断崖侧面：
        /// 1. 修复墓门上方山体空缺（新增22m厚门顶封闭山岩帽CoA_Cliff_WestCryptOverPortal并与两侧岩翼无缝咬合）；
        /// 2. 全面覆盖山巅西南弧形松林山肩、北山脊后渊北壁、西山东侧裂谷壁、S形山道西峰外崖与对岸绝壁，消除可见范围内的单调灰地形墙；
        /// 3. 严格贴合弯曲地形唇口收束C形路与中央南崖末端，消除矩形端头突出块。
        /// </summary>
        private static Transform BuildAllSculptedRockCliffs(Transform root)
        {
            Transform rockGrp = CreateChildGroup(root, "全图六面封闭三维断层岩体与接地扫描巨石群");
            Material wetGorgeMat = GetOrCreateWetGorgeStrataMaterial();

            // 1. 概念图1与概念图3：西山墓门南北两翼紧贴门框石翼收口 + 门顶正上方22m纵深全封闭山岩帽（彻底填补图3墓门上方大缺口！）
            // 1. 西山主体层理石壁（1:1完全复制右壁CoA_Cliff_CentralValleyNorth获认可的maxProtrusionMeters=2.95f、顶高29.8m、不裁平自然起伏崖冠参数，统一设于X=-75.4m跨越墓门南北与门顶无缝合拢，彻底消除平顶灰盖板与25m水平切线！）
            CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_WestCryptSouth",
                new[]
                {
                    new Vector3(-75.6f, 1.00f, -50.0f),
                    new Vector3(-75.4f, 1.00f, -32.0f),
                    new Vector3(-75.4f, 0.95f, -16.5f),
                    new Vector3(-75.4f, 0.85f,  -5.80f)
                },
                Vector3.right,
                defaultCrestHeight: 28.85f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 2.35f,
                backingDepthMeters: 12.2f,
                bottomExtendMeters: 68.0f,
                seed: 9201,
                spawnLedgeTreesAndBoulders: false);

            CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_WestCryptNorth",
                new[]
                {
                    new Vector3(-75.4f, 0.85f,  4.80f),
                    new Vector3(-75.4f, 0.55f, 15.5f),
                    new Vector3(-75.4f, 0.20f, 28.2f)
                },
                Vector3.right,
                defaultCrestHeight: 29.15f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 2.35f,
                backingDepthMeters: 12.2f,
                bottomExtendMeters: 68.0f,
                seed: 9202,
                spawnLedgeTreesAndBoulders: false);

            // 地下石棺墓室与斜拱阶梯外围三面万丈高模雕刻山体托底：将控制包络线整体外扩至Z=-22.5..+21.5、X=-121.0，使内收岩核与SM_cliff模块距地下墓室及阶梯外壁留出4m以上绝对安全缓冲，100%根除任何山岩穿入墓室或楼梯间！
            BuildSculptedAbyssDropCliffRim(
                rockGrp,
                "CoA_Cliff_WestCryptUndergroundAbyss",
                new[]
                {
                    new Vector3(-75.5f, -1.5f, -22.5f),
                    new Vector3(-96.0f, -5.5f, -22.8f),
                    new Vector3(-121.0f, -9.2f, -22.2f),
                    new Vector3(-121.2f, -9.2f, 21.2f),
                    new Vector3(-96.0f, -5.5f, 21.8f),
                    new Vector3(-75.5f, -1.5f, 21.5f)
                },
                Vector3.back,
                stepMeters: 6.2f,
                topClearanceBelowBrink: 0.25f,
                dropDepth: 60.0f,
                seed: 9105);

            // 墓门正上方与两翼无缝嵌合山体（跨越Z=-6.8..+5.8推进至哥特门楣及阶梯残翼背侧，底面通过EvaluateWestCryptTunnelOuterArchLockY严格按通道尖拱外壁曲面裁切卡住：比内部天花板高出0.17m零挡道零穿模，两侧外壁以外自然落地完整包覆圆柱甬道）
            GameObject overPortalCliff = CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_WestCryptOverPortal",
                new[]
                {
                    new Vector3(-71.08f, 0.85f, -6.8f),
                    new Vector3(-71.08f, 0.85f, -0.5f),
                    new Vector3(-71.08f, 0.85f,  5.8f)
                },
                Vector3.right,
                defaultCrestHeight: 28.95f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 0.36f,
                backingDepthMeters: 22.5f,
                bottomExtendMeters: 0.12f,
                seed: 9203,
                spawnLedgeTreesAndBoulders: false,
                clampCrestToDefaultHeight: false,
                customBottomProfileYAtXZ: EvaluateWestCryptTunnelOuterArchLockY,
                customMaxWorldXAtXYZ: EvaluateWestCryptPortalMaxRockX);
            if (overPortalCliff != null)
            {
                float[] capZs = { -6.2f, -2.0f, 2.2f, 6.0f };
                for (int c = 0; c < capZs.Length; c++)
                {
                    float tx = -80.5f - (c % 2) * 3.8f;
                    float ty = EvaluateWorldHeight(tx, capZs[c]);
                    PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", overPortalCliff.transform, new Vector3(tx, ty, capZs[c]), Quaternion.Euler(0f, c * 83f, 0f), Vector3.one * (1.05f + (c % 2) * 0.16f), 0.75f, false);
                }
            }

            // 2. 区域B1北侧深层密封山核（东端自然向南包转衔接窄峡谷北肩，与窄峡谷同材质块状层理无缝合拢！）
            CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_CentralValleyNorth",
                new[]
                {
                    new Vector3(-78.5f, 0.0f, 27.4f),
                    new Vector3(-46.0f, 0.0f, 27.6f),
                    new Vector3(-18.0f, 0.0f, 27.4f),
                    new Vector3(14.8f, 0.0f, 26.2f),
                    new Vector3(15.2f, 0.0f, 16.8f)
                },
                Vector3.back,
                defaultCrestHeight: 30.6f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 2.95f,
                backingDepthMeters: 14.5f,
                bottomExtendMeters: 68.0f,
                seed: 9201,
                spawnLedgeTreesAndBoulders: false);

            // 3. 中央谷地与区域A2下沉2.40m浅水石台地南缘直坠深渊高空断崖：
            // 紧贴EvaluateCentralSouthBrinkZ外唇布置，背深4.2m完全托住内缩后的单层Terrain，彻底根除悬空单层地形薄片！
            var southAbyssPts = new Vector3[28];
            for (int k = 0; k < southAbyssPts.Length; k++)
            {
                float sx = Mathf.Lerp(-71.2f, -8.5f, k / (float)(southAbyssPts.Length - 1));
                float brinkZ = EvaluateCentralSouthBrinkZ(sx);
                float a2RimT = Smoothstep(-58.2f, -54.2f, sx) * Smoothstep(-6.2f, -9.2f, sx);
                float targetRimTopY = Mathf.Lerp(0.65f, -2.58f, a2RimT);
                southAbyssPts[k] = new Vector3(sx, targetRimTopY - 45.0f, brinkZ + Mathf.Lerp(1.85f, 2.95f, a2RimT));
            }
            CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_CentralValleySouthAbyss",
                southAbyssPts,
                Vector3.back,
                defaultCrestHeight: 44.5f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 0.35f,
                backingDepthMeters: 4.25f,
                bottomExtendMeters: 24.0f,
                seed: 9205,
                spawnLedgeTreesAndBoulders: false,
                clampCrestToDefaultHeight: true);

            // 3b. 东南山鼻 -> 西南万丈深渊外崖 -> 石像后山与右侧三盲龛背崖 -> S形山道西壁：
            // 合并为单一360度水密闭合、山顶9列拱起阶梯岩脊实心封顶的块状层理整体大山体（彻底根除图2平板背墙与竖缝、图4山顶薄片与中央大空缺、图5右侧突兀方头断口与崖顶毛领边！）
            Vector3 gCenterRef = new Vector3(-9.5f, -2.20f, -76.5f);
            Quaternion gRotRef = Quaternion.LookRotation(new Vector3(-0.50f, 0f, -0.8660254f), Vector3.up);
            Vector3 GolemLocal(float lx, float ly, float lz) => gCenterRef + gRotRef * new Vector3(lx, ly, lz);

            Vector3 swNorthApex = new Vector3(-1.4f, 0.0f, -9.6f);
            Vector3 swSouthApex = GolemLocal(-9.8f, -1.8f, 15.6f);
            Vector3[] swWestOuterProfile =
            {
                new Vector3( -6.8f, -2.40f,  -11.4f),
                new Vector3( -7.8f, -2.42f,  -16.2f),
                new Vector3( -9.8f, -2.45f,  -22.5f),
                new Vector3(-18.6f, -2.20f,  -30.5f),
                new Vector3(-25.4f, -1.0f,  -40.2f),
                new Vector3(-22.6f, -1.3f,  -51.6f),
                new Vector3(-27.4f, -1.5f,  -60.8f),
                new Vector3(-31.0f, -1.6f,  -66.5f),
                new Vector3(-35.2f, -1.8f,  -73.0f),
                new Vector3(-39.0f, -2.0f,  -80.5f),
                new Vector3(-40.8f, -2.0f,  -87.2f),
                new Vector3(-36.0f, -1.9f,  -93.6f),
                new Vector3(-26.8f, -1.8f,  -96.8f),
                GolemLocal(-14.6f, -1.8f,  17.4f)
            };
            Vector3[] swEastAndGolemProfile =
            {
                new Vector3(  3.9f,  0.00f, -10.4f),
                new Vector3(  4.1f, -0.22f, -14.8f),
                new Vector3(  4.3f, -0.48f, -21.6f),
                new Vector3( -3.9f, -0.78f, -29.8f),
                new Vector3(-10.6f, -1.05f, -39.5f),
                new Vector3( -5.8f, -1.32f, -51.2f),
                new Vector3(-11.5f, -1.58f, -60.0f),
                GolemLocal(12.0f,  0.1f,  -9.2f),
                GolemLocal(12.2f, -0.4f,  -1.5f),
                GolemLocal(12.2f, -0.4f,   7.2f),
                GolemLocal(10.6f, -0.2f,  12.6f),
                GolemLocal( 5.4f,  0.3f,  14.2f),
                GolemLocal(-1.8f,  0.4f,  14.4f),
                GolemLocal(-7.8f,  0.4f,  14.2f)
            };

            GameObject unifiedSwGolemMassif = CreateSolidSpineMountainRidgeMassif(
                rockGrp,
                "CoA_Cliff_UnifiedSouthwestAndGolemMassif",
                swNorthApex,
                swWestOuterProfile,
                swEastAndGolemProfile,
                swSouthApex,
                baseCrestY: 29.2f,
                bottomY: -68.0f,
                seed: 9381);

            Physics.SyncTransforms();
            if (unifiedSwGolemMassif != null)
            {
                // 在实心阶梯山冠中轴布置硬朗棱角岩石露头与接地冷杉林，丰富山顶天际线层次（杜绝任何圆秃台顶或浮空树！）
                (float cx, float cz, Vector3 dims, int cSeed)[] spineRockCrags =
                {
                    ( -1.2f, -15.8f, new Vector3(7.4f, 2.8f, 6.6f), 31201),
                    ( -5.2f, -26.5f, new Vector3(7.8f, 3.1f, 7.2f), 31219),
                    (-14.8f, -38.5f, new Vector3(8.2f, 3.4f, 7.4f), 31237),
                    (-12.2f, -50.8f, new Vector3(8.6f, 3.3f, 7.6f), 31253),
                    (-18.5f, -61.5f, new Vector3(8.0f, 3.2f, 7.0f), 31271),
                    (-26.5f, -75.5f, new Vector3(8.4f, 3.5f, 7.4f), 31289)
                };
                for (int sc = 0; sc < spineRockCrags.Length; sc++)
                {
                    var sp = spineRockCrags[sc];
                    if (Physics.Raycast(new Vector3(sp.cx, 46.0f, sp.cz), Vector3.down, out RaycastHit ch, 24.0f, ~0, QueryTriggerInteraction.Ignore)
                        && ch.point.y >= 27.0f)
                    {
                        CreateAngularFacetedCragBoulder(
                            unifiedSwGolemMassif.transform,
                            $"西南山脊实心山冠棱角岩脊_{sc + 1}",
                            $"SwUnifiedSpineCrag_{sc}",
                            ch.point + Vector3.down * 0.85f,
                            Quaternion.Euler(0f, sc * 37f, 0f),
                            sp.dims,
                            sp.cSeed,
                            allowTopMoss: false);
                    }
                }
                Physics.SyncTransforms();

                (float tx, float tz, float sc)[] crownFirs =
                {
                    ( -1.6f, -14.2f, 1.16f), (  0.2f, -18.5f, 1.24f), ( -2.6f, -22.5f, 1.20f),
                    ( -7.8f, -29.5f, 1.22f), (-13.8f, -36.5f, 1.25f), (-16.2f, -41.5f, 1.22f),
                    (-12.4f, -51.5f, 1.26f), (-17.4f, -60.2f, 1.22f), (-21.5f, -67.0f, 1.24f),
                    (-26.5f, -74.5f, 1.20f), (-31.2f, -83.5f, 1.22f), (-28.5f, -92.5f, 1.24f)
                };
                for (int f = 0; f < crownFirs.Length; f++)
                {
                    Vector3 probe = new Vector3(crownFirs[f].tx, 46.0f, crownFirs[f].tz);
                    if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 24.0f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.point.y >= 27.0f
                        && hit.normal.y >= 0.50f)
                    {
                        PlaceAlignedPrefab(
                            FT + "prefab_Trial_Fir_03_Medium.prefab",
                            unifiedSwGolemMassif.transform,
                            hit.point,
                            Quaternion.Euler(0f, f * 67f, 0f),
                            Vector3.one * crownFirs[f].sc,
                            1.05f,
                            false);
                    }
                }
            }

            // 4. 窄峡谷北壁 -> 东口北山鼻 -> C形贴山悬崖路全线靠山内壁 -> 山巅B1左入口圆角山鼻：
            // 直接贴合C形路真实内侧路缘（leftIn*3.38m）并向北平滑包绕B1左入口山鼻深入uP=+12.5m，全高度立体竖向棱柱折面岩石直抵山顶青苔松林草缘（彻底消除上方裸露平坦Terrain山坡与左右石壁突兀接缝）
            GameObject unifiedNeMassif = BuildOrRefreshUnifiedNortheastGorgeAndCCurveMassif(rockGrp, rebuildMeshAssetsOnly: false);
            Physics.SyncTransforms();
            if (unifiedNeMassif != null)
            {
                // 在C形路上段至B1转角崖顶补齐接地北方冷杉，使青苔松林沿立体石壁冠顶自然连绵过渡
                (float fx, float fz, float fsc)[] cUpperRimFirs =
                {
                    (57.2f, 46.5f, 1.18f),
                    (54.8f, 51.8f, 1.14f),
                    (51.5f, 56.8f, 1.16f),
                    (47.8f, 61.2f, 1.12f),
                    (44.2f, 64.2f, 1.10f)
                };
                for (int cf = 0; cf < cUpperRimFirs.Length; cf++)
                {
                    Vector3 probe = new Vector3(cUpperRimFirs[cf].fx, 32.0f, cUpperRimFirs[cf].fz);
                    if (Physics.Raycast(probe, Vector3.down, out RaycastHit fHit, 24.0f, ~0, QueryTriggerInteraction.Ignore)
                        && fHit.point.y >= 11.5f)
                    {
                        PlaceAlignedPrefab(
                            FT + "prefab_Trial_Fir_03_Medium.prefab",
                            unifiedNeMassif.transform,
                            fHit.point,
                            Quaternion.Euler(0f, cf * 73f + 19f, 0f),
                            Vector3.one * cUpperRimFirs[cf].fsc,
                            0.95f,
                            false);
                    }
                }
            }

            // 5. 窄峡谷南壁 -> 三岔口东南山鼻 -> S形石像山道东壁 -> 南侧深渊外崖：
            // 合并为单一360度水密闭合、11列阶梯岩冠实心封顶的块状层理整体大山体（彻底根除三岔口东南山鼻顶部的悬空三角黑薄片与两壁之间的竖向大空缺！）
            Vector3 seStartApex = new Vector3(60.2f, 0.65f, -7.80f);
            Vector3 seEndApex = new Vector3(54.0f, -1.20f, -61.50f);
            Vector3[] seNorthAndSCanyonWestProfile =
            {
                new Vector3(52.2f,  0.62f,  -4.85f),
                new Vector3(45.2f,  0.50f,  -3.20f),
                new Vector3(36.5f,  0.34f,  -3.35f),
                new Vector3(27.5f,  0.18f,  -3.48f),
                new Vector3(20.4f,  0.06f,  -3.65f),
                new Vector3(17.6f,  0.00f,  -6.15f),
                new Vector3(17.5f, -0.18f, -11.20f),
                new Vector3(18.4f, -0.36f, -17.80f),
                new Vector3(18.6f, -0.48f, -23.60f),
                new Vector3(11.8f, -0.78f, -31.60f),
                new Vector3( 5.4f, -1.05f, -40.20f),
                new Vector3(10.2f, -1.32f, -51.80f),
                new Vector3(14.2f, -1.45f, -59.20f),
                new Vector3(24.5f, -1.35f, -62.60f),
                new Vector3(39.5f, -1.25f, -62.60f)
            };
            Vector3[] seEastChasmBackProfile =
            {
                new Vector3(63.5f, 1.00f, -11.50f),
                new Vector3(65.8f, 1.00f, -15.20f),
                new Vector3(67.5f, 1.00f, -19.00f),
                new Vector3(68.6f, 1.00f, -22.80f),
                new Vector3(69.4f, 1.00f, -26.50f),
                new Vector3(69.8f, 1.00f, -30.20f),
                new Vector3(70.2f, 1.00f, -34.00f),
                new Vector3(70.4f, 1.00f, -37.80f),
                new Vector3(70.2f, 1.00f, -41.50f),
                new Vector3(69.8f, 1.00f, -45.20f),
                new Vector3(69.2f, 1.00f, -48.80f),
                new Vector3(68.4f, 1.00f, -52.20f),
                new Vector3(67.2f, 1.00f, -55.50f),
                new Vector3(64.5f, 1.00f, -58.20f),
                new Vector3(59.8f, 1.00f, -60.20f)
            };
            CreateSolidSpineMountainRidgeMassif(
                rockGrp,
                "CoA_Cliff_UnifiedSoutheastGorgeAndSCanyonMassif",
                seStartApex,
                seNorthAndSCanyonWestProfile,
                seEastChasmBackProfile,
                seEndApex,
                baseCrestY: 33.2f,
                bottomY: -68.0f,
                seed: 9388,
                allSidesCorridorSafe: true);
            Physics.SyncTransforms();

            BuildSculptedMultiTierRockCliffWall(
                rockGrp,
                "CoA_Cliff_SoutheastOuterAbyss",
                new[]
                {
                    new Vector3(17.5f, 20.0f, -63.5f),
                    new Vector3(42.0f, 18.0f, -63.0f),
                    new Vector3(68.5f, 16.5f, -58.5f)
                },
                Vector3.back,
                baseCrestHeight: 14.5f,
                crestVariation: 2.2f,
                pillarStepMeters: 8.2f,
                diagonalRollDeg: 0f,
                backingDepth: 13.0f,
                bottomExtend: 84.0f,
                seed: 9308,
                buildBackingCore: true,
                addToeCrags: false,
                spawnCrownFirs: false);

            // 东南松顶巨峰朝东大裂谷正立面（法线明确朝东Vector3.right，自Y=+37m松林峰顶三级接力包覆至Y=-68m深渊底，彻底消除东渊远景光滑Terrain灰墙！）
            BuildSculptedMultiTierRockCliffWall(
                rockGrp,
                "CoA_Cliff_SoutheastEastChasmFace",
                new[]
                {
                    new Vector3(70.2f, 19.5f, -56.0f),
                    new Vector3(70.5f, 20.5f, -38.0f),
                    new Vector3(68.0f, 20.5f, -21.0f),
                    new Vector3(58.5f, 19.5f, -8.5f)
                },
                Vector3.right,
                baseCrestHeight: 17.5f,
                crestVariation: 2.4f,
                pillarStepMeters: 6.8f,
                diagonalRollDeg: 0f,
                backingDepth: 15.0f,
                bottomExtend: 88.0f,
                seed: 9319,
                buildBackingCore: true,
                addToeCrags: false,
                spawnCrownFirs: false);

            // S形西山外侧已由上方60米连续山体CoA_Cliff_SoutheastBlockingMassif全线贯通包覆（移除旧分段CoA_Cliff_SCanyonWestOuterAbyss，彻底杜绝图3右侧外露灰盖板！）
            PopulateValleySculptedCliffButtresses(rockGrp);

            BuildSculptedMultiTierRockCliffWall(
                rockGrp,
                "CoA_Cliff_SouthwestPeakEastChasm",
                new[]
                {
                    new Vector3(-74.2f, 16.5f, -46.5f),
                    new Vector3(-74.5f, 18.0f, -62.0f),
                    new Vector3(-80.5f, 18.0f, -82.0f)
                },
                Vector3.right,
                baseCrestHeight: 16.2f,
                crestVariation: 2.8f,
                pillarStepMeters: 6.8f,
                diagonalRollDeg: 0f,
                backingDepth: 14.0f,
                bottomExtend: 82.0f,
                seed: 9406,
                buildBackingCore: true,
                addToeCrags: false,
                spawnCrownFirs: true);

            // 石像战场与C形贴山悬崖路的内外竖向棱柱绝壁、7.6m悬挑巨眉檐现统一由RefinedBuilders中的1:1高精度方法直接生成；主岛外围对岸孤石已清理，由360度全景天空盒与深渊高度雾呈现远景。

            // 8a. 北山脊北侧远端深渊后壁（严格退至Z=49..56m，距离Z=22.8m中央谷地北壁26米以外，绝不向南穿透破坏图2北侧山壁改前效果！）
            BuildSculptedMultiTierRockCliffWall(
                rockGrp,
                "CoA_Cliff_NorthMassifBackChasm",
                new[]
                {
                    new Vector3(-14.0f, 1.5f, 55.5f),
                    new Vector3(-42.0f, 1.5f, 52.0f),
                    new Vector3(-73.5f, 1.5f, 48.5f)
                },
                Vector3.forward,
                baseCrestHeight: 27.5f,
                crestVariation: 3.2f,
                pillarStepMeters: 8.8f,
                diagonalRollDeg: 0f,
                backingDepth: 6.5f,
                bottomExtend: 64.0f,
                seed: 9605,
                buildBackingCore: false,
                addToeCrags: false,
                spawnCrownFirs: false);

            // 8b. 西山与西北双峰朝向大裂谷的外侧深渊绝壁（自南向北包覆西山地面外全部悬崖并下探至Y=-66m！）
            BuildSculptedMultiTierRockCliffWall(
                rockGrp,
                "CoA_Cliff_WestMountainEastChasm",
                new[]
                {
                    new Vector3(-74.5f, 1.2f, 22.0f),
                    new Vector3(-92.0f, 4.0f, 52.0f),
                    new Vector3(-104.5f, 6.0f, 88.0f),
                    new Vector3(-96.0f, 6.0f, 136.0f)
                },
                Vector3.right,
                baseCrestHeight: 31.5f,
                crestVariation: 4.0f,
                pillarStepMeters: 10.5f,
                diagonalRollDeg: 0f,
                backingDepth: 16.0f,
                bottomExtend: 64.0f,
                seed: 9606,
                buildBackingCore: true,
                addToeCrags: false,
                spawnCrownFirs: false);

            // 8b-2. C形贴山悬崖路中北段上峰已并入上方一体水密山体CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif，不再重复生成分段壳体以避免接缝。

            // 8c. 山巅松岭外侧（uP=-23.5..+64.5，对应图1外侧上半部原裸露光滑地形山壁）：
            // 采用全高度图4同款高凹凸三维块状层理山体（CoA_Cliff_SummitOuterPinePlateauMassif）直贯松林冠顶至Y=-68m深渊，并在下层嵌合深渊雕刻岩肩，100%根除圆柱状光滑Terrain与生硬草皮切口！
            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            var pineOuterMassifPts = new Vector3[25];
            var pineOuterLowerRimPts = new Vector3[17];
            for (int k = 0; k < pineOuterMassifPts.Length; k++)
            {
                float t = k / (float)(pineOuterMassifPts.Length - 1);
                float u = Mathf.Lerp(-23.5f, 64.5f, t);
                float v = EvaluateSummitPineHillOuterCliffV(u) + 0.85f;
                Vector3 p = promOrig + u * uAx + v * vAx;
                p.y = SummitPlateauY;
                pineOuterMassifPts[k] = p;
            }
            CreateClosedVolumetricCliffMassif(
                rockGrp,
                "CoA_Cliff_SummitOuterPinePlateauMassif",
                pineOuterMassifPts,
                -vAx,
                defaultCrestHeight: 12.1f,
                sampleTerrainBackCrest: true,
                maxProtrusionMeters: 3.05f,
                backingDepthMeters: 7.2f,
                bottomExtendMeters: 68.0f,
                seed: 9607,
                spawnLedgeTreesAndBoulders: false);

            for (int k = 0; k < pineOuterLowerRimPts.Length; k++)
            {
                float t = k / (float)(pineOuterLowerRimPts.Length - 1);
                float u = Mathf.Lerp(-16.0f, 60.5f, t);
                float v = EvaluateSummitPineHillOuterCliffV(u) + 1.35f;
                Vector3 p = promOrig + u * uAx + v * vAx;
                p.y = SummitPlateauY + 3.2f;
                pineOuterLowerRimPts[k] = p;
            }
            BuildSculptedAbyssDropCliffRim(
                rockGrp,
                "CoA_Cliff_SummitSouthwestShoulder",
                pineOuterLowerRimPts,
                -vAx,
                stepMeters: 6.8f,
                topClearanceBelowBrink: 0.45f,
                dropDepth: 72.0f,
                seed: 9608);

            // 8d. 区域C1北教堂孤峰东南与西北双侧三层高模雕刻深渊绝壁（西北侧向南延伸至u=53.5m托底图3交界区，直探Y=-66m深渊底！）
            var promEastBrinkPts = new Vector3[24];
            for (int k = 0; k < promEastBrinkPts.Length; k++)
            {
                float u = Mathf.Lerp(40.5f, 154.0f, k / (float)(promEastBrinkPts.Length - 1));
                EvaluateSummitPromontoryHalfWidths(u, out _, out float rightV);
                float duL = u - 48.5f;
                float lookoutSpan = 7.15f * 7.15f - duL * duL;
                float lookoutV = lookoutSpan > 0f ? (14.6f + Mathf.Sqrt(lookoutSpan)) : -99f;
                bool nearLookout = Mathf.Abs(duL) < 8.8f;
                float finalV = (lookoutV > rightV) ? (lookoutV - 0.85f) : (rightV - 0.25f);
                float topY = nearLookout
                    ? (SummitPlateauY - 1.55f)
                    : (u < 68.5f ? SummitPlateauY : (SummitPlateauY + 1.65f));
                Vector3 fp = promOrig + u * uAx + finalV * vAx;
                fp.y = topY;
                promEastBrinkPts[k] = fp;
            }
            BuildSculptedAbyssDropCliffRim(
                rockGrp,
                "CoA_Cliff_CathedralPromontoryEastAbyss",
                promEastBrinkPts,
                vAx,
                stepMeters: 6.2f,
                topClearanceBelowBrink: 0.22f,
                dropDepth: 65.0f,
                seed: 9601);

            var promWestBrinkPts = new Vector3[20];
            for (int k = 0; k < promWestBrinkPts.Length; k++)
            {
                float u = Mathf.Lerp(53.5f, 154.0f, k / (float)(promWestBrinkPts.Length - 1));
                EvaluateSummitPromontoryHalfWidths(u, out float leftNegV, out _);
                float topY = u < 69.5f ? (SummitPlateauY - 0.15f) : (SummitPlateauY + 1.68f);
                Vector3 fp = promOrig + u * uAx + (leftNegV + 0.35f) * vAx;
                fp.y = topY;
                promWestBrinkPts[k] = fp;
            }
            BuildSculptedAbyssDropCliffRim(
                rockGrp,
                "CoA_Cliff_CathedralPromontoryWestAbyss",
                promWestBrinkPts,
                -vAx,
                stepMeters: 6.2f,
                topClearanceBelowBrink: 0.22f,
                dropDepth: 65.0f,
                seed: 9602);

            return rockGrp;
        }

        /// <summary>
        /// 彻底移除放大的鹅卵圆石（prefab_Big_rock），回归图3获认可的“竖向棱角柱状断崖（SM_cliff_01/02/03）”路线，
        /// 通过3种雕刻岩柱混搭、0度/90度/180度/270度四面轮换、高低落差交错（21m/26m/33m）、前后凹凸进退（±1.9m）与不等距排布，既保留硬朗竖直石柱气势又彻底消除克隆复用感！
        /// </summary>
        private static void PopulateValleySculptedCliffButtresses(Transform rockGrp)
        {
            Transform grp = CreateChildGroup(rockGrp, "中央谷地与东南山脊多级退台高模雕刻断崖群");
            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();

            // 仅选用三种真正硬朗棱角的竖向雕刻悬崖资产（彻底禁用圆润鹅卵石prefab_Big_rock放大上墙！）
            (string path, float cardinalYaw)[] verticalPillarPalette =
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

            var rawSizeCache = new Dictionary<string, Vector3>();
            Vector3 GetPrefabRawMeshSize(string prefabPath)
            {
                if (rawSizeCache.TryGetValue(prefabPath, out Vector3 cached))
                {
                    return cached;
                }
                GameObject probe = PlaceAlignedPrefab(prefabPath, grp, Vector3.zero, Quaternion.identity, Vector3.one, 0f, false);
                Vector3 sz = new Vector3(10f, 12f, 10f);
                if (probe != null)
                {
                    if (TryComputeMeshWorldBounds(probe, out Bounds pb) && pb.size.x > 0.2f && pb.size.y > 0.2f && pb.size.z > 0.2f)
                    {
                        sz = pb.size;
                    }
                    UnityEngine.Object.DestroyImmediate(probe);
                }
                rawSizeCache[prefabPath] = sz;
                return sz;
            }

            GameObject PlaceVerticalPrismaticPillar(
                (string path, float cardinalYaw) variant,
                Vector3 frontAnchor,
                Vector3 outDir,
                float yawJitterDeg,
                float tiltDeg,
                float targetWidth,
                float targetHeight,
                float targetDepth,
                float targetTopY,
                string blockName)
            {
                Vector3 rawSz = GetPrefabRawMeshSize(variant.path);
                bool quarterTurn = Mathf.Abs(Mathf.DeltaAngle(variant.cardinalYaw, 90f)) < 45f
                                || Mathf.Abs(Mathf.DeltaAngle(variant.cardinalYaw, -90f)) < 45f;
                Vector3 localScale = quarterTurn
                    ? new Vector3(targetDepth / rawSz.x, targetHeight / rawSz.y, targetWidth / rawSz.z)
                    : new Vector3(targetWidth / rawSz.x, targetHeight / rawSz.y, targetDepth / rawSz.z);

                Vector3 nOut = new Vector3(outDir.x, 0f, outDir.z).normalized;
                Quaternion rot = Quaternion.LookRotation(nOut, Vector3.up)
                               * Quaternion.Euler(tiltDeg * 0.5f, variant.cardinalYaw + yawJitterDeg, tiltDeg);

                GameObject go = PlaceAlignedPrefab(
                    variant.path,
                    grp,
                    frontAnchor - nOut * (targetDepth * 0.45f) + new Vector3(0f, targetTopY - targetHeight * 0.5f, 0f),
                    rot,
                    localScale,
                    0.0f,
                    true,
                    blockName);
                if (go == null)
                {
                    return null;
                }

                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = coldSlateMat;
                }

                if (TryComputeMeshWorldBounds(go, out Bounds b))
                {
                    float currentFrontProj = b.center.x * nOut.x + b.center.z * nOut.z + Mathf.Abs(nOut.x) * b.extents.x + Mathf.Abs(nOut.z) * b.extents.z;
                    float targetFrontProj = frontAnchor.x * nOut.x + frontAnchor.z * nOut.z;
                    Vector3 delta = nOut * (targetFrontProj - currentFrontProj);
                    delta.y = targetTopY - b.max.y;
                    go.transform.position += delta;
                }
                return go;
            }

            // 1. 北侧大殿后方山壁（图3同款硬朗竖向柱状节理：高矮交替21m/26m/33m + 前后进退2.0m + 四向翻转SM_cliff_01/02/03，零克隆复用感！）
            float[] northIrregularXs = { -72.0f, -63.2f, -52.8f, -43.5f, -32.6f, -23.4f, -12.2f, -2.5f, 6.8f, 14.2f };
            float[] northTopHeights = { 32.8f, 24.5f, 33.6f, 21.8f, 32.4f, 26.2f, 33.8f, 23.4f, 31.8f, 28.5f };
            float[] northDepthOffsets = { 0.0f, -1.65f, 0.85f, -1.95f, 0.35f, -1.45f, 1.05f, -1.75f, 0.25f, -0.95f };
            for (int n = 0; n < northIrregularXs.Length; n++)
            {
                float nx = northIrregularXs[n];
                float topH = northTopHeights[n];
                float zFront = 22.85f + northDepthOffsets[n];

                PlaceVerticalPrismaticPillar(
                    verticalPillarPalette[(n * 3 + 1) % verticalPillarPalette.Length],
                    new Vector3(nx, 0f, zFront),
                    Vector3.back,
                    yawJitterDeg: ((n * 29) % 7 - 3) * 6.5f,
                    tiltDeg: ((n % 3) - 1) * 2.5f,
                    targetWidth: 10.6f + (n % 3) * 2.4f,
                    targetHeight: topH + 2.8f,
                    targetDepth: 11.4f,
                    targetTopY: topH,
                    blockName: $"崖唇嵌合岩_北壁竖向棱柱_{n + 1}");

                if (topH < 29.0f)
                {
                    PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(n * 3 + 6) % verticalPillarPalette.Length],
                        new Vector3(nx + 1.8f, 0f, zFront + 2.15f),
                        Vector3.back,
                        yawJitterDeg: ((n * 17) % 7 - 3) * 7.0f,
                        tiltDeg: -2.0f,
                        targetWidth: 12.8f,
                        targetHeight: 22.0f,
                        targetDepth: 11.8f,
                        targetTopY: 33.6f + (n % 2) * 0.7f,
                        blockName: $"崖唇嵌合岩_北壁后退高冠柱_{n + 1}");
                }

                // 图2北壁地表以上100%复原改前效果，深渊接力岩柱顶高严控在Y=-3.2m地表以下（完全不改动地表以上任何像素，同时消除地面外山底悬空！）
                if (nx <= -52.0f || nx >= 6.0f)
                {
                    PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(n * 3 + 3) % verticalPillarPalette.Length],
                        new Vector3(nx + 0.6f, 0f, zFront - 0.35f),
                        Vector3.back,
                        yawJitterDeg: ((n * 11) % 7 - 3) * 6.0f,
                        tiltDeg: 1.5f,
                        targetWidth: 13.2f,
                        targetHeight: 31.5f,
                        targetDepth: 11.8f,
                        targetTopY: -3.2f,
                        blockName: $"崖唇嵌合岩_北壁外延中深渊柱_{n + 1}");

                    PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(n * 3 + 8) % verticalPillarPalette.Length],
                        new Vector3(nx - 0.8f, 0f, zFront - 0.85f),
                        Vector3.back,
                        yawJitterDeg: ((n * 19) % 7 - 3) * 6.5f,
                        tiltDeg: -2.0f,
                        targetWidth: 14.2f,
                        targetHeight: 38.0f,
                        targetDepth: 12.2f,
                        targetTopY: -29.5f,
                        blockName: $"崖唇嵌合岩_北壁外延底层万丈柱_{n + 1}");
                }
            }

            // 2. 东南挡山至西南石像背山、三岔口东北与东南双山肩现均由一体水密背核配合周向高凹凸雕刻SM_cliff立面完整包绕。

            // 3b. 西山全线（Z=-46.5..+24.0，含南侧遗魂岩缝后壁、西山墓门左右两翼与门顶山崖）完全仿照右壁（北壁）高矮进退错落的“主竖向棱柱 + 后退高冠柱 + 双层深渊托底柱”高模SM_cliff体系重构！
            void ClampWestWallWalkableClearance(GameObject wObj, float wz, bool isOverPortal)
            {
                if (wObj == null || !TryComputeMeshWorldBounds(wObj, out Bounds wb))
                {
                    return;
                }
                if (isOverPortal)
                {
                    // 门顶岩柱底面严格高于地下阶梯拱顶内冠（Y>=5.92m），且东侧面不超过哥特门楣背侧（X<=-70.72m），既完整掩埋外露拱壳又零侵入通道或门框
                    if (wb.min.y < 5.92f)
                    {
                        wObj.transform.position += new Vector3(0f, 5.92f - wb.min.y, 0f);
                    }
                    if (TryComputeMeshWorldBounds(wObj, out Bounds wbAfterY) && wbAfterY.max.x > -70.72f)
                    {
                        wObj.transform.position -= new Vector3(wbAfterY.max.x - (-70.72f), 0f, 0f);
                    }
                    return;
                }
                // 墓门南北紧邻柱在门高以下严格避让门框与两侧阶梯残翼（Z∈[-3.38, +2.38]）
                if (wb.min.y < 6.38f)
                {
                    if (wz < -0.5f && wz > -10.5f && wb.max.z > -3.38f)
                    {
                        wObj.transform.position -= new Vector3(0f, 0f, wb.max.z - (-3.38f));
                    }
                    else if (wz > -0.5f && wz < 9.5f && wb.min.z < 2.38f)
                    {
                        wObj.transform.position += new Vector3(0f, 0f, 2.38f - wb.min.z);
                    }
                }
                // 南侧遗魂死胡同（Z∈[-25.5, -14.0]）与西侧石板平台地面行走层（Y∈[0.4, 5.2]）严控东伸极值，保证拾取点(-69.8, 1.42, -21.8)净空通畅！
                float maxAllowedFootX = (wz <= -19.0f && wz >= -26.0f) ? -71.75f : ((wz < -13.0f && wz > -19.0f) ? -71.25f : -70.45f);
                if (TryComputeUpperBandDirectionalMax(wObj, Vector3.right, 0.40f, 5.20f, out float footMaxX, out _, out _) && footMaxX > maxAllowedFootX)
                {
                    wObj.transform.position -= new Vector3(footMaxX - maxAllowedFootX, 0f, 0f);
                }
            }

            (float wz, float frontX, float topH, bool overPortal)[] westWallStations =
            {
                (-47.5f, -71.2f, 32.8f, false),
                (-38.2f, -72.5f, 24.5f, false),
                (-29.0f, -70.6f, 33.4f, false),
                (-20.2f, -72.4f, 22.4f, false),
                (-11.4f, -70.8f, 32.4f, false),
                ( -5.8f, -71.0f, 25.6f, false),
                ( -0.5f, -70.76f, 24.8f, true ),
                (  4.8f, -70.7f, 32.8f, false),
                ( 13.6f, -72.3f, 23.6f, false),
                ( 22.4f, -70.9f, 32.6f, false)
            };

            for (int w = 0; w < westWallStations.Length; w++)
            {
                var ws = westWallStations[w];
                float mainHeight = ws.overPortal ? (ws.topH - 6.45f) : (ws.topH + 4.2f);
                float mainWidth = ws.overPortal ? 10.6f : (11.4f + (w % 3) * 1.8f);

                GameObject wMain = PlaceVerticalPrismaticPillar(
                    verticalPillarPalette[(w * 3 + 2) % verticalPillarPalette.Length],
                    new Vector3(ws.frontX, 0f, ws.wz),
                    Vector3.right,
                    yawJitterDeg: ((w * 23) % 7 - 3) * 6.5f,
                    tiltDeg: ((w % 3) - 1) * 2.4f,
                    targetWidth: mainWidth,
                    targetHeight: mainHeight,
                    targetDepth: 11.4f,
                    targetTopY: ws.topH,
                    blockName: $"崖唇嵌合岩_西壁竖向棱柱_{w + 1}");
                ClampWestWallWalkableClearance(wMain, ws.wz, ws.overPortal);

                if (ws.topH < 29.5f)
                {
                    float crownTopY = 33.4f + (w % 2) * 0.7f;
                    float crownHeight = ws.overPortal ? (crownTopY - 6.85f) : 24.5f;
                    GameObject wCrown = PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(w * 3 + 7) % verticalPillarPalette.Length],
                        new Vector3(ws.frontX - 2.15f, 0f, ws.wz + ((w % 2 == 0) ? 1.4f : -1.4f)),
                        Vector3.right,
                        yawJitterDeg: ((w * 17) % 7 - 3) * 7.0f,
                        tiltDeg: -2.0f,
                        targetWidth: 13.0f,
                        targetHeight: crownHeight,
                        targetDepth: 11.8f,
                        targetTopY: crownTopY,
                        blockName: $"崖唇嵌合岩_西壁后退高冠柱_{w + 1}");
                    ClampWestWallWalkableClearance(wCrown, ws.wz, ws.overPortal);
                }

                // 避开地下墓室阶梯隧道区间（Z∈[-7.0, +6.0]），在南北两侧外延叠筑两层深渊雕刻岩柱直达Y=-67m！
                if (!ws.overPortal && (ws.wz <= -10.5f || ws.wz >= 10.5f))
                {
                    PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(w * 3 + 1) % verticalPillarPalette.Length],
                        new Vector3(ws.frontX - 0.35f, 0f, ws.wz),
                        Vector3.right,
                        yawJitterDeg: -6.0f,
                        tiltDeg: 1.8f,
                        targetWidth: 13.4f,
                        targetHeight: 33.0f,
                        targetDepth: 11.4f,
                        targetTopY: 1.6f,
                        blockName: $"崖唇嵌合岩_西山外延中深渊柱_{w + 1}");

                    PlaceVerticalPrismaticPillar(
                        verticalPillarPalette[(w * 3 + 5) % verticalPillarPalette.Length],
                        new Vector3(ws.frontX + 0.15f, 0f, ws.wz),
                        Vector3.right,
                        yawJitterDeg: 7.0f,
                        tiltDeg: -2.0f,
                        targetWidth: 14.6f,
                        targetHeight: 40.0f,
                        targetDepth: 12.0f,
                        targetTopY: -27.5f,
                        blockName: $"崖唇嵌合岩_西山外延底层万丈柱_{w + 1}");
                }
            }

            // 4. 窄峡谷南北双壁、东端包角及S形山道东壁现已直接由一体山体外周的高凹凸雕刻SM_cliff立面完整包覆，移除旧后退冗余岩柱避免山顶碰撞重叠。

            (Vector3 pos, float yaw, Vector3 sc)[] swThickDividerRocks =
            {
                (new Vector3(-62.2f, -2.6f, -15.2f), 85f, new Vector3(1.18f, 1.15f, 1.32f)),
                (new Vector3(-62.5f, -2.8f, -21.0f), -92f, new Vector3(1.22f, 1.24f, 1.36f)),
                (new Vector3(-63.4f, -3.2f, -25.6f), 165f, new Vector3(1.26f, 1.20f, 1.34f)),
                (new Vector3(-68.8f, -3.0f, -26.8f), 182f, new Vector3(1.24f, 1.18f, 1.28f))
            };
            for (int d = 0; d < swThickDividerRocks.Length; d++)
            {
                var dr = swThickDividerRocks[d];
                GameObject divRock = PlaceAlignedPrefab(
                    DFE + "Nature/SM_cliff_02.prefab",
                    grp,
                    dr.pos,
                    Quaternion.Euler(0f, dr.yaw, 0f),
                    dr.sc,
                    0.0f,
                    true,
                    $"崖唇嵌合岩_西南厚壁分界岩_{d + 1}");
                if (divRock != null)
                {
                    foreach (MeshRenderer mr in divRock.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateMat;
                    }
                }
            }
        }

        /// <summary>
        /// 严格按C形贴山悬崖路方案2四张同步概念图构建两侧山壁与标志性地标：
        /// 1. 内侧山壁：参差错落竖向棱角岩柱（SM_cliff_01/02/03高低进退）+ 弯道中段上方8.5m处唯一一道楔形前倾黑岩眉檐与浓密垂挂黑树根；
        /// 2. 外侧悬崖：不规则曲折崖唇（中段向外挑出守望者石像岩鼻）直坠-44m云海深渊，彻底消除平行笔直人工路槽感。
        /// </summary>
        private static void BuildCCurveBothSideConceptRocks(Transform parent)
        {
            Transform grp = CreateChildGroup(parent, "C形贴山悬崖路方案2_悬挑黑岩眉檐与不规则棱角绝壁");
            Material coldSlateCliffMat = GetOrCreateSculptedCliffModuleMaterial();
            string[] angularLipSlabs =
            {
                DFE + "Nature/SM_cliff_02.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_01.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_02.prefab"
            };

            var innerWallPts = new List<Vector3>();
            var outerAbyssPts = new List<Vector3>
            {
                new Vector3(48.2f, -44.0f, -3.25f)
            };
            for (int seg = 2; seg < CCurvePolyline.Length; seg++)
            {
                Vector3 p = CCurvePolyline[seg];
                Vector3 tang = (seg < CCurvePolyline.Length - 1)
                    ? (CCurvePolyline[seg + 1] - CCurvePolyline[seg])
                    : (CCurvePolyline[seg] - CCurvePolyline[seg - 1]);
                tang.y = 0f;
                tang.Normalize();
                Vector3 leftIn = new Vector3(-tang.z, 0f, tang.x);

                // 内侧岩脚前后进退±0.95m打破规则平行线；外侧在seg==6（Z≈38.5..45）向外挑出1.45m形成方案2标志性守望石像岩鼻！
                float innerJit = Mathf.Sin(seg * 2.1f + 0.5f) * 0.92f;
                float outerNose = (seg == 6) ? 1.48f : ((seg == 7) ? 0.85f : Mathf.Cos(seg * 1.7f) * 0.42f);
                if (seg <= 8)
                {
                    innerWallPts.Add(p + leftIn * (2.95f + innerJit));
                }
                outerAbyssPts.Add(new Vector3(p.x, -44.0f, p.z) - leftIn * (2.42f + outerNose));
            }
            innerWallPts.Add(new Vector3(43.5f, SummitPlateauY + 1.2f, 64.0f));
            innerWallPts.Add(new Vector3(33.5f, SummitPlateauY + 2.5f, 61.5f));

            CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_CCurveInnerWall",
                innerWallPts.ToArray(),
                new Vector3(0.85f, 0f, -0.52f),
                defaultCrestHeight: 31.0f,
                sampleTerrainBackCrest: true,
                maxProtrusionMeters: 3.6f,
                backingDepthMeters: 11.5f,
                bottomExtendMeters: 5.5f,
                seed: 9501,
                spawnLedgeTreesAndBoulders: false);

            CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_CCurveOuterAbyss",
                outerAbyssPts.ToArray(),
                new Vector3(0.85f, 0f, -0.52f),
                defaultCrestHeight: 45.5f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 4.0f,
                backingDepthMeters: 3.4f,
                bottomExtendMeters: 12.0f,
                seed: 9502,
                spawnLedgeTreesAndBoulders: false,
                clampCrestToDefaultHeight: true);

            // 内侧山壁错落嵌合高低不同的竖向棱角岩柱（SM_cliff_01/02/03四向轮换，打破山壁规则感）
            string[] innerCliffPrefabs = { DFE + "Nature/SM_cliff_03.prefab", DFE + "Nature/SM_cliff_01.prefab", DFE + "Nature/SM_cliff_02.prefab" };
            for (int seg = 3; seg <= 7; seg++)
            {
                Vector3 p = Vector3.Lerp(CCurvePolyline[seg], CCurvePolyline[seg + 1], 0.42f);
                Vector3 tang = (CCurvePolyline[seg + 1] - CCurvePolyline[seg]);
                tang.y = 0f;
                tang.Normalize();
                Vector3 leftIn = new Vector3(-tang.z, 0f, tang.x);

                Vector3 colPos = p + leftIn * (6.2f + (seg % 2) * 1.4f) + new Vector3(0f, 8.5f + (seg % 3) * 2.8f, 0f);
                Quaternion colRot = Quaternion.LookRotation(-leftIn, Vector3.up) * Quaternion.Euler(0f, (seg * 95f) % 360f, (seg % 2 == 0 ? 3f : -3f));
                Vector3 colSc = (seg % 3 == 0) ? new Vector3(0.95f, 1.35f, 0.95f) : new Vector3(1.12f, 1.55f, 1.05f);
                GameObject ic = PlaceAlignedPrefab(innerCliffPrefabs[seg % innerCliffPrefabs.Length], grp, colPos, colRot, colSc, 0.0f, true, $"崖唇嵌合岩_C形路内壁竖柱_{seg}");
                if (ic != null)
                {
                    foreach (MeshRenderer mr in ic.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateCliffMat;
                    }
                }
            }

            // 方案2四视角100%同步核心地标：弯道正中段（Z≈35.5）内侧岩壁高8.2m处向前楔形挑出的唯一一道巨大黑岩眉檐与垂挂黑树根！
            Vector3 browRoadAnchor = Vector3.Lerp(CCurvePolyline[5], CCurvePolyline[6], 0.68f);
            Vector3 browTang = (CCurvePolyline[6] - CCurvePolyline[5]);
            browTang.y = 0f;
            browTang.Normalize();
            Vector3 browLeftIn = new Vector3(-browTang.z, 0f, browTang.x);
            Vector3 browPos = browRoadAnchor + browLeftIn * 0.15f + new Vector3(0f, 8.65f, 0f);
            Quaternion browRot = Quaternion.LookRotation(-browLeftIn, Vector3.up) * Quaternion.Euler(28f, 12f, -8f);
            GameObject overhangBrow = PlaceAlignedPrefab(
                DFE + "Nature/SM_cliff_02.prefab",
                grp,
                browPos,
                browRot,
                new Vector3(1.55f, 0.95f, 1.75f),
                0.0f,
                true,
                "崖唇嵌合岩_C形路中段唯一悬挑黑岩眉檐");
            if (overhangBrow != null)
            {
                foreach (MeshRenderer mr in overhangBrow.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = coldSlateCliffMat;
                }
            }
            for (int hr = 0; hr < 4; hr++)
            {
                Vector3 rPos = browRoadAnchor - browLeftIn * (0.25f - (hr % 2) * 0.65f) + browTang * ((hr - 1.5f) * 1.55f) + new Vector3(0f, 7.15f + (hr % 2) * 0.45f, 0f);
                string rootP = GY + ((hr % 2 == 0) ? "Trees/Prefabs/Prefab_Roots_3.prefab" : "Trees/Prefabs/Prefab_Roots_2.prefab");
                PlaceAlignedPrefab(rootP, grp, rPos, Quaternion.LookRotation(-browLeftIn, Vector3.up) * Quaternion.Euler(18f, hr * 42f - 50f, 0f), new Vector3(1.38f, 1.72f, 1.28f), 0.0f, false);
            }

            // 外侧临渊参差片状黑板岩崖唇（仅用紧凑扁平板岩prefab_Big_rock_3_01/02紧咬崖壁，彻底杜绝10m宽SM_cliff悬空飘在云海里！）
            string[] compactLipSlabs =
            {
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_01.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_02.prefab"
            };
            int idx = 0;
            for (int seg = 2; seg < CCurvePolyline.Length - 1; seg++)
            {
                Vector3 a = CCurvePolyline[seg];
                Vector3 b = CCurvePolyline[seg + 1];
                Vector3 diff = new Vector3(b.x - a.x, 0f, b.z - a.z);
                float segLen = diff.magnitude;
                if (segLen < 1f)
                {
                    continue;
                }
                Vector3 tang = diff / segLen;
                Vector3 leftIn = new Vector3(-tang.z, 0f, tang.x);

                int rightSteps = Mathf.Max(1, Mathf.RoundToInt(segLen / 6.8f));
                for (int r = 0; r < rightSteps; r++)
                {
                    float t = (r + 0.45f) / rightSteps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    float noseExtra = (seg == 6) ? 1.15f : 0f;
                    Vector3 lipPos = p - leftIn * (2.05f + noseExtra);
                    lipPos.y = p.y - 1.15f;
                    Quaternion rRot = Quaternion.LookRotation(-leftIn, Vector3.up) * Quaternion.Euler(0f, (idx * 67f + r * 95f) % 360f, 0f);
                    GameObject rGo = PlaceAlignedPrefab(compactLipSlabs[(idx + r) % compactLipSlabs.Length], grp, lipPos, rRot, new Vector3(0.95f, 0.78f, 0.95f), 0.0f, true, $"崖唇嵌合岩_C形路外唇棱岩_{idx}_{r}");
                    if (rGo != null)
                    {
                        foreach (MeshRenderer mr in rGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.sharedMaterial = coldSlateCliffMat;
                        }
                        if (TryComputeMeshWorldBounds(rGo, out Bounds rb))
                        {
                            if (rb.max.y > p.y + 0.05f)
                            {
                                rGo.transform.position -= new Vector3(0f, rb.max.y - (p.y + 0.05f), 0f);
                            }
                        }
                    }
                }
                idx++;
            }

            PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", grp, new Vector3(54.5f, EvaluateWorldHeight(54.5f, 47.0f), 47.0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 1.05f, 0.5f, false);
            PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", grp, new Vector3(51.5f, EvaluateWorldHeight(51.5f, 50.5f), 50.5f), Quaternion.Euler(0f, 135f, 0f), Vector3.one * 1.12f, 0.5f, false);
            PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", grp, new Vector3(45.5f, EvaluateWorldHeight(45.5f, 55.5f), 55.5f), Quaternion.Euler(0f, 82f, 0f), Vector3.one * 1.18f, 0.6f, false);
            PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", grp, new Vector3(38.5f, EvaluateWorldHeight(38.5f, 58.0f), 58.0f), Quaternion.Euler(0f, 195f, 0f), Vector3.one * 1.15f, 0.6f, false);
            PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", grp, new Vector3(31.5f, EvaluateWorldHeight(31.5f, 59.5f), 59.5f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.12f, 0.6f, false);
        }

        /// <summary>
        /// 严格按石像战斗场地视角3唯一标准（图3竖直棱角柱状断崖质感）构建四周山岩与深渊绝壁：
        /// 1. 右侧三盲龛背壁与正后方高崖：采用高凹凸折面绝壁叠加高矮进退错落的竖向棱角岩柱（SM_cliff_01/02/03四向翻转），1:1还原用户图3中的硬朗竖直岩柱；
        /// 2. 左侧半圆悬崖下方直坠-46m迷雾松谷，远景衬托层叠针叶松岭。
        /// </summary>
        private static void BuildGolemArenaSculptedCliffs(Transform parent)
        {
            Transform grp = CreateChildGroup(parent, "石像战场视角3标准_竖向棱角断崖与迷雾松谷群");
            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();
            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Vector3 fwdAx = new Vector3(-0.50f, 0f, -0.8660254f);
            Vector3 leftAbyssAx = new Vector3(0.8660254f, 0f, -0.50f);

            // 1. 正后方+25.5m竖向棱柱松顶绝壁（退至uF=13.6m，完整让出宝箱台与右侧7级窄石阶枯树台！）
            GameObject backBluff = CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_GolemBackPineBluff",
                new[]
                {
                    gCenter + 13.4f * fwdAx + 8.5f * leftAbyssAx + new Vector3(0f, 1.5f, 0f),
                    gCenter + 13.6f * fwdAx + 1.8f * leftAbyssAx + new Vector3(0f, 1.5f, 0f),
                    gCenter + 13.4f * fwdAx - 4.8f * leftAbyssAx + new Vector3(0f, 1.5f, 0f),
                    gCenter + 12.2f * fwdAx - 10.5f * leftAbyssAx + new Vector3(0f, 1.5f, 0f)
                },
                -fwdAx,
                defaultCrestHeight: 24.5f,
                sampleTerrainBackCrest: true,
                maxProtrusionMeters: 3.4f,
                backingDepthMeters: 14.0f,
                bottomExtendMeters: 8.5f,
                seed: 9411,
                spawnLedgeTreesAndBoulders: false);
            if (backBluff != null)
            {
                float[] crownLs = { 6.2f, 3.2f, 0.2f, -2.8f, -5.8f, -8.5f };
                for (int c = 0; c < crownLs.Length; c++)
                {
                    Vector3 cp = gCenter + (15.4f + (c % 2) * 1.8f) * fwdAx + crownLs[c] * leftAbyssAx;
                    cp.y = Mathf.Max(24.8f, EvaluateWorldHeight(cp.x, cp.z));
                    PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", backBluff.transform, cp, Quaternion.Euler(0f, c * 67f, 0f), Vector3.one * (0.98f + (c % 3) * 0.14f), 0.55f, false);
                }
            }

            // 2. 右侧三尖拱盲龛背山壁（lF=-7.85m，自入口右侧一路连至后崖，叠加图3同款不等高竖向棱角石柱！）
            CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_GolemRightWall",
                new[]
                {
                    gCenter + 12.2f * fwdAx - 7.85f * leftAbyssAx,
                    gCenter + 5.2f * fwdAx - 7.75f * leftAbyssAx,
                    gCenter - 2.2f * fwdAx - 7.65f * leftAbyssAx,
                    gCenter - 9.8f * fwdAx - 6.85f * leftAbyssAx
                },
                leftAbyssAx,
                defaultCrestHeight: 24.0f,
                sampleTerrainBackCrest: true,
                maxProtrusionMeters: 3.2f,
                backingDepthMeters: 12.0f,
                bottomExtendMeters: 6.5f,
                seed: 9412,
                spawnLedgeTreesAndBoulders: false);

            // 在石像右侧与后侧岩壁上镶嵌5根高低进退各异的竖直棱角岩柱（1:1复刻图3背景的竖直柱状岩壁！）
            (float uP, float lP, float topY, string prefab, float yaw)[] golemVerticalPillars =
            {
                (9.2f, -8.8f, 22.5f, "Nature/SM_cliff_03.prefab", 0f),
                (5.2f, -9.4f, 26.8f, "Nature/SM_cliff_01.prefab", 90f),
                (0.2f, -9.8f, 24.2f, "Nature/SM_cliff_02.prefab", 180f),
                (-4.8f, -9.2f, 25.6f, "Nature/SM_cliff_01.prefab", 270f),
                (-9.2f, -8.4f, 21.8f, "Nature/SM_cliff_03.prefab", 180f)
            };
            for (int gp = 0; gp < golemVerticalPillars.Length; gp++)
            {
                var spec = golemVerticalPillars[gp];
                Vector3 vpPos = gCenter + spec.uP * fwdAx + spec.lP * leftAbyssAx + new Vector3(0f, spec.topY * 0.42f, 0f);
                Quaternion vpRot = Quaternion.LookRotation(leftAbyssAx, Vector3.up) * Quaternion.Euler(0f, spec.yaw + (gp % 2 == 0 ? 12f : -14f), 0f);
                GameObject vpGo = PlaceAlignedPrefab(DFE + spec.prefab, grp, vpPos, vpRot, new Vector3(0.95f, 1.52f, 0.92f), 0.0f, true, $"石像嵌合岩_右壁竖直棱柱_{gp + 1}");
                if (vpGo != null)
                {
                    foreach (MeshRenderer mr in vpGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateMat;
                    }
                    if (TryComputeMeshWorldBounds(vpGo, out Bounds vpb))
                    {
                        // 确保盲龛后方竖柱前缘严格退在lF=-7.55m以后，绝不遮盖前侧三座哥特尖拱盲龛！
                        float projL = Vector3.Dot(vpb.center - gCenter, leftAbyssAx) + Mathf.Abs(leftAbyssAx.x) * vpb.extents.x + Mathf.Abs(leftAbyssAx.z) * vpb.extents.z;
                        if (projL > -7.55f)
                        {
                            vpGo.transform.position -= leftAbyssAx * (projL - (-7.55f));
                        }
                    }
                }
            }

            // 3. 左侧半圆悬崖下方直坠-46m的三维竖向棱柱绝壁（沿半圆外唇r≈9.1m精密贴合！）
            var semiAbyssPts = new Vector3[11];
            for (int sa = 0; sa < semiAbyssPts.Length; sa++)
            {
                float ang = Mathf.Lerp(-Mathf.PI * 0.44f, Mathf.PI * 0.56f, sa / (float)(semiAbyssPts.Length - 1));
                float uS = Mathf.Sin(ang) * 10.2f;
                float lS = Mathf.Cos(ang) * 9.05f;
                Vector3 pt = gCenter + uS * fwdAx + lS * leftAbyssAx;
                pt.y = -45.0f;
                semiAbyssPts[sa] = pt;
            }
            CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_GolemOuterAbyssDrop",
                semiAbyssPts,
                leftAbyssAx,
                defaultCrestHeight: 42.75f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 3.4f,
                backingDepthMeters: 3.2f,
                bottomExtendMeters: 12.0f,
                seed: 9413,
                spawnLedgeTreesAndBoulders: false,
                clampCrestToDefaultHeight: true);

            // 4. 左下方迷雾峡谷对岸层岩松台（压入Y=-21.5m白雾层深处并确保所有冷杉扎根于22m宽实心岩台内，100%根除悬空树根！）
            GameObject mistyShelf = CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_GolemMistyPineShelf",
                new[]
                {
                    gCenter - 6.5f * fwdAx + 18.5f * leftAbyssAx + new Vector3(0f, -45.0f, 0f),
                    gCenter + 8.5f * fwdAx + 19.5f * leftAbyssAx + new Vector3(0f, -45.0f, 0f),
                    gCenter + 23.5f * fwdAx + 20.5f * leftAbyssAx + new Vector3(0f, -45.0f, 0f)
                },
                -leftAbyssAx,
                defaultCrestHeight: 24.5f,
                sampleTerrainBackCrest: false,
                maxProtrusionMeters: 3.4f,
                backingDepthMeters: 24.0f,
                bottomExtendMeters: 12.0f,
                seed: 9416,
                spawnLedgeTreesAndBoulders: false);
            Transform pineParent = mistyShelf != null ? mistyShelf.transform : grp;
            for (int mp = 0; mp < 28; mp++)
            {
                float uPine = Mathf.Lerp(-4.0f, 20.0f, (mp % 7) / 6f) + ((mp * 17) % 5 - 2) * 0.7f;
                float lPine = 21.8f + (mp / 7) * 4.5f + ((mp * 29) % 3) * 0.8f;
                Vector3 pinePos = gCenter + uPine * fwdAx + lPine * leftAbyssAx;
                pinePos.y = -21.8f + (mp % 3) * 0.35f;
                float pScale = 1.65f + (mp % 4) * 0.22f;
                PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", pineParent, pinePos, Quaternion.Euler(0f, mp * 53f, 0f), Vector3.one * pScale, 2.25f, false);
            }

            CreateClosedVolumetricCliffMassif(
                grp,
                "CoA_Cliff_GolemAcrossChasm",
                new[]
                {
                    new Vector3(31.0f, -44.0f, -80.0f),
                    new Vector3(34.5f, -44.0f, -96.0f),
                    new Vector3(29.5f, -44.0f, -112.0f)
                },
                new Vector3(-0.85f, 0f, 0.52f),
                defaultCrestHeight: 65.0f,
                sampleTerrainBackCrest: true,
                maxProtrusionMeters: 4.5f,
                backingDepthMeters: 14.0f,
                bottomExtendMeters: 12.0f,
                seed: 9415,
                spawnLedgeTreesAndBoulders: true,
                clampCrestToDefaultHeight: true);
        }

        /// <summary>刚体定位现有七跨北教堂至+1.50m山巅孤峰（中殿地面+3.31m，通过原有前门石阶与+1.50m同心圆广场自然衔接），并隐藏旧矩形广场铺砖。</summary>
        private static void EnsureAndPlaceReusedNorthCathedral(Scene targetScene)
        {
            GameObject cathGroup = null;
            foreach (GameObject root in targetScene.GetRootGameObjects())
            {
                if (root.name == "主轴建筑群_北教堂与中央石院")
                {
                    cathGroup = root;
                    break;
                }
            }

            if (cathGroup == null && File.Exists(FallbackNaveScenePath))
            {
                Scene naveScene = EditorSceneManager.OpenScene(FallbackNaveScenePath, OpenSceneMode.Additive);
                cathGroup = new GameObject("主轴建筑群_北教堂与中央石院");
                SceneManager.MoveGameObjectToScene(cathGroup, targetScene);

                foreach (GameObject r in naveScene.GetRootGameObjects())
                {
                    if (r.name == "墓园石庭与主教堂")
                    {
                        Transform naveT = r.transform.Find("北教堂 · 七跨中殿");
                        if (naveT != null)
                        {
                            GameObject copyNave = UnityEngine.Object.Instantiate(naveT.gameObject, cathGroup.transform);
                            copyNave.name = "北教堂 · 七跨中殿";
                            copyNave.transform.localPosition = new Vector3(0f, 5.18f, 65f);
                            copyNave.transform.localRotation = Quaternion.identity;
                            copyNave.transform.localScale = Vector3.one;
                        }
                    }
                }
                EditorSceneManager.CloseScene(naveScene, true);
            }

            if (cathGroup == null)
            {
                Debug.LogError("[CemeteryOfAshFullRouteBuilder] 未找到可复用的北教堂节点！");
                return;
            }

            // 将cathGroup基准Y从25.63m同步下移27.50m至-1.87m，使中殿地面位于+3.31m（高于+1.50m同心圆广场1.81m，刚好对应教堂正门石阶高度！）
            cathGroup.transform.position = new Vector3(43.60f, SummitPlateauY - 3.37f, 76.30f);
            cathGroup.transform.rotation = Quaternion.Euler(0f, -53.130102f, 0f);
            cathGroup.transform.localScale = Vector3.one;
            EnsureMaterialsAndCollider(cathGroup, false);

            Transform activeNave = cathGroup.transform.Find("北教堂 · 七跨中殿");
            if (activeNave != null)
            {
                RebuildNorthCathedralToSchemeC(activeNave);
            }

            Transform legacyFrontStairs = cathGroup.transform.Find("北教堂正门宽石阶");
            if (legacyFrontStairs != null)
            {
                legacyFrontStairs.gameObject.SetActive(false);
            }

            Transform plaza = cathGroup.transform.Find("中央圆形石砖广场_石板与环形路缘");
            if (plaza != null)
            {
                for (int i = plaza.childCount - 1; i >= 0; i--)
                {
                    Transform ch = plaza.GetChild(i);
                    if (ch.name.Contains("Bonfire") || ch.name.Contains("篝火"))
                    {
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                    }
                }
                // 停用旧的方形铺砖渲染器，改由概念图6专属九圈同心楔形古石砖网格（CoA_ConcentricStonePlaza）精确呈现
                plaza.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 构建区块一（1:1对齐概念图1）：
        /// 1. 清理出生墓室出口遮挡巨石，停止地下白色拱顶（SM_vault_01）穿出地表；
        /// 2. 将三层退晕哥特尖拱墓门100%摆正（Yaw=0°，正对阶梯与石板平台）；
        /// 3. 将白色方砖替换为深冷灰不规则裂纹古石板，并还原左侧干砌矮墙、双枯木、南遗魂微光与远景迷雾松岭。
        /// </summary>
        private static void BuildBlock1DeepCryptAndPatio(Scene scene, Transform root)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "PlayerHandle")
                {
                    // 玩家直接出生在自己刚刚推开浮雕石棺盖的觉醒主石棺祭台正前方（与自动巡检出生坐标严格一致）
                    r.transform.position = new Vector3(-99.80f, -8.92f, -0.50f);
                    r.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                }
                else if (r.name == "Main Camera")
                {
                    r.transform.position = new Vector3(-103.35f, -6.45f, -0.50f);
                    r.transform.rotation = Quaternion.Euler(7f, 90f, 0f);
                    var cam = r.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.farClipPlane = 2400f;
                    }
                }
            }

            // 1. 一体式六面全闭合、零共面重叠的三跨哥特地下石棺墓室、34级整石台阶与29.8度连续斜向筒拱甬道（自带三维冷灰石板地面与玩家觉醒主石棺两级祭台，彻底移除室外绿苔方砖！）
            GameObject cryptShell = CreateHermeticVaultedCryptStructure(root, "一体式全闭合哥特尖拱地下墓室与斜拱甬道");
            _ = cryptShell;

            // 1b. 布置魂系地下石棺墓室完整陈设：实测预制体原始长短轴与包围盒，将所有石棺按玩家1.8m身高比例精确校准米制尺寸并顺墙向/中轴向平稳落座（零悬空、零入墙）
            Transform cryptDecorGrp = CreateChildGroup(root, "地下出生石棺墓室_玩家觉醒主石棺与六壁龛石棺群");

            GameObject PlaceMetricAlignedSarcophagus(
                string prefabPath,
                Transform parentTr,
                Vector3 bottomCenterWorld,
                Vector3 longAxisDirXZ,
                float extraYawDeg,
                float targetLengthMeters,
                float targetHeightMeters,
                float targetWidthMeters,
                bool withCollider,
                string customObjName)
            {
                GameObject inst = PlaceAlignedPrefab(prefabPath, parentTr, Vector3.zero, Quaternion.identity, Vector3.one, 0f, withCollider, customObjName);
                if (inst == null)
                {
                    return null;
                }

                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;
                if (TryComputeMeshWorldBounds(inst, out Bounds rawB) && rawB.size.x > 0.05f && rawB.size.y > 0.02f && rawB.size.z > 0.05f)
                {
                    Vector3 dir = new Vector3(longAxisDirXZ.x, 0f, longAxisDirXZ.z);
                    if (dir.sqrMagnitude < 1e-5f)
                    {
                        dir = Vector3.right;
                    }
                    dir.Normalize();

                    if (rawB.size.x >= rawB.size.z)
                    {
                        // 预制体自身局部+X为长边（如prefab_sarcophagus系列原始长2.24m沿X，宽0.83m沿Z）
                        inst.transform.localScale = new Vector3(
                            targetLengthMeters / rawB.size.x,
                            targetHeightMeters / rawB.size.y,
                            targetWidthMeters / rawB.size.z);
                        float alignYaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                        inst.transform.rotation = Quaternion.Euler(0f, alignYaw + extraYawDeg, 0f);
                    }
                    else
                    {
                        // 预制体自身局部+Z为长边
                        inst.transform.localScale = new Vector3(
                            targetWidthMeters / rawB.size.x,
                            targetHeightMeters / rawB.size.y,
                            targetLengthMeters / rawB.size.z);
                        inst.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, extraYawDeg, 0f);
                    }
                }

                if (TryComputeMeshWorldBounds(inst, out Bounds finalB))
                {
                    inst.transform.position += new Vector3(
                        bottomCenterWorld.x - finalB.center.x,
                        bottomCenterWorld.y - finalB.min.y,
                        bottomCenterWorld.z - finalB.center.z);
                }
                else
                {
                    inst.transform.position = bottomCenterWorld;
                }

                return inst;
            }

            // (A) 玩家出生开启主石棺：顺东西中轴纵向安放于两级石祭台中央（X=-102.20, Y=-8.68, Z=-0.50），外廓长2.42m×宽1.02m×槽高0.70m，与前方1.8m玩家角色比例严密匹配
            GameObject playerCoffinGo = PlaceMetricAlignedSarcophagus(
                GY + "Prefabs/Props/prefab_sarcophagus_01.prefab",
                cryptDecorGrp,
                new Vector3(-102.20f, -8.68f, -0.50f),
                Vector3.right,
                0f,
                targetLengthMeters: 2.42f,
                targetHeightMeters: 0.70f,
                targetWidthMeters: 1.02f,
                withCollider: true,
                customObjName: "玩家出生觉醒开启主石棺");

            float playerCoffinRimTopY = -7.98f;
            if (playerCoffinGo != null && TryComputeMeshWorldBounds(playerCoffinGo, out Bounds pcb))
            {
                playerCoffinRimTopY = pcb.max.y;
            }

            // 同尺寸匹配（2.42m×1.02m×0.17m）的浮雕石棺盖水平横移并偏转16度平搭在敞开石棺槽口上：既清晰露出石棺内腔，又100%平稳搭在石棺厚壁上无悬空
            PlaceMetricAlignedSarcophagus(
                GY + "Prefabs/Props/prefab_sarcophagus_plate_sculpt.prefab",
                cryptDecorGrp,
                new Vector3(-102.32f, playerCoffinRimTopY - 0.015f, -0.84f),
                Vector3.right,
                16f,
                targetLengthMeters: 2.42f,
                targetHeightMeters: 0.17f,
                targetWidthMeters: 1.02f,
                withCollider: true,
                customObjName: "玩家主石棺半推开的同尺寸浮雕石棺盖");

            // 主石棺两级祭台四角融蜡白烛群与祭祀灰瓮（严守祭台外侧地面与一级台角，零穿插）
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_01.prefab", cryptDecorGrp, new Vector3(-100.22f, -8.95f,  0.88f), Quaternion.Euler(0f,  25f, 0f), Vector3.one * 1.18f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_03.prefab", cryptDecorGrp, new Vector3(-100.24f, -8.95f, -1.88f), Quaternion.Euler(0f, -35f, 0f), Vector3.one * 1.16f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_02.prefab", cryptDecorGrp, new Vector3(-103.85f, -8.82f,  0.96f), Quaternion.Euler(0f, 110f, 0f), Vector3.one * 1.12f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_vases_batch_01.prefab", cryptDecorGrp, new Vector3(-103.88f, -8.82f, -1.96f), Quaternion.Euler(0f,  42f, 0f), Vector3.one * 0.88f, 0.02f, true);

            // (B) 西后墙内凹哥特尖拱神龛（台面Y=-8.32m）：披风低首守墓石像与神龛白烛群
            PlacePrefabScaledToHeight(
                GY + "Prefabs/Props/prefab_death_statue.prefab",
                cryptDecorGrp,
                new Vector3(-104.88f, -8.32f, -0.50f),
                Quaternion.Euler(0f, 90f, 0f),
                2.35f,
                1.02f,
                0.02f,
                true,
                "地下墓室西壁龛守墓披风石像");
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_01.prefab", cryptDecorGrp, new Vector3(-104.62f, -8.32f, -1.28f), Quaternion.Euler(0f,  75f, 0f), Vector3.one * 1.28f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_03.prefab", cryptDecorGrp, new Vector3(-104.62f, -8.32f,  0.28f), Quaternion.Euler(0f, 105f, 0f), Vector3.one * 1.28f, 0.01f, false);

            // (C) 南北两侧六座加深至1.35m台面的内凹哥特壁龛（台面Y=-8.44m，北台座Z=+3.84..+5.19m中心+4.515m，南台座Z=-6.19..-4.84m中心-5.515m）：
            //     所有封存石棺统一校准为长2.32m×宽0.92m×高0.82m，沿东西墙向（Vector3.right）顺放正中，前后距台沿与后墙各留21.5cm安全净距，100%零悬空、零入墙！
            (string prefab, Vector3 bottomCenter, float flipYaw, string name)[] alcoveSarcophagi =
            {
                (GY + "Prefabs/Props/prefab_sarcophagus_stone_knight.prefab", new Vector3(-102.00f, -8.44f,  4.515f),   0f, "北一壁龛_骑士浮雕封存石棺"),
                (GY + "Prefabs/Props/prefab_sarcophagus_05.prefab",           new Vector3(-102.00f, -8.44f, -5.515f), 180f, "南一壁龛_雕花封存石棺"),
                (GY + "Prefabs/Props/prefab_sarcophagus_09.prefab",           new Vector3( -97.35f, -8.44f,  4.515f),   0f, "北二壁龛_古铭文封存石棺"),
                (GY + "Prefabs/Props/prefab_sarcophagus_17.prefab",           new Vector3( -97.35f, -8.44f, -5.515f), 180f, "南二壁龛_裂纹封存石棺"),
                (GY + "Prefabs/Props/prefab_sarcophagus_02.prefab",           new Vector3( -92.64f, -8.44f,  4.515f),   0f, "北三壁龛_厚盖封存石棺"),
                (GY + "Prefabs/Props/prefab_sarcophagus_24.prefab",           new Vector3( -92.64f, -8.44f, -5.515f), 180f, "南三壁龛_沧桑封存石棺")
            };
            for (int sIdx = 0; sIdx < alcoveSarcophagi.Length; sIdx++)
            {
                var sp = alcoveSarcophagi[sIdx];
                PlaceMetricAlignedSarcophagus(
                    sp.prefab,
                    cryptDecorGrp,
                    sp.bottomCenter,
                    Vector3.right,
                    sp.flipYaw,
                    targetLengthMeters: 2.32f,
                    targetHeightMeters: 0.82f,
                    targetWidthMeters: 0.92f,
                    withCollider: true,
                    customObjName: sp.name);
            }

            // 壁龛台座两端空余0.7m石阶处点缀融蜡白烛，附壁柱墩脚下布置骨灰陶瓮与倚坐古骸（移除原先右下前景突兀的橘黄色碎木片堆）
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_02.prefab",   cryptDecorGrp, new Vector3(-98.82f, -8.44f,  4.48f), Quaternion.Euler(0f, 160f, 0f), Vector3.one * 1.05f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_04.prefab",   cryptDecorGrp, new Vector3(-91.18f, -8.44f,  4.48f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 1.05f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_02.prefab",   cryptDecorGrp, new Vector3(-98.82f, -8.44f, -5.48f), Quaternion.Euler(0f,  20f, 0f), Vector3.one * 1.05f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_vases_batch_02.prefab",  cryptDecorGrp, new Vector3(-95.85f, -8.95f,  3.42f), Quaternion.Euler(0f, 135f, 0f), Vector3.one * 0.92f, 0.02f, true);
            PlaceAlignedPrefab(DFE + "Props/SM_vases_batch_03.prefab",  cryptDecorGrp, new Vector3(-95.90f, -8.95f, -4.42f), Quaternion.Euler(0f,  38f, 0f), Vector3.one * 0.92f, 0.02f, true);
            PlaceAlignedPrefab(DFE + "Props/SM_skeleton_sitting.prefab", cryptDecorGrp, new Vector3(-94.92f, -8.95f, -3.96f), Quaternion.Euler(0f,  12f, 0f), Vector3.one * 1.16f, 0.02f, false, "墓室南柱脚倚靠古骸");

            // 四座附壁柱旁立式锻铁多枝烛台与地面白烛簇
            (float cx, float cz, float yaw)[] cryptCandelabras =
            {
                (-99.78f,  3.35f, 180f),
                (-99.78f, -4.35f,   0f),
                (-94.92f,  3.35f, 180f),
                (-94.92f, -4.35f,   0f)
            };
            for (int c = 0; c < cryptCandelabras.Length; c++)
            {
                var cc = cryptCandelabras[c];
                PlaceAlignedPrefab(DFE + "Props/SM_candelabra.prefab", cryptDecorGrp, new Vector3(cc.cx, -8.95f, cc.cz), Quaternion.Euler(0f, cc.yaw, 0f), Vector3.one * 1.28f, 0.01f, true);
                PlaceAlignedPrefab(DFE + "Props/SM_candle_set_04.prefab", cryptDecorGrp, new Vector3(cc.cx + 0.28f, -8.95f, cc.cz + (cc.cz > -0.5f ? -0.22f : 0.22f)), Quaternion.Euler(0f, c * 71f, 0f), Vector3.one * 1.10f, 0.01f, false);
            }

            // (D) 东端尖拱阶梯门洞两侧对称石座青铜余烬火盆（烘托走出地下墓室迈向光明石阶的仪式感）
            foreach (float bZ in new[] { 2.85f, -3.85f })
            {
                GameObject sockleGo = PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sockle.prefab", cryptDecorGrp, new Vector3(-90.68f, -8.95f, bZ), Quaternion.identity, new Vector3(0.84f, 0.86f, 0.84f), 0.04f, true);
                float brazierTopY = -7.88f;
                if (sockleGo != null && TryComputeMeshWorldBounds(sockleGo, out Bounds sb))
                {
                    brazierTopY = sb.max.y - 0.01f;
                }
                PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_goblet_fire.prefab", cryptDecorGrp, new Vector3(-90.68f, brazierTopY, bZ), Quaternion.identity, Vector3.one * 0.94f, 0.01f, true);
            }

            // 将墓室内所有石棺、神像、基座与墓碑统一风化为阴冷深灰地下墓穴石材色调，杜绝暖黄或纯白材质跳色
            ApplyElevationWeatheringToHierarchy(cryptDecorGrp.gameObject, "DeepAshenBirthCrypt", -8.95f);

            // 阶梯甬道两侧对称壁挂火炬
            PlaceAlignedPrefab(GE + "SM_torch_01a.prefab", root, new Vector3(-84.3f, -3.65f, -2.88f), Quaternion.identity, Vector3.one * 1.12f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_torch_01a.prefab", root, new Vector3(-84.3f, -3.65f,  1.88f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.12f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_torch_01a.prefab", root, new Vector3(-78.6f, -0.45f, -2.88f), Quaternion.identity, Vector3.one * 1.12f, 0.0f, false);
            PlaceAlignedPrefab(GE + "SM_torch_01a.prefab", root, new Vector3(-78.6f, -0.45f,  1.88f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.12f, 0.0f, false);

            // 墓室冷暖对比照明：主石棺白烛柔光 + 门洞双火盆暖金光 + 拱顶幽蓝冷灰漫射补光（使两侧六座壁龛石棺与尖拱石肋清晰立体）
            CreateWarmPointLight(root, "地下墓室玩家觉醒主石棺烛群柔光", new Vector3(-101.6f, -6.9f, -0.50f), 13.5f, 1.85f, new Color(1.00f, 0.78f, 0.52f));
            CreateWarmPointLight(root, "地下墓室拱顶阴冷环境漫射补光",   new Vector3(-97.2f,  -3.6f, -0.50f), 18.0f, 1.25f, new Color(0.62f, 0.70f, 0.82f));
            CreateWarmPointLight(root, "地下墓室东门洞双火盆暖光",       new Vector3(-91.2f,  -6.2f, -0.50f), 14.5f, 2.35f, new Color(1.00f, 0.68f, 0.34f));
            CreateWarmPointLight(root, "地下阶梯中段火炬暖光",           new Vector3(-81.5f,  -1.8f, -0.50f), 14.0f, 1.85f, new Color(0.98f, 0.70f, 0.38f));

            // 2. 地下石阶已由cryptShell内的34级一体整石台阶精准生成（零段间重叠！），仅在门洞平地X=-72.3..-69.6铺设过渡古石板
            PlaceGraveyardFlagstonesAlongPolyline(
                new[] { new Vector3(-72.2f, 0.865f, -0.5f), new Vector3(-69.6f, 0.868f, -0.5f) },
                root,
                2.25f,
                1.55f);

            var stairRamp = new GameObject("地下墓室石阶平顺行走碰撞坡");
            stairRamp.transform.SetParent(root, false);
            stairRamp.transform.position = new Vector3(-81.1f, -4.08f, -0.5f);
            stairRamp.transform.rotation = Quaternion.Euler(0f, 0f, 29.98f);
            var rampBox = stairRamp.AddComponent<BoxCollider>();
            rampBox.size = new Vector3(19.6f, 0.22f, 4.95f);

            // =========================================================================
            // 概念图3核心修正：单座正置哥特尖拱外门框 + 无重叠外展扶壁柱与挡土翼墙（彻底移除内层重复门框及与扶壁柱重叠的Pillar柱！）
            // =========================================================================
            var portalGrp = CreateChildGroup(root, "西山正置哥特尖拱墓门与青苔岩壁无缝嵌合_概念图3");
            Vector3 pCenter = new Vector3(-70.18f, 0.85f, -0.5f);
            Vector3 pWallTangent = Vector3.forward;
            Vector3 pOutNormal = Vector3.right;

            GameObject outerArch = PlaceWallSegment(GE + "SM_Wallkit_Gate_01a.prefab", portalGrp, pCenter, pWallTangent, new Vector3(1.25f, 0.92f, 0.90f), 0.12f, true, "墓门外层正置哥特尖拱");

            // 门框两侧1:1等比无拉伸阶梯扶壁柱与阶梯坍塌挡土翼墙（彻底消除纵向拉伸SM_ButtressPier与横向压缩0.42倍SM_Wall_8x8_Broken！）
            CreateRuinedOuterButtressPier(portalGrp, "墓门南侧等比阶梯扶壁柱", "CryptPortalSouthPier", pCenter - pWallTangent * 2.68f - pOutNormal * 0.12f, Quaternion.LookRotation(pOutNormal, Vector3.up), totalHeight: 5.35f, ruinCapMode: 1);
            CreateRuinedOuterButtressPier(portalGrp, "墓门北侧等比阶梯扶壁柱", "CryptPortalNorthPier", pCenter + pWallTangent * 2.68f - pOutNormal * 0.12f, Quaternion.LookRotation(pOutNormal, Vector3.up), totalHeight: 5.65f, ruinCapMode: 0);
            CreateSteppedRuinedWingWall(portalGrp, "墓门南侧阶梯崩塌挡土残翼", "CryptPortalSouthWing", new Vector3(-70.58f, 0.85f, -3.28f), Vector3.back, totalLength: 2.85f, highEndY: 4.85f, lowEndY: 1.95f, wallThickness: 0.64f, seed: 401);
            CreateSteppedRuinedWingWall(portalGrp, "墓门北侧阶梯崩塌挡土残翼", "CryptPortalNorthWing", new Vector3(-70.58f, 0.85f, 2.28f), Vector3.forward, totalLength: 2.85f, highEndY: 5.15f, lowEndY: 2.15f, wallThickness: 0.64f, seed: 402);
            ApplyElevationWeatheringToHierarchy(portalGrp.gameObject, "PatioPos085", 0.85f);

            PlaceAlignedPrefab(GE + "SM_torch_01a.prefab", portalGrp, new Vector3(-73.4f, 2.25f, -2.35f), Quaternion.identity, Vector3.one * 1.15f, 0.0f, false);
            CreateWarmPointLight(portalGrp, "墓门内侧左侧壁火把暖光", new Vector3(-73.0f, 2.45f, -1.70f), 9.5f, 2.8f, new Color(1.0f, 0.62f, 0.25f));

            // 实测门框顶高与Z轴外缘，沿门楣上方及左右两侧叠砌4K扫描青苔巨石（严格保持在门框外缘以外，零穿插重叠！）
            float archTopY = 6.05f;
            float archMinZ = -2.95f;
            float archMaxZ = 1.95f;
            float archBackX = -70.72f;
            if (outerArch != null && TryComputeMeshWorldBounds(outerArch, out Bounds archB))
            {
                archTopY = archB.max.y;
                archMinZ = archB.min.z - 0.08f;
                archMaxZ = archB.max.z + 0.08f;
                archBackX = Mathf.Min(-70.64f, archB.min.x + 0.22f);
            }

            // 按确认的图2西墓门概念图：用高模层理山岩与棱角岩块紧贴门楣及两侧阶梯残翼背侧完整包覆外露圆柱通道，门框正面与阶梯内部零穿模
            EnvelopWestCryptExposedBarrelVaultWithCliffRocks(portalGrp, archTopY, archMinZ, archMaxZ, archBackX);

            // 门楣背侧岩缝与两肩攀附的扭曲细枯根，自然柔化山岩与哥特石门楣的交界线
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", portalGrp, new Vector3(archBackX - 0.08f, archTopY + 0.16f, -0.35f), Quaternion.Euler(18f, 92f, -8f), Vector3.one * 0.72f, 0.0f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", portalGrp, new Vector3(-70.35f, archTopY + 0.22f, 1.55f), Quaternion.Euler(14f, 90f, -12f), Vector3.one * 0.78f, 0.0f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", portalGrp, new Vector3(-70.42f, 4.15f, -2.72f), Quaternion.Euler(8f, 85f, 15f), Vector3.one * 0.78f, 0.0f, false);

            // 西侧出生平台地面：摒弃惨白浴室方砖，全部改铺深冷灰不规则裂纹墓园古石板（1:1对应概念图1前景地面质感！）
            for (float pz = -7.8f; pz <= 3.6f; pz += 2.3f)
            {
                PlaceGraveyardFlagstonesAlongPolyline(
                    new[] { new Vector3(-70.2f, 0.87f, pz), new Vector3(-58.2f, 0.87f, pz) },
                    root,
                    2.45f,
                    2.15f);
            }
            PlaceAlignedPrefab(GE + "SM_Stairs_02a.prefab", root, new Vector3(-57.6f, 0.0f, -0.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.85f, 0.68f, 1.25f), 0.06f, true, "西平台下谷宽石阶");

            // 概念图1右下前景右侧矮石护墙 + 左前景干砌矮石墙与三块歪斜古墓碑
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", root, new Vector3(-68.2f, 0.85f, 3.2f), Vector3.forward, new Vector3(0.95f, 1.05f, 0.95f), 0.18f);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", root, new Vector3(-60.2f, 0.85f, -4.8f), Vector3.forward, new Vector3(1.15f, 1.12f, 1.12f), 0.16f, false, "西平台原素瓶横向干砌矮墙");
            PlaceAlignedPrefab(GE + "SM_Grave_02a.prefab", root, new Vector3(-60.6f, 0.85f, -2.9f), Quaternion.Euler(0f, -90f, 3f), Vector3.one * 0.95f, 0.08f);
            PlaceAlignedPrefab(DFE + "Props/SM_skeleton_sitting.prefab", root, new Vector3(-61.1f, 0.86f, -4.9f), Quaternion.Euler(0f, -95f, 0f), Vector3.one * 1.22f, 0.02f, false, "西平台原素瓶坐姿骷髅");
            SpawnScenePickup(
                root,
                "原素瓶拾取点_西侧矮墙",
                new Vector3(-61.4f, 1.32f, -4.9f),
                "Assets/Data/Inventory/EstusFlask_Test.asset",
                1,
                "coa_estus_flask_patio_01",
                new Color(1f, 0.80f, 0.28f));

            // 概念图1左下前景干砌矮石墙 + 3座圆拱顶风化墓碑 + V字岩缝双枯木与盘根 + 尽头倚坐干尸冷白遗魂
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", root, new Vector3(-62.8f, 0.85f, -8.2f), new Vector3(-0.45f, 0f, -0.89f), Vector3.one * 1.05f, 0.16f);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_Grave_1.prefab", root, new Vector3(-62.2f, 0.85f, -7.6f), Quaternion.Euler(-4f, -45f, 6f), Vector3.one * 0.95f, 0.08f);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_Grave_3.prefab", root, new Vector3(-63.6f, 0.85f, -9.0f), Quaternion.Euler(6f, -55f, -8f), Vector3.one * 0.92f, 0.08f);
            PlaceAlignedPrefab(GE + "SM_Grave_03a.prefab", root, new Vector3(-64.6f, 0.85f, -9.8f), Quaternion.Euler(10f, -35f, -14f), Vector3.one * 0.95f, 0.08f);
            PlaceAlignedPrefab(GE + "SM_Grave_02a.prefab", root, new Vector3(-68.2f, 0.85f, -4.6f), Quaternion.Euler(4f, 15f, -6f), Vector3.one * 0.92f, 0.08f);

            PlaceGraveyardFlagstonesAlongPolyline(SouthSoulAlcovePolyline, root, 1.55f, 1.8f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", root, new Vector3(-65.0f, 1.15f, -14.8f), Quaternion.Euler(0f, 45f, 8f), Vector3.one * 0.92f, 0.45f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", root, new Vector3(-71.8f, 1.35f, -15.8f), Quaternion.Euler(0f, -65f, -10f), Vector3.one * 0.96f, 0.45f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(-71.8f, 2.2f, -17.8f), Quaternion.Euler(12f, 95f, 0f), Vector3.one * 1.18f, 0.1f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", root, new Vector3(-65.5f, 2.0f, -16.8f), Quaternion.Euler(8f, -85f, 0f), Vector3.one * 1.12f, 0.1f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_skeleton_sitting.prefab", root, new Vector3(-70.2f, 1.42f, -23.2f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.25f, 0.02f, false, "南侧岩缝死胡同遗骸");
            SpawnScenePickup(
                root,
                "遗魂拾取点_南侧岩缝死胡同",
                new Vector3(-70.0f, 1.85f, -22.6f),
                "Assets/Data/Inventory/UpgradeStone_Test.asset",
                1,
                "coa_south_soul_alcove_01",
                new Color(0.92f, 0.97f, 1.0f));
        }

        /// <summary>
        /// 按用户确认的西墓门概念图，在墓门外层哥特尖拱门楣与两侧阶梯残翼背侧排布高模层理山岩与多折面棱角岩块，
        /// 完整掩埋X=-75.4..-70.7区间外露的半圆柱地下甬道拱壳；同时对每块岩石执行包围盒边界钳制，确保门框正面、门楣顶缘与内部石阶通道零穿模。
        /// </summary>
        private static void EnvelopWestCryptExposedBarrelVaultWithCliffRocks(
            Transform portalGrp,
            float archTopY,
            float archMinZ,
            float archMaxZ,
            float archBackX)
        {
            Material coldSlateMat = GetOrCreateSculptedCliffModuleMaterial();

            void ApplyColdSlateMaterial(GameObject go)
            {
                if (go == null)
                {
                    return;
                }
                foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = coldSlateMat;
                }
            }

            // 1. 门楣正后方紧贴檐口背面的三组层理雕刻山岩帽（底界严格高于内部阶梯拱顶内壁Y=5.96m，东界严格退于门楣背面archBackX-0.08m；移除原先门楣上缘会投下三道暗黑矩形槽影的独立悬挑方块）
            (string prefab, Vector3 pos, Vector3 euler, Vector3 scale)[] lintelBackRocks =
            {
                (DFE + "Nature/SM_cliff_02.prefab", new Vector3(-73.15f, archTopY + 2.55f, -0.50f), new Vector3(4f,  92f, -3f), new Vector3(0.76f, 0.56f, 0.84f)),
                (DFE + "Nature/SM_cliff_01.prefab", new Vector3(-72.85f, archTopY + 2.35f, -2.65f), new Vector3(-3f, 78f,  4f), new Vector3(0.68f, 0.54f, 0.72f)),
                (DFE + "Nature/SM_cliff_03.prefab", new Vector3(-72.85f, archTopY + 2.40f,  1.65f), new Vector3(3f, 104f, -4f), new Vector3(0.68f, 0.54f, 0.72f))
            };
            float minSafeOverVaultY = Mathf.Max(5.96f, archTopY - 0.06f);
            float maxSafeOverVaultX = Mathf.Min(-70.78f, archBackX - 0.08f);

            for (int i = 0; i < lintelBackRocks.Length; i++)
            {
                var spec = lintelBackRocks[i];
                GameObject rock = PlaceAlignedPrefab(
                    spec.prefab,
                    portalGrp,
                    spec.pos,
                    Quaternion.Euler(spec.euler),
                    spec.scale,
                    0.0f,
                    true,
                    $"墓门嵌合岩_门楣背侧层岩帽_{i + 1}");
                ApplyColdSlateMaterial(rock);
                if (rock != null && TryComputeMeshWorldBounds(rock, out Bounds rb))
                {
                    Vector3 shift = Vector3.zero;
                    if (rb.min.y < minSafeOverVaultY)
                    {
                        shift.y = minSafeOverVaultY - rb.min.y;
                    }
                    if (rb.max.x > maxSafeOverVaultX)
                    {
                        shift.x = maxSafeOverVaultX - rb.max.x;
                    }
                    rock.transform.position += shift;
                }
            }

            // 2. 南北两翼紧贴阶梯崩塌挡土残翼背侧（X<=-70.92m）与圆柱甬道外侧壁（Z<=-3.18m / Z>=+2.18m）的包覆山肩，彻底掩埋两侧圆拱腰部且绝不侵入5m净宽通道
            (string prefab, bool isSouth, Vector3 pos, Vector3 euler, Vector3 scale)[] flankShoulders =
            {
                (DFE + "Nature/SM_cliff_02.prefab", true,  new Vector3(-73.05f, 4.10f, -5.05f), new Vector3(0f,  76f, -3f), new Vector3(0.68f, 0.72f, 0.66f)),
                (DFE + "Nature/SM_cliff_03.prefab", true,  new Vector3(-72.65f, 2.85f, -4.55f), new Vector3(4f, 112f,  2f), new Vector3(0.56f, 0.54f, 0.56f)),
                (DFE + "Nature/SM_cliff_02.prefab", false, new Vector3(-73.05f, 4.20f,  4.05f), new Vector3(0f, 104f,  3f), new Vector3(0.68f, 0.74f, 0.66f)),
                (DFE + "Nature/SM_cliff_01.prefab", false, new Vector3(-72.65f, 2.90f,  3.55f), new Vector3(-3f, 68f, -2f), new Vector3(0.56f, 0.55f, 0.56f))
            };
            float maxFlankEastX = Mathf.Min(-70.92f, archBackX - 0.20f);
            float maxSouthFlankZ = Mathf.Min(-3.18f, archMinZ - 0.16f);
            float minNorthFlankZ = Mathf.Max(2.18f, archMaxZ + 0.16f);

            for (int f = 0; f < flankShoulders.Length; f++)
            {
                var fs = flankShoulders[f];
                GameObject flank = PlaceAlignedPrefab(
                    fs.prefab,
                    portalGrp,
                    fs.pos,
                    Quaternion.Euler(fs.euler),
                    fs.scale,
                    0.0f,
                    true,
                    $"墓门嵌合岩_{(fs.isSouth ? "南" : "北")}翼包覆山肩_{f + 1}");
                ApplyColdSlateMaterial(flank);
                if (flank != null && TryComputeMeshWorldBounds(flank, out Bounds fb))
                {
                    Vector3 shift = Vector3.zero;
                    if (fb.max.x > maxFlankEastX)
                    {
                        shift.x = maxFlankEastX - fb.max.x;
                    }
                    if (fs.isSouth && fb.max.z > maxSouthFlankZ)
                    {
                        shift.z = maxSouthFlankZ - fb.max.z;
                    }
                    else if (!fs.isSouth && fb.min.z < minNorthFlankZ)
                    {
                        shift.z = minNorthFlankZ - fb.min.z;
                    }
                    flank.transform.position += shift;
                }
            }
        }

        /// <summary>在平顶哥特花窗石墙（SM_WindowWall）上方叠砌参差残破块石垛与散落断砖，彻底消除平直呆板的墙顶横线。</summary>
        private static void CrownWindowWallWithBrokenMasonry(Transform parent, GameObject wallInst, Vector3 wallTangentXZ, int seed)
        {
            if (wallInst == null || !TryComputeMeshWorldBounds(wallInst, out Bounds wb))
            {
                return;
            }
            Vector3 tang = new Vector3(wallTangentXZ.x, 0f, wallTangentXZ.z).normalized;
            float span = Mathf.Max(wb.size.x, wb.size.z);
            float topY = wb.max.y - 0.16f;
            Vector3 topCenter = new Vector3(wb.center.x, topY, wb.center.z);

            // 叠放一段窄壁厚残损石垛（SM_Wall_8x8_Broken_01d本身自带参差崩裂石块轮廓）
            PlaceWallSegment(
                GE + "SM_Wall_8x8_Broken_01d.prefab",
                parent,
                topCenter - tang * (span * 0.12f),
                tang,
                new Vector3(0.42f, 0.36f, Mathf.Clamp(span / 13.5f, 0.38f, 0.68f)),
                0.12f);

            string[] bricks =
            {
                GE + "SM_Brick_02a.prefab",
                GE + "SM_Brick_07a.prefab",
                GE + "SM_Brick_10a.prefab",
                GE + "SM_Brick_13a.prefab"
            };
            for (int k = 0; k < 3; k++)
            {
                float offset = Mathf.Lerp(-span * 0.36f, span * 0.36f, (k + 0.3f) / 3f);
                Vector3 bp = topCenter + tang * offset + new Vector3(0f, (k == 1 ? 0.32f : 0.08f), 0f);
                Quaternion rot = Quaternion.LookRotation(tang, Vector3.up) * Quaternion.Euler(0f, (seed * 37 + k * 90) % 360, 0f);
                PlaceAlignedPrefab(bricks[(seed + k) % bricks.Length], parent, bp, rot, Vector3.one * 1.18f, 0.04f, false);
            }
        }

        /// <summary>在四面围合的无顶哥特残殿内部铺设破损裂纹石地砖、坍塌石块堆、蔓生常春藤与歪斜残碑，确保高空俯视与室内穿行均呈现真实立体废墟细节。</summary>
        private static void PopulateRuinedInteriorFloorAndRubble(Transform parent, Vector3 minXZ, Vector3 maxXZ, int seed)
        {
            float cx = (minXZ.x + maxXZ.x) * 0.5f;
            float cz = (minXZ.z + maxXZ.z) * 0.5f;
            float sx = Mathf.Abs(maxXZ.x - minXZ.x);
            float sz = Mathf.Abs(maxXZ.z - minXZ.z);

            // 铺设破损古石板基底，保留局部青苔草皮外露
            PlaceGraveyardFlagstonesAlongPolyline(
                new[] { new Vector3(minXZ.x + 1.4f, 0.03f, cz - sz * 0.18f), new Vector3(maxXZ.x - 1.4f, 0.03f, cz - sz * 0.18f) },
                parent,
                2.05f,
                2.35f);
            PlaceGraveyardFlagstonesAlongPolyline(
                new[] { new Vector3(minXZ.x + 1.8f, 0.03f, cz + sz * 0.18f), new Vector3(maxXZ.x - 1.8f, 0.03f, cz + sz * 0.18f) },
                parent,
                1.85f,
                2.65f);

            // 墙角坍塌石砾堆与坠落哥特石构件
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", parent, new Vector3(minXZ.x + 2.1f, 0.04f, maxXZ.z - 1.9f), Quaternion.Euler(0f, (seed * 41) % 360, 0f), Vector3.one * 0.96f, 0.06f);
            PlaceAlignedPrefab(GE + "SM_Debris_02a.prefab", parent, new Vector3(maxXZ.x - 2.2f, 0.04f, minXZ.z + 1.8f), Quaternion.Euler(0f, (seed * 83) % 360, 0f), Vector3.one * 1.02f, 0.04f);
            PlaceAlignedPrefab(GE + "SM_Chunk_01a.prefab", parent, new Vector3(cx - sx * 0.18f, 0.05f, maxXZ.z - 1.7f), Quaternion.Euler(8f, (seed * 59) % 360, -6f), Vector3.one * 0.85f, 0.08f);
            PlaceAlignedPrefab(GE + "SM_Chunk_03a.prefab", parent, new Vector3(cx + sx * 0.20f, 0.05f, minXZ.z + 1.7f), Quaternion.Euler(-6f, (seed * 113) % 360, 10f), Vector3.one * 0.88f, 0.08f);
            PlaceAlignedPrefab(GE + "SM_Grave_04a.prefab", parent, new Vector3(cx, 0.02f, cz + 0.4f), Quaternion.Euler(12f, (seed * 29) % 360 - 180f, -8f), Vector3.one * 0.92f, 0.10f);
            PlaceAlignedPrefab(FT + "prefab_Trial_grass_03_3.prefab", parent, new Vector3(cx - 1.2f, 0.02f, cz - 0.5f), Quaternion.Euler(0f, seed * 31f, 0f), Vector3.one * 1.12f, 0.04f, false);
        }

        /// <summary>
        /// 按区域A2与区域B1四张3D同步概念图1:1构建中央浅水石地哥特废墟群与南缘下沉悬崖环线：
        /// 1. 全局浅水石地铺装：深冷灰破损湿石板 + 阴云天光镜面反射浅雨水洼，彻底消除绿草坪；
        /// 2. 北侧全尺寸无顶哥特大殿（X=-47.0..-24.5, Z=+5.5..+17.5）：西向陡峭三角山墙 + 单座辐条玫瑰圆窗 + 通地大尖拱主门 + 3跨11m高透空花窗侧墙 + 南北双侧各4座带尖塔飞扶壁 + 东侧独立残损圣坛尖拱墙；
        /// 3. 南侧全尺寸4跨尖拱回廊（X=-48.5..-22.5, Z=-10.2）+ 18m高实心底座双扶壁无顶残损哥特钟楼（X=-22.1..-15.3）+ 连续无门洞2.4m干砌实心挡土石墙（Z=-11.2）；
        /// 4. 区域A2下沉2.40m临渊积水石台地（X=-56.2..-8.8, Z=-11.2..-28.4）：西侧北向南下沉直跑石阶（X=-52.7）+ 东侧南向北回升直跑石阶（X=-11.9，位于钟楼与东南挡山之间）+ 3座独立残损哥特尖拱门 + 倾倒圆柱残段、歪碑、枯树与崖边拾取魂光。
        /// </summary>
        private static void BuildBlock2GothicRuinsValley(Transform root)
        {
            Material wetSlateFloorMat = GetOrCreateWetDarkSlateFloorMaterial();
            Material coldRimRockMat = GetOrCreateSculptedCliffModuleMaterial();

            // 0. 上层谷地（Y=0.0m）深冷灰裂纹古石板散铺与阴云镜面浅水池（彻底移除SM_Floor_16x16方形破洞板，杜绝挡土墙顶悬挑板与重叠缺口！）
            var floorGrp = CreateChildGroup(root, "区域B1上层谷地湿石板与镜面浅雨水层");
            Vector3[] valleyRoadCenter = { new Vector3(-56.5f, 0.025f, -0.5f), new Vector3(17.5f, 0.025f, -0.5f) };
            Vector3[] valleyRoadNorthEdge = { new Vector3(-55.0f, 0.022f, 1.35f), new Vector3(16.5f, 0.022f, 1.35f) };
            Vector3[] valleyRoadSouthEdge = { new Vector3(-55.0f, 0.022f, -2.35f), new Vector3(16.5f, 0.022f, -2.35f) };
            Vector3[] cloisterTerraceStrip = { new Vector3(-48.5f, 0.022f, -6.8f), new Vector3(-22.8f, 0.022f, -6.8f) };
            Vector3[] cloisterWalkStrip = { new Vector3(-48.0f, 0.022f, -9.2f), new Vector3(-23.2f, 0.022f, -9.2f) };
            PlaceGraveyardFlagstonesAlongPolyline(valleyRoadCenter, floorGrp, 2.65f, 2.15f);
            PlaceGraveyardFlagstonesAlongPolyline(valleyRoadNorthEdge, floorGrp, 1.85f, 2.40f);
            PlaceGraveyardFlagstonesAlongPolyline(valleyRoadSouthEdge, floorGrp, 1.85f, 2.40f);
            PlaceGraveyardFlagstonesAlongPolyline(cloisterTerraceStrip, floorGrp, 2.15f, 2.35f);
            PlaceGraveyardFlagstonesAlongPolyline(cloisterWalkStrip, floorGrp, 1.75f, 2.45f);

            // 上层中央石道、回廊前院、大殿室内及北侧7m退让缓冲沟的有机镜面浅雨水片（Y=+0.038m）
            CreateOrganicShallowWaterSheet(floorGrp, "中央主石道镜面浅雨水_西段", "AreaB1_RoadWest", new Vector3(-39.5f, 0f, -1.2f), Quaternion.identity, new Vector2(31.0f, 12.5f), 0.038f, 6101, 0.14f);
            CreateOrganicShallowWaterSheet(floorGrp, "中央主石道镜面浅雨水_东段", "AreaB1_RoadEast", new Vector3(-5.5f, 0f, -0.5f), Quaternion.identity, new Vector2(36.0f, 10.5f), 0.038f, 6102, 0.12f);
            CreateOrganicShallowWaterSheet(floorGrp, "北侧无顶大殿室内镜面浅雨水", "AreaB1_NavePool", new Vector3(-35.8f, 0f, 11.5f), Quaternion.identity, new Vector2(21.0f, 10.2f), 0.038f, 6103, 0.10f);
            CreateOrganicShallowWaterSheet(floorGrp, "北岩壁前7米缓冲沟积水洼", "AreaB1_NorthTrench", new Vector3(-28.0f, 0f, 21.2f), Quaternion.identity, new Vector2(46.0f, 5.8f), 0.038f, 6104, 0.15f);

            // =========================================================================
            // 1. 区域B1北侧核心：四图100%同款全尺寸无顶哥特大教堂废墟（X=-47.0..-24.5, Z=+5.5..+17.5）
            // =========================================================================
            var northCathedral = CreateChildGroup(root, "区域B1北侧全尺寸玫瑰圆窗飞扶壁无顶哥特大殿");
            PopulateRuinedInteriorFloorAndRubble(northCathedral, new Vector3(-46.2f, 0f, 6.4f), new Vector3(-25.2f, 0f, 16.6f), 101);

            // 1a. 西向正立面（X=-47.0，总宽12.0m跨Z=+5.5..+17.5，朝西正对出生石台）：
            // 通地高挑中央尖拱主门（SM_arch_03高9.4m）+ 左右窄尖窗侧翼（SM_Window_02a）+ 上方单座大型辐条玫瑰圆窗 + 17.2m陡峭哥特三角山墙！
            PlacePrefabScaledToHeight(
                DFE + "Modular Pieces/SM_arch_03.prefab",
                northCathedral,
                new Vector3(-47.05f, 0.0f, 11.50f),
                Quaternion.Euler(0f, -90f, 0f),
                9.60f,
                1.18f,
                0.08f,
                true,
                "大殿西立面中央通地高尖拱主门");

            // 左右两侧窄尖拱花窗翼墙（Z=+7.25与Z=+15.75）及四角高耸阶梯束柱与哥特尖塔针
            PlaceWallSegment(GE + "SM_WindowWall_02a.prefab", northCathedral, new Vector3(-47.0f, 0.0f, 7.30f), Vector3.forward, new Vector3(0.88f, 0.96f, 0.45f), 0.14f);
            PlaceWallSegment(GE + "SM_WindowWall_02a.prefab", northCathedral, new Vector3(-47.0f, 0.0f, 15.70f), Vector3.forward, new Vector3(0.88f, 0.98f, 0.45f), 0.14f);
            PlaceAlignedPrefab(GE + "SM_ButtressPier_01a.prefab", northCathedral, new Vector3(-47.35f, 0.0f, 9.15f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.68f, 2.35f, 0.95f), 0.10f);
            PlaceAlignedPrefab(GE + "SM_ButtressPier_01a.prefab", northCathedral, new Vector3(-47.35f, 0.0f, 13.85f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.68f, 2.35f, 0.95f), 0.10f);
            PlaceAlignedPrefab(GE + "SM_ButtressPier_01a.prefab", northCathedral, new Vector3(-47.25f, 0.0f, 5.55f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.75f, 2.38f, 0.95f), 0.10f);
            PlaceAlignedPrefab(GE + "SM_ButtressPier_01a.prefab", northCathedral, new Vector3(-47.25f, 0.0f, 17.45f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.75f, 2.38f, 0.95f), 0.10f);
            PlaceAlignedPrefab(GE + "SM_PinnacleSingle_01a.prefab", northCathedral, new Vector3(-47.25f, 10.6f, 5.55f), Quaternion.identity, new Vector3(0.62f, 0.56f, 0.62f), 0.05f);
            PlaceAlignedPrefab(GE + "SM_PinnacleSingle_01a.prefab", northCathedral, new Vector3(-47.25f, 10.6f, 17.45f), Quaternion.identity, new Vector3(0.62f, 0.60f, 0.62f), 0.05f);

            // 中央尖拱门上方唯一一座双面镂空辐条玫瑰圆窗（Z=11.5, Y=8.9..14.4m）与陡峭三角石山墙（峰顶达+17.4m）
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_cathedral_window_round.prefab", northCathedral, new Vector3(-47.18f, 8.65f, 11.50f), Vector3.forward, new Vector3(0.66f, 0.56f, 0.66f), 0.0f);
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_cathedral_window_round.prefab", northCathedral, new Vector3(-46.82f, 8.65f, 11.50f), Vector3.back, new Vector3(0.66f, 0.56f, 0.66f), 0.0f);
            CreateGothicGablePediment(
                northCathedral,
                "CoA_AreaB1_CanonicalWestGable",
                new Vector3(-47.0f, 10.85f, 11.50f),
                Quaternion.Euler(0f, -90f, 0f),
                width: 12.1f,
                height: 6.55f,
                thickness: 0.96f,
                brokenRightSlope: false,
                hasThroughRectWindow: false);

            // 1b. 三跨全尺寸（原生11.0m高）无顶哥特尖拱花窗中殿南北侧墙（X=-47.0..-24.5）+ 南北外侧各4座哥特拱形飞扶壁与尖塔针！
            for (int bay = 0; bay < 3; bay++)
            {
                float bayCenterX = -43.25f + bay * 7.50f;
                string southPrefab = GE + (bay == 1 ? "SM_WindowWall_02a.prefab" : "SM_WindowWall_01a.prefab");
                string northPrefab = GE + (bay == 1 ? "SM_WindowWall_01a.prefab" : "SM_WindowWall_02a.prefab");

                GameObject sWall = PlaceWallSegment(southPrefab, northCathedral, new Vector3(bayCenterX, 0.0f, 5.85f), Vector3.right, new Vector3(0.95f, 1.00f, 0.94f), 0.14f);
                GameObject nWall = PlaceWallSegment(northPrefab, northCathedral, new Vector3(bayCenterX, 0.0f, 17.15f), Vector3.right, new Vector3(0.95f, 1.00f, 0.94f), 0.14f, true);
                CrownWindowWallWithBrokenMasonry(northCathedral, sWall, Vector3.right, 110 + bay);
                CrownWindowWallWithBrokenMasonry(northCathedral, nWall, Vector3.right, 120 + bay);
            }

            // 南北两侧各4座哥特飞扶壁（外侧配接地阶梯扶壁实心立墩SM_ButtressPier_01a，将哥特石尖塔针严丝合缝坐落于外墩顶面，彻底杜绝尖塔悬空！）
            for (int fb = 0; fb < 4; fb++)
            {
                float fbx = -46.85f + fb * 7.45f;
                // 南侧飞扶壁（Z=+2.15..+5.85）
                PlaceAlignedPrefab(
                    GE + "SM_FlyingButtress_01.prefab",
                    northCathedral,
                    new Vector3(fbx, 0.0f, 3.95f),
                    Quaternion.Euler(0f, -90f, 0f),
                    new Vector3(0.46f, 0.68f, 0.62f),
                    0.12f,
                    true,
                    $"大殿南侧哥特飞扶壁_{fb + 1}");
                GameObject sPier = PlacePrefabScaledToHeight(
                    GE + "SM_ButtressPier_01a.prefab",
                    northCathedral,
                    new Vector3(fbx, 0.0f, 2.22f),
                    Quaternion.Euler(0f, 90f, 0f),
                    8.25f,
                    0.26f,
                    0.08f,
                    true);
                float sPierTop = (sPier != null && TryComputeMeshWorldBounds(sPier, out Bounds spb)) ? (spb.max.y - 0.14f) : 8.10f;
                PlaceAlignedPrefab(GE + "SM_PinnacleSingle_01a.prefab", northCathedral, new Vector3(fbx, sPierTop, 2.22f), Quaternion.identity, new Vector3(0.46f, 0.44f, 0.46f), 0.04f);

                // 北侧飞扶壁（Z=+17.15..+20.85）
                PlaceAlignedPrefab(
                    GE + "SM_FlyingButtress_01.prefab",
                    northCathedral,
                    new Vector3(fbx, 0.0f, 19.05f),
                    Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(0.46f, 0.68f, 0.62f),
                    0.12f,
                    true,
                    $"大殿北侧哥特飞扶壁_{fb + 1}");
                GameObject nPier = PlacePrefabScaledToHeight(
                    GE + "SM_ButtressPier_01a.prefab",
                    northCathedral,
                    new Vector3(fbx, 0.0f, 20.78f),
                    Quaternion.Euler(0f, -90f, 0f),
                    8.25f,
                    0.26f,
                    0.08f,
                    true);
                float nPierTop = (nPier != null && TryComputeMeshWorldBounds(nPier, out Bounds npb)) ? (npb.max.y - 0.14f) : 8.10f;
                PlaceAlignedPrefab(GE + "SM_PinnacleSingle_01a.prefab", northCathedral, new Vector3(fbx, nPierTop, 20.78f), Quaternion.identity, new Vector3(0.46f, 0.44f, 0.46f), 0.04f);
            }

            // 殿东端（X=-24.5）两侧残损阶梯收口翼墙（中央敞开透出后方圣坛尖拱与远景峡谷）
            PlaceWallSegment(GE + "SM_Wall_8x8_Broken_01d.prefab", northCathedral, new Vector3(-24.55f, 0.0f, 7.35f), Vector3.forward, new Vector3(0.58f, 1.08f, 0.42f), 0.16f);
            PlaceWallSegment(GE + "SM_Wall_8x8_Broken_01c.prefab", northCathedral, new Vector3(-24.55f, 0.0f, 15.65f), Vector3.forward, new Vector3(0.58f, 1.12f, 0.42f), 0.16f);

            // 1c. 大殿东侧独立单跨哥特残损圣坛尖拱墙与枯树（X=-17.5..-10.2, Z=+6.2..+14.6，四张同步概念图正中背景地标！）
            var eastChancel = CreateChildGroup(root, "区域B1北侧东段独立圣坛哥特尖拱残垣");
            GameObject chancelArch = PlaceWallSegment(GE + "SM_WindowWall_02a.prefab", eastChancel, new Vector3(-15.2f, 0.0f, 10.4f), Vector3.forward, new Vector3(0.92f, 0.88f, 0.86f), 0.14f);
            CrownWindowWallWithBrokenMasonry(eastChancel, chancelArch, Vector3.forward, 145);
            PlaceAlignedPrefab(GE + "SM_PinnacleSingle_01a.prefab", eastChancel, new Vector3(-15.2f, 9.2f, 6.85f), Quaternion.identity, new Vector3(0.52f, 0.55f, 0.52f), 0.05f);
            PlaceWallSegment(GE + "SM_Wall_8x8_Broken_01h.prefab", eastChancel, new Vector3(-12.2f, 0.0f, 6.45f), Vector3.right, new Vector3(0.54f, 0.85f, 0.68f), 0.16f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", eastChancel, new Vector3(-12.6f, 0.0f, 11.2f), Quaternion.Euler(0f, 35f, -4f), Vector3.one * 1.05f, 0.35f, false);

            // 北侧7m缓冲沟湿石碎砾散点（保持整洁宽敞，绝不压盖北飞扶壁）
            for (int nr = 0; nr < 9; nr++)
            {
                float nrx = -48.0f + nr * 6.8f;
                PlaceAlignedPrefab(GY + $"Prefabs/Foliage and Enviro/prefab_small_rock_0{(nr % 4) + 1}.prefab", floorGrp, new Vector3(nrx, 0.02f, 22.8f + (nr % 2) * 0.7f), Quaternion.Euler(0f, nr * 53f, 0f), Vector3.one * 0.95f, 0.06f, false);
            }

            // =========================================================================
            // 2. 区域B1南侧核心：连续100%实心2.4m挡土石墙 + 4跨全尺寸哥特尖拱回廊 + 18m实心底座双扶壁无顶残损钟楼！
            // =========================================================================
            var southCloisterAndTower = CreateChildGroup(root, "区域B1南侧四跨哥特尖拱回廊与18米双扶壁钟楼");

            // 2a. 沿Z=-11.25横贯X=-49.8..-14.8的100%齐平风化块石挡土墙（背衬墙内退至Z=-11.98，彻底消除前侧毛石与背墙穿插色斑！）
            for (float rx = -48.2f; rx <= -16.2f; rx += 3.55f)
            {
                PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", southCloisterAndTower, new Vector3(rx, -2.50f, -11.98f), Vector3.right, new Vector3(0.95f, 0.84f, 0.82f), 0.05f);
                PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", southCloisterAndTower, new Vector3(rx, -2.42f, -11.26f), Vector3.right, new Vector3(1.04f, 1.22f, 1.02f), 0.04f);
                PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", southCloisterAndTower, new Vector3(rx, -1.16f, -11.25f), Vector3.left, new Vector3(1.04f, 1.18f, 1.02f), 0.04f);
                PlaceWallSegment(GE + "SM_Ledge_02a.prefab", southCloisterAndTower, new Vector3(rx, -0.01f, -11.20f), Vector3.right, new Vector3(1.02f, 1.12f, 0.72f), 0.02f);
            }

            // 2b. 四跨全高透空哥特尖拱回廊（采用4座全贯通高挑尖拱SM_arch_03 + 5座阶梯束柱墩 + 9.5m通长石压顶檐条，彻底消除上半截实心砖墙遮挡，100%对齐四张同步概念图的镂空四尖拱回廊！）
            for (int cb = 0; cb < 4; cb++)
            {
                float cbx = -45.25f + cb * 6.55f;
                GameObject openArch = PlaceAlignedPrefab(
                    DFE + "Modular Pieces/SM_arch_03.prefab",
                    southCloisterAndTower,
                    new Vector3(cbx, 0.0f, -10.15f),
                    Quaternion.identity,
                    new Vector3(1.64f, 0.92f, 1.18f),
                    0.08f,
                    true,
                    $"南侧镂空哥特尖拱回廊_第{cb + 1}跨");
                // 顶部9.3m通长石压顶檐口横梁与散落残砖
                PlaceWallSegment(GE + "SM_Ledge_02a.prefab", southCloisterAndTower, new Vector3(cbx, 9.25f, -10.15f), Vector3.right, new Vector3(1.55f, 2.25f, 1.62f), 0.0f);
                PlaceAlignedPrefab(GE + "SM_Brick_02a.prefab", southCloisterAndTower, new Vector3(cbx + 1.1f, 9.58f, -10.15f), Quaternion.Euler(0f, cb * 65f, 0f), Vector3.one * 1.10f, 0.02f, false);
            }
            for (int cp = 0; cp <= 4; cp++)
            {
                float cpx = -48.52f + cp * 6.55f;
                PlacePrefabScaledToHeight(
                    GE + "SM_ButtressPier_01a.prefab",
                    southCloisterAndTower,
                    new Vector3(cpx, 0.0f, -10.15f),
                    Quaternion.Euler(0f, 90f, 0f),
                    9.65f,
                    0.26f,
                    0.08f,
                    true);
            }

            // 2c. 18.2m高实心石砌底座 + 四面双竖向束柱扶壁与中央高挑透空钟室 + 无顶锯齿崩裂哥特钟楼（立于X=-18.7, Z=-7.4, Y=0.0m）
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
            // 3. 区域A2南缘下沉2.40m临渊积水石台地 + 100%同步南北向东西双直跑石阶！
            // =========================================================================
            var areaA2 = CreateChildGroup(root, "区域A2南缘下沉2.4米浅水悬崖台地与南北双直跑石阶");

            // 3a. 西侧北向南下沉直跑石阶（X=-52.7，净宽4.9m、含双侧阶梯护墙总宽6.0m跨X=-55.7..-49.7，自Z=-8.3(Y=0)笔直向南降至Z=-15.5(Y=-2.40m)！）
            CreateMonumentalStoneStaircase(
                areaA2,
                "区域A2西侧北向南下沉直跑石阶",
                "AreaA2_WestNorthToSouthStair",
                new Vector3(-52.7f, 0.02f, -8.30f),
                Vector3.back,
                clearWidth: 4.90f,
                totalDrop: 2.42f,
                totalRun: 7.20f,
                stepCount: 14,
                buildSideCheekWalls: true);

            // 西平台原素瓶矮墙向东衔接西石阶西侧护墙的干砌毛石矮墙（1:1对应概念图AB视图2右下前景与视图4左下前景！）
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", areaA2, new Vector3(-57.2f, 0.45f, -8.25f), Vector3.right, new Vector3(0.95f, 1.05f, 0.95f), 0.16f);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_3.prefab", areaA2, new Vector3(-55.85f, -1.25f, -17.6f), Vector3.forward, new Vector3(1.05f, 1.25f, 0.95f), 0.12f);

            // 3b. 东侧南向北回升直跑石阶（X=-11.9，净宽4.9m、总宽6.0m跨X=-14.9..-8.9，恰位于18m钟楼东壁X=-15.3与东南挡山西崖X=-8.5之间，自Z=-15.5(Y=-2.40m)笔直向北升回Z=-8.3(Y=0.0m)！）
            CreateMonumentalStoneStaircase(
                areaA2,
                "区域A2东侧南向北回升直跑石阶",
                "AreaA2_EastSouthToNorthStair",
                new Vector3(-11.9f, 0.02f, -8.30f),
                Vector3.back,
                clearWidth: 4.90f,
                totalDrop: 2.42f,
                totalRun: 7.20f,
                stepCount: 14,
                buildSideCheekWalls: true);

            // 3c. 下沉盆地（Y=-2.40m）天然古石板主步道与镜面浅雨水池（仅保留连接东西石阶的连贯裂纹石板步道，杜绝孤立方形贴片！）
            PlaceGraveyardFlagstonesAlongPolyline(
                new[] { new Vector3(-52.8f, -2.39f, -16.2f), new Vector3(-38.0f, -2.39f, -20.6f), new Vector3(-26.0f, -2.39f, -20.6f), new Vector3(-12.0f, -2.39f, -16.2f) },
                areaA2,
                2.20f,
                2.05f);

            CreateOrganicShallowWaterSheet(
                areaA2,
                "区域A2下沉悬崖盆地主镜面浅水池",
                "AreaA2_MainBasinPool",
                new Vector3(-32.2f, 0f, -20.2f),
                Quaternion.identity,
                new Vector2(39.5f, 14.2f),
                -2.362f,
                seed: 6201,
                fillBias: 0.24f);

            // 3d. 区域A2盆地内标志性的3座独立残损哥特尖拱门框 + 挡土墙前附墙尖拱龛（四张同步概念图核心近景构图！）
            (Vector3 pos, float yaw, float h)[] basinArches =
            {
                (new Vector3(-42.8f, -2.40f, -21.2f), 8f, 5.65f),
                (new Vector3(-32.8f, -2.40f, -24.2f), -4f, 6.05f),
                (new Vector3(-21.8f, -2.40f, -20.6f), -12f, 5.55f),
                (new Vector3(-26.8f, -2.40f, -12.35f), 0f, 5.20f)
            };
            for (int a = 0; a < basinArches.Length; a++)
            {
                var ba = basinArches[a];
                PlacePrefabScaledToHeight(
                    DFE + "Modular Pieces/SM_arch_01.prefab",
                    areaA2,
                    ba.pos,
                    Quaternion.Euler(0f, ba.yaw, 0f),
                    ba.h,
                    0.96f,
                    0.08f,
                    true,
                    $"区域A2浅水盆地独立哥特尖拱残门_{a + 1}");
                PlaceAlignedPrefab(GE + "SM_Brick_07a.prefab", areaA2, ba.pos + new Vector3(-0.8f, ba.h - 0.15f, 0f), Quaternion.Euler(0f, ba.yaw + 25f, 0f), Vector3.one * 1.05f, 0.02f, false);
            }

            // 3e. 半浸于浅水中的倾倒哥特石柱残段、直立断柱、靠墙风化墓碑列与双扭曲枯树
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_01.prefab", areaA2, new Vector3(-37.2f, -2.40f, -14.8f), Quaternion.Euler(0f, 18f, 0f), 3.45f, 0.95f, 0.08f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", areaA2, new Vector3(-27.8f, -2.40f, -22.8f), Quaternion.Euler(0f, -22f, 3f), 3.85f, 0.95f, 0.08f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_01.prefab", areaA2, new Vector3(-16.8f, -2.40f, -18.2f), Quaternion.Euler(0f, 40f, -2f), 2.95f, 0.95f, 0.08f);

            // 横卧浅水洼中的三截倾倒风化石柱筒
            PlaceAlignedPrefab(DFE + "Modular Pieces/SM_pillar_small_02.prefab", areaA2, new Vector3(-39.2f, -2.28f, -16.8f), Quaternion.Euler(88f, 32f, 0f), new Vector3(0.95f, 0.85f, 0.95f), 0.0f, true);
            PlaceAlignedPrefab(DFE + "Modular Pieces/SM_pillar_small_03.prefab", areaA2, new Vector3(-30.5f, -2.28f, -15.6f), Quaternion.Euler(87f, -54f, 0f), new Vector3(0.92f, 0.82f, 0.92f), 0.0f, true);
            PlaceAlignedPrefab(DFE + "Modular Pieces/SM_pillar_small_02.prefab", areaA2, new Vector3(-20.4f, -2.28f, -14.4f), Quaternion.Euler(89f, 76f, 0f), new Vector3(0.90f, 0.78f, 0.90f), 0.0f, true);

            // 沿2.4m实心挡土墙脚一字排开的古老歪斜墓碑与少量枯黄干草簇（无上浮石板掩埋，完整露出碑身！）
            float[] wallGraveXs = { -47.2f, -44.6f, -41.8f, -38.8f, -34.2f, -22.5f, -18.2f };
            string[] wallGraves = { GE + "SM_Grave_01a.prefab", GE + "SM_Grave_02a.prefab", GE + "SM_Grave_03a.prefab", GE + "SM_Grave_07a.prefab" };
            for (int g = 0; g < wallGraveXs.Length; g++)
            {
                PlaceAlignedPrefab(
                    wallGraves[g % wallGraves.Length],
                    areaA2,
                    new Vector3(wallGraveXs[g], -2.40f, -12.15f - (g % 2) * 0.25f),
                    Quaternion.Euler((g % 2 == 0 ? 5f : -4f), (g * 23f) % 24f - 12f, (g % 3 - 1) * 5f),
                    Vector3.one * 0.98f,
                    0.08f);
                if (g % 2 == 0)
                {
                    PlaceAlignedPrefab(GE + "SM_DriedGrass_01a.prefab", areaA2, new Vector3(wallGraveXs[g] + 0.6f, -2.39f, -12.0f), Quaternion.Euler(0f, g * 47f, 0f), Vector3.one * 0.85f, 0.02f, false);
                }
            }

            // 区域A2东西两侧临渊扭曲枯树
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", areaA2, new Vector3(-50.6f, -2.40f, -19.2f), Quaternion.Euler(0f, 42f, -8f), Vector3.one * 0.96f, 0.38f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", areaA2, new Vector3(-16.2f, -2.40f, -12.8f), Quaternion.Euler(0f, -35f, 5f), Vector3.one * 0.88f, 0.35f, false);

            // 3f. 按主概念图1:1复刻南侧高空三级嶙峋三维雕刻断崖（将SM_cliff_01/02/03与4K棱角岩块前探至程序化崖面外侧1.5m~2.6m，正面朝南层层咬合悬挑！）
            var craggyCliffRim = CreateChildGroup(areaA2, "区域A2与西石台三级嶙峋三维雕刻断崖边缘");
            string[] crownLedgeRocks =
            {
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_00.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_01.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_02.prefab",
                DFE + "Nature/SM_cliff_03.prefab"
            };
            string[] sculptedButtresses =
            {
                DFE + "Nature/SM_cliff_02.prefab",
                DFE + "Nature/SM_cliff_03.prefab",
                DFE + "Nature/SM_cliff_01.prefab",
                DFE + "Nature/SM_cliff_02.prefab"
            };
            string[] lowerTierSpurs =
            {
                DFE + "Nature/SM_cliff_03.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_2_01.prefab",
                DFE + "Nature/SM_cliff_02.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_1_01.prefab"
            };

            const int rimCount = 24;
            for (int r = 0; r < rimCount; r++)
            {
                float rx = Mathf.Lerp(-68.5f, -9.6f, r / (float)(rimCount - 1));
                float rz = EvaluateCentralSouthBrinkZ(rx);
                float rzNext = EvaluateCentralSouthBrinkZ(rx + 1.5f);
                Vector3 rimTang = new Vector3(1.5f, 0f, rzNext - rz).normalized;
                Vector3 rimOut = new Vector3(rimTang.z, 0f, -rimTang.x).normalized; // 朝南深渊外法向

                float a2T = Smoothstep(-58.2f, -54.2f, rx) * Smoothstep(-6.2f, -9.2f, rx);
                float rimTopY = Mathf.Lerp(0.82f, -2.40f, a2T);

                // 第一级（崖冠裂岩唇口）：横向铺展在崖口顶缘（rz - 0.85f .. +0.65f），彻底打碎光滑崖顶带并掩埋内缩Terrain边缘！
                Quaternion crownRot = Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler((r % 2 == 0 ? 4f : -5f), (r % 3 - 1) * 16f, (r % 2 == 0 ? -3f : 4f));
                GameObject crownRock = PlaceAlignedPrefab(
                    crownLedgeRocks[r % crownLedgeRocks.Length],
                    craggyCliffRim,
                    new Vector3(rx, rimTopY - 2.2f, rz - 0.65f),
                    crownRot,
                    new Vector3(1.12f, 0.86f, 1.18f),
                    0.0f,
                    true,
                    $"崖唇嵌合岩_A2冠部裂石_{r + 1}");
                if (crownRock != null)
                {
                    foreach (MeshRenderer mr in crownRock.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldRimRockMat;
                    }
                    if (TryComputeMeshWorldBounds(crownRock, out Bounds cb))
                    {
                        float crownTop = rimTopY + 0.08f - (r % 3) * 0.09f;
                        crownRock.transform.position += new Vector3(0f, crownTop - cb.max.y, 0f);
                    }
                }

                // 第二级（前探高模雕刻断崖主扶壁）：向南前探至rz - 1.85m（突破程序化崖面外凸包络！），保持雕刻岩面朝南不侧翻，直坠9m~13m！
                Quaternion buttressRot = Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler(0f, (r % 2 == 0 ? 11f : -14f), 0f);
                bool isGiant = (r % 4 == 2);
                Vector3 bScale = isGiant ? new Vector3(0.76f, 0.92f, 0.78f) : new Vector3(1.06f, 1.15f, 1.12f);
                GameObject mainButtress = PlaceAlignedPrefab(
                    sculptedButtresses[r % sculptedButtresses.Length],
                    craggyCliffRim,
                    new Vector3(rx, rimTopY - 5.5f, rz - 1.85f - (r % 2) * 0.45f),
                    buttressRot,
                    bScale,
                    0.0f,
                    true,
                    $"崖唇嵌合岩_A2主雕刻扶壁_{r + 1}");
                if (mainButtress != null)
                {
                    foreach (MeshRenderer mr in mainButtress.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldRimRockMat;
                    }
                    if (TryComputeMeshWorldBounds(mainButtress, out Bounds tb))
                    {
                        float desiredTop = rimTopY - 0.65f - (r % 3) * 0.55f;
                        mainButtress.transform.position += new Vector3(0f, desiredTop - tb.max.y, 0f);
                    }
                }

                // 第三级（深层悬挑次级岩阶）：下探2.4m~4.6m、向外挑出至rz - 2.65m，形成主概念图多层犬牙交错的深渊断崖结构！
                if (r % 2 == 1)
                {
                    Quaternion spurRot = Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler(5f, (r % 3 - 1) * 18f, -4f);
                    GameObject lowSpur = PlaceAlignedPrefab(
                        lowerTierSpurs[(r / 2) % lowerTierSpurs.Length],
                        craggyCliffRim,
                        new Vector3(rx + 0.6f, rimTopY - 7.8f, rz - 2.65f),
                        spurRot,
                        new Vector3(1.14f, 1.22f, 1.18f),
                        0.0f,
                        true,
                        $"崖唇嵌合岩_A2深层岩阶_{r + 1}");
                    if (lowSpur != null)
                    {
                        foreach (MeshRenderer mr in lowSpur.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.sharedMaterial = coldRimRockMat;
                        }
                        if (TryComputeMeshWorldBounds(lowSpur, out Bounds lsb))
                        {
                            float stepDrop = 2.35f + ((r / 2) % 3) * 1.10f;
                            lowSpur.transform.position += new Vector3(0f, (rimTopY - stepDrop) - lsb.max.y, 0f);
                        }
                    }
                }

                // 区域A2崖唇顺崖向折角干砌矮石护墙与垂渊枯树根
                if (rx >= -54.8f && rx <= -10.2f)
                {
                    if (r == 5 || r == 6 || r == 11 || r == 12 || r == 18 || r == 19)
                    {
                        PlaceWallSegment(
                            GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab",
                            craggyCliffRim,
                            new Vector3(rx, rimTopY, rz + 1.45f),
                            rimTang,
                            new Vector3(0.96f, 0.94f, 0.92f),
                            0.14f);
                    }
                    if (r % 4 == 2)
                    {
                        PlaceAlignedPrefab(
                            GY + "Trees/Prefabs/Prefab_Roots_3.prefab",
                            craggyCliffRim,
                            new Vector3(rx, rimTopY - 0.55f, rz - 0.45f),
                            Quaternion.LookRotation(rimOut, Vector3.up) * Quaternion.Euler(26f, 0f, 0f),
                            Vector3.one * 1.45f,
                            0.0f,
                            false);
                    }
                }
            }

            // 区域A2南崖尽头冷白遗魂拾取奖励点（激励玩家西下东上的探索环线！）
            PlaceAlignedPrefab(DFE + "Props/SM_skeleton_sitting.prefab", areaA2, new Vector3(-32.8f, -2.38f, -25.6f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.18f, 0.02f, false, "区域A2悬崖边凭吊遗骸");
            SpawnScenePickup(
                areaA2,
                "区域A2下沉浅水台地南崖拾取点_楔形石",
                new Vector3(-32.8f, -1.85f, -25.2f),
                "Assets/Data/Inventory/UpgradeStone_Test.asset",
                2,
                "coa_area_a2_south_basin_soul_01",
                new Color(0.92f, 0.97f, 1.0f));

            // 4. 窄山口前三岔口：4.85m高纯正矩形线脚哥特方石柱与护路矮石墙（100%保持通往S形石像山道的三岔口畅通无阻！）
            var junction = CreateChildGroup(root, "窄山口前右拐石像深谷三岔口");
            PlacePrefabScaledToHeight(
                GY + "Prefabs/Props/prefab_column_square_02.prefab",
                junction,
                new Vector3(6.8f, 0.0f, -3.85f),
                Quaternion.identity,
                4.85f,
                0.98f,
                0.08f,
                true,
                "三岔口4.85m哥特矩形方石柱_概念图4");
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", junction, new Vector3(15.6f, 0.0f, -3.85f), Vector3.right, new Vector3(0.95f, 0.96f, 0.95f), 0.18f);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_3.prefab", junction, new Vector3(6.8f, 0.0f, -7.2f), Vector3.back, Vector3.one * 0.95f, 0.18f);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_3.prefab", junction, new Vector3(14.8f, 0.0f, -7.2f), Vector3.back, Vector3.one * 0.95f, 0.18f);

            // 少量贴靠废墟墙基的低饱和枯草簇（替代原绿草坪）
            (float dx, float dz)[] dryTuftSpots = { (-47.2f, 4.8f), (-39.5f, 4.9f), (-48.2f, -9.6f), (-22.6f, -9.6f), (-15.0f, -5.2f) };
            for (int d = 0; d < dryTuftSpots.Length; d++)
            {
                PlaceAlignedPrefab(GE + "SM_DriedGrass_01a.prefab", root, new Vector3(dryTuftSpots[d].dx, 0.02f, dryTuftSpots[d].dz), Quaternion.Euler(0f, d * 61f, 0f), Vector3.one * 0.92f, 0.02f, false);
            }
        }

        /// <summary>
        /// 构建区块三（严格按石像战斗场地视角3唯一标准1:1实装）：
        /// 1. 约20m×23m半圆临渊深冷灰湿石板战斗场地 + 中央直径13.6m双圈下沉同心石环与镜面浅雨水洼（全场零草地零黄泥）；
        /// 2. 入口4级宽风化石阶（微降0.6m）；右侧竖向岩壁嵌3座哥特尖拱盲龛（中跨高挑带残砖山花，两侧略低）+ 前后断方柱墩与弧形断石拱圈；
        /// 3. 左侧弧形悬崖边设4段崩断矮砖石护墙、5座直立风化古墓碑与棱角黑岩；后方设3级石台托起雕花石座宝箱与双十字架，右十字架旁紧贴7级窄石阶升上枯树岩台。
        /// </summary>
        private static void BuildBlock3SCanyonAndGolemPocket(Transform root, Transform enemyRoot)
        {
            PlaceGraveyardFlagstonesAlongPolyline(SCanyonPolyline, root, 2.25f, 2.2f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(14.2f, 3.2f, -13.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 1.25f, 0.1f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(6.8f, 3.0f, -13.2f), Quaternion.Euler(0f, 80f, 0f), Vector3.one * 1.18f, 0.1f, false);

            var arena = CreateChildGroup(root, "石像战斗场地_方案2视角3唯一标准实装");
            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Vector3 fwdAx = new Vector3(-0.50f, 0f, -0.8660254f);
            Vector3 leftAbyssAx = new Vector3(0.8660254f, 0f, -0.50f);
            Quaternion faceEntranceRot = Quaternion.LookRotation(-fwdAx, Vector3.up);
            Quaternion faceArenaFromRightWall = Quaternion.LookRotation(leftAbyssAx, Vector3.up);
            Material coldRimRockMat = GetOrCreateSculptedCliffModuleMaterial();

            // 1. 一体式深冷灰双圈下沉石环圆台、外坪石板基座、后方+0.56m宝箱台与右十字架旁7级窄石阶枯树台！
            CreateSunkenDoubleRingArenaFloor(arena, "石像双圈下沉湿石圆台与后方宝箱窄阶_视角3标准", gCenter, fwdAx, leftAbyssAx);

            // 入口4级宽风化石阶（自S形山道出口Y=-1.60m平稳降入Y=-2.20m战斗场地）及山道衔接古石板
            PlaceGraveyardFlagstonesAlongPolyline(
                new[]
                {
                    new Vector3(-3.5f, -1.58f, -63.8f),
                    new Vector3(-5.8f, -1.58f, -69.2f),
                    gCenter - 10.2f * fwdAx + new Vector3(0f, 0.62f, 0f)
                },
                arena,
                2.35f,
                1.95f);

            CreateMonumentalStoneStaircase(
                arena,
                "石像战场入口四级宽石阶",
                "GolemArena_EntryFourSteps",
                gCenter - 10.15f * fwdAx + new Vector3(0f, 0.60f, 0f),
                fwdAx,
                clearWidth: 5.2f,
                totalDrop: 0.60f,
                totalRun: 2.35f,
                stepCount: 4,
                buildSideCheekWalls: true);

            // 在场地外圈散铺古老裂纹薄石板，并在双圈下沉内圆盘低洼处生成零星不规则镜面浅雨水洼（移除会带棕褐青苔方斑的贴片，保留约75%深冷灰石盘与自然积水洼，1:1对应图3！）
            PlaceGraveyardFlagstonesAlongPolyline(new[] { gCenter - 7.5f * fwdAx - 3.5f * leftAbyssAx + Vector3.up * 0.02f, gCenter + 6.5f * fwdAx - 4.2f * leftAbyssAx + Vector3.up * 0.02f }, arena, 2.25f, 2.35f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { gCenter - 6.8f * fwdAx + 4.8f * leftAbyssAx + Vector3.up * 0.02f, gCenter + 6.2f * fwdAx + 5.2f * leftAbyssAx + Vector3.up * 0.02f }, arena, 2.25f, 2.35f);
            CreateOrganicShallowWaterSheet(
                arena,
                "石像双圈战斗圆盘镜面浅雨水洼",
                "GolemArena_CenterRingPuddles",
                gCenter + 0.35f * fwdAx,
                Quaternion.LookRotation(fwdAx, Vector3.up),
                new Vector2(9.4f, 9.4f),
                -2.332f,
                seed: 8419,
                fillBias: 0.02f);

            // 2. 右侧岩壁（面朝入口为左壁，即图3左侧）：3座嵌入式哥特尖拱盲龛（背衬石砖内退1.25m并压低高度，杜绝顶檐横板凸出拱门外！）+ 左右断方柱与弧形断石拱圈！
            Vector3 centerBlindPos = gCenter + 0.4f * fwdAx - 6.85f * leftAbyssAx;
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", arena, centerBlindPos - 1.25f * leftAbyssAx, fwdAx, new Vector3(1.08f, 1.05f, 0.62f), 0.14f);
            GameObject cBlindArch = PlacePrefabScaledToHeight(DFE + "Modular Pieces/SM_arch_03.prefab", arena, centerBlindPos, faceArenaFromRightWall, 6.45f, 1.08f, 0.06f, true, "石像右壁中央高哥特尖拱盲龛");
            float cBlindTop = (cBlindArch != null && TryComputeMeshWorldBounds(cBlindArch, out Bounds cbB)) ? (cbB.max.y - 0.15f) : 4.10f;
            CreateGothicGablePediment(arena, "CoA_GolemRightWall_CenterArchGable", new Vector3(centerBlindPos.x, cBlindTop, centerBlindPos.z), faceArenaFromRightWall, 4.8f, 2.15f, 0.72f, true, false);
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", arena, centerBlindPos + 2.15f * fwdAx + 0.12f * leftAbyssAx, faceArenaFromRightWall, 5.2f, 0.65f, 0.08f);
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", arena, centerBlindPos - 2.15f * fwdAx + 0.12f * leftAbyssAx, faceArenaFromRightWall, 5.2f, 0.65f, 0.08f);

            foreach (float sideU in new[] { 4.35f, -3.55f })
            {
                Vector3 fPos = gCenter + sideU * fwdAx - 6.90f * leftAbyssAx;
                PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", arena, fPos - 1.18f * leftAbyssAx, fwdAx, new Vector3(0.84f, 0.88f, 0.62f), 0.14f);
                PlacePrefabScaledToHeight(DFE + "Modular Pieces/SM_arch_01.prefab", arena, fPos, faceArenaFromRightWall, 4.75f, 0.96f, 0.06f, true);
            }

            // 图3左下近景与远端标志性残件：靠宝箱端1根断方石柱+半埋弧形断拱圈，靠入口端弧形断拱圈+碎石+矮方柱墩！
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", arena, gCenter + 5.75f * fwdAx - 5.35f * leftAbyssAx, faceEntranceRot, 2.38f, 1.15f, 0.06f, true, "石像右壁近宝箱端断方石柱_图3");
            PlaceAlignedPrefab(DFE + "Modular Pieces/SM_arch_01.prefab", arena, gCenter + 4.95f * fwdAx - 6.10f * leftAbyssAx + new Vector3(0f, -1.35f, 0f), faceArenaFromRightWall * Quaternion.Euler(14f, 12f, -48f), new Vector3(0.68f, 0.62f, 0.72f), 0.0f, false, "石像右壁近宝箱端半埋弧形断拱圈_图3");
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", arena, gCenter + 5.15f * fwdAx - 6.25f * leftAbyssAx, Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.88f, 0.04f);

            PlaceAlignedPrefab(DFE + "Modular Pieces/SM_arch_01.prefab", arena, gCenter - 4.85f * fwdAx - 6.15f * leftAbyssAx + new Vector3(0f, -1.38f, 0f), faceArenaFromRightWall * Quaternion.Euler(-12f, -15f, 52f), new Vector3(0.66f, 0.60f, 0.70f), 0.0f, false, "石像右壁近入口端弧形断拱圈_图3");
            PlaceAlignedPrefab(GE + "SM_Debris_02a.prefab", arena, gCenter - 4.55f * fwdAx - 6.20f * leftAbyssAx, Quaternion.Euler(0f, 145f, 0f), Vector3.one * 0.86f, 0.04f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", arena, gCenter - 6.15f * fwdAx - 5.65f * leftAbyssAx, faceEntranceRot, 2.08f, 1.12f, 0.06f, true, "石像右壁近入口端矮断方柱_图3");

            // 3. 左侧弧形临渊边缘（图3右侧）：4段崩断矮砖石护墙 + 5座直立风化古墓碑 + 棱角护崖黑岩块！
            float[] brinkParapetAngles = { -0.34f, -0.08f, 0.20f, 0.44f };
            for (int bp = 0; bp < brinkParapetAngles.Length; bp++)
            {
                float ang = brinkParapetAngles[bp] * Mathf.PI;
                Vector3 pPos = gCenter + Mathf.Sin(ang) * 9.55f * fwdAx + Mathf.Cos(ang) * 8.45f * leftAbyssAx;
                pPos.y = -2.20f;
                Vector3 pTang = Mathf.Cos(ang) * fwdAx - Mathf.Sin(ang) * leftAbyssAx;
                PlaceWallSegment(GE + (bp % 2 == 0 ? "SM_Wall_8x8_Broken_01d.prefab" : "SM_Wall_8x8_Broken_01h.prefab"), arena, pPos, pTang, new Vector3(0.42f, 0.24f, 0.38f), 0.14f);
            }

            float[] brinkGraveAngles = { -0.24f, -0.14f, 0.06f, 0.24f, 0.33f };
            string[] brinkGraves = { GY + "Prefabs/Props/prefab_Grave_1.prefab", GE + "SM_Grave_02a.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab", GY + "Prefabs/Props/prefab_Grave_1.prefab", GE + "SM_Grave_02a.prefab" };
            for (int bg = 0; bg < brinkGraveAngles.Length; bg++)
            {
                float ang = brinkGraveAngles[bg] * Mathf.PI;
                Vector3 gPosB = gCenter + Mathf.Sin(ang) * 9.15f * fwdAx + Mathf.Cos(ang) * 8.15f * leftAbyssAx;
                gPosB.y = -2.20f;
                Quaternion gRotB = Quaternion.LookRotation(-Mathf.Cos(ang) * leftAbyssAx - Mathf.Sin(ang) * fwdAx, Vector3.up) * Quaternion.Euler((bg % 2 == 0 ? 4f : -3f), (bg - 2) * 8f, 0f);
                PlaceAlignedPrefab(brinkGraves[bg], arena, gPosB, gRotB, Vector3.one * 1.02f, 0.08f);
            }

            float[] brinkBoulderAngles = { -0.39f, 0.01f, 0.33f };
            for (int br = 0; br < brinkBoulderAngles.Length; br++)
            {
                float ang = brinkBoulderAngles[br] * Mathf.PI;
                Vector3 rPosB = gCenter + Mathf.Sin(ang) * 9.85f * fwdAx + Mathf.Cos(ang) * 8.75f * leftAbyssAx + new Vector3(0f, -1.65f, 0f);
                GameObject cr = PlaceAlignedPrefab(DFE + "Nature/SM_cliff_02.prefab", arena, rPosB, Quaternion.Euler(0f, br * 115f, 0f), new Vector3(0.32f, 0.28f, 0.32f), 0.0f, true, $"石像嵌合岩_左崖棱角护石_{br + 1}");
                if (cr != null)
                {
                    foreach (MeshRenderer mr in cr.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldRimRockMat;
                    }
                }
            }

            // 4. 后方抬高+0.56m矩形宝箱台（uF=+9.45, lF=+1.85, 平顶雕花石基座顶Y=-0.94m）：直接安放铁箍木宝箱 + 左右对称双石十字架 + 右侧7级窄石阶顶枯树（1:1对齐图3右下角！）
            Vector3 daisTopCenter = gCenter + 9.45f * fwdAx + 1.85f * leftAbyssAx;
            daisTopCenter.y = -1.64f;
            float chestBaseY = -0.94f;
            GameObject chestGo = PlaceAlignedPrefab(DFE + "Props/SM_chest_wood.prefab", arena, new Vector3(daisTopCenter.x, chestBaseY, daisTopCenter.z), faceEntranceRot, Vector3.one * 1.18f, 0.01f, true, "石像战区铁箍拱盖宝箱");
            if (chestGo != null && chestGo.GetComponentInChildren<EventCasterManager>() == null)
            {
                var ec = chestGo.AddComponent<EventCasterManager>();
                ec.EventName = "OpenBox";
                ec.Active = true;
                ec.chestSaveId = "coa_golem_chest_01";
            }

            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", arena, daisTopCenter + 1.85f * leftAbyssAx - 0.35f * fwdAx, faceEntranceRot * Quaternion.Euler(0f, -4f, 2f), 2.05f, 1.0f, 0.05f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", arena, daisTopCenter - 1.85f * leftAbyssAx - 0.35f * fwdAx, faceEntranceRot * Quaternion.Euler(0f, 4f, -2f), 2.05f, 1.0f, 0.05f);

            // 窄石阶顶部岩台（uF=+12.1, lF=-1.85, Y=-0.05m）上的唯一1棵苍劲无叶分叉枯树！
            Vector3 ledgeTreePos = gCenter + 12.15f * fwdAx - 1.85f * leftAbyssAx;
            ledgeTreePos.y = -0.05f;
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", arena, ledgeTreePos, faceEntranceRot * Quaternion.Euler(0f, 22f, -4f), Vector3.one * 1.12f, 0.35f, false, "石像窄阶顶岩台无叶枯树_视角3标准");

            // 5. 中央双圈下沉圆盘内的石像守卫（GolemBoss）面向入口石阶
            GameObject golemPrefab = LoadPrefab("Assets/Art/Prefabs/Enemies/GolemBoss.prefab");
            if (golemPrefab != null)
            {
                Vector3 gPos = gCenter + 0.55f * fwdAx - 0.35f * leftAbyssAx;
                var golem = (GameObject)PrefabUtility.InstantiatePrefab(golemPrefab, enemyRoot);
                golem.name = "GolemBoss_石像支线守卫";
                golem.transform.position = new Vector3(gPos.x, -2.32f, gPos.z);
                golem.transform.rotation = faceEntranceRot;
                SampleEnemyIdlePoseInEditor(golem);
            }
        }

        /// <summary>
        /// 构建区块四（东侧幽暗窄峡谷 + C形贴山悬崖路方案2四视角1:1实装）：
        /// 移除C形路两侧呆板平行白石条，改铺多列不规则深冷灰湿石板与浅雨水洼，外侧按四张同步概念图依次布置前段残矮墙→外突岩鼻守望石像与5座歪斜墓碑及斜探枯树→后段残矮墙。
        /// </summary>
        private static void BuildBlock4EasternGorgeAndCCurveRoad(Transform root)
        {
            Vector3[] gorgeRoadPts =
            {
                new Vector3(17.5f, EvaluateWorldHeight(17.5f, -0.5f) + 0.02f, -0.5f),
                new Vector3(31.5f, EvaluateWorldHeight(31.5f, -0.5f) + 0.02f, -0.5f),
                new Vector3(48.5f, EvaluateWorldHeight(48.5f, 0.5f) + 0.02f, 0.5f)
            };
            PlaceGraveyardFlagstonesAlongPolyline(gorgeRoadPts, root, 2.55f, 1.95f);

            for (float rx = 18.8f; rx <= 46.8f; rx += 4.0f)
            {
                float ry = EvaluateWorldHeight(rx, -0.5f);
                PlaceWallSegment(GE + "SM_Ledge_02a.prefab", root, new Vector3(rx, ry + 0.02f, 1.85f), Vector3.right, new Vector3(1.02f, 1.18f, 1.05f), 0.06f);
                PlaceWallSegment(GE + "SM_Ledge_02a.prefab", root, new Vector3(rx, ry + 0.02f, -2.85f), Vector3.right, new Vector3(1.02f, 1.18f, 1.05f), 0.06f);
            }
            for (float rx = 20.5f; rx <= 44.5f; rx += 4.8f)
            {
                float ry = EvaluateWorldHeight(rx, -0.5f);
                PlaceAlignedPrefab(GE + "SM_Puddle.prefab", root, new Vector3(rx, ry + 0.045f, -0.5f + ((int)rx % 2 == 0 ? -0.35f : 0.35f)), Quaternion.Euler(0f, rx * 29f, 0f), new Vector3(0.55f, 1f, 0.42f), 0.0f, false);
            }

            for (float gx = 19.5f; gx <= 45.5f; gx += 4.6f)
            {
                float roadY = EvaluateWorldHeight(gx, -0.5f);
                PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", root, new Vector3(gx, roadY + 1.15f, 1.78f), Quaternion.Euler(6f, 180f, 0f), Vector3.one * 1.38f, 0.0f, false);
                PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", root, new Vector3(gx + 1.8f, roadY + 1.10f, -2.78f), Quaternion.Euler(6f, 0f, 0f), Vector3.one * 1.35f, 0.0f, false);
            }

            float[] gorgeGraveX = { 21.2f, 25.8f, 30.8f, 36.2f, 41.8f };
            for (int i = 0; i < gorgeGraveX.Length; i++)
            {
                float gx = gorgeGraveX[i];
                float gy = EvaluateWorldHeight(gx, -0.5f);
                PlaceAlignedPrefab(GE + "SM_Grave_02a.prefab", root, new Vector3(gx, gy, 1.72f), Quaternion.Euler(14f, 174f, -10f), Vector3.one * 0.96f, 0.24f);
                PlaceAlignedPrefab(GE + "SM_Grave_04a.prefab", root, new Vector3(gx + 1.4f, gy, -2.72f), Quaternion.Euler(-14f, 8f, 10f), Vector3.one * 0.94f, 0.24f);
                if (i % 2 == 0)
                {
                    PlaceAlignedPrefab(GE + "SM_Grave_05a.prefab", root, new Vector3(gx + 2.1f, gy + 0.08f, 1.55f), Quaternion.Euler(52f, 165f, 0f), Vector3.one * 0.88f, 0.08f);
                }
            }

            Vector3 crossCliffPos = new Vector3(50.2f, EvaluateWorldHeight(50.2f, 0.25f), 0.25f);
            PlacePrefabScaledToHeight(
                GY + "Prefabs/Props/prefab_stone_cross_01.prefab",
                root,
                crossCliffPos,
                Quaternion.Euler(0f, -88f, 0f),
                3.05f,
                1.08f,
                0.06f,
                true,
                "出窄峡谷V字裂口地标十字碑_概念图4");

            // C形贴山悬崖路方案2：无规则平行路缘石条，改铺多带错缝裂纹湿石板与雨水洼！
            BuildFlatCurbedCCurveRoad(root);

            for (int seg = 4; seg < CCurvePolyline.Length - 1; seg++)
            {
                Vector3 a = CCurvePolyline[seg];
                Vector3 b = CCurvePolyline[seg + 1];
                Vector3 tangent = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                Vector3 leftInward = new Vector3(-tangent.z, 0f, tangent.x);

                for (int k = 0; k < 2; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (k + 0.35f) * 0.5f);
                    p.y = EvaluateWorldHeight(p.x, p.z);
                    PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_2.prefab", root, p + leftInward * 2.35f + new Vector3(0f, 2.2f, 0f), Quaternion.LookRotation(-leftInward, Vector3.up), Vector3.one * 1.12f, 0.0f, false);
                    PlaceAlignedPrefab(GY + $"Prefabs/Foliage and Enviro/prefab_small_rock_0{((seg + k) % 4) + 1}.prefab", root, p + leftInward * 1.92f, Quaternion.Euler(0f, (seg * 67f + k * 41f), 0f), Vector3.one * 0.88f, 0.05f, false);
                }
            }

            // 方案2外侧崖唇100%同步序列：
            // (a) 前段两小截崩断干砌矮护墙与枯灌木（seg=3..4, Z≈17..26）
            Vector3 frontSegA = Vector3.Lerp(CCurvePolyline[3], CCurvePolyline[4], 0.55f);
            Vector3 frontDirA = (CCurvePolyline[4] - CCurvePolyline[3]).normalized;
            Vector3 frontLeftA = new Vector3(-frontDirA.z, 0f, frontDirA.x);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", root, frontSegA - frontLeftA * 2.15f, frontDirA, new Vector3(0.82f, 0.88f, 0.78f), 0.18f);

            Vector3 frontSegB = Vector3.Lerp(CCurvePolyline[4], CCurvePolyline[5], 0.82f);
            Vector3 frontDirB = (CCurvePolyline[5] - CCurvePolyline[4]).normalized;
            Vector3 frontLeftB = new Vector3(-frontDirB.z, 0f, frontDirB.x);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_3.prefab", root, frontSegB - frontLeftB * 2.18f, frontDirB, new Vector3(0.78f, 0.85f, 0.75f), 0.18f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_1.prefab", root, frontSegB - frontLeftB * 2.45f, Quaternion.Euler(0f, 75f, -26f), Vector3.one * 0.45f, 0.32f, false);

            // (b) 中段外突岩鼻（seg=6, Z≈39..45）：1尊披风守望者石像 + 5座簇拥歪斜古墓碑 + 1棵斜探云海的无叶枯树！
            Vector3 noseBase = Vector3.Lerp(CCurvePolyline[6], CCurvePolyline[7], 0.22f);
            Vector3 noseDir = (CCurvePolyline[7] - CCurvePolyline[6]).normalized;
            Vector3 noseLeft = new Vector3(-noseDir.z, 0f, noseDir.x);
            Vector3 watcherPos = noseBase - noseLeft * 2.45f;
            watcherPos.y = SummitPlateauY;
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sockle.prefab", root, watcherPos, Quaternion.LookRotation(-noseLeft, Vector3.up), new Vector3(0.78f, 0.65f, 0.78f), 0.08f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_death_statue.prefab", root, watcherPos + new Vector3(0f, 0.36f, 0f), Quaternion.LookRotation((-noseDir - 0.35f * noseLeft).normalized, Vector3.up), 2.15f, 0.96f, 0.02f, true, "C形路方案2_外突岩鼻守望者石像");

            string[] cGraves = { GE + "SM_Grave_01a.prefab", GE + "SM_Grave_02a.prefab", GE + "SM_Grave_03a.prefab", GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab" };
            float[] cGraveAlong = { -3.2f, -1.6f, 1.3f, 2.7f, 4.1f };
            for (int cg = 0; cg < cGraveAlong.Length; cg++)
            {
                Vector3 gp = watcherPos + noseDir * cGraveAlong[cg] + noseLeft * ((cg % 2) * 0.38f);
                gp.y = SummitPlateauY - 0.04f;
                PlaceAlignedPrefab(cGraves[cg], root, gp, Quaternion.LookRotation(-noseLeft, Vector3.up) * Quaternion.Euler((cg % 2 == 0 ? 7f : -6f), cg * 22f - 40f, -10f), Vector3.one * 0.96f, 0.12f);
            }
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", root, watcherPos + noseDir * 2.1f - noseLeft * 0.35f, Quaternion.LookRotation(-noseLeft, Vector3.up) * Quaternion.Euler(0f, 15f, -24f), Vector3.one * 0.74f, 0.42f, false, "C形路方案2_岩鼻斜探枯木");

            // (c) 后段出弯衔接圆广场前最后一截干砌矮护墙（seg=7..8, Z≈57..63）
            Vector3 exitSeg = Vector3.Lerp(CCurvePolyline[7], CCurvePolyline[8], 0.55f);
            Vector3 exitDir = (CCurvePolyline[8] - CCurvePolyline[7]).normalized;
            Vector3 exitLeft = new Vector3(-exitDir.z, 0f, exitDir.x);
            PlaceWallSegment(GY + "Prefabs/Architecture/prefab_Wall_rock_2.prefab", root, exitSeg - exitLeft * 2.15f, exitDir, new Vector3(0.85f, 0.90f, 0.78f), 0.18f);
        }

        /// <summary>铺设C形贴山悬崖路方案2的不规则错缝深灰裂纹石板、局部雨水反光洼与入口三级矮石阶（彻底移除两侧笔直规则路缘石条！）。</summary>
        private static void BuildFlatCurbedCCurveRoad(Transform parent)
        {
            var cRoadCenterPts = new List<Vector3>();
            var cRoadLeftPts = new List<Vector3>();
            var cRoadRightPts = new List<Vector3>();
            for (int i = 2; i < CCurvePolyline.Length; i++)
            {
                Vector3 pt = CCurvePolyline[i];
                Vector3 tang = (i < CCurvePolyline.Length - 1) ? (CCurvePolyline[i + 1] - CCurvePolyline[i]) : (CCurvePolyline[i] - CCurvePolyline[i - 1]);
                tang.y = 0f;
                tang.Normalize();
                Vector3 leftIn = new Vector3(-tang.z, 0f, tang.x);

                pt.y = EvaluateWorldHeight(pt.x, pt.z) + 0.022f;
                cRoadCenterPts.Add(pt);
                cRoadLeftPts.Add(pt + leftIn * 1.15f);
                cRoadRightPts.Add(pt - leftIn * 1.15f);
            }
            PlaceGraveyardFlagstonesAlongPolyline(cRoadCenterPts.ToArray(), parent, 2.35f, 1.90f);
            PlaceGraveyardFlagstonesAlongPolyline(cRoadLeftPts.ToArray(), parent, 1.75f, 2.25f);
            PlaceGraveyardFlagstonesAlongPolyline(cRoadRightPts.ToArray(), parent, 1.75f, 2.25f);

            for (int seg = 4; seg < CCurvePolyline.Length - 1; seg++)
            {
                Vector3 a = CCurvePolyline[seg];
                Vector3 b = CCurvePolyline[seg + 1];
                Vector3 dirXZ = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                if (seg == 4)
                {
                    Vector3 stairPos = Vector3.Lerp(a, b, 0.55f);
                    stairPos.y = a.y - 0.04f;
                    Quaternion stairRot = Quaternion.LookRotation(-dirXZ, Vector3.up);
                    PlaceAlignedPrefab(GE + "SM_Stairs_02a.prefab", parent, stairPos, stairRot, new Vector3(0.76f, 0.44f, 1.22f), 0.04f, true, "C形悬崖路入口唯一三级矮石阶");
                }
                else
                {
                    Vector3 puddlePos = Vector3.Lerp(a, b, 0.48f);
                    puddlePos.y = SummitPlateauY + 0.038f;
                    PlaceAlignedPrefab(GE + "SM_Puddle.prefab", parent, puddlePos, Quaternion.Euler(0f, seg * 47f, 0f), new Vector3(0.58f, 1f, 0.44f), 0.0f, false);
                }
            }
        }

        /// <summary>
        /// 构建区块五（山巅圆广场方案2 + 精修版B1抬高石棺祭祀副台 + 图2凹凸弧形板岩山壁）：
        /// 1. 取消入口笔直规则路缘，改为两级弧形过渡石阶与右侧崩塌岩湾自然展宽汇入直径24m同心圆广场；
        /// 2. 左上方（-vAx侧）筑起+1.75m精修版B1石棺祭祀副台：前设石雕宝瓶栏杆（左端局部残断如用户图2）、中央5.6m七级石阶与双哀悼石像，台上铺湿石板与镜面浅雨水洼，中央雕花阶座置半启浮雕盖主骑士石棺与白烛群，背嵌三尖拱镂空哥特祭坛残屏，左翼立高石柱与两截倾倒断柱（对齐图2），右翼配副棺与枯树。
        /// </summary>
        private static void BuildBlock5SummitGraveyardAndCathedralBoss(Transform root, Transform enemyRoot)
        {
            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            Quaternion promRot = Quaternion.LookRotation(uAx, Vector3.up);
            Material coldSlateCliffMat = GetOrCreateSculptedCliffModuleMaterial();

            // 1. 方案2入口两级弧形过渡矮石阶（uP=3.2）与无规则路缘自然散铺湿石板步道 + 直径24m九圈同心圆楔形古石砖广场
            PlaceAlignedPrefab(GE + "SM_Stairs_02a.prefab", root, promOrig + 3.2f * uAx + new Vector3(0f, -0.18f, 0f), Quaternion.LookRotation(-uAx, Vector3.up), new Vector3(0.72f, 0.28f, 1.38f), 0.02f, true, "山巅圆广场入口过渡矮石阶");
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 1.5f * uAx, promOrig + 20.5f * uAx }, root, 2.55f, 1.90f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 44.5f * uAx, promOrig + 65.2f * uAx }, root, 2.55f, 1.90f);

            Vector3 plazaCenter = promOrig + 32.5f * uAx;
            plazaCenter.y = SummitPlateauY;
            CreateConcentricStonePlaza(root, "山巅直径24m同心圆楔形古石砖无篝火广场_概念图6", plazaCenter, promRot, 12.0f);

            const int curbRingSegs = 28;
            for (int c = 0; c < curbRingSegs; c++)
            {
                float ang = (c / (float)curbRingSegs) * Mathf.PI * 2f;
                float du = Mathf.Cos(ang);
                float dv = Mathf.Sin(ang);
                // 留出前后主通道口（|dv|<0.19）以及上方通往B1石棺祭祀副台石阶的北豁口（dv<-0.88）
                if (Mathf.Abs(dv) < 0.19f || dv < -0.88f || (dv > 0.94f && Mathf.Abs(du) < 0.22f))
                {
                    continue;
                }
                Vector3 cp = plazaCenter + (du * 12.15f) * uAx + (dv * 12.15f) * vAx;
                cp.y = SummitPlateauY + 0.04f;
                Vector3 tang = (-Mathf.Sin(ang)) * uAx + Mathf.Cos(ang) * vAx;
                PlaceWallSegment(GE + "SM_Ledge_02a.prefab", root, cp, tang, new Vector3(1.0f, 1.28f, 0.78f), 0.04f);
            }

            // 2. 前庭崩塌岩湾湿石板散铺与环绕24m同心圆广场的阴云天光镜面浅雨水池
            var wetPromGrp = CreateChildGroup(root, "区域C1山巅前庭湿石板与环广场镜面浅雨水池");
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 10.0f * uAx - 5.8f * vAx, promOrig + 22.0f * uAx - 9.2f * vAx }, wetPromGrp, 2.25f, 2.25f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 13.5f * uAx + 5.2f * vAx, promOrig + 23.5f * uAx + 9.2f * vAx }, wetPromGrp, 2.25f, 2.25f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 46.0f * uAx - 6.8f * vAx, promOrig + 61.0f * uAx - 7.8f * vAx }, wetPromGrp, 2.25f, 2.25f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { promOrig + 46.0f * uAx + 5.8f * vAx, promOrig + 61.0f * uAx + 6.5f * vAx }, wetPromGrp, 2.15f, 2.25f);

            CreateOrganicShallowWaterSheet(
                wetPromGrp,
                "山巅圆广场南入口两侧镜面浅水池",
                "AreaC1_SouthForecourtWater",
                promOrig + 21.5f * uAx,
                promRot,
                new Vector2(22.5f, 21.5f),
                SummitPlateauY + 0.036f,
                seed: 7101,
                fillBias: 0.14f,
                dryCutoutCenterWorld: plazaCenter,
                dryCutoutRadius: 12.35f);

            CreateOrganicShallowWaterSheet(
                wetPromGrp,
                "山巅圆广场北侧教堂前庭镜面浅水池",
                "AreaC1_NorthForecourtWater",
                promOrig + 52.5f * uAx + 1.5f * vAx,
                promRot,
                new Vector2(20.5f, 20.5f),
                SummitPlateauY + 0.036f,
                seed: 7102,
                fillBias: 0.16f,
                dryCutoutCenterWorld: plazaCenter,
                dryCutoutRadius: 12.35f);

            // =========================================================================
            // 3. 精修版B1核心：圆广场上方（-vAx侧，uP=25.5..51.5, vP=-12.8..-23.0）抬高+1.75m石棺祭祀副台！
            // =========================================================================
            var sanctuaryGrp = CreateChildGroup(root, "山巅圆广场精修版B1_抬高石棺祭祀副台与三尖拱残屏");
            Vector3 sancFrontCenter = promOrig + 38.5f * uAx - 12.85f * vAx;
            sancFrontCenter.y = SummitPlateauY;
            const float sancRise = 1.75f;
            float sancTopY = SummitPlateauY + sancRise;
            Quaternion facePlazaRot = Quaternion.LookRotation(vAx, Vector3.up);

            CreateRaisedGothicSanctuaryTerraceB1(
                sanctuaryGrp,
                "精修版B1_抬高1.75米石棺祭祀副台砌体",
                sancFrontCenter,
                vAx,
                terraceWidth: 26.0f,
                terraceDepth: 10.2f,
                riseHeight: sancRise);

            // 副台前缘哥特石雕宝瓶栏杆（左翼端部局部崩断缺口以1:1还原用户图2右下角残断石栏与积水！）
            float[] leftBanisterOffsets = { -10.8f, -7.6f }; // -4.5f处留出图2同款残断豁口！
            foreach (float bo in leftBanisterOffsets)
            {
                PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, sancFrontCenter + bo * uAx + new Vector3(0f, sancRise, 0f), uAx, new Vector3(0.95f, 0.92f, 0.92f), 0.04f);
            }
            float[] rightBanisterOffsets = { 4.6f, 7.8f, 11.0f };
            foreach (float bo in rightBanisterOffsets)
            {
                PlaceWallSegment(GE + "SM_Banister_01a.prefab", sanctuaryGrp, sancFrontCenter + bo * uAx + new Vector3(0f, sancRise, 0f), uAx, new Vector3(0.95f, 0.92f, 0.92f), 0.04f);
            }

            // 石阶顶端双望柱上的风化哀悼石像与火盆灯座（B1标志性仪式入口！）
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_death_statue.prefab", sanctuaryGrp, sancFrontCenter - 3.16f * uAx + new Vector3(0f, sancRise + 0.50f, 0f), facePlazaRot, 2.05f, 0.92f, 0.02f, true, "B1祭祀台左望柱哀悼石像");
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_death_statue.prefab", sanctuaryGrp, sancFrontCenter + 3.16f * uAx + new Vector3(0f, sancRise + 0.50f, 0f), facePlazaRot, 2.05f, 0.92f, 0.02f, true, "B1祭祀台右望柱哀悼石像");

            // 副台台面湿石板散铺与浅雨水洼（对应B1与图2台面反光雨水洼！）
            PlaceGraveyardFlagstonesAlongPolyline(new[] { sancFrontCenter - 10.5f * uAx - 2.6f * vAx + Vector3.up * (sancRise + 0.02f), sancFrontCenter + 10.5f * uAx - 2.6f * vAx + Vector3.up * (sancRise + 0.02f) }, sanctuaryGrp, 2.15f, 2.25f);
            PlaceGraveyardFlagstonesAlongPolyline(new[] { sancFrontCenter - 9.5f * uAx - 7.4f * vAx + Vector3.up * (sancRise + 0.02f), sancFrontCenter + 9.5f * uAx - 7.4f * vAx + Vector3.up * (sancRise + 0.02f) }, sanctuaryGrp, 2.15f, 2.25f);
            CreateOrganicShallowWaterSheet(
                sanctuaryGrp,
                "B1石棺祭祀副台镜面浅雨水洼",
                "AreaC1_SanctuaryB1Puddles",
                sancFrontCenter - 4.2f * vAx,
                facePlazaRot,
                new Vector2(22.0f, 7.6f),
                sancTopY + 0.035f,
                seed: 7188,
                fillBias: 0.14f,
                dryCutoutCenterWorld: sancFrontCenter - 5.05f * vAx,
                dryCutoutRadius: 3.1f);

            // 中央两级雕花阶座（高sancTopY+0.42m）上的半启浮雕盖主骑士石棺与融化白烛群！
            Vector3 mainSarcPos = sancFrontCenter - 5.05f * vAx + new Vector3(0f, sancRise + 0.42f, 0f);
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sarcophagus_01.prefab", sanctuaryGrp, mainSarcPos, promRot, Vector3.one * 1.12f, 0.02f, true, "B1祭祀台中央主石棺");
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sarcophagus_plate_sculpt.prefab", sanctuaryGrp, mainSarcPos + 0.86f * Vector3.up + 0.28f * vAx + 0.18f * uAx, promRot * Quaternion.Euler(0f, 14f, 0f), Vector3.one * 1.08f, 0.0f, true, "B1祭祀台微错位浮雕骑士棺盖");
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_01.prefab", sanctuaryGrp, mainSarcPos + 2.15f * vAx - 0.85f * uAx - 0.40f * Vector3.up, facePlazaRot, Vector3.one * 1.35f, 0.01f, false);
            PlaceAlignedPrefab(DFE + "Props/SM_candle_set_02.prefab", sanctuaryGrp, mainSarcPos + 2.15f * vAx + 0.95f * uAx - 0.40f * Vector3.up, facePlazaRot, Vector3.one * 1.28f, 0.01f, false);
            CreateWarmPointLight(sanctuaryGrp, "B1石棺祭坛烛火柔光", mainSarcPos + 1.4f * vAx + 1.1f * Vector3.up, 9.5f, 1.8f, new Color(1.0f, 0.72f, 0.38f));

            // 副台正后方三尖拱镂空哥特祭坛残屏（前移至sancFrontCenter - 7.35m处，完整矗立在凹凸岩壁前绝不被岩壁吞没！）
            Vector3 screenCenter = sancFrontCenter - 7.35f * vAx + new Vector3(0f, sancRise, 0f);
            GameObject midScreenArch = PlaceWallSegment(GE + "SM_WindowWall_02a.prefab", sanctuaryGrp, screenCenter, uAx, new Vector3(0.88f, 0.86f, 0.85f), 0.12f, true, "B1后壁中央高挑哥特花窗尖拱屏");
            float mTop = (midScreenArch != null && TryComputeMeshWorldBounds(midScreenArch, out Bounds msb)) ? (msb.max.y - 0.12f) : (sancTopY + 8.6f);
            CreateGothicGablePediment(sanctuaryGrp, "CoA_SanctuaryB1_CenterGable", new Vector3(screenCenter.x, mTop, screenCenter.z), facePlazaRot, 6.2f, 2.75f, 0.82f, true, false);
            PlacePrefabScaledToHeight(DFE + "Modular Pieces/SM_arch_01.prefab", sanctuaryGrp, screenCenter - 5.45f * uAx, facePlazaRot, 5.85f, 0.96f, 0.06f, true, "B1后壁左翼哥特尖拱");
            PlacePrefabScaledToHeight(DFE + "Modular Pieces/SM_arch_01.prefab", sanctuaryGrp, screenCenter + 5.45f * uAx, facePlazaRot, 5.85f, 0.96f, 0.06f, true, "B1后壁右翼哥特尖拱");
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", sanctuaryGrp, screenCenter - 3.15f * uAx + 0.15f * vAx, facePlazaRot, 7.6f, 0.55f, 0.08f);
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", sanctuaryGrp, screenCenter + 3.15f * uAx + 0.15f * vAx, facePlazaRot, 7.6f, 0.55f, 0.08f);

            // 左翼（图2核心构图！）：1根4.65m高挑修长16棱凹槽古典石柱 + 2截横卧倾倒断圆石柱 + 2座石十字碑与残石堆！
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼高挑直立凹槽古石柱_图2", "B1_StandingColumn", sancFrontCenter - 9.8f * uAx - 5.6f * vAx + Vector3.up * sancRise, facePlazaRot, shaftLength: 4.65f, shaftRadius: 0.32f, hasBaseAndCapital: true);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼倾倒断圆石柱_后段_图2", "B1_FallenDrumBack", sancFrontCenter - 8.6f * uAx - 5.8f * vAx + Vector3.up * (sancRise + 0.30f), facePlazaRot * Quaternion.Euler(88f, 58f, 0f), shaftLength: 2.95f, shaftRadius: 0.30f, hasBaseAndCapital: false);
            CreateCarvedStoneColumnSegment(sanctuaryGrp, "B1左翼倾倒断圆石柱_前段_图2", "B1_FallenDrumFront", sancFrontCenter - 6.6f * uAx - 1.6f * vAx + Vector3.up * (sancRise + 0.30f), facePlazaRot * Quaternion.Euler(86f, -52f, 0f), shaftLength: 2.35f, shaftRadius: 0.29f, hasBaseAndCapital: false);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", sanctuaryGrp, sancFrontCenter - 7.2f * uAx - 4.3f * vAx + Vector3.up * sancRise, facePlazaRot * Quaternion.Euler(0f, -12f, 4f), 1.95f, 1.0f, 0.05f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_stone_cross_01.prefab", sanctuaryGrp, sancFrontCenter - 4.8f * uAx - 4.5f * vAx + Vector3.up * sancRise, facePlazaRot * Quaternion.Euler(0f, 10f, -3f), 1.82f, 1.0f, 0.05f);
            PlaceAlignedPrefab(GE + "SM_Debris_01a.prefab", sanctuaryGrp, sancFrontCenter - 8.2f * uAx - 4.4f * vAx + Vector3.up * (sancRise + 0.03f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 0.85f, 0.04f);

            // 右翼：副骑士石棺、矮断柱墩、古墓碑与苍劲无叶枯树！
            PlaceAlignedPrefab(GY + "Prefabs/Props/prefab_sarcophagus_stone_knight.prefab", sanctuaryGrp, sancFrontCenter + 7.4f * uAx - 4.8f * vAx + Vector3.up * sancRise, facePlazaRot, Vector3.one * 1.02f, 0.03f);
            PlacePrefabScaledToHeight(GY + "Prefabs/Props/prefab_column_square_02.prefab", sanctuaryGrp, sancFrontCenter + 9.6f * uAx - 5.8f * vAx + Vector3.up * sancRise, facePlazaRot, 2.45f, 0.82f, 0.06f);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab", sanctuaryGrp, sancFrontCenter + 10.6f * uAx - 6.6f * vAx + Vector3.up * sancRise, facePlazaRot * Quaternion.Euler(0f, -28f, 5f), Vector3.one * 1.02f, 0.35f, false);
            PlaceAlignedPrefab(GY + "Trees/Prefabs/Prefab_Roots_3.prefab", sanctuaryGrp, screenCenter - 8.5f * uAx + Vector3.up * 2.8f, facePlazaRot * Quaternion.Euler(14f, 0f, 0f), Vector3.one * 1.45f, 0.0f, false);

            // 弧形松岭冠顶（生长于19.8m凹凸弧形板岩崖顶平台之上，杜绝悬空或陷埋！）
            float[] sanctuaryCrownFirUs = { 12.0f, 20.5f, 28.5f, 37.0f, 45.5f, 54.0f, 62.5f, 70.5f };
            for (int lf = 0; lf < sanctuaryCrownFirUs.Length; lf++)
            {
                float uF = sanctuaryCrownFirUs[lf];
                float arcF = Smoothstep(15.0f, 27.0f, uF) * Smoothstep(66.0f, 53.5f, uF);
                float vF = Mathf.Lerp(-23.5f, -29.8f, arcF) - (lf % 2) * 2.4f;
                Vector3 lfPos = promOrig + uF * uAx + vF * vAx;
                lfPos.y = SummitPlateauY + 19.6f;
                PlaceAlignedPrefab(FT + "prefab_Trial_Fir_03_Medium.prefab", sanctuaryGrp, lfPos, Quaternion.Euler(0f, lf * 73f, 0f), Vector3.one * (1.02f + (lf % 3) * 0.14f), 0.75f, false);
            }

            // 4. 东南侧（+vAx侧，方案2崩塌岩湾）紧凑扁平棱角板岩唇口包石（内收于悬崖边缘内侧，绝不向云海悬空飘出！）
            var jaggedRimGrp = CreateChildGroup(root, "区域C1方案2东南崩塌岩湾多层棱角边缘岩群");
            string[] c1CliffModules =
            {
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_01.prefab",
                GY + "Prefabs/Foliage and Enviro/prefab_Big_rock_3_02.prefab"
            };
            for (int r = 0; r < 14; r++)
            {
                float ur = Mathf.Lerp(5.5f, 40.5f, r / 13f);
                EvaluateSummitPromontoryHalfWidths(ur, out _, out float rightBrinkV);
                Vector3 rp = promOrig + ur * uAx + (rightBrinkV - 0.85f) * vAx;
                rp.y = SummitPlateauY - 1.6f;
                GameObject rimGo = PlaceAlignedPrefab(
                    c1CliffModules[r % c1CliffModules.Length],
                    jaggedRimGrp,
                    rp,
                    Quaternion.LookRotation(vAx, Vector3.up) * Quaternion.Euler(0f, (r * 83f) % 360f, 0f),
                    new Vector3(1.05f, 0.85f, 1.05f),
                    0.0f,
                    true,
                    $"崖唇嵌合岩_C1东南岬角_{r + 1}");
                if (rimGo != null)
                {
                    foreach (MeshRenderer mr in rimGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = coldSlateCliffMat;
                    }
                    if (TryComputeMeshWorldBounds(rimGo, out Bounds rb))
                    {
                        float topTarget = SummitPlateauY + 0.06f - (r % 3) * 0.18f;
                        rimGo.transform.position += new Vector3(0f, topTarget - rb.max.y, 0f);
                    }
                }
            }

            // 5. 右侧（东南/+vAx侧，uP=48.5, vP=+14.6）下沉1.20m半圆形哥特石雕栏杆观景台 + 圆广场右缘孤立扭曲枯树
            Vector3 lookoutDeckWorld = promOrig + 48.5f * uAx + 14.6f * vAx;
            lookoutDeckWorld.y = SummitPlateauY - 1.20f;
            CreateSemicircularBalustradeLookout(
                root,
                "区域C1右侧下沉1.2米半圆石雕栏杆观景台",
                lookoutDeckWorld,
                vAx,
                outerRadius: 7.15f,
                riseToMainPlaza: 1.20f);

            PlaceAlignedPrefab(
                GY + "Trees/Prefabs/Prefab_Dead_Tree_2.prefab",
                root,
                promOrig + 39.2f * uAx + 11.4f * vAx,
                promRot * Quaternion.Euler(0f, 38f, -6f),
                Vector3.one * 1.05f,
                0.32f,
                false,
                "区域C1圆广场右缘孤立扭曲枯树");

            // 6. 主教堂正门全宽庄严大石阶与左右哥特尖拱残翼墙（左翼紧接B1弧形岩壁东端，无缝过渡至北教堂左塔！）
            CreateMonumentalStoneStaircase(
                root,
                "区域C1北教堂正门全宽庄严石阶",
                "AreaC1_CathedralWideFrontSteps",
                promOrig + 72.8f * uAx + new Vector3(0f, 1.81f, 0f),
                -uAx,
                clearWidth: 16.4f,
                totalDrop: 1.81f,
                totalRun: 7.60f,
                stepCount: 11,
                buildSideCheekWalls: false);

            var wingRuins = CreateChildGroup(root, "区域C1主教堂前庭左右哥特尖拱花窗残翼墙");
            Vector3 leftWingPos = promOrig + 60.5f * uAx - 13.8f * vAx;
            GameObject leftWingArch = PlaceWallSegment(
                GE + "SM_WindowWall_02a.prefab",
                wingRuins,
                leftWingPos,
                uAx,
                new Vector3(0.92f, 0.72f, 0.82f),
                0.14f,
                true,
                "主教堂左前侧独立哥特尖拱残翼墙");
            float lwTop = (leftWingArch != null && TryComputeMeshWorldBounds(leftWingArch, out Bounds lwb)) ? (lwb.max.y - 0.12f) : (SummitPlateauY + 7.6f);
            CreateGothicGablePediment(wingRuins, "CoA_AreaC1_LeftWingBrokenGable", new Vector3(leftWingPos.x, lwTop, leftWingPos.z), Quaternion.LookRotation(vAx, Vector3.up), 6.5f, 3.1f, 0.85f, true, false);
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", wingRuins, leftWingPos - 3.35f * uAx, promRot, 8.8f, 0.52f, 0.08f);

            Vector3 rightWingPos = promOrig + 62.5f * uAx + 10.6f * vAx;
            GameObject rightWingArch = PlaceWallSegment(
                GE + "SM_WindowWall_02a.prefab",
                wingRuins,
                rightWingPos,
                uAx,
                new Vector3(0.92f, 0.70f, 0.78f),
                0.14f,
                false,
                "主教堂右前侧独立哥特尖拱残翼墙");
            float rwTop = (rightWingArch != null && TryComputeMeshWorldBounds(rightWingArch, out Bounds rwb)) ? (rwb.max.y - 0.12f) : (SummitPlateauY + 7.4f);
            CreateGothicGablePediment(wingRuins, "CoA_AreaC1_RightWingBrokenGable", new Vector3(rightWingPos.x, rwTop, rightWingPos.z), Quaternion.LookRotation(-vAx, Vector3.up), 6.2f, 2.9f, 0.85f, true, false);
            PlacePrefabScaledToHeight(GE + "SM_ButtressPier_01a.prefab", wingRuins, rightWingPos + 3.20f * uAx, promRot, 8.5f, 0.52f, 0.08f);
            PlaceWallSegment(GE + "SM_Wall_8x8_Broken_01h.prefab", wingRuins, promOrig + 57.6f * uAx + 10.6f * vAx, uAx, new Vector3(0.55f, 0.68f, 0.42f), 0.16f);

            // 7. 半浸于浅雨水池中的古老风化歪斜墓碑群与两侧拾取魂光
            string[] graves =
            {
                GE + "SM_Grave_01a.prefab", GE + "SM_Grave_02a.prefab", GE + "SM_Grave_03a.prefab",
                GE + "SM_Grave_07a.prefab", GE + "SM_Grave_10a.prefab",
                GY + "Prefabs/Props/prefab_Grave_1.prefab", GY + "Prefabs/Props/prefab_Grave_3.prefab"
            };
            (float gu, float gv, float yaw)[] graveSpots =
            {
                (16.5f, -5.8f, 8f), (19.2f, -8.5f, -12f), (15.8f, 6.2f, 14f), (19.5f, 8.8f, -8f),
                (27.0f, 13.4f, 12f), (47.2f, -6.2f, -6f), (54.5f, -7.8f, 15f), (59.2f, -6.5f, -9f),
                (47.8f, 5.4f, -11f), (52.6f, 6.8f, 9f), (58.2f, 5.8f, -7f)
            };
            for (int g = 0; g < graveSpots.Length; g++)
            {
                var gs = graveSpots[g];
                Vector3 gp = promOrig + gs.gu * uAx + gs.gv * vAx;
                gp.y = SummitPlateauY;
                Quaternion gRot = Quaternion.LookRotation(-uAx, Vector3.up) * Quaternion.Euler((g % 2 == 0 ? 4f : -4f), gs.yaw, (g % 3 - 1) * 4f);
                PlaceAlignedPrefab(graves[g % graves.Length], root, gp, gRot, Vector3.one * 0.98f, 0.08f);
            }

            SpawnScenePickup(
                root,
                "山巅B1石棺祭祀副台拾取点_楔形石",
                mainSarcPos + 1.85f * vAx + new Vector3(0f, 0.15f, 0f),
                "Assets/Data/Inventory/UpgradeStone_Test.asset",
                1,
                "coa_upper_plaza_west_ledge_01",
                new Color(0.92f, 0.96f, 1f));

            SpawnScenePickup(
                root,
                "山巅右侧半圆石栏观景台拾取点",
                lookoutDeckWorld + vAx * 4.8f + new Vector3(0f, 0.55f, 0f),
                "Assets/Data/Inventory/UpgradeStone_Test.asset",
                2,
                "coa_upper_plaza_east_trail_01",
                new Color(0.95f, 0.85f, 0.65f));

            // 8. 北方七跨主教堂（naveEntry同步位于Y=+3.31m）内部烛台列、后山墙拼缝封堵与GreatswordBoss首领
            Vector3 naveEntry = new Vector3(-8.40f, SummitPlateauY + 1.81f, 115.30f);
            Vector3 seamBack = naveEntry + 69.12f * uAx;
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", root, new Vector3(seamBack.x, SummitPlateauY + 14.8f, seamBack.z) - 5.45f * vAx, vAx, new Vector3(0.55f, 2.35f, 0.65f), 0.0f, false);
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", root, new Vector3(seamBack.x, SummitPlateauY + 14.8f, seamBack.z) + 5.45f * vAx, vAx, new Vector3(0.55f, 2.35f, 0.65f), 0.0f, false);
            PlaceWallSegment(DFE + "Modular Pieces/SM_wall_stoneblocks_01.prefab", root, new Vector3(seamBack.x, SummitPlateauY + 23.65f, seamBack.z), vAx, new Vector3(0.55f, 0.85f, 2.25f), 0.0f, false);

            for (int bay = 0; bay < 5; bay++)
            {
                float uBay = 9.5f + bay * 8.0f;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 candPos = naveEntry + uBay * uAx + (side * 7.55f) * vAx;
                    PlaceAlignedPrefab(DFE + "Props/SM_candelabra.prefab", root, candPos, Quaternion.LookRotation(-side * vAx, Vector3.up), Vector3.one * 1.15f, 0.02f, false);
                    if (bay % 2 == 0)
                    {
                        CreateWarmPointLight(root, $"主教堂中殿烛台暖光_{bay}_{side}", candPos + new Vector3(0f, 1.85f, 0f), 8.5f, 1.35f, new Color(1.0f, 0.72f, 0.36f));
                    }
                }
            }

            GameObject bossPrefab = LoadPrefab("Assets/Art/Prefabs/Enemies/GreatswordBoss.prefab");
            if (bossPrefab != null)
            {
                Vector3 naveBossPos = naveEntry + 21.0f * uAx;
                var boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, enemyRoot);
                boss.name = "GreatswordBoss_圣堂骑士亚斯特拉罕";
                boss.transform.position = naveBossPos;
                boss.transform.rotation = Quaternion.LookRotation(-uAx, Vector3.up);
            }
        }

        /// <summary>在四周山脊、概念图1西南远景松岭、东南遮挡巨峰、概念图3与5对岸绝壁台地、以及区域C1左侧森林台坎布置北方常青冷杉林。</summary>
        private static void PopulateEnclosingMountainForests(Transform root)
        {
            string[] conifers =
            {
                FT + "prefab_Trial_Fir_03_Medium.prefab",
                FT + "prefab_Trial_Fir_03_Medium.prefab",
                FT + "prefab_Trial_Fir_05_cheap.prefab"
            };

            var rng = new System.Random(20261209);
            (float x0, float x1, float z0, float z1, int count, float sMin, float sMax)[] zones =
            {
                (-106f, -75f, -44f, 28f, 42, 0.90f, 1.38f),     // 紧凑收紧后的西山墓门冠顶常青冷杉林
                (-72f, 62f, 25.8f, 58.0f, 295, 0.88f, 1.38f),   // 后退后的北山脊平顶层岩崖顶浓密冷杉林与C形路内山森林
                (-2.0f, 72f, -63f, -4.5f, 310, 0.92f, 1.42f),   // 加厚后的东南整片高山体顶部常青冷杉密林
                (-7.5f, 5.8f, -38.5f, -9.2f, 45, 0.92f, 1.38f), // 新增东南视线遮挡巨峰（+28.5m）冠顶浓密冷杉林
                (-24f, 2.0f, -66f, -20f, 85, 0.88f, 1.32f),     // S形石像山道西侧山脊冷杉林
                (-65f, 38f, 55f, 145f, 185, 0.92f, 1.38f)       // 区域C1左侧主岛自然松林山肩常青冷杉森林带
            };

            foreach (var z in zones)
            {
                for (int i = 0; i < z.count; i++)
                {
                    float fx = Mathf.Lerp(z.x0, z.x1, (float)rng.NextDouble());
                    float fz = Mathf.Lerp(z.z0, z.z1, (float)rng.NextDouble());
                    float fy = EvaluateWorldHeight(fx, fz);
                    if (fx > -73.5f && fx < 18.5f && fz > -30.5f && fz < 25.5f && fy < 16.0f)
                    {
                        continue;
                    }
                    DistanceToPolylineXZ(fx, fz, SouthSoulAlcovePolyline, out float dSa, out _);
                    DistanceToPolylineXZ(fx, fz, SCanyonPolyline, out float dSc, out _);
                    DistanceToPolylineXZ(fx, fz, CCurvePolyline, out float dCc, out _);
                    if (dSa < 8.0f || dSc < 15.5f || dCc < 6.2f)
                    {
                        continue;
                    }
                    if (fx > -28f && fx < 5.5f && fz > -94f && fz < -60f && fy > -10f && fy < 18f)
                    {
                        continue;
                    }
                    float dxProm = fx - 52f;
                    float dzProm = fz - 70f;
                    float uProm = -0.80f * dxProm + 0.60f * dzProm;
                    float vProm = 0.60f * dxProm + 0.80f * dzProm;
                    float hsCliffV = (uProm < 76.5f) ? (EvaluateSummitHorseshoeCliffV(Mathf.Max(0f, uProm)) - 2.65f) : -24.5f;
                    if (uProm > -4f && uProm < 164f && vProm > hsCliffV && vProm < 25.0f)
                    {
                        continue;
                    }

                    if (fy < -32f || fy > 42f)
                    {
                        // 东南整体实心岩冠（X=5..68, Z=-61..-5）已移除表层Terrain薄片，改为射线直接探测实心阶梯山冠着陆点植树
                        if (fx > 5.0f && fx < 68.0f && fz > -61.0f && fz < -5.0f
                            && Physics.Raycast(new Vector3(fx, 48.0f, fz), Vector3.down, out RaycastHit seCrownHit, 20.0f, ~0, QueryTriggerInteraction.Ignore)
                            && seCrownHit.point.y >= 31.8f
                            && seCrownHit.normal.y >= 0.54f)
                        {
                            float seSc = Mathf.Lerp(z.sMin, z.sMax, (float)rng.NextDouble());
                            Quaternion seRot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                            PlaceAlignedPrefab(conifers[rng.Next(conifers.Length)], root, seCrownHit.point, seRot, Vector3.one * seSc, 1.05f, false);
                        }
                        continue;
                    }

                    float hxp = EvaluateWorldHeight(fx + 3.2f, fz);
                    float hxm = EvaluateWorldHeight(fx - 3.2f, fz);
                    float hzp = EvaluateWorldHeight(fx, fz + 3.2f);
                    float hzm = EvaluateWorldHeight(fx, fz - 3.2f);
                    float minNeighborH = Mathf.Min(Mathf.Min(hxp, hxm), Mathf.Min(hzp, hzm));
                    // 距任何陡坡或悬崖边缘3.2m以内禁止植树，并将入土基准对齐周围最低地面，100%根除远景天际线悬空树根！
                    if (fy - minNeighborH > 0.80f)
                    {
                        continue;
                    }
                    float dhdx = (hxp - hxm) / 6.4f;
                    float dhdz = (hzp - hzm) / 6.4f;
                    if (dhdx * dhdx + dhdz * dhdz > 0.28f)
                    {
                        continue;
                    }

                    float sc = Mathf.Lerp(z.sMin, z.sMax, (float)rng.NextDouble());
                    Quaternion rot = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                    PlaceAlignedPrefab(conifers[rng.Next(conifers.Length)], root, new Vector3(fx, minNeighborH, fz), rot, Vector3.one * sc, 1.05f, false);
                }
            }
        }

        /// <summary>
        /// 全局防穿模消解检查：遍历全部近景山岩巨石实例，若与哥特废墟建筑、地下出生阶梯通道或全流程行走主路发生包围盒互穿，自动外推退让或剔除冗余穿模石块。
        /// </summary>
        private static int ResolveRockArchitectureIntersections(Scene scene, Transform rockRoot, Transform gothicRuinsRoot)
        {
            if (rockRoot == null)
            {
                return 0;
            }

            var archBoundsList = new List<Bounds>();
            if (gothicRuinsRoot != null)
            {
                for (int i = 0; i < gothicRuinsRoot.childCount; i++)
                {
                    Transform sub = gothicRuinsRoot.GetChild(i);
                    foreach (MeshRenderer mr in sub.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        if (mr.enabled && mr.bounds.size.y > 0.6f)
                        {
                            Bounds eb = mr.bounds;
                            eb.Expand(0.15f);
                            archBoundsList.Add(eb);
                        }
                    }
                }
            }

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "主轴建筑群_北教堂与中央石院" && TryComputeMeshWorldBounds(r, out Bounds cathB))
                {
                    cathB.Expand(0.25f);
                    archBoundsList.Add(cathB);
                }
            }

            // 地下出生墓室出口与东侧窄峡谷的精确无遮挡净空走廊包围盒（仅保护真实通行门洞与阶梯，不误推门框两侧嵌合山岩）
            var cryptExitClearBox = new Bounds(new Vector3(-86.5f, -2.0f, -0.5f), new Vector3(35.0f, 6.4f, 3.2f));
            var narrowGorgeClearBox = new Bounds(new Vector3(32.5f, 8.0f, -0.5f), new Vector3(36.0f, 20.0f, 5.6f));

            var rockCandidates = new List<Transform>();
            for (int g = 0; g < rockRoot.childCount; g++)
            {
                Transform subGrp = rockRoot.GetChild(g);
                for (int c = 0; c < subGrp.childCount; c++)
                {
                    rockCandidates.Add(subGrp.GetChild(c));
                }
            }

            int fixedCount = 0;
            for (int i = rockCandidates.Count - 1; i >= 0; i--)
            {
                Transform rt = rockCandidates[i];
                if (rt == null
                    || rt.name.StartsWith("CoA_Cliff_")
                    || rt.name.StartsWith("崖唇嵌合岩_")
                    || rt.name.StartsWith("墓门嵌合岩_")
                    || rt.name.StartsWith("石像嵌合岩_")
                    || !TryComputeMeshWorldBounds(rt.gameObject, out Bounds rb))
                {
                    continue;
                }

                // 1. 严禁任何巨石侵入地下出生阶梯与墓门出口净空通道
                if (rb.Intersects(cryptExitClearBox))
                {
                    if (rb.center.y > 3.6f)
                    {
                        rt.position += new Vector3(0f, (cryptExitClearBox.max.y + 0.15f) - rb.min.y, 0f);
                    }
                    else if (rb.center.z >= -0.5f)
                    {
                        rt.position += new Vector3(0f, 0f, (cryptExitClearBox.max.z + 0.20f) - rb.min.z);
                    }
                    else
                    {
                        rt.position -= new Vector3(0f, 0f, rb.max.z - (cryptExitClearBox.min.z - 0.20f));
                    }
                    fixedCount++;
                    TryComputeMeshWorldBounds(rt.gameObject, out rb);
                }

                // 1b. 严禁任何巨石横穿东侧幽暗窄峡谷内部通道
                if (rb.Intersects(narrowGorgeClearBox))
                {
                    if (rb.center.z >= -0.5f)
                    {
                        rt.position += new Vector3(0f, 0f, (narrowGorgeClearBox.max.z + 0.35f) - rb.min.z);
                    }
                    else
                    {
                        rt.position -= new Vector3(0f, 0f, rb.max.z - (narrowGorgeClearBox.min.z - 0.35f));
                    }
                    fixedCount++;
                    TryComputeMeshWorldBounds(rt.gameObject, out rb);
                }

                // 2. 严禁山岩与哥特建筑墙体、尖拱、花窗或方塔互相穿模
                bool destroyed = false;
                foreach (Bounds ab in archBoundsList)
                {
                    if (!rb.Intersects(ab))
                    {
                        continue;
                    }

                    Vector3 pushDir = new Vector3(rb.center.x - ab.center.x, 0f, rb.center.z - ab.center.z);
                    if (pushDir.sqrMagnitude < 0.01f)
                    {
                        UnityEngine.Object.DestroyImmediate(rt.gameObject);
                        destroyed = true;
                        fixedCount++;
                        break;
                    }
                    pushDir.Normalize();
                    float overlapX = (rb.extents.x + ab.extents.x) - Mathf.Abs(rb.center.x - ab.center.x);
                    float overlapZ = (rb.extents.z + ab.extents.z) - Mathf.Abs(rb.center.z - ab.center.z);
                    float pushDist = Mathf.Min(overlapX, overlapZ) + 0.35f;
                    rt.position += pushDir * pushDist;
                    fixedCount++;
                    TryComputeMeshWorldBounds(rt.gameObject, out rb);
                }
                if (destroyed)
                {
                    continue;
                }

                // 3. 严禁任何近景巨石侵入C形平直悬崖路与S形石像山道的行走中心净宽
                if (!rt.name.Contains("悬挑"))
                {
                    DistanceToPolylineXZ(rb.center.x, rb.center.z, SCanyonPolyline, out float dSc, out float ySc);
                    float rockHorizRad = Mathf.Max(rb.extents.x, rb.extents.z) * 0.72f;
                    if (dSc < rockHorizRad + 2.25f && rb.min.y < ySc + 3.2f && rb.max.y > ySc + 0.20f)
                    {
                        float eps = 0.5f;
                        DistanceToPolylineXZ(rb.center.x + eps, rb.center.z, SCanyonPolyline, out float scDx, out _);
                        DistanceToPolylineXZ(rb.center.x, rb.center.z + eps, SCanyonPolyline, out float scDz, out _);
                        Vector3 awaySc = new Vector3(scDx - dSc, 0f, scDz - dSc);
                        if (awaySc.sqrMagnitude > 1e-5f)
                        {
                            awaySc.Normalize();
                            rt.position += awaySc * ((rockHorizRad + 2.40f) - dSc);
                            fixedCount++;
                            TryComputeMeshWorldBounds(rt.gameObject, out rb);
                        }
                    }

                    DistanceToPolylineXZ(rb.center.x, rb.center.z, CCurvePolyline, out float dCc, out float yCc);
                    if (dCc < rb.extents.x * 0.72f + 1.75f && rb.min.y < yCc + 3.0f && rb.max.y > yCc + 0.25f)
                    {
                        float eps = 0.5f;
                        DistanceToPolylineXZ(rb.center.x + eps, rb.center.z, CCurvePolyline, out float dxPlus, out _);
                        DistanceToPolylineXZ(rb.center.x, rb.center.z + eps, CCurvePolyline, out float dzPlus, out _);
                        Vector3 awayDir = new Vector3(dxPlus - dCc, 0f, dzPlus - dCc);
                        if (awayDir.sqrMagnitude > 1e-5f)
                        {
                            awayDir.Normalize();
                            rt.position += awayDir * ((rb.extents.x * 0.72f + 1.85f) - dCc);
                            fixedCount++;
                            TryComputeMeshWorldBounds(rt.gameObject, out rb);
                        }
                    }

                    // 4. 全局防悬空石块核查
                    float sampleEx = Mathf.Min(2.4f, rb.extents.x * 0.55f);
                    float sampleEz = Mathf.Min(2.4f, rb.extents.z * 0.55f);
                    float hC = EvaluateWorldHeight(rb.center.x, rb.center.z);
                    float h1 = EvaluateWorldHeight(rb.center.x - sampleEx, rb.center.z - sampleEz);
                    float h2 = EvaluateWorldHeight(rb.center.x + sampleEx, rb.center.z - sampleEz);
                    float h3 = EvaluateWorldHeight(rb.center.x - sampleEx, rb.center.z + sampleEz);
                    float h4 = EvaluateWorldHeight(rb.center.x + sampleEx, rb.center.z + sampleEz);
                    float maxGroundY = Mathf.Max(hC, Mathf.Max(Mathf.Max(h1, h2), Mathf.Max(h3, h4)));
                    float minGroundY = Mathf.Min(hC, Mathf.Min(Mathf.Min(h1, h2), Mathf.Min(h3, h4)));

                    if (maxGroundY < rb.min.y - 1.2f)
                    {
                        UnityEngine.Object.DestroyImmediate(rt.gameObject);
                        fixedCount++;
                        continue;
                    }
                    if (minGroundY < -25.0f && hC < rb.min.y - 0.5f)
                    {
                        UnityEngine.Object.DestroyImmediate(rt.gameObject);
                        fixedCount++;
                        continue;
                    }
                    if (rb.min.y > hC - 0.25f && rb.size.y < 14.0f)
                    {
                        rt.position -= new Vector3(0f, rb.min.y - (hC - 0.85f), 0f);
                        fixedCount++;
                    }
                }
            }

            return fixedCount;
        }

        /// <summary>沿给定折线铺设多样化的PBR Graveyard原版11cm薄风化裂纹墓道碎石板（交替8种石板组与180度朝向避免重复纹理）。</summary>
        private static void PlaceGraveyardFlagstonesAlongPolyline(Vector3[] pts, Transform parent, float scaleXZ, float stepMeters)
        {
            string[] tiles =
            {
                GY + "Prefabs/Props/prefab_tile_set_01.prefab",
                GY + "Prefabs/Props/prefab_tile_set_02.prefab",
                GY + "Prefabs/Props/prefab_tile_set_03.prefab",
                GY + "Prefabs/Props/prefab_tile_set_04.prefab",
                GY + "Prefabs/Props/prefab_tile_set_05.prefab",
                GY + "Prefabs/Props/prefab_tile_set_06.prefab",
                GY + "Prefabs/Props/prefab_tile_set_07.prefab",
                GY + "Prefabs/Props/prefab_tile_set_08.prefab"
            };
            int idx = 0;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                float segLen = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                int steps = Mathf.Max(1, Mathf.RoundToInt(segLen / stepMeters));
                Vector3 dirXZ = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                float slopeDeg = -Mathf.Atan2(b.y - a.y, Mathf.Max(0.1f, segLen)) * Mathf.Rad2Deg;

                for (int s = 0; s < steps; s++)
                {
                    float t = (s + 0.5f) / steps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    p.y = EvaluateWorldHeight(p.x, p.z) + 0.02f;
                    Quaternion rot = Quaternion.LookRotation(dirXZ, Vector3.up)
                                   * Quaternion.Euler(slopeDeg, 0f, 0f)
                                   * Quaternion.Euler(0f, (idx % 2) * 180f, 0f);
                    GameObject tileInst = PlaceAlignedPrefab(tiles[idx % tiles.Length], parent, p, rot, new Vector3(scaleXZ, scaleXZ, 0.35f), 0.03f, false);
                    if (tileInst != null)
                    {
                        foreach (Collider col in tileInst.GetComponentsInChildren<Collider>(true))
                        {
                            if (col != null) col.enabled = false;
                        }
                    }
                    idx++;
                }
            }
        }

        /// <summary>在指定位置实例化项目标准场景拾取物预制体并配置金色或冷白色发光核心与柔和外光晕。</summary>
        private static void SpawnScenePickup(
            Transform parent,
            string objName,
            Vector3 worldPos,
            string itemAssetPath,
            int count,
            string saveId,
            Color glowColor)
        {
            GameObject pickupPrefab = LoadPrefab("Assets/Data/Inventory/PickUp_Test.prefab");
            if (pickupPrefab == null)
            {
                return;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab, parent);
            inst.name = objName;
            inst.transform.position = worldPos;
            inst.transform.rotation = Quaternion.identity;

            var ec = inst.GetComponent<EventCasterManager>();
            if (ec != null)
            {
                ec.EventName = "Pickup";
                ec.Active = true;
                ec.pickupCount = Mathf.Max(1, count);
                ec.pickupSaveId = saveId;
                ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(itemAssetPath);
                if (item != null)
                {
                    ec.pickupItem = item;
                }
                EditorUtility.SetDirty(ec);
            }

            bool isWhiteSoul = glowColor.b > 0.8f;
            string suffix = isWhiteSoul ? "White" : "Gold";
            string orbMatPath = GeneratedMatDir + "/CoA_SoulOrb_" + suffix + ".mat";
            string haloMatPath = GeneratedMatDir + "/CoA_SoulHalo_" + suffix + ".mat";
            Directory.CreateDirectory(GeneratedMatDir);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            Material orbMat = AssetDatabase.LoadAssetAtPath<Material>(orbMatPath);
            if (orbMat == null)
            {
                orbMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(orbMat, orbMatPath);
            }
            else if (unlitShader != null)
            {
                orbMat.shader = unlitShader;
            }
            Color coreColor = isWhiteSoul ? new Color(0.92f, 0.97f, 1.0f, 1f) : new Color(1.0f, 0.84f, 0.32f, 1f);
            orbMat.SetColor("_BaseColor", coreColor);
            EditorUtility.SetDirty(orbMat);

            foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.sharedMaterial = orbMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.transform.localScale = Vector3.one * 0.20f;
                EditorUtility.SetDirty(mr);
            }

            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (partShader != null)
            {
                Material haloMat = AssetDatabase.LoadAssetAtPath<Material>(haloMatPath);
                if (haloMat == null)
                {
                    haloMat = new Material(partShader);
                    AssetDatabase.CreateAsset(haloMat, haloMatPath);
                }
                else
                {
                    haloMat.shader = partShader;
                }
                haloMat.SetFloat("_Surface", 1f);
                haloMat.SetFloat("_Blend", 2f);
                haloMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                haloMat.SetInt("_DstBlend", (int)BlendMode.One);
                haloMat.SetInt("_ZWrite", 0);
                haloMat.renderQueue = 3000;
                Color haloCol = isWhiteSoul ? new Color(0.75f, 0.90f, 1.0f, 0.42f) : new Color(1.0f, 0.72f, 0.18f, 0.48f);
                haloMat.SetColor("_BaseColor", haloCol);
                EditorUtility.SetDirty(haloMat);

                var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                halo.name = "魂光柔和外晕";
                halo.transform.SetParent(inst.transform, false);
                halo.transform.localPosition = Vector3.zero;
                halo.transform.localScale = Vector3.one * 0.50f;
                var hc = halo.GetComponent<Collider>();
                if (hc != null)
                {
                    UnityEngine.Object.DestroyImmediate(hc);
                }
                var hmr = halo.GetComponent<MeshRenderer>();
                hmr.sharedMaterial = haloMat;
                hmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            CreateWarmPointLight(inst.transform, objName + "_微光", worldPos + new Vector3(0f, 0.20f, 0f), 5.2f, 2.5f, glowColor);
        }

        /// <summary>创建不产生额外阴影开销的柔和局部环境点光源。</summary>
        private static void CreateWarmPointLight(Transform parent, string name, Vector3 pos, float range, float intensity, Color color)
        {
            var lgo = new GameObject(name);
            lgo.transform.SetParent(parent, false);
            lgo.transform.position = pos;
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = range;
            lt.intensity = intensity;
            lt.color = color;
            lt.shadows = LightShadows.None;
        }

        /// <summary>判断碰撞体是否属于角色、首领或触发器，供静态地面与通道净空射线检查过滤使用。</summary>
        private static bool IsCharacterOrTriggerCollider(Collider col)
        {
            if (col == null || col.isTrigger || col is CharacterController || col is CapsuleCollider)
            {
                return true;
            }
            Transform t = col.transform;
            while (t != null)
            {
                if (t.name == "PlayerHandle" || t.name == "关卡敌人与Boss配置")
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }

        /// <summary>在平滑地面物理碰撞网格、阶梯斜坡与Ground物理层就绪后，按Ground与Obstacle物理碰撞几何重新烘焙全岛六大区块的NavMeshSurface导航网格。</summary>
        private static void RebuildSceneNavMesh(Scene scene)
        {
            Type surfaceType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
            Component targetSurface = null;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }
                foreach (Component comp in root.GetComponentsInChildren<Component>(true))
                {
                    if (comp != null && comp.GetType().Name == "NavMeshSurface")
                    {
                        targetSurface = comp;
                        surfaceType = comp.GetType();
                        break;
                    }
                }
                if (targetSurface != null)
                {
                    break;
                }
            }

            if (targetSurface == null && surfaceType != null)
            {
                Scene previousActive = SceneManager.GetActiveScene();
                if (previousActive != scene)
                {
                    SceneManager.SetActiveScene(scene);
                }
                var navGo = new GameObject("场景导航网格_NavMeshSurface");
                targetSurface = navGo.AddComponent(surfaceType);
            }

            if (targetSurface == null)
            {
                Debug.LogWarning("[CemeteryOfAshFullRouteBuilder] 未找到NavMeshSurface组件类型，跳过导航网格烘焙。");
                return;
            }

            targetSurface.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            targetSurface.transform.localScale = Vector3.one;
            if (!targetSurface.gameObject.activeSelf)
            {
                targetSurface.gameObject.SetActive(true);
            }

            var so = new SerializedObject(targetSurface);
            // 1 = CollectObjects.Volume：精确覆盖地下墓室、中央谷地、石像南崖场地、C形悬崖路、山巅圆广场与北教堂首领厅全岛可玩范围，排除千米外远景山岩
            SerializedProperty collectProp = so.FindProperty("m_CollectObjects");
            if (collectProp != null)
            {
                collectProp.intValue = 1;
            }
            SerializedProperty centerProp = so.FindProperty("m_Center");
            if (centerProp != null)
            {
                centerProp.vector3Value = new Vector3(-5.0f, 8.0f, 35.0f);
            }
            SerializedProperty sizeProp = so.FindProperty("m_Size");
            if (sizeProp != null)
            {
                sizeProp.vector3Value = new Vector3(280.0f, 80.0f, 320.0f);
            }
            SerializedProperty useGeoProp = so.FindProperty("m_UseGeometry");
            if (useGeoProp != null)
            {
                // 1 = NavMeshCollectGeometry.PhysicsColliders，强制基于平滑物理碰撞面与楼梯斜坡烘焙导航网格，避开三维碎石板与凸出双石圈渲染网格造成的断网
                useGeoProp.intValue = 1;
            }
            SerializedProperty maskProp = so.FindProperty("m_LayerMask");
            if (maskProp != null)
            {
                int navLayers = LayerMask.GetMask("Ground", "Obstacle");
                if (navLayers != 0)
                {
                    maskProp.intValue = navLayers;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            MethodInfo buildMethod = targetSurface.GetType().GetMethod("BuildNavMesh", BindingFlags.Public | BindingFlags.Instance);
            if (buildMethod != null)
            {
                buildMethod.Invoke(targetSurface, null);
                EditorUtility.SetDirty(targetSurface);
                EditorUtility.SetDirty(targetSurface.gameObject);
            }
        }

        /// <summary>沿玩家全流程跑图路线（适配平直+1.50m悬崖路与山巅广场）执行静态地面采样、角色头顶净空检查以及材质完整性核查。</summary>
        private static void RunAutomatedRouteAudit(Scene scene, int resolvedIntersections)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AuditReportPath));
            var sb = new StringBuilder();
            sb.AppendLine("# 《灰烬墓地》全流程六区块1:1重构自动巡检记录");
            sb.AppendLine();
            sb.AppendLine($"- 生成时间：`{DateTime.Now:yyyy-MM-dd HH:mm:ss}`");
            sb.AppendLine($"- 检查场景：`{scene.path}`");
            sb.AppendLine($"- 自动消解山岩与建筑/通道穿模次数：`{resolvedIntersections}`");

            int missingMats = 0;
            int errorShaders = 0;
            int totalRenderers = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    totalRenderers++;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null)
                        {
                            missingMats++;
                        }
                        else if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader")
                        {
                            errorShaders++;
                        }
                    }
                }
            }

            (string label, Vector3 probe)[] checkpoints =
            {
                ("区块一：地下墓室玩家出生点", new Vector3(-99.8f, -8.92f, -0.5f)),
                ("区块一：地下石阶中段与正置墓门通道", new Vector3(-81.2f, -4.12f, -0.5f)),
                ("区块一：西侧地表古石板平台", new Vector3(-65.0f, 0.87f, -0.5f)),
                ("区块一：南侧遗魂死胡同尽头", new Vector3(-69.8f, 1.42f, -21.8f)),
                ("区块二B1：中央哥特废墟主路中段", new Vector3(-25.0f, 0.05f, -0.5f)),
                ("区块二A2：西侧北向南下沉直跑石阶中段", new Vector3(-52.7f, -1.20f, -11.9f)),
                ("区块二A2：南缘下沉浅水悬崖台地中央", new Vector3(-32.5f, -2.38f, -18.5f)),
                ("区块二A2：东侧南向北回升直跑石阶中段", new Vector3(-11.9f, -1.20f, -11.9f)),
                ("区块二：窄山口前三岔路口", new Vector3(10.5f, 0.05f, -3.5f)),
                ("区块三：S形山道前段（Z=-13.5）", new Vector3(11.6f, -0.22f, -13.5f)),
                ("区块三：S形山道东弯（Z=-22.2）", new Vector3(12.2f, -0.48f, -22.2f)),
                ("区块三：S形山道中段（Z=-31.0）", new Vector3(3.8f, -0.78f, -31.0f)),
                ("区块三：S形山道西弯（Z=-40.0）", new Vector3(-2.8f, -1.05f, -40.0f)),
                ("区块三：S形山道南弯（Z=-51.8）", new Vector3(2.2f, -1.32f, -51.8f)),
                ("区块三：S形山道入石像口（Z=-69.2）", new Vector3(-5.80f, -1.60f, -69.2f)),
                ("区块三：石像战斗场地双圈湿石圆台中央", new Vector3(-9.5f, -2.34f, -76.5f)),
                ("区块四：东侧幽暗积水窄峡谷内部", new Vector3(31.0f, 0.26f, -0.5f)),
                ("区块四：C形平直贴山悬崖路中段", new Vector3(70.2f, SummitPlateauY + 0.04f, 38.5f)),
                ("区块五C1：山巅直径24m同心圆石砖广场", new Vector3(26.0f, SummitPlateauY + 0.11f, 89.5f)),
                ("区块五C1：山巅精修版B1双层石棺祭祀高台", new Vector3(15.2f, SummitPlateauY + 2.67f, 75.8f)),
                ("区块五C1：山巅右侧下沉半圆石栏观景台", new Vector3(22.96f, SummitPlateauY - 1.18f, 110.78f)),
                ("区块六：北教堂七跨中殿首领战区", new Vector3(-26.4f, SummitPlateauY + 1.81f, 128.8f))
            };

            // 沿S形石像山道逐段做胸口高度水平球体扫掠，100%确认全段无任何山岩或地形横挡
            bool sCanyonFullyOpen = true;
            string sCanyonBlockInfo = "全程畅通无阻";
            for (int seg = 0; seg < SCanyonPolyline.Length - 1; seg++)
            {
                Vector3 pA = SCanyonPolyline[seg] + new Vector3(0f, 1.35f, 0f);
                Vector3 pB = SCanyonPolyline[seg + 1] + new Vector3(0f, 1.35f, 0f);
                Vector3 dir = pB - pA;
                float dist = dir.magnitude;
                RaycastHit[] segHits = Physics.SphereCastAll(pA, 0.45f, dir.normalized, dist, ~0, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit sh in segHits)
                {
                    if (!IsCharacterOrTriggerCollider(sh.collider))
                    {
                        sCanyonFullyOpen = false;
                        sCanyonBlockInfo = $"段{seg}被 {sh.collider.name} 阻挡于 {sh.point:F2}";
                        break;
                    }
                }
                if (!sCanyonFullyOpen)
                {
                    break;
                }
            }

            sb.AppendLine($"- 总渲染器数量：`{totalRenderers}`，空材质槽：`{missingMats}`，错误Shader：`{errorShaders}`");
            sb.AppendLine($"- 石像S形山道全程球体扫掠净空核查：`{(sCanyonFullyOpen ? "通过" : "异常")}`（{sCanyonBlockInfo}）");
            Collider[] golemAirCols = Physics.OverlapSphere(new Vector3(-11.5f, 8.5f, -74.5f), 5.2f, ~0, QueryTriggerInteraction.Ignore);
            var golemAirNames = new List<string>();
            foreach (Collider gc in golemAirCols)
            {
                if (gc != null && !IsCharacterOrTriggerCollider(gc) && !golemAirNames.Contains(gc.name))
                {
                    golemAirNames.Add(gc.name);
                }
            }
            sb.AppendLine($"- 石像盲龛前上空碰撞核查：`{(golemAirNames.Count == 0 ? "净空无遮挡" : string.Join(", ", golemAirNames))}`");
            sb.AppendLine();
            sb.AppendLine("| 检查节点 | 预期坐标 | 实测落脚地面Y | 2.2m角色净空 | 结果 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- | :--- |");

            foreach (var cp in checkpoints)
            {
                Vector3 rayStart = cp.probe + new Vector3(0f, 1.65f, 0f);
                RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
                bool hitGround = false;
                float bestDist = float.MaxValue;
                float groundY = float.NaN;
                foreach (RaycastHit h in hits)
                {
                    if (IsCharacterOrTriggerCollider(h.collider))
                    {
                        continue;
                    }
                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        groundY = h.point.y;
                        hitGround = true;
                    }
                }

                Collider[] overlaps = Physics.OverlapSphere(
                    new Vector3(cp.probe.x, (hitGround ? groundY : cp.probe.y) + 1.45f, cp.probe.z),
                    0.35f,
                    ~0,
                    QueryTriggerInteraction.Ignore);
                bool headroomClear = true;
                foreach (Collider c in overlaps)
                {
                    if (!IsCharacterOrTriggerCollider(c))
                    {
                        headroomClear = false;
                        break;
                    }
                }

                string status = (hitGround && Mathf.Abs(groundY - cp.probe.y) < 1.2f && headroomClear) ? "通过" : "需人工复核";
                sb.AppendLine($"| {cp.label} | `{cp.probe:F2}` | `{(hitGround ? groundY.ToString("F2") : "未命中")}` | `{(headroomClear ? "通畅" : "紧贴构件")}` | {status} |");
            }

            File.WriteAllText(AuditReportPath, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>菜单入口：按6张概念图实机视角导出1920x1080带ACES后处理的验收对比图至Docs/场景验收/Cemetery_Of_Ash目录。</summary>
        [MenuItem("Tools/Scenes/Capture Cemetery 6 Concept Views")]
        public static void CaptureConceptViewsFromMenu()
        {
            CaptureSixConceptCheckViews(SceneManager.GetActiveScene());
        }

        /// <summary>创建临时离屏相机（开启URP后处理与阴影），从6张概念图对应机位渲染1920x1080实机截图供逐项核验。</summary>
        private static void CaptureSixConceptCheckViews(Scene scene)
        {
            string outDir = Path.GetDirectoryName(AuditReportPath);
            Directory.CreateDirectory(outDir);

            Vector3 gCenter = new Vector3(-9.0f, -1.60f, -74.8f);
            Vector3 fwdAx = new Vector3(-0.50f, 0f, -0.8660254f);
            Vector3 leftAbyssAx = new Vector3(0.8660254f, 0f, -0.50f);

            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            Vector3 gCenterV3 = new Vector3(-9.5f, -2.20f, -76.5f);

            (string fileName, Vector3 camPos, Vector3 lookAt, float fov)[] views =
            {
                // === V153 地下出生石棺墓室零山岩穿模、零重叠闪烁、主石棺与六壁龛密封专项核验相机 ===
                (
                    "V160_Overview1_主岛紧凑裁剪后高空俯视全貌.png",
                    new Vector3(46.0f, 218.0f, -142.0f),
                    new Vector3(-18.0f, 4.0f, 36.0f),
                    62f
                ),
                (
                    "V160_Overview2_主岛垂直高空边界核验俯视图.png",
                    new Vector3(-18.0f, 275.0f, 26.0f),
                    new Vector3(-20.0f, 2.0f, 38.0f),
                    62f
                ),
                (
                    "V160_Skybox1_山巅半圆观景台远眺法姆亚兹拉全景天空盒.png",
                    new Vector3(22.5f, 2.55f, 108.5f),
                    new Vector3(104.4f, 19.5f, 165.9f),
                    62f
                ),
                (
                    "V160_Skybox2_东侧C形悬崖路远眺崩裂残殿与远方王城全景天空盒.png",
                    new Vector3(69.2f, 3.35f, 34.5f),
                    new Vector3(168.2f, 17.5f, 38.5f),
                    62f
                ),
                (
                    "V160_Skybox3_石像圆台临渊远眺雾海王城与断拱桥全景天空盒.png",
                    new Vector3(-10.5f, 0.55f, -74.8f),
                    new Vector3(82.2f, 11.2f, -118.5f),
                    60f
                ),
                (
                    "V161_AbyssCloud_东侧悬崖路斜俯深渊流动云海与远方王城神殿.png",
                    new Vector3(69.5f, 4.85f, 29.0f),
                    new Vector3(168.0f, -5.5f, 34.0f),
                    64f
                ),
                (
                    "V158_FogCheck_出墓门平视中央废墟与远处狭窄山道雾效核验.png",
                    new Vector3(-64.5f, 2.65f, -0.50f),
                    new Vector3( 12.0f, 2.15f, -0.50f),
                    55f
                ),
                (
                    "V155_Crypt4_出生墓室俯斜全貌与石棺比例零悬空核验.png",
                    new Vector3(-88.8f, -3.55f, -0.50f),
                    new Vector3(-99.2f, -8.35f, -0.50f),
                    60f
                ),
                (
                    "V153_Crypt1_出生墓室阶梯回望玩家主石棺与六壁龛核验.png",
                    new Vector3(-87.6f, -5.15f, -0.50f),
                    new Vector3(-101.8f, -8.15f, -0.50f),
                    58f
                ),
                (
                    "V153_Crypt2_出生墓室门洞仰望石阶侧墙零山岩穿入核验.png",
                    new Vector3(-91.2f, -7.15f, -1.35f),
                    new Vector3(-80.8f, -3.55f,  1.85f),
                    56f
                ),
                (
                    "V153_Crypt3_玩家出生点近景主石棺与斜推棺盖核验.png",
                    new Vector3(-97.6f, -6.55f,  2.15f),
                    new Vector3(-102.4f, -8.35f, -0.75f),
                    58f
                ),
                // === V150 四项问题修复与变体A实装 1:1 专项核验相机 ===
                (
                    "V150_Check1_北教堂哥特锤梁悬架与吊灯连接核验.png",
                    promOrig + 78.5f * uAx + 0.0f * vAx + new Vector3(0f, 15.2f, 0f),
                    promOrig + 114.5f * uAx + 0.0f * vAx + new Vector3(0f, 15.8f, 0f),
                    62f
                ),
                (
                    "V150_Check2_北教堂破口藤蔓贴墙与瓦顶核验.png",
                    promOrig + 97.2f * uAx - 21.8f * vAx + new Vector3(0f, 22.8f, 0f),
                    promOrig + 106.8f * uAx - 13.6f * vAx + new Vector3(0f, 14.2f, 0f),
                    52f
                ),
                (
                    "V150_Check3_西墓门正面拱洞通道无阻挡核验.png",
                    new Vector3(-62.2f, 3.25f, -0.50f),
                    new Vector3(-78.0f, 2.75f, -0.50f),
                    48f
                ),
                (
                    "V150_Check4_S形山道变体A破碎泥石与荒冢乱碑俯视核验.png",
                    new Vector3(2.0f, 62.0f, -43.0f),
                    new Vector3(2.0f, -1.0f, -39.5f),
                    58f
                ),
                // === V145 五项锁定精修 1:1 专项核验相机 ===
                (
                    "V145_Check1_石像场地外围已删岩石核验.png",
                    new Vector3(-2.5f, 64.0f, -88.0f),
                    new Vector3(3.0f, -1.0f, -45.0f),
                    58f
                ),
                (
                    "V145_Check2_西墓门外露圆柱通道岩石包覆核验.png",
                    new Vector3(-63.8f, 9.6f, -5.8f),
                    new Vector3(-71.8f, 3.8f, -0.4f),
                    52f
                ),
                (
                    "V145_Check3_C形路高模干砌护栏细节核验.png",
                    new Vector3(77.5f, 9.4f, 36.2f),
                    new Vector3(68.2f, 2.2f, 46.5f),
                    50f
                ),
                (
                    "V145_Check4_B1左转角方案A统一岩层断层垂根核验.png",
                    new Vector3(44.8f, 12.6f, 82.6f),
                    new Vector3(36.8f, 5.8f, 65.4f),
                    54f
                ),
                (
                    "V145_Check5_北教堂中殿方案A2长椅红毯吊灯高祭坛核验.png",
                    promOrig + 80.5f * uAx + 0.0f * vAx + new Vector3(0f, 8.6f, 0f),
                    promOrig + 131.5f * uAx + 0.0f * vAx + new Vector3(0f, 5.6f, 0f),
                    58f
                ),
                // === C形贴山悬崖路 定稿方案2 四视角原概念图 + 用户高空俯瞰问题原机位 1:1 专项核验相机 ===
                (
                    "CCurve_Opt2_View1_高空俯瞰全貌同机位.png",
                    new Vector3(89.5f, 18.8f, 34.2f),
                    new Vector3(64.2f, 5.0f, 43.2f),
                    58f
                ),
                (
                    "CCurve_Opt2_UserAerial_用户原截图同机位高空俯瞰对比.png",
                    new Vector3(97.5f, 27.5f, 38.5f),
                    new Vector3(63.5f, 4.5f, 42.5f),
                    56f
                ),
                (
                    "CCurve_Opt2_View2_平视进入弯道同机位.png",
                    new Vector3(66.5f, 2.58f, 20.2f),
                    new Vector3(68.2f, 3.85f, 44.5f),
                    56f
                ),
                (
                    "CCurve_Opt2_View3_弯道望向山巅圆广场同机位.png",
                    new Vector3(76.8f, 4.35f, 37.6f),
                    new Vector3(41.5f, 5.25f, 82.5f),
                    62f
                ),
                (
                    "CCurve_Opt2_View4_山巅广场回望弯道同机位.png",
                    new Vector3(63.4f, 8.25f, 60.6f),
                    new Vector3(70.6f, 3.75f, 41.2f),
                    58f
                ),
                // === C形路上段转山巅B1左入口：左右石壁平滑衔接与上方全高度立体石壁 1:1 同机位核验相机 ===
                (
                    "UserV133_CCurveToB1_左右石壁自然衔接与上方立体石壁直抵松林草地.png",
                    new Vector3(66.5f, 19.2f, 74.5f),
                    new Vector3(45.5f, 9.2f, 61.5f),
                    56f
                ),
                // === 四张山壁优化对标第五张参考石壁效果 1:1 同机位专项核验相机 ===
                (
                    "UserV130_1_图1同机位窄峡谷西入口双山鼻竖向棱柱折面石壁.png",
                    new Vector3(-16.5f, 36.5f, 6.0f),
                    new Vector3(23.5f, 16.5f, -2.2f),
                    60f
                ),
                (
                    "UserV130_2_图2同机位A2下沉石台望西南深渊竖向棱柱绝壁零平脚.png",
                    new Vector3(-46.5f, 26.5f, -31.5f),
                    new Vector3(-9.5f, 14.2f, -30.5f),
                    62f
                ),
                (
                    "UserV130_3_图3同机位S形山道高空俯视双侧竖向棱柱山壁.png",
                    new Vector3(-5.2f, 52.0f, -53.5f),
                    new Vector3(5.8f, 9.5f, -25.5f),
                    56f
                ),
                (
                    "UserV130_4_图4同机位石像战场马蹄形竖向棱柱围崖零平脚.png",
                    gCenterV3 - 5.5f * fwdAx + 35.5f * leftAbyssAx + new Vector3(0f, 32.5f, 0f),
                    gCenterV3 + 4.5f * fwdAx - 4.0f * leftAbyssAx + new Vector3(0f, 13.5f, 0f),
                    62f
                ),
                (
                    "UserV130_Ref5_参考图5中央谷地北侧石壁质感对照.png",
                    new Vector3(-34.5f, 15.8f, -18.5f),
                    new Vector3(-31.5f, 16.5f, 23.5f),
                    52f
                ),
                // === 三岔口东南山鼻修复 + 北教堂方案C四视角重构 1:1 专项核验相机 ===
                (
                    "UserV126_SE_三岔口东南山鼻实心闭合无薄片无空缺.png",
                    new Vector3(-3.5f, 47.5f, 13.5f),
                    new Vector3(22.0f, 20.5f, -12.5f),
                    56f
                ),
                (
                    "CathC_View1_正门同心圆广场仰视北教堂方案C.png",
                    promOrig + 27.5f * uAx + 0.0f * vAx + new Vector3(0f, 3.1f, 0f),
                    promOrig + 76.5f * uAx + 0.0f * vAx + new Vector3(0f, 18.2f, 0f),
                    58f
                ),
                (
                    "CathC_View2_左侧崖顶高空3比4俯视北教堂方案C.png",
                    promOrig + 90.0f * uAx - 46.5f * vAx + new Vector3(0f, 46.0f, 0f),
                    promOrig + 111.0f * uAx + 0.0f * vAx + new Vector3(0f, 17.5f, 0f),
                    54f
                ),
                (
                    "CathC_View3_后殿万丈深渊回望北教堂方案C.png",
                    promOrig + 163.5f * uAx - 17.0f * vAx + new Vector3(0f, 32.5f, 0f),
                    promOrig + 112.0f * uAx + 0.0f * vAx + new Vector3(0f, 16.5f, 0f),
                    56f
                ),
                (
                    "CathC_View4_中殿首领战区内部仰望露骨石拱肋方案C.png",
                    promOrig + 84.0f * uAx + 0.2f * vAx + new Vector3(0f, 4.9f, 0f),
                    promOrig + 132.0f * uAx + 0.0f * vAx + new Vector3(0f, 16.2f, 0f),
                    64f
                ),
                // === 本轮三处缝隙与山顶薄层修复 1:1 同机位专项核验相机 ===
                (
                    "UserV124_1_图1同机位B1左入口与C形路上峰无缝咬合零缝隙.png",
                    new Vector3(57.5f, 15.2f, 75.5f),
                    new Vector3(45.5f, 6.8f, 64.2f),
                    52f
                ),
                (
                    "UserV124_2_图2同机位窄峡谷北鼻转C形路一体连续层岩零竖缝.png",
                    new Vector3(64.2f, 19.2f, 2.2f),
                    new Vector3(52.2f, 12.2f, 11.2f),
                    52f
                ),
                (
                    "UserV124_3_图3同机位窄峡谷东口高空俯视实心山冠无薄片无空缺.png",
                    new Vector3(65.5f, 38.0f, -6.0f),
                    new Vector3(47.2f, 18.2f, 14.5f),
                    56f
                ),
                // === 山巅三处确认修改项 1:1 同机位专项核验相机 ===
                (
                    "UserV119_1_图1同机位山巅外侧上半部块状层理山壁.png",
                    new Vector3(83.5f, 35.5f, 66.5f),
                    new Vector3(44.5f, 17.5f, 41.5f),
                    58f
                ),
                (
                    "UserV119_2_图2同机位B1三尖拱圣所与深炭灰马蹄板岩及无灰边苔林.png",
                    promOrig + 33.5f * uAx + 2.5f * vAx + new Vector3(0f, 16.5f, 0f),
                    promOrig + 33.5f * uAx - 26.5f * vAx + new Vector3(0f, 8.8f, 0f),
                    56f
                ),
                (
                    "UserV119_3_图3同机位B1右翼与北教堂交界古石板零缝隙.png",
                    promOrig + 61.5f * uAx - 4.5f * vAx + new Vector3(0f, 22.0f, 0f),
                    promOrig + 61.5f * uAx - 16.5f * vAx + new Vector3(0f, 0.5f, 0f),
                    54f
                ),
                // === 本轮用户5张截图 1:1 同机位专项复核相机 ===
                (
                    "UserV116_1_图1同机位A2左右双台阶同风格零穿模.png",
                    new Vector3(-32.3f, 22.8f, -31.8f),
                    new Vector3(-32.3f, -1.8f, -13.2f),
                    72f
                ),
                (
                    "UserV116_2_图2同机位西南山脊全线块状层理外崖.png",
                    new Vector3(-31.5f, 30.5f, -24.0f),
                    new Vector3(-22.0f, 9.5f, -74.0f),
                    62f
                ),
                (
                    "UserV116_3_图3同机位窄峡谷入口岩石风格完全统一.png",
                    new Vector3(-9.5f, 22.0f, -9.0f),
                    new Vector3(23.5f, 14.5f, 1.2f),
                    60f
                ),
                (
                    "UserV116_4_图4同机位S山道西山脊实心岩冠无薄片无空缺.png",
                    new Vector3(-2.5f, 44.5f, -66.0f),
                    new Vector3(-6.5f, 14.0f, -26.0f),
                    58f
                ),
                (
                    "UserV116_5_图5同机位石像围合高崖层理清晰无尖刺.png",
                    new Vector3(8.5f, 25.5f, -74.5f),
                    new Vector3(-18.5f, 6.5f, -83.5f),
                    60f
                ),
                // === 上下双层中央谷地 四视角同步概念图 1:1 核验相机 ===
                (
                    "CV_1_双层谷地视角1南向北高空全貌.png",
                    new Vector3(-31.5f, 26.5f, -49.5f),
                    new Vector3(-28.5f, 2.5f, 3.5f),
                    60f
                ),
                (
                    "CV_2_双层谷地视角2下层南台地仰望东北.png",
                    new Vector3(-53.5f, 3.2f, -26.5f),
                    new Vector3(-16.5f, 3.8f, -3.5f),
                    60f
                ),
                (
                    "CV_3_双层谷地视角3西墓门石台跨层俯望.png",
                    new Vector3(-62.5f, 9.8f, -1.5f),
                    new Vector3(-21.5f, 1.5f, -3.5f),
                    62f
                ),
                (
                    "CV_4_双层谷地视角4东山湾反向跨层回望.png",
                    new Vector3(11.8f, 14.5f, 17.5f),
                    new Vector3(-28.5f, 0.5f, -5.5f),
                    64f
                ),
                // === 三大核心区域 1:1 概念图同机位多轮迭代核验相机 + 用户问题截图1:1同机位复核相机 ===
                (
                    "UserV78_1_图1同机位C形路俯视靠山零空隙零穿模.png",
                    new Vector3(72.5f, 32.5f, 44.5f),
                    new Vector3(55.5f, 1.5f, 52.0f),
                    58f
                ),
                (
                    "UserV78_2_图2同机位窄峡谷与C形路衔接统一风格无直线栏.png",
                    new Vector3(58.5f, 15.8f, 3.2f),
                    new Vector3(31.5f, 0.3f, -0.3f),
                    56f
                ),
                (
                    "UserV78_3_广场入口衔接统一风格无直线栏核验.png",
                    promOrig - 4.0f * uAx + new Vector3(0f, 14.0f, 0f),
                    promOrig + 18.0f * uAx,
                    58f
                ),
                (
                    "UserV72_1_图1广场左悬崖与B1右翼无突兀凸石.png",
                    new Vector3(60.5f, 19.5f, 94.0f),
                    new Vector3(29.0f, 8.5f, 65.5f),
                    65f
                ),
                (
                    "UserV72_2_图2北壁100百分比复原改前效果.png",
                    new Vector3(-34.5f, 23.5f, -15.5f),
                    new Vector3(-34.5f, 16.5f, 26.0f),
                    54f
                ),
                (
                    "UserV72_3_图3东南至西南山壁无凸石无方墙.png",
                    new Vector3(-46.5f, 15.0f, -27.0f),
                    new Vector3(-13.5f, 7.5f, -45.5f),
                    58f
                ),
                (
                    "UserV72_4_图4西南山底无空缺全闭合.png",
                    new Vector3(-42.5f, 15.5f, -30.5f),
                    new Vector3(-16.5f, -11.5f, -49.5f),
                    58f
                ),
                (
                    "WallFix_1_C形路侧视雕刻山壁对比.png",
                    new Vector3(95.5f, 16.5f, 36.5f),
                    new Vector3(54.0f, 11.5f, 39.5f),
                    54f
                ),
                (
                    "WallFix_2_B1祭祀台马蹄形雕刻山壁对比.png",
                    promOrig + 33.5f * uAx + 11.5f * vAx + new Vector3(0f, 14.5f, 0f),
                    promOrig + 33.5f * uAx - 20.0f * vAx + new Vector3(0f, 5.5f, 0f),
                    54f
                ),
                (
                    "WallFix_3_窄峡谷北壁无平板方墙对比.png",
                    new Vector3(63.5f, 18.5f, -6.5f),
                    new Vector3(42.0f, 13.5f, 16.5f),
                    54f
                ),
                (
                    "WallFix_4_中央谷地外侧深渊山底加长对比.png",
                    new Vector3(-44.0f, 6.5f, -56.0f),
                    new Vector3(-40.0f, -22.0f, -25.0f),
                    62f
                ),
                (
                    "WallFix_4B_图4北壁两端地面外山底加长对比.png",
                    new Vector3(78.5f, 6.5f, 8.0f),
                    new Vector3(44.0f, -18.0f, 14.0f),
                    62f
                ),
                (
                    "UserCompare_1_B1祭祀台用户同机位对比.png",
                    promOrig + 33.5f * uAx + 12.5f * vAx + new Vector3(0f, 22.0f, 0f),
                    promOrig + 33.5f * uAx - 18.0f * vAx + new Vector3(0f, 4.0f, 0f),
                    54f
                ),
                (
                    "UserCompare_2_C形路衔接无空洞用户同机位对比.png",
                    new Vector3(68.5f, 26.5f, 79.5f),
                    new Vector3(58.5f, 2.0f, 48.5f),
                    56f
                ),
                (
                    "R1_1_广场B1高空主视图1比1核验.png",
                    promOrig + 33.5f * uAx + 36.5f * vAx + new Vector3(0f, 41.0f, 0f),
                    promOrig + 34.5f * uAx - 6.5f * vAx + new Vector3(0f, 2.8f, 0f),
                    56f
                ),
                (
                    "R1_2_广场B1双层石棺祭祀台特写1比1核验.png",
                    promOrig + 32.8f * uAx + 8.5f * vAx + new Vector3(0f, 18.5f, 0f),
                    promOrig + 32.8f * uAx - 19.5f * vAx + new Vector3(0f, 4.2f, 0f),
                    52f
                ),
                (
                    "R1_3_石像视角3反向宝箱回望母本1比1核验.png",
                    gCenterV3 + 12.2f * fwdAx + 3.2f * leftAbyssAx + new Vector3(0f, 3.85f, 0f),
                    gCenterV3 - 1.5f * fwdAx - 0.8f * leftAbyssAx + new Vector3(0f, 0.45f, 0f),
                    58f
                ),
                (
                    "R1_4_石像视角1正面斜俯全景1比1核验.png",
                    gCenterV3 - 13.8f * fwdAx - 0.6f * leftAbyssAx + new Vector3(0f, 7.2f, 0f),
                    gCenterV3 + 3.2f * fwdAx + 0.3f * leftAbyssAx + new Vector3(0f, 0.1f, 0f),
                    58f
                ),
                (
                    "R1_5_石像视角2入口石阶平视1比1核验.png",
                    gCenterV3 - 11.8f * fwdAx + 0.1f * leftAbyssAx + new Vector3(0f, 2.75f, 0f),
                    gCenterV3 + 4.5f * fwdAx + 0.1f * leftAbyssAx + new Vector3(0f, 0.65f, 0f),
                    56f
                ),
                (
                    "R1_6_石像视角4侧向临渊半圆基座1比1核验.png",
                    gCenterV3 + 0.5f * fwdAx + 20.5f * leftAbyssAx + new Vector3(0f, 9.5f, 0f),
                    gCenterV3 + 0.5f * fwdAx - 2.0f * leftAbyssAx + new Vector3(0f, 0.2f, 0f),
                    54f
                ),
                (
                    "R1_7_悬崖路视角1外侧高空7米悬挑眉檐1比1核验.png",
                    new Vector3(92.5f, 17.5f, 28.5f),
                    new Vector3(58.5f, 4.8f, 49.5f),
                    56f
                ),
                (
                    "R1_8_悬崖路视角2南向北路面推进1比1核验.png",
                    new Vector3(68.8f, 3.25f, 25.5f),
                    new Vector3(68.2f, 4.15f, 48.0f),
                    58f
                ),
                (
                    "R1_9_悬崖路视角3眉檐下望圆广场与北教堂1比1核验.png",
                    new Vector3(71.6f, 4.20f, 38.6f),
                    new Vector3(14.0f, 5.4f, 102.0f),
                    60f
                ),
                // === 本轮结构缺陷修复专项核验机位（图2山体缝隙、图4悬崖左侧裂缝、图5地下墓地） ===
                // === 本轮四处反馈专项核验机位（图2西南厚岩壁、图3楼梯向下斜拱顶无横板、图4出生点背后100%闭合） ===
                (
                    "BugFix_V40_Img2_西南遗魂外侧厚体岩崖核验.png",
                    new Vector3(-72.0f, 24.5f, -36.5f),
                    new Vector3(-63.0f, 1.5f, -17.0f),
                    56f
                ),
                (
                    "BugFix_V41_Img1_钟楼东南石壁去重复核验.png",
                    new Vector3(-28.0f, 12.5f, -5.0f),
                    new Vector3(-14.5f, 9.5f, -34.0f),
                    56f
                ),
                (
                    "BugFix_V41_Img3_北侧大殿后石壁去重复核验.png",
                    new Vector3(-35.5f, 20.5f, -4.5f),
                    new Vector3(-35.5f, 16.5f, 26.0f),
                    54f
                ),
                (
                    "BugFix_V41_CryptPortal_墓门外侧零重叠核验.png",
                    new Vector3(-65.5f, 2.95f, -0.5f),
                    new Vector3(-71.2f, 2.85f, -0.5f),
                    58f
                ),
                (
                    "BugFix_V40_Img3_楼梯顶向西俯看斜向尖拱甬道核验.png",
                    new Vector3(-73.5f, 3.85f, -0.5f),
                    new Vector3(-95.0f, -6.5f, -0.5f),
                    60f
                ),
                (
                    "BugFix_V40_Img4_玩家出生点回望西端全闭合后墙核验.png",
                    new Vector3(-98.2f, -6.95f, -0.5f),
                    new Vector3(-104.5f, -7.25f, -0.5f),
                    62f
                ),
                (
                    "BugFix_Img4_窄峡谷出C形路左侧无缝核验.png",
                    new Vector3(56.2f, 0.95f, -2.05f),
                    new Vector3(47.2f, 1.15f, -1.55f),
                    56f
                ),
                (
                    "BugFix_Img5_地下墓地拱门无虚空无穿模无闪烁核验.png",
                    new Vector3(-75.2f, 4.15f, 0.25f),
                    new Vector3(-70.8f, -1.15f, -0.50f),
                    60f
                ),
                (
                    "BugFix_Img5B_地下石棺墓室内部全景核验.png",
                    new Vector3(-103.5f, -4.85f, -0.5f),
                    new Vector3(-80.0f, -4.25f, -0.5f),
                    62f
                ),
                // === 上一轮三张悬崖质感对齐专项对比机位 ===
                (
                    "UserCliff_Img1_A2南侧雕刻悬崖基准核验.png",
                    new Vector3(-33.0f, 1.8f, -43.5f),
                    new Vector3(-33.0f, -5.5f, -26.5f),
                    52f
                ),
                (
                    "UserCliff_Img2_北侧大殿后双层雕刻悬崖核验.png",
                    new Vector3(-35.5f, 17.5f, -6.5f),
                    new Vector3(-35.5f, 14.5f, 25.0f),
                    52f
                ),
                (
                    "UserCliff_Img3_钟楼东南至西南贯通雕刻山崖核验.png",
                    new Vector3(-25.5f, 23.5f, 3.5f),
                    new Vector3(-10.5f, 10.0f, -40.0f),
                    58f
                ),
                (
                    "UserCliff_Img3B_钟楼东望峡谷与双山肩核验.png",
                    new Vector3(-25.5f, 18.5f, -3.5f),
                    new Vector3(14.0f, 12.0f, -19.0f),
                    56f
                ),
                // === 用户反馈五张问题视角 1:1 定点复核特写 ===
                (
                    "UserFix_1_A2盆地与挡土墙斜俯视核验.png",
                    new Vector3(-37.5f, 13.5f, -43.0f),
                    new Vector3(-33.0f, -1.5f, -14.0f),
                    52f
                ),
                (
                    "UserFix_2_西北大殿后山角闭合与层岩核验.png",
                    new Vector3(-37.0f, 14.5f, 5.5f),
                    new Vector3(-66.0f, 16.5f, 25.0f),
                    52f
                ),
                (
                    "UserFix_3_钟楼东南挡山与峡谷山崖闭合核验.png",
                    new Vector3(-28.5f, 20.5f, 1.5f),
                    new Vector3(14.0f, 15.5f, -15.5f),
                    52f
                ),
                (
                    "UserFix_4_挡土墙根部无重叠缺口特写核验.png",
                    new Vector3(-35.0f, 4.8f, -21.8f),
                    new Vector3(-34.2f, -1.8f, -12.2f),
                    52f
                ),
                (
                    "UserFix_5_A2南缘多层嶙峋悬崖立面特写核验.png",
                    new Vector3(-33.0f, 5.5f, -40.5f),
                    new Vector3(-33.0f, -4.2f, -26.5f),
                    54f
                ),
                // === 区域A2+B1 四张3D锁定同步概念图 1:1 对应机位 ===
                (
                    "AreaAB_View1_高空主俯视全貌.png",
                    new Vector3(-28.0f, 56.0f, -66.0f),
                    new Vector3(-27.0f, 1.0f, 4.0f),
                    64f
                ),
                (
                    "AreaAB_View2_西石台分岔口广角平视.png",
                    new Vector3(-62.2f, 5.2f, -3.5f),
                    new Vector3(-18.0f, 2.6f, -5.5f),
                    68f
                ),
                (
                    "AreaAB_View3_东南回望西北全景.png",
                    new Vector3(-21.5f, 23.5f, -43.5f),
                    new Vector3(-39.0f, 2.0f, 4.5f),
                    64f
                ),
                (
                    "AreaAB_View4_西南跨盆地回望钟楼与双石阶.png",
                    new Vector3(-56.5f, 12.8f, -30.5f),
                    new Vector3(-18.5f, 2.5f, -2.0f),
                    66f
                ),
                // === 区域C1 四张多角度概念图 1:1 对应机位 ===
                (
                    "AreaC1_View1_山巅湿石岬角高空全景俯视.png",
                    promOrig + 24.0f * uAx + 44.0f * vAx + new Vector3(0f, 34.0f, 0f),
                    promOrig + 44.0f * uAx - 2.0f * vAx + new Vector3(0f, 6.0f, 0f),
                    58f
                ),
                (
                    "AreaC1_View2_踏入山巅前庭越肩平视全景.png",
                    promOrig + 4.5f * uAx + 1.2f * vAx + new Vector3(0f, 4.2f, 0f),
                    promOrig + 66.0f * uAx + 1.0f * vAx + new Vector3(0f, 8.0f, 0f),
                    60f
                ),
                (
                    "AreaC1_View3_半圆石雕栏杆观景台斜俯特写.png",
                    promOrig + 45.0f * uAx + 31.5f * vAx + new Vector3(0f, 13.5f, 0f),
                    promOrig + 43.0f * uAx + 5.5f * vAx + new Vector3(0f, 2.5f, 0f),
                    60f
                ),
                (
                    "AreaC1_View4_主教堂宽石阶回望松崖与半圆观景台.png",
                    promOrig + 73.5f * uAx + new Vector3(0f, 9.2f, 0f),
                    promOrig + 26.0f * uAx - 2.5f * vAx + new Vector3(0f, 2.0f, 0f),
                    62f
                ),
                // === 其余保留区块验收视角 ===
                (
                    "ConceptCheck_1_出生墓门嵌合岩壁与南侧遗魂_概念图3.png",
                    new Vector3(-60.2f, 2.55f, -2.2f),
                    new Vector3(-71.2f, 3.15f, -4.2f),
                    56f
                ),
                (
                    "ConceptCheck_7_石像竞技场正视越肩入口_概念图7.png",
                    gCenter - 8.8f * fwdAx + 0.15f * leftAbyssAx + new Vector3(0f, 2.25f, 0f),
                    gCenter + 5.8f * fwdAx + 0.65f * leftAbyssAx + new Vector3(0f, 2.85f, 0f),
                    56f
                ),
                (
                    "ConceptCheck_8_石像竞技场宝箱反向特写_概念图8.png",
                    gCenter + 5.85f * fwdAx + 2.35f * leftAbyssAx + new Vector3(0f, 2.25f, 0f),
                    gCenter - 2.6f * fwdAx - 0.15f * leftAbyssAx + new Vector3(0f, 1.25f, 0f),
                    58f
                ),
                (
                    "ConceptCheck_4_东侧幽暗湿润窄峡谷内部.png",
                    new Vector3(22.2f, 2.05f, -0.5f),
                    new Vector3(53.6f, 3.15f, 0.15f),
                    54f
                ),
                (
                    "ConceptCheck_5_平直C形悬崖路与两侧岩石.png",
                    new Vector3(67.2f, 2.55f, 20.8f),
                    new Vector3(68.2f, 2.35f, 46.5f),
                    56f
                ),
                (
                    "UserV81_1_图1同机位大殿与回廊统一冷灰做旧核验.png",
                    new Vector3(-59.2f, 15.8f, 2.2f),
                    new Vector3(-23.0f, 5.2f, 3.5f),
                    56f
                ),
                (
                    "UserV81_2_图2同机位大殿西立面零拉伸零重叠做旧核验.png",
                    new Vector3(-58.2f, 5.6f, 11.50f),
                    new Vector3(-35.0f, 5.8f, 11.50f),
                    55f
                ),
                (
                    "UserV81_3_南侧回廊与钟楼及下层浅水尖拱全景做旧核验.png",
                    new Vector3(-33.5f, 24.5f, -38.5f),
                    new Vector3(-32.5f, 2.5f, 4.0f),
                    54f
                ),
                (
                    "UserV81_4_大殿东侧八角洗礼堂与铁栅短残墙做旧特写.png",
                    new Vector3(-4.5f, 13.5f, -2.5f),
                    new Vector3(-22.5f, 4.5f, 11.5f),
                    56f
                ),
                (
                    "UserV85_1_图1同机位窄峡谷入口消除平底石头脚核验.png",
                    new Vector3(1.8f, 2.35f, -2.1f),
                    new Vector3(32.0f, 5.2f, -1.2f),
                    54f
                ),
                (
                    "UserV85_2_图2概念图同机位窄峡谷湿润层岩质感核验.png",
                    new Vector3(21.2f, 2.05f, -0.48f),
                    new Vector3(52.4f, 3.10f, -0.35f),
                    54f
                ),
                (
                    "UserV91_1_图1同机位A2悬崖边缘层叠悬挑裂石与残墙斜俯核验.png",
                    new Vector3(-49.5f, 5.2f, -31.5f),
                    new Vector3(-25.5f, -3.5f, -23.5f),
                    42f
                ),
                (
                    "UserV91_2_图2同机位A2南缘高空垂直俯视无锯齿黑边核验.png",
                    new Vector3(-32.5f, 18.2f, -26.2f),
                    new Vector3(-32.5f, -2.4f, -24.2f),
                    56f
                ),
                (
                    "UserV95_1_图同机位半圆观景台南望左右双山深渊闭合核验.png",
                    new Vector3(31.5f, 9.8f, 121.5f),
                    new Vector3(79.5f, 0.5f, 36.0f),
                    58f
                ),
                (
                    "UserV97_2_石像战区南侧北望左右双山深渊闭合核验.png",
                    new Vector3(21.0f, 8.8f, -59.5f),
                    new Vector3(-1.5f, -3.0f, -98.0f),
                    58f
                ),
                (
                    "UserV97_3_东渊南端北望C形路与对岸双山闭合核验.png",
                    new Vector3(76.5f, 8.5f, -12.0f),
                    new Vector3(84.0f, 1.5f, 48.0f),
                    58f
                ),
                (
                    "UserV98_1_图同机位东渊北向南望左松峰与右C形路山壁闭合核验.png",
                    new Vector3(80.5f, 9.6f, 75.5f),
                    new Vector3(84.5f, -3.5f, 18.0f),
                    58f
                ),
                (
                    "UserV104_1_图同机位西山墓门左壁仿右壁高模岩柱统一核验.png",
                    new Vector3(-45.5f, 20.5f, -38.5f),
                    new Vector3(-71.5f, 11.5f, 2.5f),
                    56f
                ),
                (
                    "UserV104_2_西山墓门正上方与南翼遗魂岩湾近景核验.png",
                    new Vector3(-50.5f, 11.2f, -16.5f),
                    new Vector3(-72.5f, 12.2f, -5.5f),
                    56f
                ),
                (
                    "UserV107_1_图1同机位S峡谷南端消除薄片山壁与图4层理纹理核验.png",
                    new Vector3(-14.0f, 26.5f, -5.5f),
                    new Vector3(-16.5f, 4.0f, -56.0f),
                    56f
                ),
                (
                    "UserV107_2_图2同机位石像战区后山消除方形绿顶柱与图4层理纹理核验.png",
                    new Vector3(4.5f, 38.5f, -92.5f),
                    new Vector3(-16.5f, 5.5f, -75.5f),
                    56f
                ),
                (
                    "UserV107_3_图3同机位石像东侧对岸松台消除浮空树与平底凸块核验.png",
                    new Vector3(1.9f, 17.3f, -65.3f),
                    new Vector3(24.5f, 5.2f, -92.0f),
                    54f
                )
            };

            const int width = 1920;
            const int height = 1080;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var camGo = new GameObject("CoA_TempConceptCaptureCamera");
            SceneManager.MoveGameObjectToScene(camGo, scene);

            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 2400f;
                cam.targetTexture = rt;

                var uac = camGo.AddComponent<UniversalAdditionalCameraData>();
                uac.renderPostProcessing = true;
                uac.renderShadows = true;

                foreach (var v in views)
                {
                    cam.fieldOfView = v.fov;
                    camGo.transform.position = v.camPos;
                    camGo.transform.rotation = Quaternion.LookRotation((v.lookAt - v.camPos).normalized, Vector3.up);
                    cam.Render();

                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;

                    File.WriteAllBytes(Path.Combine(outDir, v.fileName), tex.EncodeToPNG());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>构建或原地刷新窄峡谷北壁至C形贴山悬崖路靠山内壁的一体化水密山体及外层高模雕刻立面网格资产，消除靠山墙根水平灰石台与双层岩壁共面闪烁。</summary>
        internal static GameObject BuildOrRefreshUnifiedNortheastGorgeAndCCurveMassif(Transform rockGrp, bool rebuildMeshAssetsOnly)
        {
            Vector3 nePromOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 neUAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 neVAx = new Vector3(0.60f, 0f, 0.80f);
            Vector3 neStartApex = new Vector3(13.8f, 0.00f, 21.8f);
            Vector3 neEndApex = new Vector3(31.00f, 1.50f, 63.00f);
            Vector3[] neSouthAndCCurveProfile =
            {
                new Vector3(15.20f, 0.00f, 13.80f),
                new Vector3(16.20f, 0.02f,  5.20f),
                new Vector3(20.20f, 0.06f,  2.58f),
                new Vector3(27.80f, 0.18f,  2.48f),
                new Vector3(35.80f, 0.34f,  2.58f),
                new Vector3(43.20f, 0.48f,  2.95f),
                new Vector3(48.20f, 0.58f,  3.85f),
                new Vector3(52.12f, 0.66f,  7.10f),
                new Vector3(56.92f, 0.76f, 10.35f),
                new Vector3(60.69f, 0.85f, 17.17f),
                new Vector3(64.67f, 1.02f, 24.09f),
                new Vector3(66.25f, 1.45f, 29.22f),
                new Vector3(66.81f, 1.50f, 38.12f),
                new Vector3(64.92f, 1.50f, 44.58f),
                new Vector3(63.15f, 1.50f, 50.96f),
                new Vector3(58.61f, 1.50f, 56.95f),
                new Vector3(50.88f, 1.50f, 65.40f),
                new Vector3(48.10f, 1.50f, 66.75f),
                new Vector3(45.35f, 1.50f, 67.85f),
                new Vector3(40.45f, 1.50f, 66.15f),
                new Vector3(35.15f, 1.50f, 63.65f)
            };
            Vector3[] neNorthBackProfile =
            {
                new Vector3(15.80f, 0.40f, 27.80f),
                new Vector3(19.20f, 0.60f, 30.60f),
                new Vector3(23.50f, 0.80f, 33.40f),
                new Vector3(27.60f, 1.00f, 36.20f),
                new Vector3(30.80f, 1.10f, 39.20f),
                new Vector3(33.20f, 1.20f, 42.20f),
                new Vector3(34.60f, 1.30f, 45.20f),
                new Vector3(35.40f, 1.40f, 48.20f),
                new Vector3(35.80f, 1.50f, 51.00f),
                new Vector3(35.80f, 1.50f, 53.60f),
                new Vector3(35.40f, 1.50f, 56.00f),
                new Vector3(34.80f, 1.50f, 58.20f),
                new Vector3(34.10f, 1.50f, 59.80f),
                new Vector3(33.30f, 1.50f, 61.10f),
                new Vector3(32.50f, 1.50f, 62.00f),
                new Vector3(31.80f, 1.50f, 62.55f),
                new Vector3(31.35f, 1.50f, 62.85f)
            };

            return CreateSolidSpineMountainRidgeMassif(
                rockGrp,
                "CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif",
                neStartApex,
                neSouthAndCCurveProfile,
                neNorthBackProfile,
                neEndApex,
                baseCrestY: 30.8f,
                bottomY: -68.0f,
                seed: 9604,
                customCrestY: fp =>
                {
                    Vector3 relP = fp - nePromOrig;
                    float uLoc = Vector3.Dot(relP, neUAx);
                    float vLoc = Vector3.Dot(relP, neVAx);
                    float hCol = Mathf.Lerp(30.8f, 18.2f, Smoothstep(24.0f, 46.0f, fp.z));
                    hCol = Mathf.Lerp(hCol, SummitPlateauY + 11.38f, Smoothstep(-13.5f, -1.2f, uLoc));
                    bool isFrontCliff = vLoc >= EvaluateSummitHorseshoeCliffV(uLoc) - 2.2f;
                    if (isFrontCliff && fp.z > 43.5f)
                    {
                        // 向崖顶山内采样真实青苔松林地形高度，令3D立体石壁冠顶精确直抵松林草缘（-0.05m），彻底消除石壁顶与草皮之间的暗色地形断阶与灰石斜坡台
                        Vector3 inwardDir = Vector3.Lerp(Vector3.left, -neVAx, Smoothstep(-6.0f, 6.0f, uLoc)).normalized;
                        float backTh1 = EvaluateWorldHeight(fp.x + inwardDir.x * 2.1f, fp.z + inwardDir.z * 2.1f);
                        float backTh2 = EvaluateWorldHeight(fp.x + inwardDir.x * 3.4f, fp.z + inwardDir.z * 3.4f);
                        float forestRimY = Mathf.Max(backTh1, backTh2);
                        if (forestRimY > SummitPlateauY + 8.5f)
                        {
                            hCol = Mathf.Max(hCol, forestRimY - 0.05f);
                        }
                        hCol -= 0.40f * Smoothstep(10.2f, 12.5f, uLoc);
                    }
                    else if (!isFrontCliff && uLoc > -15.5f)
                    {
                        float th = EvaluateWorldHeight(fp.x, fp.z);
                        if (th > SummitPlateauY + 8.5f)
                        {
                            hCol = Mathf.Min(hCol, th - 0.28f);
                        }
                    }
                    return hCol;
                },
                allSidesCorridorSafe: true,
                tuckNorthCrownUnderForest: true,
                rebuildMeshAssetsOnly: rebuildMeshAssetsOnly);
        }
    }
}
