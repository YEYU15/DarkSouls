using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>将当前 B5 大剑兵替换为 E03 角色和 W16 大剑，沿用现有战斗对象及控制器。</summary>
[InitializeOnLoad]
public static class GreatswordBossAppearance
{
    /// <summary>只在当前验收场景应用换装。</summary>
    private const string ScenePath = "Assets/Scenes/Tests/GreatswordB5.unity";
    /// <summary>脚本导入后在编辑模式消费的一次性换装请求。</summary>
    private const string Request = "Library/GreatswordBossAppearance-shoulder-grip.pending";
    /// <summary>编辑模式必须稳定一秒后才消费请求，避免在退出播放和场景还原之间修改场景。</summary>
    private static double editModeReadyAt = double.PositiveInfinity;
    /// <summary>记录换装是否成功及动画采样结果。</summary>
    private const string Report = "Logs/GreatswordBossAppearance.txt";
    /// <summary>大剑兵动画目录，用于保存人形骨架并读取跃劈片段。</summary>
    private const string Animations = "Assets/Art/Animator/Enemies/Greatsword/";
    /// <summary>展示区 E03 对应的 Dark Angel 原预制体。</summary>
    private const string EnemyPrefab = "Assets/ThirdParty/IronSpear Content/Cursed_Legion/Dark Angel/Prefabs/SKM_k25_Full.prefab";
    /// <summary>展示区 W16 对应的原始剑预制体。</summary>
    private const string SwordPrefab = "Assets/ThirdParty/HIVEMIND/DarkFantasyWeapons/Weapons/HDRP/Prefabs/SM_Sword_3.prefab";
    /// <summary>大剑兵身高相对于玩家胶囊体高度的比例。</summary>
    private const float HeightRatio = 1.25f;
    /// <summary>试装大剑的总长，单位为米。</summary>
    private const float SwordLength = 2.60f;

    /// <summary>等 Unity 回到编辑模式后应用换装，保留用户的编辑器视角。</summary>
    static GreatswordBossAppearance() => EditorApplication.update += ApplyPending;

    /// <summary>仅在 B5 已打开、导入完成且停止播放时执行一次换装。</summary>
    private static void ApplyPending()
    {
        if (!File.Exists(Request)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying ||
            EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying ||
            SceneManager.GetActiveScene().path != ScenePath)
        {
            editModeReadyAt = double.PositiveInfinity;
            return;
        }
        if (double.IsPositiveInfinity(editModeReadyAt)) editModeReadyAt = EditorApplication.timeSinceStartup + 1d;
        if (EditorApplication.timeSinceStartup < editModeReadyAt) return;
        File.Delete(Request);
        try { Apply(); }
        catch (Exception exception)
        {
            File.WriteAllText(Report, "FAILED\n" + exception);
            Debug.LogException(exception);
        }
    }

