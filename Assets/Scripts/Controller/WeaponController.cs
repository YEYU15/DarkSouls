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
        return weaponData.ATK + weaponManager.actorManager.stateManager.ATK;
    }
}
