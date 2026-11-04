using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>敌人专用控制器，负责待机、巡逻、追击、单次攻击、等待、返回、受伤发现及中断；运动、攻击动画和伤害继续复用现有流程。</summary>
public class EnemyController : ActorController
{
    /// <summary>敌人当前选择的行为；不是Animator正在播放的动画状态。</summary>
    private enum EnemyState
    {
        /// <summary>敌人尚未发现玩家、已经返回出生位置附近，或死亡后已经停止行动。</summary>
        Idle,
        /// <summary>敌人已经发现玩家，会靠近玩家；进入停止距离后仍保留追击状态。</summary>
        Chase,
        /// <summary>敌人已经提交一次攻击，等待动画退出或攻击被中断；这期间不追击、不再次提交攻击。</summary>
        Attack,
        /// <summary>攻击正常退出或已经被取消，敌人原地等待，再重新判断攻击或追击。</summary>
        Recover,
        /// <summary>敌人正在沿导航路径返回出生位置；范围内重新看见玩家，或被玩家打伤后恢复行动时，可以再次追击。</summary>
        Return,
        /// <summary>敌人按固定巡逻点循环行走，到点停留；发现玩家或实际被玩家打伤后进入原战斗流程。</summary>
        Patrol
    }

    /// <summary>敌人观察的玩家根物体；在Inspector中拖入PlayerHandle，未指定时不发现玩家，远处的敌人仍可返回出生位置。</summary>
    [Header("玩家与发现距离")]
    public Transform player;
    /// <summary>通过视野发现玩家的距离，默认8米，还需通过视野角和遮挡检查；实际受伤后的发现不使用这个距离。</summary>
    [Min(0)]
    public float detectionDistance = 8f;
    /// <summary>敌人在待机、巡逻或返回时发现玩家的水平视野总角度，默认120度，即模型正前方左右各60度；已经追击后不再检查这个角度。</summary>
    [Range(0, 360)]
    public float viewAngle = 120f;
    /// <summary>追击时，玩家超过这个距离，敌人停止追击并返回出生位置；默认12米，应大于发现距离。</summary>
    [Min(0)]
    public float disengageDistance = 12f;
    /// <summary>敌人离出生位置超过这个距离就返回，默认20米；返回途中重新追击要求敌人和玩家都在这个范围内。</summary>
    [Header("活动范围与返回")]
    [Min(0)]
    public float activityRadius = 20f;
    /// <summary>敌人离出生位置的水平距离不超过这个值，且导航直线畅通时完成返回；默认0.5米。</summary>
    [Min(0.01f)]
    public float returnArrivalDistance = 0.5f;
    /// <summary>敌人按数组顺序循环走向这些固定巡逻点；没有配置时待机，空引用或超出出生位置活动范围的点会被跳过。</summary>
    [Header("固定巡逻")]
    public Transform[] patrolPoints = Array.Empty<Transform>();
    /// <summary>敌人在每个巡逻点停留的游戏秒数，默认2秒；打开背包暂停游戏时不继续计时。</summary>
    [Min(0)]
    public float patrolWaitDuration = 2f;
    /// <summary>敌人离巡逻点的水平距离不超过这个值，且导航直线畅通时开始停留；默认0.5米。</summary>
    [Min(0.01f)]
    public float patrolArrivalDistance = 0.5f;
    /// <summary>敌人与玩家的水平距离小于等于这个值时停止追击移动；默认2米是测试值，不代表攻击距离。</summary>
    [Header("追击停止距离")]
    [Min(0)]
    public float stoppingDistance = 2f;
    /// <summary>敌人靠近后已经停住，玩家超过这个水平距离时才继续靠近；应大于stoppingDistance，默认2.5米。</summary>
    [Min(0)]
    public float resumeDistance = 2.5f;
    /// <summary>敌人与玩家的水平距离不超过这个值时，可以发动右手第一段攻击；默认2米。</summary>
    [Header("单次攻击")]
    [Min(0)]
    public float attackDistance = 2f;
    /// <summary>攻击正常退出或被中断后等待的秒数；默认1.5秒，可以与受击动画重叠，打开背包暂停游戏时不继续计时。</summary>
    [Min(0)]
    public float recoveryDuration = 1.5f;
    /// <summary>敌人追击、返回或巡逻时重新计算路径的间隔，默认0.5秒；不需要每个画面帧都重新寻路。</summary>
    [Header("导航路径")]
    [Min(0.05f)]
    public float pathRefreshInterval = 0.5f;
    /// <summary>敌人与当前路径拐点的水平距离小于这个值时，改为走向下一个拐点；默认0.15米。</summary>
    [Min(0.01f)]
    public float cornerReachDistance = 0.15f;
    /// <summary>敌人当前的AI状态；供Inspector观察，由发现、丢失、攻击、退出通知及中断判断修改，不用手动设置。</summary>
    [Header("当前行为状态（运行时查看）")]
    [SerializeField]
    private EnemyState currentState = EnemyState.Idle;
    /// <summary>同物体的敌人输入组件，只保存共用运动代码读取的方向和动作字段。</summary>
    private EnemyInput enemyInput;
    /// <summary>Awake记住的敌人根物体位置，作为返回目标；停用后重新启用不会把途中位置当成新出生位置。</summary>
    private Vector3 spawnPosition;
    /// <summary>敌人当前走向或正在停留的巡逻点下标；启用控制器或完成返回时从0重新开始。</summary>
    private int patrolPointIndex;
    /// <summary>当前巡逻点的停留结束时间，使用Time.time；-1表示敌人正在走向巡逻点，还没有开始停留。</summary>
    private float patrolWaitEndTime = -1f;
    /// <summary>实际打伤敌人的当前玩家；敌人能行动且原攻击等待结束后再处理，避免受击过程中转身或出招。</summary>
    private Transform pendingDamageAttacker;
    /// <summary>敌人是否因为已经靠近玩家而停住；停止和恢复使用不同距离，避免在边界附近反复走停。</summary>
    private bool isStoppedNearPlayer;
    /// <summary>本次攻击后的等待结束时间，使用受Time.timeScale影响的Time.time。</summary>
    private float recoveryEndTime;
    /// <summary>最近取消动作的帧号；受击触发器尚未让Animator切换状态时，也禁止敌人在同一帧重新出招。</summary>
    private int interruptionFrame = -1;
    /// <summary>保存Unity算出的导航路径，重复寻路时复用这个对象。</summary>
    private NavMeshPath navigationPath;
    /// <summary>本次完整路径的拐点；没有完整路径时为空，敌人不会退回直线追击。</summary>
    private Vector3[] pathCorners = Array.Empty<Vector3>();
    /// <summary>敌人当前正在靠近的路径拐点下标。</summary>
    private int pathCornerIndex;
    /// <summary>下一次允许重新计算路径的游戏时间；暂停游戏时不继续计时。</summary>
    private float nextPathRefreshTime;
    /// <summary>先把EnemyInput指定为PI，记住出生位置并创建导航路径对象，再调用父类Awake缓存共用组件。</summary>
    protected override void Awake()
    {
        enemyInput = GetComponent<EnemyInput>();
        PI = enemyInput;
        spawnPosition = transform.position;
        navigationPath = new NavMeshPath();
        base.Awake();
    }

