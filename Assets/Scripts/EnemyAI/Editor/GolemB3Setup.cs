using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

/// <summary>用素材包石像和共用战斗组件生成 B3 验收场景。</summary>
public static class GolemB3Setup
{
    /// <summary>石像验收场景的位置。</summary>
    public const string ScenePath = "Assets/Scenes/Tests/GolemB3.unity";
    /// <summary>包内 Humanoid 模型和动作目录。</summary>
    private const string Pack = "Assets/ThirdParty/Gient_Golem_AnimSet/Animation/Humanoid";
    /// <summary>生成的控制器与剪辑副本目录。</summary>
    private const string Output = "Assets/Art/Animator/Enemies/Golem";
    private static bool refreshClips;

    /// <summary>生成石像状态图，复用 B2 场景的假人、墙体和光照，另存为 B3。</summary>
    public static void Run()
    {
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        var moves = ConfigureAnimator(out var controller);
        var scene = EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        var b2 = Object.FindAnyObjectByType<GreatswordB2TestPanel>();
        var target = b2.target;
        var wall = b2.wall;
        Object.DestroyImmediate(b2.swordsman.gameObject);
        Object.DestroyImmediate(b2.gameObject);
        var golem = BuildActor(controller, moves);
        target.stateManager.MaxHP = 500f;
        target.transform.position = new Vector3(.25f, 0, 1.7f);
        var panel = new GameObject("B3 石像动作验收").AddComponent<GolemTestPanel>();
        panel.golem = golem;
        panel.target = target;
        panel.wall = wall;
        var camera = Object.FindAnyObjectByType<Camera>();
        camera.orthographicSize = 4.4f;
        camera.transform.position = new Vector3(6.2f, 4.8f, 7.1f);
        camera.transform.LookAt(new Vector3(0f, 1.1f, 1.4f));
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
    }

