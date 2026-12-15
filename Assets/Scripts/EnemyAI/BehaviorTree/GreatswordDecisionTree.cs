/// <summary>根据调用方提供的一轮战况选择大剑兵的行动，并返回选择理由。</summary>
public static class GreatswordDecisionTree
{
    // 招式标识符对应 GreatswordEnemyController.TryStartMove 接收的值。

    /// <summary>选择单刀时返回的招式标识符。</summary>
    public const string SingleSlash = "Combo_Attack_01_01";

    /// <summary>选择两段连斩时返回的招式标识符。</summary>
    public const string TwoHitCombo = "Combo_Attack_01_Two";

    /// <summary>选择第一种奔袭斩时返回的招式标识符。</summary>
    public const string RushSlash = "Run_Attack_01";

    /// <summary>开窗较早的第二种奔袭斩。</summary>
    public const string RushSlashTwo = "Run_Attack_02";

    /// <summary>作为近身起手的地面上挑。</summary>
    public const string GroundUppercut = "Attack_Up";

    /// <summary>从地面出招并进入空中等待的挑斩。</summary>
    public const string LaunchSlash = "Attack_Up_Floor_To_Air";

    /// <summary>增加自身后续伤害的地面强化。</summary>
    public const string GroundBuff = "Buff";

    /// <summary>近身空中上挑，出手后接一招下劈。</summary>
    public const string AirUppercut = "Attack_Up_Air_To_Air";

    /// <summary>起手和下落片段较短的第三种下劈。</summary>
    public const string LeapingDiveThree = "Attack_Air_to_Floor_03";

    /// <summary>近距离起跳时可以预选的三种跃劈，也是试玩面板识别跃劈按钮的依据。</summary>
    internal static readonly string[] LeapingDiveMoves =
        { "Attack_Air_to_Floor_01", "Attack_Air_to_Floor_02", LeapingDiveThree };

    /// <summary>是否为可以朝锁定落点飞行的下劈招式。</summary>
    public static bool IsLeapingDive(string moveId) => System.Array.IndexOf(LeapingDiveMoves, moveId) >= 0;

    /// <summary>自动远距离跳攻可以轮换的六种空中攻击。</summary>
    internal static readonly string[] LongJumpAttacks =
        { "Attack_Air_to_Floor_01", "Attack_Air_to_Floor_02", LeapingDiveThree,
            "Combo_Attack_Air_All", "Tornado_Attack_Air", "Dash_Air_Attack" };

    /// <summary>超过此水平距离时，普通起跳先向锁定位置移动，再执行选好的攻击，单位为米。</summary>
    internal const float StationaryJumpAttackDistance = 2.2f;

    /// <summary>允许自动起跳追击的最大水平距离，也是手动起跳计算前移距离的上限，单位为米。</summary>
    public const float MaxJumpAttackDistance = 6f;

    // 以下数值是首轮试玩参数。距离单位为米，夹角以模型正前方为 0 度。

    /// <summary>玩家进入近战范围和允许选择近战招式的最大水平距离。</summary>
    private const float MeleeEnterDistance = 1.75f;

    /// <summary>上一轮已经进入近战范围时，允许继续保持站位的最大水平距离。该距离用于减少站位反复切换。</summary>
    private const float MeleeExitDistance = 1.90f;

    /// <summary>允许选择奔袭斩的最小水平距离，包含该距离。</summary>
    private const float RushMinDistance = 2.05f;

    /// <summary>允许选择奔袭斩的最大水平距离，包含该距离。</summary>
    private const float RushMaxDistance = 3.10f;

    /// <summary>地面武器招式允许的最大绝对高度差。追踪和绕行使用独立的导航判断。</summary>
    private const float MaxHeightDifference = 0.55f;

    /// <summary>允许出招时，大剑兵模型的正前方与目标方向之间的最大水平夹角，单位为度。</summary>
    private const float MaxAttackAngle = 35f;

    /// <summary>允许选择奔袭斩前，调用方必须连续观察到目标拉远的最少次数。</summary>
    private const int RetreatSamplesRequired = 2;

    /// <summary>调用方可以根据决策结果执行的行动。</summary>
    public enum Action
    {
        /// <summary>本轮等待，等大剑兵可以行动或战况发生变化后再判断。</summary>
        Wait,

        /// <summary>沿导航移动到能够改善遮挡的可达位置。</summary>
        Reposition,

