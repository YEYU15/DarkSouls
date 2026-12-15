using System.Collections.Generic;
using UnityEngine;

/// <summary>通过大剑兵的独立 Animator 执行动作，并把攻击位移交给根刚体。</summary>
public sealed class GreatswordEnemyController : ActorController
{
    /// <summary>每次破韧需要累积的实际伤害，达到该值的命中打断当前动作。</summary>
    [Header("韧性"), SerializeField, Min(1f)] private float poiseLimit = 60f;

    /// <summary>上次破韧或成功弹反后已经累积的削韧值。</summary>
    public float PoiseDamage { get; private set; }

    /// <summary>验收面板显示的破韧门槛。</summary>
    public float PoiseLimit => poiseLimit;

    /// <summary>记录提交硬直的帧，防止动画开始过渡前，同帧的其他碰撞重复削韧。</summary>
    private int stunRequestedFrame = -1;

    /// <summary>最近一次受到有效削韧命中的游戏时间，脱离受击一段时间后已累积的削韧值缓慢回落。</summary>
    private float lastPoiseHitTime = float.NegativeInfinity;

    /// <summary>脱离受击多少秒后开始自然回落已累积的削韧值。</summary>
    private const float PoiseDecayDelaySeconds = 5.5f;

    /// <summary>削韧自然回落阶段每秒减少的削韧数值。</summary>
    private const float PoiseDecayPerSecond = 45f;

    /// <summary>所有攻击动画相对原速的倍率，两人配对招式也使用发起者的倍率。</summary>
    [Range(.1f, 2f)] public float AttackPlaybackSpeed = .75f;

    /// <summary>出招前的动画播放速度，收招或被打断时恢复。</summary>
    private float? speedBeforeAttack;

    /// <summary>第一刀使用源动画水平位移的比例。</summary>
    [SerializeField, Range(0f, 1f)] private float attackMotionScale = 0.65f;

    /// <summary>初始化时从同一对象读取的剑火组件。其他验收场景可以省略该组件。</summary>
    private GreatswordBladeFire bladeFire;

    /// <summary>本次挥砍已经结算过的受击者。</summary>
    private readonly HashSet<ActorManager> struckTargets = new HashSet<ActorManager>();

    /// <summary>当前已提交的攻击仍可以产生位移和伤害。</summary>
    private bool attackActive;

    /// <summary>当前跃劈按刀身中点瞄准和控制落点；旧模型的触发器也用此标记缩短判定范围。</summary>
    internal bool UsesBladeMidpoint { get; private set; }

    /// <summary>当前动作的水平位移比例，奔袭斩使用单独的比例控制冲刺距离。</summary>
    private float activeMotionScale;

    /// <summary>下一次物理更新将消耗的水平攻击位移。</summary>
    private Vector3 pendingAttackMotion;

    /// <summary>承担普通移动、墙体碰撞和攻击位移的角色根刚体。</summary>
    private Rigidbody body;

    /// <summary>保存手动移动请求供共用的地面运动代码读取。</summary>
    private EnemyInput movement;

    /// <summary>大剑兵可以执行的素材包招式。</summary>
    public GreatswordMoveCatalog moveCatalog;

    /// <summary>本次反击是否已由成功弹反授权。</summary>
    private bool counterReady;

    /// <summary>当前动作的空中控制是否接管重力。</summary>
    private bool airborne;

    /// <summary>当前空中动画配置的竖直速度。碰撞消除下落速度后，物理更新按此值继续下降。</summary>
    private float flightVerticalSpeed;

    /// <summary>下劈三从起手到落点的飞行时间，单位为秒。</summary>
    private const float ShortDiveSeconds = 0.46f;

    /// <summary>普通下劈一和二从起手到落点的飞行时间，单位为秒。</summary>
    private const float LongDiveSeconds = 0.70f;

    /// <summary>二阶段下劈二加快下落和出刀。起手及落地收剑按原速播放。</summary>
    private const float SecondDiveSpeed = 1.48f;

    /// <summary>强化下劈二从起手到落点的飞行时间，单位为秒。</summary>
    private const float EmpoweredDiveSeconds = .61f;

    /// <summary>下劈二正在加速，剑刃落低后恢复收剑速度。</summary>
    private bool fastDive;

    /// <summary>下劈一停止落地补位后，预留的前向刀路长度；在起跳时后移落点，不在接地后挪动。</summary>
    private const float FirstDiveLandingBackoff = .50f;

    /// <summary>已重做三种下劈刀路的 W16 试装模型，沿锁定方向前跃并在刀身可及距离落地。</summary>
    private GreatswordShoulderCarry shoulderCarry;
    /// <summary>奔袭刺击用可见的 W16 刀身确定剑尖方向。</summary>
    private Transform thrustBlade;
    /// <summary>W16 使用可见刀身补查高速挥动，其他武器沿用触发器。</summary>
    private GreatswordBladeSweep bladeSweep;
    /// <summary>踏地段使用脚下判定，剑上的火弧和伤害停止采样。</summary>
    internal bool IsStompWindow => bladeSweep && bladeSweep.StompWindow;

    /// <summary>关窗、受击或动作退出时，同时停止落脚检测与正在扩张的地火判定。</summary>
    internal void EndStompWindow()
    {
        if (bladeSweep) bladeSweep.StompWindow = false;
    }

    /// <summary>踏地真正接触地面时，二阶段在同一位置播放火焰。</summary>
    internal void PlayStompImpact(RaycastHit hit)
    {
        if (IsBuffed) bladeFire?.PlayStompImpact(hit);
    }

    /// <summary>只有这名角色正在用连续检测的 W16 武器盒才跳过原生触发器回调。</summary>
    internal bool HandlesBladeContact(Collider weapon) => bladeSweep != null && bladeSweep.isActiveAndEnabled && weapon == bladeSweep.Window;

    /// <summary>当前一刀只向敌方且尚未结算的角色提交接触。</summary>
    internal bool CanSweepTarget(ActorManager target) => attackActive && target != actorManager && !struckTargets.Contains(target);

#if UNITY_EDITOR
    /// <summary>为验收工具说明有效盒接触后没有进入伤害处理的实际原因。</summary>
    internal string SweepRejection(ActorManager target) => !attackActive ? "攻击已退出" :
        target == actorManager ? "碰到攻击者自身" : "同一刀已登记该目标";
#endif

    /// <summary>当前招式挥砍时刀身中点相对于角色的水平偏移。x 朝右，y 朝前，单位为米。</summary>
    private Vector2 diveBladeOffset;

    /// <summary>按下劈一、二、三排列的实测剑中点偏移；旧模型使用原有校准值。</summary>
    [SerializeField] private Vector2[] leapingDiveBladeOffsets =
        { new Vector2(.32f, .66f), new Vector2(.16f, 1.31f), new Vector2(.06f, .96f) };

    /// <summary>抛物线中点相对直线插值增加的高度，单位为米。</summary>
    private const float LeapingDiveLift = 0.45f;

    /// <summary>起跳时记录的玩家位置，供起跳前移和下劈落点计算使用。</summary>
    private Vector3? plannedAirTarget;

    /// <summary>空中突进斩锁定目标的水平位置和本次允许降到的脚底高度。动作取消时清空。</summary>
    private Vector3? airDashApproach;

    /// <summary>远距离起跳前移的最短时间，单位为秒。</summary>
    private const float MinJumpAdvanceSeconds = 0.46f;

