using UnityEngine;

/// <summary>连接角色动作、战斗、交互、生命值和Timeline，负责命中与死亡的实际结算。</summary>
public class ActorManager : MonoBehaviour
{
    /// <summary>最近成功弹反本角色的攻击者，其他角色不能借用这次弹反机会。</summary>
    private ActorManager parriedBy;
    /// <summary>同物体的角色控制器，负责动作、移动和背包输入消费。</summary>
    public ActorController actorController;

    /// <summary>角色的战斗判定管理器，通过Bind建立双向引用。</summary>
    [Header("如果空则自动生成")]
    public BattleManager battleManager;
    /// <summary>角色的武器管理器，通过Bind建立双向引用。</summary>
    public WeaponManager weaponManager;
    /// <summary>角色的生命值与动画状态管理器，通过Bind建立双向引用。</summary>
    public StateManager stateManager;
    /// <summary>角色的Timeline播放管理器，通过Bind建立双向引用。</summary>
    public DirectorManager directorManager;
    /// <summary>角色的交互检测管理器，通过Bind建立双向引用。</summary>
    public InteractionManager interactionManager;
    /// <summary>玩家背包挂在PlayerModel上，沿用Bind建立双向引用；敌人本批不创建背包。</summary>
    public InventoryManager inventoryManager;

    /// <summary>右手武器单手持握时使用的动画覆盖控制器。</summary>
    [Header("双持切换")]
    public AnimatorOverrideController OneHand;
    /// <summary>右手武器双手持握时使用的动画覆盖控制器。</summary>
    public AnimatorOverrideController TwoHands;

    void Awake()
    {
        actorController = GetComponent<ActorController>();

        GameObject model = actorController.PlayerModel;

        GameObject sensor = transform.Find("Sensor").gameObject;

        // ActorManager 和 BattleManager 双向连接
        battleManager = Bind<BattleManager>(sensor);

        // ActorManager 和 WeaponManager 双向连接
        weaponManager = Bind<WeaponManager>(model);

        if (CompareTag("Player")) inventoryManager = Bind<InventoryManager>(model);

        // ActorManager 和 StateManager 双向连接
        stateManager = Bind<StateManager>(gameObject);

        // ActorManager 和 DirectorManager 双向连接
        directorManager = Bind<DirectorManager>(gameObject);

        // Sensor 和 InteractionManager 双向连接
        interactionManager = Bind<InteractionManager>(sensor);

        actorController.OnAction += DoAction;
    }

