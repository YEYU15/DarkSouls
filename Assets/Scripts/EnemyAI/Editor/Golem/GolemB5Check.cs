using System;
using System.Linq;
using BehaviorDesigner.Editor;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>检查石像 B5 的树能否读回、选招配置是否正确、验收场景是否挂好引用。</summary>
public static class GolemB5Check
{
    /// <summary>石像外部行为树资产。</summary>
    private const string TreePath = "Assets/Art/Animator/Enemies/Golem/GolemBehaviorTree.asset";

    /// <summary>独立的石像 B5 验收场景。</summary>
    private const string ScenePath = "Assets/Scenes/Tests/GolemB5.unity";

    /// <summary>从 Unity 菜单执行编辑模式检查，临时打开的场景用于只读检查。</summary>
    [MenuItem("Tools/Enemy/检查 B5 石像行为树")]
    public static void Run()
    {
        var asset = AssetDatabase.LoadAssetAtPath<ExternalBehaviorTree>(TreePath);
        if (asset == null) throw new InvalidOperationException("找不到石像行为树。");
        var source = asset.GetBehaviorSource();
        source.Owner = asset;
        source.CheckForSerialization(true);

        var graph = ScriptableObject.CreateInstance<GraphDesigner>();
        try
        {
            if (!graph.Load(source, false, Vector2.zero) || !graph.HasEntryNode())
                throw new InvalidOperationException("石像行为树无法在图编辑器中读取。");
            var ids = CheckGraph(source);
            CheckScene(asset, ids);
        }
        finally
        {
            graph.DestroyNodeDesigners();
            UnityEngine.Object.DestroyImmediate(graph);
        }

        Debug.Log("石像 B5 检查通过。分支优先级、13 招及场景引用有效。");
    }

    /// <summary>核对一轮流程、保护分支优先级、四组招式以及关键试玩站位。</summary>
    public static string[] CheckGraph(BehaviorSource source)
    {
        if (source.EntryTask is not EntryTask || source.RootTask is not Sequence root ||
            root.Children.Count != 3 || root.Children[0] is not ReadGolemCombat ||
            root.Children[1] is not Selector choices || choices.Children.Count != 11 ||
            root.Children[2] is not Wait wait || Math.Abs(wait.waitTime.Value - 0.15f) > 0.001f)
            throw new InvalidOperationException("石像树应先采样，再选择行动，最后等待下一轮。");

        CheckMovement(choices.Children[0], GolemCombatCondition.Check.CannotAct, GolemMovementAction.Intent.Hold);
        CheckMovement(choices.Children[1], GolemCombatCondition.Check.Return, GolemMovementAction.Intent.Return);
        CheckMovement(choices.Children[2], GolemCombatCondition.Check.Recovering, GolemMovementAction.Intent.Hold);
        CheckMovement(choices.Children[3], GolemCombatCondition.Check.Blocked, GolemMovementAction.Intent.Detour);
        CheckMovement(choices.Children[8], GolemCombatCondition.Check.Turn, GolemMovementAction.Intent.Turn);
        CheckMovement(choices.Children[9], GolemCombatCondition.Check.Approach, GolemMovementAction.Intent.Approach);
        if (choices.Children[10] is not GolemMovementAction idle || idle.intent != GolemMovementAction.Intent.Hold)
            throw new InvalidOperationException("应以无条件近身等待收尾。");

        string[][] groups =
        {
            new[] { "atk_back01", "atk_L_foot", "atk_R_foot" },
            new[] { "atk_dash", "atk_jump", "atk_jumpZ1" },
            new[] { "atk_throwstone" },
            new[] { "atk_front01", "atk_front02", "atk_front03", "atk_ground", "atk_ground02", "atk_whirlwind" }
        };
        for (int i = 0; i < groups.Length; i++)
            if (choices.Children[i + 4] is not GolemAttackAction attack ||
                attack.moveIds == null || !attack.moveIds.SequenceEqual(groups[i]))
                throw new InvalidOperationException("招式分组或出招优先级有误。");

        foreach (var id in groups.SelectMany(group => group))
        {
            Vector3 point = GolemTestPanel.AttackTarget(id);
            float distance = (float)Math.Sqrt(point.x * point.x + point.z * point.z);
            float bearing = (float)(180 * Math.Atan2(point.x, point.z) / Math.PI);
            if (!GolemCombatBrain.IsInAttackRange(id, distance, bearing))
                throw new InvalidOperationException($"旧验收站位与试玩距离规则不符：{id}");
        }
        if (GolemCombatBrain.IsInAttackRange("atk_L_foot", 0.86f, 57f) ||
            GolemCombatBrain.IsInAttackRange("atk_R_foot", 0.86f, -57f) ||
            GolemCombatBrain.IsInAttackRange("atk_back01", 1.4f, 0f) ||
            GolemCombatBrain.IsInAttackRange("atk_whirlwind", 1.16f, 56f) ||
            GolemCombatBrain.IsInAttackRange("atk_throwstone", 1.7f, 0f))
            throw new InvalidOperationException("侧踏、横扫、跃击或投石的边界放行了错误站位。");

        if (!GolemCombatBrain.CanWalkWhileTurning(0f) || !GolemCombatBrain.CanWalkWhileTurning(25f) ||
            GolemCombatBrain.CanWalkWhileTurning(26f) || GolemCombatBrain.CanWalkWhileTurning(180f))
            throw new InvalidOperationException("变换走路方向时应先转向，进入允许的角度后才继续移动。");

        if (GolemCombatBrain.ShouldKeepMeleeDistance(1.55f, false) ||
            !GolemCombatBrain.ShouldKeepMeleeDistance(1.45f, false) ||
            !GolemCombatBrain.ShouldKeepMeleeDistance(1.55f, true) ||
            GolemCombatBrain.ShouldKeepMeleeDistance(1.66f, true))
            throw new InvalidOperationException("石像的进入和离开近身站位应使用不同距离。");

        return groups.SelectMany(group => group).ToArray();
    }