    /// <summary>长距离跃进的平均水平速度上限，单位为米每秒。</summary>
    private const float MaxJumpAdvanceMeanSpeed = 7.5f;

    /// <summary>本次起跳预计前移多长时间，距离较远时适当延长。</summary>
    private float jumpAdvanceDuration;

    /// <summary>本次起跳沿锁定方向的总水平位移。预选攻击提交或被打断时清空。</summary>
    private Vector3 jumpAdvance;

    /// <summary>当前起跳前移已经消耗的物理时间，单位为秒。</summary>
    private float jumpAdvanceElapsed;

    /// <summary>跃劈已提交时等待 Animator 进入起手的锁定目标位置。</summary>
    private Vector3? diveTargetOnEnter;

    /// <summary>按锁定目标位置计算的整段飞行位移。</summary>
    private Vector3 diveTravel;

    /// <summary>当前跃劈的飞行时长，与该招的起手和下落动画长度对应。</summary>
    private float diveDuration;

    /// <summary>跃劈开始后的飞行时间，完成或取消时停止接管位移。</summary>
    private float diveElapsed = float.PositiveInfinity;

    /// <summary>记录大剑兵本次战斗的半血强化进度。</summary>
    private enum EnrageStage
    {
        /// <summary>尚未达到一半生命值。</summary>
        WaitingForHalfHealth,
        /// <summary>已触发强化，等待可以从地面出招。</summary>
        Pending,
        /// <summary>已提交地面强化动画，尚未到达施力帧。</summary>
        Casting,
        /// <summary>已通过施力帧，等待动画收势和过渡结束。</summary>
        Finishing,
        /// <summary>强化完整结束，后续攻击持续增伤。</summary>
        Empowered
    }

    /// <summary>大剑兵当前的半血强化进度。</summary>
    private EnrageStage enrageStage;

    /// <summary>自动起跳进入空中等待后发出落地请求的游戏时间。无待处理请求时为正无穷。</summary>
    private float autoLandAt = float.PositiveInfinity;

    /// <summary>当前这一跳需要自动执行后续或落地。</summary>
    private bool autoLand;

    /// <summary>手动试玩请求在 Animator 允许后立即提交指定的空中招式或落地。</summary>
    private bool previewAirAction;

    /// <summary>本次起跳已登记的空中攻击。行为树停用时动作控制器也会尝试执行。</summary>
    public string PlannedAirMove { get; private set; }

    /// <summary>本次已按指定攻击的距离安排远距离起跳，预选招式提交前应保留。</summary>
    internal bool HasCommittedAirApproach => jumpAdvance != Vector3.zero;

    /// <summary>远距离起跳还在水平前移，空中攻击需等到前移结束。</summary>
    private bool IsAdvancingInJump => HasCommittedAirApproach && jumpAdvanceElapsed < jumpAdvanceDuration;

    /// <summary>当前这一次起跳是否以地面挑斩开始。</summary>
    internal bool StartedWithLaunchSlash { get; private set; }

    /// <summary>这次起跳已提交空中上挑，后续只执行已经登记的下劈。</summary>
    public bool UsedAirUppercut { get; private set; }

    /// <summary>上挑已挥完且处于收势，可以从当前姿势接入预选下劈。</summary>
    private bool CanContinueUppercut
    {
        get
        {
            if (!UsedAirUppercut || PlannedAirMove == null || animator.IsInTransition(0))
                return false;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            // 上挑在第 20 帧关闭伤害。等收势开始后，再混入下一刀。
            return state.IsName("Pack_Attack_Up_Air_To_Air") && state.normalizedTime >= 0.78f;
        }
    }

    /// <summary>起跳触发器已提交，等待 Animator 进入起跳或收到取消指令。</summary>
    private bool jumpRequested;

    /// <summary>落地触发器已提交，等待 Animator 切换状态，期间不再接受空中动作。</summary>
    private bool landingRequested;

    /// <summary>一段侧闪的水平位移，单位为米。</summary>
    internal const float SidestepDistance = 1.5f;

    /// <summary>左右 Dash 素材都是 30 帧每秒，从第 0 帧播放到第 25 帧。</summary>
    private const float DashClipSeconds = 25f / 30f;

    /// <summary>大剑兵 Animator 中左右 Dash 共享的覆盖层名称。</summary>
    private const string DashLayerName = "Sidestep";

    /// <summary>当前 Dash 的动画层索引，-1 表示没有播放。</summary>
    private int dashLayer = -1;

    /// <summary>本次 Dash 开始的游戏时间，用于计算动画混合权重。</summary>
    private float dashStartedAt;

    /// <summary>当前侧闪沿起步时选定方向的总位移。</summary>
    private Vector3 sidestepTravel;

    /// <summary>当前侧闪总时长，单位为秒。</summary>
    private float sidestepDuration;

    /// <summary>侧闪中实际水平移动的时长。预览动作可以在位移结束后继续播放落脚。</summary>
    private float sidestepMoveDuration;

    /// <summary>侧闪开始到水平移动前的准备时间，普通侧闪为零。</summary>
    private float sidestepMoveDelay;

    /// <summary>刚体已经执行的侧闪时间，单位为秒。</summary>
    private float sidestepElapsed;

    /// <summary>Dash 从起步到落脚混合完成期间免疫普通命中。动作结束或取消后恢复伤害判定。</summary>
    internal bool HasDashInvincibility => dashLayer >= 0 && IsSidestepping;

    /// <summary>已进入侧闪，行为树等整段动作及落脚混合结束再选下一招。</summary>
    public bool IsSidestepping => sidestepElapsed < sidestepDuration;

    /// <summary>当前连招逐段读取位置的目标。</summary>
    private ActorManager comboTarget;

    /// <summary>起跳前登记的连招目标，供空中自动后续及试玩使用。</summary>
    private ActorManager plannedComboTarget;

    /// <summary>当前前摇读取到的玩家世界位置，伤害窗口打开后清除。</summary>
    private Vector3? comboWindupTarget;

    /// <summary>当前前摇开始时的朝向，用于限制这一刀能转多少。</summary>
    private Quaternion comboWindupStartFacing;

    /// <summary>共用战斗管理器，供配对动作读取血量及结算。</summary>
    public ActorManager Actor => actorManager;

    /// <summary>角色当前可从地面提交动作。</summary>
    public bool IsReadyForMove => !attackActive && !jumpRequested && !airborne && !IsSidestepping &&
        CanProcessActions() && IsInGroundState();

    /// <summary>行为树可从稳定空中等待选招，或在上挑收势时提交已经登记的下劈。</summary>
    public bool CanChooseAirAction => !IsEnraging && autoLand && !previewAirAction && CanProcessActions() &&
        (CanContinueUppercut || (IsAirReady && !animator.IsInTransition(0)));

    /// <summary>空中等待时可接动作。受击、暂停、处决锁定或已有攻击时拒绝。</summary>
    private bool IsAirReady => airborne && !attackActive && !landingRequested && !IsAdvancingInJump &&
        CanProcessActions() && CheckState("GreatswordAirReady");

    /// <summary>地面强化已经结束，且角色仍存活。</summary>
    public bool IsBuffed => enrageStage == EnrageStage.Empowered && !IsDead;

    /// <summary>已强化的攻击从提交到收招都加强贴刃火，处决也使用同样的剑火。</summary>
    internal bool ShowsAttackFlame => IsBuffed && (attackActive || IsExecuting);

