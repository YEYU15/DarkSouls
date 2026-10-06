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

    public void DoAction()
    {
        // 背包打开或本帧刚开关：角色管理器不执行拾取、开箱、拉杆或处决。
        if (inventoryManager != null && (inventoryManager.IsOpen || inventoryManager.LastVisibilityChangeFrame == Time.frameCount)) return;

        if (interactionManager.overlapEvents.Count != 0)
        {
            var evt = interactionManager.overlapEvents[0];
            if (evt.Active == true && directorManager.IsPlaying() == false)
            {
                if (evt.EventName == "StabFront")
                {
                    directorManager.PlayTimeline("StabTimeline", this, evt.actorManager);
                }
                else if (evt.EventName == "OpenBox")
                {
                    // 判断目标是角色还是交互物体
                    GameObject targetObj = evt.actorManager != null
                        ? evt.actorManager.gameObject
                        : evt.interactiveObjectController.gameObject;

                    // 判断人物朝向能否开箱, 这个角度是 actorManager 的方向, 不是箱子的方向, 需要重点注意!!!!!
                    if (battleManager.CalculateCounterBackValid(actorController.PlayerModel, targetObj, 90))
                    {
                        evt.Active = false;

                        // 把玩家移动到箱子正前方
                        Transform targetTransform = evt.actorManager != null
                            ? evt.actorManager.transform
                            : evt.interactiveObjectController.transform;
                        transform.position = targetTransform.position + targetTransform.TransformVector(evt.offset);

                        // 让玩家正面朝向箱子
                        actorController.PlayerModel.transform.LookAt(targetObj.transform, Vector3.up);

                        directorManager.PlayTimeline("OpenBox", this, evt.interactiveObjectController);
                    }
                }
                else if (evt.EventName == "LeverUp")
                {
                    // 判断目标是角色还是交互物体
                    GameObject targetObj = evt.actorManager != null
                        ? evt.actorManager.gameObject
                        : evt.interactiveObjectController.gameObject;

                    // 判断人物朝向能否拉杆, 这个角度是 actorManager 的方向, 不是拉杆的方向
                    if (battleManager.CalculateCounterBackValid(actorController.PlayerModel, targetObj, 90))
                    {
                        evt.Active = false;

                        // 把玩家移动到拉杆正前方
                        Transform targetTransform = evt.actorManager != null
                            ? evt.actorManager.transform
                            : evt.interactiveObjectController.transform;
                        transform.position = targetTransform.position + targetTransform.TransformVector(evt.offset);

                        // 让玩家正面朝向拉杆
                        actorController.PlayerModel.transform.LookAt(targetObj.transform, Vector3.up);

                        directorManager.PlayTimeline("LeverUp", this, evt.interactiveObjectController);
                    }
                }
            }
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
