using UnityEngine;

public class ActorManager : MonoBehaviour
{
    public ActorController actorController;
    public BattleManager battleManager;

    void Awake()
    {
        actorController = GetComponent<ActorController>();
        GameObject sensor = transform.Find("Sensor").gameObject;
        battleManager = sensor.GetComponent<BattleManager>();
        if (battleManager == null)
        {
            battleManager = sensor.AddComponent<BattleManager>();
        }
        battleManager.actorManager = this;
    }

    public void Damage()
    {
        actorController.IssueTrigger("OnHit");
    }
}
