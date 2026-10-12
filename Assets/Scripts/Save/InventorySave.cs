using System;
using System.Collections.Generic;

/// <summary>采集背包存档记录，或把已经读取的记录恢复到玩家；不读写文件，也不挂在Unity物体上。</summary>
public static class InventorySave
{
    /// <summary>
    /// 后续保存协调脚本在玩家装备初始化完成、当前物品操作结束后调用本方法。
    /// inventory是要保存的背包，data是本次保存使用的SaveData；本方法更新库存、装备和两栏绑定，保留玩家与场景进度等其他记录。
    /// 每个库存格分别复制编号、数量和锁定状态；装备和绑定只复制编号，不保存物品资产引用、当前道具下标或持握状态。
    /// </summary>
    public static void Capture(InventoryManager inventory, SaveData data)
    {
        // 清除上一次采集的库存记录，再按真实下标逐格复制，不合并同种物品，也不重新排序。
        data.inventorySlots.Clear();
        for (int index = 0; index < inventory.SlotCount; index++)
        {
            InventorySlot snapshot = inventory.GetSlotSnapshot(index);
            data.inventorySlots.Add(new InventorySlotSaveData
            {
                itemId = snapshot.item.itemId,
                count = snapshot.count,
                locked = snapshot.locked
            });
        }

        // 遍历七个固定装备位置；空位置也记录，避免以后读取时把空位置误当成初始装备。
        data.equipmentSlots.Clear();
        foreach (EquipSlotType slot in Enum.GetValues(typeof(EquipSlotType)))
        {
            EquipmentData item = inventory.GetEquipped(slot);
            data.equipmentSlots.Add(new EquipmentSlotSaveData
            {
                slot = slot,
                itemId = item != null ? item.itemId : string.Empty
            });
        }

        // 主栏五格、随身包六格分别按原位置写编号；空绑定写空字符串，数量用完的绑定仍然保留。
        // 这里不查询库存数量：数量已经逐格记录在inventorySlots，快捷绑定不另存一份数量。
        for (int index = 0; index < data.quickbar.Length; index++)
        {
            ItemData item = inventory.GetQuickbarSlot(index);
            data.quickbar[index] = item != null ? item.itemId : string.Empty;
        }
        for (int index = 0; index < data.pouch.Length; index++)
        {
            ItemData item = inventory.GetPouchSlot(index);
            data.pouch[index] = item != null ? item.itemId : string.Empty;
        }
    }

    /// <summary>
    /// 后续继续游戏入口在SaveFile.TryLoad成功、玩家装备初始化完成后调用本方法。
    /// inventory是要恢复的玩家背包；data是读出的存档；catalog负责通过物品编号找到项目中的ItemData资产。
    /// catalog 是传进来的 ItemCatalog 物品目录，里面登记项目使用的物品定义资产，例如原素瓶、长剑和盾牌。
    /// 先通过catalog把库存、装备和绑定编号转换成物品定义；全部找到后，才让背包替换数据和手部模型。
    /// 成功返回true；找不到物品或模型准备失败时返回false，通过message说明原因，保留原背包，不修改传入的存档。
    /// </summary>
    public static bool TryRestore(InventoryManager inventory, SaveData data, ItemCatalog catalog, out string message)
    {
        // message交给调用方显示失败原因；成功时保持空字符串。
        message = string.Empty;
        // SaveFile已经检查主要列表与两栏长度；调用方在初始装备准备完成后调用本方法。
        // 数量、锁定顺序和装备位置沿用Capture保存的结果，这里只把编号找回物品定义，暂时不改玩家。
        var slots = new List<InventorySlot>();
        foreach (InventorySlotSaveData record in data.inventorySlots)
        {
            // 存档只保存itemId字符串；Find用这个编号找回共享物品定义，不创建物品模型。
            ItemData item = catalog.Find(record.itemId);
            // 修改或删除物品定义后，旧存档里的编号可能找不到；停止恢复，不把这件物品跳过去。
            if (item == null)
            {
                message = "库存物品未登记：" + record.itemId;
                return false;
            }
            // 按存档原样复制数量、锁定和排列顺序；此时玩家的真实库存仍然没有改变。
            slots.Add(new InventorySlot { item = item, count = record.count, locked = record.locked });
        }

        // Capture已经按七个位置保存装备；空编号表示空装备，不会继续保留场景的初始装备。
        var equipped = new Dictionary<EquipSlotType, EquipmentData>();
        foreach (EquipmentSlotSaveData record in data.equipmentSlots)
        {
            EquipmentData item = null;
            // 空编号表示这个位置没有装备，item保持null；有编号时才查询目录。
            if (!string.IsNullOrEmpty(record.itemId))
            {
                ItemData definition = catalog.Find(record.itemId);
                if (definition == null)
                {
                    message = "装备物品未登记：" + record.itemId;
                    return false;
                }
                // 玩家换装时已经检查装备类型和位置，读档直接转换回EquipmentData。
                item = (EquipmentData)definition;
            }
            // 字典用装备位置作为键，用物品定义作为值；null也要记录，恢复时才知道应该清空哪个位置。
            equipped.Add(record.slot, item);
        }

        // 两次调用分别把主栏和随身包的编号转为物品定义数组，通过out带回quickbar和pouch。
        // 任意一栏转换失败，TryRestore就返回false；主栏失败时，||不会继续调用随身包的转换。
        if (!TryResolveBindings(data.quickbar, catalog, out ItemData[] quickbar, out message) ||
            !TryResolveBindings(data.pouch, catalog, out ItemData[] pouch, out message)) return false;

        // 到这里，背包里的编号全部转换完成。模型准备失败时，背包也不会提交这批记录。
        // TryRestoreContents才实际更换人物模型、装备记录、两栏绑定和库存，并通知界面刷新。
        if (!inventory.TryRestoreContents(slots, equipped, quickbar, pouch))
        {
            message = "背包恢复失败：库存正在修改，或手部模型无法创建。";
            return false;
        }
        return true;
    }

    /// <summary>
    /// TryRestore分别传入主栏和随身包的编号数组ids，本方法通过catalog把编号转换为物品定义。
    /// 成功时返回true，通过out items带回同样长度、同样位置顺序的绑定数组；空编号对应null。
    /// 非空编号找不到物品时返回false，通过out message说明失败的编号，调用方不使用未完成的数组。
    /// 本方法不要求库存仍有数量，因为数量用完的消耗品也需要保留快捷绑定；本方法不修改玩家的实际绑定。
    /// </summary>
    private static bool TryResolveBindings(string[] ids, ItemCatalog catalog, out ItemData[] items, out string message)
    {
        // 新数组的每个位置默认都是null；找到物品后才给对应位置赋值。
        items = new ItemData[ids.Length];
        message = string.Empty;
        for (int index = 0; index < ids.Length; index++)
        {
            // 空编号表示没有绑定，保留items[index]为null，继续读取下一个位置。
            if (string.IsNullOrEmpty(ids[index])) continue;
            // 根据当前格保存的编号查找物品定义，不查询库存数量。
            ItemData item = catalog.Find(ids[index]);
            // 绑定时已经限制了消耗品类型；读档只确认编号仍能找到物品。
            if (item == null)
            {
                message = "快捷绑定的物品未登记：" + ids[index];
                return false;
            }
            // 写到相同下标，主栏或随身包里的绑定位置不会改变。
            items[index] = item;
        }
        // 所有位置都转换完成，调用方可以使用items恢复这一栏的绑定。
        return true;
    }
}
