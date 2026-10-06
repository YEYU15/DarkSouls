using UnityEngine;

/// <summary>
/// 事件触发器
/// 可挂载在角色或交互物体上，用于触发处决、开箱、拉杆等事件
/// </summary>
public class EventCasterManager : MonoBehaviour
{
    /// <summary>交互事件的名称，角色控制器据此选择处决、开箱或拉杆流程。</summary>
    public string EventName;
    /// <summary>这个交互事件是否允许执行；交互流程可以关闭它以阻止重复触发。</summary>
    public bool Active = true;
    /// <summary>交互对齐位置相对于事件物体的偏移，由角色控制器转换为世界坐标。</summary>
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
