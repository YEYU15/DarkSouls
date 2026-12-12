using System.Collections.Generic;
using UnityEngine;

/// <summary>挂在角色左右手武器挂点上的武器控制器，负责提供攻击力、估算挥砍切向并在玩家挥刀窗口内执行帧间连续扫掠命中检测。</summary>
public class WeaponController : MonoBehaviour
{
    /// <summary>这个武器挂点所属的武器管理器，由BindWeaponController建立引用。</summary>
    public WeaponManager weaponManager;
    /// <summary>当前挂在这个武器挂点上的武器数据，卸下武器时清空。</summary>
    public WeaponData weaponData;

    /// <summary>上一画面帧结束时武器挂点的世界矩阵，用于估算刀刃接触位置的移动方向。</summary>
    private Matrix4x4 lastPose;
    /// <summary>再前一个画面帧的世界矩阵；碰撞时姿势与上一帧相同，就用这份记录取最近的移动方向。</summary>
    private Matrix4x4 previousPose;

    /// <summary>当前玩家挥刀窗口内启用的武器碰撞体；窗口关闭或非玩家角色时为空。</summary>
    private Collider activeAttackCollider;
    /// <summary>本次玩家挥刀窗口已经结算过命中的受击管理器集合，保证同一刀不会重复结算伤害。</summary>
    private readonly HashSet<BattleManager> swingHitTargets = new HashSet<BattleManager>();
    /// <summary>上一渲染帧记录的刀刃线段起点世界坐标，用于与当前帧做帧间连续扫掠检测。</summary>
    private Vector3 prevBladeStart;
    /// <summary>上一渲染帧记录的刀刃线段终点世界坐标，用于与当前帧做帧间连续扫掠检测。</summary>
    private Vector3 prevBladeEnd;
    /// <summary>当前挥刀窗口是否已记录上一渲染帧的刀刃线段端点。</summary>
    private bool hasPrevBladeSegment;
    /// <summary>帧间连续扫掠重叠查询复用的碰撞体数组，避免每帧分配临时数组。</summary>
    private readonly Collider[] sweepHits = new Collider[16];

    /// <summary>缓存当前武器数据，并用初始姿势填充两份记录，避免第一次取样拿到未初始化的矩阵。</summary>
    void Awake()
    {
        weaponData = GetComponentInChildren<WeaponData>();
        lastPose = previousPose = transform.localToWorldMatrix;
    }

    /// <summary>在玩家新的挥刀伤害窗口开启时清空本次已命中列表，并立即按当前帧刀刃位置做一次初始接触检测。</summary>
    internal void BeginSwingWindow(Collider attackCollider)
    {
        swingHitTargets.Clear();
        hasPrevBladeSegment = false;
        if (attackCollider == null || weaponManager?.actorManager?.actorController is not PlayerController)
        {
            activeAttackCollider = null;
            return;
        }

        activeAttackCollider = attackCollider;
        GetWorldBladeSegment(attackCollider, out prevBladeStart, out prevBladeEnd, out float radius);
        hasPrevBladeSegment = true;
        CheckSegmentOverlap(prevBladeStart, prevBladeEnd, radius);
    }

    /// <summary>在武器伤害窗口关闭时清理当前挥刀碰撞体引用与本次已命中记录。</summary>
    internal void EndSwingWindow()
    {
        activeAttackCollider = null;
        hasPrevBladeSegment = false;
        swingHitTargets.Clear();
    }

    /// <summary>登记玩家单次挥刀对指定目标的命中；同一挥刀窗口首次命中返回true，重复接触返回false，非玩家攻击不在此处拦截。</summary>
    internal bool TryRegisterPlayerSwingHit(BattleManager receiver)
    {
        if (weaponManager?.actorManager?.actorController is not PlayerController) return true;
        return receiver != null && swingHitTargets.Add(receiver);
    }

    /// <summary>Unity在动画更新后的LateUpdate先对开启中的玩家刀刃做帧间扫掠碰撞检测，再记录本帧武器挂点姿势。</summary>
    private void LateUpdate()
    {
        if (activeAttackCollider != null)
        {
            if (activeAttackCollider.enabled) SweepActiveBlade();
            else EndSwingWindow();
        }

        previousPose = lastPose;
        lastPose = transform.localToWorldMatrix;
    }

    /// <summary>在上一渲染帧与当前渲染帧的刀刃线段之间分3步插值扫掠，防止高速挥刀在两次FixedUpdate物理帧之间跳过敌人受击胶囊。</summary>
    private void SweepActiveBlade()
    {
        GetWorldBladeSegment(activeAttackCollider, out Vector3 currStart, out Vector3 currEnd, out float radius);
        if (!hasPrevBladeSegment)
        {
            prevBladeStart = currStart;
            prevBladeEnd = currEnd;
            hasPrevBladeSegment = true;
            CheckSegmentOverlap(currStart, currEnd, radius);
            return;
        }

        const int subSteps = 3;
        for (int s = 1; s <= subSteps; s++)
        {
            float t = s / (float)subSteps;
            Vector3 segA = Vector3.Lerp(prevBladeStart, currStart, t);
            Vector3 segB = Vector3.Lerp(prevBladeEnd, currEnd, t);
            CheckSegmentOverlap(segA, segB, radius);
            if (activeAttackCollider == null) return;
        }

        prevBladeStart = currStart;
        prevBladeEnd = currEnd;
    }

