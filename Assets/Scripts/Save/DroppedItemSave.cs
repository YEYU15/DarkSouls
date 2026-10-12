using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>记录玩家丢到地上且尚未拾回的物品，采集到SaveData或在读档后重新生成；这是普通类，不挂组件、不读写文件。</summary>
public class DroppedItemSave
{
    /// <summary>所有场景中尚未拾回的掉落记录；每次丢弃单独一份，拾回时按dropId移除，不合并同种物品。</summary>
    private readonly List<DroppedItemSaveData> _drops = new List<DroppedItemSaveData>();

    /// <summary>InventoryManager生成并配置拾取物后调用；为本次丢弃生成编号，并记录实际物品、数量、场景和位置。</summary>
    public void RecordDropped(EventCasterManager pickup)
    {
        pickup.dropId = Guid.NewGuid().ToString("N");
        // ponytail: 当前Pickup不移动，保存生成位置即可；以后加入物理散落时再在采集阶段更新位置。
        _drops.Add(new DroppedItemSaveData
        {
            dropId = pickup.dropId,
            scenePath = pickup.gameObject.scene.path,
            itemId = pickup.pickupItem.itemId,
            count = pickup.pickupCount,
            position = pickup.transform.position,
            rotation = pickup.transform.rotation
        });
    }

    /// <summary>ActorManager确认动态掉落物已全部加入库存后调用；移除这一份掉落记录，之后保存和恢复都不再生成它。</summary>
    public void RecordCollected(EventCasterManager pickup)
    {
        _drops.RemoveAll(record => record.dropId == pickup.dropId);
    }

    /// <summary>后续保存协调脚本在丢弃或拾回流程结束后调用；替换data中的掉落列表，保留所有场景尚未拾回的记录。</summary>
    public void Capture(SaveData data)
    {
        data.droppedItems.Clear();
        data.droppedItems.AddRange(_drops);
    }

    /// <summary>
    /// 后续继续游戏入口在目标场景刚加载、玩家初始化与背包恢复成功后调用一次。
    /// 先通过catalog找齐全部掉落物定义，再替换记录，仅在当前玩家场景按原编号、数量、位置和旋转生成Pickup。
    /// 找不到物品时返回false和原因，保留原记录且不生成物体；本方法不添加库存、不重新登记丢弃、不读写文件。
    /// </summary>
    public bool TryRestore(InventoryManager inventory, SaveData data, ItemCatalog catalog, out string message)
    {
        message = string.Empty;
        // 先找齐物品，不能跳过未知编号后把地面物品从存档中丢失。
        var items = new ItemData[data.droppedItems.Count];
        for (int index = 0; index < items.Length; index++)
        {
            items[index] = catalog.Find(data.droppedItems[index].itemId);
            if (items[index] == null)
            {
                message = "地面丢弃物未登记：" + data.droppedItems[index].itemId;
                return false;
            }
        }

        // 保存所有场景的记录，但只生成当前玩家所在场景的物品；其他场景的记录继续保留。
        _drops.Clear();
        _drops.AddRange(data.droppedItems);
        Scene scene = inventory.gameObject.scene;
        for (int index = 0; index < _drops.Count; index++)
        {
            DroppedItemSaveData record = _drops[index];
            if (record.scenePath != scene.path) continue;
            EventCasterManager pickup = UnityEngine.Object.Instantiate(inventory.dropPickupPrefab, record.position, record.rotation);
            SceneManager.MoveGameObjectToScene(pickup.gameObject, scene);
            pickup.pickupItem = items[index];
            pickup.pickupCount = record.count;
            pickup.dropId = record.dropId;
            pickup.Active = true;
        }
        return true;
    }
}