        /// <summary>转向目标，缩小大剑兵正前方与目标方向之间的夹角。</summary>
        FaceTarget,

        /// <summary>向目标靠近，直到进入合适的攻击距离。</summary>
        Approach,

        /// <summary>将决策结果中的招式标识符交给动作控制器。</summary>
        Attack,

        /// <summary>保持面向玩家，沿可行的一侧短距离横移。</summary>
        Strafe,

        /// <summary>通过普通战斗起跳进入空中等待，随后执行起跳前预选的下劈。</summary>
        Jump,

        /// <summary>从空中等待进入落地动作。</summary>
        Land,

        /// <summary>执行起跳前已经选好的空中下劈。</summary>
        AttackPlannedAirMove
    }

    /// <summary>调用方在同一轮提供的感知、寻路和动作许可数据。</summary>
    public struct CombatFacts
    {
        /// <summary>大剑兵当前是否可以选择新行动。若上一招仍在收招或恢复，则保持为 false。</summary>
        public bool CanChooseAction;

        /// <summary>当前交战目标是否仍有效，例如玩家对象仍存在且未死亡。</summary>
        public bool HasValidTarget;

        /// <summary>从大剑兵到目标的攻击连线是否避开了墙体和其他遮挡物。</summary>
        public bool HasClearAttackPath;

        /// <summary>导航系统是否允许大剑兵沿直线接近目标所在位置。</summary>
        public bool HasDirectNavigationPath;

        /// <summary>导航系统是否找到可以改善当前攻击条件的可达站位。</summary>
        public bool CanReachBetterPosition;

        /// <summary>大剑兵与目标在水平面上的距离，单位为米。</summary>
        public float HorizontalDistance;

        /// <summary>大剑兵与目标的竖直高度差，单位为米。选招时使用其绝对值。</summary>
        public float HeightDifference;

        /// <summary>大剑兵模型的正前方与目标方向之间的水平夹角，单位为度。选招时使用其绝对值。</summary>
        public float FacingAngle;

        /// <summary>调用方连续观察到目标与大剑兵之间的水平距离增加的次数。</summary>
        public int ConsecutiveRetreatSamples;

        /// <summary>上一轮是否仍在近战范围内。调用方在每轮采样后使用 <c>IsInMeleeRange</c> 更新该值。</summary>
        public bool WasInMeleeRange;

        /// <summary>单刀当前是否可供选择，例如该招式的冷却是否已经结束。</summary>
        public bool SingleSlashReady;

        /// <summary>两段连斩当前是否可供选择，例如该招式的冷却是否已经结束。</summary>
        public bool TwoHitComboReady;

        /// <summary>奔袭斩当前是否可供选择，例如该招式的冷却是否已经结束。</summary>
        public bool RushSlashReady;

        /// <summary>动作控制器上一次接受的招式标识符。尚未接受招式时可以为空。</summary>
        public string LastAcceptedMoveId;

        /// <summary>受击后的侧闪请求仍有效，且至少一侧的移动路线可走。</summary>
        public bool StrafeOpportunity;

        /// <summary>本轮允许从两种奔袭中选择开窗较早的第二种。</summary>
        public bool RushVariantOpportunity;

        /// <summary>本轮允许选择地面上挑作为短招变体。</summary>
        public bool UppercutOpportunity;

        /// <summary>本轮允许尝试四连斩或地面旋风斩。</summary>
        public bool LongMeleeOpportunity;

        /// <summary>当前进攻机会允许起跳，且冷却和目标位置符合要求。</summary>
        public bool JumpOpportunity;

        /// <summary>本轮可从自动起跳的空中等待状态选择后续。</summary>
        public bool CanChooseAirAction;

        /// <summary>当前可以优先选择近身空中攻击或突进。地面目标与预选下劈轮换。</summary>
        public bool AirFollowupOpportunity;

        /// <summary>还未用过空中上挑且本轮抽中上挑机会。</summary>
        public bool AirUppercutOpportunity;

        /// <summary>起跳前已经登记了一招下劈，空中没有其他攻击时执行。</summary>
        public bool HasPlannedAirMove;

    }

