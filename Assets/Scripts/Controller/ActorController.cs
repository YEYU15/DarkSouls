using System;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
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
    /// <summary>进入翻滚动画时施加的纵向速度增量。</summary>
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
    /// <summary>轻档翻滚动画的播放速度，1.15表示比原速快15%。</summary>
    public float lightRollAnimationSpeed = 1.15f;
    /// <summary>中档翻滚动画的播放速度，1表示原速。</summary>
    public float mediumRollAnimationSpeed = 1.0f;
    /// <summary>重档翻滚动画的播放速度，0.85表示比原速慢15%。</summary>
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
    /// <summary>跳跃、翻滚时的推力向量（用于施加一个向上的力，模拟跳跃、翻滚效果）</summary>
    private Vector3 thrustVector;
    /// <summary>本次物理更新前累计的动画根运动位移，应用后清零。</summary>
    private Vector3 deltaPosition;

    /// <summary>锁定角色移动输入，禁止玩家方向/奔跑覆盖 moveSpeedVector（用于跳跃、翻滚、后跳、下落等动画接管移动的状态）</summary>
    protected bool isMovementLocked = false;
    /// <summary>使锁定时翻滚和跳跃能朝向正常的方向</summary>
    private bool trackDirection = false;
    /// <summary>禁止空中攻击</summary>
    protected bool canAttack;

    /// <summary>左手当前是否能按盾牌处理，影响防御与前臂修正；双手持时为false，恢复单手后根据左手装备恢复。</summary>
    public bool leftIsShield = true;
    /// <summary>角色死亡标记；角色控制器据此停止普通动作和拒绝打开背包。</summary>
    public bool IsDead = false;
    /// <summary>本角色正在参与处决或背刺；双方都停止输入和普通运动，并免疫碰撞伤害。</summary>
    public bool IsExecuting { get; private set; }
    /// <summary>处决期间固定的角色根物体世界位置。</summary>
    private Vector3 executionPosition;
    /// <summary>处决开始时模型的局部位置，避免Timeline把模型与角色碰撞体分离。</summary>
    private Vector3 executionModelPosition;
    /// <summary>处决期间固定的模型世界朝向，防止锁定镜头或根运动再次转向。</summary>
    private Quaternion executionRotation;
    /// <summary>处决前刚体是否为运动学；结束或中断后恢复原配置。</summary>
    private bool executionWasKinematic;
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
        collider = GetComponent<CapsuleCollider>();
    }

    /// <summary>共用角色每帧只更新动画、朝向和普通移动；玩家和敌人控制器分别覆盖Update，先处理各自操作。</summary>
    protected virtual void Update()
    {
        if (IsExecuting || IsDead || gameObject.CompareTag("TreasureBox")) return;
        UpdateCommonMovement();
    }

    /// <summary>Unity按固定的物理时间步调用，把已计算的速度和根运动位移交给刚体；角色实际的位置移动由这里执行。</summary>
    protected virtual void FixedUpdate()
    {
        if (IsExecuting) return;
        // 刚体（Rigidbody）在物理世界中瞬间移动到了新位置。
        // 物理引擎自动把这个新位置“写入”了同物体的 Transform.position。
        // Transform 位置变了，子物体也就跟着一起移动了。
        playerRigidbody.position += deltaPosition;
        // 直接设置刚体的速度，改变水平移动，同时加上跳跃时的推力向量
        playerRigidbody.linearVelocity = new Vector3(moveSpeedVector.x, playerRigidbody.linearVelocity.y, moveSpeedVector.z) + thrustVector;
        // 推力向量只在一帧内生效，下一帧就清零
        thrustVector = Vector3.zero;
        deltaPosition = Vector3.zero;
    }

    /// <summary>导演管理器开始处决时对齐角色，清除旧攻击与速度，并将刚体暂时设为运动学以固定位置。</summary>
    public void BeginExecution(Vector3 position, Quaternion rotation)
    {
        IsExecuting = true;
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
        canAttack = false;
        animator.SetFloat("Forward", 0);
        animator.SetFloat("Right", 0);
        animator.SetBool("Defense", false);
        int defenseLayer = animator.GetLayerIndex("Defense");
        if (defenseLayer >= 0) animator.SetLayerWeight(defenseLayer, 0);
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(parameter.nameHash);
        actorManager.weaponManager.WeaponDisable();
    }

    /// <summary>Unity在动画更新后调用，处决期间保持根物体位置、模型位置和朝向；骨骼动画照常播放。</summary>
    private void LateUpdate()
    {
        if (!IsExecuting) return;
        transform.position = executionPosition;
        PlayerModel.transform.localPosition = executionModelPosition;
        PlayerModel.transform.rotation = executionRotation;
    }

    /// <summary>处决自然结束或被停止时恢复刚体与动作；致死目标保持输入关闭，随后由ActorManager进入原死亡流程。</summary>
    public void EndExecution()
    {
        if (!IsExecuting) return;
        transform.position = playerRigidbody.position = executionPosition;
        PlayerModel.transform.localPosition = executionModelPosition;
        PlayerModel.transform.rotation = executionRotation;
        playerRigidbody.isKinematic = executionWasKinematic;
        moveSpeedVector = thrustVector = deltaPosition = Vector3.zero;
        IsExecuting = false;
        IssueBool("Lock", false);
        PI.inputEnabled = actorManager.stateManager.HP > 0 && !IsDead;
        if (PI.inputEnabled)
        {
            isMovementLocked = false;
            canAttack = true;
            animator.CrossFadeInFixedTime("Base Layer.LocalMotion.Ground", 0.1f, 0);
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
    private void UpdateAnimatorMovement()
    {
        // 角色正在攻击或过渡到攻击：方向输入只用于转向，不推动走跑动画。
        if (IsInAttackState())
        {
            animator.SetFloat("Forward", 0);
            animator.SetFloat("Right", 0);
            return;
        }

        if (cameraController.LockState == false)
        {
            // 非锁定状态：Forward 表示移动速度大小，Right 保持为 0；超重时倍率已按慢走处理
            float targetSpeed = PI.DirectionMagnitude * GetMoveMultiplier();
            animator.SetFloat("Forward", Mathf.Lerp(animator.GetFloat("Forward"), targetSpeed, 2 * Time.deltaTime));
            animator.SetFloat("Right", 0);
        }
        else
        {
            // 锁定状态：将世界坐标输入转换为本地相对方向，分别驱动 Forward / Right
            Vector3 localDirectionVector = transform.InverseTransformVector(PI.DirectionVector);
            float targetForward = localDirectionVector.z * GetMoveMultiplier();
            float targetRight = localDirectionVector.x * GetMoveMultiplier();
            animator.SetFloat("Forward", Mathf.Lerp(animator.GetFloat("Forward"), targetForward, 2 * Time.deltaTime));
            animator.SetFloat("Right", Mathf.Lerp(animator.GetFloat("Right"), targetRight, 2 * Time.deltaTime));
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

    /// <summary>
    /// 攻击及其过渡期间清零普通走路速度，不影响攻击推力或根运动；其他移动锁仍保持原有速度。
    /// </summary>
    private void UpdateMovementVelocity()
    {
        // 角色攻击期间仍读取方向来转向，但不把方向输入转换成普通走路速度。
        if (IsInAttackState())
        {
            moveSpeedVector = Vector3.zero;
            return;
        }

        // 只有当角色未被锁定时，才允许玩家输入实时改变速度
        if (isMovementLocked == false)
        {
            // 实时计算最终的移动速度向量：
            // 输入方向向量 (含平滑进度) * 基础步速 * 当前档位倍率（奔跑倍率或超重慢走倍率，见GetMoveMultiplier）
            moveSpeedVector = PI.DirectionVector * MoveSpeed * GetMoveMultiplier();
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
    /// 背包记录好初始装备后，还要求该手装备的handEquipmentType为Weapon；双手持时不允许左手武器攻击。
    /// </summary>
    public bool CanAttackWithHand(string side)
    {
        if (actorManager == null || actorManager.weaponManager == null || actorManager.weaponManager.GetWeaponData(side) == null)
            return false;
        if (side == "L" && actorManager.weaponManager.IsTwoHanded) return false;
        InventoryManager inventory = actorManager.inventoryManager;
        if (inventory == null || !inventory.EquipmentInitialized) return true;
        EquipmentData item = inventory.GetEquipped(side == "L" ? EquipSlotType.WeaponL : EquipSlotType.WeaponR);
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

    /// <summary>
    /// 玩家当前的装备负重档位，每次读取都从背包的装备记录实时计算。
    /// 敌人没有背包、背包组件未就绪或角色管理器缺失时返回轻档，不限制任何动作。
    /// </summary>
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
    /// 返回当前移动速度和走跑动画Forward参数使用的倍率。
    /// 超重时奔跑输入不生效（run按键按未按处理），普通移动乘慢走倍率；
    /// 其余档位按奔跑键乘奔跑倍率，不按奔跑键时返回1保持原速。
    /// </summary>
    private float GetMoveMultiplier()
    {
        if (CurrentLoadLevel == EquipLoadLevel.Overloaded) return overloadedWalkMultiplier;
        return PI.run ? RunSpeedMultiplier : 1.0f;
    }

    /// <summary>按负重档位读取对应的翻滚前进速度；实际数值使用当前组件在Inspector中保存的配置。</summary>
    private float GetRollForwardSpeed(EquipLoadLevel level)
    {
        if (level == EquipLoadLevel.Light) return lightRollSpeed;
        if (level == EquipLoadLevel.Medium) return mediumRollSpeed;
        return heavyRollSpeed;
    }

    /// <summary>按负重档位返回翻滚动画播放速度：轻档加快、重档减慢，让三档翻滚的敏捷程度肉眼可辨。</summary>
    protected float GetRollAnimationSpeed(EquipLoadLevel level)
    {
        if (level == EquipLoadLevel.Light) return lightRollAnimationSpeed;
        if (level == EquipLoadLevel.Medium) return mediumRollAnimationSpeed;
        return heavyRollAnimationSpeed;
    }

    /// <summary>停止普通移动并清除刚体水平速度；保留纵向速度、动画根运动和推力，供敌人暂停追击或停用控制器时调用。</summary>
    protected void StopOrdinaryMovement()
    {
        moveSpeedVector = Vector3.zero;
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
    public bool CheckState(string stateName, string layerName = "Base Layer")
    {
        int layerIndex = animator.GetLayerIndex(layerName);
        return animator.GetCurrentAnimatorStateInfo(layerIndex).IsName(stateName);
    }

    public bool CheckStateTag(string tagName, string layerName = "Base Layer")
    {
        int layerIndex = animator.GetLayerIndex(layerName);
        return animator.GetCurrentAnimatorStateInfo(layerIndex).IsTag(tagName);
    }

    /// <summary>
    /// 判断Base Layer当前状态或正在过渡到的状态是否带AttackTagR/AttackTagL标签。
    /// 角色控制器与交互入口共用这个判断，不保存另一份攻击状态；Animator或Base Layer缺失时返回false。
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

    // Message 处理模块
    /// <summary>进入跳跃时锁住水平移动并提交一次起跳速度。</summary>
    public void OnJumpEnter()
    {
        jumpTakingOff = true;
        animator.SetBool("IsGround", false);
        PI.inputEnabled = false;
        isMovementLocked = true;
        thrustVector = new Vector3(0, JumpVelocity, 0);
        trackDirection = true;
    }

    public void OnRollEnter()
    {
        PI.inputEnabled = false;
        isMovementLocked = true;
        // 翻滚前进方向沿用进入翻滚前的移动方向；站着不动按翻滚时移动速度为零，
        // 改用模型面朝的方向，让角色向前翻出一段距离而不是原地翻滚。
        Vector3 rollDirection = moveSpeedVector.sqrMagnitude > 0.01f ? moveSpeedVector.normalized : PlayerModel.transform.forward;
        // 按当前负重档位读取Inspector配置，设置本次翻滚的前进速度。
        // 翻滚期间移动更新被锁定，这里设置的值会一直沿用到翻滚结束。
        moveSpeedVector = rollDirection * GetRollForwardSpeed(CurrentLoadLevel);
        thrustVector = new Vector3(0, RollVelocity, 0);
        trackDirection = true;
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
        // 这里在 BackJump 的 curves 中设置为最小值 -3 的曲线
        thrustVector = PlayerModel.transform.forward * animator.GetFloat("BackJumpVelocity");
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

    // 挂载在 Animator 的 Ground 状态的 FSMOnEnter 上
    // 无论是从 Jump 直接落地，还是从 Fall 落地，只要脚踩实了地面就会触发
    public void OnGroundEnter()
    {
        jumpTakingOff = false;
        // 恢复玩家的摇杆/键盘输入，让 PlayerInput 重新开始计算方向进度
        PI.inputEnabled = true;
        // 解除移动输入锁定
        isMovementLocked = false;
        canAttack = true;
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
    // 触发场景：1. 跳跃达到最高点转为下落； 2. 没有按跳跃键，直接从悬崖/边缘跑出去（走下平台）
    public void OnFallEnter()
    {
        // 1. 禁用玩家输入，切断空中变向
        PI.inputEnabled = false;
        // 2. 开启空中移动锁
        // 核心作用：避免玩家跑下平台马上松开按键，因为离开了地面导致移动逻辑被切断而出现“垂直掉落”。
        isMovementLocked = true;
    }

    /// <summary>攻击开始时立即停止普通走路速度；不关闭输入，保留方向转向和后续轻攻击，连段节奏仍由动画事件控制。</summary>
    public void OnAttack1HandAEnter()
    {
        // 角色不能带着攻击前的走路速度滑行；攻击推力和根运动另行保留。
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

    // 接收由子物体通过 SendMessageUpwards 传上来的动画位移数据
    public void OnUpdateRootMotion(object _deltaPosition)
    {
        if (IsExecuting) return;
        // 检查条件的作用: 玩家推摇杆的日常移动（如跑步）会和 Root Motion 叠加，导致速度翻倍或失控。
        // 所以这里只允许特定的攻击动作接管 Root Motion，保证跑步等日常移动的速度正常。
        if (CheckState("Attack1HandC"))
        {
            // OnUpdateRootMotion基于动画渲染帧（Update）, 往往比物理运算帧（FixedUpdate）执行得更快、次数更多, 所以用+=
            deltaPosition += (Vector3)_deltaPosition;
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
