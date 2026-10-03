using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 当前实现S1c入库、S1d-1扣除及S1d-2锁定/移动的运行时背包数据，不是单例。
/// 正式ActorManager.Bind挂载/开合、快捷绑定、装备和使用留各自后续阶段。
/// </summary>
public class InventoryManager : ActorManagerInterface
{
    private readonly List<InventorySlot> _slots = new List<InventorySlot>();
    /// <summary>
    ///当前已经分配出去的最后一个“获取顺序号”。
    /// </summary>
    private long _lastAcquisitionOrder;
    // 添加、扣除、锁定和移动共用保护，包含事件通知期间；不是线程锁。
    private bool _isMutating;

    /// <summary>
    /// 背包整体变化事件：一次实际发生增减、锁定或移动的操作完成后触发一次。
    /// 无效输入（数量<=0、物品不被接受等）不会触发。
    /// 触发时所有数量和格下标都已更新完毕，订阅者应重新查询最新数据。
    /// 适合刷新整个背包列表，包括新增、删除及仅移位的格子。
    /// </summary>
    public event Action OnInventoryChanged;

    /// <summary>
    /// 单个背包格变化事件：通知数量/锁定改变、新建或手动重排后内容改变的位置。
    /// 参数是格子在背包中的最终下标（不是快捷栏下标）。
    /// 已删除的格子不发送失效下标；新增/删除导致其他格移位时，由 OnInventoryChanged 刷新完整列表。
    /// 适合只刷新指定下标的格子，比如更新数量文本、图标、锁定标记。
    /// </summary>
    public event Action<int> OnSlotChanged;

    /// <summary>
    /// 当前实际存储的格数，不是容量上限；列表不会因达到30格拒绝入库。
    /// </summary>
    public int SlotCount => _slots.Count;

    /// <summary>
    /// 返回一个格子的查询副本。修改副本的数量/锁定不会绕过管理器改动真实存量。
    /// item仍引用共享物品定义，不复制SO；下标越界会明确抛异常。
    /// </summary>
    public InventorySlot GetSlotSnapshot(int index)
    {
        if (index < 0 || index >= _slots.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        InventorySlot slot = _slots[index];
        return new InventorySlot
        {
            item = slot.item,
            count = slot.count,
            locked = slot.locked,
            acquisitionOrder = slot.acquisitionOrder
        };
    }

    /// <summary>
    /// 按有效itemId查询全背包数量；使用long防止多格总量超过int范围。
    /// 不改变任何字段，无效物品/编号返回0。
    /// </summary>
    public long GetItemCount(ItemData item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.itemId))
        {
            return 0;
        }

        long total = 0;
        foreach (InventorySlot slot in _slots)
        {
            if (slot.Matches(item))
            {
                total += slot.count;
            }
        }

