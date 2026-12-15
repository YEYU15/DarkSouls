using System.Collections.Generic;
using UnityEngine;

/// <summary>执行石像招式、维护韧性并将命中交给共用战斗流程。</summary>
public sealed class GolemEnemyController : ActorController
{
    /// <summary>达到该值后，攻击期间下一次有效命中能够打断石像。</summary>
    [SerializeField, Min(1f)] private float poiseLimit = 60f;
    /// <summary>默认按实际失去的生命值累计韧性。</summary>
    [SerializeField, Min(0f)] private float poisePerDamage = 1f;
    /// <summary>在失衡低姿中停留的秒数。</summary>
    [SerializeField, Min(.1f)] private float staggerSeconds = 1.4f;
    /// <summary>对应左拳、右拳、左脚和右脚的四个命中触发器。</summary>
    public Collider[] strikeParts;
    /// <summary>石像可以执行的招式。</summary>
    public GolemMove[] moves;
    /// <summary>本次挥击已命中的角色。</summary>
    private readonly HashSet<ActorManager> struckTargets = new();
    /// <summary>当前由动作图驱动的招式。</summary>
    private GolemMove activeMove;
    /// <summary>当前的韧性累计值。</summary>
    public float Poise { get; private set; }
    /// <summary>面板显示的韧性上限。</summary>
    public float PoiseLimit => poiseLimit;
    /// <summary>是否已进入失衡并且尚未恢复行动。</summary>
    public bool IsStaggered { get; private set; }
    /// <summary>供面板和决策层判断当前是否可出招。</summary>
    public bool IsReady => activeMove == null && !IsStaggered && CanProcessActions() && IsInGroundState();
    /// <summary>石像的生命和伤害管理器。</summary>
    public ActorManager Actor => actorManager;
    /// <summary>石像本体的刚体。</summary>
    private Rigidbody body;
    /// <summary>由共用角色代码读取的普通移动请求。</summary>
    private EnemyInput movement;
    /// <summary>下一个物理步将消耗的攻击位移。</summary>
    private Vector3 pendingMotion;
    /// <summary>失衡低姿可以退出的游戏时间。</summary>
    /// <summary>失衡低姿可以退出的游戏时间。</summary>
    private float staggerEnds;
    /// <summary>最近一次受到有效削韧命中的游戏时间，脱离受击一段时间后韧性累计值缓慢回落。</summary>
    private float lastPoiseHitTime = float.NegativeInfinity;
    /// <summary>石块使用的伤害值和发起者引用。</summary>
    private WeaponController weapon;

    /// <summary>请求投石时锁定的目标，用于计算离手后的飞行方向。</summary>
    private ActorManager stoneTarget;

    /// <summary>双手托住的同一块巨石。右腕挂点传递世界姿态，离手后由 GolemStone 驱动弹道。</summary>
    private GameObject heldStone;

    /// <summary>正式石像右腕的承托点，位置和朝向根据岩拳表面标定。旧验收角色没有此挂点时沿用右手骨。</summary>
    [SerializeField] private Transform stoneGrip;

    /// <summary>只在正式模型的投石动作中校准双手。</summary>
    private GolemBoulderHold boulderHold;
    /// <summary>动画触发离手后，等本帧两只手定位完成再发射。</summary>
    private bool releaseAfterPose;
    /// <summary>双臂只在本次投石尚未结束或中断时接管。</summary>
    internal bool IsThrowingBoulder => activeMove?.id == "atk_throwstone";

    /// <summary>上一帧手持石块的世界朝向，用于在放手时延续手臂的旋转。</summary>
    private Quaternion previousStoneRotation;

    /// <summary>放手前最后一次采样的角速度，世界坐标，单位为弧度每秒。</summary>
    private Vector3 heldStoneAngularVelocity;

    /// <summary>接入共用控制器和刚体。</summary>
    protected override void Awake()
    {
        body = GetComponent<Rigidbody>();
        movement = GetComponent<EnemyInput>();
        PI = movement;
        base.Awake();
    }

