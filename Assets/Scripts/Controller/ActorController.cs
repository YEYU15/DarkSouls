using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 玩家和敌人共用的动作执行：动画、朝向、刚体移动、根运动及动画回调。
/// 玩家操作由PlayerController处理，敌人状态和追击判断由EnemyController处理。
/// </summary>
public class ActorController : MonoBehaviour
{
    /// <summary>角色的视觉模型；字段保留PlayerModel旧名称，玩家和敌人都通过它播放动画和调整模型朝向。</summary>
    public GameObject PlayerModel;
    /// <summary>角色使用的镜头控制器，在Inspector中绑定。</summary>
    public CameraController cameraController;
    /// <summary>普通移动速度，奔跑时再乘RunSpeedMultiplier。</summary>
    public float MoveSpeed = 3.0f;
    /// <summary>奔跑时使用的普通移动速度倍率。</summary>
    public float RunSpeedMultiplier = 2.0f;
    /// <summary>进入跳跃动画时施加的纵向速度增量。</summary>
    public float JumpVelocity = 3.0f;
    /// <summary>轻负重翻滚时施加的向上速度增量，单位为米每秒。</summary>
    public float RollVelocity = 3.0f;
    /// <summary>保留的后跳速度配置；当前后跳位移读取Animator的同名参数，没有使用这个字段。</summary>
    public float BackJumpVelocity = 3.0f;

    /// <summary>装备负重为轻档（重量比小于30%）时，翻滚期间使用的前进速度（米每秒）。</summary>
    [Header("装备负重动作")]
    public float lightRollSpeed = 5.0f;
    /// <summary>装备负重为中档（重量比30%至小于70%）时，翻滚期间使用的前进速度（米每秒）。</summary>
    public float mediumRollSpeed = 4.0f;
    /// <summary>装备负重为重档（重量比70%至100%）时，翻滚期间使用的前进速度（米每秒）。</summary>
    public float heavyRollSpeed = 2.5f;
    /// <summary>中负重翻滚施加的向上速度相对于轻负重的倍率。</summary>
    [Range(0f, 1f)] public float mediumRollLiftMultiplier = 0.8f;
    /// <summary>重负重翻滚施加的向上速度相对于轻负重的倍率。</summary>
    [Range(0f, 1f)] public float heavyRollLiftMultiplier = 0.6f;
    /// <summary>轻负重的翻滚起身播放倍率。</summary>
    public float lightRollAnimationSpeed = 1.15f;
    /// <summary>中负重的翻滚起身播放倍率。</summary>
    public float mediumRollAnimationSpeed = 1.0f;
    /// <summary>重负重的翻滚起身播放倍率。</summary>
    public float heavyRollAnimationSpeed = 0.85f;
    /// <summary>超重（重量比超过100%）时普通移动速度乘的倍率，0.5表示走路速度减半。</summary>
    public float overloadedWalkMultiplier = 0.5f;

    /// <summary>角色在离地状态使用的低摩擦物理材质。</summary>
    [Header("摩擦力设置")]
    public PhysicsMaterial FrictionZero;
    /// <summary>角色在地面状态使用的正常摩擦物理材质。</summary>
    public PhysicsMaterial FrictionOne;

    /// <summary>角色方向与动作输入；玩家指向InputManager，敌人指向EnemyInput，两者由各自控制器指定。</summary>
    public UserInputInterface PI;

    /// <summary>角色控制器缓存同物体的角色管理器，背包开合通过它访问玩家背包。</summary>
    protected ActorManager actorManager;

    /// <summary>动画控制器，用于驱动角色走、跑、待机等动画</summary>
    public Animator animator;
    /// <summary>同物体的刚体组件，用于提交移动速度和根运动位移。</summary>
    private Rigidbody playerRigidbody;
    /// <summary>同物体的角色胶囊碰撞体，用于切换物理材质。</summary>
    private new CapsuleCollider collider;
    /// <summary>当前角色的移动速度向量，普通输入或动画状态可以更新它。</summary>
    private Vector3 moveSpeedVector;
    /// <summary>进入翻滚时的负重档位，用于本次前滚和起身。</summary>
    private EquipLoadLevel rollLoadLevel;
    /// <summary>玩家提交翻滚时的世界方向，由进入Roll的回调取用一次。</summary>
    protected Vector3 rollRequestDirection;
    /// <summary>翻滚起身时每秒减少的前滚速度。</summary>
    private float rollRecoveryDeceleration;
    /// <summary>跳跃、翻滚时的推力向量（用于施加一个向上的力，模拟跳跃、翻滚效果）</summary>
    private Vector3 thrustVector;
    /// <summary>本次物理更新前累计的动画根运动位移，应用后清零。</summary>
    private Vector3 deltaPosition;
    /// <summary>地面传感器最近一次测得的脚下承重面法线，供地面行走沿斜坡或楼梯斜面投影速度。</summary>
    private Vector3 groundSurfaceNormal = Vector3.up;

    /// <summary>锁定角色移动输入，禁止玩家方向/奔跑覆盖 moveSpeedVector（用于跳跃、翻滚、后跳、下落等动画接管移动的状态）</summary>
    protected bool isMovementLocked = false;
    /// <summary>使锁定时翻滚和跳跃能朝向正常的方向</summary>
    private bool trackDirection = false;
    /// <summary>本次翻滚的模型朝向，用于锁定时在起身混合期间逐步转回目标。</summary>
    private Quaternion rollFacing;

