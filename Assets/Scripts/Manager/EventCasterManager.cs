using UnityEngine;

/// <summary>
/// 事件触发器
/// 可挂载在角色或交互物体上，用于触发处决、开箱、拉杆等事件
/// </summary>
public class EventCasterManager : MonoBehaviour
{
    public string EventName;
    public bool Active = true;
    public Vector3 offset = new Vector3(0, 0, 1.5f);

    /// <summary>
    /// 当事件挂载在角色/敌人上时，指向其 ActorManager
    /// </summary>
    public ActorManager actorManager;

    /// <summary>
    /// 当事件挂载在宝箱/拉杆等交互物体上时，指向其 InteractiveObjectController
    /// </summary>
    public InteractiveObjectController interactiveObjectController;

    void Start()
    {
        actorManager = GetComponentInParent<ActorManager>();
        if (actorManager == null)
        {
            interactiveObjectController = GetComponentInParent<InteractiveObjectController>();
        }
    }
}