    /// <summary>强化已经施力且角色存活、控制器启用时返回真，供头部特效判断是否显示。</summary>
    internal bool ShowsEnrageEffects => isActiveAndEnabled && !IsDead &&
        enrageStage is EnrageStage.Finishing or EnrageStage.Empowered;

    /// <summary>半血强化尚未完成，当前处于减伤和抗打断阶段。</summary>
    internal bool IsEnraging => enrageStage is EnrageStage.Pending or EnrageStage.Casting or EnrageStage.Finishing;

    /// <summary>受理强化动作后到收势结束前且角色存活时，持剑手按强化流程控制握姿。</summary>
    internal bool IsPlayingBuff => !IsDead && enrageStage is EnrageStage.Casting or EnrageStage.Finishing;

    /// <summary>武器伤害倍率，强化完成后持续增伤直到死亡。</summary>
    internal float GreatswordDamageMultiplier => IsBuffed ? 1.25f : 1f;

    /// <summary>扣血前限制首次到达半血的伤害，并让之后的命中在强化完成前只造成一成伤害。</summary>
    internal float ResolveIncomingDamage(float damage)
    {
        if (damage <= 0f) return damage;
        QueueEnrageIfNeeded();
        if (IsEnraging) return damage * 0.10f;
        if (enrageStage != EnrageStage.WaitingForHalfHealth || IsDead) return damage;

        var health = actorManager.stateManager;
        float damageToHalfHealth = health.HP - health.MaxHP * 0.5f;
        if (damage < damageToHalfHealth) return damage;

        // 这一击把血量停在半血，并在下一击到来前锁定强化。
        enrageStage = EnrageStage.Pending;
        return damageToHalfHealth;
    }

    /// <summary>场景或验收脚本直接设置生命值时，达到半血且仍存活也会锁定强化。</summary>
    private void QueueEnrageIfNeeded()
    {
        if (enrageStage != EnrageStage.WaitingForHalfHealth || IsDead) return;
        var health = actorManager.stateManager;
        if (health.HP > 0f && health.HP <= health.MaxHP * 0.5f)
            enrageStage = EnrageStage.Pending;
    }

    /// <summary>按实际扣血累积削韧。破韧时让攻击者取得本次正面处决机会，未破韧的普通命中仍可触发行为树侧闪。</summary>
    internal void ReceivePoiseDamage(float damage, ActorManager attacker, bool allowDash)
    {
        if (damage <= 0f || IsExecuting || IsEnraging || stunRequestedFrame == Time.frameCount ||
            CheckState("Stunned") || CheckState("StunnedIdle") || CheckState("StunnedRecover") ||
            animator.GetNextAnimatorStateInfo(0).IsName("Stunned")) return;

        lastPoiseHitTime = Time.time;
        PoiseDamage += damage;
        if (PoiseDamage >= poiseLimit)
            actorManager.Stunned(attacker);
        else if (allowDash && TryGetComponent(out GreatswordCombatBrain brain))
            brain.OnPlayerHit(attacker);
    }

    /// <summary>成功弹反后登记一次反击许可。</summary>
    public void ArmCounter()
    {
        counterReady = true;
    }

    /// <summary>开始一次普通起跳，空中招式可以在空中等待阶段提交。</summary>
    public bool TryStartJump()
    {
        if (!IsReadyForMove || IsEnraging) return false;
        SetMovement(Vector3.zero);
        StopOrdinaryMovement();
        jumpRequested = true;
        animator.SetTrigger("GreatswordJump");
        return true;
    }

    /// <summary>离开空中等待状态，恢复下落和地面动作。</summary>
    public bool TryLand()
    {
        if (!IsAirReady) return false;
        landingRequested = true;
        PlannedAirMove = null;
        plannedAirTarget = null;
        plannedComboTarget = null;
        jumpAdvance = Vector3.zero;
        animator.SetTrigger("GreatswordLand");
        autoLandAt = float.PositiveInfinity;
        return true;
    }

    /// <summary>先确认空中攻击存在且右手武器可用，再提交普通起跳或挑斩起跳。</summary>
    public bool TryStartPlannedJump(string airMove, bool withSlash, Vector3? targetPosition = null,
        ActorManager comboTarget = null)
    {
        var move = moveCatalog == null ? null : System.Array.Find(moveCatalog.moves, item => item.id == airMove);
        if (move == null || move.kind != GreatswordMoveKind.Air || animator.IsInTransition(0) || !CanAttackWithHand("R"))
            return false;
        if (airMove == GreatswordDecisionTree.AirUppercut &&
            (targetPosition is not Vector3 uppercutTarget || !IsInUppercutRange(uppercutTarget)))
            return false;
        if (!(withSlash ? TryStartMove(GreatswordDecisionTree.LaunchSlash) : TryStartJump())) return false;

        // 记录起跳时的位置。玩家移动后，角色仍沿原路线执行预选攻击。
        PlannedAirMove = airMove;
        plannedAirTarget = targetPosition;
        plannedComboTarget = comboTarget;
        if (!withSlash && targetPosition is Vector3 destination)
            PrepareJumpAdvance(airMove, destination);

        autoLand = true;
        StartedWithLaunchSlash = withSlash;
        UsedAirUppercut = false;
        return true;
    }

    /// <summary>从大剑兵当前脚下测量目标与空中上挑所需的水平距离。</summary>
    private bool IsInUppercutRange(Vector3 position) =>
        GreatswordDecisionTree.IsInCloseAirRange(Vector3.ProjectOnPlane(position - body.position, Vector3.up).magnitude);

    /// <summary>根据招式需要的距离计算起跳前移量，近距离起跳沿用原有位移。</summary>
    private void PrepareJumpAdvance(string airMove, Vector3 destination)
    {
        Vector3 horizontal = Vector3.ProjectOnPlane(destination - body.position, Vector3.up);
        float distance = horizontal.magnitude;
        if (distance <= GreatswordDecisionTree.StationaryJumpAttackDistance) return;

        // 下劈先接近到已校准的试验距离，再由各招抛物线完成剩余位移。
        float attackDistance = airMove switch
        {
            "Dash_Air_Attack" => 1.90f,
            _ => GreatswordDecisionTree.IsLeapingDive(airMove)
                ? GreatswordDecisionTree.StationaryJumpAttackDistance
                : 1.15f
        };
        float advance = Mathf.Min(distance, GreatswordDecisionTree.MaxJumpAttackDistance) - attackDistance;
        jumpAdvance = horizontal / distance * advance;
        jumpAdvanceDuration = Mathf.Max(MinJumpAdvanceSeconds, advance / MaxJumpAdvanceMeanSpeed);
        jumpAdvanceElapsed = 0f;
    }

    /// <summary>从地面一键试玩指定的空中招式或挑斩起跳，并在动作结束后落地。</summary>
    public bool TryPreviewAirAction(string moveId, Vector3 targetPosition, ActorManager comboTarget = null)
    {
        if (moveId == GreatswordDecisionTree.LaunchSlash)
        {
            // 挑斩本身已有攻击和起跳，进入空中等待后直接接落地。
            if (!TryStartMove(moveId)) return false;
            autoLand = true;
        }
        else if (!TryStartPlannedJump(moveId, false, targetPosition, comboTarget))
        {
            return false;
        }

        // 请求已接受、动画尚未求值时统一对准站位；挑斩起跳也需要此步骤，避免沿上一招的背向出刀。
        Vector3 facing = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        if (facing.sqrMagnitude > 0.0001f)
        {
            Quaternion rotation = Quaternion.LookRotation(facing);
            transform.rotation = rotation;
            PlayerModel.transform.rotation = rotation;
        }

        previewAirAction = true;
        return true;
    }

