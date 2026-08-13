using UnityEngine;

public class WeaponManager : ActorManagerInterface
{
    public GameObject WeaponHandleLeft;
    public GameObject WeaponHandleRight;

    private Collider weaponColliderLeft;
    private Collider weaponColliderRight;

    void Start()
    {
        WeaponHandleLeft = transform.DeepSeek("WeaponHandleLeft").gameObject;
        WeaponHandleRight = transform.DeepSeek("WeaponHandleRight").gameObject;

        weaponColliderLeft = WeaponHandleLeft.GetComponentInChildren<Collider>();
        weaponColliderRight = WeaponHandleRight.GetComponentInChildren<Collider>();
    }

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
}
