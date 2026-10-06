using UnityEngine;

public class WeaponManager : ActorManagerInterface
{
    /// <summary>左手武器挂点上的武器控制器。</summary>
    public WeaponController weaponControllerLeft;
    /// <summary>右手武器挂点上的武器控制器。</summary>
    public WeaponController weaponControllerRight;
    /// <summary>左手武器模型的挂点物体，由Awake查找。</summary>
    public GameObject WeaponHandleLeft;
    /// <summary>右手武器模型的挂点物体，由Awake查找。</summary>
    public GameObject WeaponHandleRight;

    /// <summary>当前左手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    private Collider weaponColliderLeft;
    /// <summary>当前右手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    [SerializeField]
    private Collider weaponColliderRight;

    // 这里得用 awake ,否则 GameManager 的 start 获取不到
    void Awake()
    {
        WeaponHandleLeft = transform.DeepSeek("WeaponHandleLeft").gameObject;
        WeaponHandleRight = transform.DeepSeek("WeaponHandleRight").gameObject;

        weaponColliderLeft = WeaponHandleLeft.GetComponentInChildren<Collider>();
        weaponColliderRight = WeaponHandleRight.GetComponentInChildren<Collider>();

        weaponControllerLeft = BindWeaponController(WeaponHandleLeft);
        weaponControllerRight = BindWeaponController(WeaponHandleRight);
    }

    public void UpdateWeaponCollider(string side, Collider collider)
    {
        if (side == "L")
        {
            weaponColliderLeft = collider;
        }
        else if (side == "R")
        {
            weaponColliderRight = collider;
        }
    }

    public void UnloadWeapon(string side)
    {
        if (side == "L")
        {
            foreach (Transform tran in WeaponHandleLeft.transform)
            {
                weaponColliderLeft = null;
                weaponControllerLeft.weaponData = null;
                Destroy(tran.gameObject);
            }
        }
        else if (side == "R")
        {
            foreach (Transform tran in WeaponHandleRight.transform)
            {
                weaponColliderRight = null;
                weaponControllerRight.weaponData = null;
                Destroy(tran.gameObject);
            }
        }
    }

    public void UpdateWeaponDisable()
    {
        // 确保游戏一开始武器没有伤害判定
        // 这样的话盾也会取消, 后面需要改
        WeaponDisable();
    }

    // weaponManager 和 WeaponController 双向连接
    public WeaponController BindWeaponController(GameObject gameObject)
    {
        WeaponController temp = gameObject.GetComponent<WeaponController>();
        if (temp == null)
        {
            temp = gameObject.AddComponent<WeaponController>();
        }
        temp.weaponManager = this;
        return temp;
    }


    // 去事件标记里查看它填写的函数名，然后在挂载了 Animator 组件的游戏对象上，找到含有同名公开方法的脚本
    public void WeaponEnable()
    {
        if (actorManager.actorController.CheckStateTag("AttackTagL"))
        {
            weaponColliderLeft.enabled = true;
        }
        else
        {
            weaponColliderRight.enabled = true;
        }
    }

    public void WeaponDisable()
    {
        weaponColliderLeft.enabled = false;
        weaponColliderRight.enabled = false;
    }

    public void CounterBackEnable()
    {
        actorManager.stateManager.SetIsCounterBack(true);
    }

    public void CounterBackDisable()
    {
        actorManager.stateManager.SetIsCounterBack(false);
    }

    public void ChangeDualHands(bool DualOn)
    {
        actorManager.ChangeDualHands(DualOn);
    }
}