    /// <summary>给四个拳脚命中源绑定现有武器数据，并为石像小怪确保挂载头顶血条组件。</summary>
    private void Start()
    {
        if (!TryGetComponent<EnemyHealthBarUI>(out _))
            gameObject.AddComponent<EnemyHealthBarUI>();
        if (stoneGrip != null)
        {
            if (!TryGetComponent(out boulderHold)) boulderHold = gameObject.AddComponent<GolemBoulderHold>();
            boulderHold.Bind(this, stoneGrip);
        }
        weapon = actorManager.weaponManager.weaponControllerRight;
        foreach (var part in strikeParts)
        {
            var contact = part.GetComponent<WeaponController>();
            contact.weaponManager = weapon.weaponManager;
            contact.weaponData = weapon.weaponData;
        }
        CloseParts();
    }

    /// <summary>失衡停留结束时提交恢复，持石时记录转速，再更新脚步和移动。</summary>
    protected override void Update()
    {
        if (!IsStaggered && Poise > 0f && Time.time - lastPoiseHitTime >= 6f)
            Poise = Mathf.MoveTowards(Poise, 0f, 35f * Time.deltaTime);
        if (IsStaggered && Time.time >= staggerEnds && CheckState("GolemStunHold"))
            animator.SetTrigger("GolemRecover");
        if (boulderHold == null) SampleStoneRotation();
        base.Update();
    }

    /// <summary>用石像的本地方向驱动前走和横移。开始攻击时，让地面混合树的脚步参数逐渐衰减。</summary>
    protected override void UpdateAnimatorMovement()
    {
        Vector3 local = IsReady ? transform.InverseTransformDirection(movement.DirectionVector) : Vector3.zero;
        animator.SetFloat("Forward", Mathf.Max(0f, local.z), 0.12f, Time.deltaTime);
        animator.SetFloat("Right", local.x, 0.12f, Time.deltaTime);
    }

    /// <summary>在地面更新位移，石像转身由模型朝向插值完成。</summary>
    public void SetMove(Vector3 direction)
    {
        if (IsReady && direction.sqrMagnitude > 0f) movement.SetMoveDirection(direction.normalized);
        else movement.StopMovement();
    }

    /// <summary>保留正面朝向，让左右横移动画和位移保持一致。</summary>
    protected override void UpdateModelRotation() { }

    /// <summary>允许面板或决策调用方按名称请求石像招式。</summary>
    public bool TryStartMove(string id, ActorManager target = null)
    {
        if (!IsReady || animator.IsInTransition(0)) return false;
        var move = System.Array.Find(moves, option => option.id == id);
        if (move == null) return false;
        Quaternion facing = PlayerModel.transform.rotation;
        transform.rotation = facing;
        PlayerModel.transform.rotation = facing;
        StopOrdinaryMovement();
        movement.StopMovement();
        struckTargets.Clear();
        activeMove = move;
        stoneTarget = target;
        animator.SetInteger("GolemMove", move.slot);
        animator.SetTrigger(move.attack ? "Attack" : "GolemPreview");
        return true;
    }

    /// <summary>动画事件开启当前招式指定的拳脚碰撞体。</summary>
    public void OpenStrike(AnimationEvent animationEvent)
    {
        if (activeMove == null || !CanProcessActions() || !animationEvent.animatorStateInfo.IsTag("AttackTagR")) return;
        CloseParts();
        struckTargets.Clear();
        for (int i = 0; i < strikeParts.Length; i++)
        {
            strikeParts[i].enabled = (animationEvent.intParameter & (1 << i)) != 0;
            if (!strikeParts[i].enabled) continue;
            bool foot = activeMove.id == "atk_L_foot" || activeMove.id == "atk_R_foot";
            if (!foot && activeMove.id != "atk_ground" && activeMove.id != "atk_ground02") continue;
            var part = (SphereCollider)strikeParts[i];
            if (!part.TryGetComponent<GolemGroundImpact>(out var impact))
                impact = part.gameObject.AddComponent<GolemGroundImpact>();
            var outward = PlayerModel.transform.forward + (foot ? (i == 2 ? -1f : 1f) * PlayerModel.transform.right : Vector3.zero);
            impact.Watch(part, foot, outward, activeMove.id == "atk_ground02");
        }
    }