    /// <summary>保存一轮决策选出的行动、选择理由和招式标识符。</summary>
    public readonly struct Decision
    {
        /// <summary>调用方在这一轮应尝试执行的行动。</summary>
        public Action NextAction { get; }

        /// <summary>说明决策树为什么选择当前行动，供调试时查看。</summary>
        public string Reason { get; }

        /// <summary>出招时提交给动作控制器的招式标识符。其他行动的值为 null。</summary>
        public string MoveId { get; }

        /// <summary>记录选出的行动和理由。选择攻击时，调用方同时提供招式标识符。</summary>
        internal Decision(Action nextAction, string reason, string moveId = null)
        {
            NextAction = nextAction;
            Reason = reason;
            MoveId = moveId;
        }
    }

    /// <summary>
    /// 根据水平距离和上一轮近战状态判断是否仍在近战范围。
    /// 调用方将返回值保存为下一轮的 <c>WasInMeleeRange</c>。
    /// 该方法使用“进入距离/退出距离”双阈值形成滞回：
    /// 上一轮不在近战内时，需要进入 <c>MeleeEnterDistance</c> 才算进入；
    /// 上一轮已在近战内时，需要超过 <c>MeleeExitDistance</c> 才算离开，
    /// 以避免距离在边界附近波动时反复切换近战状态。
    /// </summary>
    /// <param name="distance">大剑兵与目标在水平面上的距离，单位米。</param>
    /// <param name="wasInMeleeRange">上一轮是否处于近战范围。</param>
    /// <returns>本轮是否应视为仍在近战范围。</returns>
    public static bool IsInMeleeRange(float distance, bool wasInMeleeRange) =>
        // 上一轮已在近战内时使用更大的退出距离，否则使用进入距离
        distance <= (wasInMeleeRange ? MeleeExitDistance : MeleeEnterDistance);

    /// <summary>检查本轮的身体攻击连线或导航直线是否受阻。</summary>
    public static bool IsAttackPathBlocked(CombatFacts facts) =>
        !facts.HasClearAttackPath || !facts.HasDirectNavigationPath;

    /// <summary>检查目标高度是否超出地面招式范围。</summary>
    public static bool IsTargetTooHighOrLow(CombatFacts facts) =>
        System.Math.Abs(facts.HeightDifference) > MaxHeightDifference;

    /// <summary>检查模型是否必须先转向目标。</summary>
    public static bool NeedsToFaceTarget(CombatFacts facts) =>
        System.Math.Abs(facts.FacingAngle) > MaxAttackAngle;

    /// <summary>检查距离、连续后撤样本和冷却是否允许选择奔袭斩。</summary>
    public static bool CanUseRushSlash(CombatFacts facts) =>
        !IsTargetTooHighOrLow(facts) && facts.HorizontalDistance >= RushMinDistance && facts.HorizontalDistance <= RushMaxDistance &&
        facts.ConsecutiveRetreatSamples >= RetreatSamplesRequired && facts.RushSlashReady;

    /// <summary>距离确实拉开且玩家自身也向外移动时，才将该轮记为后撤。</summary>
    public static bool IsRetreatSample(float lastDistance, float distance, float previousTargetDistanceNow, float step) =>
        lastDistance >= 0f && distance - lastDistance >= step && distance - previousTargetDistanceNow >= step;

    /// <summary>玩家在正面近身持续停留足够久，地面长招也已冷却时，允许尝试四连斩或旋风斩。</summary>
    public static bool HasLongMeleeOpening(float seconds, bool cooldownReady) => cooldownReady && seconds >= 0.55f;

    /// <summary>检查近战距离、上一轮站位、上一招和冷却是否允许选择两段连斩。</summary>
    public static bool CanUseTwoHitCombo(CombatFacts facts) =>
        !IsTargetTooHighOrLow(facts) && facts.HorizontalDistance <= MeleeEnterDistance && facts.WasInMeleeRange &&
        facts.TwoHitComboReady && facts.LastAcceptedMoveId != TwoHitCombo;

    /// <summary>检查目标距离和冷却是否允许选择单刀。</summary>
    public static bool CanUseSingleSlash(CombatFacts facts) =>
        !IsTargetTooHighOrLow(facts) && facts.HorizontalDistance <= MeleeEnterDistance && facts.SingleSlashReady;

    /// <summary>空中追击要求目标有效、身体连线通畅且目标仍在正面。</summary>
    public static bool HasAirTarget(CombatFacts facts) =>
        facts.HasValidTarget && facts.HasClearAttackPath && facts.FacingAngle <= 55f;

