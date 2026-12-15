using UnityEngine;

/// <summary>
/// 事件触发器
/// 可挂载在角色、交互物体、篝火检查点或场景拾取物上，用于触发处决、开箱、拉杆、篝火交互或拾取事件。
/// </summary>
public class EventCasterManager : MonoBehaviour
{
    /// <summary>交互事件的名称，角色管理器据此选择StabFront、OpenBox、LeverUp、Checkpoint或Pickup流程。</summary>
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

    /// <summary>预放置场景拾取物的固定编号，同一场景内各不相同；在场景实例上填写，预制体和动态丢弃物保持为空，发布后不随意修改。</summary>
    [Header("场景拾取物存档")]
    public string pickupSaveId = string.Empty;

    /// <summary>把场景路径和固定编号组成存档中的拾取物编号；没有固定编号时返回空字符串，不把动态丢弃物当作场景拾取物。</summary>
    public string PickupSaveKey => string.IsNullOrEmpty(pickupSaveId) ? string.Empty : gameObject.scene.path + ":" + pickupSaveId;

    /// <summary>场景宝箱的固定编号，在OpenBox事件的场景实例上填写，同一场景内各宝箱不同；拾取物、拉杆和处决事件不使用。</summary>
    [Header("场景宝箱存档")]
    public string chestSaveId = string.Empty;

    /// <summary>把场景路径和宝箱固定编号组成存档编号；编号为空时不保存这个宝箱的打开状态。</summary>
    public string ChestSaveKey => string.IsNullOrEmpty(chestSaveId) ? string.Empty : gameObject.scene.path + ":" + chestSaveId;

    /// <summary>场景拉杆的固定编号，在LeverUp事件的场景实例填写，同一场景内各拉杆不同。</summary>
    [Header("场景拉杆存档")]
    public string leverSaveId = string.Empty;

    /// <summary>把场景路径和拉杆固定编号组成存档编号；编号为空时不保存这个拉杆的状态。</summary>
    public string LeverSaveKey => string.IsNullOrEmpty(leverSaveId) ? string.Empty : gameObject.scene.path + ":" + leverSaveId;

    /// <summary>Checkpoint交互记录的复活位置与朝向；在场景中绑定专用的空物体，休息时不把玩家当前位置当作固定复活点。</summary>
    [Header("检查点与篝火")]
    public Transform checkpointSpawnPoint;

    /// <summary>篝火在BonfireCatalog中的固定编号（例如cemetery、golem、cathedral_front）；为空时按传统普通检查点直接休息。</summary>
    public string bonfireId = string.Empty;

    /// <summary>篝火菜单与屏幕下方交互提示显示的篝火中文名称；为空时按bonfireId自动查询BonfireCatalog。</summary>
    public string bonfireDisplayName = string.Empty;

    /// <summary>同座篝火挂载的火焰、火星粒子与点光源控制组件，用于首次点燃与读档恢复时切换燃烧状态。</summary>
    public BonfireVisualEffect bonfireVisual;

    /// <summary>玩家这一次丢弃物品的编号，由丢弃流程生成、读档时恢复；预放置拾取物保持为空，不在Inspector或预制体中配置。</summary>
    [System.NonSerialized]
    public string dropId = string.Empty;

    /// <summary>当事件挂载在角色或敌人上时，指向其ActorManager。</summary>
    public ActorManager actorManager;

    /// <summary>当事件挂载在宝箱或拉杆等交互物体上时，指向其InteractiveObjectController。</summary>
    public InteractiveObjectController interactiveObjectController;

    /// <summary>Unity在首次启用事件触发器时自动向上查找所属角色管理器或环境交互物体控制器。</summary>
    private void Start()
    {
        actorManager = GetComponentInParent<ActorManager>();
        if (actorManager == null)
        {
            interactiveObjectController = GetComponentInParent<InteractiveObjectController>();
        }
    }
}
