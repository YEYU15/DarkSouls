
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

/// <summary>在独立验证工程生成大剑兵 Animator 及 B2 手动测试场景。</summary>
public static class GreatswordB2Build
{
    /// <summary>大剑兵从招式、受击或落地姿势混回地面移动所用的秒数。</summary>
    internal const float GroundReturnSeconds = .18f;

    /// <summary>大剑兵正式 Animator 及剪辑副本的目录。</summary>
    private const string Output = "Assets/Art/Animator/Enemies/Greatsword";

    /// <summary>大剑素材包路径。</summary>
    private const string Pack = "Assets/ThirdParty/GreatSwordAnimations";

    /// <summary>B2 手动测试场景路径。</summary>
    public const string ScenePath = "Assets/Scenes/Tests/GreatswordB2.unity";

    /// <summary>导入候选剪辑，生成独立状态图和使用真实伤害系统的测试场景。</summary>
    public static void Run()
    {

        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Assets/Scenes/Tests");
        AssetDatabase.Refresh();
        var animator = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Output}/GreatswordEnemy.controller") ?? MakeAnimator();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var attacker = BuildActor("YBot 大剑兵", animator, Vector3.zero, true);
        var target = BuildActor("受击假人", animator, new Vector3(0.35f, 0f, 1.8f), false);
        target.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Ground";
        floor.layer = LayerMask.NameToLayer("Ground");
        floor.GetComponent<Renderer>().sharedMaterial = LoadTestMaterial("BlockoutStone");
        floor.transform.position = Vector3.down * 0.5f;
        floor.transform.localScale = new Vector3(18f, 1f, 18f);

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Obstacle";
        wall.layer = LayerMask.NameToLayer("Obstacle");
        wall.GetComponent<Renderer>().sharedMaterial = LoadTestMaterial("BlockoutWall");
        wall.transform.position = new Vector3(0f, 0.9f, 0.85f);
        wall.transform.localScale = new Vector3(2f, 1.8f, 0.16f);
        wall.SetActive(false);

        var panel = new GameObject("B2 手动测试").AddComponent<GreatswordB2TestPanel>();
        panel.swordsmanActor = attacker;
        panel.swordsman = (GreatswordEnemyController)attacker.actorController;
        panel.target = target;
        panel.wall = wall;

