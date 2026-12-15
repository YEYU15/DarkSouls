
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>将素材包攻击片段接入验收工程的大剑兵动作图。</summary>
public static class GreatswordPackSetup
{
    /// <summary>验收工程使用的 Animator 目录。</summary>
    private const string Output = "Assets/Art/Animator/Enemies/Greatsword";
    /// <summary>素材源目录。</summary>
    private const string Source = "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid";
    /// <summary>每次构建中的剪辑索引。</summary>
    private static Dictionary<string, AnimationClip> clips;
    /// <summary>每次构建中的动作状态机。</summary>
    private static AnimatorStateMachine machine;
    private static AnimatorStateMachine groundMoves;
    private static AnimatorStateMachine airborne;
    private static AnimatorStateMachine airMoves;
    private static bool refreshClips;
    /// <summary>招式收尾返回的状态。</summary>
    private static AnimatorState ground;
    /// <summary>供空中测试和后续行动选择使用的空中等待状态。</summary>
    private static AnimatorState air;
    /// <summary>实际生成并暴露给动作调用方的招式。</summary>
    private static List<GreatswordMove> moves;

    /// <summary>导入动作、生成条件与过渡，再绑定验收场景中的两名角色。</summary>
    public static void Run()
    {
        var catalog = ConfigureAnimator();
        var scene = EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        var panel = Object.FindAnyObjectByType<GreatswordB2TestPanel>();
        panel.swordsman.moveCatalog = catalog;
        ((GreatswordEnemyController)panel.target.actorController).moveCatalog = catalog;
        if (!panel.swordsman.TryGetComponent<GreatswordExecutionPair>(out _)) panel.swordsman.gameObject.AddComponent<GreatswordExecutionPair>();
        panel.target.stateManager.MaxHP = 200f;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    internal static GreatswordMoveCatalog ConfigureAnimator(bool updateClips = true)
    {
        refreshClips = updateClips;
        clips = Directory.GetFiles(Source + "/02_Attack", "*.anim", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Source + "/05_Jump/02_Jump_Combat/01_Jump_Combat_0", "*.anim"))
            .ToDictionary(Path.GetFileNameWithoutExtension, path => AssetDatabase.LoadAssetAtPath<AnimationClip>(path.Replace('\\','/')));
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Output}/GreatswordEnemy.controller");
        var layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;
        machine = controller.layers[0].stateMachine;
        ground = machine.states.Single(state => state.state.name == "Ground").state;
        AddParameter(controller, "GreatswordMoveSlot", AnimatorControllerParameterType.Int);
        AddParameter(controller, "GreatswordUseMove", AnimatorControllerParameterType.Trigger);
        AddParameter(controller, "GreatswordJump", AnimatorControllerParameterType.Trigger);
        AddParameter(controller, "GreatswordLand", AnimatorControllerParameterType.Trigger);
        if (!controller.parameters.Any(parameter => parameter.name == "SecondDiveSpeed"))
            controller.AddParameter(new AnimatorControllerParameter { name = "SecondDiveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        groundMoves = EnemyAnimatorGraph.Group(machine, "GroundMoves", 460, 35);
        airborne = EnemyAnimatorGraph.Group(machine, "Airborne", 460, 105);
        airMoves = EnemyAnimatorGraph.Group(airborne, "AirMoves", 555, 105);
        var executions = EnemyAnimatorGraph.Group(machine, "Executions", 460, 175);
        GreatswordMoveSetup.Apply(controller, machine, groundMoves, ground);
        EnemyAnimatorGraph.RemoveParameter(controller, "GreatswordAirborne");
        EnemyAnimatorGraph.RemoveParameter(controller, "GreatswordRush");
        EnemyAnimatorGraph.RemoveParameter(controller, "Attack");
        moves = new List<GreatswordMove>();

        // 普通起跳用较短的上升段，避免在平地 Boss 战里跳得过高。
        var leap = State(airborne, "GreatswordJump", "Jump_Combat_Start_0", 2.35f);
        leap.speed = 1.16f;
        air = State(airborne, "GreatswordAirReady", "Jump_Combat_Loop_0", 0f, true);
        var land = State(airborne, "GreatswordLand", "Jump_Combat_End_0", -4f);
        airborne.defaultState = leap;
        var airEnter = air.behaviours.OfType<FSMOnEnter>().FirstOrDefault() ?? air.AddStateMachineBehaviour<FSMOnEnter>();
        airEnter.OnEnterMessages = new[] { "OnGreatswordAirReady" };
        EditorUtility.SetDirty(airEnter);
        Link(leap, air);
        EnemyAnimatorGraph.Return(machine, airborne, land, ground, GreatswordB2Build.GroundReturnSeconds);
        Trigger(ground, leap, "GreatswordJump");
        Trigger(air, land, "GreatswordLand");
        foreach (var interruption in machine.anyStateTransitions)
        {
            if (interruption.destinationState.name != "OnHit") continue;
            // 防止处决对象的延迟伤害从旧攻击切换成普通受击。
            if (!interruption.conditions.Any(condition => condition.parameter == "Lock"))
                interruption.AddCondition(AnimatorConditionMode.IfNot, 0f, "Lock");
        }

        for (int series = 1; series <= 4; series++)
            Add($"Combo_Attack_{series:00}_All", $"地面四连斩 {series}", GreatswordMoveKind.Ground, .55f,
                new[] { $"Combo_Attack_{series:00}_All" });
        Add("Run_Attack_02", "奔袭斩二", GreatswordMoveKind.Ground, .40f, new[] { "Run_Attack_02" });
        Add("Tornado_Attack", "地面旋风斩", GreatswordMoveKind.Ground, .36f, Stages("Tornado_Attack"));
        Add("Attack_Up", "地面上挑", GreatswordMoveKind.Ground, .60f, new[] { "Attack_Up" });
        Add("Attack_Up_Floor_To_Air", "挑斩起跳", GreatswordMoveKind.Ground, .55f,
            new[] { "Attack_Up_Floor_To_Air" }, new[] { 0.85f }, air);
        Add("Parry_Counter_Attack", "弹反后反击", GreatswordMoveKind.Counter, .42f, new[] { "Parry_Counter_Attack" });
        Add("Buff", "地面强化", GreatswordMoveKind.Ground, 0f, new[] { "Buff" });
        Add("Combo_Attack_Air_All", "空中四连斩", GreatswordMoveKind.Air, .38f, new[] { "Combo_Attack_Air_All" }, new[] { -0.85f }, land);
        Add("Tornado_Attack_Air", "空中旋风斩", GreatswordMoveKind.Air, .36f, Stages("Tornado_Attack_Air"), new[] { -0.45f, -0.45f, -0.45f }, land);
        Add("Attack_Up_Air_To_Air", "空中上挑", GreatswordMoveKind.Air, .55f, new[] { "Attack_Up_Air_To_Air" }, new[] { 0.12f }, air);
        Add("Dash_Air_Attack", "空中突进斩", GreatswordMoveKind.Air, .38f, new[] { "Dash_Air_Attack" }, new[] { 0f }, land);
        for (int variant = 1; variant <= 3; variant++)
        {
            string id = $"Attack_Air_to_Floor_{variant:00}";
            Add(id, $"空中下劈 {variant}", GreatswordMoveKind.Air, .50f,
                // 收势仍沿下劈速度下降。下劈二和三的起手与下落姿势差较大，给手腕和肩部留出混合时间。
                Stages(id), new[] { 0f, -3.6f, -3.6f }, firstStageBlendSeconds: variant == 1 ? null : 0.08f);
        }
        for (int variant = 1; variant <= 3; variant++)
        {
            string id = $"Execution_{variant:00}";
            var finisher = State(executions, id, id);
            foreach (var old in finisher.transitions)
                finisher.RemoveTransition(old);
            // 配对处决由 GreatswordExecutionPair 在动画末帧解除双方锁定。
            State(executions, $"Execution_Target_{variant:00}", $"Execution_Target_{variant:00}");
            moves.Add(new GreatswordMove { id = id, label = $"配对处决 {variant}", kind = GreatswordMoveKind.Execution });
        }
        var catalog = AssetDatabase.LoadAssetAtPath<GreatswordMoveCatalog>($"{Output}/GreatswordMoveCatalog.asset");
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<GreatswordMoveCatalog>();
            AssetDatabase.CreateAsset(catalog, $"{Output}/GreatswordMoveCatalog.asset");
        }
        if (updateClips)
        {
            catalog.moves = moves.ToArray();
            EditorUtility.SetDirty(catalog);
        }
        EditorUtility.SetDirty(controller);

        EnemyAnimatorGraph.LayoutRoot(machine, ("Ground", 235, 105), ("OnHit", 235, 235), ("Die", 460, 235));
        EnemyCombatB4Build.AddParryStates();
        return catalog;
    }