    /// <summary>更新半血强化、空中招式、连段转向和 Dash 动画混合。</summary>
    protected override void Update()
    {
        if (PoiseDamage > 0f && Time.time - lastPoiseHitTime >= PoiseDecayDelaySeconds)
            PoiseDamage = Mathf.MoveTowards(PoiseDamage, 0f, PoiseDecayPerSecond * Time.deltaTime);

        QueueEnrageIfNeeded();
        if (enrageStage == EnrageStage.Casting && !attackActive && !animator.IsInTransition(0) && IsInGroundState())
        {
            // 若强化起手在进入Pack_Buff前被状态切回地面打断，退回Pending以便立即重新发起强化，避免永久停在Casting锁死行动。
            enrageStage = EnrageStage.Pending;
        }
        if (enrageStage == EnrageStage.Pending && !animator.IsInTransition(0))
        {
            // 当前招式结束后，地面直接强化，空中先落地。
            if (!TryStartMove(GreatswordDecisionTree.GroundBuff)) TryLand();
        }
        else if (enrageStage == EnrageStage.Finishing && IsReadyForMove && !animator.IsInTransition(0))
        {
            enrageStage = EnrageStage.Empowered;
        }
        else if (CanContinueUppercut && (previewAirAction || animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 0.90f))
        {
            // 手动按钮直接接下劈。自动模式先给行为树提交机会，接近上挑末尾时由控制器兜底。
            TryStartMove(PlannedAirMove);
        }
        else if (Time.time >= autoLandAt && IsAirReady && !animator.IsInTransition(0) &&
            (PlannedAirMove == null || !TryStartMove(PlannedAirMove)))
            TryLand();
        base.Update();
        UpdateComboAim();
        UpdateDashAnimation();
    }

    /// <summary>按标识提交动作，连招目标供后续各段前摇读取位置。</summary>
    public bool TryStartMove(string id, GreatswordEnemyController target = null, Vector3? airTargetPosition = null,
        ActorManager comboTarget = null)
    {
        bool isEnrage = id == GreatswordDecisionTree.GroundBuff;
        if (isEnrage ? enrageStage != EnrageStage.Pending : IsEnraging) return false;

        comboTarget ??= target?.Actor;
        switch (id)
        {
            case "Combo_Attack_01_01": return TryStartGreatswordAttack();
            case "Combo_Attack_01_Two": return TryStartGreatswordCombo(comboTarget);
            case "Run_Attack_01": return TryStartGreatswordRush();
        }

        if (moveCatalog == null) return false;
        var move = System.Array.Find(moveCatalog.moves, item => item.id == id);
        bool continuesUppercut = attackActive && id == PlannedAirMove && CanContinueUppercut;
        if (move == null || !CanProcessActions() || (attackActive && !continuesUppercut) ||
            animator.IsInTransition(0)) return false;
        if (move.kind == GreatswordMoveKind.Execution)
            return target != null && GetComponent<GreatswordExecutionPair>().TryStart(this, target, id);

        Vector3? uppercutTarget = null;
        if (move.kind == GreatswordMoveKind.Air)
        {
            if ((!IsAirReady && !continuesUppercut) || (UsedAirUppercut && id != PlannedAirMove)) return false;
            if (id == GreatswordDecisionTree.AirUppercut)
            {
                uppercutTarget = airTargetPosition ?? target?.transform.position ?? plannedAirTarget;
                if (HasCommittedAirApproach || uppercutTarget is not Vector3 position || !IsInUppercutRange(position))
                    return false;
            }
        }
        else if (!IsReadyForMove || (move.kind == GreatswordMoveKind.Counter && !counterReady))
        {
            return false;
        }

        if (!isEnrage && !CanAttackWithHand("R")) return false;
        if (continuesUppercut) pendingAttackMotion = Vector3.zero;
        CommitAttack(move.slot, false, move.motionScale,
            comboTarget ?? (move.kind == GreatswordMoveKind.Air ? plannedComboTarget : null), useAttackSpeed: !isEnrage);
        if (isEnrage) enrageStage = EnrageStage.Casting;
        if (move.kind == GreatswordMoveKind.Counter) counterReady = false;
        if (move.kind == GreatswordMoveKind.Air)
        {
            autoLandAt = float.PositiveInfinity;
            if (id == "Dash_Air_Attack" &&
                (airTargetPosition ?? plannedAirTarget ?? comboTarget?.transform.position) is Vector3 dashTarget)
            {
                // 出刀时略降到地面目标上方；目标本身在空中时保留平飞高度。
                dashTarget.y = Mathf.Clamp(dashTarget.y + .28f, body.position.y - .55f, body.position.y);
                airDashApproach = dashTarget;
            }
            if (GreatswordDecisionTree.IsLeapingDive(id))
            {
                UsesBladeMidpoint = true;
                diveTargetOnEnter = UsedAirUppercut ? plannedAirTarget : airTargetPosition ?? plannedAirTarget;
                diveDuration = id == GreatswordDecisionTree.LeapingDiveThree ? ShortDiveSeconds : LongDiveSeconds;
                if (id == "Attack_Air_to_Floor_02")
                {
                    fastDive = IsBuffed;
                    animator.SetFloat("SecondDiveSpeed", fastDive ? SecondDiveSpeed : 1f);
                    if (fastDive) diveDuration = EmpoweredDiveSeconds;
                }
                // 按各招实际命中窗口内的刀身中点校准落点。
                diveBladeOffset = id switch
                {
                    // W16 按原片分别落刃。第一招在右前方掠地，另外两招在正前方伸得更远。
                    "Attack_Air_to_Floor_01" when shoulderCarry != null => new Vector2(.34f, 1.32f),
                    "Attack_Air_to_Floor_02" when shoulderCarry != null => new Vector2(.02f, 1.64f),
                    "Attack_Air_to_Floor_03" when shoulderCarry != null => new Vector2(.02f, 1.44f),
                    "Attack_Air_to_Floor_01" => leapingDiveBladeOffsets[0] + Vector2.up * FirstDiveLandingBackoff,
                    "Attack_Air_to_Floor_02" => leapingDiveBladeOffsets[1],
                    _ => leapingDiveBladeOffsets[2]
                };
            }
            if (uppercutTarget is Vector3 closeTarget)
            {
                // 优先保留本次起跳已选的下劈。手动上挑没有预选下劈时使用下劈三。
                if (!GreatswordDecisionTree.IsLeapingDive(PlannedAirMove))
                    PlannedAirMove = GreatswordDecisionTree.LeapingDiveThree;

                // 锁定上挑出手时的水平位置，并保留起跳时记录的落点高度。
                plannedAirTarget = new Vector3(closeTarget.x, plannedAirTarget?.y ?? closeTarget.y, closeTarget.z);
                UsedAirUppercut = true;
                autoLand = true;
            }
            else
            {
                PlannedAirMove = null;
                plannedAirTarget = null;
                plannedComboTarget = null;
                jumpAdvance = Vector3.zero;
            }
        }
        return true;
    }

