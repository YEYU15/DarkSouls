using UnityEngine;

public class ActorManager : MonoBehaviour
{
    public ActorController actorController;

    [Header("如果空则自动生成")]
    public BattleManager battleManager;
    public WeaponManager weaponManager;
    public StateManager stateManager;

    void Awake()
    {
        actorController = GetComponent<ActorController>();

        GameObject model = actorController.PlayerModel;

        GameObject sensor = transform.Find("Sensor").gameObject;

        // ActorManager 和 BattleManager 双向连接
        battleManager = Bind<BattleManager>(sensor);

        // ActorManager 和 WeaponManager 双向连接
        weaponManager = Bind<WeaponManager>(model);

        // ActorManager 和 stateManager 双向连接
        stateManager = Bind<StateManager>(gameObject);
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
                HitOrDie(false);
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
                HitOrDie(true);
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

    public void HitOrDie(bool doHitAnimation)
    {
        if (stateManager.HP <= 0)
        {

        }
        else
        {
            stateManager.ChangeHP(-5);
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
}
