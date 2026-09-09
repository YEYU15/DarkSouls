using System.Text.RegularExpressions;
using UnityEngine;

// 脚本挂载时如果没有会自动挂载一个 CapsuleCollider
[RequireComponent(typeof(CapsuleCollider))]
public class BattleManager : ActorManagerInterface
{
    private CapsuleCollider defCollider;

    void Start()
    {
        defCollider = GetComponent<CapsuleCollider>();
        defCollider.center = Vector3.up * 1.0f;
        defCollider.height = 2.0f;
        defCollider.radius = 0.25f;
        defCollider.isTrigger = true;
    }

    // 弹反角度并不是按照碰撞后再判断的，而是碰撞发生的那一瞬间，系统通过读取当时的状态，把受击转化为了弹反成功
    void OnTriggerEnter(Collider collider)
    {
        // 获取攻击来源：碰撞体通常挂载在武器模型上，所以向父节点查找 WeaponController。
        WeaponController targetWeaponController = collider.GetComponentInParent<WeaponController>();

        // 身份确认：分别拿到“攻击方”和“受击方”
        GameObject attacker = targetWeaponController.weaponManager.actorManager.gameObject;
        GameObject receiver = actorManager.gameObject;

        // 计算方向向量
        // 攻击方向：从攻击者中心指向受击者中心的向量
        Vector3 attackDirection = receiver.transform.position - attacker.transform.position;
        // 弹反方向：从受击者指向攻击者的向量（即 attackDirection 的反方向）
        Vector3 counterBackDirection = attacker.transform.position - receiver.transform.position;

        // 计算三维空间夹角（核心几何判定）
        // 攻击视区角：攻击者的正前方 (forward) 与“攻击方向”的夹角
        float attackAngle1 = Vector3.Angle(attacker.transform.forward, attackDirection);

        // 弹反视区角：受击者的正前方与“弹反方向”的夹角
        float counterBackAngle1 = Vector3.Angle(receiver.transform.forward, counterBackDirection);

        // 双方身体朝向夹角：攻击者正前方与受击者正前方的夹角（用来判断两人是否处于面对面状态）
        float counterBackAngle2 = Vector3.Angle(attacker.transform.forward, receiver.transform.forward);

        // 判定条件推导
        // 攻击有效性：受击者必须在攻击者正前方左右 85 度（共 170 度扇形）的范围内。
        // 作用：防止武器尾部的碰撞箱在挥舞时意外打到背后的敌人。
        bool attackValid = (attackAngle1 < 85);

        // 弹反有效性：条件极其严格，必须同时满足两点：
        // a. (counterBackAngle1 < 45)：攻击者必须在受击者正前方左右 45 度范围内（绝对防背刺，不能背后弹反）。
        // b. (Mathf.Abs(counterBackAngle2 - 180) < 30)：两人的正面朝向必须在 180度±30度 之间（即两人必须互相面对面，不能同向站立时瞎弹反）。
        bool counterBackValid = (counterBackAngle1 < 45 && Mathf.Abs(counterBackAngle2 - 180) < 30);

        // 执行伤害判定逻辑
        // 确认碰到的是武器后，将物理碰撞结果连同“几何有效性”一起传给核心处理函数
        if (collider.tag == "Weapon")
        {
            actorManager.TryDamage(targetWeaponController, attackValid, counterBackValid);
        }
    }
}
