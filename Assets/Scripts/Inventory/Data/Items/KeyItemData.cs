using UnityEngine;

/// <summary>
/// 钥匙等关键道具的共享定义，不提供消耗品Use或装备行为。
/// 开锁、任务激活及禁止丢弃的实际流程不在本类中实现。
/// </summary>
[CreateAssetMenu(fileName = "KeyItem", menuName = "Inventory/Key Item")]
public class KeyItemData : ItemData
{
    /// <summary>
    /// 新实例默认归入关键道具分类，每格1个；这里只赋普通配置字段。
    /// 已有资产加载时会恢复保存的值，数量约束由后续背包流程保证。
    /// </summary>
    public KeyItemData()
    {
        itemType = ItemCategory.KeyItem;
        maxStack = 1;
    }
}
