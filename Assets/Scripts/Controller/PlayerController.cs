using UnityEngine;

/// <summary>玩家专用控制器，负责背包请求、交互、锁定按键、耐力消耗恢复和战斗输入判断；实际运动和动画回调复用ActorController。</summary>
public class PlayerController : ActorController
{
    /// <summary>奔跑时每秒消耗的耐力值。</summary>
    [Header("耐力消耗")]
    [Min(0f)] public float sprintStaminaPerSecond = 4f;
    /// <summary>前滚时一次性消耗的耐力值。</summary>
    [Min(0f)] public float rollStaminaCost = 18f;
    /// <summary>后跳时一次性消耗的耐力值。</summary>
    [Min(0f)] public float backStepStaminaCost = 14f;
    /// <summary>起跳时一次性消耗的耐力值。</summary>
    [Min(0f)] public float jumpStaminaCost = 10f;
    /// <summary>普通轻击、盾击和移动轻击消耗的耐力值。</summary>
    [Min(0f)] public float lightAttackStaminaCost = 16f;
    /// <summary>重击、跳重和防御反击消耗的耐力值。</summary>
    [Min(0f)] public float heavyAttackStaminaCost = 24f;
    /// <summary>弹反起手消耗的耐力值。</summary>
    [Min(0f)] public float parryStaminaCost = 10f;
    /// <summary>上一次已结算离散动作耐力的基础层动画状态路径哈希，确保同一动画状态激活期间高频连按绝不重复扣耐力。</summary>
    private int lastStaminaChargedStateHash;

    /// <summary>先指定玩家输入，再缓存角色组件。</summary>
    protected override void Awake()
    {
        if (CompareTag("Player")) PI = GetComponent<InputManager>();
        base.Awake();
    }

    /// <summary>启用玩家控制器时登记实体身体碰撞体，供接触规则识别玩家。</summary>
    private void OnEnable()
    {
        if (CompareTag("Player"))
            EnemyBodyContact.Register(GetComponent<CapsuleCollider>(), isPlayer: true);
    }

    /// <summary>停用玩家控制器时撤销实体身体碰撞体的登记。</summary>
    private void OnDisable()
    {
        waitingForJumpState = false;
        lastStaminaChargedStateHash = 0;
        if (CompareTag("Player"))
            EnemyBodyContact.Unregister(GetComponent<CapsuleCollider>());
    }

    /// <summary>先处理背包请求，再处理玩家动作；没有被背包或死亡条件阻止时，更新共用运动。</summary>
    protected override void Update()
    {
        // 玩家先处理背包开合再检查死亡。退出玩法时丢弃收招期间记下的重击。
        bool twoHandRequested = false;
        if (IsExecuting || (CompareTag("Player") && ProcessInventoryInput(out twoHandRequested)) ||
            IsDead || gameObject.CompareTag("TreasureBox"))
        {
            queuedHeavyAttackDevice = null;
            return;
        }

        // 玩家专属：锁定、战斗动作、交互
        if (CompareTag("Player"))
        {
            UpdateLockOn();
            // 角色控制器记录本帧是否提交跳跃、闪避或轻攻击，防止同帧启动交互，不保存请求。
            bool actionSubmitted = UpdateCombatActions(twoHandRequested);

            // 角色控制器收到交互请求后，沿用现有OnAction事件分发；该事件名称和处理逻辑不变。
            // 本帧刚提交动作但Animator尚未切换状态时，角色控制器也不同时提交交互。
            // 交互请求已放到玩家输入基类，角色控制器不再从共用角色输入读取它。
            if (PI is PlayerInputInterface playerInput && playerInput.InteractRequest && !actionSubmitted && !twoHandRequested)
            {
                InvokeInteraction();
            }
        }

        // 玩家操作处理完后，更新奔跑耐力消耗或空档恢复，再调用共用方法更新动画、朝向和普通移动速度。
        if (CompareTag("Player")) UpdatePlayerStamina();
        UpdateCommonMovement();
    }

    /// <summary>检查当前帧玩家是否正在有效奔跑；超重、耐力耗尽、未移动或不在地面时都不算奔跑。</summary>
    private bool IsActivelySprinting()
    {
        if (CurrentLoadLevel == EquipLoadLevel.Overloaded || isMovementLocked || IsInAttackState()) return false;
        if (!PI.inputEnabled || !PI.run || PI.DirectionMagnitude <= 0.05f || !IsInGroundState()) return false;
        StateManager state = actorManager != null ? actorManager.stateManager : null;
        return state == null || state.CanSprint;
    }

    /// <summary>覆写移动速度倍率，只在玩家具备可用耐力且允许奔跑时应用奔跑加速。</summary>
    protected override float GetMoveMultiplier()
    {
        if (CurrentLoadLevel == EquipLoadLevel.Overloaded) return overloadedWalkMultiplier;
        if (!CompareTag("Player")) return PI.run ? RunSpeedMultiplier : 1.0f;
        return IsActivelySprinting() ? RunSpeedMultiplier : 1.0f;
    }

    /// <summary>将玩家地面奔跑固定映射到Ground混合树半径2.0的纯跑步动画圈，使RunSpeedMultiplier不等于2时仍播放100%跑步动作。</summary>
    protected override float GetAnimatorGaitMultiplier()
    {
        if (CurrentLoadLevel == EquipLoadLevel.Overloaded) return overloadedWalkMultiplier;
        if (!CompareTag("Player")) return PI.run ? 2.0f : 1.0f;
        return IsActivelySprinting() ? 2.0f : 1.0f;
    }

