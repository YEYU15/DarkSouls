using System;

/// <summary>
/// 背包里的一个格子（运行时数据）。
/// 它记录：这个格子放了什么、放了多少、是否锁定。
/// 物品的共享配置来自 ItemData；多个格子可以引用同一个 ItemData。
/// 这个类不负责增删物品，也不负责刷新 UI，这些交给背包管理器。
/// 它是可序列化的普通类，不会挂到 GameObject 上。
/// </summary>
[Serializable]
public class InventorySlot
{
    /// <summary>每堆库存物品的运行时标识，库存格移动时保留，供界面刷新后找回同一堆物品。</summary>
    internal object Identity { get; } = new object();

    /// <summary>复制格子的数量和锁定状态，同时保留物品配置引用与运行时标识。</summary>
    internal InventorySlot CreateSnapshot() => (InventorySlot)MemberwiseClone();

    /// <summary>
    /// 这个格子引用的物品配置。
    /// 有物品时指向对应的 ItemData；空格子时为 null。
    /// </summary>
    public ItemData item;

    /// <summary>
    /// 这个格子当前持有的数量。
    /// 不能为负、不能超过堆叠上限等规则，由背包管理器保证。
    /// </summary>
    public int count;

    /// <summary>
    /// 整理时是否锁定这个格子。
    /// InventoryManager负责切换关键道具格的锁定及分区移动；锁定不禁止正常消耗。
    /// 这里只保存标记，不自行重排其他格或同步同编号格。
    /// </summary>
    public bool locked;

    /// <summary>
    /// 是否是空格子：没有物品配置，或者数量不是正数。
    /// 只做判断，不会修改 item 或 count。
    /// </summary>
    public bool IsEmpty => item == null || count <= 0;

    /// <summary>
    /// 这个格子还能再放多少个同种物品。
    /// 空格子返回 0；如果当前数量已经超过上限，也返回 0。
    /// 只查询，不会修复异常数据。
    /// </summary>
    public int RemainingSpace
    {
        get
        {
            if (IsEmpty)
            {
                return 0;
            }

            int stackLimit = Math.Max(1, item.maxStack);
            return Math.Max(0, stackLimit - count);
        }
    }

    /// <summary>
    /// 判断这个格子是否装着和 other 同一种物品。
    /// 通过 itemId 比较，而不是比较 ItemData 引用或显示名称。
    /// 空格子、other 为 null、或者任意一方 itemId 为空时，都返回 false。
    /// </summary>
    public bool Matches(ItemData other)
    {
        if (IsEmpty || other == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(item.itemId) || string.IsNullOrWhiteSpace(other.itemId))
        {
            return false;
        }

        return string.Equals(item.itemId, other.itemId, StringComparison.Ordinal);
    }
}
