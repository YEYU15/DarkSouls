using System;
using System.Collections.Generic;
using System.IO;
using DarkSouls.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace DarkSouls.Editor.LevelBuilders
{
    /// <summary>
    /// 负责《灰烬墓地》分层动态全景天空盒材质配置、主岛外围深渊3D软边流动云海构建、空气飘灰与高空风暴微尘粒子布置以及旧测试场景存档自动迁移的分部类。
    /// </summary>
    public static partial class CemeteryOfAshFullRouteBuilder
    {
        /// <summary>旧开发测试场景路径，用于识别尚未迁移至《灰烬墓地》的本地旧存档记录。</summary>
        private const string LegacySampleScenePath = "Assets/UnityDefaults/Scenes/SampleScene.unity";

        /// <summary>原地修补地面雾气、全图楼梯斜坡与平滑地面碰撞网格、石像与首领导航网格烘焙、静态Ground层与粒子曲线的一次性标记内容。</summary>
        private const string GroundAndParticleHotfixStamp = "coa_walkability_fog_boss_hotfix_v5b";

        /// <summary>原地修补首领称号“圣堂骑士亚斯特拉罕”、4秒单膝跪地处决窗口、玩家奔跑精力消耗以及山巅前庭边缘基岩与绝壁厚度的一次性标记内容。</summary>
        private const string BossCombatHotfixStamp = "coa_boss_stamina_riposte_cliff_v3";

        /// <summary>原地修补S形石像山道悬空过歪失真墓碑并同步圣堂骑士亚斯特拉罕原跑步动作速度的一次性标记内容。</summary>
        private const string SCanyonGravesAndBossRunStamp = "coa_scanyon_graves_boss_run_v3";

        /// <summary>原地同步玩家走2.85米/秒、跑5.40米/秒、Ground混合树踏频倍速与默认开启Foot IK的一次性标记内容。</summary>
        private const string PlayerBalancedCadenceStamp = "coa_player_balanced_cadence_v1";

        /// <summary>原地刷新北教堂11级石阶立面外法线、2.45米厚石门廊与深基座外法线，并重做中殿红毯自然破损毛边与编织绒面材质的一次性标记内容。</summary>
        private const string CathedralPorchFoundationStamp = "coa_cathedral_porch_and_carpet_v2";

        /// <summary>原地修齐石像战斗场地入口S形山道悬挑地砖、移除重叠悬空预制体石板并压薄贴地全图装饰地砖的一次性标记内容。</summary>
        private const string GolemEntranceTilesTrimStamp = "coa_golem_tiles_trim_v1";

        /// <summary>原地将主地形灰烬墓地_山岳台地主地形从Obstacle层修正为Ground层并复原南侧遗魂支路贴地石板的一次性标记内容。</summary>
        private const string MainTerrainGroundLayerStamp = "coa_main_terrain_ground_layer_v1";

        /// <summary>原地补齐区块二中央谷地东西两侧14级直跑石阶顶部与上层石板地面之间过渡封口石板及平滑碰撞衔接的一次性标记内容。</summary>
        private const string CentralValleyStairTopGapStamp = "coa_central_valley_stair_top_gap_v1";

        /// <summary>原地消除中央谷地大地面、下层三座哥特尖拱门及C形悬崖路靠山碎石与基座共面重叠闪烁的一次性标记内容。</summary>
        private const string SceneZFightingEliminationStamp = "coa_zfighting_floor_arches_ccurve_v1";

        /// <summary>在不覆盖原4096天空盒与第一版8192天空盒的前提下，按8192与BC7导入分块长焦精绘版原生8K天空盒及配套4K遮罩并刷新材质资产的一次性标记内容。</summary>
        private const string Skybox8KUpgradeStamp = "coa_skybox_8192_tiled_native_bc7_v2";

        /// <summary>原地消除C形悬崖路靠山内侧岩石与石板闪烁、并将S形山道全部墓碑按LOD0底圈对齐到可见路面网格的一次性标记内容。</summary>
        private const string CCurveInnerRocksAndSCanyonGravesFixStamp = "coa_ccurve_inner_zfight_scanyon_graves_lod0_v1";

        /// <summary>原地清除S形山道东南悬崖口越界外露石砖、内收石像入口与悬崖边垂直拉伸地形并补齐直贯云海的三维三平面层岩峭壁的一次性标记内容。</summary>
        private const string SCanyonSoutheastAbyssBricksAndCliffFixStamp = "coa_scanyon_se_abyss_bricks_and_cliff_v1";

        /// <summary>将实心大山体、扫描巨石与三维厚石板共用主材质恢复为单面背面剔除（_Cull=2），仅将专用双面层岩材质（_Cull=0）赋给单层未封口薄片悬崖裙边的一次性标记内容。</summary>
        private const string CliffAndRimDoubleSidedNoCullStamp = "coa_split_double_sided_skirt_only_v2";

        /// <summary>原地翻转S形山道第0号泥床子网格反向朝下的三角面绕序与顶点法线，并将其材质恢复为单面剔除的冷银灰砂砾岩土底床色调的一次性标记内容。</summary>
        private const string SCanyonMudNormalsAndAshToneStamp = "coa_scanyon_mud_upward_normals_ashtone_v1";

        /// <summary>供命令行批处理或菜单直接打开灰烬墓地场景、固定Windows图形接口为Direct3D11、执行v5平滑碰撞与石像导航网格热修补并保存场景与资产。</summary>
        public static void RunSmoothCollisionAndGolemNavHotfixBatch()
        {
            EnsureWindowsDirect3D11GraphicsApi();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != TargetScenePath)
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            ApplyInPlaceSceneHotfixAndSave(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>将Windows平台图形接口显式固定为Direct3D11，避免Unity6在Direct3D12拆分渲染线程下发生底层缓冲区释放闪退。</summary>
        private static void EnsureWindowsDirect3D11GraphicsApi()
        {
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64))
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            }

            GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
            if (apis == null || apis.Length != 1 || apis[0] != GraphicsDeviceType.Direct3D11)
            {
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            }
        }

        /// <summary>在编辑器脚本加载及退出运行模式时自动检查本地存档与当前场景Ground层及粒子曲线，无需全量重建即可秒级完成原地修复。</summary>
        [InitializeOnLoadMethod]
        private static void RegisterLegacySaveMigrationGuard()
        {
            MigrateLegacySampleSceneSaveIfNeeded();
            EditorApplication.playModeStateChanged -= OnPlayModeStateChangedForSaveMigration;
            EditorApplication.playModeStateChanged += OnPlayModeStateChangedForSaveMigration;
            EditorApplication.update -= TryApplyPendingGroundAndParticleHotfix;
            EditorApplication.update += TryApplyPendingGroundAndParticleHotfix;
            EditorApplication.update -= TryApplyPendingBossCombatHotfix;
            EditorApplication.update += TryApplyPendingBossCombatHotfix;
            EditorApplication.update -= TrySyncPlayerFirstLightAttackAssets;
            EditorApplication.update += TrySyncPlayerFirstLightAttackAssets;
            EditorApplication.update -= TryApplySCanyonGravesAndBossSpeedHotfix;
            EditorApplication.update += TryApplySCanyonGravesAndBossSpeedHotfix;
            EditorApplication.update -= TrySyncPlayerBalancedCadenceAndSpeed;
            EditorApplication.update += TrySyncPlayerBalancedCadenceAndSpeed;
            EditorApplication.update -= TryApplyNorthCathedralPorchFoundationHotfix;
            EditorApplication.update += TryApplyNorthCathedralPorchFoundationHotfix;
            EditorApplication.update -= TryApplyGolemEntranceTilesAndRoadTrimHotfix;
            EditorApplication.update += TryApplyGolemEntranceTilesAndRoadTrimHotfix;
            EditorApplication.update -= TryApplyMainTerrainGroundLayerHotfix;
            EditorApplication.update += TryApplyMainTerrainGroundLayerHotfix;
            EditorApplication.update -= TryApplyCentralValleyStairTopGapHotfix;
            EditorApplication.update += TryApplyCentralValleyStairTopGapHotfix;
            EditorApplication.update -= TryApplySceneZFightingEliminationHotfix;
            EditorApplication.update += TryApplySceneZFightingEliminationHotfix;
            EditorApplication.update -= TryApplySkybox8KUpgradeHotfix;
            EditorApplication.update += TryApplySkybox8KUpgradeHotfix;
            EditorApplication.update -= TryApplyCCurveInnerRocksAndSCanyonGravesHotfix;
            EditorApplication.update += TryApplyCCurveInnerRocksAndSCanyonGravesHotfix;
            EditorApplication.update -= TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix;
            EditorApplication.update += TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix;
            EditorApplication.update -= TryApplyCliffAndRimDoubleSidedNoCullHotfix;
            EditorApplication.update += TryApplyCliffAndRimDoubleSidedNoCullHotfix;
            EditorApplication.update -= TryApplySCanyonMudNormalsAndAshToneHotfix;
            EditorApplication.update += TryApplySCanyonMudNormalsAndAshToneHotfix;
        }

        /// <summary>在不触碰当前打开场景层级、不保存场景且完整保留原4096天空盒贴图的前提下，将AshOvercastSky材质升级绑定至8192×4096高清增强版天空盒。</summary>
        private static void TryApplySkybox8KUpgradeHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplySkybox8KUpgradeHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_Skybox8KUpgrade.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == Skybox8KUpgradeStamp)
            {
                return;
            }

            string active8KPath = File.Exists("Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K_Tiled.png")
                ? "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K_Tiled.png"
                : "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SilverOvercastSky_8K.png";
            if (!File.Exists(active8KPath))
            {
                return;
            }

            Material skyMat = GetOrCreateOvercastSkyboxMaterial();
            if (skyMat != null)
            {
                AssetDatabase.SaveAssetIfDirty(skyMat);
            }

            Material puddleMat = AssetDatabase.LoadAssetAtPath<Material>(GeneratedMatDir + "/AshShallowWater.mat");
            Texture2D sky8K = AssetDatabase.LoadAssetAtPath<Texture2D>(active8KPath);
            if (puddleMat != null && sky8K != null && puddleMat.HasProperty("_SkyTex"))
            {
                puddleMat.SetTexture("_SkyTex", sky8K);
                EditorUtility.SetDirty(puddleMat);
                AssetDatabase.SaveAssetIfDirty(puddleMat);
            }

            DynamicGI.UpdateEnvironment();
            SceneView.RepaintAll();
            File.WriteAllText(stampPath, Skybox8KUpgradeStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已完成分块长焦精绘8192天空盒导入与材质绑定（贴图={Path.GetFileName(active8KPath)}，尺寸={(sky8K != null ? sky8K.width : 0)}x{(sky8K != null ? sky8K.height : 0)}，格式={(sky8K != null ? sky8K.format.ToString() : "null")}，旧版天空盒均已完整保留）。");
        }

        /// <summary>在不重载或保存场景、不触碰任何墓碑的前提下，原地重建中央谷地大地面、三座独立哥特尖拱门、C形悬崖路山脚基座与墙根乱石堆网格，并局部压低中央谷地石板下方的重叠地形高度。</summary>
        private static void TryApplySceneZFightingEliminationHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplySceneZFightingEliminationHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_ZFightingElimination.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == SceneZFightingEliminationStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            Mesh valleyFloorMesh = RebuildCentralValleyChiseledFloorMeshAsset();
            Mesh valleySmoothColMesh = BuildCentralValleySmoothCollisionMesh(valleyFloorMesh);
            Mesh arch0Mesh = RebuildRuinedFreestandingGothicArchMeshAsset("BasinArch_0", 5.75f, 0);
            Mesh arch1Mesh = RebuildRuinedFreestandingGothicArchMeshAsset("BasinArch_1", 6.10f, 1);
            Mesh arch2Mesh = RebuildRuinedFreestandingGothicArchMeshAsset("BasinArch_2", 5.70f, 2);

            Mesh ccurveRoadMesh = RebuildRefinedCCurveRoadDeckMeshAsset(
                out List<Vector3> densePts,
                out List<Vector3> denseTang,
                out _,
                out _,
                out int lastRoadIdx,
                out _,
                out _);
            Mesh ccurveSmoothColMesh = BuildCCurveSmoothCollisionMesh(ccurveRoadMesh);
            Mesh ccurveApronMesh = RebuildCCurveInnerMountainBedrockApronMeshAsset();
            var talusSpecs = BuildCCurveInnerWallTalusSpecs(densePts, denseTang, lastRoadIdx);
            Mesh ccurveTalusMesh = RebuildCCurveAngularSlateTalusClusterMeshAsset("InnerWallAngularSlate", talusSpecs);

            int updatedRenderMeshes = 0;
            int loweredTerrainTexels = 0;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                    continue;

                foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (ter == null || ter.terrainData == null) continue;
                    TerrainData td = ter.terrainData;
                    Vector3 terPos = ter.transform.position;
                    Vector3 terSize = td.size;
                    int hmRes = td.heightmapResolution;
                    if (hmRes < 2 || terSize.x <= 1f || terSize.y <= 1f || terSize.z <= 1f) continue;

                    int ixMin = Mathf.Clamp(Mathf.FloorToInt(((-58.0f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int ixMax = Mathf.Clamp(Mathf.CeilToInt(((16.5f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int izMin = Mathf.Clamp(Mathf.FloorToInt(((-33.0f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int izMax = Mathf.Clamp(Mathf.CeilToInt(((13.5f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int w = ixMax - ixMin + 1;
                    int h = izMax - izMin + 1;
                    if (w <= 0 || h <= 0) continue;

                    float[,] subH = td.GetHeights(ixMin, izMin, w, h);
                    bool anyChanged = false;
                    for (int dz = 0; dz < h; dz++)
                    {
                        float wz = terPos.z + ((izMin + dz) / (float)(hmRes - 1)) * terSize.z;
                        for (int dx = 0; dx < w; dx++)
                        {
                            float wx = terPos.x + ((ixMin + dx) / (float)(hmRes - 1)) * terSize.x;
                            float wantWy = EvaluateWorldHeight(wx, wz);
                            float wantNorm = Mathf.Clamp01((wantWy - terPos.y) / terSize.y);
                            if (wantNorm < subH[dz, dx] - 0.00005f)
                            {
                                subH[dz, dx] = wantNorm;
                                loweredTerrainTexels++;
                                anyChanged = true;
                            }
                        }
                    }

                    if (anyChanged)
                    {
                        Undo.RegisterCompleteObjectUndo(td, "下沉中央谷地三维石板下方的重叠地形高度");
                        td.SetHeights(ixMin, izMin, subH);
                        ter.Flush();
                        EditorUtility.SetDirty(td);
                    }
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    string goName = mf.gameObject.name;
                    string mName = mf.sharedMesh != null ? mf.sharedMesh.name : string.Empty;

                    Mesh targetVisual = null;
                    Mesh targetCollider = null;
                    bool updateCollider = false;

                    if (goName == "双层谷地三维碎裂石板与连续条石挡土墙" || mName == "CoA_CentralValley_2Tier_ChiseledGroundAndWall")
                    {
                        targetVisual = valleyFloorMesh;
                        targetCollider = valleySmoothColMesh;
                        updateCollider = true;
                    }
                    else if (goName == "下层浅水台地独立哥特尖拱_1" || mName == "CoA_FreeArch_BasinArch_0")
                    {
                        targetVisual = arch0Mesh;
                        targetCollider = arch0Mesh;
                        updateCollider = true;
                    }
                    else if (goName == "下层浅水台地独立哥特尖拱_2" || mName == "CoA_FreeArch_BasinArch_1")
                    {
                        targetVisual = arch1Mesh;
                        targetCollider = arch1Mesh;
                        updateCollider = true;
                    }
                    else if (goName == "下层浅水台地独立哥特尖拱_3" || mName == "CoA_FreeArch_BasinArch_2")
                    {
                        targetVisual = arch2Mesh;
                        targetCollider = arch2Mesh;
                        updateCollider = true;
                    }
                    else if (goName == "窄峡谷至C形悬崖路全贯通3D雕凿碎裂古石板路面" || mName == "CoA_CCurve_1to1_ChiseledRoadDeck")
                    {
                        targetVisual = ccurveRoadMesh;
                        targetCollider = ccurveSmoothColMesh;
                        updateCollider = true;
                    }
                    else if (goName == "窄峡谷与C形悬崖路靠山水密暗板岩基座" || mName == "CoA_CCurve_InnerMountainBedrockApron")
                    {
                        targetVisual = ccurveApronMesh;
                        targetCollider = ccurveApronMesh;
                        updateCollider = true;
                    }

                    if (targetVisual == null) continue;

                    Undo.RecordObject(mf, "刷新消除重叠闪烁的场景网格");
                    mf.sharedMesh = null;
                    mf.sharedMesh = targetVisual;
                    EditorUtility.SetDirty(mf);
                    updatedRenderMeshes++;

                    if (updateCollider && targetCollider != null && mf.TryGetComponent(out MeshCollider mc))
                    {
                        Undo.RecordObject(mc, "刷新消除重叠闪烁后的碰撞网格");
                        mc.sharedMesh = null;
                        mc.sharedMesh = targetCollider;
                        EditorUtility.SetDirty(mc);
                    }
                }
            }

            AssetDatabase.SaveAssetIfDirty(valleyFloorMesh);
            AssetDatabase.SaveAssetIfDirty(valleySmoothColMesh);
            AssetDatabase.SaveAssetIfDirty(arch0Mesh);
            AssetDatabase.SaveAssetIfDirty(arch1Mesh);
            AssetDatabase.SaveAssetIfDirty(arch2Mesh);
            AssetDatabase.SaveAssetIfDirty(ccurveRoadMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveSmoothColMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveApronMesh);
            if (ccurveTalusMesh != null) AssetDatabase.SaveAssetIfDirty(ccurveTalusMesh);

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(active);
            SceneView.RepaintAll();

            File.WriteAllText(stampPath, SceneZFightingEliminationStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地消除山谷大地面、三座哥特尖拱门及C形悬崖路靠山岩石重叠闪烁（刷新网格节点={updatedRenderMeshes}, 局部下沉地形采样点={loweredTerrainTexels}，未重载或保存场景、未触碰任何墓碑）。");
        }

        /// <summary>在不重载或保存场景、不触碰任何墓碑的前提下，将误处于Obstacle层的主地形改为Ground层并贴合南侧遗魂岩缝支路石板高度。</summary>
        private static void TryApplyMainTerrainGroundLayerHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyMainTerrainGroundLayerHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_MainTerrainGroundLayer.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == MainTerrainGroundLayerStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) return;

            int terrainFixed = 0;
            Terrain mainTerrain = null;
            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (ter == null) continue;
                    mainTerrain = ter;
                    if (ter.gameObject.layer != groundLayer)
                    {
                        Undo.RecordObject(ter.gameObject, "将主地形切换至Ground物理层");
                        ter.gameObject.layer = groundLayer;
                        EditorUtility.SetDirty(ter.gameObject);
                        terrainFixed++;
                    }
                }
            }

            int tilesLifted = 0;
            if (mainTerrain != null)
            {
                Physics.SyncTransforms();
                foreach (GameObject root in active.GetRootGameObjects())
                {
                    if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                        continue;

                    foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == null || !tr.gameObject.activeInHierarchy || !tr.name.StartsWith("prefab_tile_set"))
                            continue;

                        Vector3 p = tr.position;
                        if (p.x < -73.5f || p.x > -61.0f || p.z < -25.5f || p.z > -7.2f)
                            continue;

                        if (TryComputeMeshWorldBounds(tr.gameObject, out Bounds wb))
                        {
                            float surfaceY = mainTerrain.SampleHeight(wb.center) + mainTerrain.transform.position.y;
                            float desiredTopY = surfaceY + 0.026f;
                            float deltaY = desiredTopY - wb.max.y;
                            if (Mathf.Abs(deltaY) > 0.008f && Mathf.Abs(deltaY) < 2.2f)
                            {
                                Undo.RecordObject(tr, "贴合南侧遗魂支路装饰石板高度");
                                tr.position += new Vector3(0f, deltaY, 0f);
                                EditorUtility.SetDirty(tr);
                                tilesLifted++;
                            }
                        }
                    }
                }
            }

            if (terrainFixed > 0 || tilesLifted > 0)
            {
                EditorSceneManager.MarkSceneDirty(active);
            }

            File.WriteAllText(stampPath, MainTerrainGroundLayerStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地将主地形切换至Ground物理层（修正地形={terrainFixed}，贴合南侧遗魂支路石板={tilesLifted}，未保存或重载场景、未改动任何墓碑）。");
        }

        /// <summary>当用户退出Play模式回到编辑模式后，自动确保存档迁移至灰烬墓地并完成当前场景的Ground层与粒子曲线原地修补。</summary>
        private static void OnPlayModeStateChangedForSaveMigration(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            bool migrated = MigrateLegacySampleSceneSaveIfNeeded();
            Scene active = SceneManager.GetActiveScene();
            if (migrated && active.path == LegacySampleScenePath && File.Exists(TargetScenePath))
            {
                EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            EditorApplication.update -= TryApplyPendingGroundAndParticleHotfix;
            EditorApplication.update += TryApplyPendingGroundAndParticleHotfix;
            EditorApplication.update -= TryApplyPendingBossCombatHotfix;
            EditorApplication.update += TryApplyPendingBossCombatHotfix;
            EditorApplication.update -= TrySyncPlayerFirstLightAttackAssets;
            EditorApplication.update += TrySyncPlayerFirstLightAttackAssets;
            EditorApplication.update -= TryApplySCanyonGravesAndBossSpeedHotfix;
            EditorApplication.update += TryApplySCanyonGravesAndBossSpeedHotfix;
            EditorApplication.update -= TrySyncPlayerBalancedCadenceAndSpeed;
            EditorApplication.update += TrySyncPlayerBalancedCadenceAndSpeed;
            EditorApplication.update -= TryApplyNorthCathedralPorchFoundationHotfix;
            EditorApplication.update += TryApplyNorthCathedralPorchFoundationHotfix;
            EditorApplication.update -= TryApplyGolemEntranceTilesAndRoadTrimHotfix;
            EditorApplication.update += TryApplyGolemEntranceTilesAndRoadTrimHotfix;
            EditorApplication.update -= TryApplyMainTerrainGroundLayerHotfix;
            EditorApplication.update += TryApplyMainTerrainGroundLayerHotfix;
            EditorApplication.update -= TryApplyCentralValleyStairTopGapHotfix;
            EditorApplication.update += TryApplyCentralValleyStairTopGapHotfix;
            EditorApplication.update -= TryApplySceneZFightingEliminationHotfix;
            EditorApplication.update += TryApplySceneZFightingEliminationHotfix;
            EditorApplication.update -= TryApplySkybox8KUpgradeHotfix;
            EditorApplication.update += TryApplySkybox8KUpgradeHotfix;
            EditorApplication.update -= TryApplyCCurveInnerRocksAndSCanyonGravesHotfix;
            EditorApplication.update += TryApplyCCurveInnerRocksAndSCanyonGravesHotfix;
            EditorApplication.update -= TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix;
            EditorApplication.update += TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix;
            EditorApplication.update -= TryApplyCliffAndRimDoubleSidedNoCullHotfix;
            EditorApplication.update += TryApplyCliffAndRimDoubleSidedNoCullHotfix;
            EditorApplication.update -= TryApplySCanyonMudNormalsAndAshToneHotfix;
            EditorApplication.update += TryApplySCanyonMudNormalsAndAshToneHotfix;
        }

        /// <summary>原地重新生成双层中央谷地石板Mesh与平滑碰撞Mesh，填合东西两座14级直跑石阶顶口及挡土墙顶缘与上层地面之间的空隙，不触碰任何墓碑也不自动保存场景。</summary>
        private static void TryApplyCentralValleyStairTopGapHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyCentralValleyStairTopGapHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_CentralValleyStairTopGap.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == CentralValleyStairTopGapStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            Mesh visualMesh = RebuildCentralValleyChiseledFloorMeshAsset();
            Mesh smoothColMesh = BuildCentralValleySmoothCollisionMesh(visualMesh);
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 0;

            int refreshedNodes = 0;
            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                    continue;

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    bool isCentralValleyFloor = mf.gameObject.name == "双层谷地三维碎裂石板与连续条石挡土墙"
                                             || (mf.sharedMesh != null && mf.sharedMesh.name == "CoA_CentralValley_2Tier_ChiseledGroundAndWall");
                    if (!isCentralValleyFloor) continue;

                    Undo.RecordObject(mf, "刷新中央谷地双石阶顶口无缝石板网格");
                    mf.sharedMesh = null;
                    mf.sharedMesh = visualMesh;
                    EditorUtility.SetDirty(mf);

                    MeshCollider mc = mf.GetComponent<MeshCollider>();
                    if (mc != null)
                    {
                        Undo.RecordObject(mc, "刷新中央谷地双石阶顶口平滑碰撞网格");
                        mc.sharedMesh = null;
                        mc.sharedMesh = smoothColMesh;
                        EditorUtility.SetDirty(mc);
                    }

                    CreateOrUpdateFlushRampBox(
                        mf.transform,
                        "区域A2西侧北向南下沉直跑石阶平顺斜坡",
                        new Vector3(-52.65f, -2.348f, -15.95f),
                        new Vector3(-52.65f, 0.052f, -8.24f),
                        width: 4.34f,
                        groundLayer: groundLayer,
                        proudOffset: 0.024f,
                        thickness: 0.18f);
                    CreateOrUpdateFlushRampBox(
                        mf.transform,
                        "区域A2东侧南向北回升直跑石阶平顺斜坡",
                        new Vector3(-11.95f, -2.348f, -15.95f),
                        new Vector3(-11.95f, 0.052f, -8.24f),
                        width: 4.34f,
                        groundLayer: groundLayer,
                        proudOffset: 0.024f,
                        thickness: 0.18f);

                    refreshedNodes++;
                }
            }

            AssetDatabase.SaveAssetIfDirty(visualMesh);
            AssetDatabase.SaveAssetIfDirty(smoothColMesh);
            if (refreshedNodes > 0)
            {
                EditorSceneManager.MarkSceneDirty(active);
                SceneView.RepaintAll();
            }

            File.WriteAllText(stampPath, CentralValleyStairTopGapStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地补齐中央谷地东西两侧14级直跑石阶顶部与上层石板地面之间的过渡封口石板与平滑碰撞面（刷新节点={refreshedNodes}，未保存或重载场景、未改动任何墓碑）。");
        }

        /// <summary>在不触发耗时全图重建的前提下，对当前打开的灰烬墓地场景原地赋上Ground物理层并统一粒子三轴速度曲线模式后保存场景。</summary>
        private static void TryApplyPendingGroundAndParticleHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EditorApplication.update -= TryApplyPendingGroundAndParticleHotfix;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_GroundParticleHotfix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == GroundAndParticleHotfixStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != TargetScenePath)
            {
                return;
            }

            EnsureWindowsDirect3D11GraphicsApi();
            ApplyInPlaceSceneHotfixAndSave(active);
        }

        /// <summary>在编辑模式下不重新加载也不覆盖用户场景墓碑改动的前提下，原地更新4秒跪地状态机、首领称号、玩家奔跑精力与山巅前庭边缘厚度。</summary>
        private static void TryApplyPendingBossCombatHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EditorApplication.update -= TryApplyPendingBossCombatHotfix;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_BossCombatHotfix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == BossCombatHotfixStamp)
            {
                return;
            }

            EnemyCombatB4Build.AddParryStates();
            Scene active = SceneManager.GetActiveScene();
            if (active.path != TargetScenePath)
            {
                AssetDatabase.SaveAssets();
                return;
            }

            int tunedActors = ApplyBossPoiseAndHyperArmorOverrides(active);
            EnsureSummitForecourtRimAndLookoutThickness(active);
            EditorSceneManager.MarkSceneDirty(active);
            // 仅保存独立控制器与网格资产，不强行调用SaveScene覆盖磁盘场景，完整保留用户当前在编辑器中对墓碑的编辑与Undo历史。
            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, BossCombatHotfixStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已无损应用v3原地热修补（更新首领称号与4秒跪地处决、玩家奔跑精力及山巅前庭边缘基岩绝壁，调整角色 {tunedActors} 处，未改动任何墓碑）。");
        }

        /// <summary>按方式B将玩家单手普通三连击统一替换为直剑动画包动作（light_attack_01 -> light_attack_02 -> 无蓄力停顿拼接的charged_attack_02收尾斩），自动测定挥剑开窗帧并同步单双手覆盖控制器，不触碰当前场景任何物体。</summary>
        private static void TrySyncPlayerFirstLightAttackAssets()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TrySyncPlayerFirstLightAttackAssets;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            const string stampValue = "player_straight_sword_1h_mode_b_v3";
            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_PlayerFirstAttackFix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stampValue) return;

            const string mainHandDir = "Assets/Nephilite Studios/Straight Sword Animation Set/Animations/Straight Sword Animations/Nephilim Animations (Remastered)/Straight Sword Main Hand/";
            const string twoHandDir = "Assets/Nephilite Studios/Straight Sword Animation Set/Animations/Straight Sword Animations/Nephilim Animations (Remastered)/Straight Sword Two Hand/";

            string fbxLight01 = mainHandDir + "straight_sword_main_light_attack_01.fbx";
            string fbxLight02 = mainHandDir + "straight_sword_main_light_attack_02.fbx";
            string fbxCharge02 = mainHandDir + "straight_sword_main_charged_attack_02_charge.fbx";
            string fbxRelease02 = mainHandDir + "straight_sword_main_charged_attack_02_release.fbx";
            const string comboFinisherAnimPath = "Assets/Art/Animator/PlayerOneHandLightAttackC.anim";

            AnimationClip clipA = ConfigureStraightSwordFbxLightClip(fbxLight01, addResetAttackTrigger: true, out float openA, out float closeA);
            AnimationClip clipB = ConfigureStraightSwordFbxLightClip(fbxLight02, addResetAttackTrigger: true, out float openB, out float closeB);
            AnimationClip clipC = BuildSeamlessOneHandComboFinisherClip(fbxCharge02, fbxRelease02, comboFinisherAnimPath, out float openC, out float closeC);

            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Art/Animator/Player.controller");
            if (ctrl != null && ctrl.layers.Length > 0 && clipA != null && clipB != null && clipC != null)
            {
                EnsureAnimatorFloatParameter(ctrl, "LightAttackSpeed", 0.86f);

                UnityEditor.Animations.AnimatorStateMachine rootSm = ctrl.layers[0].stateMachine;
                UnityEditor.Animations.AnimatorState groundState = FindAnimatorStateRecursive(rootSm, "Ground");
                if (groundState != null)
                {
                    ConfigureGroundToAttackTransitions(groundState);
                }

                ConfigurePlayerLightComboChain(rootSm, false, clipA, clipB, clipC, closeA, closeB);
                ConfigurePlayerLightComboChain(rootSm, true, clipA, clipB, clipC, closeA, closeB);

                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssetIfDirty(ctrl);

                SyncPlayerOverrideControllersForLightCombo(
                    clipA,
                    clipB,
                    clipC,
                    AssetDatabase.LoadAssetAtPath<AnimationClip>(twoHandDir + "straight_sword_th_light_attack_01.fbx"),
                    AssetDatabase.LoadAssetAtPath<AnimationClip>(twoHandDir + "straight_sword_th_light_attack_02.fbx"),
                    AssetDatabase.LoadAssetAtPath<AnimationClip>(twoHandDir + "straight_sword_th_light_attack_03.fbx"));
            }

            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, stampValue);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已按方式B替换玩家单手直剑三连击（第1段 light_attack_01 伤害窗 {openA:F2}~{closeA:F2}，第2段 light_attack_02 伤害窗 {openB:F2}~{closeB:F2}，第3段 charged_attack_02收尾斩 伤害窗 {openC:F2}s~{closeC:F2}s，未改动当前场景）。");
        }

        /// <summary>直接读取Humanoid剪辑中右肩、右臂、右前臂、右手腕及胸腰扭转肌肉曲线的角速度峰值区间，精确测定挥剑开窗与关窗归一化时刻。</summary>
        private static void MeasureSwordSwingWindowNormalized(string fbxPath, AnimationClip clip, out float openNorm, out float closeNorm)
        {
            openNorm = 0.18f;
            closeNorm = 0.42f;
            if (clip == null || clip.length <= 0.05f) return;

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            var armCurves = new List<(AnimationCurve curve, float weight)>(16);
            for (int i = 0; i < bindings.Length; i++)
            {
                string prop = bindings[i].propertyName;
                float w = 0f;
                if (prop.StartsWith("Right Arm") || prop.StartsWith("Right Forearm")) w = 1.35f;
                else if (prop.StartsWith("Right Hand") || prop.StartsWith("Right Shoulder")) w = 0.85f;
                else if (prop.Contains("Chest Twist") || prop.Contains("Spine Twist")) w = 0.75f;

                if (w > 0f)
                {
                    AnimationCurve c = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                    if (c != null && c.length > 1) armCurves.Add((c, w));
                }
            }

            if (armCurves.Count == 0) return;

            int totalFrames = Mathf.Max(12, Mathf.RoundToInt(clip.length * Mathf.Max(24f, clip.frameRate)));
            float dt = clip.length / totalFrames;
            var speeds = new float[totalFrames + 1];

            for (int f = 1; f <= totalFrames; f++)
            {
                float t0 = ((f - 1) / (float)totalFrames) * clip.length;
                float t1 = (f / (float)totalFrames) * clip.length;
                float sumSpeed = 0f;
                for (int c = 0; c < armCurves.Count; c++)
                {
                    var item = armCurves[c];
                    sumSpeed += Mathf.Abs(item.curve.Evaluate(t1) - item.curve.Evaluate(t0)) / dt * item.weight;
                }
                speeds[f] = sumSpeed;
            }

            int searchEnd = Mathf.Max(4, Mathf.RoundToInt(totalFrames * 0.72f));
            int peakFrame = 2;
            float peakSpeed = 0f;
            for (int f = 1; f <= searchEnd; f++)
            {
                if (speeds[f] > peakSpeed)
                {
                    peakSpeed = speeds[f];
                    peakFrame = f;
                }
            }

            if (peakSpeed <= 0.01f) return;

            int openFrame = peakFrame;
            while (openFrame > 1 && speeds[openFrame - 1] >= peakSpeed * 0.44f)
            {
                openFrame--;
            }

            int closeFrame = peakFrame;
            while (closeFrame < totalFrames - 2 && speeds[closeFrame + 1] >= peakSpeed * 0.36f)
            {
                closeFrame++;
            }

            if (closeFrame - openFrame < 4)
            {
                closeFrame = Mathf.Min(totalFrames - 2, openFrame + 5);
            }

            openNorm = Mathf.Clamp(openFrame / (float)totalFrames, 0.04f, 0.56f);
            closeNorm = Mathf.Clamp(closeFrame / (float)totalFrames, openNorm + 0.12f, 0.74f);
        }

        /// <summary>为直剑单手轻击FBX写入零值AttackVelocity曲线、挥刀前ResetTrigger以及实测WeaponEnable和WeaponDisable事件并重导入。</summary>
        private static AnimationClip ConfigureStraightSwordFbxLightClip(
            string fbxPath,
            bool addResetAttackTrigger,
            out float openNorm,
            out float closeNorm)
        {
            AnimationClip initialClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(fbxPath);
            MeasureSwordSwingWindowNormalized(fbxPath, initialClip, out openNorm, out closeNorm);

            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return initialClip;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0) return initialClip;

            ModelImporterClipAnimation clipAnim = clips[0];
            clipAnim.loopTime = false;
            clipAnim.lockRootRotation = true;
            clipAnim.keepOriginalOrientation = true;
            clipAnim.lockRootHeightY = true;
            clipAnim.keepOriginalPositionY = true;
            clipAnim.lockRootPositionXZ = false;
            clipAnim.keepOriginalPositionXZ = false;

            clipAnim.curves = new[]
            {
                new ClipAnimationInfoCurve
                {
                    name = "AttackVelocity",
                    curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f))
                }
            };

            var events = new List<AnimationEvent>(3);
            if (addResetAttackTrigger)
            {
                events.Add(new AnimationEvent
                {
                    time = Mathf.Max(0.05f, openNorm - 0.045f),
                    functionName = "ResetTrigger",
                    stringParameter = "Attack"
                });
            }
            events.Add(new AnimationEvent
            {
                time = openNorm,
                functionName = "WeaponEnable"
            });
            events.Add(new AnimationEvent
            {
                time = closeNorm,
                functionName = "WeaponDisable"
            });
            clipAnim.events = events.ToArray();

            clips[0] = clipAnim;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(fbxPath);
        }

        /// <summary>将charged_attack_02蓄力末段6帧起手与完整release挥斩无缝拼接为无蓄力停顿的单手第三段收尾斩独立动画资产。</summary>
        private static AnimationClip BuildSeamlessOneHandComboFinisherClip(
            string chargeFbxPath,
            string releaseFbxPath,
            string outputAnimPath,
            out float openSeconds,
            out float closeSeconds)
        {
            openSeconds = 0.27f;
            closeSeconds = 0.48f;

            AnimationClip chargeClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(chargeFbxPath);
            AnimationClip releaseClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(releaseFbxPath);
            if (releaseClip == null) return null;

            MeasureSwordSwingWindowNormalized(releaseFbxPath, releaseClip, out float relOpenNorm, out float relCloseNorm);

            float windupDuration = chargeClip != null ? Mathf.Min(0.26f, chargeClip.length * 0.45f) : 0f;
            float chargeStart = chargeClip != null ? Mathf.Max(0f, chargeClip.length - windupDuration) : 0f;
            float releaseUsedLen = Mathf.Min(releaseClip.length, 1.18f);

            AnimationClip dst = AssetDatabase.LoadAssetAtPath<AnimationClip>(outputAnimPath);
            if (dst == null)
            {
                dst = new AnimationClip { name = "PlayerOneHandLightAttackC" };
                AssetDatabase.CreateAsset(dst, outputAnimPath);
            }
            else
            {
                dst.ClearCurves();
            }

            dst.frameRate = releaseClip.frameRate > 0f ? releaseClip.frameRate : 30f;

            EditorCurveBinding[] relBindings = AnimationUtility.GetCurveBindings(releaseClip);
            for (int i = 0; i < relBindings.Length; i++)
            {
                EditorCurveBinding binding = relBindings[i];
                if (binding.propertyName == "AttackVelocity") continue;

                AnimationCurve relCurve = AnimationUtility.GetEditorCurve(releaseClip, binding);
                if (relCurve == null || relCurve.length == 0) continue;

                AnimationCurve chgCurve = chargeClip != null ? AnimationUtility.GetEditorCurve(chargeClip, binding) : null;
                bool isRootXZ = binding.propertyName == "RootT.x" || binding.propertyName == "RootT.z";

                var keys = new List<Keyframe>(relCurve.length + 10);
                float rootOffsetForRelease = 0f;
                float seamDelta = 0f;

                if (chgCurve != null && windupDuration > 0.01f)
                {
                    float baseRoot = isRootXZ ? chgCurve.Evaluate(chargeStart) : 0f;
                    int windupSteps = 6;
                    for (int s = 0; s < windupSteps; s++)
                    {
                        float localT = (s / (float)windupSteps) * windupDuration;
                        float val = chgCurve.Evaluate(chargeStart + localT) - baseRoot;
                        keys.Add(new Keyframe(localT, val));
                    }
                    float endWindupVal = chgCurve.Evaluate(chargeClip.length) - baseRoot;
                    float relStartVal = relCurve.Evaluate(0f);
                    if (isRootXZ)
                    {
                        rootOffsetForRelease = endWindupVal - relStartVal;
                    }
                    else
                    {
                        seamDelta = endWindupVal - relStartVal;
                    }
                }

                Keyframe[] relKeys = relCurve.keys;
                for (int k = 0; k < relKeys.Length; k++)
                {
                    Keyframe rk = relKeys[k];
                    if (rk.time > releaseUsedLen + 0.001f) break;
                    float t = windupDuration + rk.time;
                    float feather = (!isRootXZ && Mathf.Abs(seamDelta) > 1e-5f)
                        ? seamDelta * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rk.time / 0.14f)))
                        : 0f;
                    var shifted = new Keyframe(t, rk.value + rootOffsetForRelease + feather, rk.inTangent, rk.outTangent, rk.inWeight, rk.outWeight)
                    {
                        weightedMode = rk.weightedMode
                    };
                    keys.Add(shifted);
                }
                if (relClipNeedsEndSample(relCurve, releaseUsedLen))
                {
                    keys.Add(new Keyframe(windupDuration + releaseUsedLen, relCurve.Evaluate(releaseUsedLen) + rootOffsetForRelease));
                }

                var combined = new AnimationCurve(keys.ToArray());
                int smoothEnd = Mathf.Min(combined.length - 1, 7);
                for (int k = 0; k <= smoothEnd; k++)
                {
                    AnimationUtility.SetKeyBroken(combined, k, false);
                    AnimationUtility.SetKeyLeftTangentMode(combined, k, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(combined, k, AnimationUtility.TangentMode.ClampedAuto);
                }
                AnimationUtility.SetEditorCurve(dst, binding, combined);
            }

            float totalLen = windupDuration + releaseUsedLen;
            AnimationUtility.SetEditorCurve(
                dst,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), "AttackVelocity"),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(totalLen, 0f)));

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(releaseClip);
            settings.loopTime = false;
            settings.keepOriginalOrientation = true;
            settings.loopBlendOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.loopBlendPositionY = true;
            settings.keepOriginalPositionXZ = false;
            settings.loopBlendPositionXZ = false;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            openSeconds = windupDuration + Mathf.Max(0.04f, relOpenNorm * releaseClip.length);
            closeSeconds = windupDuration + Mathf.Max(relOpenNorm * releaseClip.length + 0.16f, relCloseNorm * releaseClip.length);

            AnimationUtility.SetAnimationEvents(dst, new[]
            {
                new AnimationEvent
                {
                    time = Mathf.Max(0.05f, openSeconds - 0.05f),
                    functionName = "ResetTrigger",
                    stringParameter = "Attack"
                },
                new AnimationEvent
                {
                    time = openSeconds,
                    functionName = "WeaponEnable"
                },
                new AnimationEvent
                {
                    time = Mathf.Min(totalLen - 0.05f, closeSeconds),
                    functionName = "WeaponDisable"
                }
            });

            EditorUtility.SetDirty(dst);
            return dst;
        }

        /// <summary>同步Player1Hand与Player2Hands两个覆盖控制器的三段轻击映射，确保单手使用新直剑三连击、双手继续使用双手直剑三连击。</summary>
        private static void SyncPlayerOverrideControllersForLightCombo(
            AnimationClip oneHandA,
            AnimationClip oneHandB,
            AnimationClip oneHandC,
            AnimationClip twoHandA,
            AnimationClip twoHandB,
            AnimationClip twoHandC)
        {
            var oneHandCtrl = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>("Assets/Art/Animator/Player1Hand.overrideController");
            if (oneHandCtrl != null)
            {
                oneHandCtrl[oneHandA] = oneHandA;
                oneHandCtrl[oneHandB] = oneHandB;
                oneHandCtrl[oneHandC] = oneHandC;
                EditorUtility.SetDirty(oneHandCtrl);
                AssetDatabase.SaveAssetIfDirty(oneHandCtrl);
            }

            var twoHandCtrl = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>("Assets/Art/Animator/Player2Hands.overrideController");
            if (twoHandCtrl != null && twoHandA != null && twoHandB != null && twoHandC != null)
            {
                twoHandCtrl[oneHandA] = twoHandA;
                twoHandCtrl[oneHandB] = twoHandB;
                twoHandCtrl[oneHandC] = twoHandC;
                EditorUtility.SetDirty(twoHandCtrl);
                AssetDatabase.SaveAssetIfDirty(twoHandCtrl);
            }
        }

        /// <summary>将Ground进入Attack子状态机的转换拆分为单手与双手两条紧凑转换；直剑单手第一段现已与走跑同源，使用0.02起始偏移无缝切入。</summary>
        private static void ConfigureGroundToAttackTransitions(UnityEditor.Animations.AnimatorState groundState)
        {
            UnityEditor.Animations.AnimatorStateMachine attackSm = null;
            UnityEditor.Animations.AnimatorStateTransition oneHandTr = null;
            UnityEditor.Animations.AnimatorStateTransition twoHandTr = null;

            foreach (UnityEditor.Animations.AnimatorStateTransition tr in groundState.transitions)
            {
                if (tr == null || tr.destinationStateMachine == null || tr.destinationStateMachine.name != "Attack")
                    continue;

                attackSm = tr.destinationStateMachine;
                bool hasTwoHandTrue = HasBoolCondition(tr, "TwoHanded", true);
                if (hasTwoHandTrue && twoHandTr == null) twoHandTr = tr;
                else if (oneHandTr == null) oneHandTr = tr;
            }

            if (attackSm == null) return;

            SetGroundAttackTransition(oneHandTr, false, 0.14f, 0.02f);
            if (twoHandTr == null)
            {
                twoHandTr = groundState.AddTransition(attackSm);
            }
            SetGroundAttackTransition(twoHandTr, true, 0.12f, 0.05f);
            EditorUtility.SetDirty(groundState);
        }

        /// <summary>判断裁剪后的release曲线末端是否需要补一个精确终止采样关键帧。</summary>
        private static bool relClipNeedsEndSample(AnimationCurve relCurve, float usedLen)
        {
            if (relCurve == null || relCurve.length == 0) return false;
            float lastKeyTime = relCurve.keys[relCurve.length - 1].time;
            return lastKeyTime > usedLen + 0.005f;
        }

        /// <summary>确保动画控制器上存在指定名称的Float参数并同步默认值，供单双手轻击独立控制播放倍速。</summary>
        private static void EnsureAnimatorFloatParameter(UnityEditor.Animations.AnimatorController ctrl, string paramName, float defaultVal)
        {
            if (ctrl == null) return;
            AnimatorControllerParameter[] parameters = ctrl.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == paramName && parameters[i].type == AnimatorControllerParameterType.Float)
                {
                    parameters[i].defaultFloat = defaultVal;
                    ctrl.parameters = parameters;
                    return;
                }
            }
            ctrl.AddParameter(new AnimatorControllerParameter
            {
                name = paramName,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = defaultVal
            });
        }

        /// <summary>写入单条Ground到Attack的触发条件、过渡时长与起始归一化时间偏移。</summary>
        private static void SetGroundAttackTransition(
            UnityEditor.Animations.AnimatorStateTransition tr,
            bool twoHanded,
            float duration,
            float offset)
        {
            if (tr == null) return;
            tr.hasExitTime = false;
            tr.hasFixedDuration = true;
            tr.duration = duration;
            tr.offset = offset;
            tr.conditions = new[]
            {
                new UnityEditor.Animations.AnimatorCondition
                {
                    mode = UnityEditor.Animations.AnimatorConditionMode.If,
                    parameter = "Attack",
                    threshold = 0f
                },
                new UnityEditor.Animations.AnimatorCondition
                {
                    mode = twoHanded
                        ? UnityEditor.Animations.AnimatorConditionMode.If
                        : UnityEditor.Animations.AnimatorConditionMode.IfNot,
                    parameter = "TwoHanded",
                    threshold = 0f
                }
            };
            EditorUtility.SetDirty(tr);
        }

        /// <summary>统一绑定右手或左手三段直剑单手轻击剪辑，并配置Foot IK、LightAttackSpeed倍速参数、单双手分段衔接窗口及收招退出过渡。</summary>
        private static void ConfigurePlayerLightComboChain(
            UnityEditor.Animations.AnimatorStateMachine rootSm,
            bool isLeft,
            AnimationClip clipA,
            AnimationClip clipB,
            AnimationClip clipC,
            float closeA,
            float closeB)
        {
            string suffix = isLeft ? "Left" : "Right";
            UnityEditor.Animations.AnimatorState stateA = FindAnimatorStateRecursive(rootSm, "Attack1HandA" + suffix);
            UnityEditor.Animations.AnimatorState stateB = FindAnimatorStateRecursive(rootSm, "Attack1HandB" + suffix);
            UnityEditor.Animations.AnimatorState stateC = FindAnimatorStateRecursive(rootSm, "Attack1HandC" + suffix);
            if (stateA == null || stateB == null || stateC == null) return;

            stateA.motion = clipA;
            stateB.motion = clipB;
            stateC.motion = clipC;

            foreach (UnityEditor.Animations.AnimatorState st in new[] { stateA, stateB, stateC })
            {
                st.iKOnFeet = false;
                st.speed = 1.0f;
                st.speedParameterActive = true;
                st.speedParameter = "LightAttackSpeed";
                st.mirror = isLeft;
                foreach (UnityEditor.Animations.AnimatorStateTransition tr in st.transitions)
                {
                    if (tr != null && tr.isExit)
                    {
                        tr.hasExitTime = true;
                        tr.exitTime = 0.80f;
                        tr.hasFixedDuration = true;
                        tr.duration = 0.20f;
                        EditorUtility.SetDirty(tr);
                    }
                }
                EditorUtility.SetDirty(st);
            }

            float exitA = Mathf.Clamp(closeA + 0.02f, 0.44f, 0.52f);
            float exitB = Mathf.Clamp(closeB + 0.05f, 0.40f, 0.50f);

            ConfigureComboStepTransitions(stateA, stateB, isLeft,
                oneHandExit: exitA, oneHandDuration: 0.13f, oneHandOffset: 0.02f,
                twoHandExit: 0.46f, twoHandDuration: 0.11f, twoHandOffset: 0.06f);

            ConfigureComboStepTransitions(stateB, stateC, isLeft,
                oneHandExit: exitB, oneHandDuration: 0.14f, oneHandOffset: 0.00f,
                twoHandExit: 0.56f, twoHandDuration: 0.11f, twoHandOffset: 0.05f);
        }

        /// <summary>确保轻击前一段到下一段具备单手与双手两条独立衔接转换，并保持排在无条件退出转换之前。</summary>
        private static void ConfigureComboStepTransitions(
            UnityEditor.Animations.AnimatorState fromState,
            UnityEditor.Animations.AnimatorState toState,
            bool isLeft,
            float oneHandExit, float oneHandDuration, float oneHandOffset,
            float twoHandExit, float twoHandDuration, float twoHandOffset)
        {
            UnityEditor.Animations.AnimatorStateTransition oneHandTr = null;
            UnityEditor.Animations.AnimatorStateTransition twoHandTr = null;

            foreach (UnityEditor.Animations.AnimatorStateTransition tr in fromState.transitions)
            {
                if (tr == null || tr.destinationState != toState) continue;
                if (HasBoolCondition(tr, "TwoHanded", true) && twoHandTr == null) twoHandTr = tr;
                else if (oneHandTr == null) oneHandTr = tr;
            }

            if (oneHandTr == null) oneHandTr = fromState.AddTransition(toState);
            if (twoHandTr == null) twoHandTr = fromState.AddTransition(toState);

            SetComboStepTransition(oneHandTr, isLeft, false, oneHandExit, oneHandDuration, oneHandOffset);
            SetComboStepTransition(twoHandTr, isLeft, true, twoHandExit, twoHandDuration, twoHandOffset);

            // 确保通往下一段连击的转换排在无条件退出转换之前。
            var ordered = new List<UnityEditor.Animations.AnimatorStateTransition>(fromState.transitions.Length);
            var exits = new List<UnityEditor.Animations.AnimatorStateTransition>(2);
            foreach (UnityEditor.Animations.AnimatorStateTransition tr in fromState.transitions)
            {
                if (tr != null && tr.isExit) exits.Add(tr);
                else if (tr != null) ordered.Add(tr);
            }
            ordered.AddRange(exits);
            fromState.transitions = ordered.ToArray();
            EditorUtility.SetDirty(fromState);
        }

        /// <summary>设置轻击连段单条转换的左右手、单双手条件以及退出时刻、混合时长和目标起始偏移。</summary>
        private static void SetComboStepTransition(
            UnityEditor.Animations.AnimatorStateTransition tr,
            bool isLeft,
            bool twoHanded,
            float exitTime,
            float duration,
            float offset)
        {
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.hasFixedDuration = true;
            tr.duration = duration;
            tr.offset = offset;
            tr.conditions = new[]
            {
                new UnityEditor.Animations.AnimatorCondition
                {
                    mode = UnityEditor.Animations.AnimatorConditionMode.If,
                    parameter = "Attack",
                    threshold = 0f
                },
                new UnityEditor.Animations.AnimatorCondition
                {
                    mode = isLeft
                        ? UnityEditor.Animations.AnimatorConditionMode.If
                        : UnityEditor.Animations.AnimatorConditionMode.IfNot,
                    parameter = "L1R0",
                    threshold = 0f
                },
                new UnityEditor.Animations.AnimatorCondition
                {
                    mode = twoHanded
                        ? UnityEditor.Animations.AnimatorConditionMode.If
                        : UnityEditor.Animations.AnimatorConditionMode.IfNot,
                    parameter = "TwoHanded",
                    threshold = 0f
                }
            };
            EditorUtility.SetDirty(tr);
        }

        /// <summary>检查动画状态转换是否包含指定的布尔条件分支。</summary>
        private static bool HasBoolCondition(UnityEditor.Animations.AnimatorStateTransition tr, string paramName, bool expectedValue)
        {
            UnityEditor.Animations.AnimatorConditionMode mode = expectedValue
                ? UnityEditor.Animations.AnimatorConditionMode.If
                : UnityEditor.Animations.AnimatorConditionMode.IfNot;
            foreach (UnityEditor.Animations.AnimatorCondition cond in tr.conditions)
            {
                if (cond.parameter == paramName && cond.mode == mode)
                    return true;
            }
            return false;
        }

        /// <summary>原地刷新内存中Player.controller的Ground混合树踏频倍速与Foot IK开关，并将当前打开场景中玩家的走跑速度同步为2.85米/秒与5.40米/秒。</summary>
        private static void TrySyncPlayerBalancedCadenceAndSpeed()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EditorApplication.update -= TrySyncPlayerBalancedCadenceAndSpeed;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_PlayerBalancedCadence.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == PlayerBalancedCadenceStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            AssetDatabase.ImportAsset("Assets/Art/Animator/Player.controller", ImportAssetOptions.ForceUpdate);
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Art/Animator/Player.controller");
            bool ikEnabled = false;
            float walkFScale = 0f;
            float runFScale = 0f;
            if (ctrl != null && ctrl.layers.Length > 0)
            {
                UnityEditor.Animations.AnimatorState groundState = FindAnimatorStateRecursive(ctrl.layers[0].stateMachine, "Ground");
                if (groundState != null)
                {
                    if (!groundState.iKOnFeet)
                    {
                        groundState.iKOnFeet = true;
                        EditorUtility.SetDirty(groundState);
                    }
                    ikEnabled = groundState.iKOnFeet;

                    if (groundState.motion is UnityEditor.Animations.BlendTree tree)
                    {
                        UnityEditor.Animations.ChildMotion[] children = tree.children;
                        float[] targetScales =
                        {
                            1.000f,
                            2.037f, 2.037f, 2.002f, 2.002f, 2.037f, 2.037f, 2.045f, 2.037f,
                            1.382f, 1.446f, 1.535f, 1.615f, 1.727f, 1.615f, 1.517f, 1.446f
                        };
                        bool changed = false;
                        for (int i = 0; i < children.Length && i < targetScales.Length; i++)
                        {
                            if (Mathf.Abs(children[i].timeScale - targetScales[i]) > 0.0005f)
                            {
                                children[i].timeScale = targetScales[i];
                                changed = true;
                            }
                        }
                        if (changed)
                        {
                            tree.children = children;
                            EditorUtility.SetDirty(tree);
                        }
                        if (children.Length > 9)
                        {
                            walkFScale = tree.children[1].timeScale;
                            runFScale = tree.children[9].timeScale;
                        }
                    }
                }

                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssetIfDirty(ctrl);
            }

            int updatedPlayers = 0;
            const float targetWalkSpeed = 2.85f;
            const float targetRunMultiplier = 5.40f / 2.85f;
            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (PlayerController playerCtrl in root.GetComponentsInChildren<PlayerController>(true))
                {
                    if (playerCtrl == null || !playerCtrl.CompareTag("Player"))
                    {
                        continue;
                    }

                    Undo.RecordObject(playerCtrl, "同步玩家走跑速度与踏频平衡");
                    playerCtrl.MoveSpeed = targetWalkSpeed;
                    playerCtrl.RunSpeedMultiplier = targetRunMultiplier;
                    EditorUtility.SetDirty(playerCtrl);
                    updatedPlayers++;
                }
            }

            if (updatedPlayers > 0)
            {
                EditorSceneManager.MarkSceneDirty(active);
            }

            File.WriteAllText(stampPath, PlayerBalancedCadenceStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地同步玩家走跑踏频平衡方案（更新玩家 {updatedPlayers} 处：走路={targetWalkSpeed:F2}m/s [倍速={walkFScale:F3}]，奔跑={targetWalkSpeed * targetRunMultiplier:F2}m/s [倍速={runFScale:F3}]，Ground.FootIK={ikEnabled}）。请按 Ctrl+S 保存场景。");
        }

        /// <summary>在不覆盖用户其他区域墓碑修改、不强制写盘覆盖场景的前提下，原地校准S形石像山道荒冢墓碑的直立朝向、等比真实尺寸与路肩落点，并将首领跑步速度同步为原动作速度。</summary>
        private static void TryApplySCanyonGravesAndBossSpeedHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            EditorApplication.update -= TryApplySCanyonGravesAndBossSpeedHotfix;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_SCanyonGravesHotfix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == SCanyonGravesAndBossRunStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            Physics.SyncTransforms();

            int bossUpdated = SyncBossNativeRunSpeedInScene(active);
            string graveSummary = RepairSCanyonRoadTombstonesInPlace(active);

            EditorSceneManager.MarkSceneDirty(active);
            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, SCanyonGravesAndBossRunStamp);

            string reportPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_SCanyonGravesReport.txt");
            File.WriteAllText(reportPath, $"bossUpdated={bossUpdated}\n{graveSummary}\n");
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地校准石像山道墓碑与首领原动作奔跑速度（首领更新 {bossUpdated} 处；{graveSummary}）。未覆盖其他任何区域墓碑，请按 Ctrl+S 保存场景。");
        }

        /// <summary>将当前灰烬墓地场景中圣堂骑士亚斯特拉罕的奔跑速度倍率设为与其原动作剪辑及骨骼缩放一致的3.035倍（1.6 × 3.035 = 4.856米/秒）。</summary>
        private static int SyncBossNativeRunSpeedInScene(Scene scene)
        {
            int updated = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (GreatswordEnemyController swordCtrl in root.GetComponentsInChildren<GreatswordEnemyController>(true))
                {
                    if (swordCtrl == null)
                    {
                        continue;
                    }

                    Undo.RecordObject(swordCtrl, "同步圣堂骑士亚斯特拉罕原动作奔跑速度");
                    swordCtrl.MoveSpeed = 1.6f;
                    swordCtrl.RunSpeedMultiplier = 3.035f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(swordCtrl);
                    EditorUtility.SetDirty(swordCtrl);
                    updated++;
                }
            }

            return updated;
        }

        /// <summary>仅针对S形石像山道内的“S形山道变体A_山脚杂乱歪斜荒冢墓碑与碎石群”子节点，原地修复预制体Z轴翻转过歪、悬空上墙与非等比放大失真问题。</summary>
        private static string RepairSCanyonRoadTombstonesInPlace(Scene scene)
        {
            Transform graveGroup = null;
            MeshCollider roadFloorCol = null;

            foreach (GameObject root in scene.GetRootGameObjects())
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

                    if (tr.name == "S形山道变体A_山脚杂乱歪斜荒冢墓碑与碎石群")
                    {
                        graveGroup = tr;
                    }
                    else if (tr.name == "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路")
                    {
                        roadFloorCol = tr.GetComponent<MeshCollider>();
                    }
                }
            }

            if (graveGroup == null || roadFloorCol == null)
            {
                return "未找到S形山道墓碑组或路面碰撞体";
            }

            // 先刷新S形山道平滑碰撞网格的朝上绕序并同步PhysX场景，既根治山道路面单向穿透又确保墓碑向下落点射线100%命中。
            MeshFilter roadMf = roadFloorCol.GetComponent<MeshFilter>();
            if (roadMf != null && roadMf.sharedMesh != null)
            {
                Mesh fixedSmoothCol = BuildSCanyonSmoothCollisionMesh(roadMf.sharedMesh);
                if (fixedSmoothCol != null)
                {
                    Undo.RecordObject(roadFloorCol, "修正S形山道平滑路面碰撞网格朝上法线绕序");
                    roadFloorCol.sharedMesh = null;
                    roadFloorCol.sharedMesh = fixedSmoothCol;
                    EditorUtility.SetDirty(roadFloorCol);
                    Physics.SyncTransforms();
                }
            }

            var placedXZ = new List<Vector2>(64);
            Vector3[] smoothRoadPts = BuildChaikinSmoothedSCanyonPolyline();
            int groundedGraves = 0;
            int hiddenPinchedGraves = 0;
            int groundedProps = 0;
            int hiddenFloatingProps = 0;
            float maxTiltRecorded = 0f;
            float minHeightRecorded = 99f;
            float maxHeightRecorded = 0f;

            // 第一遍：校准全部“S形山道变体A_荒冢乱碑_*”的原生根轴旋转、等比例真实米制尺寸、微风化倾角与四角泥地贴合高程。
            for (int c = 0; c < graveGroup.childCount; c++)
            {
                Transform ch = graveGroup.GetChild(c);
                if (ch == null || !ch.name.StartsWith("S形山道变体A_荒冢乱碑_"))
                {
                    continue;
                }

                Undo.RecordObject(ch.gameObject, "校准石像山道墓碑显隐");
                Undo.RecordObject(ch, "校准石像山道墓碑姿态与尺寸");
                ch.gameObject.SetActive(true);

                // 读取预制体自带的根旋转（PBR Graveyard墓碑预制体根旋转为X=-90度，GothicExterior为Identity）。
                GameObject srcPrefab = PrefabUtility.GetCorrespondingObjectFromSource(ch.gameObject);
                Quaternion nativeRot = Quaternion.identity;
                if (srcPrefab != null)
                {
                    nativeRot = srcPrefab.transform.localRotation;
                }
                else
                {
                    MeshFilter mfCheck = ch.GetComponentInChildren<MeshFilter>(true);
                    if (mfCheck != null && mfCheck.sharedMesh != null && mfCheck.sharedMesh.name.StartsWith("Grave_"))
                    {
                        nativeRot = Quaternion.Euler(-90f, 0f, 0f);
                    }
                }

                Vector3 origPos = ch.position;
                ch.rotation = nativeRot;
                ch.localScale = Vector3.one;

                if (!TryComputeMeshWorldBounds(ch.gameObject, out Bounds unitBounds) || unitBounds.size.y < 0.05f)
                {
                    ch.position = origPos;
                    continue;
                }

                int seed = 39107 + c * 97;
                float h1 = StrataHash01(seed + 3);
                float h2 = StrataHash01(seed + 11);
                float h3 = StrataHash01(seed + 19);
                float h4 = StrataHash01(seed + 29);
                float h5 = StrataHash01(seed + 41);

                bool isHorizontalLedger = unitBounds.size.y < 0.55f;
                float uniformScale;
                if (isHorizontalLedger)
                {
                    // SM_Grave_05a 平卧石棺盖板（原生高0.30m、长1.39m）：保持原大平放于路肩泥土中。
                    uniformScale = Mathf.Lerp(0.92f, 1.06f, h1);
                }
                else if (unitBounds.size.y < 1.25f)
                {
                    // 中小型石碑（原生高1.01m~1.06m）：目标高度1.02m~1.26m。
                    float targetH = Mathf.Lerp(1.02f, 1.26f, h1);
                    uniformScale = Mathf.Clamp(targetH / unitBounds.size.y, 0.85f, 1.22f);
                }
                else if (unitBounds.size.y < 1.90f)
                {
                    // 标准哥特立碑与方座石碑（原生高1.50m~1.77m）：目标高度1.26m~1.54m，消除原先4米巨碑失真。
                    float targetH = Mathf.Lerp(1.26f, 1.54f, h1);
                    uniformScale = Mathf.Clamp(targetH / unitBounds.size.y, 0.68f, 1.04f);
                }
                else
                {
                    // 高大雕花碑与十字双碑（原生高2.04m~2.55m）：目标高度1.46m~1.74m，与人体比例协调。
                    float targetH = Mathf.Lerp(1.46f, 1.74f, h1);
                    uniformScale = Mathf.Clamp(targetH / unitBounds.size.y, 0.56f, 0.86f);
                }

                // 统一正面朝向轴：GothicExterior立碑宽面沿世界Z轴，需先绕世界Y转90度再叠加朝路方向，避免刀片状侧插。
                Quaternion uprightFaceAlignedRot = (!isHorizontalLedger && unitBounds.size.z > unitBounds.size.x * 1.30f)
                    ? (Quaternion.Euler(0f, 90f, 0f) * nativeRot)
                    : nativeRot;

                ch.localScale = Vector3.one * uniformScale;
                ch.rotation = uprightFaceAlignedRot;
                TryComputeMeshWorldBounds(ch.gameObject, out Bounds scaledUprightBounds);
                float halfFootprint = Mathf.Clamp(0.5f * Mathf.Max(scaledUprightBounds.size.x, scaledUprightBounds.size.z), 0.22f, 0.52f);

                ProjectOntoPolylinePointsXZ(origPos, smoothRoadPts, out Vector3 roadCenter, out Vector3 roadFwd, out Vector3 roadLeft, out float signedLeft);
                float primarySide = signedLeft >= 0f ? 1f : -1f;

                if (!TryFindValidSCanyonMudShoulderSpot(
                        roadFloorCol,
                        graveGroup,
                        smoothRoadPts,
                        origPos,
                        roadCenter,
                        roadFwd,
                        roadLeft,
                        primarySide,
                        halfFootprint,
                        placedXZ,
                        out Vector3 chosenXZ,
                        out float chosenSide,
                        out float minCornerGroundY))
                {
                    ch.gameObject.SetActive(false);
                    hiddenPinchedGraves++;
                    continue;
                }

                Vector3 sideOut = roadLeft * chosenSide;
                Quaternion finalWorldRot;
                float tiltAngleDeg;
                if (isHorizontalLedger)
                {
                    Vector3 alongDir = (h2 >= 0.5f ? roadFwd : -roadFwd);
                    float yawJit = Mathf.Lerp(-18f, 18f, h3);
                    float pitchDeg = Mathf.Lerp(-3.2f, 3.2f, h4);
                    float rollDeg = Mathf.Lerp(-2.8f, 2.8f, h5);
                    finalWorldRot = Quaternion.LookRotation(alongDir, Vector3.up)
                        * Quaternion.Euler(0f, yawJit, 0f)
                        * Quaternion.Euler(pitchDeg, 0f, rollDeg)
                        * nativeRot;
                    tiltAngleDeg = Mathf.Sqrt(pitchDeg * pitchDeg + rollDeg * rollDeg);
                }
                else
                {
                    // 约62%墓碑端正微斜（4.5度以内），约38%呈自然岁月沉降轻度歪斜（9度以内），彻底杜绝70~110度倒悬与横插。
                    bool subtleTilt = h4 < 0.62f;
                    float maxPitch = subtleTilt ? 4.5f : 8.8f;
                    float maxRoll = subtleTilt ? 3.5f : 6.8f;
                    float yawJit = Mathf.Lerp(-30f, 30f, h2);
                    float pitchDeg = Mathf.Lerp(-maxPitch, maxPitch, h3);
                    float rollDeg = Mathf.Lerp(-maxRoll, maxRoll, h5);

                    Vector3 faceRoad = Quaternion.Euler(0f, yawJit, 0f) * (-sideOut);
                    finalWorldRot = Quaternion.LookRotation(faceRoad, Vector3.up)
                        * Quaternion.Euler(pitchDeg, 0f, rollDeg)
                        * uprightFaceAlignedRot;
                    tiltAngleDeg = Mathf.Sqrt(pitchDeg * pitchDeg + rollDeg * rollDeg);
                }

                ch.rotation = finalWorldRot;
                ch.position = chosenXZ;
                if (TryComputeMeshWorldBounds(ch.gameObject, out Bounds finalBounds))
                {
                    float embedDepth = isHorizontalLedger ? 0.045f : 0.085f;
                    ch.position += new Vector3(
                        chosenXZ.x - finalBounds.center.x,
                        (minCornerGroundY - embedDepth) - finalBounds.min.y,
                        chosenXZ.z - finalBounds.center.z);

                    if (!isHorizontalLedger)
                    {
                        minHeightRecorded = Mathf.Min(minHeightRecorded, finalBounds.size.y);
                        maxHeightRecorded = Mathf.Max(maxHeightRecorded, finalBounds.size.y);
                    }
                }

                PrefabUtility.RecordPrefabInstancePropertyModifications(ch);
                PrefabUtility.RecordPrefabInstancePropertyModifications(ch.gameObject);
                EditorUtility.SetDirty(ch);

                placedXZ.Add(new Vector2(chosenXZ.x, chosenXZ.z));
                maxTiltRecorded = Mathf.Max(maxTiltRecorded, tiltAngleDeg);
                groundedGraves++;
            }

            // 第二遍：将同组内因旧射线打中悬崖高处而悬空的伴生枯草与山脚碎石一并贴回路面泥床（悬在岩壁外的直接隐藏）。
            for (int c = 0; c < graveGroup.childCount; c++)
            {
                Transform ch = graveGroup.GetChild(c);
                if (ch == null || ch.name.StartsWith("S形山道变体A_荒冢乱碑_"))
                {
                    continue;
                }

                bool isGrass = ch.name.Contains("DriedGrass");
                bool isRubble = ch.name.StartsWith("S形山道变体A_山脚崩落棱角黑石_");
                if (!isGrass && !isRubble)
                {
                    continue;
                }

                Vector3 pos = ch.position;
                ProjectOntoPolylinePointsXZ(pos, smoothRoadPts, out Vector3 roadCenter, out _, out _, out _);
                Ray probe = new Ray(new Vector3(pos.x, roadCenter.y + 2.2f, pos.z), Vector3.down);
                if (roadFloorCol.Raycast(probe, out RaycastHit hit, 4.5f)
                    && hit.normal.y >= 0.68f
                    && Mathf.Abs(hit.point.y - roadCenter.y) <= 0.34f)
                {
                    if (TryComputeMeshWorldBounds(ch.gameObject, out Bounds b))
                    {
                        float sink = isGrass ? 0.03f : 0.14f;
                        float targetMinY = hit.point.y - sink;
                        if (Mathf.Abs(b.min.y - targetMinY) > 0.10f)
                        {
                            Undo.RecordObject(ch, "贴合石像山道伴生枯草与碎石高度");
                            ch.position += new Vector3(0f, targetMinY - b.min.y, 0f);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(ch);
                            EditorUtility.SetDirty(ch);
                            groundedProps++;
                        }
                    }
                }
                else if (pos.y > roadCenter.y + 0.38f)
                {
                    Undo.RecordObject(ch.gameObject, "隐藏石像山道悬空枯草与碎石");
                    ch.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ch.gameObject);
                    hiddenFloatingProps++;
                }
            }

            if (minHeightRecorded > maxHeightRecorded)
            {
                minHeightRecorded = 0f;
            }

            string lod0GroundSummary = GroundSCanyonTombstonesToVisibleSurfaceInPlace(scene);
            return $"落地校准墓碑={groundedGraves}, 隐藏窄缝上墙墓碑={hiddenPinchedGraves}, 立碑高度范围={minHeightRecorded:F2}m~{maxHeightRecorded:F2}m, 最大倾角={maxTiltRecorded:F1}度, 贴地修正枯草碎石={groundedProps}, 隐藏悬空枯草碎石={hiddenFloatingProps}; {lod0GroundSummary}";
        }

        /// <summary>表示用于可见地面采样的一张世界空间朝上三角形面片。</summary>
        private struct VisibleGroundTri
        {
            /// <summary>三角形第一个顶点的世界坐标。</summary>
            public Vector3 a;

            /// <summary>三角形第二个顶点的世界坐标。</summary>
            public Vector3 b;

            /// <summary>三角形第三个顶点的世界坐标。</summary>
            public Vector3 c;
        }

        /// <summary>在不重载或自动保存当前打开场景、不触碰其他任何区域墓碑的前提下，原地刷新C形悬崖路内侧山体、路面、基座与零穿插墙根碎石堆，并将S形山道全部墓碑按LOD0真实石底贴合至可见地面。</summary>
        private static void TryApplyCCurveInnerRocksAndSCanyonGravesHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyCCurveInnerRocksAndSCanyonGravesHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_CCurveInnerAndSCanyonGravesFix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == CCurveInnerRocksAndSCanyonGravesFixStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            // 1. 原地重建东北一体山体与外层雕刻立面网格资产（消除C形路靠山墙根向外突出的+6~42cm灰白水平石台及双层岩壁共面面片）
            BuildOrRefreshUnifiedNortheastGorgeAndCCurveMassif(null, rebuildMeshAssetsOnly: true);
            Mesh neMassifMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedMeshDir + "/CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif.asset");
            Mesh neFacadeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedMeshDir + "/CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif_SculptedFacade.asset");

            // 2. 原地重建C形悬崖路泥石路面（内排石板与起坡泥面彻底分离）、下沉山脚封底基座与100%零重叠的靠山棱角板岩碎石堆
            Mesh ccurveRoadMesh = RebuildRefinedCCurveRoadDeckMeshAsset(
                out List<Vector3> densePts,
                out List<Vector3> denseTang,
                out _,
                out _,
                out int lastRoadIdx,
                out _,
                out _);
            Mesh ccurveSmoothColMesh = BuildCCurveSmoothCollisionMesh(ccurveRoadMesh);
            Mesh ccurveApronMesh = RebuildCCurveInnerMountainBedrockApronMeshAsset();
            var talusSpecs = BuildCCurveInnerWallTalusSpecs(densePts, denseTang, lastRoadIdx);
            Mesh ccurveTalusMesh = RebuildCCurveAngularSlateTalusClusterMeshAsset("InnerWallAngularSlate", talusSpecs);

            int updatedMeshes = 0;
            int loweredCCurveTerrainTexels = 0;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                // 压低C形悬崖路与窄峡谷路面正下方可能接近路表的残留低处地形采样点（不改动上方大于路高+2.6m的山顶松林草坡）
                foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (ter == null || ter.terrainData == null) continue;
                    TerrainData td = ter.terrainData;
                    Vector3 terPos = ter.transform.position;
                    Vector3 terSize = td.size;
                    int hmRes = td.heightmapResolution;
                    if (hmRes < 2 || terSize.x <= 1f || terSize.y <= 1f || terSize.z <= 1f) continue;

                    int ixMin = Mathf.Clamp(Mathf.FloorToInt(((20.0f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int ixMax = Mathf.Clamp(Mathf.CeilToInt(((74.0f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int izMin = Mathf.Clamp(Mathf.FloorToInt(((-4.0f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int izMax = Mathf.Clamp(Mathf.CeilToInt(((69.0f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int w = ixMax - ixMin + 1;
                    int h = izMax - izMin + 1;
                    if (w <= 0 || h <= 0) continue;

                    float[,] subH = td.GetHeights(ixMin, izMin, w, h);
                    bool anyChanged = false;
                    for (int dz = 0; dz < h; dz++)
                    {
                        float wz = terPos.z + ((izMin + dz) / (float)(hmRes - 1)) * terSize.z;
                        for (int dx = 0; dx < w; dx++)
                        {
                            float wx = terPos.x + ((ixMin + dx) / (float)(hmRes - 1)) * terSize.x;
                            SignedDistanceToPolylineXZ(wx, wz, CCurvePolyline, out float dCCurve, out float signedLeft, out float yRoad, out _);
                            if (dCCurve > 4.20f || signedLeft > 4.12f)
                            {
                                continue;
                            }
                            float curWy = terPos.y + subH[dz, dx] * terSize.y;
                            if (curWy > yRoad + 2.60f)
                            {
                                continue;
                            }
                            float maxAllowWy = yRoad - 0.95f;
                            if (curWy > maxAllowWy)
                            {
                                subH[dz, dx] = Mathf.Clamp01((maxAllowWy - terPos.y) / terSize.y);
                                loweredCCurveTerrainTexels++;
                                anyChanged = true;
                            }
                        }
                    }

                    if (anyChanged)
                    {
                        Undo.RegisterCompleteObjectUndo(td, "下沉C形悬崖路正下方残留重叠地形高度");
                        td.SetHeights(ixMin, izMin, subH);
                        ter.Flush();
                        EditorUtility.SetDirty(td);
                    }
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    string goName = mf.gameObject.name;
                    string mName = mf.sharedMesh != null ? mf.sharedMesh.name : string.Empty;

                    Mesh targetVisual = null;
                    Mesh targetCollider = null;
                    bool updateCollider = false;

                    if (goName == "CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif" || mName == "CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif")
                    {
                        targetVisual = neMassifMesh;
                        targetCollider = neMassifMesh;
                        updateCollider = true;
                    }
                    else if (goName == "CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif_SculptedFacade" || mName == "CoA_Cliff_UnifiedNortheastGorgeAndCCurveMassif_SculptedFacade")
                    {
                        targetVisual = neFacadeMesh;
                        targetCollider = neFacadeMesh;
                        updateCollider = true;
                    }
                    else if (goName == "窄峡谷至C形悬崖路全贯通3D雕凿碎裂古石板路面" || mName == "CoA_CCurve_1to1_ChiseledRoadDeck")
                    {
                        targetVisual = ccurveRoadMesh;
                        targetCollider = ccurveSmoothColMesh;
                        updateCollider = true;
                    }
                    else if (goName == "窄峡谷与C形悬崖路靠山水密暗板岩基座" || mName == "CoA_CCurve_InnerMountainBedrockApron")
                    {
                        targetVisual = ccurveApronMesh;
                        targetCollider = ccurveApronMesh;
                        updateCollider = true;
                    }

                    if (targetVisual == null) continue;

                    Undo.RecordObject(mf, "刷新C形悬崖路内侧零重叠网格");
                    mf.sharedMesh = null;
                    mf.sharedMesh = targetVisual;
                    EditorUtility.SetDirty(mf);
                    updatedMeshes++;

                    if (updateCollider && targetCollider != null && mf.TryGetComponent(out MeshCollider mc))
                    {
                        Undo.RecordObject(mc, "刷新C形悬崖路内侧碰撞网格");
                        mc.sharedMesh = null;
                        mc.sharedMesh = targetCollider;
                        EditorUtility.SetDirty(mc);
                    }
                }
            }

            // 3. 仅针对S形石像山道内的墓碑与伴生碎石枯草，按LOD0真实三维石碑底圈对齐到实际可见泥石地面网格（不依赖抬高的隐形平滑碰撞体，也不改动其他任何区域墓碑）
            string graveSummary = GroundSCanyonTombstonesToVisibleSurfaceInPlace(active);

            AssetDatabase.SaveAssetIfDirty(neMassifMesh);
            AssetDatabase.SaveAssetIfDirty(neFacadeMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveRoadMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveSmoothColMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveApronMesh);
            AssetDatabase.SaveAssetIfDirty(ccurveTalusMesh);

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(active);
            SceneView.RepaintAll();

            File.WriteAllText(stampPath, CCurveInnerRocksAndSCanyonGravesFixStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地消除C形悬崖路内侧石头与石板重叠闪烁并贴合S形山道悬空墓碑（刷新网格={updatedMeshes}处，墙根零重叠碎石={talusSpecs.Length}块，下沉C形路底地形像素={loweredCCurveTerrainTexels}；{graveSummary}；未重载或自动保存场景）。");
        }

        /// <summary>提取预制体实例在近景实际渲染的LOD0网格过滤器列表，排除远景LOD3与LOD4超大公告牌外框造成的虚低底部包围盒。</summary>
        private static List<MeshFilter> CollectPrimaryLod0MeshFilters(GameObject rootGo)
        {
            var result = new List<MeshFilter>(4);
            if (rootGo == null)
            {
                return result;
            }

            LODGroup lg = rootGo.GetComponentInChildren<LODGroup>(true);
            if (lg != null)
            {
                LOD[] lods = lg.GetLODs();
                if (lods != null && lods.Length > 0 && lods[0].renderers != null)
                {
                    foreach (Renderer r in lods[0].renderers)
                    {
                        if (r != null && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                        {
                            result.Add(mf);
                        }
                    }
                }
            }

            if (result.Count > 0)
            {
                return result;
            }

            MeshFilter[] allFilters = rootGo.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in allFilters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.gameObject.name.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0
                    || mf.sharedMesh.name.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result.Add(mf);
                }
            }

            if (result.Count > 0)
            {
                return result;
            }

            foreach (MeshFilter mf in allFilters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string gn = mf.gameObject.name;
                string mn = mf.sharedMesh.name;
                if (gn.EndsWith("_lod", StringComparison.OrdinalIgnoreCase)
                    || gn.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0
                    || gn.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0
                    || gn.IndexOf("LOD3", StringComparison.OrdinalIgnoreCase) >= 0
                    || gn.IndexOf("LOD4", StringComparison.OrdinalIgnoreCase) >= 0
                    || mn.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0
                    || mn.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0
                    || mn.IndexOf("LOD3", StringComparison.OrdinalIgnoreCase) >= 0
                    || mn.IndexOf("LOD4", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                result.Add(mf);
            }

            return result;
        }

        /// <summary>仅对S形山道“S形山道变体A_山脚杂乱歪斜荒冢墓碑与碎石群”内的墓碑与伴生石草，按LOD0真实底圈顶点贴合到实际可见泥石表面，彻底消除悬空缝隙。</summary>
        private static string GroundSCanyonTombstonesToVisibleSurfaceInPlace(Scene scene)
        {
            Transform graveGroup = null;
            var activeTerrains = new List<Terrain>(2);

            const float gridMinX = -44.0f;
            const float gridMaxX = 26.0f;
            const float gridMinZ = -86.0f;
            const float gridMaxZ = -14.0f;
            const float cellSize = 1.0f;
            int cols = Mathf.CeilToInt((gridMaxX - gridMinX) / cellSize);
            int rows = Mathf.CeilToInt((gridMaxZ - gridMinZ) / cellSize);
            var triBuckets = new List<int>[cols * rows];
            var allTris = new List<VisibleGroundTri>(16384);

            void AddVisualMeshSubmeshes(MeshFilter mf, int maxSubmeshCount)
            {
                if (mf == null || mf.sharedMesh == null) return;
                Mesh m = mf.sharedMesh;
                Vector3[] localVerts = m.vertices;
                if (localVerts == null || localVerts.Length < 3) return;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                var worldVerts = new Vector3[localVerts.Length];
                for (int i = 0; i < localVerts.Length; i++)
                {
                    worldVerts[i] = l2w.MultiplyPoint3x4(localVerts[i]);
                }

                int subLimit = Mathf.Min(m.subMeshCount, maxSubmeshCount);
                for (int sub = 0; sub < subLimit; sub++)
                {
                    int[] indices = m.GetTriangles(sub);
                    for (int t = 0; t + 2 < indices.Length; t += 3)
                    {
                        Vector3 a = worldVerts[indices[t]];
                        Vector3 b = worldVerts[indices[t + 1]];
                        Vector3 c = worldVerts[indices[t + 2]];

                        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                        float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                        float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                        float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                        if (maxX < gridMinX || minX > gridMaxX || maxZ < gridMinZ || minZ > gridMaxZ)
                        {
                            continue;
                        }

                        Vector3 nrm = Vector3.Cross(b - a, c - a);
                        if (nrm.sqrMagnitude < 1e-10f)
                        {
                            continue;
                        }
                        nrm.Normalize();
                        if (nrm.y < 0.35f)
                        {
                            continue;
                        }

                        int triIdx = allTris.Count;
                        allTris.Add(new VisibleGroundTri { a = a, b = b, c = c });

                        int c0 = Mathf.Clamp(Mathf.FloorToInt((minX - gridMinX) / cellSize), 0, cols - 1);
                        int c1 = Mathf.Clamp(Mathf.FloorToInt((maxX - gridMinX) / cellSize), 0, cols - 1);
                        int r0 = Mathf.Clamp(Mathf.FloorToInt((minZ - gridMinZ) / cellSize), 0, rows - 1);
                        int r1 = Mathf.Clamp(Mathf.FloorToInt((maxZ - gridMinZ) / cellSize), 0, rows - 1);
                        for (int rz = r0; rz <= r1; rz++)
                        {
                            for (int cx = c0; cx <= c1; cx++)
                            {
                                int bIdx = rz * cols + cx;
                                if (triBuckets[bIdx] == null)
                                {
                                    triBuckets[bIdx] = new List<int>(16);
                                }
                                triBuckets[bIdx].Add(triIdx);
                            }
                        }
                    }
                }
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (ter != null && ter.gameObject.activeInHierarchy && ter.drawHeightmap && ter.terrainData != null)
                    {
                        activeTerrains.Add(ter);
                    }
                }

                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null) continue;
                    if (tr.name == "S形山道变体A_山脚杂乱歪斜荒冢墓碑与碎石群")
                    {
                        graveGroup = tr;
                    }
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                    if (!mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled) continue;

                    string goName = mf.gameObject.name;
                    string mName = mf.sharedMesh.name;
                    if (goName == "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路" || mName.Contains("SCanyon_VariantA"))
                    {
                        // 仅收集可见泥床（submesh 0）与可见三维裂纹石板（submesh 1），排除向下封边裙摆与抬高的平滑行走碰撞体
                        AddVisualMeshSubmeshes(mf, 2);
                    }
                    else if (goName == "石像全3D雕凿碎裂古石板双圈圆台_视角3标准")
                    {
                        AddVisualMeshSubmeshes(mf, mf.sharedMesh.subMeshCount);
                    }
                    else if ((goName.IndexOf("tile_set", StringComparison.OrdinalIgnoreCase) >= 0
                              || mName.IndexOf("tile_set", StringComparison.OrdinalIgnoreCase) >= 0)
                             && goName.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) < 0
                             && goName.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) < 0
                             && goName.IndexOf("LOD3", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        Bounds b = mr.bounds;
                        if (b.max.x >= gridMinX && b.min.x <= gridMaxX && b.max.z >= gridMinZ && b.min.z <= gridMaxZ)
                        {
                            AddVisualMeshSubmeshes(mf, mf.sharedMesh.subMeshCount);
                        }
                    }
                }
            }

            if (graveGroup == null)
            {
                return "未找到S形山道墓碑组";
            }

            bool TrySampleVisibleGroundY(float wx, float wz, float refRoadY, out float visY)
            {
                float bestMeshY = float.NegativeInfinity;
                int cx = Mathf.FloorToInt((wx - gridMinX) / cellSize);
                int rz = Mathf.FloorToInt((wz - gridMinZ) / cellSize);
                if (cx >= 0 && cx < cols && rz >= 0 && rz < rows)
                {
                    List<int> bucket = triBuckets[rz * cols + cx];
                    if (bucket != null)
                    {
                        for (int i = 0; i < bucket.Count; i++)
                        {
                            VisibleGroundTri tri = allTris[bucket[i]];
                            float x0 = tri.a.x, z0 = tri.a.z;
                            float x1 = tri.b.x, z1 = tri.b.z;
                            float x2 = tri.c.x, z2 = tri.c.z;

                            float denom = (z1 - z2) * (x0 - x2) + (x2 - x1) * (z0 - z2);
                            if (Mathf.Abs(denom) < 1e-8f) continue;

                            float u = ((z1 - z2) * (wx - x2) + (x2 - x1) * (wz - z2)) / denom;
                            if (u < -0.002f || u > 1.002f) continue;
                            float v = ((z2 - z0) * (wx - x2) + (x0 - x2) * (wz - z2)) / denom;
                            if (v < -0.002f || v > 1.002f) continue;
                            float w = 1.0f - u - v;
                            if (w < -0.002f || w > 1.002f) continue;

                            float hitY = u * tri.a.y + v * tri.b.y + w * tri.c.y;
                            if (hitY >= refRoadY - 1.85f && hitY <= refRoadY + 0.85f && hitY > bestMeshY)
                            {
                                bestMeshY = hitY;
                            }
                        }
                    }
                }

                float bestTerY = float.NegativeInfinity;
                for (int t = 0; t < activeTerrains.Count; t++)
                {
                    Terrain ter = activeTerrains[t];
                    Vector3 tp = ter.transform.position;
                    Vector3 ts = ter.terrainData.size;
                    if (wx < tp.x || wx > tp.x + ts.x || wz < tp.z || wz > tp.z + ts.z) continue;
                    float ty = ter.SampleHeight(new Vector3(wx, 0f, wz)) + tp.y;
                    if (ty >= refRoadY - 1.85f && ty <= refRoadY + 0.55f && ty > bestTerY)
                    {
                        bestTerY = ty;
                    }
                }

                visY = Mathf.Max(bestMeshY, bestTerY);
                return visY > float.NegativeInfinity * 0.5f;
            }

            Vector3[] smoothRoadPts = BuildChaikinSmoothedSCanyonPolyline();
            int adjustedTombstones = 0;
            int slopeAlignedLedgers = 0;
            int adjustedCompanionProps = 0;
            float maxDropApplied = 0f;

            for (int c = 0; c < graveGroup.childCount; c++)
            {
                Transform ch = graveGroup.GetChild(c);
                if (ch == null || !ch.gameObject.activeInHierarchy)
                {
                    continue;
                }

                bool isGrave = ch.name.StartsWith("S形山道变体A_荒冢乱碑_");
                bool isGrass = !isGrave && ch.name.Contains("DriedGrass");
                bool isRubble = !isGrave && ch.name.StartsWith("S形山道变体A_山脚崩落棱角黑石_");
                if (!isGrave && !isGrass && !isRubble)
                {
                    continue;
                }

                List<MeshFilter> lod0Filters = CollectPrimaryLod0MeshFilters(ch.gameObject);
                if (lod0Filters.Count == 0)
                {
                    continue;
                }

                ProjectOntoPolylinePointsXZ(ch.position, smoothRoadPts, out Vector3 roadCenter, out _, out Vector3 roadLeft, out float signedLeft);
                float refRoadY = roadCenter.y;

                if (!isGrave)
                {
                    float minLod0Y = float.PositiveInfinity;
                    Vector3 sumXZ = Vector3.zero;
                    int vCnt = 0;
                    for (int f = 0; f < lod0Filters.Count; f++)
                    {
                        Vector3[] lv = lod0Filters[f].sharedMesh.vertices;
                        Matrix4x4 m2w = lod0Filters[f].transform.localToWorldMatrix;
                        for (int i = 0; i < lv.Length; i++)
                        {
                            Vector3 wv = m2w.MultiplyPoint3x4(lv[i]);
                            if (wv.y < minLod0Y) minLod0Y = wv.y;
                            sumXZ += wv;
                            vCnt++;
                        }
                    }
                    if (vCnt > 0)
                    {
                        Vector3 avg = sumXZ / vCnt;
                        if (TrySampleVisibleGroundY(avg.x, avg.z, refRoadY, out float propVisY))
                        {
                            float sink = isGrass ? 0.035f : 0.14f;
                            float targetMinY = propVisY - sink;
                            if (minLod0Y > targetMinY + 0.008f)
                            {
                                Undo.RecordObject(ch, "贴合石像山道伴生枯草与碎石至可见泥面");
                                ch.position += new Vector3(0f, targetMinY - minLod0Y, 0f);
                                PrefabUtility.RecordPrefabInstancePropertyModifications(ch);
                                EditorUtility.SetDirty(ch);
                                adjustedCompanionProps++;
                            }
                        }
                    }
                    continue;
                }

                // 计算墓碑自身结构向上轴（消除PBR Graveyard预制体X=-90度根旋转差异，使倾斜石碑的真实底圈四角都能被精确提取）
                GameObject srcPrefab = PrefabUtility.GetCorrespondingObjectFromSource(ch.gameObject);
                Quaternion nativeRot = Quaternion.identity;
                if (srcPrefab != null)
                {
                    nativeRot = srcPrefab.transform.localRotation;
                }
                else if (lod0Filters[0].sharedMesh.name.StartsWith("Grave_", StringComparison.OrdinalIgnoreCase))
                {
                    nativeRot = Quaternion.Euler(-90f, 0f, 0f);
                }

                Vector3 ComputeStoneUpAxis()
                {
                    Vector3 up = (ch.rotation * Quaternion.Inverse(nativeRot)) * Vector3.up;
                    if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
                    up.Normalize();
                    if (up.y < 0f) up = -up;
                    return up;
                }

                void ExtractLod0BasePerimeter(Vector3 stoneUp, out float structuralHeight, out List<Vector3> basePlanePts, out Vector3 baseCenter)
                {
                    var allWorldV = new List<Vector3>(512);
                    float hMin = float.PositiveInfinity;
                    float hMax = float.NegativeInfinity;
                    for (int f = 0; f < lod0Filters.Count; f++)
                    {
                        Vector3[] lv = lod0Filters[f].sharedMesh.vertices;
                        Matrix4x4 m2w = lod0Filters[f].transform.localToWorldMatrix;
                        for (int i = 0; i < lv.Length; i++)
                        {
                            Vector3 wv = m2w.MultiplyPoint3x4(lv[i]);
                            allWorldV.Add(wv);
                            float h = Vector3.Dot(wv, stoneUp);
                            if (h < hMin) hMin = h;
                            if (h > hMax) hMax = h;
                        }
                    }

                    structuralHeight = Mathf.Max(0.05f, hMax - hMin);
                    float rimBand = Mathf.Clamp(structuralHeight * 0.08f, 0.030f, 0.085f);
                    basePlanePts = new List<Vector3>(64);
                    Vector3 sumBase = Vector3.zero;
                    for (int i = 0; i < allWorldV.Count; i++)
                    {
                        Vector3 wv = allWorldV[i];
                        float dh = Vector3.Dot(wv, stoneUp) - hMin;
                        if (dh <= rimBand)
                        {
                            // 将底圈带内的顶点沿墓碑轴线投影到底面平面（h==hMin），覆盖底边倒角外围真实底宽轮廓
                            Vector3 bp = wv - stoneUp * dh;
                            basePlanePts.Add(bp);
                            sumBase += bp;
                        }
                    }
                    baseCenter = basePlanePts.Count > 0 ? (sumBase / basePlanePts.Count) : ch.position;
                    if (basePlanePts.Count > 0)
                    {
                        basePlanePts.Add(baseCenter);
                    }
                }

                Vector3 stoneUpAxis = ComputeStoneUpAxis();
                ExtractLod0BasePerimeter(stoneUpAxis, out float stoneHeight, out List<Vector3> basePts, out Vector3 bCenter);
                if (basePts.Count == 0)
                {
                    continue;
                }

                bool isHorizontalLedger = stoneHeight < 0.48f;
                if (isHorizontalLedger)
                {
                    // 平卧石棺盖板（SM_Grave_05a）：先对齐脚下可见泥坡法线（限制最大坡角18度），避免长板横跨斜坡时一端悬空、一端深埋
                    const float probeSpan = 0.42f;
                    if (TrySampleVisibleGroundY(bCenter.x - probeSpan, bCenter.z, refRoadY, out float gyL)
                        && TrySampleVisibleGroundY(bCenter.x + probeSpan, bCenter.z, refRoadY, out float gyR)
                        && TrySampleVisibleGroundY(bCenter.x, bCenter.z - probeSpan, refRoadY, out float gyB)
                        && TrySampleVisibleGroundY(bCenter.x, bCenter.z + probeSpan, refRoadY, out float gyF))
                    {
                        Vector3 slopeX = new Vector3(2f * probeSpan, gyR - gyL, 0f);
                        Vector3 slopeZ = new Vector3(0f, gyF - gyB, 2f * probeSpan);
                        Vector3 visNormal = Vector3.Cross(slopeZ, slopeX).normalized;
                        if (visNormal.y < 0f) visNormal = -visNormal;
                        visNormal = Vector3.RotateTowards(Vector3.up, visNormal, 18f * Mathf.Deg2Rad, 0f).normalized;

                        if (Vector3.Angle(stoneUpAxis, visNormal) > 1.2f)
                        {
                            Undo.RecordObject(ch, "对齐石像山道平卧墓碑盖板至可见坡面倾角");
                            Quaternion alignRot = Quaternion.FromToRotation(stoneUpAxis, visNormal);
                            ch.rotation = alignRot * ch.rotation;
                            stoneUpAxis = ComputeStoneUpAxis();
                            ExtractLod0BasePerimeter(stoneUpAxis, out stoneHeight, out basePts, out bCenter);
                            slopeAlignedLedgers++;
                        }
                    }
                }
                else
                {
                    // 立碑若恰好压在泥床裁切边缘导致底座高低落差超过0.34m，向路肩平缓侧微收0.28m（仍保持距路心>=2.35m净空）
                    float preMinG = float.PositiveInfinity;
                    float preMaxG = float.NegativeInfinity;
                    int hitCnt = 0;
                    for (int i = 0; i < basePts.Count; i++)
                    {
                        if (TrySampleVisibleGroundY(basePts[i].x, basePts[i].z, refRoadY, out float gy))
                        {
                            if (gy < preMinG) preMinG = gy;
                            if (gy > preMaxG) preMaxG = gy;
                            hitCnt++;
                        }
                    }
                    if (hitCnt > 0 && (preMaxG - preMinG) > 0.34f && Mathf.Abs(signedLeft) >= 2.65f)
                    {
                        Vector3 inwardShift = -roadLeft * Mathf.Sign(signedLeft) * 0.28f;
                        Undo.RecordObject(ch, "微收石像山道陡坎边缘立碑至稳固泥肩");
                        ch.position += inwardShift;
                        for (int i = 0; i < basePts.Count; i++)
                        {
                            basePts[i] += inwardShift;
                        }
                        bCenter += inwardShift;
                    }
                }

                float maxExposedGap = float.NegativeInfinity;
                float sumGroundY = 0f;
                int validSamples = 0;
                for (int i = 0; i < basePts.Count; i++)
                {
                    Vector3 bp = basePts[i];
                    if (TrySampleVisibleGroundY(bp.x, bp.z, refRoadY, out float gY))
                    {
                        float gap = bp.y - gY;
                        if (gap > maxExposedGap)
                        {
                            maxExposedGap = gap;
                        }
                        sumGroundY += gY;
                        validSamples++;
                    }
                }

                if (validSamples == 0)
                {
                    continue;
                }

                float avgGroundY = sumGroundY / validSamples;
                float targetEmbed = isHorizontalLedger ? 0.036f : 0.055f;
                // 只要底圈任意一角高于可见地面下方2.2厘米（含悬空或倒角微露），就下沉使最高底角也埋入可见地面targetEmbed深度
                if (maxExposedGap > -0.022f)
                {
                    float dropY = maxExposedGap + targetEmbed;
                    // 安全上限：确保平卧石板至少露出9厘米石厚，立碑至少保留52%碑身高度在地面以上
                    float curTopWorldY = bCenter.y + stoneUpAxis.y * stoneHeight;
                    float minRemainAboveAvgGround = isHorizontalLedger ? 0.095f : Mathf.Max(0.56f, stoneHeight * 0.52f);
                    float maxSafeDrop = Mathf.Max(0f, (curTopWorldY - avgGroundY) - minRemainAboveAvgGround);
                    dropY = Mathf.Min(dropY, maxSafeDrop);

                    if (dropY > 0.004f)
                    {
                        Undo.RecordObject(ch, "贴合石像山道悬空墓碑LOD0底座至可见地面");
                        ch.position += new Vector3(0f, -dropY, 0f);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(ch);
                        EditorUtility.SetDirty(ch);
                        adjustedTombstones++;
                        if (dropY > maxDropApplied)
                        {
                            maxDropApplied = dropY;
                        }
                    }
                }
            }

            return $"LOD0可见地面贴合墓碑={adjustedTombstones}座（含贴坡平卧石板={slopeAlignedLedgers}块，最大下沉补齐={maxDropApplied:F3}m，伴生枯草碎石贴地={adjustedCompanionProps}处）";
        }

        /// <summary>对S形山道控制折线执行与路面生成一致的两轮Chaikin圆角平滑，使路心坐标与高程严格对齐实际路面网格。</summary>
        private static Vector3[] BuildChaikinSmoothedSCanyonPolyline()
        {
            var pts = new List<Vector3>(SCanyonPolyline);
            for (int iter = 0; iter < 2; iter++)
            {
                var next = new List<Vector3>(pts.Count * 2) { pts[0] };
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i];
                    Vector3 b = pts[i + 1];
                    next.Add(Vector3.Lerp(a, b, 0.25f));
                    next.Add(Vector3.Lerp(a, b, 0.75f));
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
            }
            return pts.ToArray();
        }

        /// <summary>将世界坐标投影到平滑后的S形石像山道中心折线上，返回最近路心点（含插值路高）、前进切线、左侧水平法线与带符号左偏移。</summary>
        private static void ProjectOntoPolylinePointsXZ(
            Vector3 worldPos,
            Vector3[] polyline,
            out Vector3 closestCenter,
            out Vector3 forwardXZ,
            out Vector3 leftNormalXZ,
            out float signedLeft)
        {
            float bestD2 = float.MaxValue;
            closestCenter = polyline[0];
            forwardXZ = Vector3.back;
            leftNormalXZ = Vector3.right;
            signedLeft = 0f;

            for (int i = 0; i < polyline.Length - 1; i++)
            {
                Vector3 a = polyline[i];
                Vector3 b = polyline[i + 1];
                float dx = b.x - a.x;
                float dz = b.z - a.z;
                float len2 = dx * dx + dz * dz + 1e-6f;
                float t = Mathf.Clamp01(((worldPos.x - a.x) * dx + (worldPos.z - a.z) * dz) / len2);
                Vector3 c = Vector3.Lerp(a, b, t);
                float vx = worldPos.x - c.x;
                float vz = worldPos.z - c.z;
                float d2 = vx * vx + vz * vz;
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    closestCenter = c;
                    float segLen = Mathf.Sqrt(dx * dx + dz * dz);
                    if (segLen > 1e-4f)
                    {
                        forwardXZ = new Vector3(dx / segLen, 0f, dz / segLen);
                        leftNormalXZ = new Vector3(-forwardXZ.z, 0f, forwardXZ.x);
                        signedLeft = vx * leftNormalXZ.x + vz * leftNormalXZ.z;
                    }
                }
            }
        }

        /// <summary>从山道路心向单侧水平发射三高度射线，测量不计Terrain与墓碑组自身的真实三维山壁距离。</summary>
        private static float MeasureSCanyonCliffWallDistance(
            Vector3 localCenter,
            Vector3 sideOut,
            MeshCollider roadFloorCol,
            Transform graveGroup)
        {
            float maxProbe = (sideOut.x > 0f && localCenter.z < -53.0f) ? 7.6f : 13.5f;
            float best = maxProbe;
            bool hitAny = false;
            float[] heights = { 0.55f, 1.35f, 2.25f };
            for (int h = 0; h < heights.Length; h++)
            {
                Vector3 origin = localCenter + Vector3.up * heights[h];
                RaycastHit[] hits = Physics.RaycastAll(origin, sideOut, maxProbe, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < hits.Length; k++)
                {
                    Collider col = hits[k].collider;
                    if (col == null || col is TerrainCollider || col == roadFloorCol || col.transform.IsChildOf(graveGroup))
                    {
                        continue;
                    }
                    if (hits[k].distance > 1.85f && hits[k].distance < best)
                    {
                        best = hits[k].distance;
                        hitAny = true;
                    }
                }
            }

            if (hitAny)
            {
                return best;
            }
            return localCenter.z < -52.5f && sideOut.x > 0f ? 3.25f : 6.8f;
        }

        /// <summary>在S形山道中央石板净宽走廊外侧、真实山壁内侧的平坦泥土路肩上搜索四角稳固落地且不与其他墓碑重叠的摆放点。</summary>
        private static bool TryFindValidSCanyonMudShoulderSpot(
            MeshCollider roadFloorCol,
            Transform graveGroup,
            Vector3[] smoothRoadPts,
            Vector3 origPos,
            Vector3 roadCenter,
            Vector3 roadFwd,
            Vector3 roadLeft,
            float primarySide,
            float halfFootprint,
            List<Vector2> placedXZ,
            out Vector3 chosenXZ,
            out float chosenSide,
            out float minCornerGroundY)
        {
            const float minWalkClearHalfWidth = 2.22f;
            Vector3 primaryOut = roadLeft * primarySide;
            float origWallDist = MeasureSCanyonCliffWallDistance(roadCenter, primaryOut, roadFloorCol, graveGroup);
            float origMaxLat = origWallDist - halfFootprint - 0.14f;
            float origAbsLat = Mathf.Abs(signedDotXZ(origPos - roadCenter, roadLeft));

            if (!(primarySide > 0f && roadCenter.z < -54.5f)
                && origAbsLat >= minWalkClearHalfWidth
                && origAbsLat <= origMaxLat
                && IsFarEnoughFromPlacedGraves(origPos.x, origPos.z, placedXZ, 1.28f)
                && TryValidateSCanyonMudFootprint(roadFloorCol, origPos.x, origPos.z, roadCenter.y, halfFootprint, out float origMinY))
            {
                chosenXZ = new Vector3(origPos.x, origMinY, origPos.z);
                chosenSide = primarySide;
                minCornerGroundY = origMinY;
                return true;
            }

            float[] alongOffsets = { 0f, -0.65f, 0.65f, -1.30f, 1.30f, -1.95f, 1.95f };
            float[] sideChoices = { primarySide, -primarySide };

            for (int sIdx = 0; sIdx < sideChoices.Length; sIdx++)
            {
                float side = sideChoices[sIdx];
                if (side > 0f && roadCenter.z < -54.5f)
                {
                    continue;
                }

                for (int aIdx = 0; aIdx < alongOffsets.Length; aIdx++)
                {
                    Vector3 probePos = roadCenter + roadFwd * alongOffsets[aIdx];
                    ProjectOntoPolylinePointsXZ(probePos, smoothRoadPts, out Vector3 localCenter, out _, out Vector3 localLeft, out _);
                    if (side > 0f && localCenter.z < -54.5f)
                    {
                        continue;
                    }

                    Vector3 sideOut = localLeft * side;
                    float wallDist = MeasureSCanyonCliffWallDistance(localCenter, sideOut, roadFloorCol, graveGroup);
                    float maxLat = Mathf.Min(5.40f, wallDist - halfFootprint - 0.14f);
                    if (maxLat < minWalkClearHalfWidth)
                    {
                        continue;
                    }

                    // 优先贴近山脚凹窝外侧摆放，让中央石板通道显得更加宽敞自然。
                    for (float lat = maxLat; lat >= minWalkClearHalfWidth - 0.001f; lat -= 0.22f)
                    {
                        Vector3 cand = localCenter + sideOut * lat;
                        if (!IsFarEnoughFromPlacedGraves(cand.x, cand.z, placedXZ, 1.28f))
                        {
                            continue;
                        }

                        if (TryValidateSCanyonMudFootprint(roadFloorCol, cand.x, cand.z, localCenter.y, halfFootprint, out float candMinY))
                        {
                            chosenXZ = new Vector3(cand.x, candMinY, cand.z);
                            chosenSide = side;
                            minCornerGroundY = candMinY;
                            return true;
                        }
                    }
                }
            }

            chosenXZ = origPos;
            chosenSide = primarySide;
            minCornerGroundY = roadCenter.y;
            return false;
        }

        /// <summary>计算水平平面位移向量在指定水平单位轴上的投影长度。</summary>
        private static float signedDotXZ(Vector3 delta, Vector3 axisXZ)
        {
            return delta.x * axisXZ.x + delta.z * axisXZ.z;
        }

        /// <summary>检查候选平面坐标与已落地墓碑之间的水平间距是否不小于最小防重叠阈值。</summary>
        private static bool IsFarEnoughFromPlacedGraves(float x, float z, List<Vector2> placedXZ, float minSpacing)
        {
            Vector2 p = new Vector2(x, z);
            float minSq = minSpacing * minSpacing;
            for (int i = 0; i < placedXZ.Count; i++)
            {
                if ((placedXZ[i] - p).sqrMagnitude < minSq)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>使用路面专用MeshCollider检验墓碑底面中心与四角均落在平缓泥土路肩上。</summary>
        private static bool TryValidateSCanyonMudFootprint(
            MeshCollider roadFloorCol,
            float cx,
            float cz,
            float roadCenterY,
            float halfFootprint,
            out float minCornerGroundY)
        {
            minCornerGroundY = roadCenterY;
            Ray centerRay = new Ray(new Vector3(cx, roadCenterY + 2.2f, cz), Vector3.down);
            if (!roadFloorCol.Raycast(centerRay, out RaycastHit centerHit, 4.5f))
            {
                return false;
            }

            if (centerHit.normal.y < 0.78f || Mathf.Abs(centerHit.point.y - roadCenterY) > 0.34f)
            {
                return false;
            }

            minCornerGroundY = centerHit.point.y;
            float r = Mathf.Max(0.16f, halfFootprint * 0.80f);
            for (int dx = -1; dx <= 1; dx += 2)
            {
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    Ray cornerRay = new Ray(new Vector3(cx + dx * r, roadCenterY + 2.2f, cz + dz * r), Vector3.down);
                    if (!roadFloorCol.Raycast(cornerRay, out RaycastHit cornerHit, 4.5f))
                    {
                        return false;
                    }

                    if (cornerHit.normal.y < 0.70f || Mathf.Abs(cornerHit.point.y - centerHit.point.y) > 0.24f)
                    {
                        return false;
                    }

                    if (cornerHit.point.y < minCornerGroundY)
                    {
                        minCornerGroundY = cornerHit.point.y;
                    }
                }
            }

            return true;
        }

        /// <summary>在动画状态机及其子状态机中按名称递归查找目标状态。</summary>
        private static UnityEditor.Animations.AnimatorState FindAnimatorStateRecursive(UnityEditor.Animations.AnimatorStateMachine sm, string targetName)
        {
            if (sm == null) return null;
            foreach (UnityEditor.Animations.ChildAnimatorState cs in sm.states)
            {
                if (cs.state != null && cs.state.name == targetName)
                    return cs.state;
            }
            foreach (UnityEditor.Animations.ChildAnimatorStateMachine sub in sm.stateMachines)
            {
                UnityEditor.Animations.AnimatorState found = FindAnimatorStateRecursive(sub.stateMachine, targetName);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>在当前已打开的灰烬墓地场景中同步圣堂骑士亚斯特拉罕称号、处决触发范围、首领韧性以及玩家奔跑精力与处决Timeline绑定。</summary>
        private static int ApplyBossPoiseAndHyperArmorOverrides(Scene scene)
        {
            int count = 0;
            int casterLayer = LayerMask.NameToLayer("Caster");
            const string bossTitle = "圣堂骑士亚斯特拉罕";
            const string timelineDir = "Assets/Art/Timelines/";

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (GreatswordCombatBrain bossBrain in root.GetComponentsInChildren<GreatswordCombatBrain>(true))
                {
                    if (bossBrain == null)
                    {
                        continue;
                    }

                    GameObject bossGo = bossBrain.gameObject;
                    Undo.RecordObject(bossGo, "更新北方主教堂首领名称");
                    bossGo.name = "GreatswordBoss_" + bossTitle;

                    BossHealthBarUI barUi = bossBrain.GetComponent<BossHealthBarUI>();
                    if (barUi != null)
                    {
                        Undo.RecordObject(barUi, "更新首领血条称号");
                        barUi.bossDisplayName = bossTitle;
                        EditorUtility.SetDirty(barUi);
                    }

                    var brainSo = new SerializedObject(bossBrain);
                    SerializedProperty strafeProp = brainSo.FindProperty("strafeChance");
                    if (strafeProp != null)
                    {
                        strafeProp.floatValue = 0.30f;
                    }
                    brainSo.ApplyModifiedProperties();
                    EditorUtility.SetDirty(bossBrain);

                    GreatswordEnemyController swordCtrl = bossBrain.GetComponent<GreatswordEnemyController>();
                    if (swordCtrl != null)
                    {
                        var ctrlSo = new SerializedObject(swordCtrl);
                        SerializedProperty poiseProp = ctrlSo.FindProperty("poiseLimit");
                        if (poiseProp != null)
                        {
                            poiseProp.floatValue = 680f;
                        }
                        ctrlSo.ApplyModifiedProperties();
                        swordCtrl.MoveSpeed = 1.6f;
                        swordCtrl.RunSpeedMultiplier = 3.035f;
                        EditorUtility.SetDirty(swordCtrl);
                    }

                    foreach (EventCasterManager caster in bossBrain.GetComponentsInChildren<EventCasterManager>(true))
                    {
                        if (caster != null && caster.EventName == "StabFront")
                        {
                            if (casterLayer >= 0 && caster.gameObject.layer != casterLayer)
                            {
                                Undo.RecordObject(caster.gameObject, "恢复首领处决触发层");
                                caster.gameObject.layer = casterLayer;
                            }
                            SphereCollider sphere = caster.GetComponent<SphereCollider>();
                            if (sphere != null && sphere.radius < 2.6f)
                            {
                                Undo.RecordObject(sphere, "扩大首领跪地正面处决触发半径");
                                sphere.radius = 2.6f;
                                sphere.isTrigger = true;
                                EditorUtility.SetDirty(sphere);
                            }
                        }
                    }

                    count++;
                }

                foreach (GolemEnemyController golemCtrl in root.GetComponentsInChildren<GolemEnemyController>(true))
                {
                    if (golemCtrl == null)
                    {
                        continue;
                    }

                    var golemSo = new SerializedObject(golemCtrl);
                    SerializedProperty poiseProp = golemSo.FindProperty("poiseLimit");
                    if (poiseProp != null)
                    {
                        poiseProp.floatValue = 420f;
                    }
                    golemSo.ApplyModifiedProperties();
                    EditorUtility.SetDirty(golemCtrl);
                    count++;
                }

                foreach (PlayerController playerCtrl in root.GetComponentsInChildren<PlayerController>(true))
                {
                    if (playerCtrl == null || !playerCtrl.CompareTag("Player"))
                    {
                        continue;
                    }

                    Undo.RecordObject(playerCtrl, "下调玩家跑路精力消耗");
                    playerCtrl.sprintStaminaPerSecond = 4.0f;
                    playerCtrl.MoveSpeed = 2.85f;
                    playerCtrl.RunSpeedMultiplier = 5.40f / 2.85f;
                    EditorUtility.SetDirty(playerCtrl);

                    DirectorManager director = playerCtrl.GetComponent<DirectorManager>();
                    if (director != null)
                    {
                        Undo.RecordObject(director, "补全玩家正面处决Timeline引用");
                        if (director.StabFront == null)
                            director.StabFront = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineDir + "StabTimeline.playable");
                        if (director.StabBack == null)
                            director.StabBack = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineDir + "BackstabTimeline.playable");
                        if (director.StabRiposte == null)
                            director.StabRiposte = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineDir + "RiposteTimeline.playable");
                        if (director.StabBackLeft == null)
                            director.StabBackLeft = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineDir + "BackstabLeftTimeline.playable");
                        if (director.StabRiposteLeft == null)
                            director.StabRiposteLeft = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineDir + "RiposteLeftTimeline.playable");
                        EditorUtility.SetDirty(director);
                    }
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 在不改动现有地形与任何墓碑的前提下，补齐从北方主教堂走出来时可见的山巅前庭右前侧与半圆下沉观景台交界1.2米高差挡墙、底坪封边基岩裙边及东南深渊绝壁。
        /// </summary>
        private static void EnsureSummitForecourtRimAndLookoutThickness(Scene scene)
        {
            const string patchGroupName = "区域C1山巅前庭边缘基岩封底与绝壁补齐组";
            Transform parentRoot = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                if (root.name == "山体巨岩与悬崖峭壁组")
                {
                    parentRoot = root.transform;
                    break;
                }
                if (root.name == "区域C1北方山巅前庭与主教堂组")
                {
                    parentRoot = root.transform;
                }
            }

            if (parentRoot != null)
            {
                Transform oldPatch = parentRoot.Find(patchGroupName);
                if (oldPatch != null)
                {
                    Undo.DestroyObjectImmediate(oldPatch.gameObject);
                }
            }

            var patchGo = new GameObject(patchGroupName);
            if (parentRoot != null)
                patchGo.transform.SetParent(parentRoot, false);
            else
                SceneManager.MoveGameObjectToScene(patchGo, scene);
            Undo.RegisterCreatedObjectUndo(patchGo, "补齐山巅前庭与观景台交界基岩厚度");

            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);

            // 1. 补齐半圆下沉1.2米观景台两侧高差挡土侧翼墙与前庭锯齿切口底封石环（消除从教堂出门左前方看到的单层地面悬空漏天缝隙）
            BuildSummitLookoutRetainingCollarMesh(patchGo.transform, promOrig, uAx, vAx);

            // 2. 补齐前庭东侧与东南侧（u=0.8..66）悬挑铺装底坪下方的厚实暗板岩基岩裙座（填实Terrain内收2.45米留下的悬空单层边沿）
            BuildSummitForecourtOuterBedrockSkirtMesh(patchGo.transform, promOrig, uAx, vAx);

            // 3. 补齐原东侧绝壁未覆盖的 u=-1.0..43.0 前庭东南临渊三层雕刻深渊峭壁（直达Y=-64m，与既有u=40.5..154东侧绝壁无缝衔接）
            var forecourtEastBrinkPts = new Vector3[22];
            for (int k = 0; k < forecourtEastBrinkPts.Length; k++)
            {
                float u = Mathf.Lerp(-1.0f, 43.0f, k / (float)(forecourtEastBrinkPts.Length - 1));
                EvaluateSummitPromontoryHalfWidths(u, out _, out float rightV);
                Vector3 p = promOrig + u * uAx + (rightV - 0.30f) * vAx;
                p.y = SummitPlateauY + 0.03f;
                forecourtEastBrinkPts[k] = p;
            }
            BuildSculptedAbyssDropCliffRim(
                patchGo.transform,
                "CoA_Cliff_SummitForecourtSouthEastAbyss",
                forecourtEastBrinkPts,
                vAx,
                stepMeters: 5.4f,
                topClearanceBelowBrink: 0.04f,
                dropDepth: 65.0f,
                seed: 9619);

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0)
            {
                foreach (Transform tr in patchGo.GetComponentsInChildren<Transform>(true))
                {
                    if (tr != null)
                        tr.gameObject.layer = groundLayer;
                }
            }
        }

        /// <summary>生成半圆下沉观景台（u=48.5, v=14.6）两侧1.2米高差石砌挡土翼墙与弧形锯齿切口封底石环网格。</summary>
        private static void BuildSummitLookoutRetainingCollarMesh(Transform parent, Vector3 promOrig, Vector3 uAx, Vector3 vAx)
        {
            Mesh mesh = RebuildSummitLookoutRetainingCollarMeshAsset(promOrig, uAx, vAx);

            var go = new GameObject("山巅观景台高差石砌挡土翼墙与切口封底环");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateDarkCreviceMortarMaterial(),
                GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false)
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>生成或原地刷新半圆下沉观景台两侧挡土翼墙与切口封底环网格资产，翼墙顶面改用与前庭地面一致的三维倒角深炭灰湿石板拼砌及米制UV。</summary>
        internal static Mesh RebuildSummitLookoutRetainingCollarMeshAsset(Vector3 promOrig, Vector3 uAx, Vector3 vAx)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitLookoutRetainingCollar";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisDark = new List<int>();
            var trisStone = new List<int>();

            Vector3 centerXZ = promOrig + 48.5f * uAx + 14.6f * vAx;
            Vector3 localX = -uAx;
            Vector3 localZ = vAx;
            const float uvScale = 0.34f;
            float topApronY = SummitPlateauY - 0.015f;
            float deepBottomY = SummitPlateauY - 5.40f;

            Vector3 PolarPoint(float angleDeg, float radius, float worldY)
            {
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 p = centerXZ + (Mathf.Sin(rad) * radius) * localX + (Mathf.Cos(rad) * radius) * localZ;
                p.y = worldY;
                return p;
            }

            Vector3 ClampedPolarPoint(float angleDeg, float radius, float worldY)
            {
                float rad = angleDeg * Mathf.Deg2Rad;
                float u = 48.5f - Mathf.Sin(rad) * radius;
                float v = 14.6f + Mathf.Cos(rad) * radius;
                EvaluateSummitPromontoryHalfWidths(u, out _, out float rightBrinkV);
                v = Mathf.Min(v, rightBrinkV - 0.34f);
                Vector3 p = promOrig + u * uAx + v * vAx;
                p.y = worldY;
                return p;
            }

            // (a) 沿 74°..286° 铺设封底暗石环（R=7.04..9.05m），封死前庭边缘切口缝隙并全部使用朝外校准法线与米制UV
            const int collarSegs = 32;
            for (int i = 0; i < collarSegs; i++)
            {
                float a0 = Mathf.Lerp(74f, 286f, i / (float)collarSegs);
                float a1 = Mathf.Lerp(74f, 286f, (i + 1) / (float)collarSegs);
                float aMid = (a0 + a1) * 0.5f;

                Vector3 in0 = ClampedPolarPoint(a0, 7.04f, topApronY);
                Vector3 in1 = ClampedPolarPoint(a1, 7.04f, topApronY);
                Vector3 out0 = ClampedPolarPoint(a0, 9.05f, topApronY);
                Vector3 out1 = ClampedPolarPoint(a1, 9.05f, topApronY);
                Vector3 radialOut = ((out0 + out1) * 0.5f - centerXZ);
                radialOut.y = 0f;
                if (radialOut.sqrMagnitude < 1e-4f) radialOut = localZ;

                AppendQuadOutward(verts, norms, uvs, trisDark,
                    in0, out0, out1, in1,
                    new Vector2(in0.x, in0.z) * uvScale, new Vector2(out0.x, out0.z) * uvScale,
                    new Vector2(out1.x, out1.z) * uvScale, new Vector2(in1.x, in1.z) * uvScale,
                    Vector3.up);

                Vector3 outBot0 = new Vector3(out0.x, deepBottomY, out0.z);
                Vector3 outBot1 = new Vector3(out1.x, deepBottomY, out1.z);
                float arcOutW = Vector3.Distance(out0, out1) * uvScale;
                float dropH = (topApronY - deepBottomY) * uvScale;
                AppendQuadOutward(verts, norms, uvs, trisDark,
                    outBot0, outBot1, out1, out0,
                    new Vector2(i * arcOutW, 0f), new Vector2((i + 1) * arcOutW, 0f),
                    new Vector2((i + 1) * arcOutW, dropH), new Vector2(i * arcOutW, dropH),
                    radialOut);

                float innerBotY = (aMid > 106f && aMid < 254f) ? (SummitPlateauY - 0.34f) : deepBottomY;
                Vector3 inBot0 = new Vector3(in0.x, innerBotY, in0.z);
                Vector3 inBot1 = new Vector3(in1.x, innerBotY, in1.z);
                float arcInW = Vector3.Distance(in0, in1) * uvScale;
                float inH = (topApronY - innerBotY) * uvScale;
                AppendQuadOutward(verts, norms, uvs, trisStone,
                    inBot1, inBot0, in0, in1,
                    new Vector2((i + 1) * arcInW, 0f), new Vector2(i * arcInW, 0f),
                    new Vector2(i * arcInW, inH), new Vector2((i + 1) * arcInW, inH),
                    -radialOut);
            }

            // (b) 观景台弧形石阶南北两侧（76°..106° 与 254°..284°，R=3.36..7.36m）挡土翼墙：
            // 底层铺暗灰砂浆底衬（Submesh 0），顶面砌3圈×6格三维倒角深炭灰湿石板（Submesh 1），立面改为等比米制UV的分层块石墙面
            (float angStart, float angEnd, int seedBase)[] cheekSectors =
            {
                (76f, 106f, 29100),
                (254f, 284f, 29400)
            };
            foreach (var sec in cheekSectors)
            {
                const int angSegs = 6;
                const int radRings = 3;
                const float rInner = 3.36f;
                const float rOuter = 7.36f;
                float mortarTopY = SummitPlateauY - 0.004f;
                float slabTopY = SummitPlateauY + 0.024f;
                float upperCourseBotY = SummitPlateauY - 1.48f;

                for (int s = 0; s < angSegs; s++)
                {
                    float a0 = Mathf.Lerp(sec.angStart, sec.angEnd, s / (float)angSegs);
                    float a1 = Mathf.Lerp(sec.angStart, sec.angEnd, (s + 1) / (float)angSegs);
                    Vector3 ti0 = PolarPoint(a0, rInner, mortarTopY);
                    Vector3 ti1 = PolarPoint(a1, rInner, mortarTopY);
                    Vector3 to0 = ClampedPolarPoint(a0, rOuter, mortarTopY);
                    Vector3 to1 = ClampedPolarPoint(a1, rOuter, mortarTopY);

                    Vector3 radialDir = ((to0 + to1) * 0.5f - (ti0 + ti1) * 0.5f);
                    radialDir.y = 0f;
                    if (radialDir.sqrMagnitude < 1e-4f) radialDir = localZ;
                    radialDir.Normalize();

                    // 翼墙顶面暗色灰缝底衬
                    AppendQuadOutward(verts, norms, uvs, trisDark,
                        ti0, to0, to1, ti1,
                        new Vector2(ti0.x, ti0.z) * uvScale, new Vector2(to0.x, to0.z) * uvScale,
                        new Vector2(to1.x, to1.z) * uvScale, new Vector2(ti1.x, ti1.z) * uvScale,
                        Vector3.up);

                    // 翼墙顶面3圈径向错缝三维倒角压顶湿石板（与前庭广场石板尺度、缝宽、材质完全一致）
                    for (int r = 0; r < radRings; r++)
                    {
                        int slabSeed = sec.seedBase + s * 17 + r * 31;
                        float rf0 = r / (float)radRings;
                        float rf1 = (r + 1) / (float)radRings;
                        float rr0 = Mathf.Lerp(rInner - 0.02f, rOuter + 0.01f, rf0);
                        float rr1 = Mathf.Lerp(rInner - 0.02f, rOuter + 0.01f, rf1);

                        Vector3 c0 = ClampedPolarPoint(a0 + 0.32f, rr0 + 0.018f, slabTopY);
                        Vector3 c1 = ClampedPolarPoint(a0 + 0.32f, rr1 - 0.018f, slabTopY);
                        Vector3 c2 = ClampedPolarPoint(a1 - 0.32f, rr1 - 0.018f, slabTopY);
                        Vector3 c3 = ClampedPolarPoint(a1 - 0.32f, rr0 + 0.018f, slabTopY);
                        float hJit = (StrataHash01(slabSeed + 5) - 0.5f) * 0.010f;
                        AppendBeveledQuadSlab(verts, norms, uvs, trisStone, c0, c1, c2, c3, mortarTopY - 0.04f, slabTopY + hJit, 0.022f, slabSeed, uvScale);
                    }

                    // 翼墙内弧端面（R=3.36m，朝向圆心观景台）与外弧临渊面（R=7.36m，朝向外渊）使用真实米制等比UV
                    Vector3 bi0 = new Vector3(ti0.x, deepBottomY, ti0.z);
                    Vector3 bi1 = new Vector3(ti1.x, deepBottomY, ti1.z);
                    Vector3 bo0 = new Vector3(to0.x, deepBottomY, to0.z);
                    Vector3 bo1 = new Vector3(to1.x, deepBottomY, to1.z);

                    float inArcSpan = Vector3.Distance(ti0, ti1) * uvScale;
                    float outArcSpan = Vector3.Distance(to0, to1) * uvScale;
                    float wallH = (mortarTopY - deepBottomY) * uvScale;
                    Vector2 uvShiftIn = new Vector2(StrataHash01(sec.seedBase + s * 7) * 0.6f, 0f);
                    Vector2 uvShiftOut = new Vector2(StrataHash01(sec.seedBase + s * 11 + 3) * 0.6f, 0f);

                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        bi1, bi0, ti0, ti1,
                        uvShiftIn + new Vector2(inArcSpan, 0f), uvShiftIn,
                        uvShiftIn + new Vector2(0f, wallH), uvShiftIn + new Vector2(inArcSpan, wallH),
                        -radialDir);
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        bo0, bo1, to1, to0,
                        uvShiftOut, uvShiftOut + new Vector2(outArcSpan, 0f),
                        uvShiftOut + new Vector2(outArcSpan, wallH), uvShiftOut + new Vector2(0f, wallH),
                        radialDir);
                }

                // 翼墙两侧径向立面：上方1.5m可见高差区砌筑4层错缝立体凸面块石，下方深埋基座实心封死
                float[] sideAngles = { sec.angStart, sec.angEnd };
                for (int sa = 0; sa < sideAngles.Length; sa++)
                {
                    float ang = sideAngles[sa];
                    Vector3 pInTop = PolarPoint(ang, rInner, mortarTopY);
                    Vector3 pOutTop = ClampedPolarPoint(ang, rOuter, mortarTopY);
                    Vector3 pInMid = new Vector3(pInTop.x, upperCourseBotY, pInTop.z);
                    Vector3 pOutMid = new Vector3(pOutTop.x, upperCourseBotY, pOutTop.z);
                    Vector3 pInBot = new Vector3(pInTop.x, deepBottomY, pInTop.z);
                    Vector3 pOutBot = new Vector3(pOutTop.x, deepBottomY, pOutTop.z);

                    // 计算径向侧面严格朝外的切向法线（sa==0面向减角侧，sa==1面向增角侧）
                    float probeAng = ang + (sa == 0 ? -2.0f : 2.0f);
                    Vector3 sideOutDir = PolarPoint(probeAng, (rInner + rOuter) * 0.5f, mortarTopY)
                                       - PolarPoint(ang, (rInner + rOuter) * 0.5f, mortarTopY);
                    sideOutDir.y = 0f;
                    if (sideOutDir.sqrMagnitude < 1e-5f) sideOutDir = (sa == 0) ? -localX : localX;
                    sideOutDir.Normalize();

                    float wallSpan = Vector3.Distance(pInTop, pOutTop);
                    // 暗灰缝背衬立面（从顶到底完整封闭，绝不漏光）
                    AppendQuadOutward(verts, norms, uvs, trisDark,
                        pInBot, pOutBot, pOutTop, pInTop,
                        Vector2.zero, new Vector2(wallSpan * uvScale, 0f),
                        new Vector2(wallSpan * uvScale, (mortarTopY - deepBottomY) * uvScale), new Vector2(0f, (mortarTopY - deepBottomY) * uvScale),
                        sideOutDir);

                    // 上部可见1.48m高差立面排布4层错缝立体块石（与顶面压顶湿石板同材质、米制等比UV）
                    const int courses = 4;
                    float courseH = (mortarTopY - upperCourseBotY) / courses;
                    Vector3 spanDir = (pOutTop - pInTop).normalized;
                    Quaternion blockRot = Quaternion.LookRotation(spanDir, Vector3.up);
                    for (int c = 0; c < courses; c++)
                    {
                        int blocksInRow = (c % 2 == 0) ? 5 : 4;
                        float yCenter = upperCourseBotY + (c + 0.5f) * courseH;
                        for (int b = 0; b < blocksInRow; b++)
                        {
                            int bSeed = sec.seedBase + sa * 211 + c * 43 + b * 19;
                            float f0 = b / (float)blocksInRow;
                            float f1 = (b + 1) / (float)blocksInRow;
                            float d0 = f0 * wallSpan + 0.014f;
                            float d1 = f1 * wallSpan - 0.014f;
                            if (d1 <= d0 + 0.08f) continue;

                            Vector3 blkCenter = new Vector3(pInTop.x, yCenter, pInTop.z)
                                              + spanDir * ((d0 + d1) * 0.5f)
                                              + sideOutDir * (0.014f + (StrataHash01(bSeed) - 0.5f) * 0.010f);
                            Vector2 uvOff = new Vector2(StrataHash01(bSeed + 3) * 0.75f, StrataHash01(bSeed + 7) * 0.75f);
                            AppendOrientedStoneBox(
                                verts, norms, uvs, trisStone,
                                blkCenter,
                                blockRot,
                                new Vector3(0.06f, courseH - 0.020f, d1 - d0),
                                uvScale,
                                uvOff);
                        }
                    }

                    // 下部基座立面整块暗板岩包覆
                    AppendQuadOutward(verts, norms, uvs, trisStone,
                        pInBot, pOutBot, pOutMid, pInMid,
                        Vector2.zero, new Vector2(wallSpan * uvScale, 0f),
                        new Vector2(wallSpan * uvScale, (upperCourseBotY - deepBottomY) * uvScale), new Vector2(0f, (upperCourseBotY - deepBottomY) * uvScale),
                        sideOutDir);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisDark, 0);
            mesh.SetTriangles(trisStone, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>生成山巅前庭东侧与东南侧悬挑铺装底坪下方的实心层理暗板岩基岩裙座网格，消除底坪外缘单层薄片感。</summary>
        private static void BuildSummitForecourtOuterBedrockSkirtMesh(Transform parent, Vector3 promOrig, Vector3 uAx, Vector3 vAx)
        {
            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_SummitForecourtOuterRimSkirt";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int segCount = 68;
            float topY = SummitPlateauY - 0.016f;
            float botY = SummitPlateauY - 7.80f;
            Vector2 lookoutCenterUV = new Vector2(48.5f, 14.6f);

            var outerTop = new Vector3[segCount + 1];
            var innerTop = new Vector3[segCount + 1];

            for (int i = 0; i <= segCount; i++)
            {
                float u = Mathf.Lerp(0.8f, 68.0f, i / (float)segCount);
                EvaluateSummitPromontoryHalfWidths(u, out _, out float rightBrinkV);
                float vOut = rightBrinkV - 0.36f;
                float vIn = rightBrinkV - 4.10f;

                // 经过半圆观景台（u=48.5, v=14.6, R=7.15）区段时向内退至观景台石鼓内侧，不穿入下沉观景台台面
                float du = Mathf.Abs(u - lookoutCenterUV.x);
                if (du < 7.25f)
                {
                    float chord = Mathf.Sqrt(Mathf.Max(0f, 7.25f * 7.25f - du * du));
                    float maxAllowedV = lookoutCenterUV.y - chord + 0.15f;
                    vOut = Mathf.Min(vOut, maxAllowedV);
                    vIn = Mathf.Min(vIn, vOut - 1.8f);
                }

                Vector3 pOut = promOrig + u * uAx + vOut * vAx;
                pOut.y = topY;
                Vector3 pIn = promOrig + u * uAx + vIn * vAx;
                pIn.y = topY;

                outerTop[i] = pOut;
                innerTop[i] = pIn;
            }

            for (int i = 0; i < segCount; i++)
            {
                Vector3 ot0 = outerTop[i];
                Vector3 ot1 = outerTop[i + 1];
                Vector3 it0 = innerTop[i];
                Vector3 it1 = innerTop[i + 1];

                Vector3 ob0 = new Vector3(ot0.x, botY, ot0.z);
                Vector3 ob1 = new Vector3(ot1.x, botY, ot1.z);
                Vector3 ib0 = new Vector3(it0.x, botY, it0.z);
                Vector3 ib1 = new Vector3(it1.x, botY, it1.z);

                float u0 = i * 0.28f;
                float u1 = (i + 1) * 0.28f;

                // 顶面承托板（紧贴铺装底坪下方4毫米，封死全部空隙）
                AppendSolidQuad(verts, norms, uvs, tris,
                    it0, ot0, ot1, it1,
                    new Vector2(0f, u0), new Vector2(0.9f, u0), new Vector2(0.9f, u1), new Vector2(0f, u1));
                // 外侧朝向东南深渊的实心层理立面
                AppendSolidQuad(verts, norms, uvs, tris,
                    ob0, ob1, ot1, ot0,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 1.95f), new Vector2(u0, 1.95f));
                // 内侧封闭背壁（确保从下沉观景台或任何低视角回望也绝无背面剔除透空）
                AppendSolidQuad(verts, norms, uvs, tris,
                    ib1, ib0, it0, it1,
                    new Vector2(u1, 0f), new Vector2(u0, 0f), new Vector2(u0, 1.95f), new Vector2(u1, 1.95f));
            }

            // 首尾端面封口（u=0.8m处避开C形路路面，仅封住vOut..vIn悬挑侧肩）
            AppendSolidQuad(verts, norms, uvs, tris,
                new Vector3(innerTop[0].x, botY, innerTop[0].z),
                new Vector3(outerTop[0].x, botY, outerTop[0].z),
                outerTop[0],
                innerTop[0],
                Vector2.zero, new Vector2(1f, 0f), new Vector2(1f, 1.95f), new Vector2(0f, 1.95f));
            AppendSolidQuad(verts, norms, uvs, tris,
                new Vector3(outerTop[segCount].x, botY, outerTop[segCount].z),
                new Vector3(innerTop[segCount].x, botY, innerTop[segCount].z),
                innerTop[segCount],
                outerTop[segCount],
                Vector2.zero, new Vector2(1f, 0f), new Vector2(1f, 1.95f), new Vector2(0f, 1.95f));

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("山巅前庭东南外缘实心层理基岩承托裙座");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GetOrCreateSculptedCliffModuleMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>对指定已打开的灰烬墓地场景执行平滑地面碰撞替换、楼梯斜坡对齐、石像接地与物理碰撞导航网格重烘焙，并保存场景与版本戳。</summary>
        private static void ApplyInPlaceSceneHotfixAndSave(Scene active)
        {
            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_GroundParticleHotfix.txt");
            int smoothMeshes = NormalizeSceneWalkabilityFogAndEnemyTargets(active);
            int updatedLayers = AssignGroundLayerToStaticEnvironmentColliders(active);
            Physics.SyncTransforms();
            SnapArenaBossesOntoSmoothedGround(active);
            int fixedParticles = FixExistingStormParticleCurveModesInScene(active);
            MigrateLegacySampleSceneSaveIfNeeded(forceToCemeterySpawn: false);
            Physics.SyncTransforms();
            RebuildSceneNavMesh(active);
            string auditSummary = AuditWalkabilityFogAndBossSetup(active);

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, GroundAndParticleHotfixStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地完成《灰烬墓地》v5热修补（平滑地面碰撞网格 {smoothMeshes} 处，更新静态碰撞体 {updatedLayers} 个，修正粒子曲线 {fixedParticles} 处） | {auditSummary}");
        }

        /// <summary>在编辑模式下对当前灰烬墓地场景执行高度雾参数、装饰地砖碰撞剔除、主要阶梯球形射线坡面法线以及北方主教堂首领配置核验。</summary>
        private static string AuditWalkabilityFogAndBossSetup(Scene scene)
        {
            int groundMask = LayerMask.GetMask("Ground");
            int activeTileColliders = 0;
            float fogGroundY = 999f;
            bool bossTargetBound = false;
            float bossEngageDist = -1f;
            float bossMaxHp = -1f;
            string bossResolvedName = "未找到";

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (HeightFogController hf in root.GetComponentsInChildren<HeightFogController>(true))
                {
                    if (hf != null)
                    {
                        fogGroundY = hf.groundY;
                    }
                }

                foreach (GreatswordCombatBrain brain in root.GetComponentsInChildren<GreatswordCombatBrain>(true))
                {
                    if (brain == null)
                    {
                        continue;
                    }
                    var so = new SerializedObject(brain);
                    bossTargetBound = so.FindProperty("target")?.objectReferenceValue != null;
                    bossEngageDist = so.FindProperty("engageDistance")?.floatValue ?? -1f;
                    StateManager sm = brain.GetComponent<StateManager>();
                    bossMaxHp = sm != null ? sm.MaxHP : -1f;
                    int sep = brain.gameObject.name.IndexOf('_');
                    bossResolvedName = (sep >= 0 && sep + 1 < brain.gameObject.name.Length)
                        ? brain.gameObject.name.Substring(sep + 1)
                        : brain.gameObject.name;
                }

                if (root.name != "PlayerHandle" && root.name != "关卡敌人与Boss配置" && root.GetComponent<Canvas>() == null)
                {
                    foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == null)
                        {
                            continue;
                        }
                        string n = tr.name;
                        if (n.StartsWith("prefab_tile") || n.StartsWith("tile_") || n.StartsWith("SM_Debris_") || n.StartsWith("SM_Brick_") || n.StartsWith("SM_Chunk_"))
                        {
                            foreach (Collider c in tr.GetComponents<Collider>())
                            {
                                if (c != null && c.enabled)
                                {
                                    activeTileColliders++;
                                }
                            }
                        }
                    }
                }
            }

            // 抽检关键阶梯中点上方的球形接地射线，验证命中平顺斜坡且法线Y>=0.82（无90度竖直踢脚面阻挡）
            Vector3[] stairMidProbes =
            {
                new Vector3(-81.60f, -2.50f, -0.50f), // 区块一34级地下墓室石阶
                new Vector3(-56.60f,  1.60f, -0.50f), // 西石台6级入谷宽石阶
                new Vector3(-52.65f,  0.20f, -12.36f),// 区域A2西侧14级直跑石阶
                new Vector3(-11.95f,  0.20f, -12.36f) // 区域A2东侧14级直跑石阶
            };
            int smoothStairHits = 0;
            for (int i = 0; i < stairMidProbes.Length; i++)
            {
                if (Physics.SphereCast(stairMidProbes[i], 0.42f, Vector3.down, out RaycastHit hit, 5.0f, groundMask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y >= 0.82f)
                {
                    smoothStairHits++;
                }
            }

            // 核验石像支线守卫的目标绑定、活动半径、脚下Ground层接地重叠及跨双石圈到场地入口的导航网格连通性
            bool golemTargetBound = false;
            float golemRadius = -1f;
            bool golemGrounded = false;
            bool golemDirectNav = false;
            bool golemCompletePath = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }
                foreach (GolemCombatBrain gb in root.GetComponentsInChildren<GolemCombatBrain>(true))
                {
                    if (gb == null)
                    {
                        continue;
                    }
                    var so = new SerializedObject(gb);
                    golemTargetBound = so.FindProperty("target")?.objectReferenceValue != null;
                    golemRadius = so.FindProperty("activityRadius")?.floatValue ?? -1f;

                    CapsuleCollider cap = gb.GetComponent<CapsuleCollider>();
                    OnGroundSensor sensor = gb.GetComponent<OnGroundSensor>();
                    if (cap != null && sensor != null)
                    {
                        float r = cap.radius - 0.05f;
                        Vector3 p1 = gb.transform.position + Vector3.up * (r - sensor.offset);
                        Vector3 p2 = gb.transform.position + Vector3.up * (cap.height - sensor.offset - r);
                        golemGrounded = Physics.OverlapCapsule(p1, p2, r, groundMask).Length > 0;
                    }

                    Vector3 golemPos = gb.transform.position;
                    Vector3 entranceTestPos = golemPos + gb.transform.forward * 7.2f;
                    if (Physics.Raycast(entranceTestPos + Vector3.up * 2.0f, Vector3.down, out RaycastHit entFloorHit, 4.0f, groundMask, QueryTriggerInteraction.Ignore))
                    {
                        entranceTestPos.y = entFloorHit.point.y;
                    }
                    if (NavMesh.SamplePosition(golemPos, out NavMeshHit navStart, 0.6f, NavMesh.AllAreas)
                        && NavMesh.SamplePosition(entranceTestPos, out NavMeshHit navEnd, 0.6f, NavMesh.AllAreas))
                    {
                        golemDirectNav = !NavMesh.Raycast(navStart.position, navEnd.position, out _, NavMesh.AllAreas);
                        var navPath = new NavMeshPath();
                        golemCompletePath = NavMesh.CalculatePath(navStart.position, navEnd.position, NavMesh.AllAreas, navPath)
                                         && navPath.status == NavMeshPathStatus.PathComplete;
                    }
                }
            }

            int navTriCount = NavMesh.CalculateTriangulation().indices.Length / 3;

            // 抽检中央谷地、石像跨圈场地与山巅广场水平推进0.25米步长的最大单步高度跳变，验证无砖缝台阶颠簸
            float maxFlatStepDeltaY = MeasureMaxHorizontalStepHeightDelta(
                groundMask,
                new Vector3(-42.0f, 1.2f, -0.50f),
                new Vector3(-26.0f, 1.2f, -0.50f),
                0.25f);
            float maxPlazaStepDeltaY = MeasureMaxHorizontalStepHeightDelta(
                groundMask,
                new Vector3(32.0f, SummitPlateauY + 1.2f, 84.0f),
                new Vector3(20.0f, SummitPlateauY + 1.2f, 93.0f),
                0.25f);

            return $"高度雾groundY={fogGroundY:F1}m, 导航三角面={navTriCount}, 残留装饰地砖碰撞={activeTileColliders}, 关键石阶坡面命中={smoothStairHits}/{stairMidProbes.Length}, 平地0.25m单步最大高差(谷地={maxFlatStepDeltaY * 1000f:F1}mm/山巅广场={maxPlazaStepDeltaY * 1000f:F1}mm), 石像[目标={golemTargetBound}/半径={golemRadius:F1}m/接地={golemGrounded}/跨石圈直通={golemDirectNav}/完整导航={golemCompletePath}], 首领[{bossResolvedName}]MaxHP={bossMaxHp:F0}/目标={bossTargetBound}/开战距离={bossEngageDist:F1}m";
        }

        /// <summary>沿水平线段以stepMeters间距连续向下发射玩家脚底同尺寸球形射线，测量相邻采样点之间的最大高度跳变（米）。</summary>
        private static float MeasureMaxHorizontalStepHeightDelta(int groundMask, Vector3 startProbe, Vector3 endProbe, float stepMeters)
        {
            float totalDist = Vector2.Distance(new Vector2(startProbe.x, startProbe.z), new Vector2(endProbe.x, endProbe.z));
            int steps = Mathf.Max(2, Mathf.RoundToInt(totalDist / Mathf.Max(0.05f, stepMeters)));
            float prevY = float.NaN;
            float maxDelta = 0f;

            for (int i = 0; i <= steps; i++)
            {
                Vector3 probe = Vector3.Lerp(startProbe, endProbe, i / (float)steps);
                if (Physics.SphereCast(probe, 0.42f, Vector3.down, out RaycastHit hit, 4.0f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    if (!float.IsNaN(prevY))
                    {
                        float dy = Mathf.Abs(hit.point.y - prevY);
                        if (dy > maxDelta)
                        {
                            maxDelta = dy;
                        }
                    }
                    prevY = hit.point.y;
                }
            }

            return maxDelta;
        }

        /// <summary>在平滑碰撞网格与Ground层就绪后，将石像支线守卫脚底精确贴合至场地平滑碰撞地面，保证首帧OnGroundSensor稳定接地。</summary>
        private static void SnapArenaBossesOntoSmoothedGround(Scene scene)
        {
            int groundMask = LayerMask.GetMask("Ground");
            if (groundMask == 0)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                foreach (GolemCombatBrain golemBrain in root.GetComponentsInChildren<GolemCombatBrain>(true))
                {
                    if (golemBrain == null)
                    {
                        continue;
                    }

                    Vector3 origin = golemBrain.transform.position + Vector3.up * 1.20f;
                    if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.0f, groundMask, QueryTriggerInteraction.Ignore))
                    {
                        Vector3 snapped = golemBrain.transform.position;
                        snapped.y = hit.point.y + 0.004f;
                        golemBrain.transform.position = snapped;
                        EditorUtility.SetDirty(golemBrain.transform);
                    }
                }
            }
        }

        /// <summary>统一修补灰烬墓地场景中的高度雾高度、散铺子级地砖凸出碰撞盒、全流程阶梯斜坡碰撞体、程序化三维石板平滑碰撞网格以及石像与大剑首领的玩家追踪配置。</summary>
        private static int NormalizeSceneWalkabilityFogAndEnemyTargets(Scene scene)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0)
            {
                groundLayer = 0;
            }

            ActorManager playerActor = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root != null && root.name == "PlayerHandle")
                {
                    playerActor = root.GetComponent<ActorManager>();
                    break;
                }
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                // 1. 将全局高度雾基准面压入悬崖下方深渊（Y=-34m），彻底清除主岛地表、地下墓室与教堂内的地面雾气。
                foreach (HeightFogController fogCtrl in root.GetComponentsInChildren<HeightFogController>(true))
                {
                    if (fogCtrl == null)
                    {
                        continue;
                    }
                    fogCtrl.enableFog = true;
                    fogCtrl.baseDensity = 0.018f;
                    fogCtrl.falloff = 4.0f;
                    fogCtrl.groundY = -34.0f;
                    fogCtrl.sunScatteringStrength = 0.05f;
                    EditorUtility.SetDirty(fogCtrl);
                }

                // 2. 为石像支线守卫与北方主教堂灰烬审判者首领绑定玩家ActorManager与开战感知距离，确保首领战AI与底部首领血条正常触发。
                if (playerActor != null)
                {
                    foreach (GreatswordCombatBrain bossBrain in root.GetComponentsInChildren<GreatswordCombatBrain>(true))
                    {
                        if (bossBrain == null)
                        {
                            continue;
                        }
                        var so = new SerializedObject(bossBrain);
                        SerializedProperty targetProp = so.FindProperty("target");
                        SerializedProperty engageProp = so.FindProperty("engageDistance");
                        SerializedProperty strafeProp = so.FindProperty("strafeChance");
                        if (targetProp != null)
                        {
                            targetProp.objectReferenceValue = playerActor;
                        }
                        if (engageProp != null)
                        {
                            engageProp.floatValue = 34.0f;
                        }
                        if (strafeProp != null)
                        {
                            strafeProp.floatValue = 0.30f;
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(bossBrain);

                        GreatswordEnemyController swordCtrl = bossBrain.GetComponent<GreatswordEnemyController>();
                        if (swordCtrl != null)
                        {
                            var ctrlSo = new SerializedObject(swordCtrl);
                            SerializedProperty poiseProp = ctrlSo.FindProperty("poiseLimit");
                            if (poiseProp != null)
                            {
                                poiseProp.floatValue = 680f;
                            }
                            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(swordCtrl);
                        }
                    }

                    foreach (GolemCombatBrain golemBrain in root.GetComponentsInChildren<GolemCombatBrain>(true))
                    {
                        if (golemBrain == null)
                        {
                            continue;
                        }
                        var so = new SerializedObject(golemBrain);
                        SerializedProperty targetProp = so.FindProperty("target");
                        SerializedProperty radiusProp = so.FindProperty("activityRadius");
                        if (targetProp != null)
                        {
                            targetProp.objectReferenceValue = playerActor;
                        }
                        if (radiusProp != null && radiusProp.floatValue < 15.5f)
                        {
                            radiusProp.floatValue = 16.0f;
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(golemBrain);

                        GolemEnemyController golemCtrl = golemBrain.GetComponent<GolemEnemyController>();
                        if (golemCtrl != null)
                        {
                            var ctrlSo = new SerializedObject(golemCtrl);
                            SerializedProperty poiseProp = ctrlSo.FindProperty("poiseLimit");
                            if (poiseProp != null)
                            {
                                poiseProp.floatValue = 420f;
                            }
                            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(golemCtrl);
                        }
                    }
                }

                // 3. 禁用散铺装饰地砖（prefab_tile_set_*）与地面细碎残石（SM_Debris / SM_Brick / SM_Chunk / SM_Puddle）自带的凸出碰撞盒，根除卡脚与落差触发下落动作。
                if (root.name != "PlayerHandle" && root.name != "关卡敌人与Boss配置" && root.GetComponent<Canvas>() == null)
                {
                    foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == null)
                        {
                            continue;
                        }

                        string n = tr.name;
                        if (n == "西平台下谷宽石阶")
                        {
                            // 该预制体石阶与区块二西石台6级一体宽石阶完全重叠，停用避免双重台阶棱边阻挡玩家。
                            if (tr.gameObject.activeSelf)
                            {
                                tr.gameObject.SetActive(false);
                                EditorUtility.SetDirty(tr.gameObject);
                            }
                            continue;
                        }

                        bool isDecorativeTileOrRubble = n.StartsWith("prefab_tile")
                                                     || n.StartsWith("tile_")
                                                     || n.StartsWith("SM_Debris_")
                                                     || n.StartsWith("SM_Brick_")
                                                     || n.StartsWith("SM_Chunk_")
                                                     || n.StartsWith("SM_Puddle");
                        if (isDecorativeTileOrRubble)
                        {
                            foreach (Collider c in tr.GetComponentsInChildren<Collider>(true))
                            {
                                if (c != null && c.enabled)
                                {
                                    c.enabled = false;
                                    EditorUtility.SetDirty(c);
                                }
                            }
                        }
                        else if (n == "C形悬崖路入口唯一三级矮石阶" || n == "山巅圆广场入口过渡矮石阶")
                        {
                            WrapPrefabStairsWithSmoothRamp(tr, groundLayer);
                        }
                    }
                }
            }

            // 4. 逐一校准并补齐六大区块全部阶梯的齐踏步鼻端平顺行走斜坡碰撞体与地面平顺承重板。
            ConfigureAllStaircaseRampsAndSmoothDecks(scene, groundLayer);

            // 5. 为九类程序化三维雕凿石板地面与山道挂载齐平石板顶面的连续平滑物理碰撞网格（视觉MeshFilter完全保留原貌）。
            return ApplySmoothWalkableCollisionMeshes(scene);
        }

        /// <summary>在指定父节点局部空间下创建或更新顶面高出全部踏步鼻端连线proudOffset米的平顺斜坡BoxCollider。</summary>
        private static BoxCollider CreateOrUpdateFlushRampBox(
            Transform parent,
            string childName,
            Vector3 bottomFloorLocal,
            Vector3 topNosingLocal,
            float width,
            int groundLayer,
            float proudOffset = 0.024f,
            float thickness = 0.18f)
        {
            Vector3 chord = topNosingLocal - bottomFloorLocal;
            float diagLen = chord.magnitude;
            if (parent == null || diagLen < 0.05f)
            {
                return null;
            }

            Vector3 forwardSlope = chord / diagLen;
            Vector3 rightHoriz = Vector3.Cross(Vector3.up, forwardSlope);
            if (rightHoriz.sqrMagnitude < 0.0001f)
            {
                rightHoriz = Vector3.right;
            }
            rightHoriz.Normalize();
            Vector3 normalUp = Vector3.Cross(forwardSlope, rightHoriz).normalized;
            if (normalUp.y < 0f)
            {
                normalUp = -normalUp;
                rightHoriz = -rightHoriz;
            }

            Transform child = parent.Find(childName);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(childName);
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = child.gameObject;
            }

            go.layer = groundLayer;
            go.transform.localPosition = (bottomFloorLocal + topNosingLocal) * 0.5f + normalUp * (proudOffset - thickness * 0.5f);
            go.transform.localRotation = Quaternion.LookRotation(forwardSlope, normalUp);
            go.transform.localScale = Vector3.one;

            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = go.AddComponent<BoxCollider>();
            }
            box.isTrigger = false;
            box.center = Vector3.zero;
            box.size = new Vector3(width, thickness, diagLen + 0.08f);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(box);
            return box;
        }

        /// <summary>在指定父节点局部空间下创建或更新水平光滑承重板BoxCollider，消除三维碎裂地砖深缝与平台过渡接缝的卡脚现象。</summary>
        private static BoxCollider CreateOrUpdateFlatDeckBox(
            Transform parent,
            string childName,
            Vector3 centerTopLocal,
            Vector2 sizeXZ,
            int groundLayer,
            float thickness = 0.16f,
            Quaternion? localRot = null)
        {
            if (parent == null)
            {
                return null;
            }

            Transform child = parent.Find(childName);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(childName);
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = child.gameObject;
            }

            go.layer = groundLayer;
            go.transform.localPosition = centerTopLocal - new Vector3(0f, thickness * 0.5f, 0f);
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = Vector3.one;

            BoxCollider box = go.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = go.AddComponent<BoxCollider>();
            }
            box.isTrigger = false;
            box.center = Vector3.zero;
            box.size = new Vector3(sizeXZ.x, thickness, sizeXZ.y);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(box);
            return box;
        }

        /// <summary>将小型预制体矮台阶的锯齿状网格碰撞体替换为贴合包围盒坡度的平顺行走斜坡碰撞体。</summary>
        private static void WrapPrefabStairsWithSmoothRamp(Transform stairTr, int groundLayer)
        {
            if (stairTr == null || !TryComputeMeshWorldBounds(stairTr.gameObject, out Bounds wb))
            {
                return;
            }

            foreach (Collider c in stairTr.GetComponentsInChildren<Collider>(true))
            {
                if (c != null && c.gameObject.name != "预制体矮阶平顺斜坡")
                {
                    c.enabled = false;
                    EditorUtility.SetDirty(c);
                }
            }

            Vector3 fwd = stairTr.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f)
            {
                fwd = Vector3.forward;
            }
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            float halfRun = Mathf.Max(0.45f, Mathf.Max(Mathf.Abs(Vector3.Dot(fwd, Vector3.right)) * wb.extents.x + Mathf.Abs(Vector3.Dot(fwd, Vector3.forward)) * wb.extents.z, 0.5f));
            float width = Mathf.Max(1.2f, (Mathf.Abs(Vector3.Dot(right, Vector3.right)) * wb.size.x + Mathf.Abs(Vector3.Dot(right, Vector3.forward)) * wb.size.z));
            Vector3 worldMidXZ = new Vector3(wb.center.x, 0f, wb.center.z);
            float hPlus = EvaluateWorldHeight(worldMidXZ.x + fwd.x * (halfRun + 0.4f), worldMidXZ.z + fwd.z * (halfRun + 0.4f));
            float hMinus = EvaluateWorldHeight(worldMidXZ.x - fwd.x * (halfRun + 0.4f), worldMidXZ.z - fwd.z * (halfRun + 0.4f));
            Vector3 upDir = hPlus >= hMinus ? fwd : -fwd;

            Vector3 pBotWorld = new Vector3(wb.center.x, wb.min.y + 0.04f, wb.center.z) - upDir * halfRun;
            Vector3 pTopWorld = new Vector3(wb.center.x, wb.max.y + 0.01f, wb.center.z) + upDir * (halfRun * 0.75f);

            CreateOrUpdateFlushRampBox(
                stairTr.parent != null ? stairTr.parent : stairTr,
                stairTr.name + "_平顺斜坡",
                (stairTr.parent != null ? stairTr.parent : stairTr).InverseTransformPoint(pBotWorld),
                (stairTr.parent != null ? stairTr.parent : stairTr).InverseTransformPoint(pTopWorld),
                width,
                groundLayer,
                proudOffset: 0.018f,
                thickness: 0.14f);
        }

        /// <summary>遍历当前灰烬墓地场景中的全部阶梯与碎石板地面节点，对齐或补齐高出踏步鼻端的平顺斜坡碰撞体与平顺地面承重板。</summary>
        private static void ConfigureAllStaircaseRampsAndSmoothDecks(Scene scene, int groundLayer)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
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

                    // (1) 区块一：地下出生石棺墓室地面平顺板、主石棺两级祭台斜边与34级尖拱甬道长石阶
                    if (n == "区块一_地下石棺室与西侧出生石台")
                    {
                        // 34级地下甬道石阶：踏步鼻端从(-89.60, -8.6715)升至(-73.10, +0.85)，对应坡底(-90.10, -8.942)至坡顶(-73.10, +0.855)
                        CreateOrUpdateFlushRampBox(
                            tr,
                            "地下墓室石阶平顺行走碰撞坡",
                            new Vector3(-90.12f, -8.942f, -0.50f),
                            new Vector3(-73.08f, 0.858f, -0.50f),
                            width: 4.96f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.22f);

                        // 地下墓室大厅光滑承重地面（齐平于三维石板顶面-8.942m，消除石板间3.6cm深缝卡脚）
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "地下墓室大厅平顺地面碰撞板",
                            new Vector3(-97.05f, -8.940f, -0.50f),
                            new Vector2(14.90f, 8.92f),
                            groundLayer);

                        // 玩家觉醒主石棺两级祭台四面微斜过渡坡与顶板（Y=-8.94 -> -8.68）
                        CreateOrUpdateFlushRampBox(
                            tr,
                            "地下主石棺祭台东正面平顺斜坡",
                            new Vector3(-100.05f, -8.940f, -0.50f),
                            new Vector3(-100.64f, -8.675f, -0.50f),
                            width: 2.44f,
                            groundLayer: groundLayer,
                            proudOffset: 0.015f,
                            thickness: 0.14f);

                        // 墓门门槛与西侧出生平台分区光滑承重板（严格约束在甬道侧壁与出生石台边界之内，绝不伸出崖边）
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "西墓门门槛平顺地面碰撞板",
                            new Vector3(-71.60f, 0.868f, -0.50f),
                            new Vector2(3.05f, 4.92f),
                            groundLayer);
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "西出生石台平顺地面碰撞板",
                            new Vector3(-64.15f, 0.868f, -2.05f),
                            new Vector2(12.00f, 10.60f),
                            groundLayer);
                    }
                    // (2) 区块二：西石台入谷6级宽石阶、中央谷地主路石板与路缘平顺化、区域A2东西两侧14级直跑石阶
                    else if (n == "西石台入谷6级宽石阶平顺斜坡" && tr.parent != null)
                    {
                        Transform valleyFloor = tr.parent;
                        // 西石台6级石阶：踏步外鼻端连线从(-58.10, +0.868)降至(-55.10, +0.052)
                        CreateOrUpdateFlushRampBox(
                            valleyFloor,
                            "西石台入谷6级宽石阶平顺斜坡",
                            new Vector3(-55.05f, 0.048f, -0.50f),
                            new Vector3(-58.12f, 0.868f, -0.50f),
                            width: 5.88f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.18f);

                        // 区域A2西侧与东侧14级直跑石阶：外鼻端连线从(Z=-8.24, Y=+0.052)降至(Z=-15.95, Y=-2.348)
                        CreateOrUpdateFlushRampBox(
                            valleyFloor,
                            "区域A2西侧北向南下沉直跑石阶平顺斜坡",
                            new Vector3(-52.65f, -2.348f, -15.95f),
                            new Vector3(-52.65f, 0.052f, -8.24f),
                            width: 4.34f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.18f);

                        CreateOrUpdateFlushRampBox(
                            valleyFloor,
                            "区域A2东侧南向北回升直跑石阶平顺斜坡",
                            new Vector3(-11.95f, -2.348f, -15.95f),
                            new Vector3(-11.95f, 0.052f, -8.24f),
                            width: 4.34f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.18f);

                        // 上层中央谷地主路光滑承重面与南北两侧13cm条石路缘平缓斜坡过渡（严格位于山谷内陆，绝不越过任何悬崖边）
                        CreateOrUpdateFlatDeckBox(
                            valleyFloor,
                            "中央谷地上层主路平顺承重板",
                            new Vector3(-24.50f, 0.125f, -0.52f),
                            new Vector2(61.00f, 6.20f),
                            groundLayer);
                        CreateOrUpdateFlushRampBox(
                            valleyFloor,
                            "中央谷地主路北路缘过渡斜坡",
                            new Vector3(-24.50f, 0.045f, 3.35f),
                            new Vector3(-24.50f, 0.125f, 2.58f),
                            width: 60.50f,
                            groundLayer: groundLayer,
                            proudOffset: 0.005f,
                            thickness: 0.12f);
                        CreateOrUpdateFlushRampBox(
                            valleyFloor,
                            "中央谷地主路南路缘过渡斜坡",
                            new Vector3(-24.50f, 0.045f, -4.40f),
                            new Vector3(-24.50f, 0.125f, -3.62f),
                            width: 60.50f,
                            groundLayer: groundLayer,
                            proudOffset: 0.005f,
                            thickness: 0.12f);
                        CreateOrUpdateFlatDeckBox(
                            valleyFloor,
                            "中央谷地北教堂回廊内院平顺承重板",
                            new Vector3(-35.70f, 0.054f, -7.20f),
                            new Vector2(26.60f, 6.10f),
                            groundLayer);
                    }
                    // (3) 区块二东山湾：4级半圆弧形石阶扇形斜坡组
                    else if (n == "东山湾四级弧形石阶与三跨尖拱残廊_四视角同步")
                    {
                        const int fanSegs = 5;
                        for (int k = 0; k < fanSegs; k++)
                        {
                            float deg = Mathf.Lerp(-68f, 68f, (k + 0.5f) / fanSegs) * Mathf.Deg2Rad;
                            Vector3 radial = new Vector3(Mathf.Sin(deg), 0f, Mathf.Cos(deg));
                            CreateOrUpdateFlushRampBox(
                                tr,
                                $"东山湾弧形石阶扇形平顺斜坡_{k + 1}",
                                radial * 7.02f + new Vector3(0f, 0.04f, 0f),
                                radial * 5.08f + new Vector3(0f, 0.90f, 0f),
                                width: 3.10f,
                                groundLayer: groundLayer,
                                proudOffset: 0.020f,
                                thickness: 0.14f);
                        }
                        // 内接八边形双承重板（最大角半径4.38m < 内圆台半径4.65m，绝不外伸遮挡弧形石阶）
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "东山湾弧形高台平顺承重板_A",
                            new Vector3(0f, 0.905f, 0f),
                            new Vector2(6.20f, 6.20f),
                            groundLayer);
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "东山湾弧形高台平顺承重板_B",
                            new Vector3(0f, 0.905f, 0f),
                            new Vector2(6.20f, 6.20f),
                            groundLayer,
                            localRot: Quaternion.Euler(0f, 45f, 0f));
                    }
                    // (4) 区块三：石像战斗场地入口5级宽石阶（修正原先反向仰角）、后方3级宝箱台石阶、右侧7级窄石阶与圆盘地面平顺化
                    else if (n == "石像入口5级石阶平顺行走斜坡" && tr.parent != null)
                    {
                        Transform arenaRoot = tr.parent;
                        // 入口5级宽石阶：本地Z=-10.13时高+0.62m，Z=-7.53时降至0.00m
                        CreateOrUpdateFlushRampBox(
                            arenaRoot,
                            "石像入口5级石阶平顺行走斜坡",
                            new Vector3(0f, 0.01f, -7.50f),
                            new Vector3(0f, 0.625f, -10.14f),
                            width: 5.26f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.16f);
                        CreateOrUpdateFlatDeckBox(
                            arenaRoot,
                            "石像入口阶顶衔接平顺板",
                            new Vector3(0f, 0.642f, -10.65f),
                            new Vector2(5.26f, 1.15f),
                            groundLayer);

                        // 后方3级雕凿宝箱石台斜坡（本地X=-4.65..+1.05，中心X=-1.80，Z=+6.67..+7.81，Y=0.00..+0.59）
                        CreateOrUpdateFlushRampBox(
                            arenaRoot,
                            "石像后方3级宝箱石台平顺斜坡",
                            new Vector3(-1.80f, 0.01f, 6.66f),
                            new Vector3(-1.80f, 0.595f, 7.82f),
                            width: 5.68f,
                            groundLayer: groundLayer,
                            proudOffset: 0.022f,
                            thickness: 0.14f);
                        CreateOrUpdateFlatDeckBox(
                            arenaRoot,
                            "石像后方宝箱台面平顺承重板",
                            new Vector3(-1.88f, 0.608f, 9.98f),
                            new Vector2(5.96f, 3.65f),
                            groundLayer);

                        // 右侧7级窄石阶斜坡（本地X=+1.18..+3.18，中心X=+2.18，Z=+6.74..+10.31，Y=0.00..+2.15）
                        CreateOrUpdateFlushRampBox(
                            arenaRoot,
                            "石像右侧7级窄石阶平顺斜坡",
                            new Vector3(2.18f, 0.01f, 6.72f),
                            new Vector3(2.18f, 2.155f, 10.32f),
                            width: 1.98f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.16f);
                    }
                    // (5) 区块五：山巅B1双层石棺祭祀台12级主石阶与4级二层圣坛石阶
                    else if (n == "B1第一层12级大石阶平顺行走斜坡" && tr.parent != null)
                    {
                        Transform b1Root = tr.parent;
                        // 第一层12级大石阶：本地Z=+0.82(Y=0.02)升至Z=-4.78(Y=+2.55)
                        CreateOrUpdateFlushRampBox(
                            b1Root,
                            "B1第一层12级大石阶平顺行走斜坡",
                            new Vector3(0f, 0.02f, 0.84f),
                            new Vector3(0f, 2.558f, -4.78f),
                            width: 7.26f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.18f);
                        CreateOrUpdateFlatDeckBox(
                            b1Root,
                            "B1第一层台面中轴衔接平顺板",
                            new Vector3(0f, 2.576f, -5.42f),
                            new Vector2(7.26f, 1.45f),
                            groundLayer);

                        // 第二层4级圣坛石阶：本地Z=-5.66(Y=+2.56)升至Z=-7.21(Y=+3.46)
                        CreateOrUpdateFlushRampBox(
                            b1Root,
                            "B1第二层4级圣坛石阶平顺行走斜坡",
                            new Vector3(0f, 2.565f, -5.65f),
                            new Vector3(0f, 3.462f, -7.21f),
                            width: 7.26f,
                            groundLayer: groundLayer,
                            proudOffset: 0.022f,
                            thickness: 0.15f);
                        CreateOrUpdateFlatDeckBox(
                            b1Root,
                            "B1第二层圣坛台面平顺承重板",
                            new Vector3(0f, 3.478f, -10.95f),
                            new Vector2(10.20f, 6.80f),
                            groundLayer);
                    }
                    // (6) 区块五：同心圆广场内接八边形平顺承重板（最大角半径11.60m < 广场半径12.00m，绝不外伸侵入右侧半圆下沉观景台）
                    else if (n == "山巅直径24m同心圆楔形古石砖无篝火广场_概念图6")
                    {
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "山巅同心圆广场中央平顺承重板_A",
                            new Vector3(0f, 0.042f, 0f),
                            new Vector2(16.40f, 16.40f),
                            groundLayer);
                        CreateOrUpdateFlatDeckBox(
                            tr,
                            "山巅同心圆广场中央平顺承重板_B",
                            new Vector3(0f, 0.042f, 0f),
                            new Vector2(16.40f, 16.40f),
                            groundLayer,
                            localRot: Quaternion.Euler(0f, 45f, 0f));
                    }
                    // (7) 区块五右侧：下沉1.2米半圆石雕栏杆观景台5级同心弧形石阶扇形斜坡组
                    else if (n == "区域C1右侧下沉1.2米半圆石雕栏杆观景台")
                    {
                        const int fanSegs = 5;
                        for (int k = 0; k < fanSegs; k++)
                        {
                            float deg = Mathf.Lerp(112f, 248f, (k + 0.5f) / fanSegs) * Mathf.Deg2Rad;
                            Vector3 radial = new Vector3(Mathf.Sin(deg), 0f, Mathf.Cos(deg));
                            CreateOrUpdateFlushRampBox(
                                tr,
                                $"半圆观景台弧形石阶扇形平顺斜坡_{k + 1}",
                                radial * 2.66f + new Vector3(0f, 0.02f, 0f),
                                radial * 6.52f + new Vector3(0f, 1.21f, 0f),
                                width: 3.15f,
                                groundLayer: groundLayer,
                                proudOffset: 0.022f,
                                thickness: 0.15f);
                        }
                    }
                    // (8) 区块五/六：所有通过CreateMonumentalStoneStaircase生成的直跑石阶（含北教堂正门11级全宽庄严大石阶）
                    else if (n == "阶梯平顺行走斜坡碰撞体" && tr.parent != null)
                    {
                        Transform stairRoot = tr.parent;
                        MeshFilter mf = stairRoot.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            // 北教堂正门全宽石阶参数（11级，宽16.4m，总落差1.81m，总进深7.60m）；其余通用石阶从已有BoxCollider反推总宽与落差
                            bool isCathFront = stairRoot.name == "区域C1北教堂正门全宽庄严石阶";
                            float clearW = isCathFront ? 16.4f : 4.4f;
                            float totalDrop = isCathFront ? 1.81f : Mathf.Max(0.4f, -tr.localPosition.y * 2f - 0.12f);
                            float totalRun = isCathFront ? 7.60f : Mathf.Max(1.0f, tr.localPosition.z * 2f);
                            float stepRun = isCathFront ? (7.60f / 11f) : (totalRun / 10f);
                            BoxCollider oldBox = tr.GetComponent<BoxCollider>();
                            if (!isCathFront && oldBox != null)
                            {
                                clearW = oldBox.size.x;
                            }

                            CreateOrUpdateFlushRampBox(
                                stairRoot,
                                "阶梯平顺行走斜坡碰撞体",
                                new Vector3(0f, -totalDrop + 0.02f, totalRun + stepRun + 0.025f),
                                new Vector3(0f, 0.005f, stepRun + 0.025f),
                                width: clearW,
                                groundLayer: groundLayer,
                                proudOffset: 0.024f,
                                thickness: 0.18f);
                            CreateOrUpdateFlatDeckBox(
                                stairRoot,
                                "阶梯顶端门槛衔接平顺板",
                                isCathFront
                                    ? new Vector3(0f, 0.014f, (stepRun + 0.04f - 2.95f) * 0.5f)
                                    : new Vector3(0f, 0.026f, stepRun * 0.5f - 0.10f),
                                isCathFront
                                    ? new Vector2(clearW, stepRun + 2.99f)
                                    : new Vector2(clearW, stepRun + 0.35f),
                                groundLayer);
                        }
                    }
                    // (9) 区块六北教堂室内：高祭坛中央五级红毯石阶平顺斜坡
                    else if (n == "高祭坛中央五级石阶平顺行走斜坡" && tr.parent != null)
                    {
                        Transform altarGrp = tr.parent;
                        BoxCollider oldCol = tr.GetComponent<BoxCollider>();
                        const float stepTotalH = 0.92f;
                        float width = oldCol != null ? oldCol.size.x : 8.30f;
                        float oldDiag = oldCol != null ? oldCol.size.z : 2.80f;
                        float stairDepth = Mathf.Sqrt(Mathf.Max(1.5f, oldDiag * oldDiag - stepTotalH * stepTotalH));
                        float treadRun = stairDepth / 5f;
                        float stepFrontZ = tr.localPosition.z - stairDepth * 0.5f;

                        CreateOrUpdateFlushRampBox(
                            altarGrp,
                            "高祭坛中央五级石阶平顺行走斜坡",
                            new Vector3(0f, 0.005f, stepFrontZ - treadRun),
                            new Vector3(0f, stepTotalH + 0.018f, stepFrontZ + 4f * treadRun),
                            width: width,
                            groundLayer: groundLayer,
                            proudOffset: 0.022f,
                            thickness: 0.16f);
                        CreateOrUpdateFlatDeckBox(
                            altarGrp,
                            "高祭坛顶端红毯衔接平顺板",
                            new Vector3(0f, stepTotalH + 0.036f, stepFrontZ + 4.55f * treadRun),
                            new Vector2(width, treadRun * 1.35f),
                            groundLayer);
                    }
                }
            }
        }

        /// <summary>为场景中的主地形、全流程六区建筑山石与北教堂下所有处于Default层且含非触发器碰撞体的静态环境对象赋予Ground物理层，供OnGroundSensor与首领战斗检测。</summary>
        private static int AssignGroundLayerToStaticEnvironmentColliders(Scene scene)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0)
            {
                return 0;
            }

            int changedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                // 严格排除玩家角色、敌人与首领、UI画布及存档协调器，仅处理静态环境与地形根节点
                if (root.name == "PlayerHandle"
                    || root.name == "关卡敌人与Boss配置"
                    || root.GetComponent<SaveGameManager>() != null
                    || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider col = colliders[i];
                    if (col == null || col.isTrigger)
                    {
                        continue;
                    }

                    // 将未分配专属功能层（Default=0）的静态环境碰撞体以及所有主地形TerrainCollider统一设为Ground层，保留Sensor/Caster/Obstacle等专用层不变
                    if (col.gameObject.layer == 0 || col is TerrainCollider)
                    {
                        col.gameObject.layer = groundLayer;
                        EditorUtility.SetDirty(col.gameObject);
                        changedCount++;
                    }
                }
            }

            return changedCount;
        }

        /// <summary>原地修正已生成在场景中的高空风暴粒子三轴速度与轨道角速度曲线模式，消除Unity不同CurveMode混用警告。</summary>
        private static int FixExistingStormParticleCurveModesInScene(Scene scene)
        {
            int fixedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < systems.Length; i++)
                {
                    ParticleSystem ps = systems[i];
                    if (ps == null || ps.gameObject.name != "高空风暴口_盘旋碎石微尘流")
                    {
                        continue;
                    }

                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ParticleSystem.VelocityOverLifetimeModule svel = ps.velocityOverLifetime;
                    svel.enabled = true;
                    svel.space = ParticleSystemSimulationSpace.Local;
                    svel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                    svel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                    svel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                    svel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                    svel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
                    svel.orbitalZ = new ParticleSystem.MinMaxCurve(0.055f, 0.095f);
                    svel.radial = new ParticleSystem.MinMaxCurve(-0.35f, 0.15f);
                    ps.Simulate(14.0f, true, true);
                    ps.Play();
                    EditorUtility.SetDirty(ps);
                    fixedCount++;
                }
            }

            return fixedCount;
        }

        /// <summary>菜单入口：将当前本地存档中的玩家场景与复活点无损迁移至《灰烬墓地》地下石棺出生点，保留全部背包物品与已穿戴装备。</summary>
        [MenuItem("Tools/Scenes/Migrate Save To Cemetery Of Ash")]
        public static void MigrateSaveToCemeteryOfAshFromMenu()
        {
            MigrateLegacySampleSceneSaveIfNeeded(forceToCemeterySpawn: true);
            Scene active = SceneManager.GetActiveScene();
            if (active.path != TargetScenePath && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>读取本地正式存档，若存档场景仍为SampleScene或指定强制重置出生点，则保留全部装备物品并更新为灰烬墓地石棺出生坐标。</summary>
        private static bool MigrateLegacySampleSceneSaveIfNeeded(bool forceToCemeterySpawn = false)
        {
            if (!File.Exists(SaveFile.SavePath) && !File.Exists(SaveFile.BackupPath))
            {
                return false;
            }

            if (!SaveFile.TryLoad(out SaveData data, out _) || data == null || data.player == null)
            {
                return false;
            }

            bool isLegacyScene = data.player.scenePath == LegacySampleScenePath
                              || (data.checkpoint != null && data.checkpoint.scenePath == LegacySampleScenePath);
            if (!isLegacyScene && !forceToCemeterySpawn)
            {
                return false;
            }

            data.player.scenePath = TargetScenePath;
            // 地下墓室出生点实测地面高度为-8.94m，设为-8.93m使首帧与地面的间距0.01m小于OnGroundSensor的0.03m落地阈值，零悬空直接站地
            data.player.position = new Vector3(-99.80f, -8.93f, -0.50f);
            data.player.rotation = Quaternion.Euler(0f, 90f, 0f);

            if (data.checkpoint == null)
            {
                data.checkpoint = new CheckpointSaveData();
            }
            data.checkpoint.scenePath = string.Empty;
            data.checkpoint.position = Vector3.zero;
            data.checkpoint.rotation = Quaternion.identity;

            if (data.droppedItems != null)
            {
                data.droppedItems.RemoveAll(item => item == null || item.scenePath != TargetScenePath);
            }

            if (SaveFile.TrySave(data, out string err))
            {
                // 同步刷新备份档，避免正式档与旧场景备份混用
                SaveFile.TrySave(data, out _);
                Debug.Log("[CemeteryOfAshFullRouteBuilder] 已保留全部背包库存与装备，并将本地存档场景迁移至《灰烬墓地》出生点 (-99.80, -8.90, -0.50)。");
                return true;
            }

            Debug.LogWarning("[CemeteryOfAshFullRouteBuilder] 迁移本地存档失败: " + err);
            return false;
        }

        /// <summary>原4096天空盒配套的静态建筑保护遮罩与风暴涡流速度场贴图保留路径。</summary>
        private const string SkyDynamicMaskFlowTexPath = "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SkyDynamicMaskAndFlow.png";

        /// <summary>8192增强版天空盒配套的4096×2048高精度建筑山脉防重影遮罩与风暴涡流速度场贴图路径。</summary>
        private const string SkyDynamicMaskFlow4KTexPath = "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SkyDynamicMaskAndFlow_4K.png";

        /// <summary>分块长焦精绘8192天空盒配套的4096×2048高精度建筑山脉防重影遮罩与风暴涡流速度场贴图路径。</summary>
        private const string SkyDynamicMaskFlow4KTiledTexPath = "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SkyDynamicMaskAndFlow_4K_Tiled.png";

        /// <summary>供原天空盒与深渊流动云海保留的四通道1K无缝分形流云噪声贴图路径。</summary>
        private const string SeamlessCloudFlowNoiseTexPath = "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SeamlessCloudFlowNoise.png";

        /// <summary>供8192增强版天空盒与深渊3D流动云海使用的四通道2048×2048高精度无缝分形流云噪声贴图路径。</summary>
        private const string SeamlessCloudFlowNoise2KTexPath = "Assets/Art/Environment/Cemetery_Of_Ash/Textures/CoA_SeamlessCloudFlowNoise_2K.png";

        /// <summary>导入并配置动态天空流场遮罩与无缝流云噪声贴图，将天空盒材质升级为分层动态全景天空盒着色器。</summary>
        private static void ConfigureDynamicPanoramicSkyboxProperties(Material skyMat, Texture2D overcastTex)
        {
            if (skyMat == null)
            {
                return;
            }

            string chosenMaskPath = File.Exists(SkyDynamicMaskFlow4KTiledTexPath)
                ? SkyDynamicMaskFlow4KTiledTexPath
                : (File.Exists(SkyDynamicMaskFlow4KTexPath) ? SkyDynamicMaskFlow4KTexPath : SkyDynamicMaskFlowTexPath);
            bool has4KMask = chosenMaskPath != SkyDynamicMaskFlowTexPath;
            Texture2D maskFlowTex = ImportLinearSkyControlTexture(
                chosenMaskPath,
                maxSize: has4KMask ? 4096 : 2048,
                wrapU: TextureWrapMode.Repeat,
                wrapV: TextureWrapMode.Clamp,
                enableMipMap: false);

            bool has2KNoise = File.Exists(SeamlessCloudFlowNoise2KTexPath);
            Texture2D cloudNoiseTex = ImportLinearSkyControlTexture(
                has2KNoise ? SeamlessCloudFlowNoise2KTexPath : SeamlessCloudFlowNoiseTexPath,
                maxSize: has2KNoise ? 2048 : 1024,
                wrapU: TextureWrapMode.Repeat,
                wrapV: TextureWrapMode.Repeat,
                enableMipMap: true);

            Shader dynSkyShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/CoADynamicPanoramicSky.shader");
            if (dynSkyShader == null)
            {
                dynSkyShader = Shader.Find("DarkSouls/Environment/CoADynamicPanoramicSky");
            }

            if (dynSkyShader != null && maskFlowTex != null && cloudNoiseTex != null)
            {
                skyMat.shader = dynSkyShader;
                skyMat.SetTexture("_MainTex", overcastTex);
                skyMat.SetTexture("_MaskFlowTex", maskFlowTex);
                skyMat.SetTexture("_CloudNoiseTex", cloudNoiseTex);
                skyMat.SetColor("_Tint", new Color(0.50f, 0.50f, 0.50f, 1f));
                skyMat.SetFloat("_Exposure", 1.017f);
                skyMat.SetFloat("_Rotation", 0f);
                skyMat.SetFloat("_VortexFlowSpeed", 0.038f);
                skyMat.SetFloat("_VortexFlowAmplitude", 0.048f);
                skyMat.SetVector("_DomeCloudSpeed1", new Vector4(0.0048f, 0.0016f, 0f, 0f));
                skyMat.SetVector("_DomeCloudSpeed2", new Vector4(0.0076f, -0.0022f, 0f, 0f));
                skyMat.SetFloat("_DomeCloudStrength", 0.44f);
                skyMat.SetFloat("_MistDriftSpeed", 0.012f);
                skyMat.SetFloat("_MistStrength", 0.42f);
                skyMat.SetColor("_MistColor", new Color(0.72f, 0.76f, 0.81f, 1f));
            }
            else if (overcastTex != null)
            {
                skyMat.SetTexture("_MainTex", overcastTex);
            }

            EditorUtility.SetDirty(skyMat);
        }

        /// <summary>按线性数据贴图标准导入指定控制贴图或噪声贴图，显式开启BC7高精度压缩并确保UV循环模式与目标最大分辨率准确生效。</summary>
        private static Texture2D ImportLinearSkyControlTexture(
            string assetPath,
            int maxSize,
            TextureWrapMode wrapU,
            TextureWrapMode wrapV,
            bool enableMipMap = true)
        {
            if (!File.Exists(assetPath))
            {
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                TextureImporterPlatformSettings defPlat = ti.GetDefaultPlatformTextureSettings();
                TextureImporterPlatformSettings standPlat = ti.GetPlatformTextureSettings("Standalone");

                bool dirty = ti.sRGBTexture
                          || ti.mipmapEnabled != enableMipMap
                          || ti.maxTextureSize != maxSize
                          || ti.wrapModeU != wrapU
                          || ti.wrapModeV != wrapV
                          || ti.textureCompression != TextureImporterCompression.CompressedHQ
                          || defPlat.maxTextureSize != maxSize
                          || !standPlat.overridden
                          || standPlat.maxTextureSize != maxSize
                          || standPlat.format != TextureImporterFormat.BC7;

                if (dirty)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    ti.mipmapEnabled = enableMipMap;
                    ti.maxTextureSize = maxSize;
                    ti.wrapModeU = wrapU;
                    ti.wrapModeV = wrapV;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;

                    defPlat.maxTextureSize = maxSize;
                    defPlat.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SetPlatformTextureSettings(defPlat);

                    standPlat.name = "Standalone";
                    standPlat.overridden = true;
                    standPlat.maxTextureSize = maxSize;
                    standPlat.format = TextureImporterFormat.BC7;
                    standPlat.compressionQuality = 100;
                    standPlat.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SetPlatformTextureSettings(standPlat);

                    ti.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        /// <summary>在场景特效组下构建主岛外围3层深渊软边流动云海、近景随风飘灰粒子系统与东北高空风暴口盘旋碎石微尘。</summary>
        private static void BuildDynamicAbyssCloudSeaAndFloatingAsh(Transform fxParent)
        {
            if (fxParent == null)
            {
                return;
            }

            Directory.CreateDirectory(GeneratedMatDir);
            Directory.CreateDirectory(GeneratedMeshDir);

            Transform cloudSeaGrp = CreateChildGroup(fxParent, "深渊三维软边流动云海层组");
            BuildThreeLayerFlowingAbyssCloudSea(cloudSeaGrp);

            Transform ashGrp = CreateChildGroup(fxParent, "空气随风飘灰与高空风暴浮尘组");
            BuildAmbientAshAndHighStormDustParticles(ashGrp);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.sceneViewState.alwaysRefresh = true;
                SceneView.lastActiveSceneView.sceneViewState.showFog = true;
                SceneView.lastActiveSceneView.sceneViewState.showSkybox = true;
                SceneView.lastActiveSceneView.sceneViewState.showImageEffects = true;
                SceneView.lastActiveSceneView.Repaint();
            }
        }

        /// <summary>创建环绕主岛悬崖深渊的3层高低差速软边流动云海网格与材质，避开西山地下出生墓室并在接触岩壁处自动软消隐。</summary>
        private static void BuildThreeLayerFlowingAbyssCloudSea(Transform parent)
        {
            Shader cloudShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Environment/CoAAbyssFlowingCloudSea.shader");
            if (cloudShader == null)
            {
                cloudShader = Shader.Find("DarkSouls/Environment/CoAAbyssFlowingCloudSea");
            }
            Texture2D cloudNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(SeamlessCloudFlowNoiseTexPath);
            if (cloudShader == null || cloudNoise == null)
            {
                return;
            }

            Mesh seaMesh = GetOrCreateAbyssCloudSeaMesh();
            if (seaMesh == null)
            {
                return;
            }

            (string objName, string matFile, float yPos, float scale, float opacity, float waveH, Vector2 vel1, Vector2 vel2)[] layers =
            {
                (
                    "深渊流动云海_上层轻纱流云_Y负14m5",
                    "CoA_AbyssCloudSea_Upper.mat",
                    -14.5f,
                    0.0066f,
                    0.32f,
                    1.45f,
                    new Vector2(0.019f, 0.006f),
                    new Vector2(0.012f, -0.009f)
                ),
                (
                    "深渊流动云海_中层翻涌主云浪_Y负22m5",
                    "CoA_AbyssCloudSea_Mid.mat",
                    -22.5f,
                    0.0048f,
                    0.42f,
                    1.85f,
                    new Vector2(0.013f, 0.004f),
                    new Vector2(0.008f, -0.006f)
                ),
                (
                    "深渊流动云海_深层厚重托底云床_Y负31m5",
                    "CoA_AbyssCloudSea_Deep.mat",
                    -31.5f,
                    0.0036f,
                    0.46f,
                    1.25f,
                    new Vector2(0.009f, 0.003f),
                    new Vector2(0.006f, -0.004f)
                )
            };

            for (int i = 0; i < layers.Length; i++)
            {
                var spec = layers[i];
                string matPath = GeneratedMatDir + "/" + spec.matFile;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(cloudShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = cloudShader;
                }

                mat.SetTexture("_CloudNoiseTex", cloudNoise);
                mat.SetColor("_PeakColor", new Color(0.81f, 0.85f, 0.89f, 1f));
                mat.SetColor("_ValleyColor", new Color(0.56f, 0.61f, 0.67f, 1f));
                mat.SetColor("_FogMergeColor", new Color(0.73f, 0.77f, 0.82f, 1f));
                mat.SetFloat("_CloudScale", spec.scale);
                mat.SetVector("_FlowVelocity1", new Vector4(spec.vel1.x, spec.vel1.y, 0f, 0f));
                mat.SetVector("_FlowVelocity2", new Vector4(spec.vel2.x, spec.vel2.y, 0f, 0f));
                mat.SetFloat("_WaveHeight", spec.waveH);
                mat.SetFloat("_Opacity", spec.opacity);
                mat.SetFloat("_SoftDepthDistance", 9.5f);
                mat.SetFloat("_FadeStartDist", 155f);
                mat.SetFloat("_FadeEndDist", 375f);
                EditorUtility.SetDirty(mat);

                var layerGo = new GameObject(spec.objName);
                layerGo.transform.SetParent(parent, false);
                layerGo.transform.position = new Vector3(0f, spec.yPos, 0f);
                layerGo.transform.rotation = Quaternion.Euler(0f, i * 7.5f, 0f);

                MeshFilter mf = layerGo.AddComponent<MeshFilter>();
                mf.sharedMesh = seaMesh;

                MeshRenderer mr = layerGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>生成或更新零碰撞环岛深渊云海网格，在顶点色Alpha中预烘焙远端圆周渐隐与西山地下出生墓室禁区遮罩。</summary>
        private static Mesh GetOrCreateAbyssCloudSeaMesh()
        {
            const string meshPath = GeneratedMeshDir + "/CoA_AbyssCloudSeaMesh.asset";
            const int gridN = 68;
            const float minX = -385f;
            const float maxX = 355f;
            const float minZ = -335f;
            const float maxZ = 405f;
            Vector2 islandCenter = new Vector2(-16f, 35f);

            int vCount = gridN * gridN;
            var verts = new Vector3[vCount];
            var cols = new Color[vCount];
            var uvs = new Vector2[vCount];

            for (int iz = 0; iz < gridN; iz++)
            {
                float tz = iz / (float)(gridN - 1);
                float wz = Mathf.Lerp(minZ, maxZ, tz);
                for (int ix = 0; ix < gridN; ix++)
                {
                    float tx = ix / (float)(gridN - 1);
                    float wx = Mathf.Lerp(minX, maxX, tx);
                    int idx = iz * gridN + ix;

                    verts[idx] = new Vector3(wx, 0f, wz);
                    uvs[idx] = new Vector2(tx, tz);

                    float radialDist = Vector2.Distance(new Vector2(wx, wz), islandCenter);
                    float outerFade = 1f - Smoothstep(225f, 365f, radialDist);

                    // 严格排空西山地下出生石棺墓室包络区（X:-122..-66, Z:-22..+22），确保墓室下方绝无半点云层经过
                    float cryptGuardX = Smoothstep(-126f, -116f, wx) * (1f - Smoothstep(-72f, -63f, wx));
                    float cryptGuardZ = Smoothstep(-26f, -16f, wz) * (1f - Smoothstep(16f, 26f, wz));
                    float cryptClear = 1f - cryptGuardX * cryptGuardZ;

                    // 主岛宽厚实心山腹正下方（地面与周围8m邻域全部高出Y=-6m）适度减薄以降低不可见面片过绘
                    float hCenter = EvaluateWorldHeight(wx, wz);
                    float hMinAround = Mathf.Min(
                        Mathf.Min(EvaluateWorldHeight(wx + 9f, wz), EvaluateWorldHeight(wx - 9f, wz)),
                        Mathf.Min(EvaluateWorldHeight(wx, wz + 9f), EvaluateWorldHeight(wx, wz - 9f)));
                    float underSolidInteriorFade = 1f - Smoothstep(-12f, -2f, Mathf.Min(hCenter, hMinAround)) * 0.85f;

                    float alpha = Mathf.Clamp01(outerFade * cryptClear * underSolidInteriorFade);
                    cols[idx] = new Color(1f, 1f, 1f, alpha);
                }
            }

            int quadCount = (gridN - 1) * (gridN - 1);
            var tris = new int[quadCount * 6];
            int tPtr = 0;
            for (int iz = 0; iz < gridN - 1; iz++)
            {
                for (int ix = 0; ix < gridN - 1; ix++)
                {
                    int i0 = iz * gridN + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + gridN;
                    int i3 = i2 + 1;

                    tris[tPtr++] = i0;
                    tris[tPtr++] = i2;
                    tris[tPtr++] = i1;

                    tris[tPtr++] = i1;
                    tris[tPtr++] = i2;
                    tris[tPtr++] = i3;
                }
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = "CoA_AbyssCloudSeaMesh";
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            else
            {
                mesh.Clear();
            }

            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(-15f, 0f, 35f), new Vector3(760f, 24f, 760f));
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>构建跟随玩家主相机的随风冷灰余烬粒子、核心临渊观景区常驻飘灰粒子以及东北高空风暴气旋盘旋碎石微尘粒子。</summary>
        private static void BuildAmbientAshAndHighStormDustParticles(Transform parent)
        {
            Shader moteShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Effects/CoAAshMoteParticle.shader");
            if (moteShader == null)
            {
                moteShader = Shader.Find("DarkSouls/Effects/CoAAshMoteParticle");
            }
            if (moteShader == null)
            {
                return;
            }

            // 1. 近景冷银灰余烬材质
            const string ashMatPath = GeneratedMatDir + "/CoA_FloatingAshMote.mat";
            Material ashMat = AssetDatabase.LoadAssetAtPath<Material>(ashMatPath);
            if (ashMat == null)
            {
                ashMat = new Material(moteShader);
                AssetDatabase.CreateAsset(ashMat, ashMatPath);
            }
            else
            {
                ashMat.shader = moteShader;
            }
            ashMat.SetColor("_BaseColor", new Color(0.66f, 0.70f, 0.75f, 0.44f));
            ashMat.SetFloat("_SoftFade", 0.50f);
            ashMat.SetFloat("_EdgeSharpness", 2.0f);
            EditorUtility.SetDirty(ashMat);

            // 2. 高空风暴口深冷灰微碎石剪影材质
            const string stormDustMatPath = GeneratedMatDir + "/CoA_HighStormDebrisMote.mat";
            Material stormDustMat = AssetDatabase.LoadAssetAtPath<Material>(stormDustMatPath);
            if (stormDustMat == null)
            {
                stormDustMat = new Material(moteShader);
                AssetDatabase.CreateAsset(stormDustMat, stormDustMatPath);
            }
            else
            {
                stormDustMat.shader = moteShader;
            }
            stormDustMat.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.42f, 0.66f));
            stormDustMat.SetFloat("_SoftFade", 2.5f);
            stormDustMat.SetFloat("_EdgeSharpness", 5.2f);
            EditorUtility.SetDirty(stormDustMat);

            // (a) 运行期自动跟随玩家主相机的近景空气飘灰发射器
            GameObject followerAshGo = CreateAshDriftEmitter(
                parent,
                "随风飘散灰烬微粒_主相机跟随",
                new Vector3(-25f, 4.5f, 0f),
                new Vector3(40f, 20f, 40f),
                maxCount: 120,
                rate: 16f,
                ashMat);
            followerAshGo.AddComponent<AmbientAshFollower>();

            // (b) 山巅观景台与东侧C形悬崖路两处核心远眺点常驻慢飘灰烬（方便在编辑器非运行模式下直接查看空气飘灰）
            CreateAshDriftEmitter(
                parent,
                "随风飘散灰烬微粒_山巅观景台空域",
                new Vector3(24f, 6.0f, 104f),
                new Vector3(44f, 18f, 44f),
                maxCount: 75,
                rate: 9f,
                ashMat);
            CreateAshDriftEmitter(
                parent,
                "随风飘散灰烬微粒_东侧C形悬崖路空域",
                new Vector3(66f, 6.5f, 36f),
                new Vector3(32f, 18f, 48f),
                maxCount: 75,
                rate: 9f,
                ashMat);

            // (c) 东北偏东高空（正对天空盒法姆·亚兹拉风暴残殿方位角+28..+45度）缓慢盘旋上升的风暴碎石微尘流
            var stormGo = new GameObject("高空风暴口_盘旋碎石微尘流");
            stormGo.transform.SetParent(parent, false);
            stormGo.transform.position = new Vector3(242f, 122f, 178f);
            stormGo.transform.rotation = Quaternion.Euler(-16f, -54f, 12f);

            ParticleSystem sps = stormGo.AddComponent<ParticleSystem>();
            sps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule smain = sps.main;
            smain.loop = true;
            smain.prewarm = true;
            smain.duration = 18f;
            smain.startLifetime = new ParticleSystem.MinMaxCurve(13f, 19f);
            smain.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            smain.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.30f);
            smain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smain.maxParticles = 78;
            smain.simulationSpace = ParticleSystemSimulationSpace.Local;
            smain.playOnAwake = true;

            ParticleSystem.EmissionModule sem = sps.emission;
            sem.enabled = true;
            sem.rateOverTime = 4.6f;

            ParticleSystem.ShapeModule sshape = sps.shape;
            sshape.enabled = true;
            sshape.shapeType = ParticleSystemShapeType.Donut;
            sshape.radius = 44f;
            sshape.donutRadius = 16f;

            ParticleSystem.VelocityOverLifetimeModule svel = sps.velocityOverLifetime;
            svel.enabled = true;
            svel.space = ParticleSystemSimulationSpace.Local;
            svel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            svel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            svel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            svel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            svel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
            svel.orbitalZ = new ParticleSystem.MinMaxCurve(0.055f, 0.095f);
            svel.radial = new ParticleSystem.MinMaxCurve(-0.35f, 0.15f);

            ParticleSystem.ColorOverLifetimeModule scol = sps.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.22f),
                    new GradientAlphaKey(0.85f, 0.76f),
                    new GradientAlphaKey(0f, 1f)
                });
            scol.color = new ParticleSystem.MinMaxGradient(sgrad);

            var psr = stormGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = stormDustMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            sps.Simulate(14.0f, true, true);
            sps.Play();
        }

        /// <summary>在指定位置创建顺着天空阴云风向缓慢斜飘并带空气湍流扰动的灰烬粒子发射器。</summary>
        private static GameObject CreateAshDriftEmitter(
            Transform parent,
            string objName,
            Vector3 centerPos,
            Vector3 boxSize,
            int maxCount,
            float rate,
            Material ashMat)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = centerPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 9.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.064f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = maxCount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            // 与天空阴云向东南平流一致的柔和风场速度
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.42f, -0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.65f, -0.20f);

            // 细微空气涡流扰动，使余烬轻盈浮动而非直线坠落
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = 0.45f;
            noise.strengthY = 0.28f;
            noise.strengthZ = 0.45f;
            noise.frequency = 0.26f;
            noise.scrollSpeed = 0.18f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.76f, 0.79f, 0.84f), 0f),
                    new GradientColorKey(new Color(0.56f, 0.60f, 0.66f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.90f, 0.18f),
                    new GradientAlphaKey(0.85f, 0.80f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = ashMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            ps.Simulate(8.0f, true, true);
            ps.Play();
            return go;
        }

        /// <summary>在不重载场景且不改动任何墓碑的前提下，原地隐藏遗留旧石阶并补齐北教堂正门实心厚石门廊台基与全周深层石砌基座。</summary>
        private static void TryApplyNorthCathedralPorchFoundationHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyNorthCathedralPorchFoundationHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_CathedralPorchPlinth.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == CathedralPorchFoundationStamp) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath) return;

            EnsureNorthCathedralPorchAndPlinthInScene(active);
            RefreshNorthCathedralCrimsonRunnerInScene(active);
            EditorSceneManager.MarkSceneDirty(active);
            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, CathedralPorchFoundationStamp);
            Debug.Log("[CemeteryOfAshFullRouteBuilder] 已原地修复北教堂11级石阶踢面与侧壁外法线、门廊深层基座外法线，并重做中殿红地毯自然破损毛须与哥特织锦绒面质感（未改动任何墓碑）。");
        }

        /// <summary>生成连接北教堂11级正门大石阶与教堂门槛的实心三维门廊石台、双钟塔下承基座及教堂全周深层石基，并扩展门槛平滑行走板。</summary>
        private static void EnsureNorthCathedralPorchAndPlinthInScene(Scene scene)
        {
            const string plinthObjName = "北教堂正门全宽厚石门廊台基与深层石砌基座";
            Transform blockRoot = null;
            Transform stairRoot = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                if (root.name == "主轴建筑群_北教堂与中央石院")
                {
                    Transform legacyStair = root.transform.Find("北教堂正门宽石阶");
                    if (legacyStair != null && legacyStair.gameObject.activeSelf)
                    {
                        Undo.RecordObject(legacyStair.gameObject, "隐藏遗留旧教堂窄石阶");
                        legacyStair.gameObject.SetActive(false);
                    }
                }
                else if (root.name == "区块五与六_山巅同心圆广场与北教堂首领")
                {
                    blockRoot = root.transform;
                }

                if (stairRoot == null)
                {
                    foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr != null && tr.name == "区域C1北教堂正门全宽庄严石阶")
                        {
                            stairRoot = tr;
                            if (blockRoot == null) blockRoot = tr.parent;
                            break;
                        }
                    }
                }
            }

            if (blockRoot != null)
            {
                Transform existing = blockRoot.Find(plinthObjName);
                if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
            }

            Directory.CreateDirectory(GeneratedMeshDir);
            const string assetName = "CoA_NorthCathedral_PorchAndFoundationPlinth";
            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.subMeshCount = 2;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trisFlagstone = new List<int>();
            var trisAshlar = new List<int>();

            Vector3 promOrig = new Vector3(52.0f, SummitPlateauY, 70.0f);
            Vector3 uAx = new Vector3(-0.80f, 0f, 0.60f);
            Vector3 vAx = new Vector3(0.60f, 0f, 0.80f);
            Vector3 P(float u, float v, float worldY)
            {
                Vector3 p = promOrig + u * uAx + v * vAx;
                p.y = worldY;
                return p;
            }

            void AddBox(float u0, float u1, float v0, float v1, float yBot, float yTop, List<int> dstTris, float uvSc)
            {
                Vector3 b00 = P(u0, v0, yBot), b10 = P(u0, v1, yBot), b11 = P(u1, v1, yBot), b01 = P(u1, v0, yBot);
                Vector3 t00 = P(u0, v0, yTop), t10 = P(u0, v1, yTop), t11 = P(u1, v1, yTop), t01 = P(u1, v0, yTop);
                float du = (u1 - u0) * uvSc, dv = (v1 - v0) * uvSc, dy = (yTop - yBot) * uvSc;
                AppendQuadOutward(verts, norms, uvs, dstTris, t00, t01, t11, t10, Vector2.zero, new Vector2(0f, du), new Vector2(dv, du), new Vector2(dv, 0f), Vector3.up);
                AppendQuadOutward(verts, norms, uvs, dstTris, b00, b10, t10, t00, Vector2.zero, new Vector2(dv, 0f), new Vector2(dv, dy), new Vector2(0f, dy), -uAx);
                AppendQuadOutward(verts, norms, uvs, dstTris, b11, b01, t01, t11, Vector2.zero, new Vector2(dv, 0f), new Vector2(dv, dy), new Vector2(0f, dy), uAx);
                AppendQuadOutward(verts, norms, uvs, dstTris, b01, b00, t00, t01, Vector2.zero, new Vector2(du, 0f), new Vector2(du, dy), new Vector2(0f, dy), -vAx);
                AppendQuadOutward(verts, norms, uvs, dstTris, b10, b11, t11, t10, Vector2.zero, new Vector2(du, 0f), new Vector2(du, dy), new Vector2(0f, dy), vAx);
            }

            // 1. 正门11级大石阶顶端至教堂门槛（u=72.25..75.85, v=-8.22..+8.22）实心门廊石核与表面错缝厚条石铺装（盖过下方3.28m裸露单层地形脊）
            AddBox(72.25f, 75.85f, -8.22f, 8.22f, -3.60f, 3.301f, trisFlagstone, 0.26f);
            const int rowsU = 3;
            const int colsV = 9;
            for (int ru = 0; ru < rowsU; ru++)
            {
                float su0 = Mathf.Lerp(72.96f, 75.56f, ru / (float)rowsU);
                float su1 = Mathf.Lerp(72.96f, 75.56f, (ru + 1) / (float)rowsU) - 0.018f;
                for (int cv = 0; cv < colsV; cv++)
                {
                    float sv0 = Mathf.Lerp(-8.20f, 8.20f, cv / (float)colsV);
                    float sv1 = Mathf.Lerp(-8.20f, 8.20f, (cv + 1) / (float)colsV) - 0.018f;
                    int seed = 51800 + ru * 37 + cv * 19;
                    float slabTop = 3.308f + (StrataHash01(seed) - 0.5f) * 0.005f;
                    AppendBeveledQuadSlab(verts, norms, uvs, trisFlagstone,
                        P(su0, sv0, 0f), P(su0, sv1, 0f), P(su1, sv1, 0f), P(su1, sv0, 0f),
                        3.22f, slabTop, 0.016f, seed, 0.26f);
                }
            }

            // 2. 教堂正立面两翼（端墙大尖拱窗与侧廊窗下方 u=72.95..78.40, |v|=8.18..17.46）与双钟塔底座（u=68.45..73.15, |v|=11.80..17.62）实心哥特条石台基
            AddBox(72.95f, 78.40f, -17.46f, -8.18f, -4.20f, 3.308f, trisAshlar, 0.24f);
            AddBox(72.95f, 78.40f, 8.18f, 17.46f, -4.20f, 3.308f, trisAshlar, 0.24f);
            AddBox(68.45f, 73.15f, -17.62f, -11.80f, -4.20f, 2.325f, trisAshlar, 0.24f);
            AddBox(68.45f, 73.15f, 11.80f, 17.62f, -4.20f, 2.325f, trisAshlar, 0.24f);
            AddBox(69.80f, 73.05f, -11.85f, -8.18f, -4.20f, 2.325f, trisAshlar, 0.24f);
            AddBox(69.80f, 73.05f, 8.18f, 11.85f, -4.20f, 2.325f, trisAshlar, 0.24f);

            // 3. 北教堂七跨主体全周深层实心条石封底基座（u=75.42..144.88, v=-17.44..+17.44），彻底消除东西悬崖侧任何仰视角度的地面单层悬空感
            AddBox(75.42f, 144.88f, -17.44f, 17.44f, -5.40f, 3.298f, trisAshlar, 0.22f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(trisFlagstone, 0);
            mesh.SetTriangles(trisAshlar, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            int groundLayer = LayerMask.NameToLayer("Ground");
            var go = new GameObject(plinthObjName);
            if (blockRoot != null) go.transform.SetParent(blockRoot, false);
            else SceneManager.MoveGameObjectToScene(go, scene);
            if (groundLayer >= 0) go.layer = groundLayer;
            Undo.RegisterCreatedObjectUndo(go, "创建北教堂正门厚石门廊与深层石基");

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                GetOrCreateSanctuaryWeatheredFlagstoneMaterial(),
                GetOrCreateWeatheredPaleGothicStoneMaterial()
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            if (stairRoot != null)
            {
                MeshFilter stairMf = stairRoot.GetComponent<MeshFilter>();
                if (stairMf != null && stairMf.sharedMesh != null)
                {
                    PopulateMonumentalStoneStaircaseMesh(
                        stairMf.sharedMesh,
                        clearWidth: 16.4f,
                        totalDrop: 1.81f,
                        totalRun: 7.60f,
                        stepCount: 11,
                        buildSideCheekWalls: false);
                    MeshCollider stairMc = stairRoot.GetComponent<MeshCollider>();
                    if (stairMc != null)
                    {
                        stairMc.sharedMesh = null;
                        stairMc.sharedMesh = stairMf.sharedMesh;
                    }
                }

                if (groundLayer >= 0)
                {
                    const float stepRun = 7.60f / 11f;
                    CreateOrUpdateFlatDeckBox(
                        stairRoot,
                        "阶梯顶端门槛衔接平顺板",
                        new Vector3(0f, 0.014f, (stepRun + 0.04f - 2.95f) * 0.5f),
                        new Vector2(16.4f, stepRun + 2.99f),
                        groundLayer);
                }
            }
        }

        /// <summary>原地更新北教堂中殿破损红毯的连续微褶皱网格、512×2048毛须Alpha裁剪织锦贴图与高祭坛五级台阶红毯材质。</summary>
        private static void RefreshNorthCathedralCrimsonRunnerInScene(Scene scene)
        {
            Material stepCarpetMat = GetOrCreateCathedralCrimsonRunnerMaterial(forceRegenerate: true);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    if (mr.gameObject.name == "北教堂中殿_破损暗红灰仪式长毯")
                    {
                        MeshFilter mf = mr.GetComponent<MeshFilter>();
                        Mesh mesh = mf != null ? mf.sharedMesh : null;
                        if (mesh == null)
                        {
                            Directory.CreateDirectory(GeneratedMeshDir);
                            const string assetName = "CoA_NorthCathedral_TatteredCrimsonRunner";
                            string meshPath = GeneratedMeshDir + "/" + assetName + ".asset";
                            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                            if (mesh == null)
                            {
                                mesh = new Mesh { name = assetName };
                                AssetDatabase.CreateAsset(mesh, meshPath);
                            }
                            if (mf != null) mf.sharedMesh = mesh;
                        }

                        float zStart = 2.85f;
                        float zEnd = (mesh.vertexCount > 0 && mesh.bounds.max.z > 40f) ? mesh.bounds.max.z : 55.70f;
                        PopulateCathedralTatteredCrimsonRunnerMesh(mesh, zStart, zEnd);

                        Undo.RecordObject(mr, "更新北教堂破损织锦红地毯材质");
                        mr.sharedMaterial = GetOrCreateCathedralNaveTatteredRunnerMaterial(zStart, zEnd, forceRegenerate: true);
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = true;
                        EditorUtility.SetDirty(mr);
                    }
                    else if (mr.gameObject.name == "高祭坛五级红毯石阶与双翼副圣像台基")
                    {
                        Material[] mats = mr.sharedMaterials;
                        if (mats != null && mats.Length >= 2)
                        {
                            Undo.RecordObject(mr, "同步高祭坛五级台阶织锦红毯材质");
                            mats[1] = stepCarpetMat;
                            mr.sharedMaterials = mats;
                            EditorUtility.SetDirty(mr);
                        }
                    }
                }
            }
        }

        /// <summary>在不重载场景且不改动任何墓碑的前提下，原地裁剪石像入口上方悬空突出的S形山道末端地砖、隐藏重叠悬空的预制体石板组并压薄贴地全部装饰地砖。</summary>
        private static void TryApplyGolemEntranceTilesAndRoadTrimHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyGolemEntranceTilesAndRoadTrimHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_GolemTilesTrim.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == GolemEntranceTilesTrimStamp) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath) return;

            int trimmedSlabs = TrimSCanyonOverhangAtGolemEntranceInScene(active);
            int fixedTiles = FlattenAndGroundDecorativeTileSetsInScene(active);

            EditorSceneManager.MarkSceneDirty(active);
            AssetDatabase.SaveAssets();
            File.WriteAllText(stampPath, GolemEntranceTilesTrimStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地修齐石像入口地砖高度与悬空边缘（裁剪入口台阶上方悬挑三维石板 {trimmedSlabs} 块，处理装饰地砖组 {fixedTiles} 处，未改动任何墓碑）。");
        }

        /// <summary>原地收齐S形山道南端伸入石像入口五级石阶上方与右侧临渊护墙前方的悬空泥床与三维石板，并同步刷新平滑行走碰撞网格与入口阶顶衔接板。</summary>
        private static int TrimSCanyonOverhangAtGolemEntranceInScene(Scene scene)
        {
            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Quaternion arenaRot = Quaternion.LookRotation(new Vector3(-0.50f, 0f, -0.8660254f), Vector3.up);
            Quaternion invArenaRot = Quaternion.Inverse(arenaRot);
            int groundLayer = LayerMask.NameToLayer("Ground");
            int removedSlabs = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;

                    if (mf.gameObject.name == "石像全3D雕凿碎裂古石板双圈圆台_视角3标准" && groundLayer >= 0)
                    {
                        CreateOrUpdateFlushRampBox(
                            mf.transform,
                            "石像入口5级石阶平顺行走斜坡",
                            new Vector3(0f, 0.01f, -7.50f),
                            new Vector3(0f, 0.625f, -10.14f),
                            width: 5.26f,
                            groundLayer: groundLayer,
                            proudOffset: 0.024f,
                            thickness: 0.16f);
                        CreateOrUpdateFlatDeckBox(
                            mf.transform,
                            "石像入口阶顶衔接平顺板",
                            new Vector3(0f, 0.634f, -10.68f),
                            new Vector2(5.26f, 1.32f),
                            groundLayer);
                        continue;
                    }

                    if (mf.gameObject.name != "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路" && !mf.sharedMesh.name.Contains("SCanyon_VariantA"))
                    {
                        continue;
                    }

                    Mesh roadMesh = mf.sharedMesh;
                    if (roadMesh.subMeshCount < 2) continue;

                    Vector3[] verts = roadMesh.vertices;
                    int[] mudTris = roadMesh.GetTriangles(0);
                    int[] stoneTris = roadMesh.GetTriangles(1);
                    int[] skirtTris = roadMesh.subMeshCount > 2 ? roadMesh.GetTriangles(2) : null;

                    // 1. Submesh 1（三维倒角石板）：每块石板固定由54个三角索引组成，整块移除伸到五级入口石阶上方或右侧外坪上方的悬空石板，并将阶顶衔接处石板顶面压齐至台阶顶高。
                    var keptStone = new List<int>(stoneTris.Length);
                    if (stoneTris.Length % 54 == 0)
                    {
                        for (int b = 0; b + 53 < stoneTris.Length; b += 54)
                        {
                            float maxZ = float.NegativeInfinity;
                            float sumX = 0f;
                            float sumY = 0f;
                            for (int k = 0; k < 54; k++)
                            {
                                Vector3 lp = invArenaRot * (verts[stoneTris[b + k]] - gCenter);
                                if (lp.z > maxZ) maxZ = lp.z;
                                sumX += lp.x;
                                sumY += lp.y;
                            }
                            float avgX = sumX / 54f;
                            float avgY = sumY / 54f;
                            float allowMaxZ = Mathf.Abs(avgX) <= 2.65f ? -10.56f : -10.65f;
                            if (avgY > -0.5f && avgY < 1.6f && maxZ > allowMaxZ)
                            {
                                removedSlabs++;
                                continue;
                            }

                            for (int k = 0; k < 54; k++)
                            {
                                int vi = stoneTris[b + k];
                                Vector3 lp = invArenaRot * (verts[vi] - gCenter);
                                if (lp.z > -11.85f && lp.y > 0.616f && lp.y < 1.5f)
                                {
                                    lp.y = 0.616f;
                                    verts[vi] = gCenter + arenaRot * lp;
                                }
                                keptStone.Add(vi);
                            }
                        }
                    }
                    else
                    {
                        for (int t = 0; t + 2 < stoneTris.Length; t += 3)
                        {
                            Vector3 l0 = invArenaRot * (verts[stoneTris[t]] - gCenter);
                            Vector3 l1 = invArenaRot * (verts[stoneTris[t + 1]] - gCenter);
                            Vector3 l2 = invArenaRot * (verts[stoneTris[t + 2]] - gCenter);
                            if (Mathf.Max(l0.z, Mathf.Max(l1.z, l2.z)) > -10.58f && l0.y < 1.5f)
                            {
                                removedSlabs++;
                                continue;
                            }
                            keptStone.Add(stoneTris[t]);
                            keptStone.Add(stoneTris[t + 1]);
                            keptStone.Add(stoneTris[t + 2]);
                        }
                    }

                    // 2. Submesh 0（连续泥床）：将越过石像第一级台阶与左右弧形护墙的泥床顶点收回到阶顶下方与护墙后侧，并剔除坍缩为零面积的面片。
                    var mudVertUsed = new HashSet<int>(mudTris);
                    foreach (int vi in mudVertUsed)
                    {
                        Vector3 lp = invArenaRot * (verts[vi] - gCenter);
                        if (lp.z > -11.40f && lp.y > -0.5f && lp.y < 1.6f)
                        {
                            float cutZ = Mathf.Abs(lp.x) <= 2.62f ? -10.34f : -10.68f;
                            if (lp.z > cutZ)
                            {
                                lp.z = cutZ;
                            }
                            if (lp.z > -11.10f)
                            {
                                lp.y = Mathf.Min(lp.y, 0.586f);
                            }
                            verts[vi] = gCenter + arenaRot * lp;
                        }
                    }

                    var keptMud = new List<int>(mudTris.Length);
                    for (int t = 0; t + 2 < mudTris.Length; t += 3)
                    {
                        Vector3 v0 = verts[mudTris[t]];
                        Vector3 v1 = verts[mudTris[t + 1]];
                        Vector3 v2 = verts[mudTris[t + 2]];
                        if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude < 1e-6f)
                        {
                            continue;
                        }
                        keptMud.Add(mudTris[t]);
                        keptMud.Add(mudTris[t + 1]);
                        keptMud.Add(mudTris[t + 2]);
                    }

                    // 3. Submesh 2（东南断崖裙边）：移除深入石像圆台外护裙内部的悬挑裙边面片。
                    List<int> keptSkirt = null;
                    if (skirtTris != null)
                    {
                        keptSkirt = new List<int>(skirtTris.Length);
                        for (int t = 0; t + 2 < skirtTris.Length; t += 3)
                        {
                            Vector3 v0 = verts[skirtTris[t]];
                            Vector3 v1 = verts[skirtTris[t + 1]];
                            Vector3 v2 = verts[skirtTris[t + 2]];
                            if (Vector3.Cross(v1 - v0, v2 - v0).sqrMagnitude < 1e-6f) continue;
                            Vector3 lc = invArenaRot * (((v0 + v1 + v2) * (1f / 3f)) - gCenter);
                            if (lc.z > -10.58f && lc.y > -6.0f && lc.y < 1.6f)
                            {
                                continue;
                            }
                            keptSkirt.Add(skirtTris[t]);
                            keptSkirt.Add(skirtTris[t + 1]);
                            keptSkirt.Add(skirtTris[t + 2]);
                        }
                    }

                    roadMesh.vertices = verts;
                    roadMesh.SetTriangles(keptMud, 0);
                    roadMesh.SetTriangles(keptStone, 1);
                    if (keptSkirt != null)
                    {
                        roadMesh.SetTriangles(keptSkirt, 2);
                    }
                    roadMesh.RecalculateNormals();
                    roadMesh.RecalculateTangents();
                    roadMesh.RecalculateBounds();
                    EditorUtility.SetDirty(roadMesh);

                    MeshCollider mc = mf.GetComponent<MeshCollider>();
                    if (mc != null)
                    {
                        Undo.RecordObject(mc, "更新S形山道平滑行走碰撞网格");
                        Mesh smoothCol = BuildSCanyonSmoothCollisionMesh(roadMesh);
                        mc.sharedMesh = null;
                        mc.sharedMesh = smoothCol;
                        EditorUtility.SetDirty(mc);
                    }
                }
            }

            return removedSlabs;
        }

        /// <summary>原地关闭全部装饰地砖碰撞体，隐藏石像入口重叠悬空的预制体石板组，并将其余装饰地砖压薄贴合平滑地面（严格跳过全部墓碑）。</summary>
        private static int FlattenAndGroundDecorativeTileSetsInScene(Scene scene)
        {
            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Quaternion invArenaRot = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-0.50f, 0f, -0.8660254f), Vector3.up));
            int groundMask = LayerMask.GetMask("Ground");
            Physics.SyncTransforms();

            var tileSets = new List<Transform>(64);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                {
                    if (tr == null) continue;
                    string n = tr.name;
                    if (n.StartsWith("prefab_tile") || n.StartsWith("tile_"))
                    {
                        foreach (Collider col in tr.GetComponents<Collider>())
                        {
                            if (col != null && col.enabled)
                            {
                                Undo.RecordObject(col, "关闭装饰地砖碰撞体");
                                col.enabled = false;
                                EditorUtility.SetDirty(col);
                            }
                        }
                    }

                    if (n.StartsWith("prefab_tile_set"))
                    {
                        tileSets.Add(tr);
                    }
                }
            }

            Physics.SyncTransforms();
            int adjustedCount = 0;
            for (int i = 0; i < tileSets.Count; i++)
            {
                Transform tr = tileSets[i];
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;

                Vector3 lp = invArenaRot * (tr.position - gCenter);
                // 石像入口台阶与双圈场地本身已为完整三维雕凿石板，隐藏此处重复叠铺导致悬空挡视线的预制体石板组。
                if (lp.z > -13.8f && lp.z < 13.0f && Mathf.Abs(lp.x) < 12.0f && lp.y > -1.2f && lp.y < 2.2f)
                {
                    Undo.RecordObject(tr.gameObject, "隐藏石像入口重叠悬空装饰石板组");
                    tr.gameObject.SetActive(false);
                    EditorUtility.SetDirty(tr.gameObject);
                    adjustedCount++;
                    continue;
                }

                // prefab_tile_set自带绕X轴-90度基准旋转，局部Z轴对应世界竖直厚度；压薄局部Z轴至0.35并向下贴合Ground平滑路面。
                Undo.RecordObject(tr, "压薄并贴地装饰地砖组");
                Vector3 ls = tr.localScale;
                if (ls.z > 0.36f)
                {
                    tr.localScale = new Vector3(ls.x, ls.y, 0.35f);
                }

                if (groundMask != 0 && TryComputeMeshWorldBounds(tr.gameObject, out Bounds wb))
                {
                    Vector3 rayOrigin = new Vector3(wb.center.x, wb.max.y + 0.85f, wb.center.z);
                    if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 2.4f, groundMask, QueryTriggerInteraction.Ignore))
                    {
                        float desiredTopY = hit.point.y + 0.026f;
                        float deltaY = desiredTopY - wb.max.y;
                        if (Mathf.Abs(deltaY) > 0.008f && Mathf.Abs(deltaY) < 1.2f)
                        {
                            tr.position += new Vector3(0f, deltaY, 0f);
                        }
                    }
                }
                EditorUtility.SetDirty(tr);
                adjustedCount++;
            }

            return adjustedCount;
        }

        /// <summary>在不重载或保存场景、绝不恢复用户已删除的悬崖碎石的前提下，原地清除S形山道东南崖边越界石砖、内收石像入口与东南崖口拉伸高度图地形，并补齐直贯云海的三维三平面层岩峭壁。</summary>
        private static void TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplySCanyonSoutheastAbyssBricksAndCliffHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_SCanyonSoutheastAbyssFix.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == SCanyonSoutheastAbyssBricksAndCliffFixStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            Vector3 gCenter = new Vector3(-9.5f, -2.20f, -76.5f);
            Vector3 fwdAx = new Vector3(-0.50f, 0f, -0.8660254f);
            Quaternion arenaRot = Quaternion.LookRotation(fwdAx, Vector3.up);
            Quaternion invArenaRot = Quaternion.Inverse(arenaRot);

            float EvalGolemOuterRadius(float angRad)
            {
                float cx = Mathf.Cos(angRad);
                float cz = Mathf.Sin(angRad);
                float rx = cx < 0f ? 9.65f : 8.35f;
                float rz = cz > 0f ? 11.55f : 10.85f;
                return Mathf.Max(7.35f, 1f / Mathf.Sqrt((cx * cx) / (rx * rx) + (cz * cz) / (rz * rz)));
            }

            int loweredTerrainTexels = 0;
            int removedOuterBricks = 0;
            int rebuiltSkirtQuads = 0;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                // 1. 内收S形山道东南临渊敞口与石像半圆临渊台外侧越界露出的Terrain高度图断崖，同时压低石像圆台放射石砖下方隆起的地形（完全消除拉伸条纹与压盖放射石板现象）
                foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (ter == null || ter.terrainData == null) continue;
                    TerrainData td = ter.terrainData;
                    Vector3 terPos = ter.transform.position;
                    Vector3 terSize = td.size;
                    int hmRes = td.heightmapResolution;
                    if (hmRes < 2 || terSize.x <= 1f || terSize.y <= 1f || terSize.z <= 1f) continue;

                    int ixMin = Mathf.Clamp(Mathf.FloorToInt(((-28.0f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int ixMax = Mathf.Clamp(Mathf.CeilToInt(((24.0f - terPos.x) / terSize.x) * (hmRes - 1)), 0, hmRes - 1);
                    int izMin = Mathf.Clamp(Mathf.FloorToInt(((-98.0f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int izMax = Mathf.Clamp(Mathf.CeilToInt(((-46.0f - terPos.z) / terSize.z) * (hmRes - 1)), 0, hmRes - 1);
                    int w = ixMax - ixMin + 1;
                    int h = izMax - izMin + 1;
                    if (w <= 0 || h <= 0) continue;

                    float[,] subH = td.GetHeights(ixMin, izMin, w, h);
                    bool anyChanged = false;
                    for (int dz = 0; dz < h; dz++)
                    {
                        float wz = terPos.z + ((izMin + dz) / (float)(hmRes - 1)) * terSize.z;
                        for (int dx = 0; dx < w; dx++)
                        {
                            float wx = terPos.x + ((ixMin + dx) / (float)(hmRes - 1)) * terSize.x;
                            float wantWy = EvaluateWorldHeight(wx, wz);
                            float wantNorm = Mathf.Clamp01((wantWy - terPos.y) / terSize.y);
                            if (wantNorm < subH[dz, dx] - 0.00005f)
                            {
                                subH[dz, dx] = wantNorm;
                                loweredTerrainTexels++;
                                anyChanged = true;
                            }
                        }
                    }

                    if (anyChanged)
                    {
                        Undo.RegisterCompleteObjectUndo(td, "内收石像山道东南崖口与石像圆台外缘拉伸地形");
                        td.SetHeights(ixMin, izMin, subH);
                        ter.Flush();
                        EditorUtility.SetDirty(td);
                    }
                }

                // 2. 原地清理S形山道东南崖边飞出路外的石砖，并沿真实泥床东边界至石像圆台外壁重建直贯Y=-38m云海的三平面层岩峭壁
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (mf.gameObject.name != "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路" && !mf.sharedMesh.name.Contains("SCanyon_VariantA"))
                    {
                        continue;
                    }

                    Mesh roadMesh = mf.sharedMesh;
                    if (roadMesh.subMeshCount < 2) continue;

                    var verts = new List<Vector3>(roadMesh.vertices);
                    var norms = new List<Vector3>(roadMesh.normals);
                    var uvs = new List<Vector2>(roadMesh.uv);
                    while (norms.Count < verts.Count) norms.Add(Vector3.up);
                    while (uvs.Count < verts.Count) uvs.Add(Vector2.zero);

                    int[] mudTris = roadMesh.GetTriangles(0);
                    int[] stoneTris = roadMesh.GetTriangles(1);

                    // 统计Submesh 0泥床在Z∈[-72,-48]每米切片内的真实东侧悬崖边界偏移，用于精准识别越界石砖
                    const int zSliceCount = 26;
                    const float zSliceMin = -73.0f;
                    var sliceMaxEastLeft = new float[zSliceCount];
                    for (int s = 0; s < zSliceCount; s++) sliceMaxEastLeft[s] = 3.20f;

                    var usedMudVerts = new HashSet<int>(mudTris);
                    foreach (int vi in usedMudVerts)
                    {
                        Vector3 v = verts[vi];
                        if (v.z < zSliceMin || v.z > -47.0f) continue;
                        SignedDistanceToPolylineXZ(v.x, v.z, SCanyonPolyline, out _, out float sLeft, out _, out _);
                        int bin = Mathf.Clamp(Mathf.FloorToInt(v.z - zSliceMin), 0, zSliceCount - 1);
                        if (sLeft > sliceMaxEastLeft[bin])
                        {
                            sliceMaxEastLeft[bin] = sLeft;
                        }
                    }

                    float LookupMudEastLimit(float wz)
                    {
                        int bin = Mathf.Clamp(Mathf.FloorToInt(wz - zSliceMin), 0, zSliceCount - 1);
                        return sliceMaxEastLeft[bin];
                    }

                    // (2a) 剔除Submesh 1中位于东南悬崖敞口边缘或飞出崖外的54索引三维石砖与孤立石片
                    var keptStone = new List<int>(stoneTris.Length);
                    if (stoneTris.Length % 54 == 0)
                    {
                        for (int b = 0; b + 53 < stoneTris.Length; b += 54)
                        {
                            float sumZ = 0f;
                            float minLeft = float.PositiveInfinity;
                            float maxLeft = float.NegativeInfinity;
                            float maxLocalZ = float.NegativeInfinity;
                            float minLocalX = float.PositiveInfinity;

                            for (int k = 0; k < 54; k++)
                            {
                                Vector3 v = verts[stoneTris[b + k]];
                                sumZ += v.z;
                                SignedDistanceToPolylineXZ(v.x, v.z, SCanyonPolyline, out _, out float sLeft, out _, out _);
                                if (sLeft < minLeft) minLeft = sLeft;
                                if (sLeft > maxLeft) maxLeft = sLeft;

                                Vector3 lp = invArenaRot * (v - gCenter);
                                if (lp.z > maxLocalZ) maxLocalZ = lp.z;
                                if (lp.x < minLocalX) minLocalX = lp.x;
                            }

                            float avgZ = sumZ / 54f;
                            bool dropBrick = false;
                            if (avgZ < -49.0f)
                            {
                                float mudLim = LookupMudEastLimit(avgZ);
                                // 整块位于路东悬崖肩带外侧的压顶石砖/散石片（minLeft>1.90m），或外角逼近悬崖泥边0.50m以内的越界石砖一律移除
                                if (minLeft > 1.90f || maxLeft > Mathf.Min(2.30f, mudLim - 0.50f))
                                {
                                    dropBrick = true;
                                }
                                if (maxLocalZ > -10.58f || (maxLocalZ > -12.8f && minLocalX < -2.65f))
                                {
                                    dropBrick = true;
                                }
                            }

                            if (dropBrick)
                            {
                                removedOuterBricks++;
                                continue;
                            }

                            for (int k = 0; k < 54; k++)
                            {
                                keptStone.Add(stoneTris[b + k]);
                            }
                        }
                    }
                    else
                    {
                        keptStone.AddRange(stoneTris);
                    }

                    // (2b) 从Submesh 0泥床三角网中提取东南临渊敞口（Z<=-49.6m且位于路东sLeft>1.0m）的精确拓扑外边界点列
                    var edgeSet = new HashSet<long>();
                    for (int t = 0; t + 2 < mudTris.Length; t += 3)
                    {
                        int i0 = mudTris[t];
                        int i1 = mudTris[t + 1];
                        int i2 = mudTris[t + 2];
                        edgeSet.Add(((long)i0 << 32) | (uint)i1);
                        edgeSet.Add(((long)i1 << 32) | (uint)i2);
                        edgeSet.Add(((long)i2 << 32) | (uint)i0);
                    }

                    var nextBoundaryVert = new Dictionary<int, int>();
                    var candidateStarts = new List<int>();
                    for (int t = 0; t + 2 < mudTris.Length; t += 3)
                    {
                        int[] tri = { mudTris[t], mudTris[t + 1], mudTris[t + 2] };
                        for (int e = 0; e < 3; e++)
                        {
                            int a = tri[e];
                            int b = tri[(e + 1) % 3];
                            long revKey = ((long)b << 32) | (uint)a;
                            if (edgeSet.Contains(revKey)) continue;

                            Vector3 mid = 0.5f * (verts[a] + verts[b]);
                            if (mid.z > -49.0f) continue;
                            SignedDistanceToPolylineXZ(mid.x, mid.z, SCanyonPolyline, out _, out float sLeft, out _, out _);
                            if (sLeft < 1.15f) continue;

                            Vector3 lpMid = invArenaRot * (mid - gCenter);
                            // 排除石像入口五级石阶正上方横切边（|lp.x|<=2.60且lp.z>-10.75），只保留东侧临渊崖唇外边界
                            if (lpMid.z > -10.75f && lpMid.x > -2.55f) continue;

                            if (!nextBoundaryVert.ContainsKey(a))
                            {
                                nextBoundaryVert[a] = b;
                                candidateStarts.Add(a);
                            }
                        }
                    }

                    // 选择最北端（Z最大）的东侧边界起点，按拓扑连接向南追踪至石像入口左外撇护墙外侧
                    var mudRimPts = new List<Vector3>(48);
                    if (candidateStarts.Count > 0)
                    {
                        int bestStart = candidateStarts[0];
                        float bestZ = verts[bestStart].z;
                        for (int i = 1; i < candidateStarts.Count; i++)
                        {
                            int cv = candidateStarts[i];
                            if (verts[cv].z > bestZ)
                            {
                                bestZ = verts[cv].z;
                                bestStart = cv;
                            }
                        }

                        var visited = new HashSet<int>();
                        int cur = bestStart;
                        // 若有上游连接点也先回溯到真正起点
                        var prevMap = new Dictionary<int, int>();
                        foreach (var kv in nextBoundaryVert)
                        {
                            prevMap[kv.Value] = kv.Key;
                        }
                        int backGuard = 0;
                        while (prevMap.TryGetValue(cur, out int prv) && backGuard++ < 64 && !visited.Contains(prv))
                        {
                            visited.Add(cur);
                            cur = prv;
                        }

                        visited.Clear();
                        mudRimPts.Add(verts[cur]);
                        visited.Add(cur);
                        while (nextBoundaryVert.TryGetValue(cur, out int nxt) && !visited.Contains(nxt))
                        {
                            visited.Add(nxt);
                            mudRimPts.Add(verts[nxt]);
                            cur = nxt;
                        }

                        // 确保按从北向南（Z递减）排列
                        if (mudRimPts.Count >= 2 && mudRimPts[0].z < mudRimPts[mudRimPts.Count - 1].z)
                        {
                            mudRimPts.Reverse();
                        }
                    }

                    var newSkirtTris = new List<int>(8192);
                    float[] dropTiers = { 0.0f, 0.90f, 2.25f, 4.30f, 7.20f, 11.40f, 17.20f, 25.50f, 36.80f };
                    float[] outBulges = { 0.0f, 0.16f, 0.34f, 0.22f, 0.44f, 0.18f, -0.15f, -0.55f, -1.15f };

                    // (2c) 沿S形山道东南泥唇向下生成8级多折面三维层岩绝壁（直抵Y=-38m云海深处）
                    if (mudRimPts.Count >= 2)
                    {
                        int nMud = mudRimPts.Count;
                        var outDirs = new Vector3[nMud];
                        for (int i = 0; i < nMud; i++)
                        {
                            Vector3 prev = mudRimPts[Mathf.Max(0, i - 1)];
                            Vector3 next = mudRimPts[Mathf.Min(nMud - 1, i + 1)];
                            Vector3 tang = next - prev;
                            tang.y = 0f;
                            if (tang.sqrMagnitude < 1e-6f) tang = Vector3.back;
                            tang.Normalize();
                            // 从北向南（-Z）前进时，左侧法线(-tang.z, 0, tang.x)恒朝东/东南深渊外侧
                            outDirs[i] = new Vector3(-tang.z, 0f, tang.x).normalized;
                        }

                        for (int i = 0; i < nMud - 1; i++)
                        {
                            Vector3 topA = mudRimPts[i];
                            Vector3 topB = mudRimPts[i + 1];
                            Vector3 outA = outDirs[i];
                            Vector3 outB = outDirs[i + 1];

                            for (int tr = 0; tr < dropTiers.Length - 1; tr++)
                            {
                                float jA0 = tr == 0 ? 0f : (CliffValueNoise2D(i * 0.58f, tr * 1.7f, 9547) - 0.45f) * 0.40f;
                                float jB0 = tr == 0 ? 0f : (CliffValueNoise2D((i + 1) * 0.58f, tr * 1.7f, 9547) - 0.45f) * 0.40f;
                                float jA1 = (CliffValueNoise2D(i * 0.58f, (tr + 1) * 1.7f, 9547) - 0.45f) * 0.40f;
                                float jB1 = (CliffValueNoise2D((i + 1) * 0.58f, (tr + 1) * 1.7f, 9547) - 0.45f) * 0.40f;

                                Vector3 pA0 = topA + outA * (outBulges[tr] + jA0) + Vector3.down * dropTiers[tr];
                                Vector3 pB0 = topB + outB * (outBulges[tr] + jB0) + Vector3.down * dropTiers[tr];
                                Vector3 pA1 = topA + outA * (outBulges[tr + 1] + jA1) + Vector3.down * dropTiers[tr + 1];
                                Vector3 pB1 = topB + outB * (outBulges[tr + 1] + jB1) + Vector3.down * dropTiers[tr + 1];

                                Vector3 hintOut = ((outA + outB) * 0.5f + Vector3.up * (tr < 2 ? 0.10f : -0.08f)).normalized;
                                AppendQuadOutward(verts, norms, uvs, newSkirtTris,
                                    pA1, pB1, pB0, pA0,
                                    new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 0f),
                                    new Vector2((i + 1) * 0.25f, 0.5f), new Vector2(i * 0.25f, 0.5f),
                                    hintOut);
                                rebuiltSkirtQuads++;
                            }
                        }

                        // (2d) 封合S形山道南端泥唇与石像圆台东北外弧之间的肩部岩面，并沿石像圆台东侧外壁下方（Y=-4.75m至-38m）补齐深渊三维层岩托壁
                        const int golemArcSegs = 16;
                        var golemRimTop = new Vector3[golemArcSegs + 1];
                        var golemOutDirs = new Vector3[golemArcSegs + 1];
                        for (int g = 0; g <= golemArcSegs; g++)
                        {
                            float deg = Mathf.Lerp(252f, 152f, g / (float)golemArcSegs);
                            float rad = deg * Mathf.Deg2Rad;
                            float ro = EvalGolemOuterRadius(rad);
                            Vector3 localDir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                            // 顶缘内缩0.24m藏于石像圆台自带的2.65m外石裙内部（杜绝与圆台外裙共面闪烁），在-2.65m以下自然向外挑出承接整座石像圆台
                            golemRimTop[g] = gCenter + arenaRot * new Vector3(localDir.x * (ro - 0.24f), -0.08f, localDir.z * (ro - 0.24f));
                            golemOutDirs[g] = (arenaRot * localDir).normalized;
                        }

                        // 连接S形山道最后一个泥唇点至石像圆台252度东北肩点，消除两段悬崖交接处的三角缝隙
                        Vector3 joinTopA = mudRimPts[nMud - 1];
                        Vector3 joinTopB = golemRimTop[0];
                        Vector3 joinOutA = outDirs[nMud - 1];
                        Vector3 joinOutB = golemOutDirs[0];
                        Vector3 stairCornerIn = gCenter + arenaRot * new Vector3(-2.70f, 0.56f, -10.66f);
                        Vector3 flareShoulderIn = gCenter + arenaRot * new Vector3(-3.35f, -0.04f, -10.10f);
                        AppendQuadOutward(verts, norms, uvs, newSkirtTris,
                            flareShoulderIn, joinTopB, joinTopA, stairCornerIn,
                            Vector2.zero, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                            (Vector3.up + joinOutA * 0.5f).normalized);

                        for (int tr = 0; tr < dropTiers.Length - 1; tr++)
                        {
                            float b0 = (tr == 0) ? 0f : (outBulges[tr] + 0.12f);
                            float b1 = outBulges[tr + 1] + 0.16f;
                            Vector3 pA0 = joinTopA + joinOutA * b0 + Vector3.down * dropTiers[tr];
                            Vector3 pB0 = joinTopB + joinOutB * b0 + Vector3.down * dropTiers[tr];
                            Vector3 pA1 = joinTopA + joinOutA * b1 + Vector3.down * dropTiers[tr + 1];
                            Vector3 pB1 = joinTopB + joinOutB * b1 + Vector3.down * dropTiers[tr + 1];
                            AppendQuadOutward(verts, norms, uvs, newSkirtTris,
                                pA1, pB1, pB0, pA0,
                                Vector2.zero, new Vector2(0.3f, 0f), new Vector2(0.3f, 0.5f), new Vector2(0f, 0.5f),
                                ((joinOutA + joinOutB) * 0.5f).normalized);
                            rebuiltSkirtQuads++;
                        }

                        float[] golemDrops = { 0.0f, 2.48f, 2.75f, 4.60f, 7.60f, 12.00f, 18.20f, 26.50f, 36.20f };
                        float[] golemBulges = { 0.0f, 0.0f, 0.36f, 0.48f, 0.34f, 0.12f, -0.20f, -0.60f, -1.20f };
                        for (int g = 0; g < golemArcSegs; g++)
                        {
                            Vector3 topA = golemRimTop[g];
                            Vector3 topB = golemRimTop[g + 1];
                            Vector3 outA = golemOutDirs[g];
                            Vector3 outB = golemOutDirs[g + 1];

                            for (int tr = 0; tr < golemDrops.Length - 1; tr++)
                            {
                                float jA0 = tr <= 1 ? 0f : (CliffValueNoise2D(g * 0.62f, tr * 1.9f, 9721) - 0.45f) * 0.36f;
                                float jB0 = tr <= 1 ? 0f : (CliffValueNoise2D((g + 1) * 0.62f, tr * 1.9f, 9721) - 0.45f) * 0.36f;
                                float jA1 = tr == 0 ? 0f : (CliffValueNoise2D(g * 0.62f, (tr + 1) * 1.9f, 9721) - 0.45f) * 0.36f;
                                float jB1 = tr == 0 ? 0f : (CliffValueNoise2D((g + 1) * 0.62f, (tr + 1) * 1.9f, 9721) - 0.45f) * 0.36f;

                                Vector3 pA0 = topA + outA * (golemBulges[tr] + jA0) + Vector3.down * golemDrops[tr];
                                Vector3 pB0 = topB + outB * (golemBulges[tr] + jB0) + Vector3.down * golemDrops[tr];
                                Vector3 pA1 = topA + outA * (golemBulges[tr + 1] + jA1) + Vector3.down * golemDrops[tr + 1];
                                Vector3 pB1 = topB + outB * (golemBulges[tr + 1] + jB1) + Vector3.down * golemDrops[tr + 1];

                                Vector3 hintOut = ((outA + outB) * 0.5f + Vector3.up * (tr == 1 ? 0.35f : -0.06f)).normalized;
                                AppendQuadOutward(verts, norms, uvs, newSkirtTris,
                                    pA1, pB1, pB0, pA0,
                                    new Vector2(g * 0.25f, 0f), new Vector2((g + 1) * 0.25f, 0f),
                                    new Vector2((g + 1) * 0.25f, 0.5f), new Vector2(g * 0.25f, 0.5f),
                                    hintOut);
                                rebuiltSkirtQuads++;
                            }
                        }
                    }

                    Undo.RecordObject(roadMesh, "清除东南悬崖外露石砖并补齐深渊三维层岩壁");
                    roadMesh.subMeshCount = 3;
                    roadMesh.SetVertices(verts);
                    roadMesh.SetNormals(norms);
                    roadMesh.SetUVs(0, uvs);
                    roadMesh.SetTriangles(mudTris, 0);
                    roadMesh.SetTriangles(keptStone, 1);
                    roadMesh.SetTriangles(newSkirtTris, 2);
                    roadMesh.RecalculateTangents();
                    roadMesh.RecalculateBounds();
                    EditorUtility.SetDirty(roadMesh);
                    AssetDatabase.SaveAssetIfDirty(roadMesh);

                    if (mf.TryGetComponent(out MeshRenderer mr))
                    {
                        Material[] mats = mr.sharedMaterials;
                        if (mats == null || mats.Length < 3 || mats[2] == null)
                        {
                            Undo.RecordObject(mr, "补齐S形山道第三子网格三维层岩材质");
                            mr.sharedMaterials = new[]
                            {
                                GetOrCreateSCanyonVariantADarkWetMudMaterial(),
                                GetOrCreateChiseledWetSlateSlabMaterial(lighterPlazaTone: false),
                                GetOrCreateSculptedCliffModuleMaterial()
                            };
                            EditorUtility.SetDirty(mr);
                        }
                    }

                    if (mf.TryGetComponent(out MeshCollider mc))
                    {
                        Mesh refreshedCol = BuildSCanyonSmoothCollisionMesh(roadMesh);
                        if (refreshedCol != null)
                        {
                            Undo.RecordObject(mc, "同步刷新S形山道平滑行走碰撞体");
                            mc.sharedMesh = null;
                            mc.sharedMesh = refreshedCol;
                            EditorUtility.SetDirty(mc);
                            AssetDatabase.SaveAssetIfDirty(refreshedCol);
                        }
                    }
                }
            }

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(active);
            SceneView.RepaintAll();

            File.WriteAllText(stampPath, SCanyonSoutheastAbyssBricksAndCliffFixStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地清除S形山道东南崖边越界石砖并消除拉伸地形纹理（移除越界外露石砖={removedOuterBricks}块，内收下沉地形像素={loweredTerrainTexels}个，重建直贯云海三维三平面层岩壁面片={rebuiltSkirtQuads}块；未恢复用户已删悬崖石头，未重载或自动保存场景）。");
        }

        /// <summary>在不重载或自动保存场景、不恢复任何已删石头的前提下，把实心大山体、扫描巨石与三维厚石板共用主材质恢复为单面剔除（_Cull=2），仅将专用双面层岩材质（_Cull=0）赋给单层未封口薄片悬崖裙边。</summary>
        private static void TryApplyCliffAndRimDoubleSidedNoCullHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplyCliffAndRimDoubleSidedNoCullHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_CliffDoubleSidedNoCull.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == CliffAndRimDoubleSidedNoCullStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            // 1. 将全图实心大山体、扫描巨石与大面积三维厚石板共用的主材质全部恢复为单面背面剔除（_Cull = 2 = CullMode.Back）
            string[] restoreSingleSidedMatNames =
            {
                "CoA_SculptedCliffSlate.mat",
                "CoA_WetGorgeStrata.mat",
                "CoA_AbyssBrinkDarkSlate.mat",
                "CoA_DarkCharcoalSanctuarySlate.mat",
                "CoA_SlateMossBoulder.mat",
                "AshCliffLimestone.mat",
                "CoA_ChiseledWetSlateSlab.mat",
                "CoA_ChiseledSilverPlazaSlab.mat",
                "CoA_DarkCreviceMortar.mat",
                "CoA_WeatheredRuinAshlar_Main.mat"
            };

            int restoredSingleSidedCount = 0;
            for (int i = 0; i < restoreSingleSidedMatNames.Length; i++)
            {
                string matPath = GeneratedMatDir + "/" + restoreSingleSidedMatNames[i];
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat != null && mat.HasProperty("_Cull") && Mathf.Abs(mat.GetFloat("_Cull") - 2f) > 0.001f)
                {
                    Undo.RecordObject(mat, "恢复实心山石与三维石板主材质单面背面剔除");
                    mat.SetFloat("_Cull", 2f);
                    EditorUtility.SetDirty(mat);
                    AssetDatabase.SaveAssetIfDirty(mat);
                    restoredSingleSidedCount++;
                }
            }

            // 2. 创建或更新专门用于薄片裙边的双面层岩材质（CoA_SculptedCliffSlate_DoubleSided.mat，_Cull = 0）
            s_SculptedCliffMat = null;
            s_SculptedCliffDoubleSidedMat = null;
            Material doubleSidedCliffMat = GetOrCreateSculptedCliffDoubleSidedMaterial();
            if (doubleSidedCliffMat != null)
            {
                AssetDatabase.SaveAssetIfDirty(doubleSidedCliffMat);
            }

            // S形山道第0号水平泥床子网格在翻转法线朝上后同样保持单面背面剔除（_Cull=2），避免无谓的双面渲染与阴影投射开销
            Material scMudMat = GetOrCreateSCanyonVariantADarkWetMudMaterial();
            if (scMudMat != null)
            {
                AssetDatabase.SaveAssetIfDirty(scMudMat);
            }

            // 3. 在当前打开场景中仅对单层未封口的薄片悬崖裙边绑定专用双面材质，其余400万面实心山石保持单面渲染
            int reboundThinSkirtRenderers = 0;
            if (doubleSidedCliffMat != null)
            {
                foreach (GameObject root in active.GetRootGameObjects())
                {
                    if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                    {
                        continue;
                    }

                    foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr == null) continue;
                        string goName = mr.gameObject.name;

                        if (goName == "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路")
                        {
                            Material[] mats = mr.sharedMaterials;
                            if (mats != null && mats.Length >= 3 && mats[2] != doubleSidedCliffMat)
                            {
                                Undo.RecordObject(mr, "为S形山道东南薄片悬崖裙边绑定专用双面层岩材质");
                                mats[2] = doubleSidedCliffMat;
                                mr.sharedMaterials = mats;
                                EditorUtility.SetDirty(mr);
                                reboundThinSkirtRenderers++;
                            }
                        }
                        else if (goName == "CoA_Cliff_Core_CoA_Cliff_SoutheastOuterAbyss"
                                 || goName == "山巅前庭东南外缘实心层理基岩承托裙座"
                                 || goName == "C形悬崖路外侧厚实层岩崖台与内侧5级折裂黑岩矮阶")
                        {
                            if (mr.sharedMaterial != doubleSidedCliffMat)
                            {
                                Undo.RecordObject(mr, "为单层悬崖裙边绑定专用双面层岩材质");
                                mr.sharedMaterial = doubleSidedCliffMat;
                                EditorUtility.SetDirty(mr);
                                reboundThinSkirtRenderers++;
                            }
                        }
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(active);
            SceneView.RepaintAll();
            File.WriteAllText(stampPath, CliffAndRimDoubleSidedNoCullStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已完成实心山石单面剔除与薄片悬崖裙边双面材质拆分（恢复单面_Cull=2公共主材质={restoredSingleSidedCount}个，绑定专用双面材质薄片裙边={reboundThinSkirtRenderers}处；未重载或自动保存场景）。");
        }

        /// <summary>在不重载或自动保存场景的前提下，原地修复S形山道第0号泥床子网格反向朝下的三角面绕序与法线，并将泥床材质同步为单面剔除（_Cull=2）的冷银灰砂砾岩土色调。</summary>
        private static void TryApplySCanyonMudNormalsAndAshToneHotfix()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryApplySCanyonMudNormalsAndAshToneHotfix;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string stampPath = Path.Combine(Directory.GetCurrentDirectory(), "Library", "CoA_SCanyonMudNormalsAndAshTone.txt");
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == SCanyonMudNormalsAndAshToneStamp)
            {
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || active.path != TargetScenePath)
            {
                return;
            }

            Material updatedMudMat = GetOrCreateSCanyonVariantADarkWetMudMaterial();
            if (updatedMudMat != null)
            {
                AssetDatabase.SaveAssetIfDirty(updatedMudMat);
            }

            Material doubleSidedCliffMat = GetOrCreateSculptedCliffDoubleSidedMaterial();
            if (doubleSidedCliffMat != null)
            {
                AssetDatabase.SaveAssetIfDirty(doubleSidedCliffMat);
            }

            int flippedMudTriangles = 0;
            int updatedMudVertices = 0;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (root == null || root.name == "PlayerHandle" || root.name == "关卡敌人与Boss配置" || root.GetComponent<Canvas>() != null)
                {
                    continue;
                }

                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (mf.gameObject.name != "S形山道变体A_水密封缝泥床与破碎裂纹湿石板路" && !mf.sharedMesh.name.Contains("SCanyon_VariantA"))
                    {
                        continue;
                    }

                    Mesh roadMesh = mf.sharedMesh;
                    if (roadMesh.subMeshCount < 1) continue;

                    Undo.RecordObject(roadMesh, "翻转S形山道第0号泥床子网格朝上绕序与法线");

                    Vector3[] verts = roadMesh.vertices;
                    Vector3[] norms = roadMesh.normals;
                    if (norms == null || norms.Length != verts.Length)
                    {
                        norms = new Vector3[verts.Length];
                        for (int i = 0; i < norms.Length; i++) norms[i] = Vector3.up;
                    }

                    var usedInOtherSubmeshes = new bool[verts.Length];
                    for (int sm = 1; sm < roadMesh.subMeshCount; sm++)
                    {
                        int[] otherTris = roadMesh.GetTriangles(sm);
                        for (int k = 0; k < otherTris.Length; k++)
                        {
                            int vi = otherTris[k];
                            if (vi >= 0 && vi < usedInOtherSubmeshes.Length)
                            {
                                usedInOtherSubmeshes[vi] = true;
                            }
                        }
                    }

                    int[] mudTris = roadMesh.GetTriangles(0);
                    var mudNormalAccum = new Vector3[verts.Length];
                    var usedInMud = new bool[verts.Length];

                    for (int t = 0; t + 2 < mudTris.Length; t += 3)
                    {
                        int i0 = mudTris[t];
                        int i1 = mudTris[t + 1];
                        int i2 = mudTris[t + 2];

                        Vector3 cross = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                        if (cross.y < 0f)
                        {
                            mudTris[t + 1] = i2;
                            mudTris[t + 2] = i1;
                            int tmp = i1;
                            i1 = i2;
                            i2 = tmp;
                            cross = -cross;
                            flippedMudTriangles++;
                        }

                        usedInMud[i0] = true;
                        usedInMud[i1] = true;
                        usedInMud[i2] = true;
                        mudNormalAccum[i0] += cross;
                        mudNormalAccum[i1] += cross;
                        mudNormalAccum[i2] += cross;
                    }

                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        if (usedInMud[vi] && !usedInOtherSubmeshes[vi])
                        {
                            Vector3 n = mudNormalAccum[vi];
                            norms[vi] = n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up;
                            if (norms[vi].y < 0.05f)
                            {
                                norms[vi] = new Vector3(norms[vi].x, Mathf.Abs(norms[vi].y) + 0.25f, norms[vi].z).normalized;
                            }
                            updatedMudVertices++;
                        }
                    }

                    roadMesh.SetTriangles(mudTris, 0);
                    roadMesh.SetNormals(norms);
                    roadMesh.RecalculateTangents();
                    roadMesh.RecalculateBounds();
                    EditorUtility.SetDirty(roadMesh);
                    AssetDatabase.SaveAssetIfDirty(roadMesh);

                    if (mf.TryGetComponent(out MeshRenderer mr))
                    {
                        Material[] mats = mr.sharedMaterials;
                        if (mats != null && mats.Length >= 1)
                        {
                            bool matChanged = false;
                            if (updatedMudMat != null && mats[0] != updatedMudMat)
                            {
                                mats[0] = updatedMudMat;
                                matChanged = true;
                            }
                            if (mats.Length >= 3 && doubleSidedCliffMat != null && mats[2] != doubleSidedCliffMat)
                            {
                                mats[2] = doubleSidedCliffMat;
                                matChanged = true;
                            }
                            if (matChanged)
                            {
                                Undo.RecordObject(mr, "同步S形山道单面冷灰泥床与双面悬崖裙边材质");
                                mr.sharedMaterials = mats;
                                EditorUtility.SetDirty(mr);
                            }
                        }
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(active);
            SceneView.RepaintAll();
            File.WriteAllText(stampPath, SCanyonMudNormalsAndAshToneStamp);
            Debug.Log($"[CemeteryOfAshFullRouteBuilder] 已原地修复S形山道第0号泥床子网格朝下法线并恢复冷银灰单面底床材质（翻转朝下三角面={flippedMudTriangles}个，重算朝上泥床顶点法线={updatedMudVertices}个；泥床_Cull=2单面剔除，未重载或自动保存场景）。");
        }
    }
}
