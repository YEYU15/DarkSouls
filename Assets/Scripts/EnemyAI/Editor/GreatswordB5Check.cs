using System;
using System.Linq;
using BehaviorDesigner.Editor;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>从磁盘读取大剑兵行为树，检查地面与空中选招、原规则兜底和 B5 场景引用。</summary>
public static class GreatswordB5Check
{
    /// <summary>Behavior Designer 可编辑的大剑兵外部树资产。</summary>
    private const string TreePath = "Assets/Art/Animator/Enemies/Greatsword/GreatswordBehaviorTree.asset";

    /// <summary>使用独立场景放置玩家、大剑兵和行为树组件。</summary>
    private const string ScenePath = "Assets/Scenes/Tests/GreatswordB5.unity";

    /// <summary>大剑兵已有动作状态机资产，Ground 状态播放普通移动，Sidestep 层播放左右 Dash。</summary>
    private const string AnimatorPath = "Assets/Art/Animator/Enemies/Greatsword/GreatswordEnemy.controller";

    /// <summary>从 Unity 菜单执行只读检查。已有编辑场景不需要保存或关闭。</summary>
    [MenuItem("Tools/Enemy/检查 B5 大剑兵行为树")]
    public static void Run()
    {
        var asset = AssetDatabase.LoadAssetAtPath<ExternalBehaviorTree>(TreePath);
        if (asset == null) throw new InvalidOperationException("未找到大剑兵行为树资产。");
        var source = asset.GetBehaviorSource();
        source.Owner = asset;
        source.CheckForSerialization(true);

        if (source.RootTask is not Sequence root || root.Children.Count != 3 ||
            root.Children[0] is not ReadGreatswordCombat ||
            root.Children[1] is not Selector choices ||
            root.Children[2] is not WaitForNextGreatswordDecision wait || !Mathf.Approximately(wait.waitTime.Value, 0.15f))
            throw new InvalidOperationException("每轮应依次采样、选择行动和间隔等待。");

        var graph = ScriptableObject.CreateInstance<GraphDesigner>();
        try
        {
            if (!graph.Load(source, false, Vector2.zero) || !graph.HasEntryNode())
                throw new InvalidOperationException("Behavior Designer 图编辑器无法加载大剑兵行为树。");
            CompareRules(choices);
            CheckExpansion(choices);
            CheckAirFollowup(choices);
            CheckRetreatSamples();
            CheckMeleePacing();
            CheckGroundMovementAnimations();
            CheckDiveBlend();
        }
        finally
        {
            graph.DestroyNodeDesigners();
            UnityEngine.Object.DestroyImmediate(graph);
        }

        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedForCheck = !scene.isLoaded;
        if (openedForCheck) scene = EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            foreach (var sceneRoot in scene.GetRootGameObjects())
            {
                if (!sceneRoot.TryGetComponent(out GreatswordCombatBrain brain)) continue;
                var tree = brain.GetComponent<BehaviorTree>();
                var target = new SerializedObject(brain).FindProperty("target").objectReferenceValue as ActorManager;
                if (tree.ExternalBehavior != asset || !tree.StartWhenEnabled || !tree.RestartWhenComplete ||
                    target == null || target.gameObject.scene != scene)
                    throw new InvalidOperationException("B5 场景的大剑兵行为树或玩家引用不完整。");

                Debug.Log("B5 检查通过。地面与空中分支、原规则兜底、地面移动、左右 Dash 素材和场景引用有效。");
                return;
            }
            throw new InvalidOperationException("B5 场景没有挂接大剑兵行为树。");
        }
        finally
        {
            if (openedForCheck) EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    /// <summary>检查玩家静止、后撤和继续接近时是否正确计算奔袭的后撤样本。</summary>
    private static void CheckRetreatSamples()
    {
        const float step = 0.08f;
        if (GreatswordDecisionTree.IsRetreatSample(-1f, 2.4f, 2.2f, step) ||
            GreatswordDecisionTree.IsRetreatSample(2.2f, 2.4f, 2.4f, step) ||
            GreatswordDecisionTree.IsRetreatSample(2.2f, 2.4f, 2.35f, step) ||
            GreatswordDecisionTree.IsRetreatSample(2.4f, 2.3f, 2.1f, step) ||
            !GreatswordDecisionTree.IsRetreatSample(2.2f, 2.4f, 2.25f, step))
            throw new InvalidOperationException("奔袭后撤采样应排除首次采样和大剑兵自己的位移。");
    }

    /// <summary>检查长招等待、强化时机和候选招式轮换。</summary>
    private static void CheckMeleePacing()
    {
        if (GreatswordDecisionTree.HasLongMeleeOpening(0.54f, true) ||
            !GreatswordDecisionTree.HasLongMeleeOpening(0.55f, true) ||
            GreatswordDecisionTree.HasLongMeleeOpening(0.6f, false))
            throw new InvalidOperationException("长招应等到目标持续停留且冷却结束。");

        string[] candidates = { "四连斩一", "四连斩二", "旋风斩" };
        var history = new System.Collections.Generic.Dictionary<string, int>
        {
            [candidates[0]] = 5, [candidates[1]] = 8
        };
        if (GreatswordCombatBrain.PickMoveFrom(candidates, history, 0) != candidates[2])
            throw new InvalidOperationException("候选池应先挑未用过的招式。");
        history[candidates[2]] = 10;
        if (GreatswordCombatBrain.PickMoveFrom(candidates, history, 2) != candidates[0])
            throw new InvalidOperationException("候选池应优先选最久未用的一招。");
    }

    /// <summary>关闭新增机会后，对照原脚本与树中的兜底行动和招式。</summary>
    private static void CompareRules(Selector choices)
    {
        float[] distances = { 1.74f, 1.75f, 1.76f, 1.90f, 1.91f, 2.04f, 2.05f, 3.10f, 3.11f };
        foreach (float distance in distances)
        {
            var baseline = new GreatswordDecisionTree.CombatFacts
            {
                CanChooseAction = true,
                HasValidTarget = true,
                HasClearAttackPath = true,
                HasDirectNavigationPath = true,
                CanReachBetterPosition = true,
                HeightDifference = 0.55f,
                FacingAngle = 35f,
                WasInMeleeRange = true,
                ConsecutiveRetreatSamples = 2,
                SingleSlashReady = true,
                TwoHitComboReady = true,
                RushSlashReady = true,
                HorizontalDistance = distance
            };
            for (int scenario = 0; scenario < 15; scenario++)
            {
                var facts = baseline;
                switch (scenario)
                {
                    case 1: facts.CanChooseAction = false; facts.HasValidTarget = false; break;
                    case 2: facts.HasValidTarget = false; break;
                    case 3: facts.HorizontalDistance = 8f; break;
                    case 4: facts.HasClearAttackPath = false; break;
                    case 5: facts.HasClearAttackPath = false; facts.CanReachBetterPosition = false; break;
                    case 6: facts.HasDirectNavigationPath = false; break;
                    case 7: facts.HeightDifference = -0.56f; break;
                    case 8: facts.FacingAngle = -35.1f; break;
                    case 9: facts.WasInMeleeRange = false; break;
                    case 10: facts.ConsecutiveRetreatSamples = 1; break;
                    case 11: facts.RushSlashReady = false; break;
                    case 12: facts.TwoHitComboReady = false; break;
                    case 13: facts.LastAcceptedMoveId = GreatswordDecisionTree.TwoHitCombo; break;
                    case 14: facts.TwoHitComboReady = false; facts.SingleSlashReady = false; break;
                }
                var expected = GreatswordDecisionTree.Choose(facts);
                Select(choices, facts, out var actual);
                if (actual == null || actual.action != expected.NextAction || actual.moveId != expected.MoveId)
                    throw new InvalidOperationException($"行为树分支和原脚本不一致。期望 {expected.NextAction} {expected.MoveId}，实际 {actual?.action} {actual?.moveId}。");
            }
        }
    }

    /// <summary>检查横移优先于近战，且新增招式和两种起跳能被图选中。</summary>
    private static void CheckExpansion(Selector choices)
    {
        var facts = new GreatswordDecisionTree.CombatFacts
        {
            CanChooseAction = true,
            HasValidTarget = true,
            HasClearAttackPath = true,
            HasDirectNavigationPath = true,
            HorizontalDistance = 1.2f,
            WasInMeleeRange = true,
            SingleSlashReady = true,
            TwoHitComboReady = true,
            StrafeOpportunity = true,
            LongMeleeOpportunity = true
        };
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Strafe);
        facts.CanChooseAction = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Wait);
        facts.CanChooseAction = true;
        facts.HasClearAttackPath = false;
        facts.CanReachBetterPosition = true;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Reposition);
        facts.HasClearAttackPath = true;

        facts.StrafeOpportunity = false;
        var longMelee = RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack);
        string[] expected = { "Combo_Attack_01_All", "Combo_Attack_02_All",
            "Combo_Attack_03_All", "Combo_Attack_04_All", "Tornado_Attack" };
        if (longMelee.moveOptions == null || !longMelee.moveOptions.SequenceEqual(expected))
            throw new InvalidOperationException("地面长招候选应包含四套四连斩和地面旋风斩。");

        facts.LongMeleeOpportunity = false;
        facts.TwoHitComboReady = false;
        facts.UppercutOpportunity = true;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, GreatswordDecisionTree.GroundUppercut);
        facts.JumpOpportunity = true;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, GreatswordDecisionTree.LaunchSlash);

        facts.HorizontalDistance = 2.3f;
        facts.RushVariantOpportunity = true;
        facts.RushSlashReady = true;
        facts.ConsecutiveRetreatSamples = 2;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, GreatswordDecisionTree.RushSlashTwo);
        facts.RushVariantOpportunity = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, GreatswordDecisionTree.RushSlash);
        facts.RushSlashReady = false;
        facts.HorizontalDistance = 2.2f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Jump);
        facts.HorizontalDistance = 4f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Jump);
        facts.HorizontalDistance = GreatswordDecisionTree.MaxJumpAttackDistance;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Jump);
        facts.HorizontalDistance += 0.01f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Approach);

        facts.HorizontalDistance = 4f;
        facts.JumpOpportunity = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Approach);
    }

    /// <summary>要求这组战况选中指定行动，出招时同时核对图中的固定招式标识。</summary>
    private static ApplyGreatswordIntent RequireIntent(Selector choices, GreatswordDecisionTree.CombatFacts facts,
        GreatswordDecisionTree.Action action, string moveId = null)
    {
        Select(choices, facts, out var actual);
        if (actual == null || actual.action != action ||
            !string.Equals(actual.moveId ?? "", moveId ?? "", StringComparison.Ordinal))
            throw new InvalidOperationException($"新增分支结果不一致。期望 {action} {moveId}，实际 {actual?.action} {actual?.moveId}。");
        return actual;
    }

    /// <summary>检查空中等待优先于地面许可，覆盖每组候选、上挑后的下一次选招及失去目标时落地。</summary>
    private static void CheckAirFollowup(Selector choices)
    {
        var facts = new GreatswordDecisionTree.CombatFacts
        {
            CanChooseAirAction = true,
            HasValidTarget = true,
            HasClearAttackPath = true,
            HorizontalDistance = 1.2f,
            AirFollowupOpportunity = true,
            HeightDifference = -0.85f,
            AirUppercutOpportunity = true
        };
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, GreatswordDecisionTree.AirUppercut);
        facts.HorizontalDistance = 1.46f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Land);
        facts.HorizontalDistance = 1.2f;
        facts.AirUppercutOpportunity = false;
        facts.AirFollowupOpportunity = false;
        facts.HasPlannedAirMove = true;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.AttackPlannedAirMove);
        facts.HasPlannedAirMove = false;
        facts.AirFollowupOpportunity = true;
        var close = RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack);
        if (close.moveOptions == null ||
            !close.moveOptions.SequenceEqual(new[] { "Combo_Attack_Air_All", "Tornado_Attack_Air" }))
            throw new InvalidOperationException("近身空中攻击候选不完整。");

        facts.HorizontalDistance = 1.90f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Attack, "Dash_Air_Attack");
        facts.AirFollowupOpportunity = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Land);
        facts.HasPlannedAirMove = true;
        facts.FacingAngle = 180f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.AttackPlannedAirMove);
        facts.FacingAngle = 0f;
        facts.HasPlannedAirMove = false;

        facts.HorizontalDistance = 3.3f;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Land);
        facts.HasClearAttackPath = false;
        facts.HasPlannedAirMove = true;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.AttackPlannedAirMove);
        facts.HasClearAttackPath = true;
        facts.HasValidTarget = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Land);
        facts.CanChooseAirAction = false;
        RequireIntent(choices, facts, GreatswordDecisionTree.Action.Wait);
    }

    /// <summary>检查 Ground 的二维混合树可播放正面奔跑和左右横移。</summary>
    private static void CheckGroundMovementAnimations()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
        var motion = EnemyAnimatorGraph.Find(controller.layers[0].stateMachine, "Ground")?.motion;
        if (motion is not BlendTree blend || blend.blendType != BlendTreeType.FreeformDirectional2D ||
            blend.blendParameter != "Right" || blend.blendParameterY != "Forward" || blend.children.Length != 5 ||
            !blend.children.Any(child => child.position == Vector2.left && child.motion?.name == "Walk_Combat_Loop_F_L_90" &&
                Mathf.Approximately(child.timeScale, 2.5f)) ||
            !blend.children.Any(child => child.position == Vector2.right && child.motion?.name == "Walk_Combat_Loop_F_R_90" &&
                Mathf.Approximately(child.timeScale, 2.5f)) ||
            !blend.children.Any(child => child.position == Vector2.up * 2f && child.motion?.name == "Run_Fast_Combat_Loop"))
            throw new InvalidOperationException("Ground 混合树需保留左右横移剪辑并包含正面奔跑剪辑。");

        var dash = controller.layers.Single(layer => layer.name == "Sidestep");
        if (dash.defaultWeight != 0f ||
            !IsDashClip("DashLeft", "A_INP_Dash_IdleFwdLt_90.fbx") ||
            !IsDashClip("DashRight", "A_INP_Dash_IdleFwdRt_90.fbx"))
            throw new InvalidOperationException("Sidestep 层需绑定左右原地 Dash，默认权重为零。");

        // 检查指定状态的素材来源、时长和循环设置。
        bool IsDashClip(string stateName, string fileName)
        {
            var state = EnemyAnimatorGraph.Find(dash.stateMachine, stateName);
            return state?.motion is AnimationClip clip && clip.isHumanMotion && !clip.isLooping &&
                Mathf.Abs(clip.length - 25f / 30f) < .01f &&
                AssetDatabase.GetAssetPath(clip) == GreatswordDodgePreview.Pack + "Dash/" + fileName;
        }
    }

    /// <summary>检查下劈二和三的起手接下落使用较长的固定时间混合。</summary>
    private static void CheckDiveBlend()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
        var airborne = controller.layers[0].stateMachine.stateMachines.Single(child => child.stateMachine.name == "Airborne").stateMachine;
        var machine = airborne.stateMachines.Single(child => child.stateMachine.name == "AirMoves").stateMachine;
        foreach (string id in new[] { "02", "03" })
        {
            string prefix = $"Pack_Attack_Air_to_Floor_{id}";
            var start = EnemyAnimatorGraph.Find(machine, prefix + "_Start");
            var edge = start?.transitions.FirstOrDefault(transition => transition.destinationState?.name == prefix + "_Loop");
            if (edge == null || !edge.hasFixedDuration || !Mathf.Approximately(edge.duration, 0.08f))
                throw new InvalidOperationException($"下劈 {id} 的起手接下落应使用 0.08 秒混合。");
        }
    }

    /// <summary>按 Behavior Designer 的组合节点顺序查找成功分支。这里只读取条件，不运行场景动作。</summary>
    private static bool Select(Task node, GreatswordDecisionTree.CombatFacts facts, out ApplyGreatswordIntent action)
    {
        action = null;
        switch (node)
        {
            case GreatswordCondition condition:
                return condition.Matches(facts);
            case ApplyGreatswordIntent intent:
                action = intent;
                return true;
            case Selector selector:
                foreach (var child in selector.Children)
                    if (Select(child, facts, out action)) return true;
                return false;
            case Sequence sequence:
                foreach (var child in sequence.Children)
                    if (!Select(child, facts, out action)) return false;
                return true;
            default:
                throw new InvalidOperationException($"规则检查遇到无法识别的节点 {node.GetType().Name}。");
        }
    }
}