    /// <summary>所有组件Awake完成后，关闭敌人暂时不用的防御动画，再为已有右手剑绑定Sword攻击力并关闭伤害碰撞体；不创建敌人背包或替换模型。</summary>
    private void Start()
    {
        // 当前敌人不主动防御，关闭防御参数和防御动画层，避免双臂的挥刀动作被防御动画覆盖。
        animator.SetBool("Defense", false);
        animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);

        WeaponManager weapons = actorManager.weaponManager;
        weapons.WeaponDisable();
        WeaponFactory factory = new WeaponFactory(new DataBase());
        Collider sword = weapons.WeaponHandleRight.GetComponentInChildren<Collider>();
        if (sword == null || !factory.TryReadWeaponDefinition("Sword", out _, out float attack))
        {
            Debug.LogWarning("敌人右手剑初始化失败：检查右手模型的碰撞体及Sword资源和攻击力配置。", this);
            return;
        }

        // 沿用场景中的剑及其姿态，只把数据库中的攻击力交给已有武器控制器。
        weapons.weaponControllerRight.weaponData = factory.InitializeWeapon(sword.gameObject, attack);
    }

    /// <summary>敌人控制器启用时，在出生位置附近调用BeginPatrol，有巡逻点才巡逻，否则待机；远处启用先返回，并清除旧受伤记录及输入。</summary>
    private void OnEnable()
    {
        pendingDamageAttacker = null;
        enemyInput.RB = false;
        enemyInput.StopMovement();
        if (Vector3.Distance(transform.position, spawnPosition) > returnArrivalDistance) BeginReturn();
        else BeginPatrol();
    }

    /// <summary>敌人控制器停用时清除方向、普通水平速度和未执行的Attack信号，并关闭武器伤害碰撞体。</summary>
    private void OnDisable()
    {
        InterruptActions();
        currentState = EnemyState.Idle;
        pendingDamageAttacker = null;
    }

    /// <summary>
    /// Unity每个画面帧调用一次：敌人先判断行为、计算方向，再调用父类更新动画、模型朝向和普通速度。
    /// 这里主要决定敌人是否移动、往哪里移动，不把速度写入刚体；刚体移动由FixedUpdate执行，不是让敌人移动两遍。
    /// </summary>
    protected override void Update()
    {
        if (IsExecuting) return;
        // 暂停、受击、死亡或动画锁定时也要清旧方向，不能只返回并留下上一帧的追击输入。
        enemyInput.StopMovement();
        // 敌人决定行为前先检查中断，已经死亡、受击或失去目标时不能继续发起攻击。
        UpdateInterruptions();
        if (CanActOnGround() && currentState != EnemyState.Attack)
        {
            // 正常攻击退出或攻击被中断后进入Recover；等待与受击动画可以重叠，但必须回到Ground才能行动。
            if (currentState == EnemyState.Recover && Time.time >= recoveryEndTime)
            {
                currentState = EnemyState.Chase;
                isStoppedNearPlayer = false;
            }
            if (currentState != EnemyState.Recover)
            {
                // 受击动画和原攻击等待都结束后，先处理受伤发现，再继续原来的距离、返回及攻击判断。
                ReactToDamage();
                UpdateState();
                if (currentState == EnemyState.Return) UpdateReturnMovement();
                else if (currentState == EnemyState.Patrol) UpdatePatrolMovement();
                else if (!TryStartAttack()) UpdateChaseMovement();
            }
        }

        // 方向确定后才执行共用运动，避免EnemyInput和ActorController各自Update的先后顺序影响这一帧。
        base.Update();
    }

    /// <summary>
    /// Unity按固定的物理时间步调用，与画面帧率不一一对应；本方法不是由Update调用。
    /// Update负责计算方向和速度，这里先检查能否继续行动，再调用父类把速度和位移交给刚体，由物理系统处理移动与碰撞。
    /// 两处都检查中断，是为了既阻止敌人发起新动作，也阻止之前算好的移动结果在死亡或受击后继续生效。
    /// </summary>
    protected override void FixedUpdate()
    {
        if (IsExecuting) return;
        // 例如Update已经算好追击速度，但敌人在下一次物理更新前受到致命伤害。
        // 这里再次检查并清掉旧速度，避免刚体继续使用死亡前算好的移动结果；受击、目标失效或Timeline锁定同理。
        UpdateInterruptions();
        if (!CanEnemyMove()) StopOrdinaryMovement();
        // 攻击动画过渡期间仍可能写入推力；AI已经取消攻击时，物理更新不能继续应用旧攻击位移。
        if (currentState != EnemyState.Attack)
        {
            ClearAttackMotion();
            actorManager.weaponManager.WeaponDisable();
        }
        base.FixedUpdate();
    }

    /// <summary>ActorManager.HitOrDie在敌人实际掉血且存活时调用；只记住当前绑定的玩家，不立即转身、移动或攻击。</summary>
    public void NotifyDamageReceived(Transform attacker)
    {
        // 只响应当前玩家造成的伤害；本批不让敌人互相攻击，也不建立多个攻击者的仇恨列表。
        if (attacker == player) pendingDamageAttacker = attacker;
    }

    /// <summary>Update在敌人可行动且原攻击等待结束后调用；双方仍在活动范围内就直接追击玩家，否则继续返回，不要求玩家先进入视野。</summary>
    private void ReactToDamage()
    {
        if (pendingDamageAttacker == null) return;

        // 每次受伤记录只处理一次；玩家已经被替换、死亡或停用时，不沿用旧攻击者的信息。
        Transform attacker = pendingDamageAttacker;
        pendingDamageAttacker = null;
        if (attacker != player || !HasValidTarget()) return;

        // 等敌人恢复行动后再检查位置：例如玩家砍完一刀就跑出20米范围，敌人受击结束后仍然返回。
        if (Vector3.Distance(transform.position, spawnPosition) > activityRadius ||
            Vector3.Distance(player.position, spawnPosition) > activityRadius)
        {
            BeginReturn();
            return;
        }

        // 敌人已经被玩家打伤，不再要求玩家进入前方视野；后面仍执行原12米丢失距离和攻击遮挡检查。
        currentState = EnemyState.Chase;
        isStoppedNearPlayer = false;
        ClearNavigationPath();
    }

    /// <summary>待机、巡逻或返回时检查范围内的玩家能否被发现；追击时超过丢失距离或活动范围就调用BeginReturn。</summary>
    private void UpdateState()
    {
        // 返回和巡逻不依赖玩家引用；没有有效玩家时不检查发现和追击，后面的返回或巡逻移动仍然可以执行。
        if (!HasValidTarget()) return;
        float distance = Vector3.Distance(transform.position, player.position);
        // 计算敌人当前位置到出生位置的直线距离，包含高度差；用于判断敌人是否处于活动范围内。
        float distanceFromSpawn = Vector3.Distance(transform.position, spawnPosition);
        switch (currentState)
        {
            case EnemyState.Idle:
            case EnemyState.Return:
            case EnemyState.Patrol:
                // 待机、巡逻和返回都使用发现距离、模型前方视野及墙壁检查；双方还必须在出生位置的活动范围内。
                // 玩家仍在活动范围外时不重新追击，避免敌人在20米边界反复追出去又返回。
                if (distanceFromSpawn <= activityRadius && Vector3.Distance(player.position, spawnPosition) <= activityRadius &&
                    distance <= detectionDistance && CanSeePlayer())
                {
                    currentState = EnemyState.Chase;
                    isStoppedNearPlayer = false;
                    ClearNavigationPath(); // 原路径可能指向出生位置或巡逻点，重新追击必须改为走向玩家。
                }
                break;
            case EnemyState.Chase:
                // 玩家绕到背后或墙后仍追击；玩家超过丢失距离（默认12米），或敌人超出活动范围（默认20米），才开始返回。
                if (distance > disengageDistance || distanceFromSpawn > activityRadius) BeginReturn();
                break;
        }
    }

    /// <summary>UpdateState在待机、巡逻或返回、双方处于活动范围内且玩家处于发现距离内时调用；玩家在模型前方视野内，并且身体之间没有Ground或Obstacle层遮挡时返回true。</summary>
    private bool CanSeePlayer()
    {
        // 敌人走路时转动的是视觉模型，根物体不一定同步转动，所以视野使用PlayerModel的朝向。
        // 只比较水平方向，不因为玩家普通跳跃而改变左右视野角。
        Vector3 direction = player.position - transform.position;
        direction.y = 0;
        if (Vector3.Angle(PlayerModel.transform.forward, direction) > viewAngle * 0.5f) return false;

        // 从敌人脚下上方1米连到玩家脚下上方1米，检查两人身体之间有没有墙。
        // 检测Ground和Obstacle层并忽略触发器；角色、武器和交互触发器不会挡住敌人自己的视线。
        // Linecast检测到遮挡返回true，所以取反：没有墙才表示敌人能看见玩家。
        // ponytail: 视野只检查身体之间的一条线，不加入听觉、搜索最后位置或多条视线；受伤发现由实际扣血入口另行通知。
        return !Physics.Linecast(transform.position + Vector3.up, player.position + Vector3.up,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore);
    }

    /// <summary>追击中的敌人在水平攻击距离内、导航直线和双方身体之间都没有遮挡时，提交右手轻攻击；出招后不追踪玩家转向。</summary>
    private bool TryStartAttack()
    {
        if (currentState != EnemyState.Chase || !canAttack) return false;
        Vector3 direction = player.position - transform.position;
        direction.y = 0;
        if (direction.magnitude > attackDistance || !HasDirectNavigationPath(player.position) ||
            !actorManager.battleManager.HasClearAttackPath(player) || !TryLightAttack("R")) return false;

        // 伤害方向检查读取根物体forward，挥刀和推力读取模型forward，因此两者在出招时使用同一方向。
        // 两人位置完全重合时没有可用方向，敌人继续沿当前模型朝向挥刀。
        Vector3 forward = direction.sqrMagnitude > 0.0001f ? direction.normalized : PlayerModel.transform.forward;
        transform.forward = forward;
        PlayerModel.transform.forward = forward;
        StopOrdinaryMovement();
        ClearNavigationPath();
        currentState = EnemyState.Attack;
        return true;
    }

    /// <summary>共用运动流程调用；敌人攻击期间不根据玩家的新位置调整模型朝向，其他时间沿用共用转向。</summary>
    protected override void UpdateModelRotation()
    {
        if (currentState != EnemyState.Attack) base.UpdateModelRotation();
    }

    /// <summary>
    /// 敌人的Animator退出攻击时，FSMOnExit发送OnAttackExit消息，调用这个重写后的方法。
    /// 敌人先调用父类实现关闭武器伤害碰撞体，再进入Recover并等待recoveryDuration秒；已经取消的攻击不会重新开始计时。
    /// 玩家使用ActorController中的实现，不执行这里的Recover和等待计时。
    /// </summary>
    public override void OnAttackExit()
    {
        // 敌人先执行父类的关闭碰撞体操作，不重复写一套WeaponDisable调用。
        base.OnAttackExit();

        BeginRecovery();
    }

    /// <summary>正常攻击退出或攻击被中断时，从Attack进入Recover并记录等待结束时间；重复调用不延长等待。</summary>
    private void BeginRecovery()
    {
        if (currentState != EnemyState.Attack) return;
        currentState = EnemyState.Recover;

        // 敌人记录等待结束的游戏时间；后续Update判断是否到期，打开背包暂停游戏时Time.time不会继续增长。
        recoveryEndTime = Time.time + recoveryDuration;
    }

    /// <summary>ActorManager提交受击、弹反硬直、格挡或死亡动画前调用；敌人先清旧动作，再交给父类提交触发器。</summary>
    public override void IssueTrigger(string triggerName)
    {
        if (triggerName == "OnHit" || triggerName == "Stunned" || triggerName == "Block" || triggerName == "Die")
            InterruptActions();
        base.IssueTrigger(triggerName);
    }

    /// <summary>ActorManager设置Timeline动画锁时调用；Lock=true立即取消敌人旧动作，解除锁定时不补发攻击。
    /// 玩家：直接设置 Animator 的 Lock。
    /// 敌人：先取消旧攻击、停止移动，再设置 Animator 的 Lock。
    /// </summary>
    public override void IssueBool(string boolName, bool value)
    {
        if (boolName == "Lock" && value) InterruptActions();
        base.IssueBool(boolName, value);
    }

    /// <summary>取消未执行的Attack信号，停止移动和攻击位移，关闭伤害碰撞体；若正在Attack，只开始一次恢复等待。</summary>
    private void InterruptActions()
    {
        interruptionFrame = Time.frameCount;
        enemyInput.StopMovement();
        ClearNavigationPath();
        StopOrdinaryMovement();
        ClearAttackMotion();
        animator.ResetTrigger("Attack");
        if (actorManager.weaponManager != null) actorManager.weaponManager.WeaponDisable();
        BeginRecovery();
    }

    /// <summary>每帧和每次物理更新前检查死亡、目标失效及动画限制；敌人死亡立即停止，目标失效时在远处返回，暂时中断保留原攻击等待或返回状态。</summary>
    private void UpdateInterruptions()
    {
        if (IsDead)
        {
            InterruptActions();
            currentState = EnemyState.Idle;
            pendingDamageAttacker = null;
            isStoppedNearPlayer = false;
            return;
        }

        // 玩家死亡、停用或引用丢失时，敌人不能继续攻击；返回和巡逻不需要玩家，不能因此每帧取消移动并重置路径。
        if (!HasValidTarget() && currentState != EnemyState.Return && currentState != EnemyState.Patrol)
        {
            InterruptActions();
            isStoppedNearPlayer = false;
            if (Vector3.Distance(transform.position, spawnPosition) > returnArrivalDistance) BeginReturn();
            else currentState = EnemyState.Idle;
            return;
        }

        // 例如攻击请求刚提交就进入受击动画：即使没有收到攻击退出消息，也不能一直停在Attack。
        // 暂停游戏本身不取消攻击；恢复游戏后，敌人继续原来的动画或等待。
        if (!PI.isActiveAndEnabled || !PI.inputEnabled || animator.GetBool("Lock") ||
            (Time.timeScale > 0 && !CanActOnGround() && !IsInAttackState())) InterruptActions();
    }

    /// <summary>玩家引用存在、物体启用且角色未死亡时返回true；每次读取当前绑定，替换player后不会沿用旧角色的死亡状态。</summary>
    private bool HasValidTarget()
    {
        if (player == null || !player.gameObject.activeInHierarchy) return false;
        ActorController target = player.GetComponent<ActorController>();
        return target != null && target.isActiveAndEnabled && !target.IsDead;
    }

    /// <summary>追击时沿导航路径的拐点移动；敌人能直接走向玩家时才按停止距离停下，隔着已烘焙的墙时继续绕路。</summary>
    private void UpdateChaseMovement()
    {
        if (currentState != EnemyState.Chase)
        {
            isStoppedNearPlayer = false;
            ClearNavigationPath();
            return;
        }

        Vector3 direction = player.position - transform.position;
        direction.y = 0;
        float distance = direction.magnitude;

        // 隔着墙时，即使两人距离很近，敌人也要继续绕路，不能停在墙的另一侧。
        if (!HasDirectNavigationPath(player.position)) isStoppedNearPlayer = false;
        else if (distance <= stoppingDistance) isStoppedNearPlayer = true;
        else if (distance > resumeDistance) isStoppedNearPlayer = false;
        if (isStoppedNearPlayer)
        {
            ClearNavigationPath();
            return;
        }

        // NavMesh只提供方向，刚体仍由ActorController.FixedUpdate移动，不增加第二套移动方式。
        if (TryGetNavigationDirection(player.position, out Vector3 navigationDirection))
            enemyInput.SetMoveDirection(navigationDirection);
    }

    /// <summary>UpdateState发现丢失玩家或离出生位置太远时调用；目标失效且敌人尚未返回时也调用，清除旧追击路径并进入Return。</summary>
    private void BeginReturn()
    {
        currentState = EnemyState.Return;
        isStoppedNearPlayer = false;
        ClearNavigationPath();
    }

    /// <summary>Update在Return状态调用；沿已有导航走向出生位置，到达0.5米附近且导航直线畅通后调用BeginPatrol，没有巡逻点则待机，不回血。</summary>
    private void UpdateReturnMovement()
    {
        Vector3 direction = spawnPosition - transform.position;
        direction.y = 0;
        // 隔着薄墙时不能只看距离就完成返回，仍要沿导航路线走到出生位置这一侧。
        if (direction.magnitude <= returnArrivalDistance && HasDirectNavigationPath(spawnPosition))
        {
            BeginPatrol();
            StopOrdinaryMovement();
            return;
        }

        // 返回和追击使用同一个寻路方法，只把目标从玩家位置改为出生位置。
        if (TryGetNavigationDirection(spawnPosition, out Vector3 navigationDirection))
            enemyInput.SetMoveDirection(navigationDirection);
    }

    /// <summary>OnEnable在出生位置附近启用时调用，UpdateReturnMovement完成返回时也调用；从第0个巡逻点重新开始，没有配置巡逻点则进入Idle。</summary>
    private void BeginPatrol()
    {
        patrolPointIndex = 0;
        patrolWaitEndTime = -1f;
        isStoppedNearPlayer = false;
        currentState = patrolPoints.Length > 0 ? EnemyState.Patrol : EnemyState.Idle;
        ClearNavigationPath();
    }

    /// <summary>Update在Patrol状态调用；沿原导航走向当前巡逻点，到点停留后循环到下一个点，期间仍服从原受击、暂停和死亡限制。</summary>
    private void UpdatePatrolMovement()
    {
        // 敌人被挤到活动范围外时先返回；巡逻也不能一直走到出生位置20米以外。
        if (Vector3.Distance(transform.position, spawnPosition) > activityRadius)
        {
            BeginReturn();
            return;
        }
        if (patrolPoints.Length == 0)
        {
            BeginPatrol();
            return;
        }

        // 已经到点：停留结束前不发移动方向；结束后改为下一个点，最后一个点之后回到第0个点。
        if (patrolWaitEndTime >= 0)
        {
            if (Time.time < patrolWaitEndTime) return;
            patrolPointIndex = (patrolPointIndex + 1) % patrolPoints.Length;
            patrolWaitEndTime = -1f;
            ClearNavigationPath();
        }

        Transform point = patrolPoints[patrolPointIndex];
        // 例如Inspector留了一个空格，或把巡逻点放到活动范围外：本帧跳过该点，不为它计算路径。
        if (point == null || Vector3.Distance(point.position, spawnPosition) > activityRadius)
        {
            patrolPointIndex = (patrolPointIndex + 1) % patrolPoints.Length;
            ClearNavigationPath();
            return;
        }

        Vector3 direction = point.position - transform.position;
        direction.y = 0;
        // 隔着薄墙时即使距离很近也不能算到达，仍需沿导航走到巡逻点这一侧。
        if (direction.magnitude <= patrolArrivalDistance && HasDirectNavigationPath(point.position))
        {
            patrolWaitEndTime = Time.time + patrolWaitDuration;
            ClearNavigationPath();
            StopOrdinaryMovement();
            return;
        }

        // 巡逻只把寻路目标换成当前巡逻点，方向仍由EnemyInput保存，刚体仍由ActorController移动。
        if (TryGetNavigationDirection(point.position, out Vector3 navigationDirection))
            enemyInput.SetMoveDirection(navigationDirection);
    }

    /// <summary>清除旧路径，下一次追击、返回或巡逻时立即重新计算；攻击、中断、切换目标、停止移动或重新启用时调用。</summary>
    private void ClearNavigationPath()
    {
        pathCorners = Array.Empty<Vector3>();
        pathCornerIndex = 0;
        nextPathRefreshTime = Time.time;
    }

    /// <summary>在敌人与destination附近寻找导航点，再计算完整路径；destination是玩家位置、出生位置或巡逻点，没有完整路径就等下次刷新再尝试。</summary>
    private void RefreshNavigationPath(Vector3 destination)
    {
        nextPathRefreshTime = Time.time + pathRefreshInterval;
        pathCorners = Array.Empty<Vector3>();
        pathCornerIndex = 0;

        // 在敌人和目标位置附近1米内寻找导航点；追击中的玩家普通跳跃时，仍可以使用脚下的导航地面。
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, 1f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(destination, out NavMeshHit target, 1f, NavMesh.AllAreas)) return;

        // 从敌人附近的导航点start出发，到目标位置附近的导航点target去，在所有导航区域里算路径，结果放到navigationPath里。
        // CalculatePath返回 true 也可能代表只有半条路径的结果，必须再检查PathComplete。
        // 没有完整路径时敌人停住，下一次刷新时间到达后再尝试。
        if (!NavMesh.CalculatePath(start.position, target.position, NavMesh.AllAreas, navigationPath) ||
            navigationPath.status != NavMeshPathStatus.PathComplete) return;
        pathCorners = navigationPath.corners;
        pathCornerIndex = 1; // 第0个拐点是出发位置，敌人从第1个拐点开始走。
    }

    /// <summary>
    /// 追击、返回或巡逻时按间隔刷新通往destination的路径，跳过已经走到的拐点，输出下一拐点的水平单位方向；没有可走拐点时返回false。
    /// </summary>
    private bool TryGetNavigationDirection(Vector3 destination, out Vector3 direction)
    {
        // 到时间就重新算路径，避免每帧刷新。
        if (Time.time >= nextPathRefreshTime) RefreshNavigationPath(destination);

        // 遍历还没走到的拐点。
        while (pathCornerIndex < pathCorners.Length)
        {
            // 当前位置指向当前拐点的向量，高度差设置为0。
            direction = pathCorners[pathCornerIndex] - transform.position;
            direction.y = 0;

            // 还没到达这个拐点，就返回它的水平单位方向。
            if (direction.magnitude > cornerReachDistance)
            {
                direction = direction.normalized;
                return true;
            }

            // 已经到达这个拐点，跳过，看下一个。
            pathCornerIndex++;
        }

        // 没有可走的拐点了。
        direction = Vector3.zero;
        return false;
    }

    /// <summary>
    /// 检查敌人能否沿导航直线走到destination，用来避免敌人隔着已烘焙的墙停住、出招或误判已经到达返回位置及巡逻点。
    /// 注意：它不检查视野，也不能代替物理遮挡检测。
    /// </summary>
    private bool HasDirectNavigationPath(Vector3 destination)
    {
        // 敌人根物体和目标位置不一定正好在导航地面上，先在各自附近1米内寻找导航点。
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit start, 1f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(destination, out NavMeshHit target, 1f, NavMesh.AllAreas)) return false;

        // 从 start 到 target 画直线，没被导航网格边界挡住就返回 true。
        // 返回 false 不代表到不了，可能还能绕路（由 RefreshNavigationPath 处理）。
        // out _ 不保存阻挡位置；不是 Physics.Raycast，也不代表看见玩家。
        // ponytail: 不增加动态避障、跳跃连接或复杂多层导航；这里只使用当前地图里的连续路线。
        return !NavMesh.Raycast(start.position, target.position, out _, NavMesh.AllAreas);
    }

    /// <summary>CanActOnGround允许行动时，Return和Patrol可以移动，Chase还要求玩家有效；返回和巡逻不依赖玩家引用。</summary>
    public bool CanEnemyMove()
    {
        return (currentState == EnemyState.Return || currentState == EnemyState.Patrol ||
            (currentState == EnemyState.Chase && HasValidTarget())) && CanActOnGround();
    }

    /// <summary>普通追击、返回、巡逻与新攻击都要求敌人处于可行动的Ground状态；任何等待结束也不能绕过受击、死亡或动画锁。</summary>
    private bool CanActOnGround()
    {
        if (!isActiveAndEnabled || IsDead || !PI.isActiveAndEnabled || !PI.inputEnabled ||
            Time.timeScale <= 0 || interruptionFrame == Time.frameCount || isMovementLocked || animator.GetBool("Lock")) return false;

        // 直接检查Animator，受击或攻击刚开始过渡时就停止追击，不等待StateManager下一帧同步。
        int baseLayer = animator.GetLayerIndex("Base Layer");
        if (baseLayer < 0 || !animator.GetCurrentAnimatorStateInfo(baseLayer).IsName("Ground")) return false;
        return !animator.IsInTransition(baseLayer) || animator.GetNextAnimatorStateInfo(baseLayer).IsName("Ground");
    }

}
