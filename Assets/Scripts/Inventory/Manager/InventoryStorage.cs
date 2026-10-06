using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 库存数据辅助类：保存一个背包的格子和修改保护，负责查询、增删、锁定与移动。
/// 这是普通C#类，不挂Unity物体，不依赖玩家绑定，不负责面板、暂停、装备或道具使用。
/// </summary>
public sealed class InventoryStorage
{
    /// <summary>库存辅助类记录所属背包管理器，只用于警告日志定位，不参与库存规则判断。</summary>
    private readonly UnityEngine.Object _loggingContext;

    /// <summary>创建独立库存；日志上下文可以为空，库存操作不需要角色或面板配置。</summary>
    public InventoryStorage(UnityEngine.Object loggingContext = null)
    {
        _loggingContext = loggingContext;
    }

    /// <summary>库存保存所有背包格子；readonly限制列表引用不能重新赋值，但仍允许添加、删除格子和修改格子内容。</summary>
    private readonly List<InventorySlot> _slots = new List<InventorySlot>();
    /// <summary>
    /// 库存一次添加、扣除、锁定或移动尚未结束时为true，包含NotifyChanges执行监听方法的期间。
    /// 例如添加材料A后正在通知监听方法，监听方法又要求添加材料B：库存拒绝第二次修改，第一次结束后才恢复为false。
    /// 这是防止方法执行期间再次修改同一库存的标记，不是线程锁，也不要求等待下一帧。
    /// </summary>
    private bool _isMutating;

    /// <summary>
    /// 背包整体变化事件：一次实际发生增减、锁定或移动的操作完成后触发一次。
    /// 无效输入（数量&lt;=0、物品不被接受等）不会触发。
    /// 触发时所有数量和格下标都已更新完毕，订阅者应重新查询最新数据。
    /// 适合刷新整个背包列表，包括新增、删除及仅移位的格子。
    /// </summary>
    public event Action OnInventoryChanged;

    /// <summary>
    /// 当前实际存储的格数，不是容量上限；列表不会因达到30格拒绝入库。
    /// </summary>
    public int SlotCount => _slots.Count;

    /// <summary>
    /// 返回一个格子的查询副本。修改副本的数量/锁定不会绕过管理器改动真实存量。
    /// item仍引用共享物品定义，不复制ScriptableObject物品定义；下标越界会明确抛异常。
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
            locked = slot.locked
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
    /// 本方法不拾取场景物、不执行Use，也不修改物品定义。
    /// stackChanges：记录了哪些已有格子的数量要修改，以及它们修改前的原始下标 OriginalIndex。
    /// insertIndex：新格将要插入的位置。
    /// newSlots.Count：本次要插入的新格数量。
    /// 新格一旦插入，所有原本在 insertIndex 及其后面的格子，都会往后移动 newSlots.Count 位。
    /// </summary>
    public int AddItem(ItemData item, int count)
    {
        // 第一次库存修改尚未结束，或数量/物品定义无效：库存拒绝本次添加，返回0。
        // 例如AddItem(A)调用NotifyChanges，监听方法又调用AddItem(B)：此时_isMutating仍为true，B不会被加入。
        // 第一次调用结束后finally会清除标记；玩家之后正常拾取B，不会因这个标记被拒绝。
        if (_isMutating || count <= 0 || !CanAccept(item))
        {
            return 0;
        }

        // 库存标记本次添加尚未结束；添加和NotifyChanges全部执行完后，finally才清除标记。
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

            // newSlots保存将要新建的格子。
            var newSlots = new List<InventorySlot>();

            // 按maxStack把剩余数量拆成一个或多个新格。
            while (remaining > 0)
            {
                // 这一格最多装maxStack，取剩余需求和堆叠上限的较小值。
                int amount = Math.Min(remaining, item.maxStack);

                // 新建一个格子，记录物品、数量和锁定状态。
                newSlots.Add(new InventorySlot
                {
                    item = item,
                    count = amount,
                    locked = false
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

            // 所有准备工作完成后，统一提交：先插入新格。
            _slots.InsertRange(insertIndex, newSlots);

            // 再更新已有格的数量。
            foreach (StackChange change in stackChanges)
            {
                change.Slot.count = change.FinalCount;
            }

            // 统一通知订阅者，避免它们看到一半完成的入库。
            NotifyChanges();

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
    /// 归零格直接从列表移除；剩余格保持顺序和锁定状态，不修改物品定义。
    /// 无效输入、定义冲突或通知期间重入返回0，不改数据、不发事件。
    /// 不执行Use或丢弃资格校验；数量归零不自动清除快捷栏或随身包绑定，绑定与使用功能留后续阶段。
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

            // 扣除完成后，库存辅助类发送一次整体通知，包括全部删空的情况。
            NotifyChanges();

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
    /// 移动不改变物品定义、数量和锁定状态；完成后发送一次整体通知。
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
            // 先取出源格，再插到最终目标下标；不需要给向后移动的目标减1。
            _slots.RemoveAt(sourceIndex);
            _slots.Insert(targetIndex, source);

            // 统一通知订阅者，避免它们看到一半完成的移动。
            NotifyChanges();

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
    /// 其他格保持相对顺序，不自动重排；锁定不禁止正常消耗。
    /// 越界、非关键道具/空格或重入返回false且不改数据/不通知。
    /// 同下标切换仍改变标记，会发送一次整体通知，不修改物品定义。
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
            // 即使位置没变，锁定标记仍需要切换和通知。
            slot.locked = !slot.locked;

            // 如果位置变了，取出源格并插到目标下标。
            if (index != targetIndex)
            {
                _slots.RemoveAt(index);
                _slots.Insert(targetIndex, slot);
            }

            // 统一通知订阅者，避免它们看到一半完成的切换。
            NotifyChanges();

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

    /// <summary>
    /// InventoryStorage在库存修改完成后，执行之前登记到OnInventoryChanged中的监听方法。
    /// 例如面板登记了HandleInventoryChanged，这里执行它后，面板才会调用RefreshInventory刷新列表。
    /// 某个监听方法执行出错时只记录警告，继续执行其他监听方法，不把已经完成的库存修改当成失败。
    /// </summary>
    private void NotifyChanges()
    {
        // 库存先记住本次要执行的监听方法；执行期间新增或取消的监听只影响下一次通知。
        Action inventoryHandlers = OnInventoryChanged;

        // 其他脚本登记过监听方法时，库存才执行下面的通知；没有监听方法就跳过。
        if (inventoryHandlers != null)
        {
            // 库存取出每个登记的监听方法，分别执行，避免一个方法出错后阻止其他方法执行。
            foreach (Action handler in inventoryHandlers.GetInvocationList())
            {
                // handler()在这里真正调用监听方法，例如面板的HandleInventoryChanged；不是再次登记监听。
                // 监听方法出错时，库存只记录警告；库存修改已经完成，调用方不应因此重试并重复修改。
                try { handler(); }
                catch (Exception exception) { Debug.LogWarning("背包整体更新监听者异常：" + exception, _loggingContext); }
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
        /// 修改前在_slots里的原始下标，用于扣除后倒序删除归零格。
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