        var camera = new GameObject("测试相机").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 3.3f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.17f, 0.21f, 0.27f);
        camera.transform.position = new Vector3(5.2f, 3.8f, 5.8f);
        camera.transform.LookAt(new Vector3(0f, 0.85f, 1.3f));
        var light = new GameObject("主光").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        RenderSettings.ambientLight = new Color(0.47f, 0.50f, 0.55f);

        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(attacker.gameObject.scene, ScenePath))
            throw new IOException("无法保存 B2 场景");
        GreatswordPackSetup.Run();
    }

    /// <summary>创建待机和前进混合树、单次攻击、受击和终止死亡状态。</summary>
    private static AnimatorController MakeAnimator()
    {
        var idle = CopyClip("Idle_Combat", true);
        var walk = CopyClip("Walk_Combat_Loop_F_0", true);
        var attack = CopyClip("Combo_Attack_01_01", false);
        var hit = CopyClip("Hit_Combat_F", false);
        var die = CopyClip("Hit_Combat_Death", false);
        AnimationUtility.SetAnimationEvents(attack, new[]
        {
            new AnimationEvent { functionName = "OpenGreatswordWindow", time = 16f / 60f },
            new AnimationEvent { functionName = "WeaponDisable", time = 22f / 60f }
        });

        var controller = AnimatorController.CreateAnimatorControllerAtPath($"{Output}/GreatswordEnemy.controller");
        foreach (var name in new[] { "Forward", "Right" })
            controller.AddParameter(name, AnimatorControllerParameterType.Float);
        foreach (var name in new[] { "IsGround", "Defense", "Lock", "L1R0" })
            controller.AddParameter(name, AnimatorControllerParameterType.Bool);
        foreach (var name in new[] { "Attack", "OnHit", "Die", "Block", "Stunned" })
            controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        controller.AddLayer("Defense");

        var machine = controller.layers[0].stateMachine;
        var ground = machine.AddState("Ground", new Vector3(240, 30));
        var blend = new BlendTree { name = "Idle and walk", blendParameter = "Forward", useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(blend, controller);
        blend.AddChild(idle, 0f);
        blend.AddChild(walk, 1f);
        ground.motion = blend;
        ground.AddStateMachineBehaviour<FSMOnEnter>().OnEnterMessages = new[] { "OnGroundEnter" };
        machine.defaultState = ground;
        var swing = machine.AddState("GreatswordAttack", new Vector3(510, 30));
        swing.motion = attack;
        swing.tag = "AttackTagR";
        swing.AddStateMachineBehaviour<FSMOnExit>().OnExitMessages = new[] { "OnAttackExit" };
        var reaction = machine.AddState("OnHit", new Vector3(510, 120));
        reaction.motion = hit;
        reaction.AddStateMachineBehaviour<FSMOnEnter>().OnEnterMessages = new[] { "OnHitEnter" };
        var dead = machine.AddState("Die", new Vector3(510, 210));
        dead.motion = die;
        dead.AddStateMachineBehaviour<FSMOnEnter>().OnEnterMessages = new[] { "OnDieEnter" };

        AddTrigger(machine.AddAnyStateTransition(dead), "Die", 0.04f);
        AddTrigger(machine.AddAnyStateTransition(reaction), "OnHit", 0.04f);
        AddTrigger(ground.AddTransition(swing), "Attack", 0.05f);
        AddExit(swing, ground, 0.98f);
        AddExit(reaction, ground, 0.94f);
        return controller;
    }

    /// <summary>复制导入的动画，并按动作类别设置循环和清理原事件。</summary>
    private static AnimationClip CopyClip(string name, bool loop)
    {
        var path = Directory.GetFiles($"{Pack}/Animation/Humanoid", $"{name}.anim", SearchOption.AllDirectories).Single();
        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(path.Replace('\\', '/'));
        var clip = Object.Instantiate(source);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
        AssetDatabase.CreateAsset(clip, $"{Output}/{name}.anim");
        return clip;
    }

    /// <summary>配置动作触发器与固定秒数的动画混合。</summary>
    private static void AddTrigger(AnimatorStateTransition transition, string trigger, float duration)
    {
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.orderedInterruption = true;
        transition.duration = duration;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    /// <summary>一次性动作接近末帧时返回地面状态。</summary>
    private static void AddExit(AnimatorState from, AnimatorState ground, float exitTime)
    {
        var transition = from.AddTransition(ground);
        transition.hasExitTime = true;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.orderedInterruption = true;
        transition.duration = GroundReturnSeconds;
    }

    /// <summary>装配 YBot、共用战斗管理器和独立大剑兵动作控制器。</summary>
    private static ActorManager BuildActor(string name, AnimatorController controller, Vector3 position, bool attacker)
    {
        var root = new GameObject(name);
        root.tag = "Enemy";
        root.layer = LayerMask.NameToLayer(attacker ? "Enemy" : "Player");
        root.transform.SetPositionAndRotation(position, attacker ? Quaternion.identity : Quaternion.Euler(0, 180, 0));
        var body = root.AddComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.center = Vector3.up * 0.9f;
        capsule.height = 1.8f;
        capsule.radius = 0.26f;
        var sensor = new GameObject("Sensor");
        sensor.transform.SetParent(root.transform, false);
        sensor.layer = LayerMask.NameToLayer("Sensor");

        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/YBot/ybot.fbx"));
        model.transform.SetParent(root.transform, false);
        var animator = model.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = true;
        animator.updateMode = AnimatorUpdateMode.Fixed;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        model.AddComponent<RootMotionController>();
        foreach (var meshRenderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            meshRenderer.sharedMaterials = meshRenderer.sharedMaterials.Select(_ => LoadTestMaterial(attacker ? "BlockoutPlayer" : "BlockoutEnemy")).ToArray();
        AttachSword(animator, attacker);

        root.AddComponent<EnemyInput>();
        var actor = root.AddComponent<ActorManager>();
        actor.stateManager = root.AddComponent<StateManager>();
        actor.stateManager.MaxHP = 100f;
        actor.stateManager.ATK = 0f;
        root.AddComponent<PlayableDirector>().playOnAwake = false;
        var camera = root.AddComponent<CameraController>();
        camera.IsEnemy = true;
        camera.enabled = false;

        var actions = root.AddComponent<GreatswordEnemyController>();
        actions.PlayerModel = model;
        actions.cameraController = camera;
        actions.MoveSpeed = 1.6f;
        actions.RunSpeedMultiplier = 2.3f;
        actions.leftIsShield = false;
        actor.actorController = actions;
        return actor;
    }

    /// <summary>读取正式项目已使用的通用渲染管线测试材质。</summary>
    private static Material LoadTestMaterial(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/Environment/{name}.mat");

    /// <summary>沿用 B1 的右手剑姿态，并以模型包围盒的长轴配置刀刃触发器。</summary>
    private static void AttachSword(Animator target, bool visible)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Pack}/Prefabs/9CG_Great_Sword.prefab");
        var demo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var source = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Great_Sword");
        var sourceRight = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "hand_r");
        var sourceMiddle = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "middle_01_r");
        var sourceThumb = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "thumb_01_r");
        var right = target.GetBoneTransform(HumanBodyBones.RightHand);
        var middle = target.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var thumb = target.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        var sourceFrame = Quaternion.LookRotation(sourceMiddle.position - sourceRight.position, sourceThumb.position - sourceRight.position);
        var targetFrame = Quaternion.LookRotation(middle.position - right.position, thumb.position - right.position);
        var sourceOffset = Quaternion.Inverse(sourceFrame) * (source.position - sourceRight.position);

        var handle = new GameObject("WeaponHandleRight");
        handle.transform.SetParent(right, false);
        var left = new GameObject("WeaponHandleLeft");
        left.transform.SetParent(target.GetBoneTransform(HumanBodyBones.LeftHand), false);
        var sword = new GameObject("Greatsword");
        sword.tag = "Weapon";
        sword.layer = LayerMask.NameToLayer("Weapon");
        sword.transform.SetParent(handle.transform, false);
        sword.transform.SetPositionAndRotation(right.position + targetFrame * sourceOffset,
            targetFrame * Quaternion.Inverse(sourceFrame) * source.rotation);
        sword.transform.localScale = new Vector3(
            source.lossyScale.x / right.lossyScale.x, source.lossyScale.y / right.lossyScale.y,
            source.lossyScale.z / right.lossyScale.z);
        var mesh = source.GetComponent<MeshFilter>().sharedMesh;
        sword.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = sword.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = LoadTestMaterial("BlockoutWall");
        renderer.enabled = visible;
        var bounds = mesh.bounds;
        var collider = sword.AddComponent<BoxCollider>();
        int axis = bounds.size.x > bounds.size.y ? 0 : 1;
        if (bounds.size.z > bounds.size[axis]) axis = 2;
        var grip = sword.transform.InverseTransformPoint(right.position);
        float sign = Mathf.Sign(bounds.center[axis] - grip[axis]);
        var size = bounds.size;
        var center = bounds.center;
        size[axis] *= 0.78f;
        center[axis] += sign * (bounds.size[axis] - size[axis]) * 0.5f;
        collider.size = size;
        collider.center = center;
        collider.isTrigger = true;
        collider.enabled = false;
        sword.AddComponent<WeaponData>().ATK = visible ? 20f : 10f;
        Object.DestroyImmediate(demo);
    }
}

