using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 库存数据辅助类：保存一个背包的格子和修改保护，负责查询、增删、锁定与移动。
/// 这是普通C#类，不挂Unity物体，不依赖玩家绑定；装备流程调用TryExchangeEquipment取出新装备、放回旧装备，这里不保存已装备记录，不更换人物模型。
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
    /// <summary>本次游玩的获得记录。场景重载后由存档协调组件交回同一份记录。</summary>
    internal InventoryAcquisitionHistory AcquisitionHistory { get; set; } = new();
    /// <summary>
    /// 库存一次添加、扣除、锁定、移动或装备转移尚未结束时为true，包含执行变化监听方法的期间。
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

        return _slots[index].CreateSnapshot();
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
                // 库存直接补充已有格子的数量；全部修改结束后才发送通知。
                slot.count += amount;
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

            // 库存将新格插入普通区前面。
            _slots.InsertRange(insertIndex, newSlots);

            AcquisitionHistory.Record(item.itemId);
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
    /// 不执行Use或丢弃资格校验；数量归零不自动清除快捷栏或随身包绑定，绑定与使用由InventoryManager负责。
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
            // 库存从列表开头扣除；删除当前格后，下一个格会移到同一下标。
            for (int i = 0; i < _slots.Count && remaining > 0;)
            {
                InventorySlot slot = _slots[i];

                // 不是同种物品，跳过。
                if (!slot.Matches(item))
                {
                    i++;
                    continue;
                }

                // 这一格最多扣这么多，取剩余需求和这一格数量的最小值。
                int amount = Math.Min(remaining, slot.count);
                slot.count -= amount;
                // 从剩余需求中减去这次安排扣除的数量。
                remaining -= amount;
                if (slot.count == 0) _slots.RemoveAt(i);
                else i++;
            }

            // 实际扣除量 = 请求数量 - 没安排出去的数量。
            int removed = count - remaining;

            // 一格都没扣到，直接返回0，不修改数据、不发事件。
            if (removed == 0) return 0;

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
    /// 切换指定库存格的锁定，返回是否成功切换，不是切换后的locked值。
    /// 所有物品类型都可锁定；锁定置于锁定区末尾，解锁置于普通区最前。
    /// 其他格保持相对顺序，不自动重排；锁定不禁止正常消耗。
    /// 越界、空格或重入返回false且不改数据/不通知。
    /// 同下标切换仍改变标记，会发送一次整体通知，不修改物品定义。
    /// </summary>
    public bool ToggleLockSlot(int index)
    {
        // 正在修改/通知中，或下标越界时，直接拒绝。
        if (_isMutating || index < 0 || index >= _slots.Count) return false;

        InventorySlot slot = _slots[index];

        // 空格子没有可以锁定的物品。
        if (slot.IsEmpty) return false;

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

    /// <summary>
    /// 丢弃流程从指定库存格取出数量；关键道具禁止，数量不足或下标无效时拒绝。
    /// 库存先调用createPickup生成可拾回的掉落物，成功返回后才扣除该格，不从其他同种物品格扣量。
    /// 整个过程沿用_isMutating限制其他修改；归零删格后通知一次，快捷绑定保持不变。
    /// </summary>
    internal bool TryDrop(int slotIndex, int count, Action<ItemData, int> createPickup)
    {
        if (_isMutating || slotIndex < 0 || slotIndex >= _slots.Count || count <= 0) return false;
        InventorySlot slot = _slots[slotIndex];
        if (slot.item is KeyItemData || count > slot.count) return false;
        _isMutating = true;
        try
        {
            // 生成失败抛出异常时，下面的扣量尚未执行，原库存保持不变。
            createPickup(slot.item, count);
            slot.count -= count;
            if (slot.count == 0) _slots.RemoveAt(slotIndex);
            NotifyChanges();
            return true;
        }
        finally
        {
            _isMutating = false;
        }
    }

    /// <summary>
    /// 装备流程专用：从指定格取出一件装备，并把旧装备作为新格放回普通区最前。
    /// sourceIndex为-1时不从库存取装备；returnedItem为空时不放回旧装备。当前初始化时两项都不需要，只记录初始装备。
    /// 来源下标和新装备已经由TryEquip检查；库存准备返还格，再调用commitEquipment更换模型、写好装备记录，返回true后才改_slots，最后执行监听方法。
    /// 从准备返还格到全部通知结束，库存拒绝其他增删物品、移动格子、切换锁定或换装操作。
    /// 如果中途抛异常，已经改过的模型、装备记录和库存不会自动恢复；finally只负责解除再次修改库存的限制。
    /// </summary>
    /// <param name="sourceIndex">需要取出装备的库存格下标；-1表示不从库存取装备，用于卸下或初始化。</param>
    /// <param name="returnedItem">需要返还库存的旧装备；首次装备或初始化时为null。</param>
    /// <param name="commitEquipment">调用方提供的方法，负责更换模型、写好装备记录；返回false时库存不取出或放回物品。</param>
    /// <param name="notifyEquipment">模型、装备记录和库存都改好后执行的方法；为null时跳过装备通知。</param>
    internal bool TryExchangeEquipment(int sourceIndex, EquipmentData returnedItem,
        Func<bool> commitEquipment, Action notifyEquipment)
    {
        // 库存正在修改或执行监听方法：拒绝本次操作。
        if (_isMutating) return false;

        // 需要返还旧装备：库存同样检查不可堆叠、编号有效，以及是否与已有同编号物品的配置冲突。
        if (returnedItem != null && (returnedItem.maxStack != 1 || !CanAccept(returnedItem))) return false;

        // 把_isMutating设为true：直到本次操作和通知结束，其他增删物品、移动格子、切换锁定或换装请求都会被拒绝。
        _isMutating = true;
        try
        {
            // 有旧装备需要返还：库存先准备数量为1、未锁定的新格；没有旧装备时不创建格子。
            // 此时新格还没有加入_slots，人物模型、装备记录和库存物品都还没有改变。
            InventorySlot returnedSlot = returnedItem == null ? null
                : new InventorySlot { item = returnedItem, count = 1, locked = false };

            // commitEquipment()在这里真正执行调用方提供的方法，例如Change中的第一个匿名方法。
            // 调用方先更换人物模型、写好装备记录；例如资源缺失时返回false，库存不取出、不放回，也不执行变化监听方法。
            if (!commitEquipment()) return false;

            // 模型和装备记录已经改好：库存移除调用方选中的装备格。
            // sourceIndex=-1表示卸下或初始化，因此跳过移除。
            if (sourceIndex >= 0) _slots.RemoveAt(sourceIndex);

            // 有旧装备时，库存把准备好的返还格插入普通区最前；没有旧装备就跳过。
            if (returnedSlot != null)
            {
                // 库存跳过列表开头连续的锁定格，找到第一个普通格的位置；没有锁定格时位置就是0。
                int insertIndex = 0;
                while (insertIndex < _slots.Count && _slots[insertIndex].locked) insertIndex++;
                // 旧装备插入这个位置，其余格保持原来的相对顺序，不重新排序。
                _slots.Insert(insertIndex, returnedSlot);
            }

            // 到这里，人物模型、装备记录和库存都已经改好；现在才执行监听方法，监听方法看到的是换装后的结果。
            // 本次取出或放回过物品：NotifyChanges执行OnInventoryChanged里的监听方法；初始化没有增删库存，因此不执行。
            if (sourceIndex >= 0 || returnedSlot != null) NotifyChanges();

            // 库存通知完成后，再执行调用方提供的装备通知方法；?.Invoke()表示非null才调用。
            // 当前调用方会在这里通过NotifyEquipment执行武器及装备事件的监听方法，不是再次登记监听。
            notifyEquipment?.Invoke();

            // 模型、装备记录和库存已经改好，监听方法也已执行，返回true。
            return true;
        }
        finally
        {
            // 无论成功、返回false还是发生异常，都把_isMutating恢复为false，允许下一次修改。
            // 这里不会把已经改过的模型、装备记录或库存恢复原样。
            _isMutating = false;
        }
    }

    /// <summary>
    /// InventoryManager.TryRestoreContents在装备恢复的提交方法中调用，外层TryExchangeEquipment已经限制其他库存修改。
    /// 直接用存档转换出的格子替换库存，保留数量、顺序和锁定状态；不合并、不插入新物品，最后发送一次库存变化通知。
    /// </summary>
    internal void RestoreSlots(List<InventorySlot> slots)
    {
        _slots.Clear();
        _slots.AddRange(slots);
        NotifyChanges();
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
    /// </summary>
    private void NotifyChanges()
    {
        OnInventoryChanged?.Invoke();
    }

}
