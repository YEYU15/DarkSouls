using UnityEngine;

/// <summary>
/// 一种物品的共享定义，保存名称、图标等配置，不保存玩家持有数量。
/// 基类不能直接实例化，也不提供资产创建菜单；具体物品由后续子类定义。
/// </summary>
public abstract class ItemData : ScriptableObject
{
    /// <summary>
    /// 物品种类的唯一编号。同一种物品的格子按此编号匹配，不使用显示名称。
    /// </summary>
    public string itemId = string.Empty;

    /// <summary>
    /// 界面展示的物品名称，可以与唯一编号不同。
    /// </summary>
    public string itemName = string.Empty;

    /// <summary>
    /// 物品说明文字。
    /// [TextArea] 让它在 Inspector 里显示为多行输入框。
    /// </summary>
    [TextArea]
    public string description = string.Empty;

    /// <summary>
    /// 界面使用的图标，不是场景中的物品预制体。
    /// </summary>
    public Sprite icon;

    /// <summary>
    /// 界面分类；使用和装备资格由具体子类决定。
    /// </summary>
    public ItemCategory itemType = ItemCategory.Other;

    /// <summary>
    /// 单个格子的堆叠上限，不是整个背包的容量。具体子类可设置自己的默认值。
    /// [Min(1)] 保证它至少为 1。
    /// </summary>
    [Min(1)]
    public int maxStack = 1;

    /// <summary>
    /// 如果 maxStack > 1，说明这种物品可以在一个格子里堆叠。
    /// </summary>
    public bool IsStackable => maxStack > 1;
}
