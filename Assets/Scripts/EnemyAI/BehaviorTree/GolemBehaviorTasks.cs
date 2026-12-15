using BehaviorDesigner.Runtime.Tasks;

/// <summary>在选择行动之前读取一份石像战况。</summary>
[TaskCategory("DarkSouls/石像"), TaskName("采样石像战况")]
public sealed class ReadGolemCombat : Action
{
    /// <summary>行为树所在石像的战况组件。</summary>
    private GolemCombatBrain brain;

    /// <summary>树初始化时找到和行为树挂在一起的战况组件。</summary>
    public override void OnAwake() => brain = GetComponent<GolemCombatBrain>();

    /// <summary>读取这一轮战况，完成后让树检查行动分支。</summary>
    public override TaskStatus OnUpdate()
    {
        brain.Sample();
        return TaskStatus.Success;
    }
}

/// <summary>检查当前战况是否应该走某一条石像分支。</summary>
[TaskCategory("DarkSouls/石像"), TaskName("检查石像战况")]
public sealed class GolemCombatCondition : Conditional
{
    /// <summary>决定这个节点具体检查哪项战况。</summary>
    public enum Check
    {
        /// <summary>还在攻击、过渡、失衡、暂停、死亡或其他动作受限状态。</summary>
        CannotAct,
        /// <summary>目标失效或脱离活动范围，需要回到岗位。</summary>
        Return,
        /// <summary>攻击被墙体、导航直线或高度差限制。</summary>
        Blocked,
        /// <summary>攻击已经结束，但还在收招停顿时间内。</summary>
        Recovering,
        /// <summary>在前面的分支未选中行动时，检查是否应开始或继续原地转向。</summary>
        Turn,
        /// <summary>玩家离开近身站位，石像可以再次向前接近。</summary>
        Approach
    }

    /// <summary>由图上的当前节点配置的判断类型。</summary>
    public Check condition;

    /// <summary>提供本轮战况的石像组件。</summary>
    private GolemCombatBrain brain;

    /// <summary>树初始化时找到同一物体上的战况组件。</summary>
    public override void OnAwake() => brain = GetComponent<GolemCombatBrain>();

    /// <summary>条件满足时选择当前分支，否则由 Selector 继续尝试后面的分支。</summary>
    public override TaskStatus OnUpdate()
    {
        bool matches = condition switch
        {
            Check.CannotAct => !brain.CanAct,
            Check.Return => brain.ShouldReturn,
            Check.Blocked => brain.AttackBlocked,
            Check.Recovering => brain.IsRecovering,
            Check.Turn => brain.ShouldTurnToTarget,
            Check.Approach => brain.ShouldApproach,
            _ => false
        };
        return matches ? TaskStatus.Success : TaskStatus.Failure;
    }
}

/// <summary>从行为树节点列出的候选里挑一招，向石像动作控制器提交一次。</summary>
[TaskCategory("DarkSouls/石像"), TaskName("选择并提交石像招式")]
public sealed class GolemAttackAction : Action
{
    /// <summary>该分支的候选招式 ID。按当前距离、朝向和冷却过滤。</summary>
    public string[] moveIds;

    /// <summary>负责选招和执行请求的石像组件。</summary>
    private GolemCombatBrain brain;

    /// <summary>树初始化时找到同一物体上的战况组件。</summary>
    public override void OnAwake() => brain = GetComponent<GolemCombatBrain>();

    /// <summary>没有合适招式时让树继续检查下个分支。提交请求后结束本轮选招。</summary>
    public override TaskStatus OnUpdate()
    {
        string id = brain.ChooseAttack(moveIds);
        if (id == null) return TaskStatus.Failure;

        brain.RequestAttack(id);
        return TaskStatus.Success;
    }
}

/// <summary>执行石像选中的等待、返回、绕障、转向或接近行动。</summary>
[TaskCategory("DarkSouls/石像"), TaskName("执行石像走位")]
public sealed class GolemMovementAction : Action
{
    /// <summary>当前节点要提交给石像组件的走位类型。</summary>
    public enum Intent
    {
        /// <summary>原地停止，原因使用节点显示名。</summary>
        Hold,
        /// <summary>沿导航路线返回出生位置。</summary>
        Return,
        /// <summary>沿完整导航路径绕障接近玩家。</summary>
        Detour,
        /// <summary>原地转身面向玩家。</summary>
        Turn,
        /// <summary>沿导航路线接近玩家。</summary>
        Approach
    }

    /// <summary>由图上的当前节点配置的走位类型。</summary>
    public Intent intent;

    /// <summary>负责执行走位的石像组件。</summary>
    private GolemCombatBrain brain;

    /// <summary>树初始化时找到同一物体上的战况组件。</summary>
    public override void OnAwake() => brain = GetComponent<GolemCombatBrain>();

    /// <summary>提交一项走位或停止请求，让树结束本轮行动选择。</summary>
    public override TaskStatus OnUpdate()
    {
        switch (intent)
        {
            case Intent.Return: brain.Move(true, false); break;
            case Intent.Detour: brain.Move(false, true); break;
            case Intent.Turn: brain.TurnToTarget(); break;
            case Intent.Approach: brain.Move(false, false); break;
            default: brain.Hold(FriendlyName); break;
        }
        return TaskStatus.Success;
    }
}
