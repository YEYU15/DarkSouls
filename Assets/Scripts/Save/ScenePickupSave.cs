using System.Collections.Generic;
using UnityEngine;

/// <summary>记录玩家已经拾取的场景物品，采集到SaveData或在读档后隐藏对应物体；这是普通类，不挂组件、不读写文件。</summary>
public class ScenePickupSave
{
    /// <summary>包含场景路径的已拾取编号；HashSet让同一个拾取物只记录一次，保存其他场景的编号时也不需要扫描那些场景。</summary>
    private readonly HashSet<string> _collectedIds = new HashSet<string>();

    /// <summary>ActorManager.DoAction确认预放置物品已加入库存后调用；记录有固定编号的场景拾取物，动态丢弃物由DroppedItemSave记录拾回。</summary>
    public void RecordCollected(EventCasterManager pickup)
    {
        string id = pickup.PickupSaveKey;
        // 同一个Pickup预制体也用于玩家丢弃物；没有固定编号表示它不属于预放置的场景拾取物。
        if (!string.IsNullOrEmpty(id)) _collectedIds.Add(id);
    }

    /// <summary>后续保存协调脚本在一次拾取流程结束后调用，把全部已拾取编号写入data；不扫描物体，也不修改库存或其他存档记录。</summary>
    public void Capture(SaveData data)
    {
        data.collectedPickupIds.Clear();
        data.collectedPickupIds.AddRange(_collectedIds);
    }

    /// <summary>
    /// 后续继续游戏入口在目标场景加载、背包恢复成功后调用；先读取全部已拾取编号，再隐藏当前已加载场景中对应的Pickup。
    /// 场景刚加载时尚未拾取的物体保持原样，已拾取物关闭交互并隐藏；不会再次加入库存，也不在这里保存文件。
    /// </summary>
    public void Restore(SaveData data)
    {
        _collectedIds.Clear();
        _collectedIds.UnionWith(data.collectedPickupIds);
        // 包含停用的拾取物，避免物体的当前显示状态影响编号匹配；不为这些对象增加注册和注销流程。
        EventCasterManager[] events = Object.FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        foreach (EventCasterManager pickup in events)
        {
            if (pickup.EventName != "Pickup" || !_collectedIds.Contains(pickup.PickupSaveKey)) continue;
            pickup.Active = false;
            pickup.gameObject.SetActive(false);
        }
    }
}
