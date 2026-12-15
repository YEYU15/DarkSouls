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

    /// <summary>ReadGreatswordCombat 在行为树每轮开始时调用本方法，统一检查角色能不能行动、目标位置、障碍遮挡、招式冷却和概率抽签，写入 Facts 给本轮所有条件节点共用。</summary>
    public void ReadCombatFacts()
    {
        // 阶段 1：先检查大剑兵现在能不能做新动作，以及玩家是不是还活着。
        // 半血强化期间禁止行为树提交新行动；CanChooseAirAction 为 true 表示自动起跳已经稳住，可以接空中招式。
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
            // 计算水平距离、竖直高度差和正面朝向夹角，地面和空中选招都会用到这组数据。
            Vector3 delta = position - transform.position;
            towardTarget = new Vector3(delta.x, 0f, delta.z);
            facts.HorizontalDistance = towardTarget.magnitude;
            // 已经追进贴身起跳的距离范围时，结束远距离追击状态，防止把上一次远距离追击留下的起跳机会带进贴身交战。
            if (facts.HorizontalDistance <= GreatswordDecisionTree.StationaryJumpAttackDistance)
                chasingForJump = false;

            facts.HeightDifference = delta.y;
            facts.FacingAngle = Vector3.Angle(controller.PlayerModel.transform.forward, towardTarget);
            // 如果配置了首次发现玩家的距离（engageDistance），只有玩家走进这个距离内才标记为已开战；一旦开战就持续追击，不会因为拉开距离停止战斗。
            if (engageDistance > 0f && !hasEngaged)
            {
                if (facts.HorizontalDistance <= engageDistance) hasEngaged = true;
                else facts.HasValidTarget = false;
            }
        }

        // 阶段 2：处理收招后给玩家留出的反打时间，以及受击侧闪的有效时间。
        // 招式结束回到稳定地面后，如果还在反打停顿时间内，主动把 CanChooseAction 改成 false，让行为树进入等待分支，给玩家留出反击机会。
        bool recovering = facts.CanChooseAction && facts.HasValidTarget && IsGroundRecovering;
        if (recovering) facts.CanChooseAction = false;

        // 受击时抽中的侧闪请求在硬直和收招停顿期间会先保留、不扣时间；等大剑兵恢复行动且距离受击满 0.15 秒后，才开始倒计时 1.2 秒，超时就作废。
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

        // 阶段 3：判断玩家是否连续后退、是否处于近战范围，以及被障碍物挡住时寻找绕路方向。
        // 每轮先清空绕路方向，避免本轮寻路失败时沿用上一轮的旧方向。
        repositionDirection = Vector3.zero;
        bool inLongMeleePosition = false;
        if (facts.HasValidTarget)
        {
            // 用大剑兵当前的同一位置去对比玩家“上一轮位置”和“本轮位置”的距离，排除大剑兵自己横移或后退造成的假后退。
            // 只要有一轮不满足后退步长就清零，连续满足才累加，用来决定是否使用奔袭斩追击。
            Vector3 previousOffset = previousTargetPosition - transform.position;
            previousOffset.y = 0f;
            retreatSamples = GreatswordDecisionTree.IsRetreatSample(previousDistance, facts.HorizontalDistance,
                previousOffset.magnitude, retreatStep)
                ? retreatSamples + 1 : 0;
            previousDistance = facts.HorizontalDistance;
            previousTargetPosition = target.transform.position;
            facts.ConsecutiveRetreatSamples = retreatSamples;
            // 近战范围把“进入距离”和“退出距离”分开判断：先把上一轮的结果交给本轮分支，再更新给下一轮，防止玩家踩在边界来回晃动导致状态反复切换。
            facts.WasInMeleeRange = wasInMeleeRange;
            wasInMeleeRange = GreatswordDecisionTree.IsInMeleeRange(facts.HorizontalDistance, wasInMeleeRange);

            // 收招期间也持续记录玩家是否贴在正面近身，用来判断玩家是否长时间贴脸、从而开放地面长连招；玩家短暂跳起时不打断计时，真正出长连招时再检查高度差。
            bool inFrontMeleeRange = facts.HorizontalDistance <= 1.5f &&
                !GreatswordDecisionTree.NeedsToFaceTarget(facts);
            if (facts.CanChooseAction || facts.CanChooseAirAction || inFrontMeleeRange)
                facts.HasClearAttackPath = controller.Actor.battleManager.HasClearAttackPath(target.transform);
            inLongMeleePosition = inFrontMeleeRange && facts.HasClearAttackPath;

            if (facts.CanChooseAction)
            {
                Vector3 position = target.transform.position;

                // 上面的 HasClearAttackPath 负责检查两人之间有没有实体墙；这里再调用 NavMesh.Raycast 检查导航网格上能不能直线走过去。
                // 起点采样半径放宽到 2.6 米，兼容教堂长椅边缘或起身退步后短暂偏离导航网格边缘的情况。
                facts.HasDirectNavigationPath = NavMesh.SamplePosition(transform.position, out var start, 2.6f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(position, out var end, 2.0f, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas);

                // 只有被实体墙或导航障碍挡住时才计算绕路方向，按三层保底方案避免大剑兵卡死在原地等待：
                // ① 先找带拐点的完整绕路路径；② 找不到就放宽到部分可达路径；③ 还找不到就探测左右两侧斜前方走出障碍边缘。
                if (GreatswordDecisionTree.IsAttackPathBlocked(facts))
                {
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

                    // 只有算出有效的绕路方向，条件节点 HasBetterPosition 才返回 Success。
                    facts.CanReachBetterPosition = repositionDirection != Vector3.zero;
                }
            }
        }
        else
        {
            // 目标死亡或还没有进入发现距离时，清空历史距离、侧闪请求、空中抽签和远距离追击标记，防止旧战况带入下一次战斗。
            hitDashRolledAt = float.NegativeInfinity;
            preferAirAttack = null;
            chasingForJump = false;
            previousDistance = -1f;
            retreatSamples = 0;
            wasInMeleeRange = false;
        }

        // 阶段 4：检查上次出过的招式、三组基础招式的冷却时间，以及在空中时能否继续接复杂空中招式。
        facts.LastAcceptedMoveId = lastMove;
        facts.SingleSlashReady = Time.time >= singleReadyAt;
        facts.TwoHitComboReady = Time.time >= comboReadyAt;
        facts.RushSlashReady = Time.time >= rushReadyAt;
        if (facts.CanChooseAirAction)
        {
            facts.HasPlannedAirMove = controller.PlannedAirMove != null;
            bool launchedWithSlash = controller.StartedWithLaunchSlash;
            // 如果是远距离突进起跳，或者这一次起跳已经打过空中上挑，就不再选复杂空中招式，直接接起跳前预选的下劈；
            // 其余起跳按“玩家在空中”或“preferAirFollowup 交替开关”开放复杂空中招式，避免每次跳起来都打同一套动作。
            facts.AirFollowupOpportunity = !controller.HasCommittedAirApproach && !controller.UsedAirUppercut &&
                (targetInAir || preferAirFollowup);
            bool canUseUppercut = facts.AirFollowupOpportunity && (targetInAir || launchedWithSlash);
            facts.AirUppercutOpportunity = canUseUppercut &&
                ((targetInAir && launchedWithSlash) || Random.value < 0.35f);
        }

        // 阶段 5：在地面站稳、没有遮挡且已经面向玩家时，统一抽取本轮各招式的随机概率。
        // 在采样阶段先抽完写进 Facts，保证本轮行为树从左到右检查多个分支时拿到的是同一份抽签结果。
        bool hasGroundOpening = facts.CanChooseAction && facts.HasValidTarget &&
            !GreatswordDecisionTree.IsAttackPathBlocked(facts) &&
            !GreatswordDecisionTree.NeedsToFaceTarget(facts);
        // 记录玩家持续站在正面近身且没有遮挡的开始时间；一旦走开或被挡住就重置，用于触发地面长连招。
        if (!inLongMeleePosition)
            longMeleeOpeningSince = -1f;
        else if (longMeleeOpeningSince < 0f)
            longMeleeOpeningSince = Time.time;

        if (hasGroundOpening)
        {
            // 受击侧闪：读取 OnPlayerHit 留下的待执行请求，确认玩家还在附近且至少有一侧可以横移。
            facts.StrafeOpportunity = ReadStrafeOpportunity(facts.HorizontalDistance);
            // 奔袭斩二：距离在 2.6 米以内且上一招不是奔袭斩二时，按 50% 概率抽签（具体能不能出奔袭斩仍由条件节点检查）。
            facts.RushVariantOpportunity = facts.HorizontalDistance <= 2.6f &&
                lastMove != GreatswordDecisionTree.RushSlashTwo && Random.value < 0.5f;
            // 地面上挑：距离在 1.3 米以内且上一招不是地面上挑时，按 35% 概率抽签（和单刀共用冷却时间）。
            facts.UppercutOpportunity = facts.HorizontalDistance <= 1.3f &&
                lastMove != GreatswordDecisionTree.GroundUppercut && Random.value < 0.35f;
            // 地面长连招（四连斩或旋风斩）：玩家在正面近身站满 0.55 秒、高度差合适且 9 秒冷却结束时开放。
            facts.LongMeleeOpportunity = inLongMeleePosition && !GreatswordDecisionTree.IsTargetTooHighOrLow(facts) &&
                GreatswordDecisionTree.HasLongMeleeOpening(Time.time - longMeleeOpeningSince, Time.time >= longMeleeReadyAt);
            // 起跳攻击机会：如果是从远处追进射程的（chasingForJump 为 true）就直接起跳；
            // 普通交战时把抽签结果缓存进 preferAirAttack，直到真正成功提交一次地面或空中招式才清空重抽，避免每 0.15 秒重抽一次把 30% 概率刷成必跳。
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
        // 把本轮汇总好的战况写入 Facts，后面的所有 GreatswordCondition 节点只读这份数据，不再重复做射线检测或抽签。
        Facts = facts;
    }

    /// <summary>行动节点配置了多个候选招式时调用，随机选一个起点再遍历候选池，优先选未用过或最久没用过的招式以减少机械复读。</summary>
    public string PickMove(string[] options)
    {
        // 随机起点用来打散“同为未使用（order == 0）”招式之间的先后顺序，避免每场战斗开局总是固定出数组第 0 招。
        return PickMoveFrom(options, moveOrder, Random.Range(0, options.Length));
    }

    /// <summary>从指定起点环形遍历候选招式，结合历史序号字典返回最久未使用的一招；序号相同时保留先遇到的候选。</summary>
    public static string PickMoveFrom(string[] options, Dictionary<string, int> history, int start)
    {
        string selected = options[start];
        int oldest = int.MaxValue;
        for (int i = 0; i < options.Length; i++)
        {
            // 通过取模实现从 start 出发绕候选数组一整圈，保证每个候选都会被检查且不越界。
            string option = options[(start + i) % options.Length];
            // TryGetValue 查不到记录时输出 order = 0，而用过的招式序号从 1 起递增，因此没用过的招式天然最优先。
            history.TryGetValue(option, out int order);
            // 只有严格更旧（序号更小）才替换，序号并列时保留先遇到的那一个（配合随机起点实现随机打散）。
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

    /// <summary>接收 ApplyGreatswordIntent 选出的行动意图并转交给动作控制器；只有在控制器真正接受请求后才消耗机会、登记出招历史并写入冷却。</summary>
    public void ApplyIntent(GreatswordDecisionTree.Action action, string reason, string moveId)
    {
        // 记录本轮选中的节点显示名，供验收面板实时查看行为树决策结果。
        LastIntent = reason;
        // 原地转向和侧闪方向只在本轮仍选中对应分支时保持；一旦行为树切到其他分支立即复位，防止残留影响新动作。
        turningOnGround = action == GreatswordDecisionTree.Action.FaceTarget;
        if (action != GreatswordDecisionTree.Action.Strafe) strafeSide = 0;

        switch (action)
        {
            case GreatswordDecisionTree.Action.Strafe:
                // 受击后侧闪：先转向玩家再请求起步；只有控制器真正接受侧闪，才消费本次抽签并进入 5 秒侧闪冷却。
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
                // 战斗起跳：起跳瞬间面向目标，并按当前水平距离从“远距离跳跃攻击”或“空中下劈”候选池里挑一招最久没用过的招式提前记好。
                FaceTarget();
                string[] options = Facts.HorizontalDistance > GreatswordDecisionTree.StationaryJumpAttackDistance
                    ? GreatswordDecisionTree.LongJumpAttacks
                    : GreatswordDecisionTree.LeapingDiveMoves;
                if (controller.TryStartPlannedJump(PickMove(options), false, target.transform.position, target))
                {
                    // 起跳请求被控制器接受后，才清除远距离追击标记、写入 10 秒起跳冷却、登记落地后的反打停顿，并清空空中概率抽签缓存。
                    if (chasingForJump) LastIntent = "追入距离后起跳";
                    chasingForJump = false;
                    jumpReadyAt = Time.time + JumpCooldownSeconds;
                    awaitingGroundRecovery = true;
                    preferAirAttack = null;
                }
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;

            case GreatswordDecisionTree.Action.Land:
                // 空中兜底分支：目标失效或没有可执行的预选招式时，请求控制器退出滞空状态并落地。
                if (!controller.TryLand()) LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;

            case GreatswordDecisionTree.Action.Reposition:
                // 路线受阻分支：沿 ReadCombatFacts 阶段算出的绕路方向跑步离开障碍，直到重新获得清晰的攻击路线。
                controller.SetMovement(repositionDirection, run: true);
                break;

            case GreatswordDecisionTree.Action.Approach:
                // 追击分支：优先沿 NavMesh 下一拐点跑向目标；如果紧贴碎木椅边缘暂时算不出完整路径但视线没有被墙挡住，就直接朝玩家方向补齐移动。
                Vector3 direction = FindDirection(target.transform.position, 2.0f);
                if (direction == Vector3.zero && Facts.HasClearAttackPath && towardTarget.sqrMagnitude > 0.01f)
                    direction = towardTarget.normalized;
                // 如果是在最大起跳攻击距离之外开始追赶，记下 chasingForJump，等追进距离范围后优先完成一次起跳攻击。
                if (direction != Vector3.zero && Facts.HorizontalDistance > GreatswordDecisionTree.MaxJumpAttackDistance)
                    chasingForJump = true;

                controller.SetMovement(direction, run: true);
                break;

            case GreatswordDecisionTree.Action.AttackPlannedAirMove:
                // 空中下劈分支：执行起跳前已登记在控制器里的 PlannedAirMove（锁定起跳时目标位置，允许玩家走位躲开）。
                if (controller.UsedAirUppercut) LastIntent = "出招：空中上挑接下劈";
                else if (controller.HasCommittedAirApproach) LastIntent = "出招：远距离预选空中攻击";
                string planned = controller.PlannedAirMove;
                // 只有控制器真正接受出招，才调用 RecordMove 写入使用顺序、冷却与落地后反打停顿。
                if (planned != null && controller.TryStartMove(planned, comboTarget: target)) RecordMove(planned, true);
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;

            case GreatswordDecisionTree.Action.FaceTarget:
                // 原地转向分支：先停下位移，由 Update 每帧按 turnSpeed 平滑转向，下一轮行为树再按新朝向决定是否出招。
                controller.SetMovement(Vector3.zero);
                break;

            case GreatswordDecisionTree.Action.Attack:
                // 普通出招分支（地面招式或空中即时招式）：先停步并把模型对准目标，再按招式类型分流提交给控制器。
                controller.SetMovement(Vector3.zero);
                FaceTarget();
                // 挑斩起跳（LaunchSlash）会顺带预选一招空中下劈走 TryStartPlannedJump；其余招式走 TryStartMove（空中上挑额外传目标坐标）。
                bool started = moveId == GreatswordDecisionTree.LaunchSlash
                    ? controller.TryStartPlannedJump(PickMove(GreatswordDecisionTree.LeapingDiveMoves), true,
                        target.transform.position, target)
                    : controller.TryStartMove(moveId, airTargetPosition:
                        moveId == GreatswordDecisionTree.AirUppercut ? target.transform.position : null, comboTarget: target);
                if (started)
                {
                    // 关键保护：只有控制器真正接受本次出招，才记录 lastMove/moveOrder 与冷却，避免被拒绝却白白进冷却。
                    RecordMove(moveId, Facts.CanChooseAirAction);
                }
                else LastIntent += "（动作控制器拒绝，等待下一轮）";
                break;

            default:
                // 等待分支（Wait）：清零普通移动输入，并按当前实际所处状态更新面板提示（半血强化 / 侧闪中 / 收招停顿）。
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