    /// <summary>
    /// 背包关闭且本帧没有开关背包、角色没有攻击或过渡到攻击、Timeline未播放时，执行范围内优先级最高的有效交互事件。
    /// 正面处决需要成功弹反，背刺需要后方站位；导演管理器统一检查距离、朝向并锁定双方。开箱和拉杆仍检查90度朝向。
    /// 选中目标后失败，不改执行低优先级事件；拾取成功后关闭事件、移出列表并隐藏拾取物。
    /// </summary>
    public void DoAction()
    {
        if (actorController.IsExecuting) return;
        // 背包打开或本帧刚开关：角色管理器不执行拾取、开箱、拉杆、检查点休息或处决。
        if (inventoryManager != null && (inventoryManager.IsOpen || inventoryManager.LastVisibilityChangeFrame == Time.frameCount)) return;

        // 角色攻击期间仍能读取方向和轻攻击，但不能同时处决、开箱、拉杆或拾取。
        // 所有DoAction调用共用这个守卫，不只依赖角色控制器的按键入口。
        if (actorController != null && actorController.IsInAttackState()) return;

        // 交互或Timeline引用未就绪、Timeline正在播放：角色管理器不开始另一段交互。
        if (interactionManager == null || directorManager == null || directorManager.IsPlaying()) return;

        // 交互管理器先选择一个有效目标；角色管理器只执行这个目标，不按列表进入顺序跨类型选择。
        EventCasterManager evt = interactionManager.FindHighestPriorityEvent();
        if (evt == null) return;

        if (evt.EventName == "StabFront")
        {
            // 正面处决和背刺共用原Timeline，入口在导演管理器中检查并决定对齐方向。
            directorManager.PlayTimeline("StabTimeline", this, evt.actorManager);
        }
        else if (evt.EventName == "OpenBox")
        {
            GameObject targetObj = evt.interactiveObjectController.gameObject;

            // 判断人物朝向能否开箱, 这个角度是 actorManager 的方向, 不是箱子的方向, 需要重点注意!!!!!
            if (battleManager.CalculateCounterBackValid(actorController.PlayerModel, targetObj, 90))
            {
                evt.Active = false;

                // 把玩家移动到箱子正前方
                Transform targetTransform = evt.interactiveObjectController.transform;
                transform.position = targetTransform.position + targetTransform.TransformVector(evt.offset);

                // 让玩家正面朝向箱子
                actorController.PlayerModel.transform.LookAt(targetObj.transform, Vector3.up);

                directorManager.PlayTimeline("OpenBox", this, evt.interactiveObjectController);
            }
        }
        else if (evt.EventName == "LeverUp")
        {
            GameObject targetObj = evt.interactiveObjectController.gameObject;

            // 判断人物朝向能否拉杆, 这个角度是 actorManager 的方向, 不是拉杆的方向
            if (battleManager.CalculateCounterBackValid(actorController.PlayerModel, targetObj, 90))
            {
                evt.Active = false;

                // 把玩家移动到拉杆正前方
                Transform targetTransform = evt.interactiveObjectController.transform;
                transform.position = targetTransform.position + targetTransform.TransformVector(evt.offset);

                // 让玩家正面朝向拉杆
                actorController.PlayerModel.transform.LookAt(targetObj.transform, Vector3.up);

                directorManager.PlayTimeline("LeverUp", this, evt.interactiveObjectController);
            }
        }
        else if (evt.EventName == "Checkpoint")
        {
            // 玩家按E或△选中检查点后，把固定复活位置交给存档协调组件；检查点保持可交互，之后仍可再次休息。
            SaveGameManager.Instance.RestAtCheckpoint(evt.checkpointSpawnPoint);
        }
        else if (evt.EventName == "Pickup")
        {
            // 玩家背包和普通输入必须可用；外部暂停、死亡或Animator锁定时不拾取。
            if (!CompareTag("Player") || inventoryManager == null || !inventoryManager.isActiveAndEnabled ||
                actorController == null || !actorController.isActiveAndEnabled || actorController.IsDead ||
                actorController.PI == null || !actorController.PI.isActiveAndEnabled || !actorController.PI.inputEnabled ||
                Time.timeScale <= 0 || actorController.animator == null || actorController.animator.GetBool("Lock")) return;

            // 添加返回0时保留拾取物，玩家之后仍可拾取。
            int added = inventoryManager.AddItem(evt.pickupItem, evt.pickupCount);
            if (added == 0) return;

            // 物品已经成功加入背包，这里根据dropId区分地面物品的来源，更新对应存档记录。
            // dropId为空：这是提前放在场景里的拾取物，记录玩家已经捡过它，读档时隐藏原物体（SAVE-4a）。
            // dropId非空：这是玩家从背包丢出的物品，删除这份掉落记录，读档时不再生成它（SAVE-4c）。
            // 宝箱奖励由Timeline直接加入背包，不经过这里；宝箱打开状态由SceneChestSave记录（SAVE-4b）。
            // 后续保存协调脚本等本次拾取全部结束后，再一起采集库存和地面进度。
            if (string.IsNullOrEmpty(evt.dropId)) inventoryManager.PickupSave.RecordCollected(evt);
            else inventoryManager.DropSave.RecordCollected(evt);

            // 添加成功：角色管理器主动移出事件，不依赖物体隐藏后是否收到OnTriggerExit。
            evt.Active = false;
            interactionManager.overlapEvents.Remove(evt);
            evt.gameObject.SetActive(false);
        }
    }

    private T Bind<T>(GameObject gameObject) where T : ActorManagerInterface
    {
        T temp = gameObject.GetComponent<T>();
        if (temp == null)
        {
            temp = gameObject.AddComponent<T>();
        }
        temp.actorManager = this;
        return temp;
    }

    /// <summary>接收武器和近似命中信息，沿用遮挡、弹反、无敌和格挡规则；通过伤害判定时把位置与方向交给HitOrDie。</summary>
    public void TryDamage(WeaponController targetWeaponController, bool attackValid, bool counterBackValid, Vector3 hitPosition, Vector3 hitDirection)
    {
        // 武器卸下后，旧碰撞体要到帧末才销毁；如果对应控制器的WeaponData已经清空，TryDamage不再处理这次命中。
        if (targetWeaponController == null || targetWeaponController.weaponData == null) return;
        // 处决双方从开始这一刻就免疫普通碰撞伤害，也不能用旧攻击碰撞体伤害第三方。
        if (actorController.IsExecuting || targetWeaponController.weaponManager.actorManager.actorController.IsExecuting) return;
        // 武器碰到身体时，再从攻击者身体检查到受击者身体之间有没有墙。
        // 例如敌人已经开始挥刀，玩家随后躲到墙后：即使剑的触发器穿过墙碰到玩家，也不扣血、不格挡、不弹反。
        // 玩家攻击敌人也使用同一个入口，避免只有敌人的武器不能穿墙，玩家的武器却仍能穿墙。
        if (!targetWeaponController.weaponManager.actorManager.battleManager.HasClearAttackPath(transform)) return;
        // 1. 完美弹反判定：如果在弹反判定帧内被击中
        if (stateManager.IsCounterBackSuccess)
        {
            if (counterBackValid)
            {
                // 让攻击方进入大硬直（处决状态）
                targetWeaponController.weaponManager.actorManager.Stunned(this);
            }
        }
        // 2. 弹反失败判定：瞎按弹反，或者在前后摇破绽期间被击中
        else if (stateManager.IsCounterBackFailure)
        {
            if (attackValid)
            {
                // 正常扣血，但不播放受击动画（保留弹反失败的动画破绽，也就是所谓的伪霸体）
                HitOrDie(targetWeaponController, false, hitPosition, hitDirection);
            }
        }
        // 3. 无敌帧判定：在翻滚或后跳的无敌期间被击中
        else if (stateManager.IsInvincible)
        {
            // 免疫伤害，直接跳过处理
            return;
        }
        // 4. 防御判定：举盾状态下被击中
        else if (stateManager.IsDefense)
        {
            // 触发格挡动作（不扣血，或者可以扩展为扣减体力值/削韧）
            Block();
        }
        // 5. 默认判定：没有其他保护状态，结结实实挨打
        else
        {
            if (attackValid)
            {
                // 扣血并播放正常的受击硬直动画
                HitOrDie(targetWeaponController, true, hitPosition, hitDirection);
            }
        }
    }