    /// <summary>检查水平距离是否适合低空近身招式，包括空中上挑。</summary>
    internal static bool IsInCloseAirRange(float distance) => distance >= 0.80f && distance <= 1.45f;

    /// <summary>检查地面或空中目标是否在低空近身招式的距离和高度范围内。</summary>
    public static bool CanUseCloseAirMove(CombatFacts facts) =>
        HasAirTarget(facts) && facts.AirFollowupOpportunity && System.Math.Abs(facts.HeightDifference) <= 1f &&
        IsInCloseAirRange(facts.HorizontalDistance);

    /// <summary>检查中距离目标是否在低空突进的水平距离和高度范围内。</summary>
    public static bool CanUseAirDash(CombatFacts facts) =>
        HasAirTarget(facts) && facts.AirFollowupOpportunity && System.Math.Abs(facts.HeightDifference) <= 0.95f &&
        facts.HorizontalDistance >= 1.80f && facts.HorizontalDistance <= 2.20f;

    /// <summary>
    /// 根据一轮战况选择大剑兵的行动。
    /// 先检查大剑兵能否行动、目标是否有效，
    /// 再检查攻击路径、高度差、朝向、距离、撤退采样和招式冷却，
    /// 最后返回首个满足条件的行动、理由以及需要时使用的招式标识符。
    /// 判断顺序体现了行动优先级：安全/有效性检查优先于攻击选择。
    /// </summary>
    /// <param name="facts">调用方在同一轮提供的感知、寻路和动作许可数据。</param>
    /// <returns>本轮应尝试执行的行动、选择理由和可选招式标识符。</returns>
    public static Decision Choose(CombatFacts facts)
    {
        // 1. 动作控制器尚未允许选择新行动：本轮只能等待
        if (!facts.CanChooseAction)
            return new Decision(Action.Wait, "动作未结束或当前无法行动");

        // 2. 玩家死亡或目标失效时停步，等待有效目标。
        if (!facts.HasValidTarget)
            return new Decision(Action.Wait, "交战目标已失效");

        // 3. 攻击路径被遮挡，或导航不允许直线接近：尝试调整站位；没有可达站位则等待
        if (IsAttackPathBlocked(facts))
            return RepositionOrWait(facts.CanReachBetterPosition, "直线路径受阻");

        // 4. 目标在侧面或背后，朝向夹角过大：先转向目标
        if (NeedsToFaceTarget(facts))
            return new Decision(Action.FaceTarget, "玩家在侧面或背后");

        float distance = facts.HorizontalDistance;

        // 5. 玩家持续拉远，且距离处于奔袭斩区间、奔袭斩已就绪：选择奔袭斩
        if (CanUseRushSlash(facts))
            return new Decision(Action.Attack, "玩家持续拉远，奔袭已就绪", RushSlash);

        // 6. 目标进入近战距离时，先检查两段连斩，再检查单刀。
        if (CanUseTwoHitCombo(facts))
            return new Decision(Action.Attack, "玩家持续留在近身，选择两段连斩", TwoHitCombo);
        if (CanUseSingleSlash(facts))
            return new Decision(Action.Attack, "玩家在正面短招范围，选择单刀", SingleSlash);

        // 7. 按滞回规则仍在近战范围内，但当前没有合适招式：保持站位并等待机会
        if (IsInMeleeRange(distance, facts.WasInMeleeRange))
            return new Decision(Action.Wait, "保持近身站位，等待合适的出招机会");

        // 8. 当前没有合适攻击且不在近战范围：继续接近目标
        return new Decision(Action.Approach, "当前没有合适的攻击，继续接近");
    }

    /// <summary>
    /// 路径受阻时的兜底决策。
    /// 如果导航系统能找到改善攻击条件的可达站位，则选择调整位置；
    /// 否则本轮等待，并说明具体原因。
    /// </summary>
    /// <param name="canReachBetterPosition">是否存在可以改善当前攻击条件的可达站位。</param>
    /// <param name="reason">触发本次兜底决策的原因，用于拼接调试理由。</param>
    /// <returns>选择调整位置或等待的决策结果。</returns>
    private static Decision RepositionOrWait(bool canReachBetterPosition, string reason) =>
        canReachBetterPosition
            // 有可达的更好站位：调整站位
            ? new Decision(Action.Reposition, reason + "，调整站位")
            // 没有可达的更好站位：暂时等待
            : new Decision(Action.Wait, reason + "，暂时没有可达站位");
}