    /// <summary>每帧更新玩家的离散动作耐力单次结算、奔跑持续扣耐与非动作空档自然回耐。</summary>
    private void UpdatePlayerStamina()
    {
        StateManager state = actorManager != null ? actorManager.stateManager : null;
        // 游戏暂停（如打开背包时 timeScale 为 0）或状态管理器未就绪时，不结算任何耐力扣除与恢复。
        if (state == null || Time.timeScale <= 0f) return;

        // 1. 先检查本帧是否刚刚切入了一个新的离散耗耐动作（攻击、翻滚、跳跃、弹反等），切入瞬间统一扣一次耐力。
        ConsumeEnteredActionStamina(state);

        // 2. 如果玩家正在冲刺奔跑，按每秒消耗速率持续扣耐力，并且奔跑期间直接返回、不触发下面的自动回耐。
        if (IsActivelySprinting())
        {
            state.ConsumeContinuousStamina(sprintStaminaPerSecond, Time.deltaTime);
            return;
        }

        // 3. 正在攻击、重击蓄力、翻滚、后跳或滞空期间不恢复耐力，回到地面常规状态后才按停顿规则恢复。
        if (IsInAttackState() || heavyChargeStartedAt >= 0f || !IsInGroundState() || !animator.GetBool("IsGround"))
            return;

        // 4. 处于地面常规状态时开始自然回耐；如果正举盾防御，StateManager 会按举盾减速倍率放慢回耐速度。
        bool isGuarding = state.IsDefense || state.HasActiveDefense();
        state.RecoverStamina(Time.deltaTime, isGuarding);
    }

    /// <summary>仅当Animator基础层真正切入新的离散消耗动作状态时扣除一次对应耐力；耐力归零时清除尚未触发的连段触发器。</summary>
    private void ConsumeEnteredActionStamina(StateManager state)
    {
        if (animator == null) return;

        // 读取 Animator 第 0 层（Base Layer）当前真正生效的动作状态：
        // 如果正在做状态过渡（例如 Ground → Attack1HandARight），立刻取目标状态 GetNextAnimatorStateInfo(0)，
        // 这样在刚起手过渡的那一帧就会结算耐力，不用等过渡混合播完才扣；否则取当前状态。
        AnimatorStateInfo activeState = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);

        // fullPathHash 是该状态在状态机里的唯一整数编号（例如 "Base Layer.Attack1HandARight" 的哈希值）。
        int stateHash = activeState.fullPathHash;

        // 只有当状态编号和上一帧记录的 lastStaminaChargedStateHash 不一样时，才说明角色刚刚进入了一个新状态：
        // 同一刀攻击会持续几十帧，这几十帧里 stateHash 都等于 lastStaminaChargedStateHash，不会重复进这个 if，
        // 从而彻底防止玩家狂点鼠标或在同一动作停留多帧时被重复扣多次耐力。
        if (stateHash != lastStaminaChargedStateHash)
        {
            // 先把新状态编号记下来（即使是 Ground 也要覆盖记录，这样下次从 Ground 再进同一招攻击时哈希才会变化并重新扣耐）。
            lastStaminaChargedStateHash = stateHash;
            float cost = GetActionStateStaminaCost(activeState);
            // 只要这个新状态属于耗耐动作，就强制扣除这一次耐力（允许把最后一点耐力扣到 0，类魂游戏里残余 1 点耐力也能挥完这一刀）。
            if (cost > 0f)
                state.ConsumeStaminaForced(cost);
        }