    /// <summary>左手当前是否能按盾牌处理，影响防御与前臂修正；双手持时为false，恢复单手后根据左手装备恢复。</summary>
    public bool leftIsShield = true;
    /// <summary>角色死亡标记；角色控制器据此停止普通动作和拒绝打开背包。</summary>
    public bool IsDead = false;
    /// <summary>本角色正在参与处决或背刺；双方都停止输入和普通运动，并免疫碰撞伤害。</summary>
    public bool IsExecuting { get; private set; }
    /// <summary>角色正在播放处决受击者的倒地或起身动作，供持剑姿势跟随受击轨道。</summary>
    public bool IsExecutionVictim { get; private set; }
    /// <summary>处决期间的角色根物体世界位置，配套动画可通过根位移更新此位置。</summary>
    private Vector3 executionPosition;
    /// <summary>处决开始时模型的局部位置，避免Timeline把模型与角色碰撞体分离。</summary>
    private Vector3 executionModelPosition;
    /// <summary>处决期间的模型世界朝向，配套动画可通过根旋转更新此朝向。</summary>
    private Quaternion executionRotation;
    /// <summary>处决前刚体是否为运动学；结束或中断后恢复原配置。</summary>
    private bool executionWasKinematic;
    /// <summary>本次处决是否跟随配套动画的根位移和根旋转。</summary>
    private bool executionUsesRootMotion;
    /// <summary>处决开始前Animator的根运动设置，结束或中断时恢复。</summary>
    private bool executionPreviousRootMotion;
    // 定义委托类型,能挂到它上面的方法，必须是无参、无返回的
    public delegate void OnActionDelegate();
    /// <summary>保留原交互事件；ActorManager登记DoAction，玩家控制器确认请求后通过InvokeInteraction执行监听方法。</summary>
    public event OnActionDelegate OnAction;

    /// <summary>缓存角色共用组件；玩家和敌人控制器提前指定PI，旧场景未指定时读取已启用的输入组件。</summary>
    protected virtual void Awake()
    {
        actorManager = GetComponent<ActorManager>();
        // 兜底：兼容没有按标签区分或没有对应输入组件的旧场景
        if (PI == null)
        {
            UserInputInterface[] inputs = GetComponents<UserInputInterface>();
            foreach (var input in inputs)
            {
                if (input.enabled)
                {
                    PI = input;
                    break;
                }
            }
        }

        // 从子物体 PlayerModel 上获取 Animator 动画组件
        animator = PlayerModel.GetComponent<Animator>();
        playerRigidbody = GetComponent<Rigidbody>();
        if (this is PlayerController && CompareTag("Player") && playerRigidbody != null)
            playerRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        collider = GetComponent<CapsuleCollider>();
    }

    /// <summary>共用角色每帧只更新动画、朝向和普通移动；玩家和敌人控制器分别覆盖Update，先处理各自操作。</summary>
    protected virtual void Update()
    {
        if (IsExecuting || IsDead || gameObject.CompareTag("TreasureBox")) return;
        UpdateCommonMovement();
    }

    /// <summary>由OnGroundSensor在每次物理检测后更新当前脚下承重面的世界法线。</summary>
    internal void SetGroundSurfaceNormal(Vector3 normal)
    {
        groundSurfaceNormal = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
    }

    /// <summary>Unity按固定的物理时间步调用，把已计算的速度和根运动位移交给刚体；角色实际的位置移动由这里执行。</summary>
    protected virtual void FixedUpdate()
    {
        if (IsExecuting) return;
        if (rollRecoveryDeceleration > 0f && CheckState("Roll"))
            moveSpeedVector = Vector3.MoveTowards(moveSpeedVector, Vector3.zero, rollRecoveryDeceleration * Time.fixedDeltaTime);

        // 仅在存在非零动画根运动位移时才推进刚体坐标，避免常规走跑时无意义触发刚体坐标瞬移覆盖而打断帧间插值。
        if (deltaPosition.sqrMagnitude > 0f)
            playerRigidbody.position += deltaPosition;

        Vector3 appliedMove = moveSpeedVector;
        float verticalVelocity = playerRigidbody.linearVelocity.y;
        bool groundedLocomotion = !jumpTakingOff
                               && thrustVector.y <= 0.001f
                               && animator != null
                               && animator.GetBool("IsGround")
                               && !CheckState("Roll");
        if (groundedLocomotion)
        {
            if (appliedMove.sqrMagnitude > 0.0001f)
            {
                // 将水平移动速度沿脚下坡面切向投影，使角色上下楼梯斜坡时顺坡面平顺移动，不水平顶撞坡面也不在下坡时腾空。
                Vector3 projected = Vector3.ProjectOnPlane(appliedMove, groundSurfaceNormal);
                if (projected.sqrMagnitude > 0.0001f)
                    appliedMove = projected.normalized * appliedMove.magnitude;
            }
            // 抑制地面石板微小倒角把刚体向上弹起引发误入下落状态，同时保留坡面上行分量与贴地重力。
            verticalVelocity = Mathf.Min(verticalVelocity, appliedMove.y);
            if (appliedMove.y > 0.001f)
                verticalVelocity = appliedMove.y;
        }

        // 直接设置刚体的速度，改变移动方向，同时加上跳跃或动作时的推力向量
        playerRigidbody.linearVelocity = new Vector3(appliedMove.x, verticalVelocity, appliedMove.z) + thrustVector;
        // 推力向量只在一帧内生效，下一帧就清零
        thrustVector = Vector3.zero;
        deltaPosition = Vector3.zero;
    }

    /// <summary>导演开始处决时对齐角色、清除旧动作并暂时使用运动学刚体。</summary>
    public void BeginExecution(Vector3 position, Quaternion rotation, bool useRootMotion = false, bool isVictim = false)
    {
        IsExecuting = true;
        IsExecutionVictim = isVictim;
        executionUsesRootMotion = useRootMotion;
        executionPreviousRootMotion = animator.applyRootMotion;
        if (executionUsesRootMotion) animator.applyRootMotion = true;
        // Lock=true同时让EnemyController取消追击和旧攻击，此时刚体尚未切换为运动学。
        IssueBool("Lock", true);
        moveSpeedVector = thrustVector = deltaPosition = Vector3.zero;
        executionWasKinematic = playerRigidbody.isKinematic;
        if (!executionWasKinematic)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
        playerRigidbody.isKinematic = true;
        playerRigidbody.position = transform.position = executionPosition = position;
        PlayerModel.transform.rotation = executionRotation = rotation;
        executionModelPosition = PlayerModel.transform.localPosition;
        PI.inputEnabled = false;
        animator.SetFloat("Forward", 0);
        animator.SetFloat("Right", 0);
        animator.SetBool("Defense", false);
        int defenseLayer = animator.GetLayerIndex("Defense");
        if (defenseLayer >= 0) animator.SetLayerWeight(defenseLayer, 0);
        if (this is PlayerController player) player.CancelShieldGuard();
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(parameter.nameHash);
        actorManager.weaponManager.WeaponDisable();
    }

