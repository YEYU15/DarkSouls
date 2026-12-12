using System.Collections.Generic;
using BehaviorDesigner.Runtime;
using UnityEngine;
using UnityEngine.AI;

/// <summary>为大剑兵行为树采样战况，并通过动作控制器执行行为树选出的请求。</summary>
[RequireComponent(typeof(GreatswordEnemyController), typeof(BehaviorTree))]
public sealed class GreatswordCombatBrain : MonoBehaviour
{
    /// <summary>当前验收场景交给大剑兵追踪的玩家。</summary>
    [SerializeField] private ActorManager target;

    /// <summary>首次开战所需的水平感知距离（米）；0表示不限制距离直接接战，大于0时等玩家走入该距离后才激活持续追击。</summary>
    [SerializeField, Min(0f)] private float engageDistance;

    /// <summary>玩家进入engageDistance后记为true；一旦接战便持续追击，不在同一场战斗中因拉开距离而停止行动。</summary>
    private bool hasEngaged;

    /// <summary>两次采样之间，双方水平距离和玩家自身向外拉开的距离都至少增加这么多米，才记作一次后撤。</summary>
    [SerializeField, Min(0.001f)] private float retreatStep = 0.08f;

    /// <summary>自动攻击回到稳定地面后留给玩家的反打时间，单位为秒。</summary>
    [SerializeField, Min(0f)] private float recoverySeconds = 0.4f;

    /// <summary>半血强化完整结束后，地面收招停顿的秒数。</summary>
    private const float EnragedRecoverySeconds = 0f;

    /// <summary>已接受自动攻击，等待整个招式或空中连段回到地面。</summary>
    private bool awaitingGroundRecovery;

    /// <summary>地面反打时间结束的游戏时刻。</summary>
    private float recoveryEndsAt;

    /// <summary>正在等待收势结束，或仍在本次攻击结束后的反打时间内。</summary>
    private bool IsGroundRecovering => awaitingGroundRecovery || Time.time < recoveryEndsAt;

    /// <summary>满足起跳条件时，每次进攻机会优先尝试空中攻击的概率。</summary>
    [SerializeField, Range(0f, 1f)] private float airAttackChance = 0.30f;

    /// <summary>同一次进攻机会的空中选择。地面或空中招式成功提交后，下次进攻机会才重新抽签。</summary>
    private bool? preferAirAttack;

    /// <summary>大剑兵已经开始追赶跳攻范围外的目标，等待到达合适距离后起跳。</summary>
    private bool chasingForJump;

    /// <summary>面对地面目标时，优先尝试复杂空中招式。一次复杂招式结束后，优先使用下劈。</summary>
    private bool preferAirFollowup = true;

    /// <summary>大剑兵原地转向时一秒最多转过的角度。</summary>
    [SerializeField, Min(1f)] private float turnSpeed = 540f;

    /// <summary>单刀和地面上挑共用的冷却时间，从控制器接受其中一招时开始计时，单位为秒。</summary>
    [SerializeField, Min(0)] private float singleSlashCooldown = 1.1f;

    /// <summary>两段连斩提交成功后，下一次可选连斩前的游戏时间间隔，单位为秒。</summary>
    [SerializeField, Min(0)] private float twoHitComboCooldown = 2.8f;

    /// <summary>两种奔袭斩共用的冷却时间，从控制器接受其中一招时开始计时，单位为秒。</summary>
    [SerializeField, Min(0)] private float rushSlashCooldown = 4.5f;

    /// <summary>玩家命中且未破韧时抽中侧闪的概率。地面路线可走时立即闪身。</summary>
    [SerializeField, Range(0f, 1f)] private float strafeChance = 0.30f;

    /// <summary>每次侧闪抽签或成功起步后，距离下一次抽签的最短间隔，单位为秒。</summary>
    private const float HitDashCooldownSeconds = 5f;

    /// <summary>下次允许在受到玩家伤害时进行侧闪抽签的游戏时间。</summary>
    private float nextStrafeRoll;

    /// <summary>最近一次抽中侧闪的受击时间。没有待执行的侧闪时为负无穷。</summary>
    private float hitDashRolledAt = float.NegativeInfinity;

    /// <summary>恢复行动后，侧闪请求的到期时刻。等待受击结束期间为正无穷，不消耗执行时间。</summary>
    private float hitDashExpiresAt = float.PositiveInfinity;

