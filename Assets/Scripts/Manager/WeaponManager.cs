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

    /// <summary>卸下指定手的旧模型：立即关闭伤害碰撞体并清空引用，再请求销毁挂点下的模型；空手重复卸下不会报错。</summary>
    public void UnloadWeapon(string side)
    {
        // 侧别不是L或R：武器管理器不修改任何一只手。
        if (side != "L" && side != "R") return;

        Collider oldCollider = side == "L" ? weaponColliderLeft : weaponColliderRight;
        WeaponController controller = side == "L" ? weaponControllerLeft : weaponControllerRight;
        GameObject handle = side == "L" ? WeaponHandleLeft : WeaponHandleRight;

        // Destroy不会立即移除模型；武器管理器先关闭旧碰撞体，避免卸下当帧仍产生伤害。
        if (oldCollider != null) oldCollider.enabled = false;

        // 挂点下没有模型时也要清空旧引用，不能把清理操作放在遍历子物体的循环里面。
        UpdateWeaponCollider(side, null);
        if (controller != null) controller.weaponData = null;
        if (handle == null) return;

        // 武器管理器只销毁选中手的模型，保留挂点和挂点上的WeaponController供下次使用。
        foreach (Transform tran in handle.transform) Destroy(tran.gameObject);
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


    /// <summary>动画事件开启当前攻击手的伤害碰撞体；选中手为空或角色引用未就绪时不执行，不借用另一只手的碰撞体。</summary>
    public void WeaponEnable()
    {
        if (actorManager == null || actorManager.actorController == null || actorManager.actorController.animator == null) return;

        // 武器管理器沿用原判断：AttackTagL选择左手，其他状态选择右手。
        Collider attackCollider = actorManager.actorController.CheckStateTag("AttackTagL")
            ? weaponColliderLeft : weaponColliderRight;

        // 例如右手已经卸下武器：动画事件直接跳过，不访问空引用，也不打开左手碰撞体。
        if (attackCollider != null) attackCollider.enabled = true;
    }

    /// <summary>关闭左右手现存的伤害碰撞体；任一手为空时跳过该手，另一只手仍正常关闭。</summary>
    public void WeaponDisable()
    {
        // 攻击退出、受击、死亡和处决都会调用这个方法，不能因为一只手为空而漏掉另一只手。
        if (weaponColliderLeft != null) weaponColliderLeft.enabled = false;
        if (weaponColliderRight != null) weaponColliderRight.enabled = false;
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
