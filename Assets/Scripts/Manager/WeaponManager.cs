using UnityEngine;

public class WeaponManager : MonoBehaviour
{
    public ActorManager actorManager;

    public GameObject WeaponHandleLeft;
    public GameObject WeaponHandleRight;

    private Collider weaponCollider;

    void Start()
    {
        weaponCollider = WeaponHandleRight.GetComponentInChildren<Collider>();
        print(transform.DeepSeek("WeaponHandle"));
    }

    public void WeaponEnable()
    {
        weaponCollider.enabled = true;
    }

    public void WeaponDisable()
    {
        weaponCollider.enabled = false;
    }
}