    /// <summary>动画事件结束拳脚碰撞的有效时段。</summary>
    public void CloseParts()
    {
        foreach (var part in strikeParts) part.enabled = false;
    }

    /// <summary>每个有效挥击或投石只向同一角色结算一次。</summary>
    internal bool RegisterHit(ActorManager target) =>
        activeMove != null && target != actorManager && CanProcessActions() && struckTargets.Add(target);

    /// <summary>命中扣血后累计韧性，满条且攻击中时只触发一次失衡。</summary>
    internal void ReceivePoiseDamage(float damage)
    {
        if (damage <= 0f || IsStaggered) return;
        lastPoiseHitTime = Time.time;
        Poise = Mathf.Min(poiseLimit, Poise + damage * poisePerDamage);
        if (Poise < poiseLimit || activeMove == null || !activeMove.attack) return;
        Poise = 0f;
        CancelAttack();
        IsStaggered = true;
        staggerEnds = float.PositiveInfinity;
        animator.SetTrigger("GolemStagger");
    }

    /// <summary>石像进入失衡低姿后开始计时。</summary>
    public void BeginStaggerHold()
    {
        staggerEnds = Time.time + staggerSeconds;
    }

    /// <summary>落地、收招或起身后恢复常规动作。</summary>
    public void ReturnToGround()
    {
        IsStaggered = false;
        animator.ResetTrigger("GolemRecover");
        CancelAttack();
    }

    /// <summary>死亡会立即取消攻击，普通受击保持已提交的动作。</summary>
    public override void IssueTrigger(string triggerName)
    {
        if (triggerName == "OnHit" || triggerName == "Stunned") return;
        if (triggerName == "Die")
        {
            IsStaggered = false;
            animator.ResetTrigger("GolemStagger");
            animator.ResetTrigger("GolemRecover");
            CancelAttack();
        }
        base.IssueTrigger(triggerName);
    }

    /// <summary>固定动画根位移只驱动正在执行的攻击。</summary>
    public override void OnUpdateRootMotion(Vector3 rootMotion)
    {
        if (activeMove == null || !CanProcessActions()) return;
        Vector3 delta = rootMotion;
        delta.y = 0f;
        pendingMotion += delta * activeMove.motionScale;
    }

