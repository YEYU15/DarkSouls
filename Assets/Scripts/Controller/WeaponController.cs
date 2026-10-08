using UnityEngine;

public class WeaponController : MonoBehaviour
{
    /// <summary>这个武器挂点所属的武器管理器，由BindWeaponController建立引用。</summary>
    public WeaponManager weaponManager;
    /// <summary>当前挂在这个武器挂点上的武器数据，卸下武器时清空。</summary>
    public WeaponData weaponData;

    void Awake()
    {
        weaponData = GetComponentInChildren<WeaponData>();
    }

    public float GetAtk()
    {
        // 没有WeaponData或缺少角色数值组件时，GetAtk返回0；不能把角色基础攻击力当成空手伤害。
        if (weaponData == null || weaponManager == null || weaponManager.actorManager == null ||
            weaponManager.actorManager.stateManager == null) return 0;
        return weaponData.ATK + weaponManager.actorManager.stateManager.ATK;
    }
}
