/// <summary>
/// 其他物品的占位数据类型。本期不定义具体其他物品，也不开放创建菜单。
/// 不提供Use或装备行为；不能用它代替已有明确分类的物品。
/// </summary>
public class OtherData : ItemData
{
    /// <summary>
    /// 新实例默认归入其他分类，每格1个；这里只声明占位配置。
    /// </summary>
    public OtherData()
    {
        itemType = ItemCategory.Other;
        maxStack = 1;
    }
}
