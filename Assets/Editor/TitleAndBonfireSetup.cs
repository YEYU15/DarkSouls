using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>导入Blender篝火模型与贴图、生成URP材质与篝火预制体、在《灰烬墓地》部署三座实体篝火，并构建《又是类魂》独立入口场景与多存档离线校验。</summary>
public static class TitleAndBonfireSetup
{
    /// <summary>Blender导出的螺旋残剑灰烬篝火FBX模型路径。</summary>
    private const string BonfireFbxPath = "Assets/Art/Models/Environment/Bonfire/CoiledSwordBonfire.fbx";

    /// <summary>篝火贴图所在目录路径。</summary>
    private const string BonfireTexDir = "Assets/Art/Textures/Environment/Bonfire";

    /// <summary>生成的篝火URP材质存放目录路径。</summary>
    private const string BonfireMatDir = "Assets/Art/Materials/Environment/Bonfire";

    /// <summary>生成的篝火完整交互预制体路径。</summary>
    private const string BonfirePrefabPath = "Assets/Art/Prefabs/Environment/CoiledSwordBonfire.prefab";

    /// <summary>《又是类魂》主界面背景贴图路径。</summary>
    private const string TitleBackdropTexPath = "Assets/Art/Textures/UI/TitleScreenBackdrop.png";

    /// <summary>共享物品目录资产路径。</summary>
    private const string ItemCatalogAssetPath = "Assets/Data/Inventory/ItemCatalog.asset";

    /// <summary>局内一级主菜单预制体路径。</summary>
    private const string MainMenuPrefabPath = "Assets/Art/Prefabs/UI/MainMenu.prefab";

    /// <summary>《灰烬墓地》场景中承载三座正式篝火的根物体名称。</summary>
    private const string SceneBonfiresRootName = "关卡篝火配置";

    /// <summary>编辑器菜单与命令行批处理共用的全套构建与校验入口。</summary>
    [MenuItem("Tools/Scenes/Build Title Screen And Cemetery Bonfires")]
    public static void BuildAllAndVerify()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureTextureImporters();
        Material matStones = CreateOrUpdateUrpMaterial(
            BonfireMatDir + "/Mat_BonfireStones.mat",
            BonfireTexDir + "/BonfireStone_Albedo.png",
            BonfireTexDir + "/BonfireStone_Normal.png",
            emissionTexPath: null,
            emissionColor: Color.black,
            metallic: 0.04f,
            smoothness: 0.16f);

        Material matAshLogs = CreateOrUpdateUrpMaterial(
            BonfireMatDir + "/Mat_BonfireAshAndLogs.mat",
            BonfireTexDir + "/BonfireAshLog_Albedo.png",
            BonfireTexDir + "/BonfireAshLog_Normal.png",
            emissionTexPath: BonfireTexDir + "/BonfireAshLog_Emission.png",
            emissionColor: new Color(0.24f, 0.14f, 0.05f, 1f),
            metallic: 0.0f,
            smoothness: 0.08f);

        Material matBones = CreateOrUpdateUrpMaterial(
            BonfireMatDir + "/Mat_BonfireBones.mat",
            BonfireTexDir + "/BonfireBone_Albedo.png",
            normalTexPath: null,
            emissionTexPath: null,
            emissionColor: Color.black,
            metallic: 0.0f,
            smoothness: 0.25f);

        Material matSword = CreateOrUpdateUrpMaterial(
            BonfireMatDir + "/Mat_BonfireCoiledSword.mat",
            BonfireTexDir + "/BonfireSword_Albedo.png",
            BonfireTexDir + "/BonfireSword_Normal.png",
            emissionTexPath: BonfireTexDir + "/BonfireSword_Emission.png",
            emissionColor: new Color(0.03f, 0.015f, 0.005f, 1f),
            metallic: 0.80f,
            smoothness: 0.52f);

        Material matFlame = CreateOrUpdateFlameMaterial(BonfireMatDir + "/Mat_BonfireFlame.mat");