    /// <summary>沿当前位置观察目标时，横移所在的一侧。负数表示左侧，正数表示右侧。</summary>
    private int strafeSide;

    /// <summary>下次允许使用地面长招的游戏时间。</summary>
    private float longMeleeReadyAt;

    /// <summary>大剑兵接受挑斩起跳或战斗起跳请求后共用的冷却，单位为秒。</summary>
    private const float JumpCooldownSeconds = 10f;

    /// <summary>下次允许挑斩起跳或战斗起跳的游戏时间。</summary>
    private float jumpReadyAt;

    /// <summary>复用的导航路径，供本轮调整站位、靠近或返回查询使用。</summary>
    private NavMeshPath path;

    /// <summary>负责移动、出招和中断的大剑兵动作控制器。</summary>
    private GreatswordEnemyController controller;

    /// <summary>启用时执行行为树的 Behavior Designer 组件。</summary>
    private BehaviorTree tree;

    /// <summary>上一轮有效目标的水平距离。负数表示下一轮还不能比较距离。</summary>
    private float previousDistance = -1f;

    /// <summary>上一轮玩家的世界坐标，用于区分玩家后退与大剑兵自身移动。</summary>
    private Vector3 previousTargetPosition;

    /// <summary>行为树选中了原地转向，等待角色逐帧转到本轮目标方向。</summary>
    private bool turningOnGround;

    /// <summary>连续采样到玩家主动拉开距离的次数。任一轮不满足后撤条件时清零。</summary>
    private int retreatSamples;

    /// <summary>上一轮是否按进入和退出距离判定为近身。</summary>
    private bool wasInMeleeRange;

    /// <summary>动作控制器最后一次接受的招式标识符。</summary>
    private string lastMove;

    /// <summary>各招最后一次被接受的先后顺序，供候选池优先挑久未使用的招式。</summary>
    private readonly Dictionary<string, int> moveOrder = new();

    /// <summary>本组件累计记录的自动招式数。每次接受招式时用这个计数标记使用顺序。</summary>
    private int acceptedMoves;

    /// <summary>玩家本次持续满足地面长招站位的开始时刻，未满足时为负数。</summary>
    private float longMeleeOpeningSince = -1f;

    /// <summary>单刀和地面上挑共用的冷却结束时刻。</summary>
    private float singleReadyAt;

    /// <summary>两段连斩下一次可选的游戏时间。</summary>
    private float comboReadyAt;

    /// <summary>两种奔袭斩共用的冷却结束时刻。</summary>
    private float rushReadyAt;

    /// <summary>本轮指向玩家的水平向量，用于转向及提交攻击时锁定朝向。</summary>
    private Vector3 towardTarget;

    /// <summary>本轮可沿导航安全前往的调整方向。没有可达站位时为零。</summary>
    private Vector3 repositionDirection;

    /// <summary>行为树各条件节点共用的本轮战况。</summary>
    public GreatswordDecisionTree.CombatFacts Facts { get; private set; }

    /// <summary>本轮行为树选中的行动说明，供验收面板显示。控制器拒绝攻击、起跳或落地时会追加提示。</summary>
    public string LastIntent { get; private set; }

    /// <summary>面板用于显示距离下一次允许自动起跳还剩多少游戏秒。</summary>
    internal float JumpCooldownRemaining => Mathf.Max(0f, jumpReadyAt - Time.time);

    /// <summary>完成远追击验收摆位时清除冷却，允许从 8 米重复检验完整起跳流程。</summary>
    internal void ResetJumpCooldownForPreview() => jumpReadyAt = 0f;

    /// <summary>验收场景当前是否由行为树自动控制大剑兵。</summary>
    public bool IsAutomatic => enabled && tree.enabled;

    /// <summary>首领是否已进入正式战斗：配置感知距离时由玩家走入范围触发，未配置时存在有效目标即视为已开战。</summary>
    public bool IsEngaged => engageDistance > 0f ? hasEngaged : Facts.HasValidTarget;

    /// <summary>初始化动作和行为树组件，并创建可反复使用的导航路径。</summary>
    private void Awake()
    {
        controller = GetComponent<GreatswordEnemyController>();
        tree = GetComponent<BehaviorTree>();
        path = new NavMeshPath();
    }