    /// <summary>检查单段刀刃胶囊与场景中其他角色受击管理器的重叠，命中时通过统一的ReceiveBladeContact入口结算。</summary>
    private void CheckSegmentOverlap(Vector3 segA, Vector3 segB, float radius)
    {
        ActorManager attacker = weaponManager != null ? weaponManager.actorManager : null;
        if (attacker == null || activeAttackCollider == null) return;

        int count = gameObject.scene.GetPhysicsScene().OverlapCapsule(
            segA, segB, radius, sweepHits, ~0, QueryTriggerInteraction.Collide);
        Vector3 midPoint = (segA + segB) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            Collider hit = sweepHits[i];
            if (hit == null) continue;
            BattleManager receiver = hit.GetComponent<BattleManager>();
            if (receiver == null || receiver.actorManager == null || receiver.actorManager == attacker) continue;
            if (swingHitTargets.Contains(receiver)) continue;

            receiver.ReceiveBladeContact(activeAttackCollider, this, midPoint);
            if (activeAttackCollider == null) return;
        }
    }

    /// <summary>提取武器碰撞体在世界空间中的胶囊轴线段两端点与等效半径，供帧间连续扫掠使用。</summary>
    private static void GetWorldBladeSegment(Collider col, out Vector3 pA, out Vector3 pB, out float worldRadius)
    {
        if (col is CapsuleCollider cap)
        {
            Transform tr = cap.transform;
            Vector3 lossy = tr.lossyScale;
            float absX = Mathf.Abs(lossy.x), absY = Mathf.Abs(lossy.y), absZ = Mathf.Abs(lossy.z);
            Vector3 localDir;
            float axisScale;
            float radScale;
            if (cap.direction == 0)
            {
                localDir = Vector3.right;
                axisScale = absX;
                radScale = Mathf.Max(absY, absZ);
            }
            else if (cap.direction == 1)
            {
                localDir = Vector3.up;
                axisScale = absY;
                radScale = Mathf.Max(absX, absZ);
            }
            else
            {
                localDir = Vector3.forward;
                axisScale = absZ;
                radScale = Mathf.Max(absX, absY);
            }

            worldRadius = cap.radius * radScale;
            float halfAxis = Mathf.Max(0f, (cap.height * axisScale) * 0.5f - worldRadius);
            Vector3 worldCenter = tr.TransformPoint(cap.center);
            Vector3 worldAxisDir = (tr.rotation * localDir).normalized;
            pA = worldCenter - worldAxisDir * halfAxis;
            pB = worldCenter + worldAxisDir * halfAxis;
            return;
        }

        Bounds b = col.bounds;
        worldRadius = Mathf.Max(0.08f, Mathf.Min(b.extents.x, Mathf.Min(b.extents.y, b.extents.z)));
        pA = b.center - Vector3.up * Mathf.Max(0f, b.extents.y - worldRadius);
        pB = b.center + Vector3.up * Mathf.Max(0f, b.extents.y - worldRadius);
    }

    /// <summary>BattleManager在命中时调用，用当前接触位置与最近姿势中的同一局部点相减，返回归一化的挥动方向；没有移动时返回零。</summary>
    public Vector3 GetSwingDirection(Vector3 hitPosition)
    {
        // 第一步：这一帧命中点 → 刀身上的固定位置
        Vector3 localPoint = transform.InverseTransformPoint(hitPosition);

        // 第二步：这个固定位置 → 用上一帧姿势放回世界
        Vector3 lastFrameWorldPos = lastPose.MultiplyPoint3x4(localPoint);

        // 第三步：这一帧的世界位置 - 上一帧的世界位置
        Vector3 movement = hitPosition - lastFrameWorldPos;

        // 位移太小时（挥动停顿或帧率过高）方向不可靠，退一帧，用上上帧姿势再算一次。
        // sqrMagnitude 避免开根号，只用来判断"小到可忽略"。
        if (movement.sqrMagnitude < 0.000001f)
            movement = hitPosition - previousPose.MultiplyPoint3x4(localPoint);

        // 返回单位方向（只管"往哪挥"）；没有移动时 normalized 会返回零向量。
        return movement.normalized;
    }

    /// <summary>返回当前武器基础攻击力与持有者角色攻击力之和；缺少武器数据或状态管理器时返回零。</summary>
    public float GetAtk()
    {
        // 没有WeaponData或缺少角色数值组件时，GetAtk返回0；不能把角色基础攻击力当成空手伤害。
        if (weaponData == null || weaponManager == null || weaponManager.actorManager == null ||
            weaponManager.actorManager.stateManager == null) return 0;
        return weaponData.ATK + weaponManager.actorManager.stateManager.ATK;
    }
}
