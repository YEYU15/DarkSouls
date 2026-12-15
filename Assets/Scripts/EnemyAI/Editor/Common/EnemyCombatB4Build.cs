using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class EnemyCombatB4Build
{
    public const string SwordScene = "Assets/Scenes/Tests/GreatswordB4.unity";
    public const string GolemScene = "Assets/Scenes/Tests/GolemB4.unity";
    private const string SwordController = "Assets/Art/Animator/Enemies/Greatsword/GreatswordEnemy.controller";
    private const string OriginalModel = "Assets/Art/Models/Backups/darksouls_base2_backup.fbx";
    private const string TimelineFolder = "Assets/Art/Timelines/";

    public static void Run()
    {
        AddParryStates();
        Build(GreatswordB2Build.ScenePath, SwordScene);
        Build(GolemB3Setup.ScenePath, GolemScene);
        AssetDatabase.SaveAssets();
    }

    private static void Build(string sourcePath, string outputPath)
    {
        var scene = EditorSceneManager.OpenScene(sourcePath);
        var sword = Object.FindAnyObjectByType<GreatswordB2TestPanel>();
        var golem = Object.FindAnyObjectByType<GolemTestPanel>();
        bool isSwordsman = sword != null;
        var enemy = isSwordsman ? sword.swordsmanActor : golem.golem.GetComponent<ActorManager>();
        var dummy = isSwordsman ? sword.target : golem.target;
        var wall = isSwordsman ? sword.wall : golem.wall;
        var camera = Object.FindAnyObjectByType<Camera>();
        Object.DestroyImmediate(dummy.gameObject);
        Object.DestroyImmediate(isSwordsman ? sword.gameObject : golem.gameObject);

        var player = BuildPlayer(camera);
        enemy.gameObject.AddComponent<OnGroundSensor>().playerCollider = enemy.GetComponent<CapsuleCollider>();
        if (isSwordsman)
        {
            var caster = Child(enemy.transform, "处决交互范围");
            caster.layer = LayerMask.NameToLayer("Caster");
            var zone = caster.AddComponent<SphereCollider>();
            zone.center = Vector3.up;
            zone.radius = 1.7f;
            zone.isTrigger = true;
            caster.AddComponent<EventCasterManager>().EventName = "StabFront";
        }
        var panel = new GameObject("B4 实战验收").AddComponent<EnemyCombatB4Panel>();
        panel.player = player;
        panel.enemy = enemy;
        panel.wall = wall;
        if (!EditorSceneManager.SaveScene(scene, outputPath)) throw new IOException(outputPath);
    }

    private static ActorManager BuildPlayer(Camera camera)
    {
        var root = new GameObject("玩家 · 直剑与盾");
        root.tag = "Player";
        root.layer = LayerMask.NameToLayer("Player");
        root.transform.SetPositionAndRotation(new Vector3(.30f, 0, 1.65f), Quaternion.Euler(0, 180f, 0));
        var body = root.AddComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var collider = root.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * .9f;
        collider.height = 1.8f;
        collider.radius = .26f;
        Child(root.transform, "Sensor").layer = LayerMask.NameToLayer("Sensor");
        root.AddComponent<OnGroundSensor>().playerCollider = collider;

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/YBot/ybot.fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
        var animator = model.GetComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Animator/Player1Hand.overrideController");
        animator.applyRootMotion = true;
        animator.updateMode = AnimatorUpdateMode.Fixed;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        model.AddComponent<RootMotionController>();
        model.AddComponent<TriggerController>();
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            renderer.sharedMaterials = renderer.sharedMaterials.Select(_ =>
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Environment/BlockoutEnemy.mat")).ToArray();

        var right = Child(animator.GetBoneTransform(HumanBodyBones.RightHand), "WeaponHandleRight").transform;
        right.localPosition = new Vector3(.1104f, -.0295f, 0);
        right.localRotation = new Quaternion(.7071068f, -.7071068f, 0, 0);
        var left = Child(animator.GetBoneTransform(HumanBodyBones.LeftHand), "WeaponHandleLeft").transform;
        AttachWeapon(right, "Sword", 20f);
        AttachWeapon(left, "Shield", 5f);

        var keyboard = root.AddComponent<KeyboardInput>();
        keyboard.CameraInputEnabled = false;
        keyboard.combatPanelWidth = 307f;
        var pad = root.AddComponent<PSInput>();
        pad.CameraInputEnabled = false;
        var input = root.AddComponent<InputManager>();
        input.keyboardInput = keyboard;
        input.psInput = pad;
        var actor = root.AddComponent<ActorManager>();
        actor.stateManager = root.AddComponent<StateManager>();
        actor.stateManager.MaxHP = 250f;
        actor.stateManager.ATK = 0f;
        root.AddComponent<PlayableDirector>().playOnAwake = false;
        var director = root.AddComponent<DirectorManager>();
        director.StabBack = LoadTimeline("BackstabTimeline");
        director.StabRiposte = LoadTimeline("RiposteTimeline");
        director.StabBackLeft = LoadTimeline("BackstabLeftTimeline");
        director.StabRiposteLeft = LoadTimeline("RiposteLeftTimeline");
        actor.directorManager = director;

        var controller = root.AddComponent<PlayerController>();
        controller.PlayerModel = model;
        controller.FrictionZero = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Art/Materials/Friction0.physicMaterial");
        controller.FrictionOne = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Art/Materials/Friction1.physicMaterial");
        controller.leftIsShield = true;
        actor.actorController = controller;

        // 验收固定镜头让两侧出招和受击都可见，仍沿用玩家的锁定判定。
        camera.gameObject.tag = "MainCamera";
        var pivot = Child(root.transform, "镜头方向");
        var follower = Child(pivot.transform, "锁定控制");
        var view = follower.AddComponent<CameraController>();
        view.fixedView = true;
        var markerCanvas = new GameObject("锁定标记画布", typeof(Canvas));
        markerCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var marker = new GameObject("锁定标记", typeof(RectTransform), typeof(Image));
        marker.transform.SetParent(markerCanvas.transform, false);
        var image = marker.GetComponent<Image>();
        image.color = new Color(1f, .85f, .35f, .9f);
        image.rectTransform.sizeDelta = new Vector2(10f, 10f);
        image.raycastTarget = false;
        view.LockDot = image;
        image.enabled = false;
        controller.cameraController = view;
        return actor;
    }

    private static void AttachWeapon(Transform hand, string name, float damage)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/" + name + ".prefab");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hand);
        model.GetComponentInChildren<WeaponData>().ATK = damage;
        foreach (var hitbox in model.GetComponentsInChildren<Collider>())
        {
            hitbox.tag = "Weapon";
            hitbox.gameObject.layer = LayerMask.NameToLayer("Weapon");
            hitbox.isTrigger = true;
            hitbox.enabled = false;
        }
    }

    private static GameObject Child(Transform parent, string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }

    private static TimelineAsset LoadTimeline(string name)
    {
        var asset = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelineFolder + name + ".playable");
        if (asset == null) throw new InvalidOperationException(name);
        return asset;
    }

    /// <summary>大剑动画素材包中单膝跪地破韧动画所在的资源目录。</summary>
    private const string GreatswordStaggerFolder =
        "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid/08_Hit/11_Knock_Down_Combat/";

    /// <summary>在大剑兵Animator中配置弹反与破韧后的单膝跪地硬直、短暂喘息与起身恢复状态，以及配对处决死亡状态。</summary>
    internal static void AddParryStates()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(SwordController);
        if (!controller.parameters.Any(parameter => parameter.name == "ExecutionLeft"))
            controller.AddParameter("ExecutionLeft", AnimatorControllerParameterType.Bool);
        var root = controller.layers[0].stateMachine;
        var ground = EnemyAnimatorGraph.Find(root, "Ground");
        var group = EnemyAnimatorGraph.Group(root, "Parried", 700, 235);
        var stunClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordStaggerFolder + "Knock_Down_Combat_Start.anim");
        var holdClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordStaggerFolder + "Knock_Down_Combat_Loop.anim");
        var recoverClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(GreatswordStaggerFolder + "Knock_Down_Combat_End.anim");

        var stun = State(group, "Stunned", stunClip != null ? stunClip : FindClip(OriginalModel, -236268819287650220L), 310, 55);
        stun.speed = 1.40f;
        if (!stun.behaviours.OfType<FSMOnEnter>().Any())
            stun.AddStateMachineBehaviour<FSMOnEnter>().OnEnterMessages = new[] { "OnStunnedEnter" };

        var hold = State(group, "StunnedIdle", holdClip != null ? holdClip : FindClip(OriginalModel, 8943612588035411156L), 610, 55);
        hold.speed = 1.00f;

        var recover = State(group, "StunnedRecover", recoverClip != null ? recoverClip : hold.motion as AnimationClip, 880, 55);
        recover.speed = 1.95f;

        foreach (var old in stun.transitions.ToArray())
            stun.RemoveTransition(old);
        var enterHold = stun.AddTransition(hold);
        enterHold.hasExitTime = true;
        enterHold.exitTime = .94f;
        enterHold.hasFixedDuration = true;
        enterHold.duration = .08f;

        foreach (var old in hold.transitions.ToArray())
            hold.RemoveTransition(old);
        var enterRecover = hold.AddTransition(recover);
        enterRecover.hasExitTime = true;
        // 跪地起始约0.67秒，循环段保持约3.33秒（2.63 × 1.2667秒），合计提供4.0秒单膝跪地正面处决窗口。
        enterRecover.exitTime = 2.63f;
        enterRecover.hasFixedDuration = true;
        enterRecover.duration = .10f;

        EnemyAnimatorGraph.Interrupt(root, group, stun, "Stunned");
        EnemyAnimatorGraph.Return(root, group, recover, ground, GreatswordB2Build.GroundReturnSeconds);
        var exitEdge = recover.transitions.Single(edge => edge.isExit);
        exitEdge.exitTime = .96f;
        EditorUtility.SetDirty(stun);
        EditorUtility.SetDirty(hold);
        EditorUtility.SetDirty(recover);
        EditorUtility.SetDirty(exitEdge);

        string[] names = { "BackstabDeath", "RiposteDeath" };
        string[] guids = { "068769099ab08df449bae4752e3b568d", "4bba72656c94a5b468d3989b3cda06d9" };
        long[] ids = { -6906435868212464426L, -906657822473106755L };
        var paired = EnemyAnimatorGraph.Group(root, "Executions", 460, 175);
        for (int i = 0; i < names.Length; i++)
        {
            var death = State(paired, names[i], FindClip(AssetDatabase.GUIDToAssetPath(guids[i]), ids[i]), 610, 46 + i * 62);
            death.mirrorParameter = "ExecutionLeft";
            death.mirrorParameterActive = true;
            if (!death.behaviours.OfType<FSMOnEnter>().Any())
                death.AddStateMachineBehaviour<FSMOnEnter>().OnEnterMessages = new[] { "OnDieEnter" };
        }
        EditorUtility.SetDirty(controller);
    }

    private static AnimatorState State(AnimatorStateMachine owner, string name, AnimationClip clip, float x, float y)
    {
        var state = EnemyAnimatorGraph.Find(owner, name) ?? owner.AddState(name, new Vector3(x, y));
        state.motion = clip;
        EditorUtility.SetDirty(state);
        return state;
    }

    private static AnimationClip FindClip(string path, long id) => AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().Single(clip => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(clip, out _, out long fileId) && fileId == id);
}
