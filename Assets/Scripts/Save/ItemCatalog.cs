using UnityEngine;

/// <summary>保存可以写入存档的物品定义；读档时按itemId找到现有资产，不创建另一份物品定义。</summary>
[CreateAssetMenu(fileName = "ItemCatalog", menuName = "Save/Item Catalog")]
public class ItemCatalog : ScriptableObject
{
    /// <summary>项目使用的有效物品定义，每个itemId必须非空且唯一；新增正式物品时把资产加入这个数组。</summary>
    public ItemData[] items = new ItemData[0];

    /// <summary>后续读档入口传入存档中的物品编号；找到后返回对应资产，未登记的编号返回null，由读档入口决定是否停止恢复。</summary>
    public ItemData Find(string itemId)
    {
        // 当前物品很少，直接遍历已有数组即可，不再维护一份字典或资源扫描结果。
        foreach (ItemData item in items)
            if (item.itemId == itemId) return item;
        return null;
    }
}
