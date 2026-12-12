using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>在当前 B5 场景旁摆放新导入的角色和武器，仅用于外观选择，不接入战斗。</summary>
[InitializeOnLoad]
public static class EnemyAssetGallery
{
    /// <summary>只允许向这个验收场景添加展示，不改其他打开的场景。</summary>
    private const string ScenePath = "Assets/Scenes/Tests/GreatswordB5.unity";
    /// <summary>展示区根对象名称，已有展示区时不重复添加。</summary>
    private const string RootName = "新素材选型展示区";
    /// <summary>一次性创建请求。编辑器退出播放且完成编译后才执行。</summary>
    private const string RequestPath = "Library/EnemyAssetGallery-v3.pending";
    /// <summary>展示专用材质和预制体的保存目录。</summary>
    private const string Output = "Assets/Art/EnemyAssetGallery";
    /// <summary>本次创建的武器材质副本，多个展品共用同一份。</summary>
    private static readonly Dictionary<Material, Material> Materials = new();

    /// <summary>等待当前编辑器可修改场景；不停止播放，不切换场景或操作编辑器视角。</summary>
    static EnemyAssetGallery() => EditorApplication.update += ProcessRequest;

    /// <summary>消费一次创建请求，失败时写日志，不在后续每帧重复修改场景。</summary>
    private static void ProcessRequest()
    {
        if (!File.Exists(RequestPath) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath) return;
        File.Delete(RequestPath);
        try { Build(); }
        catch (Exception exception)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/EnemyAssetGallery-result.txt", "FAILED\n" + exception);
            Debug.LogException(exception);
        }
    }

    /// <summary>将可选模型和武器摆成带编号的展示区；已有未保存改动时只添加对象，不自动保存场景。</summary>
    [MenuItem("Tools/Enemy/在当前场景摆放新素材")]
    public static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
            throw new InvalidOperationException("请在编辑模式打开 GreatswordB5 场景。");
        var existing = scene.GetRootGameObjects().FirstOrDefault(item => item.name == RootName);
        if (existing != null)
        {
            bool dirtyBeforeUpdate = scene.isDirty;
            UpdateAppearance(existing);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(existing, Output + "/EnemyAssetGallery.prefab");
            EditorSceneManager.MarkSceneDirty(scene);
            Capture(existing, "Logs/EnemyAssetGallery.png");
            Capture(existing.transform.Find("02 武器候选").gameObject, "Logs/EnemyAssetGallery-weapons.png", 14.5f);
            if (!dirtyBeforeUpdate) EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Logs/EnemyAssetGallery-appearance.txt",
                "完成：20 个武器最长边统一为 2.8 米；32 个标签朝向 +Z；已添加局部补光与中性环境反射。\n" +
                (dirtyBeforeUpdate ? "场景原有未保存改动，本次不自动保存场景。" : "已保存场景。"));
            Debug.Log("已更新展示区：武器尺寸、照明和标签朝向。");
            return;
        }
        bool wasDirty = scene.isDirty;
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        Materials.Clear();
        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = new Vector3(25f, 0f, 0f);
        Undo.RegisterCreatedObjectUndo(root, "摆放新素材展示区");
        var report = new StringBuilder("新素材选型展示区\n场景：" + scene.path + "\n");
        report.AppendLine("角色和武器保持原始比例；超过单格尺寸的模型会缩小，并在下表标明比例。展品无战斗脚本或碰撞。");
        try
        {
            var enemies = new GameObject("01 角色候选").transform;
            enemies.SetParent(root.transform, false);
            string pack = "Assets/ThirdParty/IronSpear Content/Cursed_Legion";
            string[] characterPaths = AssetDatabase.FindAssets("t:Prefab", new[] { pack })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !path.Contains("Proxy") && !path.Contains("Weapon") && !path.Contains("/Common/"))
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();
            int enemyCount = 0;
            foreach (string path in characterPaths)
                AddItem(enemies, path, "E" + (++enemyCount).ToString("00"), enemyCount - 1, 6, 5f, 3.8f, report);
            string golem = "Assets/ThirdParty/KlaudiaNaumann/Monsters/Golems/Golem_2/";
            foreach (string variant in new[] { "A", "B" })
            {
                var item = AddItem(enemies, golem + "Prefab/Golem_2.prefab",
                    "E" + (++enemyCount).ToString("00") + " Golem_" + variant, enemyCount - 1, 6, 5f, 3.8f, report);
                var material = AssetDatabase.LoadAssetAtPath<Material>(golem + "Material/Golem_2_" + variant + ".mat");
                foreach (var renderer in item.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
            }

            var weapons = new GameObject("02 武器候选").transform;
            weapons.SetParent(root.transform, false);
            weapons.localPosition = new Vector3(0f, 0f, 15f);
            string weaponPack = "Assets/ThirdParty/HIVEMIND/DarkFantasyWeapons/Weapons/HDRP/Prefabs";
            var weaponPaths = AssetDatabase.FindAssets("t:Prefab", new[] { weaponPack })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal).ToList();
            weaponPaths.Add(pack + "/Common/Prefabs/SM_IronKnight_Sword.prefab");
            weaponPaths.Add(pack + "/Common/Prefabs/SM_MorningStar.prefab");
            weaponPaths.Add(pack + "/Dark_Paladin/Prefabs/SKM_K22_Weapon_Mace.prefab");
            for (int index = 0; index < weaponPaths.Count; index++)
                AddItem(weapons, weaponPaths[index], "W" + (index + 1).ToString("00"), index, 6, 5f, 2.8f, report);

            UpdateAppearance(root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Output + "/EnemyAssetGallery.prefab");
            EditorSceneManager.MarkSceneDirty(scene);
            // 离屏截图成功后再保存场景，避免截图失败时留下已经保存的半成品。
            report.AppendLine($"完成：角色 {enemyCount} 个，武器 {weaponPaths.Count} 个。");
            report.AppendLine(wasDirty ? "原场景有未保存改动，展示区已加入当前场景；请自行保存，未覆盖场景文件。" : "原场景无未保存改动，已保存场景。");
            report.AppendLine("只供外观选型；动画兼容、握持点和武器伤害范围尚未调整。");
            Directory.CreateDirectory("Logs");
            Capture(root, "Logs/EnemyAssetGallery.png");
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Logs/EnemyAssetGallery-result.txt", report.ToString());
            Debug.Log(report.ToString());
        }
        catch
        {
            Undo.DestroyObjectImmediate(root);
            throw;
        }
    }

    /// <summary>实例化一个静态展品，移除展示副本的运动和碰撞，按实际包围盒落地并标注来源。</summary>
    private static GameObject AddItem(Transform parent, string path, string id, int index, int columns,
        float spacing, float limit, StringBuilder report)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null) throw new InvalidOperationException("素材未导入：" + path);
        var holder = new GameObject(id + " " + source.name);
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = new Vector3(index % columns * spacing, 0f, index / columns * 6f);
        var item = (GameObject)PrefabUtility.InstantiatePrefab(source, parent.gameObject.scene);
        item.transform.SetParent(holder.transform, false);
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = Quaternion.identity;
        foreach (var behaviour in item.GetComponentsInChildren<Behaviour>(true)) behaviour.enabled = false;
        foreach (var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var body in item.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; body.detectCollisions = false; }
        foreach (var cloth in item.GetComponentsInChildren<Cloth>(true)) cloth.enabled = false;
        foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            renderer.sharedMaterials = renderer.sharedMaterials.Select(PreviewMaterial).ToArray();
        }
        var bounds = BoundsOf(item);
        float scale = Mathf.Min(1f, limit / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
        item.transform.localScale *= scale;
        bounds = BoundsOf(item);
        item.transform.position += new Vector3(holder.transform.position.x - bounds.center.x, .12f - bounds.min.y,
            holder.transform.position.z - bounds.center.z);
        var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.name = "展台";
        platform.transform.SetParent(holder.transform, false);
        platform.transform.localPosition = new Vector3(0f, .025f, 0f);
        platform.transform.localScale = new Vector3(4.4f, .05f, 4.4f);
        Object.DestroyImmediate(platform.GetComponent<Collider>());
        var label = new GameObject("编号与素材名").AddComponent<TextMesh>();
        label.transform.SetParent(holder.transform, false);
        label.transform.localPosition = new Vector3(0f, .3f, -2f);
        label.text = id + "\n" + source.name;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 48;
        label.characterSize = .08f;
        label.color = Color.black;
        report.AppendLine($"{id} | {path} | 展示缩放 {scale:F3}");
        return item;
    }

    /// <summary>统一展示武器尺寸，翻转正面标签，并添加只覆盖展示区的反射环境与补光。</summary>
    private static void UpdateAppearance(GameObject root)
    {
        foreach (Transform group in root.transform)
        {
            foreach (Transform holder in group)
            {
                var label = holder.Find("编号与素材名");
                if (label == null) continue;
                Undo.RecordObject(label, "调整展示标签");
                label.localPosition = new Vector3(0f, .3f, 2f);
                label.localRotation = Quaternion.Euler(0f, 180f, 0f);
                if (!holder.name.StartsWith("W", StringComparison.Ordinal)) continue;
                var model = holder.GetChild(0);
                Undo.RecordObject(model, "放大展示武器");
                var bounds = BoundsOf(model.gameObject);
                model.localScale *= 2.8f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                bounds = BoundsOf(model.gameObject);
                model.position += new Vector3(holder.position.x - bounds.center.x, .12f + root.transform.position.y - bounds.min.y,
                    holder.position.z - bounds.center.z);
                if (holder.Find("展示补光") == null)
                {
                    var light = new GameObject("展示补光").AddComponent<Light>();
                    Undo.RegisterCreatedObjectUndo(light.gameObject, "添加展示补光");
                    light.transform.SetParent(holder, false);
                    light.transform.localPosition = new Vector3(-1.3f, 3.2f, 2f);
                    light.type = LightType.Point;
                    light.range = 4.5f;
                    light.intensity = 2.5f;
                    light.shadows = LightShadows.None;
                }
            }
        }

        string environmentPath = Output + "/StudioReflection.asset";
        var environment = AssetDatabase.LoadAssetAtPath<Cubemap>(environmentPath);
        if (environment == null)
        {
            // 中性明亮环境让金属显示原贴图颜色；只给展示区使用，不改全场景天空与环境光。
            environment = new Cubemap(16, TextureFormat.RGBAHalf, true) { name = "StudioReflection" };
            for (int face = 0; face < 6; face++)
            {
                var pixels = new Color[16 * 16];
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float u = (x + .5f) / 8f - 1f;
                    float v = (y + .5f) / 8f - 1f;
                    var direction = face switch
                    {
                        0 => new Vector3(1f, -v, -u),
                        1 => new Vector3(-1f, -v, u),
                        2 => new Vector3(u, 1f, v),
                        3 => new Vector3(u, -1f, -v),
                        4 => new Vector3(u, -v, 1f),
                        _ => new Vector3(-u, -v, -1f)
                    };
                    float brightness = Mathf.Lerp(.25f, .9f, direction.normalized.y * .5f + .5f);
                    pixels[y * 16 + x] = new Color(brightness, brightness, brightness, 1f);
                }
                environment.SetPixels(pixels, (CubemapFace)face);
            }
            environment.Apply(true, false);
            AssetDatabase.CreateAsset(environment, environmentPath);
        }
        var probe = root.GetComponentInChildren<ReflectionProbe>();
        if (probe == null)
        {
            probe = new GameObject("展示区环境反射").AddComponent<ReflectionProbe>();
            Undo.RegisterCreatedObjectUndo(probe.gameObject, "添加展示环境反射");
            probe.transform.SetParent(root.transform, false);
        }
        probe.transform.localPosition = new Vector3(12.5f, 3f, 16.5f);
        probe.size = new Vector3(35f, 12f, 44f);
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
        probe.customBakedTexture = environment;
        probe.intensity = 1f;
        probe.blendDistance = 1f;
        probe.importance = 10;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
    }

    /// <summary>仅为武器包创建内置管线材质副本，直接读取已有颜色、法线及 ORM 贴图，不改原素材。</summary>
    private static Material PreviewMaterial(Material source)
    {
        if (source == null) throw new InvalidOperationException("展品缺少材质。");
        if (!AssetDatabase.GetAssetPath(source).Contains("/HIVEMIND/")) return source;
        if (Materials.TryGetValue(source, out var cached)) return cached;
        string path = Output + "/" + source.name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("EnemyPreview/Weapon ORM");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("展示用 ORM Shader 未成功导入。");
            material = new Material(shader) { name = source.name };
            // 原包的 Shader Graph 未安装也能从序列化数据读取贴图，避免复制错误 Shader 后变成白模。
            var textures = new SerializedObject(source).FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; i < textures.arraySize; i++)
            {
                var entry = textures.GetArrayElementAtIndex(i);
                string property = entry.FindPropertyRelative("first").stringValue;
                if (!material.HasProperty(property)) continue;
                var data = entry.FindPropertyRelative("second");
                material.SetTexture(property, data.FindPropertyRelative("m_Texture").objectReferenceValue as Texture);
                material.SetTextureScale(property, data.FindPropertyRelative("m_Scale").vector2Value);
                material.SetTextureOffset(property, data.FindPropertyRelative("m_Offset").vector2Value);
            }
            // 原包第三把剑的第二个材质丢失了贴图引用。只在展示副本中接回包内实际存在的金属贴图。
            if (source.name == "M_Sword3_02" && material.GetTexture("Texture2D_42B296A") == null)
                material.SetTexture("Texture2D_42B296A", AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/ThirdParty/HIVEMIND/DarkFantasyWeapons/Weapons/HDRP/Models/SM_Sword_3/Textures/T_Sword3_02_M.png"));
            foreach (string property in new[] { "Texture2D_F892CEB7", "Texture2D_BD29A88", "Texture2D_42B296A" })
                if (material.GetTexture(property) == null)
                    throw new InvalidOperationException("武器材质缺少必要贴图：" + source.name + " / " + property);
            AssetDatabase.CreateAsset(material, path);
        }
        // 第三把剑提供的是单独金属图，不能把同一灰度误当作粗糙度与遮蔽；展示时使用固定光滑度。
        if (source.name.StartsWith("M_Sword3_", StringComparison.Ordinal))
        {
            material.SetFloat("_MetalOnly", 1f);
            EditorUtility.SetDirty(material);
        }
        Materials.Add(source, material);
        return material;
    }

    /// <summary>合并启用的模型渲染包围盒，用于落地、间距与截图。</summary>
    private static Bounds BoundsOf(GameObject item)
    {
        var renderers = item.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled).ToArray();
        if (renderers.Length == 0) throw new InvalidOperationException("素材没有可见模型：" + item.name);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    /// <summary>使用临时相机离屏渲染展示区，不切换用户的 Scene 或 Game 视角。</summary>
    private static void Capture(GameObject root, string path, float size = 23f)
    {
        var bounds = BoundsOf(root);
        var cameraObject = new GameObject("Gallery capture") { hideFlags = HideFlags.HideAndDontSave };
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = size;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.23f, .27f, .32f);
        camera.transform.position = bounds.center + new Vector3(0f, 32f, 38f);
        camera.transform.LookAt(bounds.center);
        var target = RenderTexture.GetTemporary(1800, 1500, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1800, 1500, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1800, 1500), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(cameraObject);
        }
    }
}