    /// <summary>成功弹反时让原攻击者进入Stunned，并只给这次弹反者开放硬直期间的正面处决机会。</summary>
    public void Stunned(ActorManager parryingActor)
    {
        parriedBy = parryingActor;
        actorController.IssueTrigger("Stunned");
    }

    /// <summary>导演管理器选择正面处决时检查：必须是刚才的弹反者，且敌人仍在弹反硬直中，没有开始退出。</summary>
    public bool CanBeRipostedBy(ActorManager attacker)
    {
        if (parriedBy != attacker) return false;
        bool stunned = actorController.CheckState("Stunned") || actorController.CheckState("StunnedIdle");
        AnimatorStateInfo next = actorController.animator.GetNextAnimatorStateInfo(0);
        bool leavingStun = actorController.animator.IsInTransition(0) && !next.IsName("Stunned") && !next.IsName("StunnedIdle");
        return stunned && !leavingStun;
    }

    public void Block()
    {
        actorController.IssueTrigger("Block");
    }

    /// <summary>按武器攻击力和倍率扣血并喷血；普通命中立即受击或死亡，处决可延迟到Timeline结束再播放死亡。</summary>
    public void HitOrDie(WeaponController targetWeaponController, bool doHitAnimation, Vector3 hitPosition, Vector3 hitDirection,
        float damageMultiplier = 1f, bool deferDeath = false)
    {
        if (stateManager.HP <= 0)
        {

        }
        else
        {
            // 记住扣血前的生命值；攻击力为0等没有实际掉血的情况，不让敌人因此发现玩家。
            float hpBeforeDamage = stateManager.HP;
            stateManager.ChangeHP(-1 * targetWeaponController.GetAtk() * damageMultiplier);
            // 扣血后再触发，普通伤害与致命伤害都喷血；零伤害、已死亡及没有通过伤害判定的碰撞不会触发。
            if (stateManager.HP < hpBeforeDamage && TryGetComponent(out BloodHitEffect blood))
                blood.Play(hitPosition, hitDirection);
            if (stateManager.HP > 0)
            {
                if (doHitAnimation)
                {
                    Hit();
                }

                // 先让原受击流程停止敌人的旧动作，再告诉敌人是谁造成了伤害。
                // 即使本次不播放受击动画，只要实际掉血且敌人还活着，也要记录攻击者；致死伤害只执行下面的死亡流程。
                if (stateManager.HP < hpBeforeDamage && actorController is EnemyController enemy)
                    enemy.NotifyDamageReceived(targetWeaponController.weaponManager.actorManager.transform);
            }
            else if (!deferDeath)
            {
                Die();
            }
        }
    }

    public void Hit()
    {
        actorController.IssueTrigger("OnHit");
    }

    /// <summary>触发死亡并关闭角色操作；玩家请求检查点复活，配置了死亡消融组件的敌人等待死亡动画后播放消融。</summary>
    public void Die()
    {
        actorController.IssueTrigger("Die");
        actorController.PI.inputEnabled = false;
        if (actorController.cameraController.LockState == true)
        {
            actorController.cameraController.LockProcess(null, false, false, false);
        }
        actorController.cameraController.enabled = false;
        // 这里后续可以改进
        actorController.IsDead = true;
        // 玩家死亡才请求检查点复活；敌人使用正式效果组件播放消融，休息或重新加载场景时重生。
        if (CompareTag("Player")) SaveGameManager.Instance.Respawn();
        else if (TryGetComponent(out EnemyDeathDissolve deathEffect)) deathEffect.PlayAfterDeath();
    }

    public void LockUnLockActorController(bool value)
    {
        // 双重判空：this 已被销毁、或控制器引用未就绪时直接返回，避免 NRE
        if (this == null || actorController == null) return;
        // 原处决的攻击者脚本轨道比受击者短，不能由较早结束的Clip提前解除整段处决的锁。
        if (actorController.IsExecuting && !value) return;

        // 通过输入系统发出 Lock 信号：锁住角色的输入/移动等控制器逻辑
        actorController.IssueBool("Lock", value);
    }

    public void ChangeDualHands(bool DualOn)
    {
        if (DualOn)
        {
            actorController.animator.runtimeAnimatorController = TwoHands;
        }
        else
        {
            actorController.animator.runtimeAnimatorController = OneHand;
        }
    }
}
