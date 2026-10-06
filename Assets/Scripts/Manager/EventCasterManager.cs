using UnityEngine;

/// <summary>
/// 事件触发器
/// 可挂载在角色、交互物体或场景拾取物上，用于触发处决、开箱、拉杆或拾取事件。
/// </summary>
public class EventCasterManager : MonoBehaviour
{
    /// <summary>交互事件的名称，角色管理器据此选择StabFront、OpenBox、LeverUp或Pickup流程。</summary>
    public string EventName;
    /// <summary>这个交互事件是否允许执行；交互流程可以关闭它以阻止重复触发。</summary>
    public bool Active = true;
    /// <summary>开箱或拉杆对齐位置相对于事件物体的偏移，由角色管理器转换为世界坐标；拾取不使用这个偏移。</summary>
    public Vector3 offset = new Vector3(0, 0, 1.5f);

    /// <summary>Pickup事件要加入玩家库存的物品定义；其他事件不使用这个字段，不把它当成场景模型。</summary>
    public ItemData pickupItem;
    /// <summary>Pickup事件一次加入的数量，必须大于0；实际数量保存在玩家库存，不修改物品定义。</summary>
    [Min(1)]
    public int pickupCount = 1;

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