    /// <summary>每帧检查地面动作许可，推进原地转向，并在回到稳定地面时开始计算收招停顿。</summary>
    private void Update()
    {
        // 攻击、起跳或受击期间停止之前的自动移动和转向，后续动作由状态机继续执行。
        if (!controller.IsReadyForMove || controller.IsEnraging)
        {
            strafeSide = 0;
            turningOnGround = false;
            controller.SetMovement(Vector3.zero);
            return;
        }
        // 攻击请求被接受时只登记待收招。等动作控制器允许地面行动且 Animator 结束过渡，再给玩家留下反打时间。
        if (awaitingGroundRecovery && !controller.animator.IsInTransition(0))
        {
            awaitingGroundRecovery = false;
            recoveryEndsAt = Time.time + (controller.IsBuffed ? EnragedRecoverySeconds : recoverySeconds);
        }

        if (turningOnGround) FaceTarget(turnSpeed * Time.deltaTime);
    }

    /// <summary>停用行为树时清除旧移动输入和距离采样，保留已经提交的攻击和冷却。</summary>
    private void OnDisable()
    {
        // 切回手动控制时停止自动移动。下次启用时从第一笔距离开始采样。
        tree.enabled = false;
        controller.SetMovement(Vector3.zero);
        hitDashRolledAt = float.NegativeInfinity;
        strafeSide = 0;
        turningOnGround = false;
        previousDistance = -1f;
        retreatSamples = 0;
        wasInMeleeRange = false;
        longMeleeOpeningSince = -1f;
        preferAirAttack = null;
        chasingForJump = false;
    }

    /// <summary>验收时切换行为树与手动控制。切换为手动后，已开始的招式仍由状态机完成。</summary>
    public void SetAutomatic(bool automatic)
    {
        enabled = automatic;
        tree.enabled = automatic;
    }

