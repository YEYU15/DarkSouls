using UnityEngine;

public class ActorManager : MonoBehaviour
{
    public ActorController actorController;

    [Header("如果空则自动生成")]
    public BattleManager battleManager;
    public WeaponManager weaponManager;
    public StateManager stateManager;

    void Awake()
    {
        actorController = GetComponent<ActorController>();

        GameObject model = actorController.PlayerModel;

        GameObject sensor = transform.Find("Sensor").gameObject;

        // ActorManager 和 BattleManager 双向连接
        battleManager = Bind<BattleManager>(sensor);

        // ActorManager 和 WeaponManager 双向连接
        weaponManager = Bind<WeaponManager>(model);

        // ActorManager 和 stateManager 双向连接
        stateManager = Bind<StateManager>(gameObject);
    }

    private T Bind<T>(GameObject gameObject) where T : ActorManagerInterface
    {
        T temp = gameObject.GetComponent<T>();
        if (temp == null)
        {
            temp = gameObject.AddComponent<T>();
        }
        temp.actorManager = this;
        return temp;
    }

    public void Damage()
    {
        // actorController.IssueTrigger("OnHit");
        actorController.IssueTrigger("Die");
    }
}
