using System;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

/// <summary>
/// 角色控制器脚本
/// 负责将 PlayerInput（玩家输入）的数据传递给角色的动画和模型，控制最终的视觉表现
/// </summary>
public class ActorController : MonoBehaviour
{
    /// <summary>玩家的视觉模型（通常作为当前物体的子物体，只负责显示和播放动画）</summary>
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

    /// <summary>负责处理玩家输入的脚本组件</summary>
    public UserInputInterface PI;

    /// <summary>角色控制器缓存同物体的角色管理器，背包开合通过它访问玩家背包。</summary>
    private ActorManager actorManager;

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
    private bool isMovementLocked = false;
    /// <summary>使锁定时翻滚和跳跃能朝向正常的方向</summary>
    private bool trackDirection = false;
    /// <summary>禁止空中攻击</summary>
    private bool canAttack;

    /// <summary>左手当前是否能按盾牌处理，影响防御与前臂修正；双手持时为false，恢复单手后根据左手装备恢复。</summary>
    public bool leftIsShield = true;
    /// <summary>角色死亡标记；角色控制器据此停止普通动作和拒绝打开背包。</summary>
    public bool IsDead = false;
    // 定义委托类型,能挂到它上面的方法，必须是无参、无返回的
    public delegate void OnActionDelegate();
    /// <summary>定义事件,事件的类型用委托 OnActionDelegate</summary>
    public event OnActionDelegate OnAction;

    void Awake()
    {
        actorManager = GetComponent<ActorManager>();
        // 按标签分流输入源：玩家使用 InputManager，敌人使用 EnemyInput
        if (CompareTag("Player"))
        {
            // InputManager 是 KeyboardInput / PSInput 的代理层，负责自动切换输入源
            PI = GetComponent<InputManager>();
        }
        else if (CompareTag("Enemy"))
        {
            // 敌人由 AI 输入脚本驱动，不走玩家输入层
            PI = GetComponent<EnemyInput>();
        }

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

    void Update()
    {
        // 玩家先领取一次快照并处理背包开合；关闭路径放在死亡早退前，不让世界卡在暂停。
        bool twoHandRequested = false;
        if (CompareTag("Player") && ProcessInventoryInput(out twoHandRequested)) return;

        if (IsDead || gameObject.CompareTag("TreasureBox"))
        {
            return;
        }

        // 玩家专属：锁定、战斗动作、交互
        if (CompareTag("Player"))
        {
            UpdateLockOn();
            // 角色控制器记录本帧是否提交轻攻击，只用于防止同帧启动交互，不保存连段请求。
            bool lightAttackSubmitted = UpdateCombatActions(twoHandRequested);

            // 角色控制器收到交互请求后，沿用现有OnAction事件分发；该事件名称和处理逻辑不变。
            // 本帧刚提交轻攻击但Animator尚未进入攻击状态：角色控制器也不同时提交交互。
            if (PI.InteractRequest && !lightAttackSubmitted && !twoHandRequested)
            {
                OnAction.Invoke();
            }
        }

        // 玩家和敌人都需要的基础逻辑：动画驱动、模型朝向、移动速度
        UpdateAnimatorMovement();
        UpdateModelRotation();
        UpdateMovementVelocity();
    }

    /// <summary>
    /// 每帧读取一次输入快照，依次处理背包开合、持握切换、道具轮换、随身包使用和主栏使用。
    /// 返回true时，角色控制器停止本帧后面的操作。
    /// 本帧处理了持握切换请求时，把twoHandRequested设为true，
    /// 让后面的代码跳过攻击、弹反和交互。
    /// </summary>
    private bool ProcessInventoryInput(out bool twoHandRequested)
    {
        twoHandRequested = false;
        // 取输入管理器和背包管理器；任一缺失都不处理。
        InputManager inputManager = PI as InputManager;
        InventoryManager inventory = actorManager == null ? null : actorManager.inventoryManager;
        if (inputManager == null || inventory == null) return false;

        // 背包刚开关过：角色控制器丢弃本帧重复请求，不再执行普通动作。
        if (inventory.LastVisibilityChangeFrame == Time.frameCount)
        {
            inputManager.DiscardInventorySnapshot();
            return true;
        }

        if (inputManager.TryConsumeInventorySnapshot(out InventoryInputSnapshot snapshot))
        {
            // Esc只关闭优先；同批还有Tab/Options时，也不把Esc解释成打开背包。
            if (snapshot.HasRequest(InventoryInputRequest.CloseInventory)) TryCloseInventory();
            else if (snapshot.HasRequest(InventoryInputRequest.OpenInventory)) TryToggleInventory();
            else if (snapshot.HasRequest(InventoryInputRequest.ToggleTwoHand))
            {
                // 成功或失败都消费本次请求，不在同一帧退回轻击、弹反或交互，也不保存到动作结束后。
                twoHandRequested = true;
                inventory.ToggleTwoHand();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.CycleQuickbar) &&
                !inventory.IsOpen && inputManager.inputEnabled && !IsDead)
            {
                // 普通方向下键只轮换当前道具；输入源在长按随身包模式中不会生成这个请求。
                inventory.CycleQuickbar();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.UsePouch1 | InventoryInputRequest.UsePouch2 |
                InventoryInputRequest.UsePouch3 | InventoryInputRequest.UsePouch4))
            {
                // 快照已经记录了长按后的方向请求；这里不再查询当前是否仍按住E或三角键。
                bool up = snapshot.HasRequest(InventoryInputRequest.UsePouch1);
                bool down = snapshot.HasRequest(InventoryInputRequest.UsePouch2);
                bool left = snapshot.HasRequest(InventoryInputRequest.UsePouch3);
                bool right = snapshot.HasRequest(InventoryInputRequest.UsePouch4);
                int directionCount = (up ? 1 : 0) + (down ? 1 : 0) + (left ? 1 : 0) + (right ? 1 : 0);

                // 玩家同时按多个方向时不使用任何物品；只按一个方向时，按上、下、左、右对应下标0、1、2、3。
                // 这个分支排在F/方块键之前；即使随身包为空或物品用完，也不改用主栏物品。
                if (directionCount == 1)
                {
                    int index = up ? 0 : down ? 1 : left ? 2 : 3;
                    if (inventory.UsePouchSlot(index)) return true;
                }
            }
            else if (snapshot.HasRequest(InventoryInputRequest.UseQuickbarCurrent))
            {
                // 读取实际选中位置，不写死第一格；成功用药后结束本帧操作，不同时执行交互等其他动作。
                if (inventory.UseQuickbarSlot(inventory.CurrentQuickbarIndex)) return true;
            }
            // 用户已取消道具动作缓冲；当前动作受限时直接结束这次使用请求，不在动作结束后补用。
        }