    /// <summary>ReadGreatswordCombat 在行为树每轮开始时调用本方法，更新动作许可、目标站位、冷却和抽签结果，供各条件节点共用。</summary>
    public void ReadCombatFacts()
    {
        // 先确认大剑兵能否选择新动作，以及玩家引用是否有效且仍存活。
        var facts = new GreatswordDecisionTree.CombatFacts
        {
            CanChooseAction = controller.IsReadyForMove && !controller.IsEnraging,
            CanChooseAirAction = controller.CanChooseAirAction,
            HasValidTarget = target != null && target.isActiveAndEnabled &&
                !target.actorController.IsDead && target.stateManager.HP > 0f
        };

        bool targetInAir = false;
        if (facts.HasValidTarget)
        {
            targetInAir = !target.actorController.animator.GetBool("IsGround");
            Vector3 position = target.transform.position;
            // 地面和空中选招都读水平距离、竖直高度差及模型朝向。
            Vector3 delta = position - transform.position;
            towardTarget = new Vector3(delta.x, 0f, delta.z);
            facts.HorizontalDistance = towardTarget.magnitude;
            // 进入近距离时结束远追击，避免把上一次追击的起跳机会带进贴身交战。
            if (facts.HorizontalDistance <= GreatswordDecisionTree.StationaryJumpAttackDistance)
                chasingForJump = false;

            facts.HeightDifference = delta.y;
            facts.FacingAngle = Vector3.Angle(controller.PlayerModel.transform.forward, towardTarget);
            if (engageDistance > 0f && !hasEngaged)
            {
                if (facts.HorizontalDistance <= engageDistance) hasEngaged = true;
                else facts.HasValidTarget = false;
            }
        }

        // 回到地面后先留出反打时间，行为树随后才能选择新行动。
        bool recovering = facts.CanChooseAction && facts.HasValidTarget && IsGroundRecovering;
        if (recovering) facts.CanChooseAction = false;

        // 请求在硬直和收招停顿中保留。能够重新行动后，才开始留出转向及选择安全侧面的时间。
        if (!float.IsNegativeInfinity(hitDashRolledAt))
        {
            if (!facts.HasValidTarget || controller.IsEnraging || strafeChance <= 0f)
                hitDashRolledAt = float.NegativeInfinity;
            else
            {
                if (facts.CanChooseAction && Time.time - hitDashRolledAt >= .15f)
                    hitDashExpiresAt = Mathf.Min(hitDashExpiresAt, Time.time + 1.2f);
                if (Time.time > hitDashExpiresAt)
                    hitDashRolledAt = float.NegativeInfinity;
            }
        }

        // 每轮先清空调整方向，避免这次寻路失败后继续使用上一轮的结果。
        repositionDirection = Vector3.zero;
        bool inLongMeleePosition = false;
        if (facts.HasValidTarget)
        {
            // 用大剑兵的同一个当前位置比较玩家移动前后的距离，排除大剑兵横移或后退造成的假后撤。
            Vector3 previousOffset = previousTargetPosition - transform.position;
            previousOffset.y = 0f;
            retreatSamples = GreatswordDecisionTree.IsRetreatSample(previousDistance, facts.HorizontalDistance,
                previousOffset.magnitude, retreatStep)
                ? retreatSamples + 1 : 0;
            previousDistance = facts.HorizontalDistance;
            previousTargetPosition = target.transform.position;
            facts.ConsecutiveRetreatSamples = retreatSamples;
            // 先把上一轮的近战状态交给本轮分支，再用进入和退出距离更新下一轮的记录。
            facts.WasInMeleeRange = wasInMeleeRange;
            wasInMeleeRange = GreatswordDecisionTree.IsInMeleeRange(facts.HorizontalDistance, wasInMeleeRange);

            // 收招期间继续观察近身站位。短暂跳起时仍计作贴在正面，真正出长招时再检查高度。
            bool inFrontMeleeRange = facts.HorizontalDistance <= 1.5f &&
                !GreatswordDecisionTree.NeedsToFaceTarget(facts);
            if (facts.CanChooseAction || facts.CanChooseAirAction || inFrontMeleeRange)
                facts.HasClearAttackPath = controller.Actor.battleManager.HasClearAttackPath(target.transform);
            inLongMeleePosition = inFrontMeleeRange && facts.HasClearAttackPath;

            if (facts.CanChooseAction)
            {
                Vector3 position = target.transform.position;

                // 身体连线检查物理遮挡（射线判断两人之间有没有墙）。
                // 导航直线把双方投到导航网格上，再检查中间有无导航阻挡；放宽起点采样半径以兼容教堂长椅边缘或起身退步后的站位。
                facts.HasDirectNavigationPath = NavMesh.SamplePosition(transform.position, out var start, 2.6f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(position, out var end, 2.0f, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas);

                // 路线受阻才重新找站位。目标短暂离地时仍可以沿地面追踪。
                if (GreatswordDecisionTree.IsAttackPathBlocked(facts))
                {
                    // 在目标位置附近寻找可达导航点；若矮长椅挡住射线但导航网格直接连通而无多余拐点，也允许沿导航或侧向绕出，避免永久停在Wait。
                    repositionDirection = FindDirection(position, 2.0f, !facts.HasClearAttackPath);
                    if (repositionDirection == Vector3.zero)
                        repositionDirection = FindDirection(position, 2.6f, requireDetour: false, allowPartialPath: true);
                    if (repositionDirection == Vector3.zero && towardTarget.sqrMagnitude > 0.01f)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, towardTarget.normalized);
                        Vector3 probeLeft = transform.position + side * 1.4f;
                        repositionDirection = NavMesh.SamplePosition(probeLeft, out _, 0.8f, NavMesh.AllAreas)
                            ? (side + towardTarget.normalized * 0.45f).normalized
                            : (-side + towardTarget.normalized * 0.45f).normalized;
                    }

                    // 找到非零方向才算有更好的位置。
                    facts.CanReachBetterPosition = repositionDirection != Vector3.zero;
                }
            }
        }
        else
        {
            // 目标失效后清空距离、抽签和追击记录。重新接战时使用新样本。
            hitDashRolledAt = float.NegativeInfinity;
            preferAirAttack = null;
            chasingForJump = false;
            previousDistance = -1f;
            retreatSamples = 0;
            wasInMeleeRange = false;
        }

