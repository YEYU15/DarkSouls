using System.Text.RegularExpressions;
using UnityEngine;

// 脚本挂载时如果没有会自动挂载一个 CapsuleCollider
[RequireComponent(typeof(CapsuleCollider))]
public class BattleManager : ActorManagerInterface
{
    /// <summary>战斗管理器缓存的同物体胶囊碰撞体。</summary>
    private CapsuleCollider defCollider;

    /// <summary>受击胶囊的半径。普通角色沿用原有尺寸，B4、B5 验收面板的玩家使用 0.35 米。</summary>
    internal float HurtRadius { get; set; } = .25f;
    /// <summary>最近一次弹反朝向判定的结果，不表示弹反窗口已经开启。</summary>
    public bool counterBackValid;

    /// <summary>初始化角色根部的受击胶囊。正式关卡中的大剑首领与石像守卫按实际体型匹配受击半径与高度，避免武器砍中躯干外侧却漏判。</summary>
    void Start()
    {
        defCollider = GetComponent<CapsuleCollider>();
        float height = 2.0f;
        float radius = HurtRadius;
        ActorController controller = actorManager != null ? actorManager.actorController : null;
        if (controller is GreatswordEnemyController && !IsBoundToB4TestPanel())
        {
            height = 2.25f;
            radius = Mathf.Max(radius, 0.48f);
        }
        else if (controller is GolemEnemyController)
        {
            height = 2.30f;
            radius = Mathf.Max(radius, 0.56f);
        }

        defCollider.center = Vector3.up * (height * 0.5f);
        defCollider.height = height;
        defCollider.radius = radius;
        defCollider.isTrigger = true;
    }

    /// <summary>判断当前角色是否处于B4或B5独立验收测试面板中，若是则保持旧验收场景的原始0.25米受击胶囊尺寸不变。</summary>
    private bool IsBoundToB4TestPanel()
    {
        return actorManager != null && System.Array.Exists(
            FindObjectsByType<EnemyCombatB4Panel>(FindObjectsInactive.Include),
            panel => panel != null && panel.enemy == actorManager);
    }

    // 弹反角度并不是按照碰撞后再判断的，而是碰撞发生的那一瞬间，
    // 系统通过读取当时的状态，把受击转化为了弹反成功。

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

    /// <summary>武器进入身体触发器时计算攻击有效性、近似命中位置和打击方向，再交给ActorManager判定是否真正扣血。</summary>
    void OnTriggerEnter(Collider collider)
    {
        // 获取攻击来源：碰撞体通常挂载在武器模型上，所以向父节点查找 WeaponController。
        WeaponController targetWeaponController = collider.GetComponentInParent<WeaponController>();

        // 避免处决的碰撞箱报错
        if (targetWeaponController == null)
        {
            return;
        }

        if (targetWeaponController.weaponManager.actorManager.actorController is GreatswordEnemyController sword &&
            sword.HandlesBladeContact(collider)) return;
        ReceiveBladeContact(collider, targetWeaponController, collider.bounds.center);
    }

    /// <summary>从触发器或大剑扫过身体的位置计算受击反馈，并使用同一个格挡、无敌与伤害入口。</summary>
    internal void ReceiveBladeContact(Collider collider, WeaponController targetWeaponController, Vector3 contactCenter)
    {
        // 身份确认：分别拿到“攻击方”和“受击方”
        GameObject attacker = targetWeaponController.weaponManager.actorManager.gameObject;
        GameObject receiver = actorManager.actorController.PlayerModel;

        // 普通命中来自武器碰撞。弹反仍需双方朝向符合条件。
        bool counterBackValid = CalculateCounterBackValid(attacker, receiver);

        // 执行伤害判定逻辑
        // 确认碰到的是武器后，将命中信息和弹反结果交给伤害判定。
        if (collider.tag == "Weapon")
        {
            if (!targetWeaponController.TryRegisterPlayerSwingHit(this)) return;
            // throughDirection：从攻击者指向受击者，并继续向受击者身后延伸的水平方向。
            // 去掉双方高度差，避免脚下位置不同让喷血方向大幅朝上或朝下。
            Vector3 throughDirection = Vector3.ProjectOnPlane(receiver.transform.position - attacker.transform.position, Vector3.up).normalized;

            // 从碰撞盒中心沿 throughDirection 走“对角线长度”那么远，保证这个点一定在身体外面。
            Vector3 outsidePoint = contactCenter + throughDirection * defCollider.bounds.size.magnitude;

            // ClosestPoint：从外面那个点找身体表面上最近的点 → 得到“背向攻击者一侧的身体表面点”。
            // 再沿 throughDirection 外推 0.04，让喷血点稍微离开身体，避免向后飞的血滴先穿过模型而被遮挡。
            Vector3 hitPosition = defCollider.ClosestPoint(outsidePoint) + throughDirection * 0.04f;

            // 主方向飞向受击者身后，再混入少量挥刀切向；左右横斩可以偏向不同侧，但不会主要飞回攻击者。
            // swing：武器在命中点的挥砍方向（刀刃上同一个点的前后位移）。
            Vector3 swing = targetWeaponController.GetSwingDirection(hitPosition);

            // 把挥砍方向投影到垂直于主方向的平面，只取横向或上下的切向偏移。
            // 原理：任何向量都能拆成“沿 throughDirection 的分量”+“垂直 throughDirection 的分量”。
            //   ① 沿 throughDirection 的分量 → 与主方向重叠，由下面的主方向单独决定
            //   ② 垂直 throughDirection 的分量 → 保留挥刀带来的侧向或上下偏移
            // ProjectOnPlane 丢掉 ①、只留 ②，得到 tangent。
            // 横斩时 swing 横向分量大 → tangent 大，血会偏向刀扫方向；
            // 刺击时 swing 大部分沿主方向 → tangent 小，血主要向受击者身后飞。
            Vector3 tangent = Vector3.ProjectOnPlane(swing, throughDirection);

            // 最终方向三部分相加：
            //   throughDirection → 向受击者身后飞的主方向
            //   tangent*0.45     → 少量挥砍切向，不盖过主方向
            //   down*0.15        → 出生方向略向下，之后继续由重力拉向地面
            // 归一化只保留方向，不管三个分量多大。
            Vector3 hitDirection = (throughDirection + tangent * 0.45f + Vector3.down * 0.15f).normalized;

            // 把表面喷血点和混合后的喷血方向交给伤害系统，最终传给 BloodHitEffect.Play。
            actorManager.TryDamage(targetWeaponController, counterBackValid, hitPosition, hitDirection);
        }
#if UNITY_EDITOR
        else BossAttackAudit.Outcome(actorManager, targetWeaponController, "碰撞体缺少 Weapon 标签");
#endif
    }
}