    /// <summary>生成起手、循环片段和收势的顺序。验收版本将循环片段播放一轮。</summary>
    private static string[] Stages(string name) => new[] { name + "_Start", name + "_Loop", name + "_End" };

    /// <summary>将招式登记到面板和动作入口，并串好它的各阶段。</summary>
    private static void Add(string id, string label, GreatswordMoveKind kind, float scale, string[] stages,
        float[] verticalSpeeds = null, AnimatorState finish = null, float? firstStageBlendSeconds = null)
    {
        // 原空中强化使用 15，后续招式保留已写入 Animator 和招式表的编号。
        int slot = moves.Count + 1;
        if (slot >= 15) slot++;
        var move = new GreatswordMove { id = id, label = label, slot = slot, motionScale = scale, kind = kind };
        moves.Add(move);
        bool startsInAir = kind == GreatswordMoveKind.Air;
        var group = startsInAir ? airMoves : groundMoves;
        AnimatorState first = null;
        AnimatorState previous = null;
        for (int index = 0; index < stages.Length; index++)
        {
            var state = State(group, "Pack_" + stages[index], stages[index], verticalSpeeds == null ? null : verticalSpeeds[index]);
            state.tag = "AttackTagR";
            if (id == "Attack_Air_to_Floor_02" && index > 0)
            {
                state.speedParameter = "SecondDiveSpeed";
                state.speedParameterActive = true;
            }
            if (previous != null) Link(previous, state, index == 1 ? firstStageBlendSeconds : null);
            else first = state;
            previous = state;
        }
        // 四连斩的整段剪辑较长，低空版稍快播放，能更早接落地。
        if (id == "Combo_Attack_Air_All") first.speed = 1.25f;
        // 地面强化剪辑约 1.33 秒。以 0.33 倍速播放，到收势过渡结束约 4 秒。
        if (id == GreatswordDecisionTree.GroundBuff) first.speed = 0.33f;
        if (finish != null)
            Link(previous, finish, id == GreatswordDecisionTree.LaunchSlash || id == GreatswordDecisionTree.AirUppercut
                ? 0.12f
                : null);
        else if (startsInAir) Link(previous, ground, GreatswordB2Build.GroundReturnSeconds);
        else EnemyAnimatorGraph.Return(machine, group, previous, ground, GreatswordB2Build.GroundReturnSeconds);
        EnemyAnimatorGraph.Choose(startsInAir ? air : ground, group, first,
            "GreatswordUseMove", "GreatswordMoveSlot", slot, .035f);
        if (GreatswordDecisionTree.IsLeapingDive(id))
            LinkUppercutToDive(first, slot);
    }