        // 如果扣完这一刀后耐力已经归零，立即清除玩家之前提前点好的轻击/盾击连段触发器，
        // 防止 Animator 在耐力为 0 时继续把缓存的 Trigger 消费掉、白嫖挥出下一刀。
        if (!state.HasStamina)
        {
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("ShieldAttack");
        }
    }

    /// <summary>按实际进入的基础层动作状态返回应扣除的单次耐力值；常规移动、受击和已由蓄力段结算过的挥刀段返回0。</summary>
    private float GetActionStateStaminaCost(AnimatorStateInfo state)
    {
        // 闪避、跳跃与弹反类动作
        if (state.IsName("Roll")) return rollStaminaCost;
        if (state.IsName("BackJump")) return backStepStaminaCost;
        if (state.IsName("Jump")) return jumpStaminaCost;
        if (state.IsName("CounterBack")) return parryStaminaCost;

        // 重击类动作：普通蓄力重击只在进入 HeavyAttackWindup（抬剑蓄力）时扣一次，
        // 后续切入 HeavyAttack（挥刀）时下面会返回 0，避免一套重击被扣两次耐力。
        if (state.IsName("HeavyAttackWindup") || state.IsName("JumpHeavyAttack") || state.IsName("GuardCounter"))
            return heavyAttackStaminaCost;

        // 轻击与各类派生轻攻击动作（三段轻击、盾击、跑攻、滚攻、后撤攻、跳轻击）
        if (state.IsName("Attack1HandARight") || state.IsName("Attack1HandALeft") ||
            state.IsName("Attack1HandBRight") || state.IsName("Attack1HandBLeft") ||
            state.IsName("Attack1HandCRight") || state.IsName("Attack1HandCLeft") ||
            state.IsName("ShieldAttackA") || state.IsName("ShieldAttackB") ||
            state.IsName("RunAttack") || state.IsName("RollAttack") || state.IsName("BackStepAttack") ||
            state.IsName("JumpAttack") || state.IsName("JumpAttackLeft"))
            return lightAttackStaminaCost;

        // Ground、受击、死亡、HeavyAttack 挥刀段等不扣耐力
        return 0f;
    }

    /// <summary>检查玩家当前是否仍有大于0的可用耐力以提交新的攻击、闪避、跳跃或弹反请求；实际扣耐力统一在状态切入时结算一次。</summary>
    private bool HasAvailableStamina()
    {
        // 非玩家角色（或管理器尚未初始化时）不受玩家耐力条限制，直接放行。
        if (!CompareTag("Player") || actorManager == null || actorManager.stateManager == null) return true;
        // 只要耐力大于 0 就允许发起动作，不在这里扣耐力；真正扣耐由 ConsumeEnteredActionStamina 在状态切入时执行。
        return actorManager.stateManager.HasStamina;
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

        // 背包或篝火菜单刚开关过：角色控制器丢弃本帧重复请求，不再执行普通动作。
        if (inventory.LastVisibilityChangeFrame == Time.frameCount ||
            (BonfireMenuUI.Instance != null && BonfireMenuUI.Instance.LastToggleFrame == Time.frameCount))
        {
            inputManager.DiscardInventorySnapshot();
            return true;
        }

        bool bonfireMenuOpen = BonfireMenuUI.Instance != null && BonfireMenuUI.Instance.IsOpen;
        if (inputManager.TryConsumeInventorySnapshot(out InventoryInputSnapshot snapshot))
        {
            if (bonfireMenuOpen)
            {
                if (snapshot.HasRequest(InventoryInputRequest.ToggleMainMenu | InventoryInputRequest.ToggleMainMenuFromKeyboard))
                    BonfireMenuUI.Instance.CloseMenu();
                else if (snapshot.HasRequest(InventoryInputRequest.CloseInventory | InventoryInputRequest.CancelInventoryAction))
                    BonfireMenuUI.Instance.HandleBackRequest();
                return true;
            }

            // Esc 和 Options 共用一级菜单开关。Q、Backspace 和圆圈负责返回。
            if (snapshot.HasRequest(InventoryInputRequest.ToggleMainMenu | InventoryInputRequest.ToggleMainMenuFromKeyboard))
                inventory.ToggleMainMenu();
            else if (snapshot.HasRequest(InventoryInputRequest.OpenInventory)) TryToggleInventory();
            else if (snapshot.HasRequest(InventoryInputRequest.CloseInventory | InventoryInputRequest.CancelInventoryAction))
            {
                if (inventory.IsOpen) TryCloseInventory();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.UnequipSelectedEquipment | InventoryInputRequest.KeyboardUnequip))
            {
                if (inventory.IsInventoryVisible) inventory.panelUI.HandleCenterDisplayShortcut();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.SortInventory))
            {
                if (inventory.IsInventoryVisible) inventory.panelUI.OpenInventorySort();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.ToggleRightSummary))
            {
                if (inventory.IsInventoryVisible) inventory.panelUI.ToggleRightSummary();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.ToggleCompactDisplay))
            {
                if (inventory.IsInventoryVisible) inventory.panelUI.ToggleCompactDisplay();
            }
            else if (snapshot.HasRequest(InventoryInputRequest.PreviousCategory | InventoryInputRequest.NextCategory))
            {
                if (inventory.IsInventoryVisible)
                    inventory.panelUI.StepCategory(snapshot.HasRequest(InventoryInputRequest.PreviousCategory) ? -1 : 1);
            }
            else if (snapshot.HasRequest(InventoryInputRequest.PreviousInventoryPage | InventoryInputRequest.NextInventoryPage))
            {
                if (inventory.IsInventoryVisible)
                    inventory.panelUI.StepInventoryPage(snapshot.HasRequest(InventoryInputRequest.PreviousInventoryPage) ? -1 : 1);
            }
            else if (snapshot.HasRequest(InventoryInputRequest.ToggleTwoHand | InventoryInputRequest.ToggleTwoHandLeft))
            {
                // 成功或失败都消费本次请求，不在同一帧退回轻击、弹反或交互，也不保存到动作结束后。
                twoHandRequested = true;
                bool left = snapshot.HasRequest(InventoryInputRequest.ToggleTwoHandLeft);
                bool right = snapshot.HasRequest(InventoryInputRequest.ToggleTwoHand);
                if (left != right) inventory.ToggleTwoHand(left ? "L" : "R");
            }
            else if (snapshot.HasRequest(InventoryInputRequest.SwitchLeftHand | InventoryInputRequest.SwitchRightHand))
            {
                bool left = snapshot.HasRequest(InventoryInputRequest.SwitchLeftHand);
                bool right = snapshot.HasRequest(InventoryInputRequest.SwitchRightHand);
                if (inputManager.inputEnabled && left != right && CanUseItem() &&
                    inventory.TryCycleHand(left ? "L" : "R")) return true;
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

        // 背包或篝火菜单已打开、或本帧刚关闭：角色控制器停止后面的攻击、交互、移动和转向处理。
        return bonfireMenuOpen || inventory.IsOpen || inventory.LastVisibilityChangeFrame == Time.frameCount;
    }

    /// <summary>游戏输入和调试按钮共用的背包开合入口；打开受状态限制，已打开时允许关闭。</summary>
    public override bool TryToggleInventory()
    {
        if (actorManager == null || actorManager.inventoryManager == null) return false;
        return actorManager.inventoryManager.ToggleOpen();
    }

    /// <summary>Q、Backspace 和圆圈先取消物品操作，再返回主菜单或游戏。</summary>
    public override bool TryCloseInventory()
    {
        if (actorManager == null || actorManager.inventoryManager == null) return false;
        // 返回流程由管理器根据主菜单、物品操作和直达入口决定。
        return actorManager.inventoryManager.ReturnFromMenu();
    }

    /// <summary>
    /// 角色控制器判断玩家当前能否打开背包；正常地面站立、行走和奔跑都允许打开。
    /// 以下情况拒绝打开：
    /// 1. 角色不是玩家，角色控制器或输入代理停用，普通输入关闭，或者角色已经死亡（IsDead、HP小于等于0或IsDie）。
    /// 2. 输入代理、Animator、ActorManager、StateManager、DirectorManager或PlayableDirector引用未就绪。
    /// 3. 游戏被外部暂停（timeScale小于等于0），角色移动被动画锁定，本帧有跳跃或翻滚请求，角色正在参与处决，Animator的Lock为true，或者Timeline正在播放。
    /// 4. Animator缺少Base Layer、IsGround为false、当前状态不是Ground，或者正在从Ground过渡到其它状态。
    /// 角色控制器通过共用查询读取Animator当前状态和过渡目标，接地参数仍单独检查。
    /// </summary>
    public override bool CanOpenInventory()
    {
        // 背包公开入口先检查玩家身份和组件引用；共用动作许可随后检查启用、生命与锁定状态。
        InputManager inputManager = PI as InputManager;
        if (!CompareTag("Player") || inputManager == null || animator == null || actorManager == null) return false;

        // 背包额外拒绝移动锁和本帧跳跃、闪避请求。
        if (isMovementLocked || PI.jump || PI.roll) return false;
        if (actorManager.stateManager == null || actorManager.stateManager.IsDie ||
            actorManager.directorManager == null || actorManager.directorManager.playableDirector == null ||
            actorManager.directorManager.IsPlaying()) return false;

        // 角色必须在地面正常状态；直接读Animator，避免StateManager尚未同步的过渡帧漏过守卫。
        return CanProcessActions() && animator.GetBool("IsGround") && IsInGroundState();
    }

    /// <summary>沿用正常地面操作条件判断能否用药；同帧已请求攻击或弹反时优先处理战斗，跳跃与翻滚由已有条件拒绝。</summary>
    public override bool CanUseItem()
    {
        return CanOpenInventory() && !PI.LB && !PI.RB && !PI.LT && !PI.RT;
    }

    /// <summary>
    /// 处理锁定输入：短按锁定/切换，长按取消锁定（仅玩家使用）
    /// </summary>
    private void UpdateLockOn()
    {
        // 锁定按键只存在于玩家输入中；敌人仍可复用镜头控制器的目标朝向，但不读取玩家锁定按键。
        if (!CompareTag("Player") || !(PI is PlayerInputInterface playerInput)) return;

        // 短按 Q / R3：未锁定时锁定最佳敌人，已锁定时不做任何事
        if (playerInput.lockOn)
        {
            cameraController.LockOn();
        }

        // 长按 Q / R3：取消锁定
        if (playerInput.lockOnLongPress)
        {
            cameraController.LockOff();
        }
    }

    /// <summary>
    /// 处理玩家战斗输入。攻击期间可提交轻击连段，重击开始混回站地后可接下一次重击。
    /// twoHandRequested为true表示本帧处理了单手或双手持切换请求，跳过轻攻击和弹反，跳跃及翻滚仍按原规则处理。
    /// 返回本帧是否已提交跳跃、闪避或轻攻击，供Update阻止同帧交互；这个结果不保存到下一帧。
    /// </summary>
    private bool UpdateCombatActions(bool twoHandRequested)
    {
        animator.SetBool("RightShield", actorManager.weaponManager.ShieldSide == "R");
        if (UpdateHeavyCharge()) return true;
        if (!twoHandRequested && (TryJumpAttack() || TryDodgeAttack()))
        {
            queuedHeavyAttackDevice = null;
            return true;
        }

        // 角色控制器直接读当前动画和过渡目标，避免Ground刚开始过渡到攻击时仍执行其他动作。
        bool isAttacking = IsInAttackState();
        bool canProcessActions = CanProcessActions();
        bool isGround = IsInGroundState();
        bool lightAttackSubmitted = false;

        // 同帧只提交一个动作；接地、当前Ground以及过渡目标都满足时才允许起跳或闪避。
        bool canStartMovementAction = canProcessActions && animator.GetBool("IsGround") && isGround &&
            CurrentLoadLevel != EquipLoadLevel.Overloaded;
        if (canStartMovementAction && (PI.jump || PI.roll))
        {
            Vector3 requestedDodgeDir = PI.jump ? Vector3.zero : ((PlayerInputInterface)PI).DodgeDirection;
            if (!HasAvailableStamina()) return false;

            queuedHeavyAttackDevice = null;
            guardCounterUntil = 0f;
            animator.ResetTrigger("Jump");
            animator.ResetTrigger("Roll");
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("HeavyAttack");
            animator.ResetTrigger("CounterBack");
            CancelShieldGuard();
            animator.SetBool("Defense", false);
            animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
            if (PI.jump)
            {
                animator.ResetTrigger("JumpHeavyAttack");
                animator.ResetTrigger("JumpAttack");
                animator.SetTrigger("Jump");
                waitingForJumpState = true;
                bool canChainJumpAttack = actorManager == null || actorManager.stateManager == null ||
                    actorManager.stateManager.Stamina > jumpStaminaCost;
                if (!twoHandRequested && canChainJumpAttack) TryJumpAttack();
            }
            else
            {
                rollRequestDirection = requestedDodgeDir;
                animator.SetBool("DodgeMoving", rollRequestDirection != Vector3.zero);
                animator.SetFloat("RollSpeed", 1f);
                animator.SetTrigger("Roll");
            }
            return true;
        }

        if (TryGuardCounter(twoHandRequested))
        {
            queuedHeavyAttackDevice = null;
            return true;
        }

        if (TryStartHeavyAttack(!twoHandRequested && canProcessActions, isGround, isAttacking)) return true;

        if (!twoHandRequested && canStartMovementAction && TryRunAttack()) return true;

        // 普通输入允许且游戏未暂停：角色可以从地面起手，或在攻击期间提交后续轻攻击。
        // 动画事件仍会清除提前输入的Attack；这里不保存另一份连段缓冲。
        // 攻击正在退出到受击、死亡或地面时不再提交连段，避免把Attack留给之后的状态。
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        bool heavyAttack = IsHeavyAttackPreparation(current) || IsHeavyAttackPreparation(next) ||
            current.IsName("HeavyAttack") || next.IsName("HeavyAttack");
        bool movementAttack = current.IsName("RunAttack") || next.IsName("RunAttack") ||
            current.IsName("RollAttack") || next.IsName("RollAttack") ||
            current.IsName("BackStepAttack") || next.IsName("BackStepAttack") ||
            current.IsName("GuardCounter") || next.IsName("GuardCounter");
        bool canContinueAttack = isAttacking && !heavyAttack && !movementAttack && (!animator.IsInTransition(0) ||
            next.IsTag("AttackTagL") || next.IsTag("AttackTagR"));
        // 站在已破韧或被弹反跪地的敌人正前方按右手轻击键时，直接触发正面处决，无需额外切换按E键。
        if (!twoHandRequested && canProcessActions && PI.RB && isGround && !isAttacking && actorManager.interactionManager != null)
        {
            EventCasterManager frontExecution = actorManager.interactionManager.FindHighestPriorityEvent();
            if (frontExecution != null && frontExecution.EventName == "StabFront")
            {
                InvokeInteraction();
                return true;
            }
        }

        if (!twoHandRequested && canProcessActions && (PI.LB || PI.RB) && (isGround || canContinueAttack))
        {
            // 判断左右手攻击
            // 在 ABC 攻击的转换中也要设置一遍, 否则会导致按 L1 后按 R1, 仍然进行左手攻击
            if (actorManager.weaponManager.IsTwoHandShield)
                lightAttackSubmitted = TryShieldLightAttack(isGround, current);
            else if (TryGetAttackHand(PI.RB, PI.LB, out string side) && HasAvailableStamina())
                lightAttackSubmitted = TryLightAttack(side);
        }

        if (!twoHandRequested && canProcessActions && !isAttacking && ShieldParryPressed() && isGround &&
            HasAvailableStamina())
            animator.SetTrigger("CounterBack");

        if (actorManager.weaponManager.IsTwoHandShield)
        {
            UpdateShieldGuard(!twoHandRequested && !lightAttackSubmitted && !isAttacking && isGround);
            return lightAttackSubmitted;
        }

        string shieldSide = actorManager.weaponManager.ShieldSide;
        bool defenseHeld = shieldSide == "L" ? PI.defense : ((PlayerInputInterface)PI).RightDefenseHeld;
        if (!twoHandRequested && canProcessActions && !isAttacking && (isGround || CheckState("Block")) && shieldSide != null)
        {
            // 不能写在 if 里面, 否则 Defense 将一直为 true, 导致下一次举盾时没有任何动画过渡
            animator.SetBool("Defense", defenseHeld);
            int layer = animator.GetLayerIndex("Defense");
            // 抬盾时把上身交给动作；松手后逐渐交回移动层，让放盾动作和当前步态衔接。
            if (defenseHeld) FadeInGuardLayer(layer, 0.22f);
            else animator.SetLayerWeight(layer, Mathf.MoveTowards(animator.GetLayerWeight(layer), 0f, Time.deltaTime / 0.24f));
        }
        else
        {
            // 角色不能举盾时，把Defense设为false；否则只隐藏防御层，Animator仍可能保留之前的防御状态。
            animator.SetBool("Defense", false);
            animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
        }

        return lightAttackSubmitted;
    }

    /// <summary>共持盾按住对侧轻击键举盾，挡击期间仍读取该键是否按住；全身挡击时隐藏上身叠加动画。</summary>
    private void UpdateShieldGuard(bool canRaise)
    {
        int layer = animator.GetLayerIndex("Shield Guard");
        bool blocking = actorManager.stateManager.IsShieldBlocking();
        if (!CanProcessActionWithLockedInput() || !animator.GetBool("IsGround") ||
            (!blocking && (!canRaise || !PI.inputEnabled || animator.IsInTransition(0))))
        {
            CancelShieldGuard();
            return;
        }

        // 挡击会锁住普通输入。只从当前设备读取举盾键，以便松手仍能立即解除防御。
        PlayerInputInterface input = blocking && !PI.inputEnabled ? ((InputManager)PI).ActiveDevice : (PlayerInputInterface)PI;
        bool held = input != null && input.isActiveAndEnabled &&
            (actorManager.weaponManager.TwoHandSide == "L" ? input.RightDefenseHeld : input.defense);

        if (blocking)
        {
            // 松手结束这次防御。挡击期间重新按住，等回到站地后再举盾。
            if (!held) CancelShieldGuard();
            return;
        }

        animator.SetBool("ShieldGuardHeld", held);
        bool playingGuard = !animator.GetCurrentAnimatorStateInfo(layer).IsName("Idle") || animator.IsInTransition(layer);
        if (held) FadeInGuardLayer(layer, 0.18f);
        else if (!playingGuard) animator.SetLayerWeight(layer, 0f);
    }

    /// <summary>按举盾过渡的时长逐步增加防御层权重，避免第一帧直接覆盖手臂姿势。</summary>
    private void FadeInGuardLayer(int layer, float duration)
    {
        float weight = animator.GetLayerWeight(layer);
        animator.SetLayerWeight(layer, Mathf.MoveTowards(weight, 1f, Time.deltaTime / duration));
    }

    /// <summary>立即清除共持格挡请求和上身动画，下一次举盾从起手开始。</summary>
    internal void CancelShieldGuard()
    {
        int layer = animator.GetLayerIndex("Shield Guard");
        if (layer < 0) return;
        animator.SetBool("ShieldGuardHeld", false);
        if (!animator.GetCurrentAnimatorStateInfo(layer).IsName("Idle") || animator.IsInTransition(layer))
            animator.Play("Shield Guard.Idle", layer, 0f);
        animator.SetLayerWeight(layer, 0f);
    }

    /// <summary>攻击已经开始混回Ground时记下的重击。回到Ground后只消费一次。</summary>
    private PlayerInputInterface queuedHeavyAttackDevice;
    /// <summary>收招期间保存的重击来自哪只手，避免左键与右键的请求被混淆。</summary>
    private string queuedHeavyAttackSide;

    /// <summary>第一段盾击在原片第 26 帧接第二段，与 Animator 的退出时间一致。</summary>
    private const float ShieldComboExit = 26f / 46f;

    /// <summary>共持盾用本侧轻击键起手；第一段开始挥盾后可提前按一次接第二段。</summary>
    private bool TryShieldLightAttack(bool isGround, AnimatorStateInfo current)
    {
        bool pressed = ShieldAttackPressed();
        if (!pressed || !animator.GetBool("IsGround") || animator.IsInTransition(0)) return false;

        bool canChain = current.IsName("ShieldAttackA") &&
            current.normalizedTime >= 12f / 46f && current.normalizedTime < ShieldComboExit;
        if (!isGround && !canChain) return false;
        if (!HasAvailableStamina()) return false;

        animator.SetTrigger("ShieldAttack");
        return true;
    }

    /// <summary>读取共持盾所在侧的轻击，供普通盾击和跑攻共用。</summary>
    private bool ShieldAttackPressed() => actorManager.weaponManager.TwoHandSide == "L" ? PI.LB : PI.RB;

    /// <summary>按输入选择可攻击的装备槽；共持时只接受该武器所在手的攻击键。</summary>
    private bool TryGetAttackHand(bool rightPressed, bool leftPressed, out string side)
    {
        string twoHandSide = actorManager.weaponManager.TwoHandSide;
        side = twoHandSide ?? (leftPressed && CanAttackWithHand("L") ? "L" : "R");
        bool pressed = side == "L" ? leftPressed : rightPressed;
        return pressed && CanAttackWithHand(side);
    }

    /// <summary>盾牌所在手的重击键用于弹反，不把剑的重击误当成盾牌动作。</summary>
    private bool ShieldParryPressed()
    {
        string side = actorManager.weaponManager.ShieldSide;
        return side == "L" ? PI.LT : side == "R" && PI.RT;
    }

    /// <summary>共用特殊攻击动画按实际挥剑手镜像；左槽共持也由左手主握。</summary>
    private void SelectAttackHand(string side)
    {
        animator.SetBool("L1R0", side == "L");
    }

    /// <summary>地面移动和重击混回Ground时可直接蓄力。其他攻击收招时保留一次按下。</summary>
    private bool TryStartHeavyAttack(bool allowed, bool inGround, bool isAttacking)
    {
        PlayerInputInterface input = (PlayerInputInterface)PI;
        bool pressed = TryGetAttackHand(PI.RT, input.LeftHeavyAttackPressed, out string side);
        PlayerInputInterface device = pressed ? (PI as InputManager)?.ActiveDevice : queuedHeavyAttackDevice;
        if (!pressed) side = queuedHeavyAttackSide;
        queuedHeavyAttackDevice = null;
        if (!allowed || device == null || !device.isActiveAndEnabled || !animator.GetBool("IsGround") ||
            ShieldParryPressed() || side == null || !CanAttackWithHand(side)) return false;

        bool returningFromAttack = isAttacking && animator.IsInTransition(0) &&
            animator.GetNextAnimatorStateInfo(0).IsName("Ground");
        bool canInterruptHeavyRecovery = returningFromAttack && animator.GetCurrentAnimatorStateInfo(0).IsName("HeavyAttack");
        if ((!inGround || isAttacking) && !canInterruptHeavyRecovery)
        {
            if (returningFromAttack)
            {
                queuedHeavyAttackDevice = device;
                queuedHeavyAttackSide = side;
                queuedHeavyUsesLeftInput = pressed ? side == "L" : queuedHeavyUsesLeftInput;
            }
            return false;
        }

        if (!HasAvailableStamina()) return false;

        animator.SetBool("Defense", false);
        animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("HeavyAttackRelease");
        animator.ResetTrigger("HeavyAttackCancel");
        SelectAttackHand(side);
        heavyAttackSide = side;
        heavyUsesLeftInput = pressed ? side == "L" : queuedHeavyUsesLeftInput;
        heavyAttackDevice = device;
        heavyChargeStartedAt = Time.time;
        HeavyAttackDamageMultiplier = 1.5f;
        animator.SetTrigger("HeavyAttack");
        return true;
    }

    /// <summary>重击完整蓄力后的伤害倍率。</summary>
    private const float FullHeavyAttackMultiplier = 2.25f;
    /// <summary>本次蓄力实际使用的武器槽。</summary>
    private string heavyAttackSide;
    /// <summary>本次蓄力是否由左手重击键发起，松手仍检查原按键。</summary>
    private bool heavyUsesLeftInput;
    /// <summary>收招中记下的重击是否来自左手重击键。</summary>
    private bool queuedHeavyUsesLeftInput;

    /// <summary>这次重击开始蓄力的游戏时间。负值表示当前没有正在蓄力的重击。</summary>
    private float heavyChargeStartedAt = -1f;

    /// <summary>发起重击的设备。蓄力中切换镜头或操作其他设备时，仍由这个设备的松手决定何时出刀。</summary>
    private PlayerInputInterface heavyAttackDevice;

    /// <summary>本次重击出刀时确定的伤害倍率，供武器实际命中时读取。</summary>
    internal float HeavyAttackDamageMultiplier { get; private set; } = 1.5f;

    /// <summary>判断当前状态是否正在抬剑蓄力。</summary>
    private static bool IsHeavyAttackPreparation(AnimatorStateInfo state)
    {
        return state.IsName("HeavyAttackWindup");
    }

    /// <summary>蓄力过程中读取发起设备，松手时记录伤害倍率并让Animator出刀。</summary>
    private bool UpdateHeavyCharge()
    {
        if (heavyChargeStartedAt < 0f) return false;

        AnimatorStateInfo state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        bool preparing = IsHeavyAttackPreparation(state);
        // Animator按物理帧更新时，提交重击后可能仍停在Ground，须保留请求直到它开始抬剑。
        bool waitingForWindup = state.IsName("Ground");
        if ((!preparing && !waitingForWindup) || !CanProcessActions() || !animator.GetBool("IsGround") ||
            heavyAttackDevice == null || !heavyAttackDevice.isActiveAndEnabled ||
            !CanAttackWithHand(heavyAttackSide))
        {
            CancelHeavyCharge(preparing);
            return preparing;
        }

        if (heavyUsesLeftInput ? heavyAttackDevice.LeftHeavyAttackHeld : heavyAttackDevice.HeavyAttackHeld) return true;

        float heldSeconds = Time.time - heavyChargeStartedAt;
        HeavyAttackDamageMultiplier = Mathf.Lerp(1.5f, FullHeavyAttackMultiplier, Mathf.InverseLerp(0.25f, 0.9f, heldSeconds));
        heavyChargeStartedAt = -1f;
        heavyAttackDevice = null;
        animator.SetTrigger("HeavyAttackRelease");
        return true;
    }

    /// <summary>Animator进入挥刀。蓄力计时还在时，说明是准备片段播完后自动出刀。</summary>
    public void OnHeavyAttackEnter()
    {
        if (heavyChargeStartedAt < 0f) return;

        HeavyAttackDamageMultiplier = FullHeavyAttackMultiplier;
        heavyChargeStartedAt = -1f;
        heavyAttackDevice = null;
    }

    /// <summary>取消未出刀的重击。若仍在蓄力状态，走取消过渡恢复站地。</summary>
    private void CancelHeavyCharge(bool preparing)
    {
        heavyChargeStartedAt = -1f;
        heavyAttackDevice = null;
        animator.ResetTrigger("HeavyAttack");
        animator.ResetTrigger("HeavyAttackRelease");
        if (preparing) animator.SetTrigger("HeavyAttackCancel");
    }

    /// <summary>最近一次盾牌格挡允许反击的截止时间，零表示没有可用反击。</summary>
    private float guardCounterUntil;

    /// <summary>由伤害结算的实际格挡分支通知，允许玩家在0.8秒内尝试一次反击。</summary>
    internal void RecordSuccessfulGuard()
    {
        guardCounterUntil = Time.time + 0.8f;
    }

    /// <summary>在格挡或恢复站地期间消费重击输入，提交本次格挡后的专用反击。</summary>
    private bool TryGuardCounter(bool twoHandRequested)
    {
        if (guardCounterUntil <= Time.time) return false;

        AnimatorStateInfo state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (twoHandRequested || actorManager.weaponManager.ShieldSide == null || !CanProcessActionWithLockedInput() ||
            (!state.IsName("Block") && !state.IsName("Ground")))
        {
            guardCounterUntil = 0f;
            return false;
        }

        InputManager input = PI as InputManager;
        bool rightPressed = PI.RT || (input != null && input.LockedHeavyAttackPressed);
        bool leftPressed = ((PlayerInputInterface)PI).LeftHeavyAttackPressed || (input != null && input.LockedLeftHeavyAttackPressed);
        if (!animator.GetBool("IsGround") || !TryGetAttackHand(rightPressed, leftPressed, out string side)) return false;
        if (!HasAvailableStamina()) return false;
        SelectAttackHand(side);

        guardCounterUntil = 0f;
        actorManager.stateManager.IsDefense = false;
        animator.SetBool("Defense", false);
        animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("HeavyAttack");
        animator.SetTrigger("GuardCounter");
        return true;
    }

    /// <summary>玩家在地面快跑中按本侧轻击时，提交剑或共持盾的跑攻。</summary>
    private bool TryRunAttack()
    {
        if (!PI.run || !((PlayerInputInterface)PI).HasMovementInput || animator.IsInTransition(0) ||
            ShieldParryPressed()) return false;

        if (actorManager.weaponManager.IsTwoHandShield)
        {
            if (!ShieldAttackPressed()) return false;
            SelectAttackHand(actorManager.weaponManager.TwoHandSide);
            CancelShieldGuard();
        }
        else if (!HasMovementAttackInput(PI.RB, PI.LB)) return false;
        if (!HasAvailableStamina()) return false;

        animator.SetBool("Defense", false);
        animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
        animator.ResetTrigger("Attack");
        animator.SetTrigger("RunAttack");
        return true;
    }

    /// <summary>移动攻击检查实际按下的手，并让共用动画与武器碰撞使用相同的手。</summary>
    private bool HasMovementAttackInput(bool rightPressed, bool leftPressed)
    {
        if (!TryGetAttackHand(rightPressed, leftPressed, out string side)) return false;
        SelectAttackHand(side);
        return true;
    }

    /// <summary>与Animator的闪避接招退出时间一致，对应前滚第22帧和后跳第20帧。</summary>
    private const float DodgeAttackStart = 2f / 3f;

    /// <summary>从开始闪避到完全站稳前接收一次轻击。Animator在动作收尾时进入对应的移动攻击。</summary>
    private bool TryDodgeAttack()
    {
        if (!(PI is InputManager input) || Time.timeScale <= 0 || animator.GetBool("Lock"))
            return false;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        AnimatorStateInfo dodge = animator.IsInTransition(0) && !next.IsName("Ground") ? next : current;
        bool rolling = dodge.IsName("Roll");
        if ((!rolling && !dodge.IsName("BackJump")) || !HasMovementAttackInput(input.RB || input.LockedLightAttackPressed,
            input.LB || input.LockedLeftLightAttackPressed))
            return false;
        if (!HasAvailableStamina()) return false;

        if (dodge.normalizedTime >= DodgeAttackStart)
            animator.SetTrigger(rolling ? "RollAttackLate" : "BackStepAttackLate");
        else
            animator.SetTrigger(rolling ? "RollAttack" : "BackStepAttack");
        return true;
    }

    /// <summary>玩家已经提交本次起跳，但 Animator 还在站地状态。期间按下重击也能接这次跳跃。</summary>
    private bool waitingForJumpState;

    /// <summary>接受本次起跳时和离地后的重击按下。Animator 从 Jump 消费重击触发器，普通跳跃轻击仍在离地后提交。</summary>
    private bool TryJumpAttack()
    {
        if (!(PI is InputManager input) || !CanProcessActionWithLockedInput())
        {
            waitingForJumpState = false;
            return false;
        }

        AnimatorStateInfo target = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
        waitingForJumpState &= target.IsName("Ground");
        bool airborneJump = target.IsName("Jump") && !animator.GetBool("IsGround");
        if (!waitingForJumpState && !airborneJump) return false;

        // 起跳前输入代理输出普通按下。起跳锁住移动输入后，同一扳机改由锁定期间的按下快照传递。
        bool heavy = TryGetAttackHand(input.RT || input.LockedHeavyAttackPressed,
            input.LeftHeavyAttackPressed || input.LockedLeftHeavyAttackPressed, out string side);
        if (!heavy && (!airborneJump ||
            !TryGetAttackHand(input.LockedLightAttackPressed, input.LockedLeftLightAttackPressed, out side))) return false;
        if (!HasAvailableStamina()) return false;
        SelectAttackHand(side);
        animator.SetTrigger(heavy ? "JumpHeavyAttack" : "JumpAttack");
        return true;
    }

    /// <summary>背包开关时先清角色位移，再让InputManager清普通输入、视角输入和待领取快照。</summary>
    public override void ResetGameplayForInventory()
    {
        base.ResetGameplayForInventory();
        waitingForJumpState = false;
        guardCounterUntil = 0f;
        if (animator != null)
        {
            AnimatorStateInfo state = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            animator.ResetTrigger("ShieldAttack");
            CancelShieldGuard();
            bool preparing = IsHeavyAttackPreparation(state);
            if (preparing || heavyChargeStartedAt >= 0f) CancelHeavyCharge(preparing);
        }
        if (PI is InputManager inputManager) inputManager.ResetGameplayInputForInventory();
    }

    /// <summary>将玩家传送或脱离卡死至指定安全地面坐标与朝向，清空残留空中滑行速度并立即恢复地面可行动状态。</summary>
    public void ForceTeleportAndRecoverGround(Vector3 targetPosition, Quaternion targetRotation)
    {
        if (IsDead || IsExecuting) return;
        if (cameraController != null && cameraController.LockState)
            cameraController.LockOff();

        ResetGameplayForInventory();

        transform.SetPositionAndRotation(targetPosition, targetRotation);
        if (PlayerModel != null)
            PlayerModel.transform.rotation = targetRotation;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
        {
            body.position = targetPosition;
            body.rotation = targetRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        if (cameraController != null)
            cameraController.SyncAfterTeleport(targetRotation.eulerAngles.y);

        SetGroundSurfaceNormal(Vector3.up);
        animator.SetBool("IsGround", true);
        animator.SetBool("JumpLongFall", false);
        animator.SetBool("Lock", false);
        animator.SetFloat("Forward", 0f);
        animator.SetFloat("Right", 0f);
        OnLandEnter();
        OnGroundEnter();
        animator.Play("Base Layer.LocalMotion.Ground", 0, 0f);
        animator.Update(0f);
    }
}
