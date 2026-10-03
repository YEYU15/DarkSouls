using UnityEngine;

/// <summary>
/// 材料的共享定义，可配置堆叠上限，但不是消耗品，也没有Use方法。
/// 不实现合成、强化或升级；这些玩法须在后续独立需求中设计。
/// </summary>
[CreateAssetMenu(fileName = "Material", menuName = "Inventory/Material")]
public class MaterialData : ItemData
{
    /// <summary>
    /// 新实例默认归入材料分类，堆叠模板值为99，可在具体资产中调整。
    /// 99不是所有材料的正式玩法上限；加载时保留资产已保存的配置。
    /// </summary>
    public MaterialData()
    {
        itemType = ItemCategory.Material;
        maxStack = 99;
    }
}
