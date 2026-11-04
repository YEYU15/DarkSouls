using UnityEngine;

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

    /// <summary>缓存当前武器数据，并用初始姿势填充两份记录，避免第一次取样拿到未初始化的矩阵。</summary>
    void Awake()
    {
        weaponData = GetComponentInChildren<WeaponData>();
        lastPose = previousPose = transform.localToWorldMatrix;
    }

    /// <summary>Unity在动画更新后的LateUpdate记录武器挂点姿势，供下一次命中时比较同一局部接触点的移动。</summary>
    private void LateUpdate()
    {
        previousPose = lastPose;
        lastPose = transform.localToWorldMatrix;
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

    public float GetAtk()
    {
        // 没有WeaponData或缺少角色数值组件时，GetAtk返回0；不能把角色基础攻击力当成空手伤害。
        if (weaponData == null || weaponManager == null || weaponManager.actorManager == null ||
            weaponManager.actorManager.stateManager == null) return 0;
        return weaponData.ATK + weaponManager.actorManager.stateManager.ATK;
    }
}
