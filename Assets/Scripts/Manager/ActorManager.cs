using UnityEngine;

public class ActorManager : MonoBehaviour
{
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
    /// 处决不检查朝向；开箱和拉杆仍检查90度朝向并对齐玩家；拾取直接调用库存添加，不播放Timeline。
    /// 选中目标后失败，不改执行低优先级事件；拾取成功后关闭事件、移出列表并隐藏拾取物。
    /// </summary>
    public void DoAction()
    {
        // 背包打开或本帧刚开关：角色管理器不执行拾取、开箱、拉杆或处决。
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
            // 处决沿用原规则：角色管理器不检查朝向，也不在这里把事件的Active设为false。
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
        else if (evt.EventName == "Pickup")
        {
            // 玩家背包和普通输入必须可用；外部暂停、死亡或Animator锁定时不拾取。
            if (!CompareTag("Player") || inventoryManager == null || !inventoryManager.isActiveAndEnabled ||
                actorController == null || !actorController.isActiveAndEnabled || actorController.IsDead ||
                actorController.PI == null || !actorController.PI.isActiveAndEnabled || !actorController.PI.inputEnabled ||
                Time.timeScale <= 0 || actorController.animator == null || actorController.animator.GetBool("Lock")) return;

            GameObject pickupObject = evt.gameObject;
            // 角色管理器记住当前列表，避免库存监听者改变绑定后找不到本次需要移除的事件。
            var pickupEvents = interactionManager.overlapEvents;
            int added = 0;
            // AddItem返回前会通过NotifyChanges执行库存变化的监听方法；当前面板监听只刷新画面，不会再次拾取。
            // 例如以后某个监听方法又调用DoAction：本次添加还没返回，它就可能再次选择同一个拾取物。
            // 角色管理器先临时设置Active=false，让这个事件不能再次被选中；这一步不会隐藏场景物体。
            evt.Active = false;
            try
            {
                added = inventoryManager.AddItem(evt.pickupItem, evt.pickupCount);
            }
            finally
            {
                // finally在添加成功、返回0或抛异常时都会执行；成功时added大于0，不恢复Active。
                // 例如库存已有某itemId的堆叠上限99，拾取物同编号却配置为10：AddItem拒绝添加，返回0。
                // 又如库存正在通知一次添加的监听方法，假如某个监听方法又触发拾取：第二次AddItem会被库存拒绝，返回0。
                // 添加未正常返回时added仍是初始值0；事件还存在时，角色管理器恢复Active，让下一次请求可以重试。
                if (added == 0 && evt != null) evt.Active = true;
            }

            // 添加返回0：角色管理器结束本次拾取，事件已恢复为可交互，不移出列表、不隐藏物体。
            if (added == 0) return;

            // 添加成功：角色管理器主动移出事件，不依赖物体隐藏后是否收到OnTriggerExit。
            pickupEvents?.Remove(evt);
            // 监听者可能已经销毁拾取物；角色管理器只隐藏仍存在的事件物体及其子物体。
            if (pickupObject != null) pickupObject.SetActive(false);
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

    public void TryDamage(WeaponController targetWeaponController, bool attackValid, bool counterBackValid)
    {
        // 1. 完美弹反判定：如果在弹反判定帧内被击中
        if (stateManager.IsCounterBackSuccess)
        {
            if (counterBackValid)
            {
                // 让攻击方进入大硬直（处决状态）
                targetWeaponController.weaponManager.actorManager.Stunned();
            }
        }
        // 2. 弹反失败判定：瞎按弹反，或者在前后摇破绽期间被击中
        else if (stateManager.IsCounterBackFailure)
        {
            if (attackValid)
            {
                // 正常扣血，但不播放受击动画（保留弹反失败的动画破绽，也就是所谓的伪霸体）
                HitOrDie(targetWeaponController, false);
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
                HitOrDie(targetWeaponController, true);
            }
        }
    }

    public void Stunned()
    {
        actorController.IssueTrigger("Stunned");
    }

    public void Block()
    {
        actorController.IssueTrigger("Block");
    }

    public void HitOrDie(WeaponController targetWeaponController, bool doHitAnimation)
    {
        if (stateManager.HP <= 0)
        {

        }
        else
        {
            stateManager.ChangeHP(-1 * targetWeaponController.GetAtk());
            if (stateManager.HP > 0)
            {
                if (doHitAnimation)
                {
                    Hit();
                }
            }
            else
            {
                Die();
            }
        }
    }

    public void Hit()
    {
        actorController.IssueTrigger("OnHit");
    }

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
    }

    public void LockUnLockActorController(bool value)
    {
        // 双重判空：this 已被销毁、或控制器引用未就绪时直接返回，避免 NRE
        if (this == null || actorController == null) return;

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