    /// <summary>建立动作、韧性失衡、双死亡和辅助姿势的状态图。</summary>
    internal static GolemMove[] ConfigureAnimator(out AnimatorController controller, bool updateClips = true)
    {
        var path = Output + "/GolemEnemy.controller";
        controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        refreshClips = updateClips;
        if (controller.parameters.Length == 0)
        {
            foreach (string name in new[] { "Forward", "Right" }) controller.AddParameter(name, AnimatorControllerParameterType.Float);
            foreach (string name in new[] { "IsGround", "Defense", "Lock" }) controller.AddParameter(name, AnimatorControllerParameterType.Bool);
            foreach (string name in new[] { "Attack", "Die", "Block", "GolemStagger", "GolemRecover" }) controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GolemMove", AnimatorControllerParameterType.Int);
            controller.AddParameter("GolemDeathStyle", AnimatorControllerParameterType.Int);
            controller.AddLayer("Defense");
        }
        if (!controller.parameters.Any(parameter => parameter.name == "GolemPreview"))
            controller.AddParameter("GolemPreview", AnimatorControllerParameterType.Trigger);
        var machine = controller.layers[0].stateMachine;
        var attacks = EnemyAnimatorGraph.Group(machine, "Attacks", 460, 35);
        var staggered = EnemyAnimatorGraph.Group(machine, "Stagger", 460, 170);
        var previews = EnemyAnimatorGraph.Group(machine, "Previews", 460, 105);
        var ground = State(machine, "Ground", "idle", true);
        var blend = ground.motion as BlendTree;
        if (blend == null)
        {
            blend = new BlendTree { name = "待机、前走和横移", blendType = BlendTreeType.SimpleDirectional2D, blendParameter = "Right", blendParameterY = "Forward" };
            AssetDatabase.AddObjectToAsset(blend, controller);
            ground.motion = blend;
        }
        blend.children = System.Array.Empty<ChildMotion>();
        blend.AddChild(Clip("idle", true), Vector2.zero);
        blend.AddChild(Clip("Walk_Front_inplace", true), Vector2.up);
        blend.AddChild(Clip("Walk_Left_inplace", true), Vector2.left);
        blend.AddChild(Clip("Walk_Right_inplace", true), Vector2.right);
        machine.defaultState = ground;
        Enter(ground, "OnGroundEnter", "ReturnToGround");

        var stagger = State(staggered, "GolemStagger", "Stun_Start", root: machine);
        var hold = State(staggered, "GolemStunHold", "Stun_Loop", true, machine);
        var recover = State(staggered, "GolemRecover", "Stun_End", root: machine);
        Enter(hold, "BeginStaggerHold");
        Link(stagger, hold, 0.04f);
        var recoverTransition = Trigger(hold, recover, "GolemRecover");
        recoverTransition.offset = (1f / 30f) / ((AnimationClip)recover.motion).length;
        EnemyAnimatorGraph.Return(machine, staggered, recover, ground, .07f);

        var dead = State(machine, "Die", "dead01");
        var deadAlt = State(machine, "DieAlt", "dead02");
        Enter(dead, "OnDieEnter");
        Enter(deadAlt, "OnDieEnter");
        var deathA = Any(machine, dead, "Die");
        var deathB = Any(machine, deadAlt, "Die");
        if (!deathA.conditions.Any(c => c.parameter == "GolemDeathStyle")) deathA.AddCondition(AnimatorConditionMode.Equals, 0f, "GolemDeathStyle");
        if (!deathB.conditions.Any(c => c.parameter == "GolemDeathStyle")) deathB.AddCondition(AnimatorConditionMode.Equals, 1f, "GolemDeathStyle");
        EnemyAnimatorGraph.Interrupt(machine, staggered, stagger, "GolemStagger");

        // 攻击进出地面时留出更多姿势混合时间，预演仍使用原来的短过渡。
        var descriptions = new (string id, string label, float scale, int[] frames, bool attack)[]
        {
            ("atk_front01", "正面挥拳", .65f, new[] {102,113,1}, true),
            ("atk_front02", "前进双拳", .75f, new[] {52,64,2,116,128,1}, true),
            ("atk_front03", "正面双臂横扫", .65f, new[] {98,110,3}, true),
            ("atk_back01", "回身横扫", .65f, new[] {78,90,1}, true),
            ("atk_ground", "单拳砸地", .60f, new[] {110,124,2}, true),
            ("atk_ground02", "双手砸地", .68f, new[] {68,77,3}, true),
            ("atk_L_foot", "左脚踏地", .60f, new[] {98,110,4}, true),
            ("atk_R_foot", "右脚踏地", .60f, new[] {98,110,8}, true),
            ("atk_dash", "冲撞", .67f, new[] {82,101,3}, true),
            ("atk_jump", "高跃砸击", .55f, new[] {105,121,3}, true),
            ("atk_jumpZ1", "低跃砸击", .55f, new[] {105,121,3}, true),
            ("atk_whirlwind", "旋转连扫", .55f, new[] {64,76,3,111,122,3,143,156,3}, true),
            ("atk_throwstone", "投石", .55f, System.Array.Empty<int>(), true),
            ("defence01", "防御姿势一", 0f, System.Array.Empty<int>(), false),
            ("defence02", "防御姿势二", 0f, System.Array.Empty<int>(), false),
            ("defence03", "防御姿势三", 0f, System.Array.Empty<int>(), false),
            ("Down", "倒地与起身", 0f, System.Array.Empty<int>(), false)
        };
        var list = descriptions.Select((row, index) =>
        {
                        var group = row.attack ? attacks : previews;
            var state = State(group, "Golem_" + row.id, row.id, root: machine);
            state.tag = row.attack ? "AttackTagR" : "";
            var events = new System.Collections.Generic.List<AnimationEvent>();
            for (int frame = 0; frame < row.frames.Length; frame += 3)
            {
                events.Add(new AnimationEvent { time = row.frames[frame] / 60f, functionName = "OpenGolemStrike", intParameter = row.frames[frame + 2] });
                events.Add(new AnimationEvent { time = row.frames[frame + 1] / 60f, functionName = "CloseGolemStrike" });
            }
            if (row.id == "atk_jumpZ1") events.Add(new AnimationEvent { time = 60f / 60f, functionName = "LiftGolem", floatParameter = 3.8f });
            if (row.id == "atk_throwstone")
            {
                // 右手在第 100 帧接近地面，第 292 帧在胸前向前挥出。
                events.Add(new AnimationEvent { time = 100f / 60f, functionName = "PickUpGolemStone" });
                events.Add(new AnimationEvent { time = 292f / 60f, functionName = "ReleaseGolemStone" });
            }
            if (updateClips) AnimationUtility.SetAnimationEvents((AnimationClip)state.motion, events.ToArray());
            EnemyAnimatorGraph.Choose(ground, group, state, row.attack ? "Attack" : "GolemPreview",
                "GolemMove", index, row.attack ? .12f : .07f);
            if (row.id == "Down") Link(state, State(previews, "GolemRise", "rise", root: machine));
            else EnemyAnimatorGraph.Return(machine, group, state, ground, row.attack ? .14f : .07f);
            return new GolemMove { id = row.id, label = row.label, slot = index, motionScale = row.scale, attack = row.attack };
        }).ToList();
        EnemyAnimatorGraph.Return(machine, previews, State(previews, "GolemRise", "rise"), ground, .07f);

        foreach (var variant in new[] { ("front","正面"), ("back","背后"), ("left","左侧"), ("right","右侧"), ("shoulder","肩部"), ("left_shoulder","左肩") })
        {
            string clip = variant.Item1 == "left_shoulder" ? "hit_left_shoulder" : "hit_light_" + variant.Item1;
            var reaction = State(previews, "Golem_" + clip, clip, root: machine);
            int slot = list.Count;
            EnemyAnimatorGraph.Choose(ground, previews, reaction, "GolemPreview", "GolemMove", slot, .07f);
            EnemyAnimatorGraph.Return(machine, previews, reaction, ground, .07f);
            list.Add(new GolemMove { id = clip, label = "演示受击：" + variant.Item2, slot = slot });
        }
        EditorUtility.SetDirty(controller);
        EnemyAnimatorGraph.LayoutRoot(machine, ("Ground", 235, 105), ("Die", 235, 235), ("DieAlt", 460, 235));
        return list.ToArray();
    }