    /// <summary>确认保护或兜底分支先检查指定条件，再提交正确的移动意图。</summary>
    private static void CheckMovement(Task task, GolemCombatCondition.Check check, GolemMovementAction.Intent intent)
    {
        if (task is not Sequence sequence || sequence.Children.Count != 2 ||
            sequence.Children[0] is not GolemCombatCondition condition || condition.condition != check ||
            sequence.Children[1] is not GolemMovementAction action || action.intent != intent)
            throw new InvalidOperationException($"走位分支配置有误：{check} → {intent}");
    }

    /// <summary>核对场景中的树、石像、玩家、面板、地面与墙体引用，以及控制器的攻击目录。</summary>
    private static void CheckScene(ExternalBehaviorTree asset, string[] ids)
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool preview = !scene.isLoaded;
        if (preview) scene = EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            var roots = scene.GetRootGameObjects();
            var brain = roots.Select(root => root.GetComponent<GolemCombatBrain>()).Single(item => item != null);
            var panel = roots.Select(root => root.GetComponent<GolemB5Panel>()).Single(item => item != null);
            var tree = brain.GetComponent<BehaviorTree>();
            var golem = brain.GetComponent<GolemEnemyController>();
            var player = new SerializedObject(brain).FindProperty("target").objectReferenceValue as ActorManager;
            var data = new SerializedObject(panel);
            if (tree == null || !tree.enabled || tree.ExternalBehavior != asset ||
                !tree.StartWhenEnabled || !tree.RestartWhenComplete ||
                player == null || player.gameObject.scene != scene ||
                data.FindProperty("player").objectReferenceValue != player ||
                data.FindProperty("brain").objectReferenceValue != brain ||
                data.FindProperty("golem").objectReferenceValue != golem ||
                data.FindProperty("wall").objectReferenceValue is not BoxCollider wall || wall.gameObject.activeSelf ||
                data.FindProperty("floor").objectReferenceValue is not BoxCollider ||
                !golem.moves.Where(move => move.attack).Select(move => move.id).OrderBy(id => id)
                    .SequenceEqual(ids.OrderBy(id => id)) ||
                golem.moves.Count(move => !move.attack) != 10)
                throw new InvalidOperationException("石像 B5 场景引用或动作目录不符合预期。");
        }
        finally
        {
            if (preview) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
