using UnityEngine;

/// <summary>玩家专用控制器，负责背包请求、交互、锁定按键和战斗输入判断；实际运动和动画回调复用ActorController。</summary>
public class PlayerController : ActorController
{
    /// <summary>先指定玩家的InputManager，再让共用控制器缓存模型、刚体和其他角色组件。</summary>
    protected override void Awake()
    {
        if (CompareTag("Player")) PI = GetComponent<InputManager>();
        base.Awake();
    }

    /// <summary>先处理背包请求，再处理玩家动作；没有被背包或死亡条件阻止时，更新共用运动。</summary>
    protected override void Update()
    {
        if (IsExecuting) return;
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

        // 玩家操作处理完后，调用共用方法更新动画、朝向和普通移动速度。
        UpdateCommonMovement();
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
            // Esc保留原返回规则；Options开合优先于Circle取消，Circle不能关闭整个背包。
            if (snapshot.HasRequest(InventoryInputRequest.CloseInventory)) TryCloseInventory();
            else if (snapshot.HasRequest(InventoryInputRequest.OpenInventory)) TryToggleInventory();
            else if (snapshot.HasRequest(InventoryInputRequest.CancelInventoryAction))
            {
                if (inventory.IsOpen) inventory.panelUI.TryCancelItemActions();
            }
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
    public override bool TryToggleInventory()
    {
        if (actorManager == null || actorManager.inventoryManager == null) return false;
        return actorManager.inventoryManager.ToggleOpen();
    }

    /// <summary>Esc先取消库存操作菜单或丢弃确认窗，没有窗口时才关闭背包；手柄Circle不调用此入口。</summary>
    public override bool TryCloseInventory()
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
    public override bool CanOpenInventory()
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
    /// 处理玩家战斗输入；攻击期间只接受后续轻攻击，不执行跳跃、翻滚、重攻击、弹反或防御。
    /// twoHandRequested为true表示本帧处理了单手或双手持切换请求，跳过轻攻击和弹反，跳跃及翻滚仍按原规则处理。
    /// 返回本帧是否已提交跳跃、闪避或轻攻击，供Update阻止同帧交互；这个结果不保存到下一帧。
    /// </summary>
    private bool UpdateCombatActions(bool twoHandRequested)
    {
        // 角色控制器直接读当前动画和过渡目标，避免Ground刚开始过渡到攻击时仍执行其他动作。
        bool isAttacking = IsInAttackState();
        bool lightAttackSubmitted = false;

        // 同帧只提交一个动作；接地、当前Ground以及过渡目标都满足时才允许起跳或闪避。
        bool canStartMovementAction = PI.inputEnabled && Time.timeScale > 0 && !IsDead && !IsExecuting &&
            !animator.GetBool("Lock") && !actorManager.directorManager.IsPlaying() &&
            animator.GetBool("IsGround") && CheckState("Ground") &&
            (!animator.IsInTransition(0) || animator.GetNextAnimatorStateInfo(0).IsName("Ground")) &&
            CurrentLoadLevel != EquipLoadLevel.Overloaded;
        if (canStartMovementAction && (PI.jump || PI.roll))
        {
            animator.ResetTrigger("Jump");
            animator.ResetTrigger("Roll");
            animator.ResetTrigger("Attack");
            animator.ResetTrigger("CounterBack");
            animator.SetBool("Defense", false);
            animator.SetLayerWeight(animator.GetLayerIndex("Defense"), 0);
            if (PI.jump) animator.SetTrigger("Jump");
            else
            {
                animator.SetBool("DodgeMoving", ((PlayerInputInterface)PI).HasMovementInput);
                animator.SetFloat("RollSpeed", GetRollAnimationSpeed(CurrentLoadLevel));
                animator.SetTrigger("Roll");
            }
            canAttack = false;
            return true;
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
                if (leftIsShield == false) lightAttackSubmitted = TryLightAttack("L");
            }
            else
            {
                lightAttackSubmitted = TryLightAttack("R");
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

    /// <summary>背包开关时先清角色位移，再让InputManager清普通输入、视角输入和待领取快照。</summary>
    public override void ResetGameplayForInventory()
    {
        base.ResetGameplayForInventory();
        if (PI is InputManager inputManager) inputManager.ResetGameplayInputForInventory();
    }
}