        GameObject bonfirePrefab = BuildBonfirePrefab(matStones, matAshLogs, matBones, matSword, matFlame);
        DeployBonfiresInCemeteryOfAsh(bonfirePrefab);
        BuildStandaloneTitleScene();
        UpdateEditorBuildSettings();
        AssetDatabase.SaveAssets();

        VerifyOfflineSaveSlots();
        VerifyScenesAndAssets();

        Debug.Log("[TitleAndBonfireSetup] 《又是类魂》独立入口场景、三槽位存档、Blender篝火模型预制体与《灰烬墓地》三座篝火全部构建与离线校验通过！");
    }

    /// <summary>将篝火法线贴图设为NormalMap导入类型，并将《又是类魂》背景贴图设为无Mipmap的高清UI Sprite。</summary>
    private static void ConfigureTextureImporters()
    {
        string[] normalPaths =
        {
            BonfireTexDir + "/BonfireStone_Normal.png",
            BonfireTexDir + "/BonfireAshLog_Normal.png",
            BonfireTexDir + "/BonfireSword_Normal.png"
        };

        foreach (string path in normalPaths)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        if (AssetImporter.GetAtPath(TitleBackdropTexPath) is TextureImporter uiImporter)
        {
            bool changed = false;
            if (uiImporter.textureType != TextureImporterType.Sprite)
            {
                uiImporter.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (uiImporter.spriteImportMode != SpriteImportMode.Single)
            {
                uiImporter.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (uiImporter.mipmapEnabled)
            {
                uiImporter.mipmapEnabled = false;
                changed = true;
            }
            if (uiImporter.maxTextureSize < 2048)
            {
                uiImporter.maxTextureSize = 2048;
                changed = true;
            }
            if (changed)
                uiImporter.SaveAndReimport();
        }
    }

    /// <summary>创建或更新使用Universal Render Pipeline/Lit着色器的篝火部件材质，并在有自发光贴图时保留_EMISSION关键字。</summary>
    private static Material CreateOrUpdateUrpMaterial(
        string matPath,
        string albedoTexPath,
        string normalTexPath,
        string emissionTexPath,
        Color emissionColor,
        float metallic,
        float smoothness)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(matPath) ?? BonfireMatDir);
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null)
            throw new InvalidOperationException("未找到 Universal Render Pipeline/Lit 着色器。");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(litShader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = litShader;
        }

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoTexPath);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (!string.IsNullOrEmpty(normalTexPath))
        {
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalTexPath);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1.0f);
            mat.EnableKeyword("_NORMALMAP");
        }

        if (!string.IsNullOrEmpty(emissionTexPath))
        {
            Texture2D emission = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionTexPath);
            mat.SetTexture("_EmissionMap", emission);
            mat.SetColor("_EmissionColor", emissionColor);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>创建或更新使用DarkSouls/Effects/BonfireFlame着色器的篝火火焰共享材质。</summary>
    private static Material CreateOrUpdateFlameMaterial(string matPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(matPath) ?? BonfireMatDir);
        Shader flameShader = Shader.Find("DarkSouls/Effects/BonfireFlame");
        if (flameShader == null)
            throw new InvalidOperationException("未找到 DarkSouls/Effects/BonfireFlame 着色器，请检查编译是否报错。");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(flameShader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = flameShader;
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>组装包含Blender四部件网格、实体防穿模碰撞体、火焰余烬特效组件与Caster层交互触发器的完整篝火预制体。</summary>
    private static GameObject BuildBonfirePrefab(
        Material matStones,
        Material matAshLogs,
        Material matBones,
        Material matSword,
        Material matFlame)
    {
        string prefabFolder = Path.GetDirectoryName(BonfirePrefabPath) ?? "Assets/Art/Prefabs/Environment";
        Directory.CreateDirectory(prefabFolder);

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BonfireFbxPath);
        if (fbxAsset == null)
            throw new FileNotFoundException("未找到 Blender 导出的篝火 FBX 资产：" + BonfireFbxPath);

        int obstacleLayer = LayerMask.NameToLayer("Obstacle");
        if (obstacleLayer < 0) obstacleLayer = LayerMask.NameToLayer("Ground");
        int casterLayer = LayerMask.NameToLayer("Caster");
        if (casterLayer < 0) throw new InvalidOperationException("TagManager中缺少Caster物理层（第11层）。");

        GameObject root = new GameObject("CoiledSwordBonfire");
        bool hadLastSlotPref = PlayerPrefs.HasKey("DarkSouls_LastActiveSaveSlot");
        int origLastSlotPref = PlayerPrefs.GetInt("DarkSouls_LastActiveSaveSlot", 0);

        try
        {
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            modelInstance.name = "Model";
            modelInstance.transform.SetParent(root.transform, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;

            MeshRenderer ashRenderer = null;
            MeshRenderer swordRenderer = null;
            foreach (MeshRenderer mr in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.name.Contains("StoneRing"))
                {
                    mr.sharedMaterial = matStones;
                }
                else if (mr.name.Contains("AshAndLogs"))
                {
                    mr.sharedMaterial = matAshLogs;
                    ashRenderer = mr;
                }
                else if (mr.name.Contains("Bones"))
                {
                    mr.sharedMaterial = matBones;
                }
                else if (mr.name.Contains("CoiledSword"))
                {
                    mr.sharedMaterial = matSword;
                    swordRenderer = mr;
                }
            }

            // 实体阻挡胶囊碰撞体（Obstacle层），防止角色直接穿进火堆与螺旋残剑中心。
            GameObject blockerObj = new GameObject("PhysicalObstacle");
            blockerObj.layer = obstacleLayer >= 0 ? obstacleLayer : 0;
            blockerObj.transform.SetParent(root.transform, false);
            CapsuleCollider blocker = blockerObj.AddComponent<CapsuleCollider>();
            blocker.isTrigger = false;
            blocker.radius = 0.50f;
            blocker.height = 1.25f;
            blocker.center = new Vector3(0f, 0.62f, 0f);

            // 火焰、火星与动态暖光控制组件。
            BonfireVisualEffect visual = root.AddComponent<BonfireVisualEffect>();
            visual.ashAndLogsRenderer = ashRenderer;
            visual.coiledSwordRenderer = swordRenderer;
            visual.flameTemplateMaterial = matFlame;
            visual.emberSparkMaterial = Resources.Load<Material>("Effects/BossDissolveSpark");

            // Caster层（第11层）交互触发圈，玩家Sensor进入半径2.35米内即可显示提示并按E交互。
            GameObject casterObj = new GameObject("BonfireCaster");
            casterObj.layer = casterLayer;
            casterObj.transform.SetParent(root.transform, false);
            SphereCollider trigger = casterObj.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 2.35f;
            trigger.center = new Vector3(0f, 0.85f, 0f);

            EventCasterManager evt = casterObj.AddComponent<EventCasterManager>();
            evt.EventName = "Checkpoint";
            evt.Active = true;
            evt.bonfireVisual = visual;

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, BonfirePrefabPath);
            if (savedPrefab == null)
                throw new InvalidOperationException("保存篝火预制体失败：" + BonfirePrefabPath);
            return savedPrefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    /// <summary>打开《灰烬墓地》场景，在墓地、石像与教堂门前三处地面贴合布置实体篝火与复活点，并确保玩家挂载了局内一级主菜单。</summary>
    private static void DeployBonfiresInCemeteryOfAsh(GameObject bonfirePrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(BonfireCatalog.MainLevelScenePath, OpenSceneMode.Single);

        // 清理可能已存在的旧篝火配置根节点，保证多次执行幂等无重复。
        foreach (GameObject rootObj in scene.GetRootGameObjects())
        {
            if (rootObj != null && rootObj.name == SceneBonfiresRootName)
                UnityEngine.Object.DestroyImmediate(rootObj);
        }

        // 移除可能残留在场景物体上的旧QuickTravelHUD组件。
        foreach (QuickTravelHUD oldHud in UnityEngine.Object.FindObjectsByType<QuickTravelHUD>(FindObjectsInactive.Include))
        {
            if (oldHud != null)
                UnityEngine.Object.DestroyImmediate(oldHud);
        }

        // 确保场景玩家角色的InventoryManager已绑定MainMenuUI实例，使按Esc能呼出五项一级主菜单。
        EnsureMainMenuInstalledOnScenePlayers();

        GameObject bonfiresRoot = new GameObject(SceneBonfiresRootName);
        SceneManager.MoveGameObjectToScene(bonfiresRoot, scene);

        for (int i = 0; i < BonfireCatalog.Entries.Length; i++)
        {
            BonfireCatalog.BonfireEntry entry = BonfireCatalog.Entries[i];

            Vector3 snappedBonfirePos = SnapPointToSceneGround(scene, entry.BonfireWorldPosition, verticalOffset: 0.0f);
            Vector3 snappedSpawnPos = SnapPointToSceneGround(scene, entry.PlayerSpawnPosition, verticalOffset: 0.02f);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(bonfirePrefab, scene);
            instance.name = $"Bonfire_{entry.Id}_{entry.DisplayName}";
            instance.transform.SetParent(bonfiresRoot.transform, true);
            instance.transform.position = snappedBonfirePos;
            // 让每座篝火以轻微不同角度面向玩家站位方向，呈现自然摆放感。
            Vector3 toPlayer = Vector3.ProjectOnPlane(snappedSpawnPos - snappedBonfirePos, Vector3.up);
            instance.transform.rotation = toPlayer.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
                : Quaternion.identity;

            GameObject spawnObj = new GameObject($"RespawnPoint_{entry.Id}");
            spawnObj.transform.SetParent(bonfiresRoot.transform, true);
            spawnObj.transform.SetPositionAndRotation(snappedSpawnPos, entry.PlayerSpawnRotation);

            BonfireVisualEffect visual = instance.GetComponent<BonfireVisualEffect>();
            EventCasterManager caster = instance.GetComponentInChildren<EventCasterManager>(true);
            caster.EventName = "Checkpoint";
            caster.Active = true;
            caster.bonfireId = entry.Id;
            caster.bonfireDisplayName = entry.DisplayName;
            caster.checkpointSpawnPoint = spawnObj.transform;
            caster.bonfireVisual = visual;

            EditorUtility.SetDirty(instance);
            EditorUtility.SetDirty(caster);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>检查当前打开场景中的所有InventoryManager，若尚未绑定mainMenuUI则将MainMenu.prefab实例化到背包画布下并完成绑定。</summary>
    private static void EnsureMainMenuInstalledOnScenePlayers()
    {
        GameObject mainMenuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainMenuPrefabPath);
        if (mainMenuPrefab == null) return;

        InventoryManager[] inventories = UnityEngine.Object.FindObjectsByType<InventoryManager>(FindObjectsInactive.Include);
        foreach (InventoryManager inv in inventories)
        {
            if (inv == null || inv.mainMenuUI != null || inv.panelUI == null) continue;
            Transform canvasParent = inv.panelUI.transform.parent;
            if (canvasParent == null) continue;

            GameObject menuInst = (GameObject)PrefabUtility.InstantiatePrefab(mainMenuPrefab, inv.gameObject.scene);
            menuInst.name = "MainMenu";
            menuInst.transform.SetParent(canvasParent, false);
            menuInst.SetActive(false);

            MainMenuUI menuUi = menuInst.GetComponent<MainMenuUI>();
            inv.mainMenuUI = menuUi;
            EditorUtility.SetDirty(inv);
            EditorUtility.SetDirty(menuInst);
        }
    }

    /// <summary>在指定场景物理空间向下投射射线，将篝火底座与复活站位精确贴合到静态地面与石板碰撞体高度。</summary>
    private static Vector3 SnapPointToSceneGround(Scene scene, Vector3 targetWorldPos, float verticalOffset)
    {
        PhysicsScene phys = scene.GetPhysicsScene();
        int mask = LayerMask.GetMask("Ground", "Obstacle", "Default");
        Vector3 origin = targetWorldPos + Vector3.up * 3.2f;

        // 使用Raycast在Ground/Obstacle层采样最高有效静态落脚表面。
        if (phys.Raycast(origin, Vector3.down, out RaycastHit hit, 8.5f, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f)
        {
            return new Vector3(targetWorldPos.x, hit.point.y + verticalOffset, targetWorldPos.z);
        }

        // 若场景使用Terrain但物理缓存尚未步进，直接采样Terrain高度作为兜底。
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Terrain ter in root.GetComponentsInChildren<Terrain>(true))
            {
                if (ter == null || ter.terrainData == null) continue;
                Vector3 tp = ter.transform.position;
                Vector3 ts = ter.terrainData.size;
                if (targetWorldPos.x >= tp.x && targetWorldPos.x <= tp.x + ts.x &&
                    targetWorldPos.z >= tp.z && targetWorldPos.z <= tp.z + ts.z)
                {
                    float y = ter.SampleHeight(targetWorldPos) + tp.y;
                    return new Vector3(targetWorldPos.x, y + verticalOffset, targetWorldPos.z);
                }
            }
        }

        return targetWorldPos;
    }

    /// <summary>新建并保存《又是类魂》独立入口场景Assets/Scenes/TitleScreen.unity，绑定摄像机、UI输入模块、跨场景SaveGameManager与TitleScreenUI。</summary>
    private static void BuildStandaloneTitleScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Scene titleScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalogAssetPath);
        if (catalog == null)
            throw new FileNotFoundException("未找到物品目录资产：" + ItemCatalogAssetPath);

        Sprite titleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TitleBackdropTexPath);
        if (titleSprite == null)
            throw new FileNotFoundException("未找到《又是类魂》主界面背景Sprite：" + TitleBackdropTexPath);

        // 1. 纯黑背景主摄像机
        GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        Camera cam = camObj.GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(5, 5, 4, 255);
        cam.orthographic = true;

        // 2. EventSystem + InputSystemUIInputModule（关闭空白点击取消焦点，确保手柄和方向键焦点永不丢失）
        GameObject esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule uiInput = esObj.GetComponent<InputSystemUIInputModule>();
        uiInput.deselectOnBackgroundClick = false;

        // 3. 跨场景保留的SaveGameManager + 右下角“正在保存……”不遮挡射线提示画布
        GameObject saveMgrObj = new GameObject("SaveGameManager", typeof(SaveGameManager));
        SaveGameManager saveMgr = saveMgrObj.GetComponent<SaveGameManager>();
        saveMgr.catalog = catalog;

        GameObject statusCanvasObj = new GameObject("SaveStatusOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        statusCanvasObj.transform.SetParent(saveMgrObj.transform, false);
        Canvas statusCanvas = statusCanvasObj.GetComponent<Canvas>();
        statusCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        statusCanvas.sortingOrder = 250;
        ConfigureReferenceCanvasScaler(statusCanvasObj.GetComponent<CanvasScaler>());

        GameObject statusTextObj = new GameObject("SaveStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusTextObj.transform.SetParent(statusCanvasObj.transform, false);
        RectTransform statusRect = (RectTransform)statusTextObj.transform;
        statusRect.anchorMin = new Vector2(1f, 0f);
        statusRect.anchorMax = new Vector2(1f, 0f);
        statusRect.pivot = new Vector2(1f, 0f);
        statusRect.anchoredPosition = new Vector2(-42f, 26f);
        statusRect.sizeDelta = new Vector2(420f, 36f);

        TextMeshProUGUI statusTmp = statusTextObj.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
        if (defaultFont != null) statusTmp.font = defaultFont;
        statusTmp.fontSize = 18f;
        statusTmp.alignment = TextAlignmentOptions.MidlineRight;
        statusTmp.color = new Color32(217, 198, 158, 255);
        statusTmp.text = string.Empty;
        statusTmp.raycastTarget = false;
        saveMgr.saveStatusText = statusTmp;

        // 4. 独立主界面与三栏多存档UI画布
        GameObject titleCanvasObj = new GameObject("TitleScreenCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TitleScreenUI));
        Canvas titleCanvas = titleCanvasObj.GetComponent<Canvas>();
        titleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        titleCanvas.sortingOrder = 10;
        ConfigureReferenceCanvasScaler(titleCanvasObj.GetComponent<CanvasScaler>());

        TitleScreenUI titleUi = titleCanvasObj.GetComponent<TitleScreenUI>();
        titleUi.titleBackdropSprite = titleSprite;
        titleUi.itemCatalog = catalog;

        EditorSceneManager.SaveScene(titleScene, BonfireCatalog.TitleScenePath);
    }

    /// <summary>按项目统一的1600×900参考分辨率配置CanvasScaler。</summary>
    private static void ConfigureReferenceCanvasScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    /// <summary>将TitleScreen.unity置于EditorBuildSettings第0号启动位置，保留Cemetery_Of_Ash及原有兼容场景。</summary>
    private static void UpdateEditorBuildSettings()
    {
        string[] orderedPaths =
        {
            BonfireCatalog.TitleScenePath,
            BonfireCatalog.MainLevelScenePath,
            "Assets/Scenes/Levels/Cemetery_Nave.unity",
            "Assets/UnityDefaults/Scenes/SampleScene.unity"
        };

        var list = new List<EditorBuildSettingsScene>();
        foreach (string p in orderedPaths)
        {
            if (File.Exists(p))
                list.Add(new EditorBuildSettingsScene(p, true));
        }

        // 保留构建列表中可能由用户额外添加的其他场景。
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (!list.Exists(s => s.path == existing.path) && File.Exists(existing.path))
                list.Add(existing);
        }

        EditorBuildSettings.scenes = list.ToArray();
    }

    /// <summary>在不改动用户真实本地存档的前提下，备份持久目录存档、离线测试三槽位写入、读取、备份回退与删除，最后原样恢复用户原有文件。</summary>
    private static void VerifyOfflineSaveSlots()
    {
        string dir = Application.persistentDataPath;
        Directory.CreateDirectory(dir);
        string[] trackedFiles =
        {
            "save.json", "save.json.bak",
            "save_0.json", "save_0.json.bak",
            "save_1.json", "save_1.json.bak",
            "save_2.json", "save_2.json.bak"
        };

        var originalBytes = new Dictionary<string, byte[]>();
        foreach (string f in trackedFiles)
        {
            string full = Path.Combine(dir, f);
            if (File.Exists(full))
                originalBytes[full] = File.ReadAllBytes(full);
        }

        bool hadLastSlotPref = PlayerPrefs.HasKey("DarkSouls_LastActiveSaveSlot");
        int origLastSlotPref = PlayerPrefs.GetInt("DarkSouls_LastActiveSaveSlot", 0);

        try
        {
            // 使用槽位2进行隔离读写、损坏备份恢复与删除回环测试。
            SaveFile.TryDeleteSlot(2, out _);
            if (SaveFile.InspectSlot(2).exists)
                throw new InvalidOperationException("删除槽位2后InspectSlot仍报告存在文件。");

            SaveData testData = new SaveData
            {
                playTimeSeconds = 195f,
                maxHp = 2000f,
                lastBonfireId = "golem"
            };
            testData.player.scenePath = BonfireCatalog.MainLevelScenePath;
            testData.player.position = new Vector3(-5.8f, -1.55f, -68.6f);
            testData.player.hp = 1600f;
            testData.litBonfireIds.Add("cemetery");
            testData.litBonfireIds.Add("golem");

            if (!SaveFile.TrySaveSlot(2, testData, out string saveErr))
                throw new InvalidOperationException("槽位2第一次保存失败：" + saveErr);

            // 第二次保存产生有效备份文件.bak。
            testData.playTimeSeconds = 240f;
            if (!SaveFile.TrySaveSlot(2, testData, out saveErr))
                throw new InvalidOperationException("槽位2第二次保存失败：" + saveErr);

            SaveSlotSummary okSummary = SaveFile.InspectSlot(2);
            if (!okSummary.exists || !okSummary.isValid || okSummary.usesBackup ||
                okSummary.data.litBonfireIds.Count != 2 || BonfireCatalog.GetCheckpointDisplayName(okSummary.data) != "石像")
            {
                throw new InvalidOperationException("槽位2正常读取摘要校验未通过。");
            }

            // 模拟正式档损坏，验证自动识别并回退读取上一份有效备份。
            File.WriteAllText(SaveFile.GetSavePath(2), "{ broken json");
            SaveSlotSummary bakSummary = SaveFile.InspectSlot(2);
            if (!bakSummary.exists || !bakSummary.isValid || !bakSummary.usesBackup || Mathf.Abs(bakSummary.data.playTimeSeconds - 195f) > 0.5f)
                throw new InvalidOperationException("槽位2正式档损坏时的.bak备份恢复摘要未通过。");

            if (!SaveFile.TryDeleteSlot(2, out string delErr))
                throw new InvalidOperationException("槽位2清理删除失败：" + delErr);
        }
        finally
        {
            foreach (string f in trackedFiles)
            {
                string full = Path.Combine(dir, f);
                if (originalBytes.TryGetValue(full, out byte[] bytes))
                    File.WriteAllBytes(full, bytes);
                else if (File.Exists(full))
                    File.Delete(full);
            }

            if (hadLastSlotPref)
                PlayerPrefs.SetInt("DarkSouls_LastActiveSaveSlot", origLastSlotPref);
            else
                PlayerPrefs.DeleteKey("DarkSouls_LastActiveSaveSlot");
            PlayerPrefs.Save();
        }
    }

    /// <summary>重新打开TitleScreen与Cemetery_Of_Ash核查构建配置、组件引用与三座篝火的物理层和复活点完整性。</summary>
    private static void VerifyScenesAndAssets()
    {
        if (EditorBuildSettings.scenes.Length < 2 || EditorBuildSettings.scenes[0].path != BonfireCatalog.TitleScenePath)
            throw new InvalidOperationException("EditorBuildSettings第0号场景不是TitleScreen.unity。");

        Scene titleScene = EditorSceneManager.OpenScene(BonfireCatalog.TitleScenePath, OpenSceneMode.Single);
        TitleScreenUI titleUi = UnityEngine.Object.FindAnyObjectByType<TitleScreenUI>();
        SaveGameManager titleSaveMgr = UnityEngine.Object.FindAnyObjectByType<SaveGameManager>();
        if (titleUi == null || titleUi.titleBackdropSprite == null || titleUi.itemCatalog == null || titleSaveMgr == null || titleSaveMgr.catalog == null)
            throw new InvalidOperationException("TitleScreen.unity核心组件或目录贴图引用缺失。");

        Scene levelScene = EditorSceneManager.OpenScene(BonfireCatalog.MainLevelScenePath, OpenSceneMode.Single);
        int casterLayer = LayerMask.NameToLayer("Caster");
        int foundBonfires = 0;
        foreach (EventCasterManager evt in UnityEngine.Object.FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include))
        {
            if (evt == null || evt.EventName != "Checkpoint" || string.IsNullOrEmpty(evt.bonfireId)) continue;
            if (evt.gameObject.layer != casterLayer || evt.checkpointSpawnPoint == null || evt.bonfireVisual == null)
                throw new InvalidOperationException($"篝火 {evt.bonfireId} 的Caster物理层、复活点或特效组件引用不完整。");
            foundBonfires++;
        }

        if (foundBonfires != BonfireCatalog.Entries.Length)
            throw new InvalidOperationException($"《灰烬墓地》篝火数量不正确：期望 {BonfireCatalog.Entries.Length} 座，实际找到 {foundBonfires} 座。");

        // 构建与校验完成后默认打开独立入口场景TitleScreen.unity，方便用户打开Unity后直接点击Play从头体验。
        EditorSceneManager.OpenScene(BonfireCatalog.TitleScenePath, OpenSceneMode.Single);
    }
}