    /// <summary>用刚体速度消费根位移并保留墙体碰撞。</summary>
    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        var delta = pendingMotion;
        pendingMotion = Vector3.zero;
        if (activeMove == null || !CanProcessActions()) return;
        var velocity = delta / Time.fixedDeltaTime;
        body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.z);
    }

    /// <summary>跃击前摇末尾给刚体一次向上速度。</summary>
    public void Lift(AnimationEvent animationEvent)
    {
        if (activeMove == null || !CanProcessActions()) return;
        var velocity = body.linearVelocity;
        velocity.y = animationEvent.floatParameter;
        body.linearVelocity = velocity;
    }

    /// <summary>右手在地面附近抓握时放入石块，手持阶段只显示模型。</summary>
    public void PickUpStone()
    {
        if (activeMove?.id != "atk_throwstone" || heldStone != null || !CanProcessActions()) return;
        var grip = stoneGrip != null ? stoneGrip : animator.GetBoneTransform(HumanBodyBones.RightHand);
        var prefab = Resources.Load<GameObject>("GolemBoulder");
        heldStone = Instantiate(prefab, grip.position, grip.rotation);
        heldStone.name = "石像手中的石块";
        previousStoneRotation = grip.rotation;
        heldStoneAngularVelocity = Vector3.zero;
        heldStone.transform.SetParent(grip, true);
    }

    /// <summary>校准后的腕部姿态已经就位，此时采转速并消费原动画的离手事件。</summary>
    internal void FinishBoulderPose()
    {
        SampleStoneRotation();
        if (!releaseAfterPose) return;
        releaseAfterPose = false;
        LaunchHeldStone();
    }

    /// <summary>按实际石块的世界朝向记录末段转速。</summary>
    private void SampleStoneRotation()
    {
        if (heldStone != null && Time.deltaTime > 0f)
        {
            Quaternion current = heldStone.transform.rotation;
            Quaternion delta = current * Quaternion.Inverse(previousStoneRotation);
            delta.ToAngleAxis(out float degrees, out Vector3 axis);
            heldStoneAngularVelocity = axis * (Mathf.DeltaAngle(0f, degrees) * Mathf.Deg2Rad / Time.deltaTime);
            previousStoneRotation = current;
        }
    }

    /// <summary>接收原片离手事件，正式石像在当帧两只手就位后发射。</summary>
    public void ThrowStone()
    {
        if (boulderHold != null)
        {
            releaseAfterPose = heldStone != null && CanProcessActions();
            return;
        }
        LaunchHeldStone();
    }

    /// <summary>保留石块当前世界姿态，将同一投射物交给刚体并沿原弹道飞行。</summary>
    private void LaunchHeldStone()
    {
        if (heldStone == null || !CanProcessActions()) return;
        var stone = heldStone;
        heldStone = null;
        stone.name = "石像投出的石块";
        stone.transform.SetParent(null, true);
        stone.tag = "Weapon";
        stone.layer = LayerMask.NameToLayer("Weapon");

        // 手可以伸进墙体，投射物从墙面前方开始飞行，由 GolemStone 处理撞墙。
        Vector3 chest = transform.position + Vector3.up;
        Vector3 origin = stone.transform.position;
        Vector3 handOffset = origin - chest;
        if (Physics.SphereCast(chest, GolemStone.Radius, handOffset.normalized, out var wall, handOffset.magnitude,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore))
        {
            origin = chest + handOffset.normalized * Mathf.Max(0f, wall.distance - 0.02f);
            stone.transform.position = origin;
        }

        var collider = stone.GetComponent<MeshCollider>();
        collider.isTrigger = true;
        var rigidbody = stone.AddComponent<Rigidbody>();
        rigidbody.angularVelocity = Vector3.ClampMagnitude(heldStoneAngularVelocity, rigidbody.maxAngularVelocity);
        rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var contact = stone.AddComponent<WeaponController>();
        contact.weaponManager = weapon.weaponManager;
        contact.weaponData = weapon.weaponData;
        var stoneMotion = stone.AddComponent<GolemStone>();
        Vector3 aimPoint = stoneTarget != null && !stoneTarget.actorController.IsDead
            ? stoneTarget.transform.position + Vector3.up
            : origin + PlayerModel.transform.forward * 4f;
        stoneMotion.Launch(rigidbody, aimPoint, this);
        collider.enabled = true;
    }

    /// <summary>启用时登记石像的实体身体碰撞体，防止玩家用移动挤开角色。</summary>
    private void OnEnable() => EnemyBodyContact.Register(GetComponent<CapsuleCollider>(), isPlayer: false);

    /// <summary>停用时撤销身体碰撞登记并取消尚未完成的拳脚攻击。</summary>
    private void OnDisable()
    {
        EnemyBodyContact.Unregister(GetComponent<CapsuleCollider>());
        CancelAttack();
    }

    /// <summary>关闭攻击并清除旧速度、触发器和碰撞体。</summary>
    private void CancelAttack()
    {
        releaseAfterPose = false;
        activeMove = null;
        stoneTarget = null;
        if (heldStone != null) Destroy(heldStone);
        heldStone = null;
        pendingMotion = Vector3.zero;
        movement.StopMovement();
        StopOrdinaryMovement();
        ClearAttackMotion();
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("GolemPreview");
        CloseParts();
    }
}

/// <summary>石像可提交给动作图的招式。</summary>
[System.Serializable]
public sealed class GolemMove
{
    /// <summary>用于提交动作的素材标识。</summary>
    public string id;
    /// <summary>验收面板上的名字。</summary>
    public string label;
    /// <summary>Animator 中选择该动作的编号。</summary>
    public int slot;
    /// <summary>应用到刚体上的水平根位移比例。</summary>
    public float motionScale;

    /// <summary>此动作执行期间是否可以触发满韧性打断。</summary>
    public bool attack;
}
