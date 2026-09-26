using UnityEngine;

public class WeaponController : MonoBehaviour
{
    public WeaponManager weaponManager;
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