    /// <summary>在当前验收场景试装大剑兵，在确认新骨架和命中位置可用后替换旧模型。</summary>
    [MenuItem("Tools/Enemy/将 E03 和 W16 试装到 B5 大剑兵")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlaying ||
            EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            throw new InvalidOperationException("请在编辑模式打开 GreatswordB5 场景。");
        var panel = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EnemyCombatB4Panel>()).Single();
        var enemy = panel.enemy.GetComponent<GreatswordEnemyController>();
        var oldModel = enemy.PlayerModel;
        var oldBlade = oldModel.GetComponentInChildren<WeaponData>().GetComponent<BoxCollider>();
        bool sceneWasDirty = scene.isDirty;
        if (oldModel.name == "SKM_k25_Full")
        {
            if (oldBlade.name == "SM_Sword_3")
            {
                ApplyShoulderCarry(enemy, oldBlade, sceneWasDirty);
                return;
            }

            ReplaceSword(enemy, oldBlade, sceneWasDirty);
            return;
        }

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefab);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
        bool committed = false;
        try
        {
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            var animator = model.GetComponent<Animator>();
            var sourceAnimator = oldModel.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.avatar = CreateAvatar(model);
            animator.cullingMode = sourceAnimator.cullingMode;
            animator.updateMode = sourceAnimator.updateMode;
            animator.Rebind();

            var collider = enemy.GetComponent<CapsuleCollider>();
            var playerCollider = panel.player.GetComponent<CapsuleCollider>();
            float height = playerCollider.height * playerCollider.transform.lossyScale.y * HeightRatio;
            Bounds shape = MeasureModel(model);
            model.transform.localScale *= height / shape.size.y;
            float floorOffset = -shape.min.y * model.transform.localScale.y;

            var blade = InstallSword(animator, sourceAnimator, oldBlade);
            var offsets = MeasureDiveOffsets(animator, blade);
            ConfigureShoulderCarry(animator, blade);
            animator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
            animator.applyRootMotion = sourceAnimator.applyRootMotion;
            model.AddComponent<RootMotionController>();
            if (oldModel.GetComponent<TriggerController>() != null) model.AddComponent<TriggerController>();

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("试装大剑兵 E03 和 W16");
            Undo.RegisterCreatedObjectUndo(model, "试装大剑兵");
            Undo.SetTransformParent(model.transform, enemy.transform, "连接大剑兵模型");
            model.transform.localPosition = new Vector3(0f, floorOffset, 0f);
            model.transform.localRotation = Quaternion.identity;

            Undo.RecordObjects(new Object[] { enemy, enemy.gameObject, collider }, "切换大剑兵外观");
            enemy.PlayerModel = model;
            enemy.name = "E03 大剑兵";
            collider.height = height / collider.transform.lossyScale.y;
            collider.center = new Vector3(collider.center.x, collider.height * .5f, collider.center.z);
            collider.radius = playerCollider.radius * HeightRatio;
            SetDiveOffsets(enemy, offsets);
            Undo.DestroyObjectImmediate(oldModel);
            Undo.CollapseUndoOperations(undoGroup);
            committed = true;
            Finish(enemy, animator, offsets, sceneWasDirty);
        }
        finally
        {
            if (!committed && model != null) Object.DestroyImmediate(model);
        }
    }

    /// <summary>E03 已装好时只换剑，沿用右手挂点和握剑朝向，采样成功后再移除旧剑。</summary>
    private static void ReplaceSword(GreatswordEnemyController enemy, BoxCollider oldBlade, bool sceneWasDirty)
    {
        var animator = enemy.PlayerModel.GetComponent<Animator>();
        var blade = BuildSword(oldBlade.transform.parent, oldBlade.transform.position, oldBlade.transform.rotation, oldBlade);
        Vector2[] offsets;
        try
        {
            offsets = MeasureDiveOffsets(animator, blade);
            ConfigureShoulderCarry(animator, blade);
        }
        catch
        {
            Object.DestroyImmediate(blade.gameObject);
            throw;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("换装 W16 大剑");
        Undo.RegisterCreatedObjectUndo(blade.gameObject, "换装 W16 大剑");
        SetDiveOffsets(enemy, offsets);
        Undo.DestroyObjectImmediate(oldBlade.gameObject);
        Undo.CollapseUndoOperations(undoGroup);
        Finish(enemy, animator, offsets, sceneWasDirty);
    }

    /// <summary>对已装好 W16 的角色只更新待机握姿，场景已有未保存改动时由用户保存。</summary>
    private static void ApplyShoulderCarry(GreatswordEnemyController enemy, BoxCollider blade, bool sceneWasDirty)
    {
        ConfigureShoulderCarry(enemy.PlayerModel.GetComponent<Animator>(), blade);
        var scene = enemy.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = !sceneWasDirty && EditorSceneManager.SaveScene(scene);
        string report = "W16 肩后握姿已应用。右手持剑，待机剑身从右肩斜向背后，使用原伤害盒。\n" +
            (saved ? "已保存场景。" : "场景有未保存改动，请自行保存。");
        File.WriteAllText("Logs/GreatswordShoulderCarry.txt", report);
        File.WriteAllText(Report, report);
        Debug.Log(report);
    }

    /// <summary>从战斗待机片段读取真实的右手和胸口位置，为 W16 计算肩后的静止方向。</summary>
    private static void ConfigureShoulderCarry(Animator animator, BoxCollider blade)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animations + "Idle_Combat.anim");
        var pose = ReadPose(animator.gameObject);
        bool fireEvents = animator.fireEvents;
        bool applyRootMotion = animator.applyRootMotion;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        var graph = PlayableGraph.Create("W16 待机握姿采样");
        Quaternion localRotation;
        Vector3 gripPosition;
        var visual = blade.GetComponentInChildren<MeshRenderer>().gameObject;
        var carry = visual.GetComponent<GreatswordShoulderCarry>() ?? Undo.AddComponent<GreatswordShoulderCarry>(visual);
        Undo.RecordObjects(new Object[] { carry, visual.transform }, "调整 W16 肩后握姿");
        try
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            var output = AnimationPlayableOutput.Create(graph, "战斗待机", animator);
            output.SetSourcePlayable(playable);
            graph.Play();
            playable.SetTime(.65f);
            graph.Evaluate(0f);

            var model = animator.transform;
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            // 右手保留握柄，剑身从握柄指向身体左后侧，再略微下斜。
            Vector3 aim = chest.position - model.right * .65f - model.forward * .55f - model.up * .27f;
            // 使用中指根部与拇指中段之间的位置，避免新模型的原武器挂点偏离拳心。
            Vector3 palmGrip = (animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position +
                animator.GetBoneTransform(HumanBodyBones.RightThumbIntermediate).position) * .5f;
            gripPosition = blade.transform.InverseTransformPoint(palmGrip);
            Vector3 swordDirection = (aim - palmGrip).normalized;
            Quaternion shoulderPose = Quaternion.LookRotation(
                Vector3.ProjectOnPlane(-model.forward, swordDirection), -swordDirection);
            localRotation = Quaternion.Inverse(blade.transform.rotation) * shoulderPose;
            carry.ConfigureShoulderPose(localRotation, gripPosition);

            // 用实际网格检查握柄和刀尖。只验证待机采样，不把它当成实战命中验证。
            Bounds bounds = visual.GetComponent<MeshFilter>().sharedMesh.bounds;
            var grip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
            Vector3 actualGrip = visual.transform.TransformPoint(grip);
            Vector3 tip = visual.transform.TransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            float gripError = Vector3.Distance(actualGrip, palmGrip);
            Vector3 direction = (tip - actualGrip).normalized;
            if (gripError > .001f || Vector3.Dot(direction, -model.forward) <= 0f || Vector3.Dot(direction, model.up) >= 0f)
                throw new InvalidOperationException("肩后握姿检查失败：剑柄必须留在手中，刀尖必须朝后并向下。");
            CaptureShoulderPreview(model, "Logs/GreatswordShoulderCarry-side.png",
                model.right * 5f - model.forward * 3f);
            float handDistance = Vector3.Distance(actualGrip, animator.GetBoneTransform(HumanBodyBones.RightHand).position);
            File.WriteAllText("Logs/GreatswordShoulderCarry-check.txt",
                $"待机 0.65 秒采样：握柄偏差 {gripError:F6} 米，距右手骨 {handDistance:F3} 米，刀尖朝后分量 {Vector3.Dot(direction, -model.forward):F3}，向上分量 {Vector3.Dot(direction, model.up):F3}。\n" +
                "已生成侧后方预览。尚未进行 Play 模式下的移动、攻击切换验证。");
        }
        finally
        {
            graph.Destroy();
            animator.fireEvents = fireEvents;
            animator.applyRootMotion = applyRootMotion;
            RestorePose(pose);
        }
        // 采样结束后还原骨骼，只保留剑身的待机展示姿势；进入游戏时仍能还原独立保存的战斗握姿。
        carry.ConfigureShoulderPose(localRotation, gripPosition);
        EditorUtility.SetDirty(carry);
    }

    /// <summary>离屏渲染当前采样的肩后握姿，不移动用户的编辑器视角，也不切换播放状态。</summary>
    internal static void CaptureShoulderPreview(Transform model, string path, Vector3 viewOffset,
        float framingSize = 1.8f, Vector3? focusPoint = null)
    {
        var cameraObject = new GameObject("W16 shoulder capture") { hideFlags = HideFlags.HideAndDontSave };
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = framingSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.23f, .27f, .32f);
        Vector3 focus = focusPoint ?? model.position + Vector3.up * 1.4f;
        camera.transform.position = focus + viewOffset;
        camera.transform.LookAt(focus);
        var target = RenderTexture.GetTemporary(960, 960, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(960, 960, TextureFormat.RGB24, false);
        var bakedRenderers = new List<(SkinnedMeshRenderer source, GameObject display, Mesh mesh)>();
        var renderObjects = model.GetComponentsInChildren<Transform>().Select(item => item.gameObject).ToArray();
        var originalLayers = renderObjects.Select(item => item.layer).ToArray();
        camera.cullingMask = 1 << 31;
        try
        {
            // 离屏截图只显示本角色，避免玩家挡住手臂；截图结束立即恢复原层级设置。
            foreach (var item in renderObjects) item.layer = 31;
            // 编辑模式的相机可能仍使用上一帧蒙皮缓存，临时烘焙当前骨骼姿势供检查图使用。
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(item => item.enabled))
            {
                var mesh = new Mesh();
                // 补偿蒙皮对象的缩放，临时网格继承原层级时才不会重复放大。
                skin.BakeMesh(mesh, true);
                var display = new GameObject("Shoulder pose skin") { hideFlags = HideFlags.HideAndDontSave };
                display.transform.SetParent(skin.transform, false);
                display.layer = 31;
                display.AddComponent<MeshFilter>().sharedMesh = mesh;
                display.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                bakedRenderers.Add((skin, display, mesh));
                skin.enabled = false;
            }
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 960, 960), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            foreach (var item in bakedRenderers)
            {
                item.source.enabled = true;
                Object.DestroyImmediate(item.display);
                Object.DestroyImmediate(item.mesh);
            }
            for (int i = 0; i < renderObjects.Length; i++) renderObjects[i].layer = originalLayers[i];
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(cameraObject);
        }
    }

    /// <summary>把新剑的三个下劈偏移写入当前大剑兵，可随场景保存并撤销。</summary>
    private static void SetDiveOffsets(GreatswordEnemyController enemy, Vector2[] offsets)
    {
        var settings = new SerializedObject(enemy);
        var diveOffsets = settings.FindProperty("leapingDiveBladeOffsets");
        diveOffsets.arraySize = offsets.Length;
        for (int i = 0; i < offsets.Length; i++) diveOffsets.GetArrayElementAtIndex(i).vector2Value = offsets[i];
        settings.ApplyModifiedProperties();
    }

    /// <summary>保存换装结果。场景已有未保存改动时只标记变更，由用户保存。</summary>
    private static void Finish(GreatswordEnemyController enemy, Animator animator, Vector2[] offsets, bool sceneWasDirty)
    {
        var scene = enemy.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        bool sceneSaved = !sceneWasDirty && EditorSceneManager.SaveScene(scene);
        var collider = enemy.GetComponent<CapsuleCollider>();
        float height = collider.height * collider.transform.lossyScale.y;
        var result = new StringBuilder();
        result.AppendLine($"已接入 E03 与 W16，角色 {height:F2} 米，剑 {SwordLength:F2} 米，身体碰撞半径 {collider.radius:F3} 米。");
        result.AppendLine($"骨架 Humanoid={animator.avatar.isHuman}，有效={animator.avatar.isValid}。");
        for (int i = 0; i < offsets.Length; i++)
            result.AppendLine($"下劈 {i + 1}，伤害窗剑中点（右、前）= ({offsets[i].x:F3}, {offsets[i].y:F3}) 米。");
        result.AppendLine(sceneSaved ? "已保存 GreatswordB5。" : "已经应用到当前场景。请自行保存 GreatswordB5。");
        File.WriteAllText(Report, result.ToString());
        Debug.Log(result.ToString());
    }

    /// <summary>根据 E03 现有骨骼建立 Humanoid 绑定，临时将手臂摆到 T 姿势后恢复原姿势。</summary>
    private static Avatar CreateAvatar(GameObject model)
    {
        var bones = model.GetComponentsInChildren<Transform>().ToDictionary(bone => bone.name);
        var mapping = new Dictionary<string, string>
        {
            ["Hips"] = "pelvis", ["Spine"] = "spine_01", ["Chest"] = "spine_03", ["UpperChest"] = "spine_05",
            ["Neck"] = "neck_01", ["Head"] = "head"
        };
        string[] labels = { "Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "Toes" };
        string[] parts = { "clavicle", "upperarm", "lowerarm", "hand", "thigh", "calf", "foot", "ball" };
        string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        string[] fingerBones = { "thumb", "index", "middle", "ring", "pinky" };
        string[] joints = { "Proximal", "Intermediate", "Distal" };
        var bindPose = ReadPose(model);
        try
        {
            foreach (string side in new[] { "Left", "Right" })
            {
                string suffix = side == "Left" ? "_l" : "_r";
                for (int i = 0; i < labels.Length; i++) mapping.Add(side + labels[i], parts[i] + suffix);
                for (int finger = 0; finger < fingers.Length; finger++)
                    for (int segment = 0; segment < joints.Length; segment++)
                        mapping.Add($"{side} {fingers[finger]} {joints[segment]}", $"{fingerBones[finger]}_0{segment + 1}{suffix}");

                var upper = bones["upperarm" + suffix];
                var lower = bones["lowerarm" + suffix];
                var hand = bones["hand" + suffix];
                var outward = side == "Left" ? Vector3.left : Vector3.right;
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, outward) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, outward) * lower.rotation;
                var grip = HandFrame(hand, bones["middle_01" + suffix], bones["thumb_01" + suffix]);
                hand.rotation = Quaternion.LookRotation(outward, Vector3.forward) * Quaternion.Inverse(grip) * hand.rotation;
            }
            var description = new HumanDescription
            {
                human = mapping.Select(pair => new HumanBone
                {
                    humanName = pair.Key, boneName = pair.Value, limit = new HumanLimit { useDefaultValues = true }
                }).ToArray(),
                skeleton = ReadPose(model).Select(item => item.pose).ToArray(),
                upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
                armStretch = .05f, legStretch = .05f, feetSpacing = 0f, hasTranslationDoF = false
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(model, description);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException("E03 的人形骨架绑定没有通过检查。");
            avatar.name = "DarkAngelGreatswordAvatar";
            string path = Animations + avatar.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Avatar>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(avatar, path);
                return avatar;
            }
            EditorUtility.CopySerialized(avatar, existing);
            Object.DestroyImmediate(avatar);
            return existing;
        }
        finally { RestorePose(bindPose); }
    }

    /// <summary>用中指和拇指建立手掌方向，用于把旧剑的握姿转到新模型。</summary>
    private static Quaternion HandFrame(Transform hand, Transform middle, Transform thumb) =>
        Quaternion.LookRotation(middle.position - hand.position, thumb.position - hand.position);

    /// <summary>读取动画器对应手骨上的握持方向。</summary>
    private static Quaternion RightGrip(Animator animator) => HandFrame(
        animator.GetBoneTransform(HumanBodyBones.RightHand),
        animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
        animator.GetBoneTransform(HumanBodyBones.RightThumbProximal));

    /// <summary>把 W16 装到人形右手，按米设置伤害盒，使跃劈的小碰撞盒仍保持原来的物理尺寸。</summary>
    private static BoxCollider InstallSword(Animator animator, Animator oldAnimator, BoxCollider oldBlade)
    {
        var rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        var oldHand = oldAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        var handle = new GameObject("WeaponHandleRight").transform;
        handle.SetParent(rightHand, false);
        new GameObject("WeaponHandleLeft").transform.SetParent(leftHand, false);

        Quaternion transfer = RightGrip(animator) * Quaternion.Inverse(RightGrip(oldAnimator));
        Vector3 position = rightHand.position + transfer * (oldBlade.transform.position - oldHand.position)
            * animator.transform.localScale.y;
        return BuildSword(handle, position, transfer * oldBlade.transform.rotation, oldBlade);
    }

    /// <summary>创建 W16 的渲染网格与伤害盒，将剑柄对齐当前握持点。</summary>
    private static BoxCollider BuildSword(Transform handle, Vector3 position, Quaternion rotation, BoxCollider oldBlade)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SwordPrefab);
        var mesh = source.GetComponent<MeshFilter>().sharedMesh;
        var sourceMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        var displayMaterials = sourceMaterials.Select(item =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/EnemyAssetGallery/" + item.name + ".mat")).ToArray();
        if (displayMaterials.Any(item => item == null)) throw new InvalidOperationException("W16 的兼容材质未导入。");

        var sword = new GameObject("SM_Sword_3");
        sword.tag = oldBlade.tag;
        sword.layer = oldBlade.gameObject.layer;
        sword.transform.SetParent(handle, false);
        sword.transform.SetPositionAndRotation(position, rotation);
        // 模型和骨骼可以缩放，承载碰撞体的剑节点保持每轴 1 米的物理单位。
        var handScale = handle.lossyScale;
        sword.transform.localScale = new Vector3(1f / handScale.x, 1f / handScale.y, 1f / handScale.z);
        var visible = new GameObject("W16 刀身");
        visible.transform.SetParent(sword.transform, false);
        visible.AddComponent<MeshFilter>().sharedMesh = mesh;
        visible.AddComponent<MeshRenderer>().sharedMaterials = displayMaterials;

        Bounds bounds = mesh.bounds;
        float renderScale = SwordLength / bounds.size.y;
        visible.transform.localScale = Vector3.one * renderScale;
        // W16 的刀尖在低 Y 端，剑柄中段约在总长的 89.5%。伤害盒止于护手前的刃根。
        var grip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
        visible.transform.localPosition = -grip * renderScale;
        float tip = bounds.min.y;
        float bladeBase = Mathf.Lerp(bounds.min.y, bounds.max.y, .695f);
        var blade = sword.AddComponent<BoxCollider>();
        blade.center = (new Vector3(bounds.center.x, (tip + bladeBase) * .5f, bounds.center.z) - grip) * renderScale;
        // 实测刃宽约为总长的 6.5%，用刃宽而非横向更宽的护手包围盒。
        blade.size = new Vector3(bounds.size.y * .065f, bladeBase - tip, bounds.size.z) * renderScale;
        blade.isTrigger = true;
        blade.enabled = false;
        sword.AddComponent<WeaponData>().ATK = oldBlade.GetComponent<WeaponData>().ATK;
        return blade;
    }

    /// <summary>逐个采样三个跃劈伤害窗的第一帧，记录新剑中点相对大剑兵的水平偏移。</summary>
    private static Vector2[] MeasureDiveOffsets(Animator animator, BoxCollider blade)
    {
        var pose = ReadPose(animator.gameObject);
        var offsets = new Vector2[3];
        bool fireEvents = animator.fireEvents;
        bool applyRootMotion = animator.applyRootMotion;
        animator.fireEvents = false;
        animator.applyRootMotion = false;
        try
        {
            for (int i = 0; i < offsets.Length; i++)
            {
                string path = Animations + $"Attack_Air_to_Floor_{i + 1:00}_End.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null || !clip.humanMotion) throw new InvalidOperationException("没有可重定向的跃劈动画：" + path);
                var hit = AnimationUtility.GetAnimationEvents(clip).First(evt => evt.functionName == "OpenGreatswordWindow");
                var graph = PlayableGraph.Create("E03 跃劈刀身采样");
                try
                {
                    var clipPlayable = AnimationClipPlayable.Create(graph, clip);
                    var output = AnimationPlayableOutput.Create(graph, "跃劈", animator);
                    output.SetSourcePlayable(clipPlayable);
                    graph.Play();
                    clipPlayable.SetTime(hit.time + .01f);
                    graph.Evaluate(0f);
                    Vector3 displacement = blade.transform.TransformPoint(blade.center) - animator.transform.position;
                    offsets[i] = new Vector2(Vector3.Dot(animator.transform.right, displacement),
                        Vector3.Dot(animator.transform.forward, displacement));
                }
                finally
                {
                    graph.Destroy();
                    RestorePose(pose);
                }
            }
            if (offsets.Distinct().Count() != 3 || offsets.Any(value => !float.IsFinite(value.x) || !float.IsFinite(value.y)))
                throw new InvalidOperationException("未能采样到三个不同的跃劈刀路。");
            return offsets;
        }
        finally
        {
            animator.fireEvents = fireEvents;
            animator.applyRootMotion = applyRootMotion;
            RestorePose(pose);
        }
    }

    /// <summary>计算静止姿态下人物可见网格的高度及脚底位置。</summary>
    private static Bounds MeasureModel(GameObject model)
    {
        var bounds = new Bounds();
        bool initialized = false;
        var mesh = new Mesh();
        try
        {
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(mesh);
                foreach (var vertex in mesh.vertices)
                {
                    var point = renderer.transform.TransformPoint(vertex);
                    if (initialized) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); initialized = true; }
                }
            }
        }
        finally { Object.DestroyImmediate(mesh); }
        if (!initialized || bounds.size.y < .5f) throw new InvalidOperationException("E03 模型高度无法读取。");
        return bounds;
    }

    /// <summary>记录所有骨骼和附属物的局部变换，供构建 Avatar 和采样后复位。</summary>
    private static (Transform bone, SkeletonBone pose)[] ReadPose(GameObject model) =>
        model.GetComponentsInChildren<Transform>().Select(bone => (bone, new SkeletonBone
        {
            name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale
        })).ToArray();

    /// <summary>恢复临时姿势，避免以编辑器采样的出招姿势保存场景。</summary>
    private static void RestorePose((Transform bone, SkeletonBone pose)[] snapshot)
    {
        foreach (var (bone, pose) in snapshot)
        {
            bone.SetLocalPositionAndRotation(pose.position, pose.rotation);
            bone.localScale = pose.scale;
        }
    }
}
