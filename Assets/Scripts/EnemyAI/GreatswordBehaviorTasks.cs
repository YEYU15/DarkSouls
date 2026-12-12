using BehaviorDesigner.Runtime.Tasks;

/// <summary>在每一轮选行动之前，更新大剑兵各条件节点将使用的战况。</summary>
[TaskCategory("DarkSouls/大剑兵"), TaskName("采样战况")]
public sealed class ReadGreatswordCombat : Action
{
    /// <summary>在同一物体上为大剑兵行为树提供战况。</summary>
    private GreatswordCombatBrain brain;

    /// <summary>行为树启动时缓存同一物体上的大剑兵组件。</summary>
    public override void OnAwake() => brain = GetComponent<GreatswordCombatBrain>();

    /// <summary>开始本轮选择前更新一份战况，然后让行为树继续执行。</summary>
    public override TaskStatus OnUpdate()
    {
        brain.ReadCombatFacts();
        return TaskStatus.Success;
    }
}

/// <summary>读取同一轮战况，判断行为树当前分支是否满足指定条件。</summary>
[TaskCategory("DarkSouls/大剑兵"), TaskName("检查战斗条件")]
public sealed class GreatswordCondition : Conditional
{
    /// <summary>可在行为树节点的检查器里选择的战斗条件。</summary>
    public enum Check
    {
        /// <summary>角色尚未回到能提交新行动的状态。</summary>
        CannotAct,
        /// <summary>玩家已经死亡或目标失效。</summary>
        HasNoTarget,
        /// <summary>地面移动或攻击受身体连线或导航限制。</summary>
        MustReposition,
        /// <summary>导航找到了有助于解除限制的行走方向。</summary>
        HasBetterPosition,
        /// <summary>模型与目标相差的朝向角度超过出招上限。</summary>
        NeedsTurn,
        /// <summary>允许使用奔袭斩。</summary>
        CanRush,
        /// <summary>允许使用两段连斩。</summary>
        CanCombo,
        /// <summary>允许使用单刀。</summary>
        CanSlash,
        /// <summary>按近战进入和退出距离计算，目标仍在近身范围内。</summary>
        InMeleeRange,
        /// <summary>玩家命中后抽中侧闪，受击已结束且侧边可走。</summary>
        CanStrafe,
        /// <summary>本轮可用第二种奔袭斩。</summary>
        CanRushVariant,
        /// <summary>本轮可用地面上挑。</summary>
        CanUppercut,
        /// <summary>玩家仍在长招距离，持续停留时间与冷却均符合要求。</summary>
        CanLongMelee,
        /// <summary>贴身且可以提交挑斩起跳。</summary>
        CanLaunch,
        /// <summary>距离、冷却和抽签结果允许提交普通起跳攻击。</summary>
        CanJump,
        /// <summary>大剑兵已稳定进入自动起跳的空中等待。</summary>
        CanChooseAir,
        /// <summary>近身空中目标适合上挑，本跳仍有一次上挑机会。</summary>
        CanAirUppercut,
        /// <summary>目标进入近身空中攻击范围。</summary>
        CanAirClose,
        /// <summary>目标抬高且距离适合空中突进。</summary>
        CanAirDash,
        /// <summary>当前起跳已经登记了可执行的空中攻击。</summary>
        HasPlannedAirMove
    }

    /// <summary>本节点要检查的条件。行为树按图中顺序决定优先级。</summary>
    public Check condition;

    /// <summary>提供本轮战况的大剑兵组件。</summary>
    private GreatswordCombatBrain brain;

    /// <summary>行为树启动时缓存同一物体上的大剑兵组件。</summary>
    public override void OnAwake() => brain = GetComponent<GreatswordCombatBrain>();

    /// <summary>读取本轮已采样的数据，条件满足返回 Success，否则返回 Failure。</summary>
    public override TaskStatus OnUpdate() => Matches(brain.Facts) ? TaskStatus.Success : TaskStatus.Failure;

