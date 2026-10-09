/// <summary>
/// 消耗品的共享定义。具体消耗品必须实现自己的使用效果，不能直接创建本基类资产。
/// 这里只负责效果契约，不保存或扣除玩家持有数量。
/// </summary>
public abstract class ConsumableData : ItemData
{
    /// <summary>
    /// 为新实例提供默认分类和堆叠上限。
    /// 这里只赋值普通字段；加载已有资产时，Unity会再恢复资产中保存的配置。
    /// </summary>
    protected ConsumableData()
    {
        itemType = ItemCategory.Consumable;
        maxStack = 99;
    }

    /// <summary>
    /// 对指定角色产生使用效果。具体效果由子类实现；InventoryManager.UseItem在效果执行成功后扣除背包数量。
    /// </summary>
    public abstract void Use(ActorManager user);
}