    /// <summary>动画更新后同步处决位置与朝向，使模型与父物体碰撞体保持一致。</summary>
    private void LateUpdate()
    {
        if (!IsExecuting) return;
        transform.position = executionPosition;
        if (executionUsesRootMotion) playerRigidbody.position = executionPosition;
        PlayerModel.transform.localPosition = executionModelPosition;
        PlayerModel.transform.rotation = executionRotation;
    }

    /// <summary>处决自然结束或被停止时恢复刚体、接地参数与地面状态机，并立即同步求值一次Animator以防Fixed更新模式下延迟触发OnGroundEnter清掉后续半血强化或追击动作。</summary>
    public void EndExecution()
    {
        if (!IsExecuting) return;
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask != 0
            && Physics.Raycast(executionPosition + Vector3.up * 1.05f, Vector3.down, out RaycastHit floorHit, 1.45f, groundMask, QueryTriggerInteraction.Ignore)
            && floorHit.normal.y >= 0.55f
            && floorHit.point.y > executionPosition.y)
        {
            executionPosition.y = floorHit.point.y;
        }

        transform.position = playerRigidbody.position = executionPosition;
        PlayerModel.transform.localPosition = executionModelPosition;
        PlayerModel.transform.rotation = executionRotation;
        playerRigidbody.isKinematic = executionWasKinematic;
        if (!playerRigidbody.isKinematic)
        {
            playerRigidbody.useGravity = true;
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.WakeUp();
        }
        if (executionUsesRootMotion) animator.applyRootMotion = executionPreviousRootMotion;
        executionUsesRootMotion = false;
        moveSpeedVector = thrustVector = deltaPosition = Vector3.zero;
        IsExecuting = false;
        IsExecutionVictim = false;
        IssueBool("Lock", false);
        PI.inputEnabled = actorManager.stateManager.HP > 0 && !IsDead;
        if (PI.inputEnabled)
        {
            isMovementLocked = false;
            animator.SetBool("IsGround", true);
            if (this is GreatswordEnemyController greatsword)
            {
                greatsword.PrepareExecutionGroundRecovery();
            }
            string groundState = this is GreatswordEnemyController ? "Base Layer.Ground" : "Base Layer.LocalMotion.Ground";
            animator.Play(groundState, 0, 0f);
            animator.Update(0f);
            OnGroundEnter();
        }
    }

    /// <summary>
    /// 根据PI中已有的移动方向更新走跑动画、调整模型朝向，并计算普通移动速度。
    /// 玩家的方向由输入代理提供，敌人的方向由EnemyController计算并交给EnemyInput保存。
    /// 本方法只准备动画、模型朝向和moveSpeedVector，不把移动速度或位移写入刚体，因此不会直接改变角色的刚体位置。
    /// FixedUpdate随后读取这些已准备的数据并应用到刚体；两个方法不是各移动一次。本方法也不读取原始按键。
    /// </summary>
    protected void UpdateCommonMovement()
    {
        UpdateAnimatorMovement(); // 更新走跑动画参数。
        UpdateModelRotation(); // 调整视觉模型朝向，不移动刚体位置。
        UpdateMovementVelocity(); // 计算并保存普通移动速度，交给FixedUpdate使用。
    }

    /// <summary>
    /// 更新走跑动画参数；攻击及其过渡期间保持Forward/Right为零，其余时候区分锁定与非锁定状态。
    /// </summary>
    protected virtual void UpdateAnimatorMovement()
    {
        // 角色正在攻击或过渡到攻击：方向输入只用于转向，不推动走跑动画。
        if (IsInAttackState())
        {
            // 玩家从地面走跑过渡到攻击的混合期内，保持Ground混合树当前的步态参数不变，
            // 避免Ground在交叉淡入攻击的同时先把迈开的双腿拉回站立待机（Walk->Idle->Attack）造成顿挫。
            if (this is PlayerController && animator.IsInTransition(0) &&
                animator.GetCurrentAnimatorStateInfo(0).IsName("Ground"))
            {
                return;
            }
            animator.SetFloat("Forward", 0);
            animator.SetFloat("Right", 0);
            return;
        }

        float gaitMultiplier = GetAnimatorGaitMultiplier();
        if (cameraController.LockState == false)
        {
            // 非锁定状态：Forward 表示移动步态档位（走=1，跑=2），Right 保持为 0；超重时倍率已按慢走处理。
            // 玩家改用快速线性推进（约0.18秒内升至满跑），避免输入已在0.15秒满速而动画Forward仍在慢速Lerp滞后导致起步滑步。
            float targetSpeed = PI.DirectionMagnitude * gaitMultiplier;
            float nextForward = this is PlayerController
                ? Mathf.MoveTowards(animator.GetFloat("Forward"), targetSpeed, 11f * Time.deltaTime)
                : Mathf.Lerp(animator.GetFloat("Forward"), targetSpeed, 2 * Time.deltaTime);
            animator.SetFloat("Forward", nextForward);
            animator.SetFloat("Right", 0);
        }
        else
        {
            // 锁定状态：将世界坐标输入转换为本地相对方向，分别驱动 Forward / Right
            Vector3 localDirectionVector = transform.InverseTransformVector(PI.DirectionVector);
            float targetForward = localDirectionVector.z * gaitMultiplier;
            // 左槽共持镜像整个Ground姿势，混合树横轴也要反向选片，实际移动方向不变。
            float mirrorDirection = actorManager.weaponManager.TwoHandSide == "L" ? -1f : 1f;
            float targetRight = localDirectionVector.x * gaitMultiplier * mirrorDirection;
            if (this is PlayerController)
            {
                float step = 11f * Time.deltaTime;
                animator.SetFloat("Forward", Mathf.MoveTowards(animator.GetFloat("Forward"), targetForward, step));
                animator.SetFloat("Right", Mathf.MoveTowards(animator.GetFloat("Right"), targetRight, step));
            }
            else
            {
                animator.SetFloat("Forward", Mathf.Lerp(animator.GetFloat("Forward"), targetForward, 2 * Time.deltaTime));
                animator.SetFloat("Right", Mathf.Lerp(animator.GetFloat("Right"), targetRight, 2 * Time.deltaTime));
            }
        }
    }

    /// <summary>
    /// 更新模型朝向：非锁定时跟随输入方向，锁定时面向锁定目标（翻滚/跳跃时面向移动方向）
    /// </summary>
    protected virtual void UpdateModelRotation()
    {
        if (cameraController.LockState == false)
        {
            // 当输入被禁用（比如正在开箱子）时，不执行下面的转向代码，模型朝向保持不变。
            if (PI.inputEnabled == true)
            {
                // 模型朝向控制
                // 防止输入为 0 时 Vector3.zero 导致 Unity 警告
                if (PI.DirectionMagnitude > 0.01f)
                {
                    // 在两个方向向量之间，沿着球面最短路径进行插值，使旋转过渡更自然
                    Vector3 targetForward = Vector3.Slerp(PlayerModel.transform.forward, PI.DirectionVector, 10 * Time.deltaTime);
                    PlayerModel.transform.forward = targetForward;
                }
            }
        }
        else
        {
            if (this is PlayerController && UpdateSpecialAttackFacing(Time.deltaTime)) return;

            if (this is PlayerController && animator.IsInTransition(0) &&
                animator.GetCurrentAnimatorStateInfo(0).IsName("Roll") && animator.GetNextAnimatorStateInfo(0).IsName("Ground"))
            {
                float blend = Mathf.SmoothStep(0f, 1f, animator.GetAnimatorTransitionInfo(0).normalizedTime);
                PlayerModel.transform.rotation = Quaternion.Slerp(rollFacing, Quaternion.LookRotation(transform.forward), blend);
                return;
            }

            // 没有翻滚和跳跃时人物面向锁定的目标
            if (trackDirection == false)
            {
                PlayerModel.transform.forward = transform.forward;
            }
            else
            {
                // 速度过小时向前滚
                if (moveSpeedVector.sqrMagnitude > 0.01f)
                {
                    PlayerModel.transform.forward = moveSpeedVector;
                }
            }
        }
    }

    /// <summary>锁定时，让玩家的特殊攻击在出刀前平滑转向目标。只调整模型水平朝向。</summary>
    private bool UpdateSpecialAttackFacing(float deltaTime)
    {
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        if (!UsesSpecialAttackFacing(current) && !UsesSpecialAttackFacing(next)) return false;
        if (!cameraController.TryGetLockedTargetPosition(out Vector3 target)) return true;

        Transform model = PlayerModel.transform;
        Vector3 direction = target - model.position;
        direction.y = 0;
        if (direction.sqrMagnitude > 0.0001f)
        {
            // 出刀前留给转身的时间较短，用锁定转速的两倍平滑跟上，避免直接跳到目标角度。
            Quaternion facing = Quaternion.LookRotation(direction);
            model.rotation = Quaternion.RotateTowards(model.rotation, facing, 2f * cameraController.LockRotateSpeed * deltaTime);
            trackDirection = false;
        }
        return true;
    }

    /// <summary>列出按锁定目标转向的特殊攻击状态，左右手跳劈与不同持握共用。</summary>
    private static bool UsesSpecialAttackFacing(AnimatorStateInfo state)
    {
        return state.IsName("JumpAttack") || state.IsName("JumpAttackLeft") || state.IsName("JumpHeavyAttack") ||
            state.IsName("JumpHeavyLand") ||
            state.IsName("RollAttack") || state.IsName("BackStepAttack") || state.IsName("RunAttack") ||
            state.IsName("HeavyAttackWindup") ||
            state.IsName("HeavyAttack") || state.IsName("GuardCounter");
    }

    /// <summary>
    /// 跳重沿起跳方向移动并在落地后减速。其余攻击清除走路速度，普通移动继续按输入更新。
    /// </summary>
    private void UpdateMovementVelocity()
    {
        // 角色攻击期间仍读取方向来转向，但不把方向输入转换成普通走路速度。
        if (IsInAttackState())
        {
            // 跳重保留起跳方向和水平速度。接地后逐渐减速；玩家地面起手出刀时在短暂过渡期内平滑收掉走跑余速，消除按下攻击键瞬间的急停顿挫。
            AnimatorStateInfo movement = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (movement.IsName("JumpHeavyAttack")) return;
            if (movement.IsName("JumpHeavyLand"))
            {
                moveSpeedVector = Vector3.MoveTowards(moveSpeedVector, Vector3.zero, 18f * Time.deltaTime);
                return;
            }
            if (this is PlayerController)
            {
                // 跑攻剪辑首帧已带前冲根位移，较快交接；普通走路切入轻击时用缓和惯性滑过起手抬臂空窗，衔接挥刀跨步。
                float decel = movement.IsName("RunAttack") ? 22f : 10.5f;
                moveSpeedVector = Vector3.MoveTowards(moveSpeedVector, Vector3.zero, decel * Time.deltaTime);
                return;
            }
            moveSpeedVector = Vector3.zero;
            return;
        }

        // 只有当角色未被锁定时，才允许玩家输入实时改变速度
        if (isMovementLocked == false)
        {
            // 实时计算最终的移动速度向量：
            // 输入方向向量 (含平滑进度) * 基础步速 * 当前档位倍率（奔跑倍率或超重慢走倍率，见GetMoveMultiplier）
            float targetMultiplier = GetMoveMultiplier();
            if (this is PlayerController && PI.DirectionMagnitude > 0.001f)
            {
                // 玩家起步阶段让刚体实际推进倍率不超过当前动画混合树已迈开的步幅进度，避免身体先全速滑出而双脚尚未迈开；松键停步时仍立即按输入收速。
                float forwardParam = animator.GetFloat("Forward");
                float rightParam = animator.GetFloat("Right");
                float animGait = cameraController != null && cameraController.LockState
                    ? Mathf.Sqrt(forwardParam * forwardParam + rightParam * rightParam)
                    : Mathf.Abs(forwardParam);
                // Ground混合树中1圈对应走路速度（1倍MoveSpeed），2圈对应奔跑速度（RunSpeedMultiplier倍MoveSpeed）。
                float animSpeedScale = animGait <= 1f
                    ? animGait
                    : Mathf.Lerp(1f, RunSpeedMultiplier, Mathf.Clamp01(animGait - 1f));
                float syncedScale = Mathf.Min(PI.DirectionMagnitude * targetMultiplier, animSpeedScale);
                moveSpeedVector = (PI.DirectionVector / PI.DirectionMagnitude) * (MoveSpeed * syncedScale);
            }
            else
            {
                moveSpeedVector = PI.DirectionVector * MoveSpeed * targetMultiplier;
            }
        }
    }

    /// <summary>玩家控制器确认交互请求后调用，执行ActorManager已登记的OnAction监听方法。</summary>
    protected void InvokeInteraction()
    {
        OnAction.Invoke();
    }

    /// <summary>保留背包开合公共入口；共用角色默认不处理，玩家控制器覆盖该方法。</summary>
    public virtual bool TryToggleInventory()
    {
        return false;
    }

    /// <summary>保留关闭背包公共入口；共用角色默认不处理，玩家控制器覆盖该方法。</summary>
    public virtual bool TryCloseInventory()
    {
        return false;
    }

    /// <summary>共用角色默认不能打开背包；玩家控制器覆盖该方法并检查原有打开条件。</summary>
    public virtual bool CanOpenInventory()
    {
        return false;
    }

    /// <summary>共用角色默认不能使用背包道具；玩家控制器覆盖该方法并检查原有使用条件。</summary>
    public virtual bool CanUseItem()
    {
        return false;
    }

    /// <summary>清除角色缓存位移和刚体水平速度；玩家控制器在调用本方法后，再清理玩家输入。</summary>
    public virtual void ResetGameplayForInventory()
    {
        // 角色控制器清缓存位移，避免关背包后延续开包前的水平速度或Root Motion增量。
        moveSpeedVector = Vector3.zero;
        thrustVector = Vector3.zero;
        deltaPosition = Vector3.zero;
        // 清空 Rigidbody 的水平速度
        if (playerRigidbody != null)
        {
            Vector3 velocity = playerRigidbody.linearVelocity;
            playerRigidbody.linearVelocity = new Vector3(0, velocity.y, 0);
        }
    }

    /// <summary>
    /// 指定手必须有WeaponData才能触发轻击动画；没有背包或尚未记录初始装备的角色，只检查这一项。
    /// 背包记录好初始装备后，还要求该手装备的handEquipmentType为Weapon；双手持时只允许当前持握的装备槽攻击。
    /// </summary>
    public bool CanAttackWithHand(string side)
    {
        if (actorManager == null || actorManager.weaponManager == null || actorManager.weaponManager.GetWeaponData(side) == null)
            return false;
        string twoHandSide = actorManager.weaponManager.TwoHandSide;
        if (twoHandSide != null && side != twoHandSide) return false;
        InventoryManager inventory = actorManager.inventoryManager;
        if (inventory == null || !inventory.EquipmentInitialized) return true;
        EquipmentData item = inventory.GetHeldWeapon(side);
        return item != null && item.handEquipmentType == HandEquipmentType.Weapon;
    }

    /// <summary>指定手有可攻击的武器时，设置左右手参数并提交一次轻攻击；玩家和敌人各自判断何时允许调用。</summary>
    protected bool TryLightAttack(string side)
    {
        if (!CanAttackWithHand(side)) return false;
        animator.SetBool("L1R0", side == "L");
        animator.SetTrigger("Attack");
        return true;
    }

    /// <summary>读取装备负重档位。没有可用的背包时使用轻档。</summary>
    protected EquipLoadLevel CurrentLoadLevel
    {
        get
        {
            InventoryManager inventory = actorManager == null ? null : actorManager.inventoryManager;
            if (inventory == null) return EquipLoadLevel.Light;
            return inventory.LoadLevel;
        }
    }

    /// <summary>
    /// 返回当前刚体移动速度使用的倍率。
    /// 超重时奔跑输入不生效（run按键按未按处理），普通移动乘慢走倍率；
    /// 其余档位按奔跑键乘奔跑倍率，不按奔跑键时返回1保持原速。
    /// </summary>
    protected virtual float GetMoveMultiplier()
    {
        if (CurrentLoadLevel == EquipLoadLevel.Overloaded) return overloadedWalkMultiplier;
        return PI.run ? RunSpeedMultiplier : 1.0f;
    }

    /// <summary>返回驱动Ground混合树步态圈层的目标半径（默认等于移动速度倍率；玩家奔跑固定映射到混合树第2圈）。</summary>
    protected virtual float GetAnimatorGaitMultiplier()
    {
        return GetMoveMultiplier();
    }

    /// <summary>按负重档位读取对应的翻滚前进速度；实际数值使用当前组件在Inspector中保存的配置。</summary>
    private float GetRollForwardSpeed(EquipLoadLevel level)
    {
        if (level == EquipLoadLevel.Light) return lightRollSpeed;
        if (level == EquipLoadLevel.Medium) return mediumRollSpeed;
        return heavyRollSpeed;
    }

    /// <summary>按负重档位读取翻滚起身播放倍率。</summary>
    private float GetRollRecoverySpeed(EquipLoadLevel level)
    {
        if (level == EquipLoadLevel.Light) return lightRollAnimationSpeed;
        if (level == EquipLoadLevel.Medium) return mediumRollAnimationSpeed;
        return heavyRollAnimationSpeed;
    }

    /// <summary>停止普通移动并清除刚体水平速度；保留纵向速度、动画根运动和推力，供敌人暂停追击或停用控制器时调用。</summary>
    protected void StopOrdinaryMovement()
    {
        moveSpeedVector = Vector3.zero;
        if (playerRigidbody.isKinematic) return;
        Vector3 velocity = playerRigidbody.linearVelocity;
        playerRigidbody.linearVelocity = new Vector3(0, velocity.y, 0);
    }

    /// <summary>清除尚未交给刚体的攻击推力和根运动；敌人取消攻击后调用，避免下一次物理更新仍向前冲。</summary>
    protected void ClearAttackMotion()
    {
        thrustVector = Vector3.zero;
        deltaPosition = Vector3.zero;
    }

    // 检查 Animator 当前正在播放的动画状态，是否是指定的那个状态
    /// <summary>只检查指定层当前播放的状态；伤害、无敌和动画位移仍使用当前状态，不提前算入过渡目标。</summary>
    public bool CheckState(string stateName, string layerName = "Base Layer")
    {
        int layerIndex = animator.GetLayerIndex(layerName);
        return animator.GetCurrentAnimatorStateInfo(layerIndex).IsName(stateName);
    }

    /// <summary>只检查当前动画的标签，供武器管理器选择本次造成伤害的手。</summary>
    public bool CheckStateTag(string tagName, string layerName = "Base Layer")
    {
        int layerIndex = animator.GetLayerIndex(layerName);
        return animator.GetCurrentAnimatorStateInfo(layerIndex).IsTag(tagName);
    }

    /// <summary>检查角色及输入组件可用、角色存活且没有暂停、处决或Timeline限制；各动作另外检查所需动画状态。</summary>
    public bool CanProcessActions()
    {
        return CanProcessActionWithLockedInput() && PI.inputEnabled;
    }

    /// <summary>检查共用动作许可。调用者须另外确认当前状态是否允许在普通输入锁定期间接招。</summary>
    protected bool CanProcessActionWithLockedInput()
    {
        return isActiveAndEnabled && PI.isActiveAndEnabled && Time.timeScale > 0 &&
            !IsDead && actorManager.stateManager.HP > 0 && !IsExecuting &&
            !animator.GetBool("Lock") && !actorManager.directorManager.BlocksActorActions();
    }

    /// <summary>稳定站地，或玩家在落地和翻滚起身时混入Ground，允许地面操作。</summary>
    public bool IsInGroundState()
    {
        int baseLayer = animator.GetLayerIndex("Base Layer");
        if (baseLayer < 0) return false;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(baseLayer);
        bool isGround = current.IsName("Ground");
        if (!animator.IsInTransition(baseLayer)) return isGround;
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(baseLayer);
        // 开始混入Ground后即可接动作，前提是角色已经接地。
        bool recovering = current.IsName("Jump") || current.IsName("Land") ||
            (this is PlayerController && current.IsName("Roll"));
        return next.IsName("Ground") && (isGround || (recovering && animator.GetBool("IsGround")));
    }

    /// <summary>
    /// 判断Base Layer当前状态或正在过渡到的状态是否带AttackTagR/AttackTagL标签。
    /// 移动更新、玩家轻击和装备切换共用这个判断，不保存另一份攻击状态；Animator或Base Layer缺失时返回false。
    /// </summary>
    public bool IsInAttackState()
    {
        if (animator == null) return false;
        int baseLayer = animator.GetLayerIndex("Base Layer");
        if (baseLayer < 0) return false;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(baseLayer);
        if (current.IsTag("AttackTagR") || current.IsTag("AttackTagL")) return true;

        // 角色尚在Ground或另一状态，但已开始过渡到攻击：角色控制器也按攻击规则限制走路和其他动作。
        if (!animator.IsInTransition(baseLayer)) return false;
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(baseLayer);
        return next.IsTag("AttackTagR") || next.IsTag("AttackTagL");
    }

    /// <summary>起跳推力提交或上升期间忽略尚未脱离的地面接触，避免立即返回Ground。</summary>
    private bool jumpTakingOff;

    /// <summary>缓存起跳方向上胶囊体可能碰到的实体障碍。</summary>
    private readonly Collider[] jumpContacts = new Collider[16];

    /// <summary>贴着侧面障碍起跳时，只去掉朝障碍里挤的水平速度。</summary>
    private void RemoveBlockedJumpSpeed()
    {
        if (moveSpeedVector.sqrMagnitude == 0f) return;

        Bounds bounds = collider.bounds;
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        Vector3 axis = Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
        Vector3 step = moveSpeedVector.normalized * 0.05f;
        Vector3 center = bounds.center + step;
        int count = gameObject.scene.GetPhysicsScene().OverlapCapsule(center - axis, center + axis,
            radius, jumpContacts, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider obstacle = jumpContacts[i];
            if (obstacle.attachedRigidbody == playerRigidbody || Physics.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer) ||
                Physics.GetIgnoreCollision(collider, obstacle)) continue;
            if (!Physics.ComputePenetration(collider, collider.transform.position + step, collider.transform.rotation,
                obstacle, obstacle.transform.position, obstacle.transform.rotation, out Vector3 outward, out _) ||
                Mathf.Abs(outward.y) >= 0.5f) continue;

            Vector3 horizontal = new Vector3(outward.x, 0f, outward.z).normalized;
            moveSpeedVector -= horizontal * Mathf.Min(0f, Vector3.Dot(moveSpeedVector, horizontal));
        }
    }

    // Message 处理模块
    /// <summary>进入完整跳跃动画时锁住水平移动，并立即提交一次起跳速度。</summary>
    public void OnJumpEnter()
    {
        if (CompareTag("Player"))
        {
            collider.material = FrictionZero;
            RemoveBlockedJumpSpeed();
        }
        PI.inputEnabled = false;
        isMovementLocked = true;
        trackDirection = true;
        jumpTakingOff = true;
        animator.SetBool("IsGround", false);
        thrustVector = new Vector3(0, JumpVelocity, 0);
    }

    public void OnRollEnter()
    {
        PI.inputEnabled = false;
        isMovementLocked = true;
        rollRecoveryDeceleration = 0f;
        rollLoadLevel = CurrentLoadLevel;
        Vector3 rollDirection = rollRequestDirection;
        rollRequestDirection = Vector3.zero;
        if (rollDirection != Vector3.zero)
        {
            // 前滚动画沿模型正面播放，起手时让模型朝向本次位移方向。
            PlayerModel.transform.forward = rollDirection;
        }
        else
        {
            rollDirection = moveSpeedVector.sqrMagnitude > 0.01f ? moveSpeedVector.normalized : PlayerModel.transform.forward;
        }
        rollFacing = Quaternion.LookRotation(rollDirection);
        // 按当前负重档位读取Inspector配置，设置本次翻滚的前进速度。
        // 翻滚期间锁定普通移动；玩家开始起身时由动画事件逐步收掉前滚速度。
        moveSpeedVector = rollDirection * GetRollForwardSpeed(rollLoadLevel);
        float liftMultiplier = rollLoadLevel switch
        {
            EquipLoadLevel.Medium => mediumRollLiftMultiplier,
            EquipLoadLevel.Heavy => heavyRollLiftMultiplier,
            _ => 1f
        };
        thrustVector = Vector3.up * (RollVelocity * liftMultiplier);
        trackDirection = true;
    }

    /// <summary>玩家进入翻滚起身段时开始减速，并按本次翻滚的负重调整动画播放速度。</summary>
    internal void OnRollRecovery()
    {
        if (!CheckState("Roll") || animator.IsInTransition(0)) return;

        rollRecoveryDeceleration = moveSpeedVector.magnitude / 0.13f;
        animator.SetFloat("RollSpeed", GetRollRecoverySpeed(rollLoadLevel));
    }

    /// <summary>后跳进入时取消普通移动，后续位移由后跳速度曲线提供。</summary>
    public void OnJBackJumpEnter()
    {
        moveSpeedVector = Vector3.zero;
        PI.inputEnabled = false;
        isMovementLocked = true;
    }

    public void OnJBackJumpUpdate()
    {
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("BackStepAttack")) return;
        // 后跳速度来自当前动画的BackJumpVelocity曲线。
        thrustVector = PlayerModel.transform.forward * animator.GetFloat("BackJumpVelocity");
    }

    /// <summary>闪避或格挡转入攻击时停止翻滚后跳水平速度并恢复输入；地面直接起手跑攻保留短暂平滑收速，避免切入瞬间急停。</summary>
    public void OnSpecialAttackEnter()
    {
        if (this is not PlayerController || !animator.GetCurrentAnimatorStateInfo(0).IsName("Ground"))
            moveSpeedVector = Vector3.zero;
        thrustVector = Vector3.up * thrustVector.y;
        PI.inputEnabled = !IsDead && !IsExecuting && !animator.GetBool("Lock");
    }

    /// <summary>传感器接地时更新动画；起跳尚在上升且未离地时不提前结束跳跃。</summary>
    public void IsGround()
    {
        if (jumpTakingOff && (thrustVector.y > 0 || playerRigidbody.linearVelocity.y > 0)) return;
        jumpTakingOff = false;
        animator.SetBool("IsGround", true);
    }

    /// <summary>传感器确认离地后，下一次接地可以正常结束跳跃。</summary>
    public void IsNotGround()
    {
        jumpTakingOff = false;
        animator.SetBool("IsGround", false);
    }

    /// <summary>跳重接地时沿用下劈的碰撞窗口，直到落地剪辑关窗。</summary>
    public void OnJumpHeavyLandEnter()
    {
        actorManager.weaponManager.WeaponEnable();
    }

    /// <summary>空中跳重接自己的落地段时保持刀路连续，被其他动作打断时立即关闭伤害。</summary>
    public void OnJumpHeavyAirExit()
    {
        var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (!state.IsName("JumpHeavyLand")) actorManager.weaponManager.WeaponDisable();
    }

    /// <summary>进入落地动作时停止空中水平速度并关闭武器伤害。</summary>
    public void OnLandEnter()
    {
        moveSpeedVector = Vector3.zero;
        actorManager.weaponManager.WeaponDisable();
    }

    // 挂载在 Animator 的 Ground 状态的 FSMOnEnter 上
    /// <summary>进入Ground时恢复普通移动和摩擦力；死亡、处决、Timeline锁或打开的背包仍保持输入关闭。</summary>
    public void OnGroundEnter()
    {
        if (CompareTag("Player"))
        {
            animator.ResetTrigger("JumpHeavyAttack");
            animator.ResetTrigger("HeavyAttack");
            animator.ResetTrigger("HeavyAttackRelease");
            animator.ResetTrigger("HeavyAttackCancel");
            animator.ResetTrigger("GuardCounter");
            animator.ResetTrigger("RunAttack");
            animator.ResetTrigger("RollAttack");
            animator.ResetTrigger("RollAttackLate");
            animator.ResetTrigger("BackStepAttack");
            animator.ResetTrigger("BackStepAttackLate");
        }
        jumpTakingOff = false;
        rollRecoveryDeceleration = 0f;
        // Ground回调只能解除动作本身的输入限制，不能覆盖死亡、处决、Timeline锁或背包暂停。
        PI.inputEnabled = !IsDead && actorManager.stateManager.HP > 0 && !IsExecuting &&
            !animator.GetBool("Lock") && (actorManager.inventoryManager == null || !actorManager.inventoryManager.IsOpen);
        // 解除移动输入锁定
        isMovementLocked = false;
        // 设置刚体物理材质为正常摩擦力（FrictionOne），确保地面上移动稳定，不会随意滑动
        collider.material = FrictionOne;
        trackDirection = false;
    }

    public void OnGroundExit()
    {
        // 将物理材质设为无摩擦（FrictionZero），这样在空中与墙壁碰撞时不会被“粘”住
        collider.material = FrictionZero;
    }

    // 挂载在 Animator 的 Fall 状态的 FSMOnEnter 上
    // 玩家走下平台，或完整跳跃播完后仍未接地时，进入下落循环。
    public void OnFallEnter()
    {
        // 1. 禁用玩家输入，切断空中变向
        PI.inputEnabled = false;
        // 2. 开启空中移动锁
        // 核心作用：避免玩家跑下平台马上松开按键，因为离开了地面导致移动逻辑被切断而出现“垂直掉落”。
        isMovementLocked = true;
    }

    /// <summary>敌人进入单手第一段攻击时立即停止普通走路速度；玩家由UpdateMovementVelocity在起手混合期内平滑收速，消除出刀瞬间的急停顿挫。</summary>
    public void OnAttack1HandAEnter()
    {
        if (this is not PlayerController)
            moveSpeedVector = Vector3.zero;
    }

    // 删除 Attack 层后需要在 Ground 的 ClearSignals 中增加清除 Attack 信号, 避免累计
    public void OnAttack1HandAUpdate()
    {
        // 这里在 Attack1HandA 的 curves 中设置曲线
        thrustVector = PlayerModel.transform.forward * animator.GetFloat("AttackVelocity");
    }

    /// <summary>
    /// Animator退出攻击时，FSMOnExit通过OnAttackExit消息调用角色控制器的同名方法。
    /// PlayerController没有重写此方法，玩家直接使用这里的实现，只关闭武器伤害碰撞体。
    /// EnemyController重写了此方法，敌人先调用这里关闭碰撞体，再进入攻击后的等待。
    /// </summary>
    public virtual void OnAttackExit()
    {
        // 角色控制器向模型发送WeaponDisable消息，让模型上的WeaponManager关闭左右手伤害碰撞体。
        PlayerModel.SendMessage("WeaponDisable");
    }

    public void OnHitEnter()
    {
#if UNITY_EDITOR
        BossAttackAudit.HitEntered(actorManager);
#endif
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
        PlayerModel.SendMessage("WeaponDisable");
    }

    public void OnBlockEnter()
    {
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
    }

    // 避免死亡时仍然有速度
    public void OnDieEnter()
    {
        if (this is PlayerController player) player.CancelShieldGuard();
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
        PlayerModel.SendMessage("WeaponDisable");
    }

    public void OnStunnedEnter()
    {
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
    }

    public void OnCounterBackEnter()
    {
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
    }

    public void OnExecuteEnter()
    {
        PI.inputEnabled = false;
        moveSpeedVector = Vector3.zero;
        PlayerModel.SendMessage("WeaponDisable");
    }

    /// <summary>接收模型传来的根位移，为玩家地面攻击累计水平位移。</summary>
    public virtual void OnUpdateRootMotion(Vector3 _deltaPosition)
    {
        if (IsExecuting)
        {
            if (executionUsesRootMotion)
            {
                // 把处决动画的水平位移交给父物体；运动学刚体期间主动检测墙壁与家具障碍，防止起身退步把敌人推进长椅或墙体内部导致寻路失效。
                Vector3 executionDelta = _deltaPosition;
                executionDelta.y = 0;
                float stepDistance = executionDelta.magnitude;
                if (stepDistance > 0.0001f)
                {
                    Vector3 stepDirection = executionDelta / stepDistance;
                    float bodyRadius = collider != null ? Mathf.Max(0.25f, collider.radius * 0.9f) : 0.35f;
                    int obstacleMask = LayerMask.GetMask("Ground", "Obstacle");
                    Vector3 probeOrigin = executionPosition + Vector3.up * 0.95f;
                    if (Physics.SphereCast(probeOrigin, bodyRadius, stepDirection, out RaycastHit hit, stepDistance + 0.08f, obstacleMask, QueryTriggerInteraction.Ignore)
                        && hit.normal.y < 0.55f)
                    {
                        stepDistance = Mathf.Max(0f, hit.distance - 0.08f);
                        executionDelta = stepDirection * stepDistance;
                    }
                }
                executionPosition += executionDelta;
                executionRotation *= animator.deltaRotation;
            }
            return;
        }
        // 单手和双手地面攻击都使用动画根位移，竖直方向仍由刚体决定。
        if (CompareTag("Player") && CanProcessActions() && IsInAttackState())
        {
            Vector3 attackDelta = _deltaPosition;
            attackDelta.y = 0;
            // 仅保留沿角色模型正前方的进退根位移，滤掉剪辑自带的侧向偏摆（如单手轻击第三段向左横移0.37米导致刀路偏离正前方目标）。
            Vector3 modelForward = Vector3.ProjectOnPlane(PlayerModel.transform.forward, Vector3.up);
            if (modelForward.sqrMagnitude > 0.0001f)
            {
                modelForward.Normalize();
                attackDelta = modelForward * Vector3.Dot(attackDelta, modelForward);
            }
            // 后撤攻击的源剪辑前冲近四米，减半后仍能补回后跳拉开的距离。
            if (CheckState("BackStepAttack") || animator.GetNextAnimatorStateInfo(0).IsName("BackStepAttack"))
                attackDelta *= 0.5f;
            deltaPosition += attackDelta;
            return;
        }
        // 检查条件的作用: 玩家推摇杆的日常移动（如跑步）会和 Root Motion 叠加，导致速度翻倍或失控。
        // 所以这里只允许特定的攻击动作接管 Root Motion，保证跑步等日常移动的速度正常。
        if (CheckState("Attack1HandC"))
        {
            // OnUpdateRootMotion基于动画渲染帧（Update）, 往往比物理运算帧（FixedUpdate）执行得更快、次数更多, 所以用+=
            deltaPosition += _deltaPosition;
        }
    }

    /// <summary>角色管理器提交受击、弹反硬直、格挡或死亡触发器；敌人重写此方法，在提交动画前取消旧动作。</summary>
    public virtual void IssueTrigger(string triggerName)
    {
        animator.SetTrigger(triggerName);
    }

    /// <summary>角色管理器设置动画布尔参数；敌人重写此方法，在Timeline设置Lock时立即取消旧动作。</summary>
    public virtual void IssueBool(string boolName, bool value)
    {
        animator.SetBool(boolName, value);
    }

    // 旧的情况下 Jump -> Fall 会调用这个函数把水平速度清0，故删除，采用 OnGroundEnter 来判断
    /*public void OnJumpExit()
    {
        PI.inputEnabled = true;
        isMovementLocked = false;
    }*/
}
