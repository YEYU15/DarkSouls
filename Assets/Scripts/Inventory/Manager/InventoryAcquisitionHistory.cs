using System;
using System.Collections.Generic;

/// <summary>按物品编号记录本次游玩的获得顺序及查看状态，供背包显示。</summary>
internal sealed class InventoryAcquisitionHistory
{
    /// <summary>每种物品最后一次入库的顺序及当前是否有未查看的获得记录。</summary>
    private readonly Dictionary<string, (long Order, bool IsNew)> _items = new(StringComparer.Ordinal);

    /// <summary>本次游玩中成功添加物品的次数，用来比较不同物品的获得顺序。</summary>
    private long _order;

    /// <summary>成功入库后更新顺序，并将这次获得标记为未查看。</summary>
    internal void Record(string itemId) => _items[itemId] = (++_order, true);

    /// <summary>返回物品的获得状态。顺序为零表示本次游玩没有获得记录。</summary>
    internal (long Order, bool IsNew) Get(string itemId) => _items.TryGetValue(itemId, out var entry) ? entry : default;

    /// <summary>查看后清除新标记，保留原获得顺序。返回本次是否改变了标记。</summary>
    internal bool MarkViewed(string itemId)
    {
        var entry = Get(itemId);
        if (!entry.IsNew) return false;

        _items[itemId] = (entry.Order, false);
        return true;
    }
}