        // 把上一次成功提交的招式和本轮冷却结果一起交给各条件节点。
        facts.LastAcceptedMoveId = lastMove;
        facts.SingleSlashReady = Time.time >= singleReadyAt;
        facts.TwoHitComboReady = Time.time >= comboReadyAt;
        facts.RushSlashReady = Time.time >= rushReadyAt;
        if (facts.CanChooseAirAction)
        {
            facts.HasPlannedAirMove = controller.PlannedAirMove != null;
            bool launchedWithSlash = controller.StartedWithLaunchSlash;
            // 远距离起跳和已经出手的上挑使用预选攻击。其余起跳可按当前站位选择空中后续。
            facts.AirFollowupOpportunity = !controller.HasCommittedAirApproach && !controller.UsedAirUppercut &&
                (targetInAir || preferAirFollowup);
            bool canUseUppercut = facts.AirFollowupOpportunity && (targetInAir || launchedWithSlash);
            facts.AirUppercutOpportunity = canUseUppercut &&
                ((targetInAir && launchedWithSlash) || Random.value < 0.35f);
        }
        // 横移、跟踪和强化可以继续使用水平站位。武器的命中高度由各攻击条件检查。
        bool hasGroundOpening = facts.CanChooseAction && facts.HasValidTarget &&
            !GreatswordDecisionTree.IsAttackPathBlocked(facts) &&
            !GreatswordDecisionTree.NeedsToFaceTarget(facts);
        // 记录玩家第一次在正面近身且未被挡住的时间。玩家绕开、拉远或被挡住后，下次要重新计时。
        if (!inLongMeleePosition)
            longMeleeOpeningSince = -1f;
        else if (longMeleeOpeningSince < 0f)
            longMeleeOpeningSince = Time.time;