    /// <summary>读取 Humanoid 片段并创建工作副本，失衡维持段移除站姿首帧。</summary>
    private static AnimationClip Clip(string name, bool loop = false)
    {
        var path = $"{Output}/{name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            var file = Directory.GetFiles(Pack, name + ".fbx", SearchOption.AllDirectories).Single();
            var source = AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\','/')).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            if (name == "Stun_Loop")
            {
                // 重新导入一个专用工作 FBX，剪掉素材开头的站姿帧。
                string trimmed = Output + "/Stun_Hold_Source.fbx";
                if (!File.Exists(trimmed))
                {
                    AssetDatabase.CopyAsset(file.Replace('\\','/'), trimmed);
                    var importer = (ModelImporter)AssetImporter.GetAtPath(trimmed);
                    var spans = importer.clipAnimations;
                    if (spans.Length == 0) spans = importer.defaultClipAnimations;
                    spans[0].firstFrame += 1f;
                    spans[0].loopTime = true;
                    importer.clipAnimations = spans;
                    importer.SaveAndReimport();
                }
                source = AssetDatabase.LoadAllAssetsAtPath(trimmed).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            }
            clip = Object.Instantiate(source);
            clip.name = name;
            AssetDatabase.CreateAsset(clip, path);
        }
        if (!refreshClips) return clip;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        // 行走素材的第 0 帧是参考姿势。循环从第 1 帧开始，避免每圈跳回参考姿势。
        if (name is "Walk_Front_inplace" or "Walk_Left_inplace" or "Walk_Right_inplace")
            settings.startTime = 1f / clip.frameRate;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    /// <summary>得到已有的动作状态或创建新的剪辑状态。</summary>
    private static AnimatorState State(AnimatorStateMachine machine, string stateName, string clip,
        bool loop = false, AnimatorStateMachine root = null)
    {
        var state = root == null ? EnemyAnimatorGraph.Find(machine, stateName) : EnemyAnimatorGraph.Move(root, machine, stateName);
        if (state == null)
        {
            int index = machine.states.Length;
            state = machine.AddState(stateName, new Vector3(300 + index / 9 * 310, 45 + index % 9 * 62));
        }
        if (state.motion is not BlendTree) state.motion = Clip(clip, loop);
        return state;
    }

    /// <summary>向地面、死亡或失衡低姿发送生命周期通知。</summary>
    private static void Enter(AnimatorState state, params string[] messages)
    {
        var callback = state.behaviours.OfType<FSMOnEnter>().FirstOrDefault() ?? state.AddStateMachineBehaviour<FSMOnEnter>();
        callback.OnEnterMessages = messages;
        EditorUtility.SetDirty(callback);
    }