        // 背包已打开或本帧刚关闭：角色控制器停止后面的攻击、交互、移动和转向处理。
        return inventory.IsOpen || inventory.LastVisibilityChangeFrame == Time.frameCount;
    }

    /// <summary>游戏输入和调试按钮共用的背包开合入口；打开受状态限制，已打开时允许关闭。</summary>
    public bool TryToggleInventory()
    {
        if (actorManager == null || actorManager.inventoryManager == null) return false;
        return actorManager.inventoryManager.ToggleOpen();
    }

    /// <summary>Esc请求先取消库存操作菜单或丢弃确认窗，没有窗口时才关闭背包；背包已关闭时不反过来打开。</summary>
    public bool TryCloseInventory()
    {
        if (actorManager == null || actorManager.inventoryManager == null) return false;
        // Esc先取消库存操作菜单或丢弃确认；玩家下一次按Esc时才关闭背包。
        InventoryManager inventory = actorManager.inventoryManager;
        if (inventory.IsOpen && inventory.panelUI.TryCancelItemActions()) return true;
        return inventory.Close();
    }

    /// <summary>
    /// 角色控制器判断玩家当前能否打开背包；正常地面站立、行走和奔跑都允许打开。
    /// 以下情况拒绝打开：
    /// 1. 角色不是玩家，角色控制器或输入代理停用，普通输入关闭，或者角色已经死亡（IsDead、HP小于等于0或IsDie）。
    /// 2. 输入代理、Animator、ActorManager、StateManager、DirectorManager或PlayableDirector引用未就绪。
    /// 3. 游戏被外部暂停（timeScale小于等于0），角色移动被动画锁定，本帧有跳跃或翻滚请求，Animator的Lock为true，或者Timeline正在播放。
    /// 4. Animator缺少Base Layer、IsGround为false、当前状态不是Ground，或者正在从Ground过渡到其它状态。
    /// 角色控制器直接读取Animator当前状态和过渡目标，不使用可能尚未同步的StateManager.IsFall。
    /// </summary>
    public bool CanOpenInventory()
    {
        // 角色不是玩家、已经死亡、引用未就绪或输入代理停用：拒绝打开。
        InputManager inputManager = PI as InputManager;
        if (!CompareTag("Player") || !isActiveAndEnabled || IsDead || inputManager == null || !inputManager.isActiveAndEnabled ||
            animator == null || actorManager == null || !PI.inputEnabled) return false;

        // 外部暂停、动画移动锁、跳跃/翻滚本帧请求或Timeline锁：拒绝打开。
        if (Time.timeScale <= 0 || isMovementLocked || PI.jump || PI.roll || animator.GetBool("Lock")) return false;
        if (actorManager.stateManager == null || actorManager.stateManager.HP <= 0 || actorManager.stateManager.IsDie) return false;
        if (actorManager.directorManager == null || actorManager.directorManager.playableDirector == null ||
            actorManager.directorManager.IsPlaying()) return false;

        // 角色必须在地面正常状态；直接读Animator，避免StateManager尚未同步的过渡帧漏过守卫。
        int baseLayer = animator.GetLayerIndex("Base Layer");
        if (baseLayer < 0 || !animator.GetBool("IsGround")) return false;
        if (!animator.GetCurrentAnimatorStateInfo(baseLayer).IsName("Ground")) return false;
        if (animator.IsInTransition(baseLayer) && !animator.GetNextAnimatorStateInfo(baseLayer).IsName("Ground")) return false;
        return true;
    }

    /// <summary>沿用正常地面操作条件判断能否用药；同帧已请求攻击或弹反时优先处理战斗，跳跃与翻滚由已有条件拒绝。</summary>
    public bool CanUseItem()
    {
        return CanOpenInventory() && !PI.LB && !PI.RB && !PI.LT && !PI.RT;
    }

    /// <summary>背包状态改变时清理角色的旧动作与位移；相机仍保持原有FixedUpdate逻辑。</summary>
    public void ResetGameplayForInventory()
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
        // 如果 PI 实际指向的是一个 InputManager 对象，就把它转成 InputManager 类型
        if (PI is InputManager inputManager) inputManager.ResetGameplayInputForInventory();
    }

    /// <summary>
    /// 处理锁定输入：短按锁定/切换，长按取消锁定（仅玩家使用）
    /// </summary>
    private void UpdateLockOn()
    {
        // 锁定系统目前只给玩家使用
        if (!CompareTag("Player")) return;

        // 短按 Q / R3：未锁定时锁定最佳敌人，已锁定时不做任何事
        if (PI.lockOn)
        {
            cameraController.LockOn();
        }

        // 长按 Q / R3：取消锁定
        if (PI.lockOnLongPress)
        {
            cameraController.LockOff();
        }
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
    /// 处理玩家战斗输入；攻击期间只接受后续轻攻击，不执行跳跃、翻滚、重攻击、弹反或防御。
    /// twoHandRequested为true表示本帧处理了单手或双手持切换请求，跳过轻攻击和弹反，跳跃及翻滚仍按原规则处理。
    /// 返回本帧是否已提交轻攻击，供Update阻止同帧交互；这个结果不保存到下一帧。
    /// </summary>
    private bool UpdateCombatActions(bool twoHandRequested)
    {
        // 角色控制器直接读当前动画和过渡目标，避免Ground刚开始过渡到攻击时仍执行其他动作。
        bool isAttacking = IsInAttackState();
        bool lightAttackSubmitted = false;

        if (!isAttacking && PI.roll && CheckState("Ground") && CurrentLoadLevel != EquipLoadLevel.Overloaded)
        {
            // 超重时角色控制器拒绝翻滚请求，玩家需要先卸下装备降低负重。
            // RollSpeed按当前档位设置，轻档动画加快、重档减慢；中档为1表示原速。
            animator.SetFloat("RollSpeed", GetRollAnimationSpeed(CurrentLoadLevel));
            animator.SetTrigger("Roll");
            canAttack = false;
        }

        if (!isAttacking && PI.jump)
        {
            animator.SetTrigger("Jump");
            canAttack = false;
        }

        // 普通输入允许且游戏未暂停：角色可以从地面起手，或在攻击期间提交后续轻攻击。
        // 动画事件仍会清除提前输入的Attack；这里不保存另一份连段缓冲。
        if (!twoHandRequested && PI.inputEnabled && Time.timeScale > 0 && !animator.GetBool("Lock") && (PI.LB || PI.RB) &&
            (CheckState("Ground") || isAttacking) && canAttack)
        {
            // 判断左右手攻击
            // 在 ABC 攻击的转换中也要设置一遍, 否则会导致按 L1 后按 R1, 仍然进行左手攻击
            if (PI.LB)
            {
                if (leftIsShield == false && CanAttackWithHand("L"))
                {
                    animator.SetBool("L1R0", true);
                    animator.SetTrigger("Attack");
                    lightAttackSubmitted = true;
                }
            }
            else if (CanAttackWithHand("R"))
            {
                animator.SetBool("L1R0", false);
                animator.SetTrigger("Attack");
                lightAttackSubmitted = true;
            }
        }

        // 角色攻击期间不执行扳机动作；地面状态继续沿用原弹反入口，右手重攻击仍未实现。
        if (!twoHandRequested && !isAttacking && (PI.LT || PI.RT) && CheckState("Ground"))
        {
            if (PI.LT)
            {
                if (leftIsShield == false)
                {

                }
                else
                {
                    animator.SetTrigger("CounterBack");
                }
            }
            else
            {

            }
        }

        if (!isAttacking && (CheckState("Ground") || CheckState("Block")) && leftIsShield == true)
        {
            // 不能写在 if 里面, 否则 Defense 将一直为 true, 导致下一次举盾时没有任何动画过渡
            animator.SetBool("Defense", PI.defense);
            if (PI.defense)
            {
                animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 1);
            }
            else
            {
                animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
            }
        }
        else
        {
            // 角色不能举盾时，把Defense设为false；否则只隐藏防御层，Animator仍可能保留之前的防御状态。
            animator.SetBool("Defense", false);
            animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
        }

        return lightAttackSubmitted;
    }

    /// <summary>
    /// 指定手必须有WeaponData才能触发轻击动画；没有背包或尚未记录初始装备的角色，只检查这一项。
    /// 背包记录好初始装备后，还要求该手装备的handEquipmentType为Weapon；双手持时不允许左手武器攻击。
    /// </summary>
    private bool CanAttackWithHand(string side)
    {
        if (actorManager == null || actorManager.weaponManager == null || actorManager.weaponManager.GetWeaponData(side) == null)
            return false;
        if (side == "L" && actorManager.weaponManager.IsTwoHanded) return false;
        InventoryManager inventory = actorManager.inventoryManager;
        if (inventory == null || !inventory.EquipmentInitialized) return true;
        EquipmentData item = inventory.GetEquipped(side == "L" ? EquipSlotType.WeaponL : EquipSlotType.WeaponR);
        return item != null && item.handEquipmentType == HandEquipmentType.Weapon;
    }

    /// <summary>
    /// 更新模型朝向：非锁定时跟随输入方向，锁定时面向锁定目标（翻滚/跳跃时面向移动方向）
    /// </summary>
    private void UpdateModelRotation()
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
    /// 玩家当前的装备负重档位，每次读取都从背包的装备记录实时计算。
    /// 敌人没有背包、背包组件未就绪或角色管理器缺失时返回轻档，不限制任何动作。
    /// </summary>
    private EquipLoadLevel CurrentLoadLevel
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
    private float GetRollAnimationSpeed(EquipLoadLevel level)
    {
        if (level == EquipLoadLevel.Light) return lightRollAnimationSpeed;
        if (level == EquipLoadLevel.Medium) return mediumRollAnimationSpeed;
        return heavyRollAnimationSpeed;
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

    void FixedUpdate()
    {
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

    // Message 处理模块
    public void OnJumpEnter()
    {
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

    public void OnJBackJumpEnter()
    {
        PI.inputEnabled = false;
        isMovementLocked = true;
    }

    public void OnJBackJumpUpdate()
    {
        // 这里在 BackJump 的 curves 中设置为最小值 -3 的曲线
        thrustVector = PlayerModel.transform.forward * animator.GetFloat("BackJumpVelocity");
    }

    public void IsGround()
    {
        animator.SetBool("IsGround", true);
    }

    public void IsNotGround()
    {
        animator.SetBool("IsGround", false);
    }

    // 挂载在 Animator 的 Ground 状态的 FSMOnEnter 上
    // 无论是从 Jump 直接落地，还是从 Fall 落地，只要脚踩实了地面就会触发
    public void OnGroundEnter()
    {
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

    // 在攻击时受到攻击, 该次攻击是否生效
    public void OnAttackExit()
    {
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
        // 检查条件的作用: 玩家推摇杆的日常移动（如跑步）会和 Root Motion 叠加，导致速度翻倍或失控。
        // 所以这里只允许特定的攻击动作接管 Root Motion，保证跑步等日常移动的速度正常。
        if (CheckState("Attack1HandC"))
        {
            // OnUpdateRootMotion基于动画渲染帧（Update）, 往往比物理运算帧（FixedUpdate）执行得更快、次数更多, 所以用+=
            deltaPosition += (Vector3)_deltaPosition;
        }
    }

    public void IssueTrigger(string triggerName)
    {
        animator.SetTrigger(triggerName);
    }

    public void IssueBool(string boolName, bool value)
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