        if (hasGroundOpening)
        {
            // 侧闪分支只读取已抽中的受击请求，确认玩家还在附近且侧面能走。
            facts.StrafeOpportunity = ReadStrafeOpportunity(facts.HorizontalDistance);
            // 2.60 米内且上一招没有用奔袭二时，按 50% 抽取奔袭二的机会。是否可以奔袭仍由条件节点检查。
            facts.RushVariantOpportunity = facts.HorizontalDistance <= 2.6f &&
                lastMove != GreatswordDecisionTree.RushSlashTwo && Random.value < 0.5f;
            // 1.30 米内且上一招没有用地面上挑时，按 35% 抽取地面上挑的机会。它与单刀共用冷却。
            facts.UppercutOpportunity = facts.HorizontalDistance <= 1.3f &&
                lastMove != GreatswordDecisionTree.GroundUppercut && Random.value < 0.35f;
            // 玩家持续在正面近身至少 0.55 秒，且地面长招冷却结束，才允许尝试四连斩或旋风斩。
            facts.LongMeleeOpportunity = inLongMeleePosition && !GreatswordDecisionTree.IsTargetTooHighOrLow(facts) &&
                GreatswordDecisionTree.HasLongMeleeOpening(Time.time - longMeleeOpeningSince, Time.time >= longMeleeReadyAt);
            // 追进射程后优先完成跳攻。普通交战继续按每次进攻机会抽签，0 表示停用自动空中攻击。
            if (airAttackChance > 0f && Time.time >= jumpReadyAt &&
                facts.HorizontalDistance <= GreatswordDecisionTree.MaxJumpAttackDistance &&
                !GreatswordDecisionTree.IsTargetTooHighOrLow(facts) && !targetInAir)
            {
                if (chasingForJump)
                    facts.JumpOpportunity = true;
                else
                {
                    preferAirAttack ??= airAttackChance >= 1f || Random.value < airAttackChance;
                    facts.JumpOpportunity = preferAirAttack.Value;
                }

            }
        }
        // GreatswordCondition 读取发布后的战况。同一轮检查多个分支时共用这一轮的抽签结果。
        Facts = facts;
    }

    /// <summary>行动节点配置了多个招式时，从随机位置开始检查候选，优先选择未用过或最久没有使用的招式。</summary>
    public string PickMove(string[] options)
    {
        return PickMoveFrom(options, moveOrder, Random.Range(0, options.Length));
    }

    /// <summary>从传入的起点循环检查候选，返回使用顺序最早的一招。记录相同时保留先遇到的候选。</summary>
    public static string PickMoveFrom(string[] options, Dictionary<string, int> history, int start)
    {
        string selected = options[start];
        int oldest = int.MaxValue;
        for (int i = 0; i < options.Length; i++)
        {
            string option = options[(start + i) % options.Length];
            // 没有使用记录时，order 为 0，优先于已登记的使用顺序。相同顺序保留第一个候选。
            history.TryGetValue(option, out int order);
            if (order >= oldest) continue;
            selected = option;
            oldest = order;
        }
        return selected;
    }

    /// <summary>玩家普通命中且未破韧时抽取侧闪。站地且侧面可走时立即 Dash，其余请求留给恢复后的行为树。</summary>
    internal void OnPlayerHit(ActorManager attacker)
    {
        if (!IsAutomatic || attacker != target || !attacker.CompareTag("Player") || controller.IsEnraging ||
            strafeChance <= 0f) return;

        // 连续受击只保留已经抽中的请求，不重新抽签。抽中后立即检查能否侧闪。
        bool pending = !float.IsNegativeInfinity(hitDashRolledAt) && Time.time <= hitDashExpiresAt;
        if (!pending && Time.time < nextStrafeRoll) return;
        if (!pending) nextStrafeRoll = Time.time + HitDashCooldownSeconds;
        if (pending || strafeChance >= 1f || Random.value < strafeChance)
        {
            hitDashRolledAt = Time.time;
            hitDashExpiresAt = float.PositiveInfinity;
            // 正在挥刀出招时保持首领霸体不中断当前招式，将已抽中的侧闪留给收招后的行为树执行；仅在满概率强制测试时允许当场中断。
            if (strafeChance < 1f && controller.IsInAttackState()) return;
            // 伤害回调不等待行为树的下一轮，使用此刻的目标位置检查真实闪身路线。
            towardTarget = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
            if (ReadStrafeOpportunity(towardTarget.magnitude))
            {
                FaceTarget();
                if (controller.TryStartDash(strafeSide, interruptHit: true))
                {
                    hitDashRolledAt = float.NegativeInfinity;
                    nextStrafeRoll = Time.time + HitDashCooldownSeconds;
                    awaitingGroundRecovery = false;
                    recoveryEndsAt = 0f;
                    turningOnGround = false;
                    LastIntent = strafeSide < 0 ? "受击立即向左闪身" : "受击立即向右闪身";
                }
            }
        }
    }

    /// <summary>检查是否抽中过侧闪，并按当前距离选择第一条通畅路线。</summary>
    private bool ReadStrafeOpportunity(float distance)
    {
        strafeSide = 0;
        if (float.IsNegativeInfinity(hitDashRolledAt) || distance < 0.65f || distance > 1.9f) return false;

        // 随机决定先检查哪一侧。如果这一侧走不了，就检查另一侧。
        int firstSide = Random.value < 0.5f ? -1 : 1;
        if (CanStrafeTo(firstSide)) strafeSide = firstSide;
        else if (CanStrafeTo(-firstSide)) strafeSide = -firstSide;
        return strafeSide != 0;
    }

    /// <summary>
    /// 检查指定一侧是否有可用的横移空间。起终点都要在导航网格上，两点之间也必须通畅。
    /// 按侧闪的实际距离检查落点，并额外预留 0.15 米以避开墙边和场地边缘。
    /// </summary>
    /// <param name="side">横移方向，-1 / +1 分别表示目标方向的左/右侧（由与 up 的叉积决定）。</param>
    /// <returns>true 表示该侧可行。</returns>
    private bool CanStrafeTo(int side)
    {
        Vector3 direction = Vector3.Cross(Vector3.up, towardTarget).normalized * side;
        Vector3 end = transform.position + direction * (GreatswordEnemyController.SidestepDistance + 0.15f);
        return NavMesh.SamplePosition(transform.position, out var start, 0.35f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(end, out var edge, 0.2f, NavMesh.AllAreas) &&
            !NavMesh.Raycast(start.position, edge.position, out _, NavMesh.AllAreas);
    }

    /// <summary>接收 ApplyGreatswordIntent 选出的行动并交给动作控制器。攻击和起跳请求被接受后才记录冷却。</summary>
    public void ApplyIntent(GreatswordDecisionTree.Action action, string reason, string moveId)
    {
        // reason 来自行动节点的显示名，验收面板用它显示本轮选中的分支。
        LastIntent = reason;
        // 原地转向和横移可以持续多帧。行为树切换到别的行动时，清除不再使用的标记。
        turningOnGround = action == GreatswordDecisionTree.Action.FaceTarget;
        if (action != GreatswordDecisionTree.Action.Strafe) strafeSide = 0;
        switch (action)
        {
            case GreatswordDecisionTree.Action.Strafe:
                // 控制器接受侧闪后才消耗请求，避免本轮被拒绝时丢掉已经抽中的机会。
                LastIntent = strafeSide < 0 ? "受击后向左闪身" : "受击后向右闪身";
                FaceTarget();
                if (controller.TryStartDash(strafeSide))
                {
                    hitDashRolledAt = float.NegativeInfinity;
                    nextStrafeRoll = Time.time + HitDashCooldownSeconds;
                }
                else
                    LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;
            case GreatswordDecisionTree.Action.Jump:
                FaceTarget();
                string[] options = Facts.HorizontalDistance > GreatswordDecisionTree.StationaryJumpAttackDistance
                    ? GreatswordDecisionTree.LongJumpAttacks
                    : GreatswordDecisionTree.LeapingDiveMoves;
                if (controller.TryStartPlannedJump(PickMove(options), false, target.transform.position, target))
                {
                    // 起跳时已选好一招。落地后给玩家留出反打时间，再开启下一次进攻机会。
                    if (chasingForJump) LastIntent = "追入距离后起跳";
                    chasingForJump = false;
                    jumpReadyAt = Time.time + JumpCooldownSeconds;
                    awaitingGroundRecovery = true;
                    preferAirAttack = null;
                }
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;
            case GreatswordDecisionTree.Action.Land:
                // 目标失效或本次没有可执行的空中攻击时，退出空中等待并落地。
                if (!controller.TryLand()) LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;
            case GreatswordDecisionTree.Action.Reposition:
                // 沿采样时找到的路线跑向可攻击的站位。
                controller.SetMovement(repositionDirection, run: true);
                break;
            case GreatswordDecisionTree.Action.Approach:
                // 从跳攻范围外开始追赶后，保留这次跳攻机会。继续使用导航路径的下一拐点；若紧贴碎木椅边缘暂时无完整路径但视线无遮挡，则直接朝目标追近。
                Vector3 direction = FindDirection(target.transform.position, 2.0f);
                if (direction == Vector3.zero && Facts.HasClearAttackPath && towardTarget.sqrMagnitude > 0.01f)
                    direction = towardTarget.normalized;
                if (direction != Vector3.zero && Facts.HorizontalDistance > GreatswordDecisionTree.MaxJumpAttackDistance)
                    chasingForJump = true;

                controller.SetMovement(direction, run: true);
                break;
            case GreatswordDecisionTree.Action.AttackPlannedAirMove:
                // 预选攻击使用起跳时锁定的位置。玩家可以绕背、侧移或拉远躲开。
                if (controller.UsedAirUppercut) LastIntent = "出招：空中上挑接下劈";
                else if (controller.HasCommittedAirApproach) LastIntent = "出招：远距离预选空中攻击";
                string planned = controller.PlannedAirMove;
                if (planned != null && controller.TryStartMove(planned, comboTarget: target)) RecordMove(planned, true);
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;
            case GreatswordDecisionTree.Action.FaceTarget:
                // 先停步，由 Update 逐帧转向。下一轮按实际朝向判断出招许可。
                controller.SetMovement(Vector3.zero);
                break;
            case GreatswordDecisionTree.Action.Attack:
                // 先停止普通移动并面向目标，再用行动节点配置的招式标识符请求出招。
                controller.SetMovement(Vector3.zero);
                FaceTarget();
                bool started = moveId == GreatswordDecisionTree.LaunchSlash
                    ? controller.TryStartPlannedJump(PickMove(GreatswordDecisionTree.LeapingDiveMoves), true,
                        target.transform.position, target)
                    : controller.TryStartMove(moveId, airTargetPosition:
                        moveId == GreatswordDecisionTree.AirUppercut ? target.transform.position : null, comboTarget: target);
                if (started)
                {
                    // 控制器接受请求后才记录上一招，并更新对应招式下次可选的时间。
                    RecordMove(moveId, Facts.CanChooseAirAction);
                }
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;
            default:
                // 等待分支会清除上一轮留下的移动请求。
                if (controller.IsEnraging)
                    LastIntent = "半血强化";
                else if (controller.IsSidestepping)
                    LastIntent = "侧闪中";
                else if (controller.IsReadyForMove && Facts.HasValidTarget && IsGroundRecovering)
                    LastIntent = "收招停顿";
                controller.SetMovement(Vector3.zero);
                break;
        }
    }

    /// <summary>登记动作控制器已接受的招式，更新使用顺序和共用冷却。地面出招后结束本次抽签。</summary>
    private void RecordMove(string moveId, bool startedInAir)
    {
        // 每次成功提交后更新使用顺序，下一轮选候选时就能优先尝试更久没有用过的招式。
        lastMove = moveId;
        moveOrder[moveId] = ++acceptedMoves;
        // 由 Update 在回到稳定地面后开始计算收招停顿。空中连段期间仍然可以按状态机许可选择后续。
        awaitingGroundRecovery = true;
        if (!startedInAir)
        {
            preferAirAttack = null;
            chasingForJump = false;
        }
        // 空中终结招才决定下次轮到哪一组。上挑还会返回空中等待。
        else if (moveId != GreatswordDecisionTree.AirUppercut)
            preferAirFollowup = GreatswordDecisionTree.IsLeapingDive(moveId);
        switch (moveId)
        {
            case GreatswordDecisionTree.SingleSlash:
            case GreatswordDecisionTree.GroundUppercut:
                singleReadyAt = Time.time + singleSlashCooldown;
                break;
            case GreatswordDecisionTree.TwoHitCombo:
                comboReadyAt = Time.time + twoHitComboCooldown;
                break;
            case GreatswordDecisionTree.RushSlash:
            case GreatswordDecisionTree.RushSlashTwo:
                rushReadyAt = Time.time + rushSlashCooldown;
                break;
            case GreatswordDecisionTree.LaunchSlash:
                // 挑斩起跳和普通战斗起跳写入同一冷却计时。
                jumpReadyAt = Time.time + JumpCooldownSeconds;
                break;
            default:
                // 其余地面长招共用 9 秒冷却。空中攻击保留原有的地面长招可用时间。
                if (!startedInAir) longMeleeReadyAt = Time.time + 9f;
                break;
        }
        // 使用招式表中的显示名称补充验收面板的行动说明。
        if (controller.moveCatalog != null)
        {
            var move = System.Array.Find(controller.moveCatalog.moves, item => item.id == moveId);
            if (move != null) LastIntent += " · " + move.label;
        }
    }

    /// <summary>让角色根物体与模型朝向一致。原地转向限制每帧角度，提交招式时固定朝向。</summary>
    private void FaceTarget(float maxDegrees = 180f)
    {
        // 只有水平向量足够长时才计算朝向，并让角色根物体和模型保持同一方向。
        if (towardTarget.sqrMagnitude > 0.0001f)
        {
            Quaternion facing = Quaternion.RotateTowards(controller.PlayerModel.transform.rotation,
                Quaternion.LookRotation(towardTarget), maxDegrees);
            transform.rotation = facing;
            controller.PlayerModel.transform.rotation = facing;
        }
    }

    /// <summary>查找导航路径的下一拐点；需要绕墙时优先要求包含转弯拐点，兜底时也支持部分可达路径脱离长椅夹角。</summary>
    private Vector3 FindDirection(Vector3 destination, float sampleRadius, bool requireDetour = false, bool allowPartialPath = false)
    {
        // 先在起点和目的地附近找导航点。默认要求完整路径，兜底模式允许沿局部可达路径走出障碍边缘。
        if (!NavMesh.SamplePosition(transform.position, out var start, 2.6f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(destination, out var end, Mathf.Max(sampleRadius, 1.6f), NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)) return Vector3.zero;
        if (path.status != NavMeshPathStatus.PathComplete && (!allowPartialPath || path.status != NavMeshPathStatus.PathPartial))
            return Vector3.zero;

        Vector3[] corners = path.corners;
        // 身体连线被墙挡住时，至少需要一个中间拐点，只有起点和终点的路径会被放弃。
        if (requireDetour && corners.Length <= 2) return Vector3.zero;
        // 第 0 个拐点是起点。跳过水平距离在 0.15 米以内的拐点，朝下一点移动。
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 direction = corners[i] - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.15f * 0.15f) return direction.normalized;
        }
        return Vector3.zero;
    }
}