    /// <summary>让空中上挑直接按已提交的招式编号混入对应下劈，保留未接招时的空中等待出口。</summary>
    private static void LinkUppercutToDive(AnimatorState dive, int slot)
    {
        var uppercut = airMoves.states.Single(state => state.state.name == "Pack_" + GreatswordDecisionTree.AirUppercut).state;
        if (uppercut.transitions.Any(edge => edge.destinationState == dive)) return;

        var transition = Transition(uppercut, dive);
        transition.duration = 0.12f;
        transition.AddCondition(AnimatorConditionMode.If, 0f, "GreatswordUseMove");
        transition.AddCondition(AnimatorConditionMode.Equals, slot, "GreatswordMoveSlot");
        uppercut.transitions = uppercut.transitions.Where(edge => edge != transition).Prepend(transition).ToArray();
        EditorUtility.SetDirty(uppercut);
    }

    /// <summary>创建或更新一个状态及其可编辑的动画副本。</summary>
    private static AnimatorState State(AnimatorStateMachine group, string name, string source, float? verticalSpeed = null, bool loop = false)
    {
        var original = clips[source];
        var path = $"{Output}/{source}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = Object.Instantiate(original);
            clip.name = original.name;
            AssetDatabase.CreateAsset(clip, path);
        }
        bool isRisingSlash = source == GreatswordDecisionTree.LaunchSlash || source == GreatswordDecisionTree.AirUppercut;
        if (refreshClips || isRisingSlash)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            if (isRisingSlash)
            {
                // 将素材的上升位移从模型姿势提取到根运动。实际腾空高度由控制器的刚体速度负责。
                settings.loopBlendPositionY = false;
                settings.keepOriginalPositionY = false;
                settings.heightFromFeet = true;
            }
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (refreshClips) AnimationUtility.SetAnimationEvents(clip, Events(source));
            EditorUtility.SetDirty(clip);
        }
        var state = EnemyAnimatorGraph.Move(machine, group, name);
        if (state == null)
        {
            int index = group.states.Length;
            state = group.AddState(name, new Vector3(300 + index / 9 * 310, 45 + index % 9 * 62));
        }
        state.motion = clip;
        if (verticalSpeed.HasValue)
        {
            var motion = state.behaviours.OfType<GreatswordFlightPhase>().FirstOrDefault() ??
                state.AddStateMachineBehaviour<GreatswordFlightPhase>();
            motion.verticalSpeed = verticalSpeed.Value;
            EditorUtility.SetDirty(motion);
        }
        EditorUtility.SetDirty(state);
        return state;
    }

    /// <summary>使用验收模型的逐帧刀尖轨迹配置起始伤害窗和强化时点。</summary>
    private static AnimationEvent[] Events(string name)
    {
        if (name == GreatswordDecisionTree.GroundBuff)
            return new[] { new AnimationEvent { time = 42f / 60f, functionName = "ApplyGreatswordBuff" } };
        int[] windows = name switch
        {
            "Combo_Attack_01_All" => new[] { 16, 22, 52, 60, 97, 105, 134, 143 },
            "Combo_Attack_02_All" => new[] { 22, 30, 70, 79, 105, 116, 175, 183 },
            "Combo_Attack_03_All" => new[] { 15, 23, 50, 58, 87, 95, 124, 138 },
            "Combo_Attack_04_All" => new[] { 13, 21, 80, 89, 117, 128, 222, 234 },
            "Combo_Attack_Air_All" => new[] { 13, 22, 50, 58, 100, 112, 151, 174 },
            "Run_Attack_02" => new[] { 4, 16 },
            "Tornado_Attack_Loop" => new[] { 4, 15 },
            "Tornado_Attack_End" => new[] { 7, 17 },
            "Tornado_Attack_Air_Loop" => new[] { 6, 17 },
            "Tornado_Attack_Air_End" => new[] { 7, 17 },
            "Attack_Up" or "Attack_Up_Air_To_Air" or "Attack_Up_Floor_To_Air" => new[] { 12, 20 },
            "Attack_Air_to_Floor_01_End" => new[] { 8, 17 },
            "Attack_Air_to_Floor_02_End" => new[] { 2, 13 },
            "Attack_Air_to_Floor_03_End" => new[] { 2, 11 },
            "Parry_Counter_Attack" => new[] { 20, 36, 57, 68 },
            "Dash_Air_Attack" => new[] { 13, 21 },
            _ => System.Array.Empty<int>()
        };
        var events = windows.Select((frame, index) => new AnimationEvent
        {
            time = frame / 60f,
            functionName = index % 2 == 0 ? "OpenGreatswordWindow" : "WeaponDisable"
        }).ToList();
        if (name == "Attack_Air_to_Floor_02_End")
        {
            // 第一阶段沿用素材第 2 帧。强化后的落地混合更快，第 5 帧才真正朝下挥动。
            events[0].intParameter = 1;
            events.Add(new AnimationEvent { time = 5f / 60f, functionName = "OpenGreatswordWindow", intParameter = 2 });
        }
        if (name.StartsWith("Combo_Attack_"))
        {
            // 每一刀在自己的前摇时瞄准。空中四连斩以 1.25 倍速播放，多留 3 帧素材时间。
            int aimLeadFrames = name == "Combo_Attack_Air_All" ? 16 : 13;
            for (int index = 2; index < windows.Length; index += 2)
                events.Add(new AnimationEvent { time = (windows[index] - aimLeadFrames) / 60f, functionName = "AimGreatswordComboStrike" });
        }
        else if (name is "Tornado_Attack_End" or "Tornado_Attack_Air_End")
        {
            // 旋风斩收尾的前摇较短，进入收尾剪辑后就瞄准。
            events.Add(new AnimationEvent { time = 2f / 60f, functionName = "AimGreatswordComboStrike" });
        }
        return events.OrderBy(animationEvent => animationEvent.time).ToArray();
    }

    /// <summary>只添加缺失的 Animator 参数。</summary>
    private static void AddParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        if (!controller.parameters.Any(parameter => parameter.name == name)) controller.AddParameter(name, type);
    }

    /// <summary>得到已有的触发过渡，或创建一个新过渡。</summary>
    private static AnimatorStateTransition Trigger(AnimatorState from, AnimatorState to, string name)
    {
        var previous = from.transitions.FirstOrDefault(transition => transition.destinationState == to);
        if (previous != null) return previous;
        var result = Transition(from, to);
        result.AddCondition(AnimatorConditionMode.If, 0f, name);
        return result;
    }

    /// <summary>动作接近播完时进入下一阶段。</summary>
    private static void Link(AnimatorState from, AnimatorState to, float? blendSeconds = null)
    {
        var transition = from.transitions.FirstOrDefault(edge => edge.destinationState == to);
        if (transition == null)
        {
            transition = Transition(from, to);
            transition.hasExitTime = true;
            transition.exitTime = 0.98f;
        }

        // 更新已生成的 Animator 时，也应用指定招式的混合时长。
        if (blendSeconds.HasValue) transition.duration = blendSeconds.Value;
    }

    /// <summary>创建允许被受击或死亡打断的短混合。</summary>
    private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = 0.035f;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        return transition;
    }
}