    /// <summary>根据本节点选择的条件判断传入战况，供树执行和规则对照检查使用。</summary>
    public bool Matches(GreatswordDecisionTree.CombatFacts facts)
    {
        return condition switch
        {
            Check.CannotAct => !facts.CanChooseAction,
            Check.HasNoTarget => !facts.HasValidTarget,
            Check.MustReposition => GreatswordDecisionTree.IsAttackPathBlocked(facts),
            Check.HasBetterPosition => facts.CanReachBetterPosition,
            Check.NeedsTurn => GreatswordDecisionTree.NeedsToFaceTarget(facts),
            Check.CanRush => GreatswordDecisionTree.CanUseRushSlash(facts),
            Check.CanCombo => GreatswordDecisionTree.CanUseTwoHitCombo(facts),
            Check.CanSlash => GreatswordDecisionTree.CanUseSingleSlash(facts),
            Check.InMeleeRange => GreatswordDecisionTree.IsInMeleeRange(facts.HorizontalDistance, facts.WasInMeleeRange),
            Check.CanStrafe => facts.StrafeOpportunity,
            Check.CanRushVariant => facts.RushVariantOpportunity && GreatswordDecisionTree.CanUseRushSlash(facts),
            Check.CanUppercut => facts.UppercutOpportunity && GreatswordDecisionTree.CanUseSingleSlash(facts),
            Check.CanLongMelee => facts.LongMeleeOpportunity && facts.HorizontalDistance <= 1.5f,
            Check.CanLaunch => facts.JumpOpportunity && facts.HorizontalDistance <= 1.3f,
            Check.CanJump => facts.JumpOpportunity && facts.HorizontalDistance > 1.3f &&
                facts.HorizontalDistance <= GreatswordDecisionTree.MaxJumpAttackDistance,
            Check.CanChooseAir => facts.CanChooseAirAction,
            Check.CanAirUppercut => facts.AirUppercutOpportunity && GreatswordDecisionTree.CanUseCloseAirMove(facts),
            Check.CanAirClose => GreatswordDecisionTree.CanUseCloseAirMove(facts),
            Check.CanAirDash => GreatswordDecisionTree.CanUseAirDash(facts),
            Check.HasPlannedAirMove => facts.HasPlannedAirMove && facts.HasValidTarget,
            _ => false
        };
    }
}

/// <summary>将行为树选中的一项行动交给大剑兵控制组件，并结束本轮选择。</summary>
[TaskCategory("DarkSouls/大剑兵"), TaskName("执行大剑兵行动")]
public sealed class ApplyGreatswordIntent : Action
{
    /// <summary>本叶节点向动作控制器提交的行动类别。</summary>
    public GreatswordDecisionTree.Action action;

    /// <summary>出招节点使用的招式标识符，其他行动可以留空。</summary>
    public string moveId;

    /// <summary>当前分支可用的候选招式。配置候选时，由大剑兵从中挑选一招提交。</summary>
    public string[] moveOptions;

    /// <summary>实际执行所选行动的大剑兵组件。</summary>
    private GreatswordCombatBrain brain;

    /// <summary>行为树启动时缓存同一物体上的大剑兵组件。</summary>
    public override void OnAwake() => brain = GetComponent<GreatswordCombatBrain>();

    /// <summary>只提交当前叶节点的行动。拒绝出招时仍结束本轮，等待下次重新判断。</summary>
    public override TaskStatus OnUpdate()
    {
        string selectedMove = moveOptions != null && moveOptions.Length > 0
            ? brain.PickMove(moveOptions)
            : moveId;
        brain.ApplyIntent(action, FriendlyName, selectedMove);
        return TaskStatus.Success;
    }
}

/// <summary>地面按原间隔采样，自动起跳进入可接招状态时提前开始下一轮。</summary>
[TaskCategory("DarkSouls/大剑兵"), TaskName("等待下一轮战况")]
public sealed class WaitForNextGreatswordDecision : Wait
{
    /// <summary>提供本次自动起跳是否已经可以接空中动作的状态。</summary>
    private GreatswordEnemyController controller;

    /// <summary>行为树启动时缓存同一物体上的大剑兵动作控制器。</summary>
    public override void OnAwake() => controller = GetComponent<GreatswordEnemyController>();

    /// <summary>空中动作开放时立即结束等待，其余情况按节点配置的时间等待。</summary>
    public override TaskStatus OnUpdate() => controller.CanChooseAirAction ? TaskStatus.Success : base.OnUpdate();
}
