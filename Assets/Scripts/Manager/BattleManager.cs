using System.Text.RegularExpressions;
using UnityEngine;

// 脚本挂载时如果没有会自动挂载一个 CapsuleCollider
[RequireComponent(typeof(CapsuleCollider))]
public class BattleManager : ActorManagerInterface
{
    /// <summary>战斗管理器缓存的同物体胶囊碰撞体。</summary>
    private CapsuleCollider defCollider;
    /// <summary>最近一次攻击朝向判定的结果，不表示攻击动画正在播放。</summary>
    public bool attackValid;
    /// <summary>最近一次弹反朝向判定的结果，不表示弹反窗口已经开启。</summary>
    public bool counterBackValid;

    void Start()
    {
        defCollider = GetComponent<CapsuleCollider>();
        defCollider.center = Vector3.up * 1.0f;
        defCollider.height = 2.0f;
        defCollider.radius = 0.25f;
        defCollider.isTrigger = true;
    }

    // 弹反角度并不是按照碰撞后再判断的，而是碰撞发生的那一瞬间，
    // 系统通过读取当时的状态，把受击转化为了弹反成功。

    /// <summary>
    /// 攻击有效性判定：受击者是否在攻击者正前方左右 85 度（共 170 度扇形）范围内。
    /// 作用：防止武器尾部的碰撞箱在挥舞时意外打到背后的敌人。
    /// </summary>
    public bool CalculateAttackValid(GameObject attacker, GameObject receiver)
    {
        // 攻击方向：从攻击者中心指向受击者中心的向量
        Vector3 attackDirection = receiver.transform.position - attacker.transform.position;

        // 攻击视区角：攻击者的正前方 (forward) 与“攻击方向”的夹角
        float attackAngle1 = Vector3.Angle(attacker.transform.forward, attackDirection);

        // 攻击有效性：受击者必须在攻击者正前方左右 85 度（共 170 度扇形）的范围内。
        return attackAngle1 < 85;
    }

    /// <summary>
    /// 弹反有效性判定：条件极其严格，必须同时满足两点：
    /// a. 攻击者必须在受击者正前方左右 LimitAngle 度范围内（绝对防背刺，不能背后弹反）。
    /// b. 两人的正面朝向必须在 180 ± LimitAngle 之间（即两人必须互相面对面，不能同向站立时瞎弹反）。
    /// </summary>
    public bool CalculateCounterBackValid(GameObject attacker, GameObject receiver, float LimitAngle = 45)
    {
        // 弹反方向：从受击者指向攻击者的向量（即 attackDirection 的反方向）
        Vector3 counterBackDirection = attacker.transform.position - receiver.transform.position;

        // 弹反视区角：受击者的正前方与“弹反方向”的夹角
        float counterBackAngle1 = Vector3.Angle(receiver.transform.forward, counterBackDirection);

        // 双方身体朝向夹角：攻击者正前方与受击者正前方的夹角（用来判断两人是否处于面对面状态）
        float counterBackAngle2 = Vector3.Angle(attacker.transform.forward, receiver.transform.forward);

        // 弹反有效性：同时满足两个条件才算成功
        return counterBackAngle1 < LimitAngle && Mathf.Abs(counterBackAngle2 - 180) < LimitAngle;
    }

    /// <summary>
    /// 检查攻击者与目标身体之间有没有墙：没有检测到遮挡返回true，检测到遮挡返回false。
    /// 本角色是攻击者，target是目标的根物体；检查Ground和Obstacle层的非触发碰撞体。
    /// 敌人出招前调用；玩家或敌人的武器实际命中时，再调用一次。
    /// 本方法不计算导航路径，也不判断攻击者是否看见目标。
    /// </summary>
    public bool HasClearAttackPath(Transform target)
    {
        // 双方根物体在脚下，加上Vector3.up后，检测线从攻击者脚下上方1米连到目标脚下上方1米。
        // 这样检查的是两人身体之间的遮挡，避免沿脚底检测时把地面算成挡住攻击的墙。
        // Ground层包括地面和墙，Obstacle层包括箱体和拉杆底座；Ignore表示忽略触发器，角色和武器不参与检测。
        // Physics.Linecast碰到遮挡时返回true，前面的!将结果反过来：没有遮挡才返回true。
        // 这里读取当前碰撞体的位置，不读取导航地图，因此移动墙后不需要重新Bake就能影响这个判断。
        // ponytail: 只检查身体之间的一条线，不模拟整段刀刃轨迹；低于检测线的箱体不一定挡住攻击。
        return !Physics.Linecast(actorManager.transform.position + Vector3.up, target.position + Vector3.up,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore);
    }

    void OnTriggerEnter(Collider collider)
    {
        // 获取攻击来源：碰撞体通常挂载在武器模型上，所以向父节点查找 WeaponController。
        WeaponController targetWeaponController = collider.GetComponentInParent<WeaponController>();

        // 避免处决的碰撞箱报错
        if (targetWeaponController == null)
        {
            return;
        }

        // 身份确认：分别拿到“攻击方”和“受击方”
        GameObject attacker = targetWeaponController.weaponManager.actorManager.gameObject;
        GameObject receiver = actorManager.actorController.PlayerModel;

        // 计算两种几何有效性
        bool attackValid = CalculateAttackValid(attacker, receiver);
        bool counterBackValid = CalculateCounterBackValid(attacker, receiver);

        // 执行伤害判定逻辑
        // 确认碰到的是武器后，将物理碰撞结果连同“几何有效性”一起传给核心处理函数
        if (collider.tag == "Weapon")
        {
            actorManager.TryDamage(targetWeaponController, attackValid, counterBackValid);
        }
    }
}