    /// <summary>动画切入起跳、保持或下劈时设置竖直速度。</summary>
    public void SetFlightPhase(float speed)
    {
        if (!CanProcessActions()) return;
        jumpRequested = false;
        airborne = true;
        flightVerticalSpeed = attackActive ? speed * animator.speed : speed;
        body.useGravity = false;
        if (diveTargetOnEnter is Vector3 destination)
        {
            diveTargetOnEnter = null;
            BeginLeapingDive(destination);
        }
        if (diveElapsed < diveDuration) return;

        var velocity = body.linearVelocity;
        velocity.y = flightVerticalSpeed;
        body.linearVelocity = velocity;
    }

    /// <summary>按锁定方向计算下劈位移；W16 只前跃到刀身可及距离。</summary>
    private void BeginLeapingDive(Vector3 destination)
    {
        Vector3 offset = destination - body.position;
        Vector3 horizontal = new Vector3(offset.x, 0f, offset.z);
        Vector3 forward = Vector3.ProjectOnPlane(PlayerModel.transform.forward, Vector3.up).normalized;
        float ahead = Vector3.Dot(horizontal, forward);
        if (shoulderCarry != null)
        {
            // 起跳时按该招的刀身中段确定落点。贴身时在原处落刀，空中沿锁定的路线落下。
            float advance = Mathf.Max(0f, ahead - diveBladeOffset.y);
            float side = Mathf.Clamp(diveBladeOffset.x, -advance, advance);
            diveTravel = Vector3.ClampMagnitude(forward * advance - PlayerModel.transform.right * side, 1.8f);
        }
        else
        {
            if (ahead <= 0f) return;
            // 其他模型仍使用原来的刀身标定值。
            Vector3 travel = horizontal - forward * diveBladeOffset.y - PlayerModel.transform.right * diveBladeOffset.x;
            diveTravel = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(travel, Vector3.up), 1.8f);
        }
        diveTravel.y = Mathf.Min(0f, offset.y + 0.06f);
        diveElapsed = 0f;
        bladeFire?.SetDiving(true);
    }

    /// <summary>普通跃劈沿抛物线先抬升再下落。上挑后的下劈从当前高度开始加速下降。</summary>
    private Vector3 LeapingDiveOffset(float progress)
    {
        // W16 把前跃集中在前 60% 航程内，后段只垂直下砸。
        float horizontalProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / (shoulderCarry != null ? .60f : .80f)));
        Vector3 offset = diveTravel * horizontalProgress;
        offset.y = UsedAirUppercut
            ? diveTravel.y * progress * progress
            : diveTravel.y * progress + 4f * LeapingDiveLift * progress * (1f - progress);
        return offset;
    }

    /// <summary>进入空中等待后结束上一个招式并稳定在空中。</summary>
    public void OnGreatswordAirReady()
    {
        CancelAttack(false);
        SetFlightPhase(0f);
        // 试玩在过渡结束后立即提交。行为树发起的起跳留出时间选招，再由控制器兜底。
        if (autoLand) autoLandAt = Time.time + (previewAirAction ? 0f : 0.85f);
    }

    /// <summary>接受地面强化的施力事件，点燃当前右手大剑，再等待收势结束。</summary>
    public void ApplyBuff(AnimationEvent animationEvent)
    {
        if (enrageStage == EnrageStage.Casting && attackActive &&
            animationEvent.animatorStateInfo.IsName("Pack_Buff"))
        {
            enrageStage = EnrageStage.Finishing;
            bladeFire?.Ignite(actorManager.weaponManager.WeaponHandleRight);
        }
    }

    /// <summary>读取动作执行所需的角色组件，以及同一对象上的可选剑火组件。</summary>
    protected override void Awake()
    {
        movement = GetComponent<EnemyInput>();
        PI = movement;
        body = GetComponent<Rigidbody>();
        bladeFire = GetComponent<GreatswordBladeFire>();
        base.Awake();
        if (!TryGetComponent<BossHealthBarUI>(out _))
            gameObject.AddComponent<BossHealthBarUI>();
        var carry = PlayerModel.GetComponentInChildren<GreatswordShoulderCarry>(true);
        shoulderCarry = carry;
        if (carry != null && !carry.TryGetComponent(out bladeSweep))
            bladeSweep = carry.gameObject.AddComponent<GreatswordBladeSweep>();
        thrustBlade = carry != null ? carry.transform : null;
        // 用剑火和扛剑组件共同识别 W16 大剑兵。展台和其他角色保留原有材质。
        if (bladeFire != null && shoulderCarry != null)
        {
            if (!TryGetComponent<GreatswordLeftEyeFire>(out _)) gameObject.AddComponent<GreatswordLeftEyeFire>();
            gameObject.AddComponent<GreatswordArmorEmbers>();
            if (!TryGetComponent<EnemyDeathDissolve>(out var deathDissolve))
            {
                deathDissolve = gameObject.AddComponent<EnemyDeathDissolve>();
                deathDissolve.ConfigureForBoss(animator, PlayerModel);
            }
        }
    }

    /// <summary>在地面更新移动方向和走跑档位。动作受限时同时清除方向和奔跑请求。</summary>
    public void SetMovement(Vector3 direction, bool run = false)
    {
        if (IsReadyForMove && !IsEnraging && direction.sqrMagnitude > 0f)
        {
            movement.SetMoveDirection(direction.normalized);
            movement.run = run;
        }
        else
        {
            movement.StopMovement();
        }
    }

    /// <summary>沿角色左侧或右侧发起 Dash。普通入口要求稳定地面；受击响应可打断站地硬直，验收面板可指定倍速。</summary>
    public bool TryStartDash(int side, float playbackSpeed = 1f, bool interruptHit = false)
    {
        if (side == 0 || playbackSpeed <= 0f) return false;
        int layer = animator.GetLayerIndex(DashLayerName);
        if (layer < 0) return false;

        Vector3 direction = PlayerModel.transform.right * (side < 0 ? -1f : 1f);
        if (!TryStartSidestep(direction, DashClipSeconds / playbackSpeed, .20f / playbackSpeed, .05f / playbackSpeed, interruptHit))
            return false;

        dashLayer = layer;
        dashStartedAt = Time.time;
        animator.SetFloat("DashSpeed", playbackSpeed);
        animator.Play(side < 0 ? "Sidestep.DashLeft" : "Sidestep.DashRight", layer, 0f);
        animator.SetLayerWeight(layer, 0f);
        return true;
    }

    /// <summary>逐帧混合 Dash 姿势，最后 0.20 秒逐渐交还给待机状态。</summary>
    private void UpdateDashAnimation()
    {
        if (dashLayer < 0) return;
        float elapsed = Time.time - dashStartedAt;
        if (!IsSidestepping)
        {
            ClearDashAnimation();
            return;
        }

        float blendOutSeconds = Mathf.Min(.20f, sidestepDuration * .5f);
        float weight = Mathf.Min(elapsed / .05f, (sidestepDuration - elapsed) / blendOutSeconds);
        animator.SetLayerWeight(dashLayer, Mathf.Clamp01(weight));
    }

    /// <summary>Dash 结束或被打断时关闭覆盖层，让基础状态机接管姿势。</summary>
    private void ClearDashAnimation()
    {
        if (dashLayer < 0) return;
        animator.SetLayerWeight(dashLayer, 0f);
        dashLayer = -1;
    }

    /// <summary>启动 Dash 或 JumpDodge 预览的共用刚体位移，并保持起步朝向。</summary>
    internal bool TryStartSidestep(Vector3 direction, float duration, float moveSeconds, float moveDelay, bool interruptHit = false)
    {
        if (IsEnraging || duration <= 0f || moveSeconds <= 0f || direction.sqrMagnitude < 0.0001f) return false;
        if (interruptHit)
        {
            // 普通受击关闭了输入，因此检查不含输入锁的动作许可；死亡、处决、暂停和空中仍不能用地面 Dash。
            if (!CanProcessActionWithLockedInput() || !animator.GetBool("IsGround") ||
                airborne || jumpRequested || IsSidestepping ||
                CheckState("Stunned") || CheckState("StunnedIdle") || CheckState("StunnedRecover")) return false;
            CancelAttack();
            animator.ResetTrigger("OnHit");
            // 立即解除普通硬直的输入锁，并让基础层混回待机。Dash 覆盖层负责实际闪身姿势。
            OnGroundEnter();
            animator.CrossFadeInFixedTime("Base Layer.Ground", .05f, 0);
        }
        else if (!IsReadyForMove) return false;
        movement.StopMovement();
        StopOrdinaryMovement();
        sidestepTravel = direction.normalized * SidestepDistance;
        sidestepDuration = duration;
        // 蹬地和落脚期间角色保持站位，只有中间这段时间执行横向位移。
        sidestepMoveDelay = Mathf.Clamp(moveDelay, 0f, duration * .99f);
        sidestepMoveDuration = Mathf.Min(moveSeconds, duration - sidestepMoveDelay);
        sidestepElapsed = 0f;
        return true;
    }

    /// <summary>奔跑时混入正面跑步剪辑，侧闪时让基础层回到待机以便混合。</summary>
    protected override void UpdateAnimatorMovement()
    {
        if (movement.run && IsReadyForMove)
        {
            // 从当前步态逐渐进入快跑，收招后起步和横移转追击都经过同一段加速。
            float step = 2f * Time.deltaTime / .24f;
            animator.SetFloat("Forward", Mathf.MoveTowards(animator.GetFloat("Forward"), 2f, step));
            animator.SetFloat("Right", Mathf.MoveTowards(animator.GetFloat("Right"), 0f, step));
            return;
        }

        if (!IsSidestepping)
        {
            base.UpdateAnimatorMovement();
            return;
        }

        animator.SetFloat("Forward", 0f);
        animator.SetFloat("Right", 0f);
    }

    /// <summary>追击时按当前跑步动画的起步进度加速，达到快跑姿势时使用完整奔跑速度。</summary>
    protected override float GetMoveMultiplier()
    {
        float multiplier = base.GetMoveMultiplier();
        if (movement.run && IsReadyForMove)
            return multiplier * Mathf.Clamp01(animator.GetFloat("Forward") * .5f);
        return multiplier;
    }

    /// <summary>侧闪时保留起步朝向，普通移动沿原规则转身。</summary>
    protected override void UpdateModelRotation()
    {
        if (!IsSidestepping) base.UpdateModelRotation();
    }

    /// <summary>地面可行动时提交一次右手攻击，并固定这次挥砍方向。</summary>
    public bool TryStartGreatswordAttack()
    {
        return StartAttack(0, false, attackMotionScale);
    }

    /// <summary>提交第一刀并在它的衔接点接第二刀。</summary>
    public bool TryStartGreatswordCombo(ActorManager comboTarget = null)
    {
        return StartAttack(0, true, attackMotionScale, comboTarget);
    }

    /// <summary>提交带较长前冲的奔袭斩。</summary>
    public bool TryStartGreatswordRush()
    {
        return StartAttack(-1, false, 0.45f);
    }

    /// <summary>检查出招许可，记录本次动作并固定朝向。</summary>
    private bool StartAttack(int slot, bool combo, float motionScale, ActorManager comboTarget = null)
    {
        if (!IsReadyForMove || IsEnraging || !CanAttackWithHand("R"))
            return false;

        CommitAttack(slot, combo, motionScale, comboTarget);
        return true;
    }

    /// <summary>按出招前的速度设置倍率，空中连续换招时不重复相乘。</summary>
    internal void SetAttackPlayback(float multiplier)
    {
        speedBeforeAttack ??= animator.speed;
        animator.speed = speedBeforeAttack.Value * multiplier;
    }

    /// <summary>还原原有招式时间轴上的秒数，让握剑、火迹和处决命中始终对齐同一个动作位置。</summary>
    internal float AttackAnimationSeconds(AnimatorStateInfo state) =>
        state.normalizedTime * state.length * animator.speed;

    /// <summary>将动画交回普通动作，恢复本次出招前的速度。</summary>
    internal void RestoreAttackPlayback()
    {
        if (speedBeforeAttack is not float previous) return;
        animator.speed = previous;
        speedBeforeAttack = null;
    }

    /// <summary>设置 Animator 请求，停止普通移动并记住动作参数。</summary>
    private void CommitAttack(int slot, bool combo, float motionScale, ActorManager comboTarget, bool useAttackSpeed = true)
    {
        SetAttackPlayback(useAttackSpeed ? AttackPlaybackSpeed : 1f);
        if (shoulderCarry != null) shoulderCarry.BeginAttack(slot, combo);
        this.comboTarget = comboTarget;
        comboWindupTarget = null;
        animator.SetBool("L1R0", false);
        animator.SetBool("ContinueGreatswordCombo", combo);
        animator.SetInteger("GreatswordMoveSlot", slot);
        animator.SetTrigger("GreatswordUseMove");
        activeMotionScale = motionScale;

        transform.rotation = PlayerModel.transform.rotation;
        StopOrdinaryMovement();
        movement.StopMovement();
        struckTargets.Clear();
        attackActive = true;
    }

    /// <summary>每刀前摇读取一次玩家的世界位置。隔墙时保持原有刀路。</summary>
    internal void AimComboStrike(AnimationEvent animationEvent)
    {
        if (!attackActive || !CanProcessActions() || !animationEvent.animatorStateInfo.IsTag("AttackTagR") ||
            comboTarget == null || !comboTarget.isActiveAndEnabled || comboTarget.actorController.IsDead)
            return;

        Vector3 targetPosition = comboTarget.transform.position;
        Vector3 toward = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        if (toward.sqrMagnitude < 0.0001f || !actorManager.battleManager.HasClearAttackPath(comboTarget.transform))
            return;

        comboWindupTarget = targetPosition;
        comboWindupStartFacing = PlayerModel.transform.rotation;
    }

    /// <summary>前摇向已锁定的地点平滑转身。每段地面最多转 55 度，空中最多转 40 度。</summary>
    private void UpdateComboAim()
    {
        if (comboWindupTarget is not Vector3 targetPosition || !attackActive || !CanProcessActions()) return;

        // 招式有水平位移。大剑兵移动后重新计算指向旧地点的方向，玩家此刻的位置不再参与。
        Vector3 toward = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        if (toward.sqrMagnitude < 0.0001f) return;

        float startYaw = comboWindupStartFacing.eulerAngles.y;
        float desiredYaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
        float limit = airborne ? 40f : 55f;
        float aimYaw = startYaw + Mathf.Clamp(Mathf.DeltaAngle(startYaw, desiredYaw), -limit, limit);
        // 直接推进水平角度，避免高帧率时四元数夹角舍入造成小幅来回抖动。
        float yaw = Mathf.MoveTowardsAngle(PlayerModel.transform.eulerAngles.y, aimYaw, 240f * Time.deltaTime * animator.speed);
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        transform.rotation = facing;
        PlayerModel.transform.rotation = facing;
    }

    /// <summary>伤害窗开启时固定本段朝向，并允许这一刀重新命中同一目标。</summary>
    internal bool CanOpenGreatswordWindow(AnimationEvent animationEvent)
    {
        if (!attackActive || !animationEvent.animatorStateInfo.IsTag("AttackTagR") || !CanProcessActions())
            return false;
        // 下劈二有两个候选开窗帧，每个阶段只接受其中一个。参数 3 用于同一刀继续开窗。
        if (animationEvent.intParameter == 1 && IsBuffed)
        {
            bladeFire?.BeginDiveTrail();
            return false;
        }
        if (animationEvent.intParameter == 2 && !IsBuffed) return false;

        // 同一刀继续有效时保留上次剑位和命中名单。关窗后重开时重新采样起点。
        if (animationEvent.intParameter == 3)
        {
            bladeSweep?.BeginWindow(continueOpen: true);
            return true;
        }

        if (IsBuffed) bladeFire?.BeginSwing(animator.GetInteger("GreatswordMoveSlot"), animationEvent.time);

        // 剑在下落时已开启。沿用落地事件点燃地火，同一次下劈继续使用原命中名单。
        if (bladeSweep != null && bladeSweep.Window.enabled &&
            (animationEvent.animatorStateInfo.IsName("Pack_Attack_Air_to_Floor_02_End") ||
             animationEvent.animatorStateInfo.IsName("Pack_Attack_Air_to_Floor_03_End"))) return true;

        // 每一刀独立开窗。打开后沿当前朝向挥完这一刀。
        comboWindupTarget = null;
        bool stomp = animationEvent.animatorStateInfo.IsName("Pack_Combo_Attack_04_All") &&
            animationEvent.time >= 1.9f && animationEvent.time < 2.12f;
        if (stomp && !CanAttackWithHand("R")) return false;
        bladeSweep?.BeginWindow(stomp: stomp);
        struckTargets.Clear();
        return true;
    }

    /// <summary>每次挥砍最多对同一个角色结算一次伤害或格挡。</summary>
    internal bool TryRegisterGreatswordHit(ActorManager target)
    {
        return attackActive && target != actorManager && CanProcessActions() && struckTargets.Add(target);
    }

    /// <summary>在手臂逆向运动学求解前调整四连斩一的砸地高度和奔袭斩二的刺击方向，收招时逐渐松开。</summary>
    internal void AlignAttackHand()
    {
        if (thrustBlade == null || !attackActive) return;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        float seconds = AttackAnimationSeconds(state);
        if (state.IsName("Pack_Combo_Attack_01_All"))
        {
            // 原片砸落后剑柄接近地面。K25 的手臂与原人物长度不同，由肘肩一起跟随握点。
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.75f, 2.81f, seconds)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.14f, 3.32f, seconds)));
            if (reach > 0f)
            {
                Vector3 palm = animator.GetIKPosition(AvatarIKGoal.RightHand);
                palm.y = transform.position.y + .245f;
                animator.SetIKPosition(AvatarIKGoal.RightHand, palm);
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, reach);
                // 手臂下探会带动手腕内折。落刃时保持剑尖朝前，让剑身平贴地面。
                float flat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.78f, 2.82f, seconds)) * reach;
                Vector3 bladeAxis = PlayerModel.transform.forward;
                Quaternion level = Quaternion.FromToRotation(-thrustBlade.up, bladeAxis);
                animator.SetIKRotation(AvatarIKGoal.RightHand, level * animator.GetIKRotation(AvatarIKGoal.RightHand));
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, flat);
            }
            return;
        }
        if (!state.IsName("Pack_Run_Attack_02")) return;
        // 命中后先沿原路抽回手臂。等手肘收回，再让剑尖跟随靠肩收势。
        float extend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .065f, seconds));
        float reachWeight = extend * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, .52f, seconds)));
        float aimWeight = extend * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.88f, 1.19f, seconds)));
        Vector3 forward = PlayerModel.transform.forward;
        // 手肘往后收时剑尖略微下沉，平顺接入原片的肩后剑位。
        float lowerTip = .14f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.70f, .88f, seconds));
        Quaternion turn = Quaternion.FromToRotation(-thrustBlade.up, forward - Vector3.up * lowerTip);
        var grip = AvatarIKGoal.RightHand;
        animator.SetIKRotation(grip, turn * animator.GetIKRotation(grip));
        animator.SetIKRotationWeight(grip, aimWeight);
        animator.SetIKPosition(grip, animator.GetIKPosition(grip) + forward * .10f);
        animator.SetIKPositionWeight(grip, reachWeight);
    }

    /// <summary>根运动桥接组件只为有效的地面攻击累计水平位移。</summary>
    public override void OnUpdateRootMotion(Vector3 rootMotion)
    {
        if (IsExecuting)
        {
            base.OnUpdateRootMotion(rootMotion);
            return;
        }

        // 中点跃劈整招只使用已经锁定的飞行位移，计时结束或接地后不再叠加动画滑步。
        if (UsesBladeMidpoint || !attackActive || !CanProcessActions() || !IsInAttackState()) return;
        Vector3 delta = rootMotion;
        delta.y = 0;
        pendingAttackMotion += delta * activeMotionScale;
    }

    /// <summary>把踏步位移转换成一次物理步的速度，由刚体碰撞阻挡贴墙移动。</summary>
    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (fastDive)
        {
            var pose = animator.GetCurrentAnimatorStateInfo(0);
            if (pose.shortNameHash == Animator.StringToHash("Pack_Attack_Air_to_Floor_02_End") && pose.normalizedTime >= .18f)
            {
                animator.SetFloat("SecondDiveSpeed", 1f);
                fastDive = false;
            }
        }
        if (IsSidestepping)
        {
            if (!CanProcessActions() || IsEnraging)
            {
                sidestepElapsed = sidestepDuration;
                return;
            }

            float next = Mathf.Min(sidestepElapsed + Time.fixedDeltaTime, sidestepDuration);
            float before = Mathf.SmoothStep(0f, 1f, (sidestepElapsed - sidestepMoveDelay) / sidestepMoveDuration);
            float after = Mathf.SmoothStep(0f, 1f, (next - sidestepMoveDelay) / sidestepMoveDuration);
            Vector3 sidestepVelocity = sidestepTravel * ((after - before) / Time.fixedDeltaTime);
            sidestepVelocity.y = body.linearVelocity.y;
            body.linearVelocity = sidestepVelocity;
            sidestepElapsed = next;
            return;
        }

        if (airborne && IsAdvancingInJump && CanProcessActions())
        {
            float next = Mathf.Min(jumpAdvanceElapsed + Time.fixedDeltaTime, jumpAdvanceDuration);
            float before = Mathf.SmoothStep(0f, 1f, jumpAdvanceElapsed / jumpAdvanceDuration);
            float after = Mathf.SmoothStep(0f, 1f, next / jumpAdvanceDuration);
            Vector3 jumpVelocity = jumpAdvance * ((after - before) / Time.fixedDeltaTime);
            // 竖直速度仍由原起跳动画控制。只提交本次物理步的水平位移，由刚体处理碰撞。
            jumpVelocity.y = body.linearVelocity.y;
            body.linearVelocity = jumpVelocity;
            jumpAdvanceElapsed = next;
            return;
        }

        if (diveElapsed < diveDuration)
        {
            float next = Mathf.Min(diveElapsed + Time.fixedDeltaTime * animator.speed, diveDuration);
            // 只执行本次物理步的位移。遇到墙时，由刚体阻挡，后续物理步不会补走被挡住的距离。
            Vector3 step = LeapingDiveOffset(next / diveDuration) - LeapingDiveOffset(diveElapsed / diveDuration);
            pendingAttackMotion = Vector3.zero;
            // 只在已经下降时接地终止，避免起跳初段传感器尚未离地就被提前取消。
            if (step.y <= 0f && animator.GetBool("IsGround"))
            {
                diveElapsed = diveDuration;
                body.linearVelocity = new Vector3(0f, Mathf.Min(0f, body.linearVelocity.y), 0f);
            }
            else
            {
                body.linearVelocity = step / Time.fixedDeltaTime;
                diveElapsed = next;
                return;
            }
        }

        // 近身碰撞可能消除动画入口设置的下降速度。尚未接地时，继续按当前片段的速度下降。
        Vector3 currentVelocity = body.linearVelocity;
        if (airborne && flightVerticalSpeed < 0f && currentVelocity.y > flightVerticalSpeed &&
            !animator.GetBool("IsGround"))
        {
            currentVelocity.y = flightVerticalSpeed;
            body.linearVelocity = currentVelocity;
        }

        Vector3 delta = pendingAttackMotion;
        pendingAttackMotion = Vector3.zero;
        if (!attackActive || !CanProcessActions()) return;
        Vector3 velocity = delta / Time.fixedDeltaTime;
        velocity.y = body.linearVelocity.y;
        if (airDashApproach is Vector3 approach && airborne && flightVerticalSpeed == 0f)
        {
            Vector3 remaining = approach - body.position;
            bool nearTarget = remaining.x * remaining.x + remaining.z * remaining.z <= 2.7f * 2.7f;
            velocity.y = nearTarget ? Mathf.Clamp(remaining.y / Time.fixedDeltaTime, -2.5f * animator.speed, 0f) : 0f;
        }
        body.linearVelocity = velocity;
    }

    /// <summary>处决结束立即同步求值Ground状态前，先还原临时手腕与起身骨骼混合并恢复动画基础播放倍速。</summary>
    internal void PrepareExecutionGroundRecovery()
    {
        RestoreAttackPlayback();
        animator.speed = 1f;
        shoulderCarry?.RestoreBeforeImmediateEvaluate();
    }

    /// <summary>回到地面状态时关闭伤害、清除剩余位移，并允许下一次攻击。</summary>
    public void OnGreatswordGroundEnter()
    {
        // 受击 Dash 会让基础层提前回到 Ground，不能在这次回调中取消覆盖层和横向位移。
        if (!IsSidestepping) CancelAttack();
    }

    /// <summary>格挡、弹反破韧或死亡先取消已提交的攻击；首领免疫普通受击小硬直，死亡时让剑火平滑褪尽而非骤然熄灭。</summary>
    public override void IssueTrigger(string triggerName)
    {
        // 首领普通受击只扣血和累积削韧，不播放普通受击小硬直，也不打断当前招式。
        if (triggerName == "OnHit") return;
        // 半血强化期间仍扣血，普通受击和弹反硬直不会延误这次强化。
        if (IsEnraging && triggerName is "Block" or "Stunned") return;
        if (triggerName == "Stunned" && (CheckState("Stunned") || CheckState("StunnedIdle") || CheckState("StunnedRecover"))) return;
        if (triggerName == "Stunned") stunRequestedFrame = Time.frameCount;
        if (triggerName is "Stunned" or "Die")
        {
            PoiseDamage = 0f;
            lastPoiseHitTime = float.NegativeInfinity;
        }
        if (triggerName == "Die") bladeFire?.FadeOut();
        if (triggerName == "Block" || triggerName == "Stunned" || triggerName == "Die")
            CancelAttack();
        base.IssueTrigger(triggerName);
    }

    /// <summary>Timeline 锁定时关闭旧攻击。强化尚未完成时熄灭剑火并重新排队。</summary>
    public override void IssueBool(string boolName, bool value)
    {
        if (boolName == "Lock" && value)
        {
            if (enrageStage is EnrageStage.Casting or EnrageStage.Finishing)
            {
                enrageStage = EnrageStage.Pending;
                bladeFire?.Extinguish();
            }

            CancelAttack();
        }
        base.IssueBool(boolName, value);
    }

    /// <summary>启用时登记实体身体碰撞体，已经完成强化时恢复剑上的薄火。</summary>
    private void OnEnable()
    {
        EnemyBodyContact.Register(GetComponent<CapsuleCollider>(), isPlayer: false);
        if (IsBuffed) bladeFire?.Ignite(actorManager.weaponManager.WeaponHandleRight, alreadyLit: true);
    }

    /// <summary>停用控制器时撤销身体碰撞登记，熄灭剑火，关闭攻击并停止普通运动。</summary>
    private void OnDisable()
    {
        PoiseDamage = 0f;
        lastPoiseHitTime = float.NegativeInfinity;
        stunRequestedFrame = -1;
        EnemyBodyContact.Unregister(GetComponent<CapsuleCollider>());
        bladeFire?.Extinguish();
        if (enrageStage is EnrageStage.Casting or EnrageStage.Finishing)
            enrageStage = EnrageStage.Pending;

        CancelAttack();
    }

    /// <summary>清理尚未播放的触发器、武器碰撞、普通速度及攻击位移；若半血强化尚未到达点火事件就被取消则退回Pending重试。</summary>
    private void CancelAttack(bool stopFlight = true)
    {
        if (enrageStage == EnrageStage.Casting)
        {
            enrageStage = EnrageStage.Pending;
            bladeFire?.Extinguish();
        }
        if (attackActive) RestoreAttackPlayback();
        attackActive = false;
        if (fastDive) animator.SetFloat("SecondDiveSpeed", 1f);
        fastDive = false;
        UsesBladeMidpoint = false;
        comboTarget = null;
        comboWindupTarget = null;
        sidestepElapsed = sidestepDuration;
        ClearDashAnimation();
        bladeFire?.SetDiving(false);
        diveElapsed = float.PositiveInfinity;
        diveTargetOnEnter = null;
        airDashApproach = null;
        if (stopFlight)
        {
            airborne = false;
            jumpRequested = false;
            landingRequested = false;
            StartedWithLaunchSlash = false;
            UsedAirUppercut = false;
            autoLand = false;
            previewAirAction = false;
            PlannedAirMove = null;
            plannedAirTarget = null;
            plannedComboTarget = null;
            jumpAdvance = Vector3.zero;
            autoLandAt = float.PositiveInfinity;
            body.useGravity = true;
        }
        pendingAttackMotion = Vector3.zero;
        movement.StopMovement();
        StopOrdinaryMovement();
        ClearAttackMotion();

        animator.ResetTrigger("GreatswordUseMove");
        animator.ResetTrigger("GreatswordJump");
        animator.ResetTrigger("GreatswordLand");
        animator.SetBool("ContinueGreatswordCombo", false);
        actorManager.weaponManager.WeaponDisable();
    }
}