    /// <summary>连接由 Animator 触发器驱动的普通过渡。</summary>
    private static AnimatorStateTransition Trigger(AnimatorState from, AnimatorState to, string key)
    {
        var previous = from.transitions.FirstOrDefault(t => t.destinationState == to);
        if (previous != null) return previous;
        var transition = from.AddTransition(to);
        Prepare(transition);
        transition.AddCondition(AnimatorConditionMode.If, 0f, key);
        return transition;
    }

    /// <summary>创建死亡和失衡的全局过渡。</summary>
    private static AnimatorStateTransition Any(AnimatorStateMachine machine, AnimatorState to, string key)
    {
        var previous = machine.anyStateTransitions.FirstOrDefault(t => t.destinationState == to);
        if (previous != null) return previous;
        var transition = machine.AddAnyStateTransition(to);
        Prepare(transition);
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, key);
        return transition;
    }

    /// <summary>一段动作结束后进入收尾状态。</summary>
    private static void Link(AnimatorState from, AnimatorState to, float offset = 0f)
    {
        if (from.transitions.Any(transition => transition.destinationState == to)) return;
        var transition = from.AddTransition(to);
        Prepare(transition);
        transition.hasExitTime = true;
        transition.exitTime = .98f;
        transition.offset = offset;
    }

    /// <summary>使短混合仍接受更高优先级的死亡与失衡。</summary>
    private static void Prepare(AnimatorStateTransition transition)
    {
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = .07f;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
    }

    /// <summary>创建具有四个拳脚命中源的包内石像。</summary>
    private static GolemEnemyController BuildActor(RuntimeAnimatorController controller, GolemMove[] moves)
    {
        var root = new GameObject("石像 Boss");
        root.tag = "Enemy";
        root.layer = LayerMask.NameToLayer("Enemy");
        var body = root.AddComponent<Rigidbody>();
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var collider = root.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * 1.15f;
        collider.height = 2.3f;
        collider.radius = .47f;
        var sensor = new GameObject("Sensor");
        sensor.transform.SetParent(root.transform, false);
        sensor.layer = LayerMask.NameToLayer("Sensor");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "/00_T-pose_golem.FBX");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(root.transform, false);
        model.transform.localScale = Vector3.one * 1.38f;
        var animator = model.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = true;
        animator.updateMode = AnimatorUpdateMode.Fixed;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        model.AddComponent<RootMotionController>();
        var stoneMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Environment/BlockoutStone.mat");
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => stoneMaterial).ToArray();

        var right = new GameObject("WeaponHandleRight");
        right.transform.SetParent(model.transform, false);
        right.AddComponent<WeaponData>().ATK = 35f;
        new GameObject("WeaponHandleLeft").transform.SetParent(model.transform, false);
        var parts = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }
            .Select((joint, index) =>
            {
                var hit = new GameObject("拳脚命中 " + joint);
                hit.transform.SetParent(animator.GetBoneTransform(joint), false);
                hit.tag = "Weapon";
                hit.layer = LayerMask.NameToLayer("Weapon");
                hit.AddComponent<WeaponController>();
                var zone = hit.AddComponent<SphereCollider>();
                zone.radius = (index < 2 ? .37f : .34f) / hit.transform.lossyScale.x;
                zone.isTrigger = true;
                zone.enabled = false;
                return (Collider)zone;
            }).ToArray();
        root.AddComponent<EnemyInput>();
        var actor = root.AddComponent<ActorManager>();
        actor.stateManager = root.AddComponent<StateManager>();
        actor.stateManager.MaxHP = 500f;
        actor.stateManager.ATK = 0f;
        root.AddComponent<PlayableDirector>().playOnAwake = false;
        var camera = root.AddComponent<CameraController>();
        camera.IsEnemy = true;
        camera.enabled = false;
        var golem = root.AddComponent<GolemEnemyController>();
        golem.PlayerModel = model;
        golem.cameraController = camera;
        golem.MoveSpeed = .95f;
        golem.leftIsShield = false;
        golem.strikeParts = parts;
        golem.moves = moves;
        actor.actorController = golem;
        return golem;
    }
}
