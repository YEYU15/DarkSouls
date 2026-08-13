using UnityEngine;

public class ActorManager : MonoBehaviour
{
    public ActorController actorController;
    public BattleManager battleManager;
    public WeaponManager weaponManager;

    void Awake()
    {
        actorController = GetComponent<ActorController>();

        GameObject model = actorController.PlayerModel;

        // ActorManager 和 BattleManager 双向连接
        GameObject sensor = transform.Find("Sensor").gameObject;
        battleManager = sensor.GetComponent<BattleManager>();
        if (battleManager == null)
        {
            battleManager = sensor.AddComponent<BattleManager>();
        }
        battleManager.actorManager = this;

        // ActorManager 和 WeaponManager 双向连接
        weaponManager = model.GetComponent<WeaponManager>();
        if (weaponManager == null)
        {
            weaponManager = model.AddComponent<WeaponManager>();
        }
        weaponManager.actorManager = this;
    }

    public void Damage()
    {
        actorController.IssueTrigger("OnHit");
    }
}