        return total;
    }

    /// <summary>
    /// 返回本次实际加入的数量，不是加入后的总量。
    /// 先填充同种物品未满格，再按maxStack拆成新格；容量不设30格限制。
    /// 无效输入、同编号的类型/上限冲突或通知期间的重入返回0，不改变数据、不发事件。
    /// 本方法不拾取场景物、不执行Use，也不修改物品SO。
    /// stackChanges：记录了哪些已有格子的数量要修改，以及它们修改前的原始下标 OriginalIndex。
    /// insertIndex：新格将要插入的位置。
    /// newSlots.Count：本次要插入的新格数量。
    /// 新格一旦插入，所有原本在 insertIndex 及其后面的格子，都会往后移动 newSlots.Count 位。
    /// </summary>
    public int AddItem(ItemData item, int count)
    {
        // 正在添加/扣除或通知中、数量不是正数、或物品不被接受时，直接拒绝，返回0。
        if (_isMutating || count <= 0 || !CanAccept(item))
        {
            return 0;
        }

        // 设置重入标志，并用finally保证任何情况下都会复位。
        _isMutating = true;
        try
        {
            // remaining表示还没安排出去的数量。
            int remaining = count;
            // stackChanges先记录已有格子的修改计划，不立即改动。
            var stackChanges = new List<StackChange>();

            // 遍历已有格子，先填充同种物品的未满格。
            for (int i = 0; i < _slots.Count && remaining > 0; i++)
            {
                InventorySlot slot = _slots[i];

                // 不是同种物品，或这一格已满，跳过。
                if (!slot.Matches(item) || slot.RemainingSpace == 0)
                {
                    continue;
                }

                // 这一格最多能放这么多，取剩余需求和剩余空间的最小值。
                int amount = Math.Min(remaining, slot.RemainingSpace);
                // 记录这一格最终数量，稍后统一提交。
                stackChanges.Add(new StackChange(slot, i, slot.count + amount));
                // 从剩余需求中减去这次安排的数量。
                remaining -= amount;
            }

            // 用long计算需要新建多少格，向上取整，避免int溢出。
            // 向上取整:(a + b - 1) / b 
            long newSlotCount = ((long)remaining + item.maxStack - 1) / item.maxStack;

            // 获取顺序会溢出long时，放弃本次入库，返回0。
            if (newSlotCount > long.MaxValue - _lastAcquisitionOrder)
            {
                return 0;
            }

            // newSlots保存将要新建的格子。
            var newSlots = new List<InventorySlot>();

            // 按maxStack把剩余数量拆成一个或多个新格。
            while (remaining > 0)
            {
                // 这一格最多装maxStack，取剩余需求和堆叠上限的较小值。
                int amount = Math.Min(remaining, item.maxStack);

                // 新建一个格子，记录物品、数量、锁定状态和获取顺序号。
                newSlots.Add(new InventorySlot
                {
                    item = item,
                    count = amount,
                    locked = false,
                    acquisitionOrder = _lastAcquisitionOrder + newSlots.Count + 1
                });

                // 从剩余需求中减去这一格装的数量。
                remaining -= amount;
            }

            // 从前往后跳过开头连续的锁定格，找到第一个非锁定格的位置。
            // 新格将插在这个位置之前；如果所有格子都锁定，则插到列表末尾。
            int insertIndex = 0;
            while (insertIndex < _slots.Count && _slots[insertIndex].locked)
            {
                insertIndex++;
            }

            // 反转新格列表，让同批最新创建的排在前面。
            newSlots.Reverse();

            // changedIndices记录所有受影响的最终下标，稍后统一通知。
            var changedIndices = new List<int>();

            // 计算已有格在插入新格后的最终下标。
            foreach (StackChange change in stackChanges)
            {
                // 原始下标在插入点或之后时，会被新格往后推 newSlots.Count 位。
                // 原始下标在插入点之前时，位置不变，仍使用原下标。
                int finalIndex = change.OriginalIndex >= insertIndex
                    ? change.OriginalIndex + newSlots.Count   // 在插入点或之后：下标增加
                    : change.OriginalIndex;                   // 在插入点之前：下标不变

                // 把算出的最终下标加入通知列表，供后续刷新使用。
                changedIndices.Add(finalIndex);
            }

            // 新格自身的最终下标也要加入通知列表。
            for (int i = 0; i < newSlots.Count; i++)
            {
                changedIndices.Add(insertIndex + i);
            }

            // 排序，方便通知时按顺序处理。
            changedIndices.Sort();

            // 所有准备工作完成后，统一提交：先插入新格。
            _slots.InsertRange(insertIndex, newSlots);

            // 再更新已有格的数量。
            foreach (StackChange change in stackChanges)
            {
                change.Slot.count = change.FinalCount;
            }

            // 更新获取顺序计数。
            _lastAcquisitionOrder += newSlots.Count;

            // 统一通知订阅者，避免它们看到一半完成的入库。
            NotifyChanges(changedIndices);

            // 返回本次实际加入的数量。
            return count;
        }
        finally
        {
            // 无论成功还是异常，都清除重入标志。
            _isMutating = false;
        }
    }

    /// <summary>
    /// 按当前背包顺序逐格扣除同itemId的物品，返回实际扣除量，不是剩余总量。
    /// 数量不足时有多少扣多少；要求足量的调用方应先检查存量。
    /// 归零格直接从列表移除；剩余格保持顺序、锁定状态和取得序号，不修改SO。
    /// 无效输入、定义冲突或通知期间重入返回0，不改数据、不发事件。
    /// 只通知数量变化且仍存在的格子最终下标，删除/移位由整体事件刷新。
    /// 不执行Use/丢弃资格校验；快捷绑定尚未建立，归零清绑定留S1d后续。
    /// </summary>
    public int RemoveItem(ItemData item, int count)
    {
        // 正在添加/扣除或通知中、数量不是正数、或物品不被接受时，直接拒绝，返回0。
        if (_isMutating || count <= 0 || !CanAccept(item))
        {
            return 0;
        }

        // 设置重入标志，并用finally保证任何情况下都会复位。
        _isMutating = true;
        try
        {
            // remaining表示还没安排扣除的数量。
            int remaining = count;
            // stackChanges先记录已有格子的修改计划，不立即改动。
            var stackChanges = new List<StackChange>();

            // 从当前下标0开始安排扣除，先记录计划，不边遍历边删除。
            for (int i = 0; i < _slots.Count && remaining > 0; i++)
            {
                InventorySlot slot = _slots[i];

                // 不是同种物品，跳过。
                if (!slot.Matches(item)) continue;

                // 这一格最多扣这么多，取剩余需求和这一格数量的最小值。
                int amount = Math.Min(remaining, slot.count);
                // 记录这一格最终数量，稍后统一提交。
                stackChanges.Add(new StackChange(slot, i, slot.count - amount));
                // 从剩余需求中减去这次安排扣除的数量。
                remaining -= amount;
            }

            // 实际扣除量 = 请求数量 - 没安排出去的数量。
            int removed = count - remaining;

            // 一格都没扣到，直接返回0，不修改数据、不发事件。
            if (removed == 0) return 0;

            // changedIndices记录所有受影响的最终下标，稍后统一通知。
            var changedIndices = new List<int>();

            // 计划按原下标递增；累计前面将被删除的格数，算出存活格最终下标。
            int deletedBefore = 0;
            foreach (StackChange change in stackChanges)
            {
                // 最终数量为0表示这一格会被删除，不加入单格通知。
                if (change.FinalCount == 0)
                {
                    deletedBefore++;
                }
                else
                {
                    // 存活格最终下标 = 原始下标 - 前面已删除的格数。
                    changedIndices.Add(change.OriginalIndex - deletedBefore);
                }
            }

            // 统一提交数量。归零的对象不再作为有效库存格保留。
            foreach (StackChange change in stackChanges)
            {
                change.Slot.count = change.FinalCount;
            }

            // 从后往前删除：删除后面的格子不会改变前面待删格的原下标。
            for (int i = stackChanges.Count - 1; i >= 0; i--)
            {
                StackChange change = stackChanges[i];

                // 只删除最终数量为0的格子。
                if (change.FinalCount == 0)
                {
                    _slots.RemoveAt(change.OriginalIndex);
                }
            }

            // 即使所有变化格都被删除、格通知列表为空，整体通知仍只发一次。
            NotifyChanges(changedIndices);

            // 返回本次实际扣除的数量。
            return removed;
        }
        finally
        {
            // 无论成功还是异常，都清除重入标志。
            _isMutating = false;
        }
    }

    /// <summary>
    /// 将sourceIndex的格插入到targetIndex最终位置，返回是否真的发生移动。
    /// 只能在同一锁定分区内移动；不是两格交换，不合并数量，不自动排序。
    /// 两个下标均为操作前的有效下标，targetIndex也是移动完成后的目标下标。
    /// 越界、同下标、跨分区或重入返回false且不改数据/不通知。
    /// 移动不改变SO、数量、锁定和取得序号；受影响区间每格通知一次，整体一次。
    /// </summary>
    public bool MoveSlot(int sourceIndex, int targetIndex)
    {
        // 正在添加/扣除/通知中、下标越界、或源目标相同时，直接拒绝。
        if (_isMutating || sourceIndex < 0 || sourceIndex >= _slots.Count
            || targetIndex < 0 || targetIndex >= _slots.Count || sourceIndex == targetIndex)
        {
            return false;
        }

        // 源格与目标格的锁定状态必须一致，否则不允许移动。
        InventorySlot source = _slots[sourceIndex];
        if (source.locked != _slots[targetIndex].locked) return false;

        // 设置重入标志，并用finally保证任何情况下都会复位。
        _isMutating = true;
        try
        {
            // 插入移动会让源/目标之间的格子逐个移位，先准备这段最终下标。
            var changedIndices = new List<int>();
            int first = Math.Min(sourceIndex, targetIndex);
            int last = Math.Max(sourceIndex, targetIndex);

            // 记录从 first 到 last 的所有下标，这些格子的位置都会变化。
            for (int i = first; i <= last; i++) changedIndices.Add(i);

            // 先取出源格，再插到最终目标下标；不需要给向后移动的目标减1。
            _slots.RemoveAt(sourceIndex);
            _slots.Insert(targetIndex, source);

            // 统一通知订阅者，避免它们看到一半完成的移动。
            NotifyChanges(changedIndices);

            // 返回移动成功。
            return true;
        }
        finally
        {
            // 无论成功还是异常，都清除重入标志。
            _isMutating = false;
        }
    }

    /// <summary>
    /// 切换指定关键道具格的锁定，返回是否成功切换，不是切换后的locked值。
    /// 仅KeyItemData可锁定；锁定置于锁定区末尾，解锁置于普通区最前。
    /// 其他格保持相对顺序，不按取得序号自动重排；锁定不禁止正常消耗。
    /// 越界、非关键道具/空格或重入返回false且不改数据/不通知。
    /// 同下标切换仍改变标记，会通知该格一次和整体一次，不修改SO/取得序号。
    /// </summary>
    public bool ToggleLockSlot(int index)
    {
        // 正在修改/通知中，或下标越界时，直接拒绝。
        if (_isMutating || index < 0 || index >= _slots.Count) return false;

        InventorySlot slot = _slots[index];

        // 空格子或非关键物品不允许切换锁定。
        if (slot.IsEmpty || !(slot.item is KeyItemData)) return false;

        // 统计开头连续锁定格的数量，即当前锁定区的长度。
        int lockedCount = 0;
        while (lockedCount < _slots.Count && _slots[lockedCount].locked) lockedCount++;

        // 解锁后锁定区少一个，因此普通区起点是原 lockedCount - 1。
        // 锁定时新格放在原锁定区末尾，其他锁定格不动。
        int targetIndex = slot.locked ? lockedCount - 1 : lockedCount;

        // 设置重入标志，并用 finally 保证任何情况下都会复位。
        _isMutating = true;
        try
        {
            // 记录从 first 到 last 的所有下标，这些格子的位置可能变化。
            var changedIndices = new List<int>();
            int first = Math.Min(index, targetIndex);
            int last = Math.Max(index, targetIndex);
            for (int i = first; i <= last; i++) changedIndices.Add(i);

            // 即使位置没变，锁定标记仍需要切换和通知。
            slot.locked = !slot.locked;

            // 如果位置变了，取出源格并插到目标下标。
            if (index != targetIndex)
            {
                _slots.RemoveAt(index);
                _slots.Insert(targetIndex, slot);
            }

            // 统一通知订阅者，避免它们看到一半完成的切换。
            NotifyChanges(changedIndices);

            // 切换成功。
            return true;
        }
        finally
        {
            // 无论成功还是异常，都清除重入标志。
            _isMutating = false;
        }
    }

    // 同itemId的定义必须维持相同具体类型与堆叠上限，避免错误合并或半途拒绝。
    private bool CanAccept(ItemData item)
    {
        // 物品为空、编号为空、或堆叠上限不是正数时，直接拒绝。
        if (item == null || string.IsNullOrWhiteSpace(item.itemId) || item.maxStack <= 0)
        {
            return false;
        }

        // 遍历所有已有格子，检查同itemId物品是否存在冲突。
        foreach (InventorySlot slot in _slots)
        {
            // 不是同种物品，跳过。
            if (!slot.Matches(item))
            {
                continue;
            }

            // 同itemId但具体类型不同、堆叠上限不同、或已有数量超上限时，拒绝。
            // ItemData 是抽象类，不能直接创建实例，所以任何非 null 的 ItemData 变量，实际指向的对象一定是某个具体子类实例，或者子类的子类实例，GetType() 返回的是最具体的那个实际类
            if (slot.item.GetType() != item.GetType() || slot.item.maxStack != item.maxStack
                || slot.count > item.maxStack)
            {
                return false;
            }
        }

        // 所有检查通过，可以接受。
        return true;
    }

    // 单个监听者出错不能把已提交的增删结果变成“失败”，否则调用方重试可能重复操作。
    private void NotifyChanges(List<int> changedIndices)
    {
        // 先把事件缓存到局部变量，避免通知过程中有人订阅/退订导致集合变化。
        Action<int> slotHandlers = OnSlotChanged;
        Action inventoryHandlers = OnInventoryChanged;

        // 有单格监听者时，逐个下标通知。
        if (slotHandlers != null)
        {
            foreach (int index in changedIndices)
            {
                // 把多播委托拆成单个委托，便于逐个 try/catch。
                foreach (Action<int> handler in slotHandlers.GetInvocationList())
                {
                    // 一个监听者报错，不影响其他监听者，也不影响已经提交的增删结果。
                    try { handler(index); }
                    catch (Exception exception) { Debug.LogWarning("背包格更新监听者异常：" + exception, this); }
                }
            }
        }

        // 有整体监听者时，通知一次整体变化。
        if (inventoryHandlers != null)
        {
            // 同样拆成单个委托，逐个 try/catch。
            foreach (Action handler in inventoryHandlers.GetInvocationList())
            {
                // 单个监听者抛异常只记录警告，不影响其他监听者。
                try { handler(); }
                catch (Exception exception) { Debug.LogWarning("背包整体更新监听者异常：" + exception, this); }
            }
        }
    }

    /// <summary>
    /// 记录一个已有背包格的修改计划。
    /// 在添加/扣除准备阶段先收集，等所有准备完成后再统一提交，避免遍历途中改数据。
    /// </summary>
    private sealed class StackChange
    {
        /// <summary>
        /// 要修改的已有格子引用，提交时直接改它的count。
        /// </summary>
        public readonly InventorySlot Slot;

        /// <summary>
        /// 修改前在_slots里的原始下标，用于计算新增/删除后的最终下标和倒序删除。
        /// </summary>
        public readonly int OriginalIndex;

        /// <summary>
        /// 这一格修改后的最终数量，准备阶段只记录，提交阶段才写入。
        /// </summary>
        public readonly int FinalCount;

        /// <summary>
        /// 创建一条修改计划，三个字段都只读，创建后不能更改。
        /// </summary>
        public StackChange(InventorySlot slot, int originalIndex, int finalCount)
        {
            Slot = slot;
            OriginalIndex = originalIndex;
            FinalCount = finalCount;
        }
    }
}
