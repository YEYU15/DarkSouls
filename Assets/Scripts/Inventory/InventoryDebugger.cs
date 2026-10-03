using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// S1c/S1d-1/S1d-2开发入口，不是正式背包UI，也不负责创建/绑定玩家背包。
/// 手动指定inventory与testItem；修改仅允许在Play模式，检查使用隔离的临时数据。
/// </summary>
public class InventoryDebugger : MonoBehaviour
{
    public InventoryManager inventory;
    public ItemData testItem;
    [Min(1)] public int addCount = 1;
    [Min(1)] public int removeCount = 1;
    [Min(0)] public int sourceSlotIndex;
    [Min(0)] public int targetSlotIndex;
    [Min(0)] public int lockSlotIndex;
    public bool showPanel = true;

    private Vector2 _scroll;
    private string _lastReport = "指定Inventory与Test Item后，进入Play模式测试添加/扣除。";

    private void OnGUI()
    {
        if (!showPanel) return;

        // 避开现有GameManager左侧武器调试按钮，不接Tab/Start或正式开包逻辑。
        GUILayout.BeginArea(new Rect(180, 10, 440, 540));
        GUILayout.Label("S1c/S1d Inventory Debug（非正式背包界面）");
        GUILayout.Label("测试物品：" + (testItem == null ? "未指定" : testItem.itemId)
            + "；本次添加：" + addCount + "；本次扣除：" + removeCount);
        if (GUILayout.Button("添加测试物品")) AddTestItem();
        if (GUILayout.Button("扣除测试物品")) RemoveTestItem();
        GUILayout.Label("移动：" + sourceSlotIndex + " → " + targetSlotIndex + "；锁定格：" + lockSlotIndex);
        if (GUILayout.Button("移动测试格")) MoveTestSlot();
        if (GUILayout.Button("切换测试格锁定")) ToggleTestSlotLock();
        if (GUILayout.Button("打印背包")) PrintContents();
        if (GUILayout.Button("运行隔离数据检查")) RunDataChecks();
        _scroll = GUILayout.BeginScrollView(_scroll);
        GUILayout.Label(_lastReport);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    [ContextMenu("Inventory/S1c/Add Test Item")]
    public void AddTestItem()
    {
        if (!Application.isPlaying || inventory == null || testItem == null)
        {
            _lastReport = "添加未执行：请进入Play模式并指定Inventory、Test Item。";
            Debug.LogWarning(_lastReport, this);
            return;
        }

        int added = inventory.AddItem(testItem, addCount);
        _lastReport = "请求添加=" + addCount + "；实际添加=" + added
            + "；该物品当前总量=" + inventory.GetItemCount(testItem)
            + "；背包格数=" + inventory.SlotCount
            + (added == 0 ? "\n未入库：检查数量、itemId、maxStack或同编号定义冲突。" : "");
        Debug.Log(_lastReport, this);
    }

    /// <summary>
    /// Play模式扣除指定练习背包的测试物品，展示实际扣除量与剩余总量。
    /// 只是数据调试，不调用Use、不检查丢弃资格、不接游戏按键。
    /// </summary>
    [ContextMenu("Inventory/S1d-1/Remove Test Item")]
    public void RemoveTestItem()
    {
        if (!Application.isPlaying || inventory == null || testItem == null)
        {
            _lastReport = "扣除未执行：请进入Play模式并指定Inventory、Test Item。";
            Debug.LogWarning(_lastReport, this);
            return;
        }

        int removed = inventory.RemoveItem(testItem, removeCount);
        _lastReport = "请求扣除=" + removeCount + "；实际扣除=" + removed
            + "；该物品剩余总量=" + inventory.GetItemCount(testItem)
            + "；背包格数=" + inventory.SlotCount
            + (removed == 0 ? "\n未扣除：检查存量、数量、itemId、maxStack或同编号定义冲突。" : "");
        Debug.Log(_lastReport, this);
    }

    /// <summary>
    /// Play模式插入移动测试格；下标根据最新打印填写，不替代正式拖拽UI。
    /// </summary>
    [ContextMenu("Inventory/S1d-2/Move Test Slot")]
    public void MoveTestSlot()
    {
        if (!Application.isPlaying || inventory == null)
        {
            _lastReport = "移动未执行：请进入Play模式并指定Inventory。";
            Debug.LogWarning(_lastReport, this);
            return;
        }
        bool moved = inventory.MoveSlot(sourceSlotIndex, targetSlotIndex);
        _lastReport = "移动 " + sourceSlotIndex + " → " + targetSlotIndex + "：" + moved
            + (moved ? "；请重新打印，按最新下标继续操作。" : "；检查下标、同下标或跨锁定分区。" );
        Debug.Log(_lastReport, this);
    }

    /// <summary>
    /// Play模式切换关键道具格锁定；成功后下标可能改变，不能连续使用旧下标。
    /// </summary>
    [ContextMenu("Inventory/S1d-2/Toggle Test Slot Lock")]
    public void ToggleTestSlotLock()
    {
        if (!Application.isPlaying || inventory == null)
        {
            _lastReport = "锁定未执行：请进入Play模式并指定Inventory。";
            Debug.LogWarning(_lastReport, this);
            return;
        }
        bool changed = inventory.ToggleLockSlot(lockSlotIndex);
        _lastReport = "切换格 " + lockSlotIndex + " 锁定：" + changed
            + (changed ? "；请重新打印，按最新下标继续操作。" : "；检查下标，该入口仅接受关键道具。" );
        Debug.Log(_lastReport, this);
    }

    [ContextMenu("Inventory/S1c/Print Contents")]
    public void PrintContents()
    {
        if (inventory == null)
        {
            _lastReport = "未指定Inventory，无法打印。";
            Debug.LogWarning(_lastReport, this);
            return;
        }

        var report = new StringBuilder("背包实际格数=" + inventory.SlotCount + "\n");
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            InventorySlot slot = inventory.GetSlotSnapshot(i);
            report.AppendLine("[" + i + "] " + slot.item.itemId + " × " + slot.count
                + " / " + slot.item.maxStack + "；locked=" + slot.locked
                + "；order=" + slot.acquisitionOrder);
        }
        _lastReport = report.ToString();
        Debug.Log(_lastReport, this);
    }

    [ContextMenu("Inventory/S1c/Run Data Checks")]
    public void RunDataChecks()
    {
        _lastReport = RunS1cChecks() + "\n" + RunS1d1Checks() + "\n" + RunS1d2Checks();
        Debug.Log(_lastReport, this);
    }

    /// <summary>
    /// 不依赖Inspector里的背包/资产，可反复执行；不调用ActorManager.Awake/Bind。
    /// 返回逐项期望/实际报告，finally清理所有临时对象；不创建.asset或改场景配置。
    /// 下方测试辅助代码不是入库实现，学习时先读上面的调试入口。
    /// </summary>
    public string RunS1cChecks()
    {
        var results = new CheckReport();
        try
        {
            CheckStacking(results);
            CheckInvalidInput(results);
            CheckOrderingAndEvents(results);
            CheckCapacityAndIsolation(results);
        }
        catch (Exception exception)
        {
            results.Equal("检查流程无意外异常", "none", exception.ToString());
        }
        return results.ToString();
    }

    /// <summary>
    /// 隔离检查S1d-1扣除、归零删格、最终下标、增删共用保护及混合操作。
    /// 不改指定的练习背包，不接快捷绑定、正式UI或ActorManager.Bind。
    /// </summary>
    public string RunS1d1Checks()
    {
        var results = new CheckReport("S1d-1");
        try
        {
            CheckRemovalBasics(results);
            CheckRemovalValidation(results);
            CheckRemovalOrderAndEvents(results);
            CheckRemovalReentry(results);
            CheckMixedAddRemove(results);
        }
        catch (Exception exception)
        {
            results.Equal("扣除检查流程无意外异常", "none", exception.ToString());
        }
        return results.ToString();
    }

    /// <summary>
    /// 隔离检查S1d-2移动、关键道具锁定、分区、不自动重排和四种修改共用保护。
    /// 不使用指定练习背包，不调用UI拖拽或快捷绑定。
    /// </summary>
    public string RunS1d2Checks()
    {
        var results = new CheckReport("S1d-2");
        try
        {
            CheckSlotMovement(results);
            CheckSlotLocking(results);
            CheckSortingReentry(results);
        }
        catch (Exception exception)
        {
            results.Equal("整理检查流程无意外异常", "none", exception.ToString());
        }
        return results.ToString();
    }

    private static void CheckSlotMovement(CheckReport r)
    {
        using (var f = new Fixture())
        {
            var a = f.Item<KeyItemData>("move_a", 1);
            var b = f.Item<KeyItemData>("move_b", 1);
            var c = f.Item<KeyItemData>("move_c", 1);
            f.Manager.AddItem(a, 1); f.Manager.AddItem(b, 1); f.Manager.AddItem(c, 1); // c/b/a。
            f.ResetEvents();
            r.Equal("向后插入移动成功", true, f.Manager.MoveSlot(0, 2));
            r.Equal("插入移动不是交换", "move_b,move_a,move_c", f.ItemIds());
            r.Equal("向后移动通知整段最终下标", "0,1,2", f.Indices());
            r.Equal("移动整体事件一次", 1, f.InventoryEvents);
            r.Equal("移动保持取得序号", 3L, f.Manager.GetSlotSnapshot(2).acquisitionOrder);
            f.ResetEvents();
            r.Equal("向前插入移动成功", true, f.Manager.MoveSlot(2, 0));
            r.Equal("向前恢复原顺序", "move_c,move_b,move_a", f.ItemIds());
            f.ResetEvents();
            r.Equal("同下标不是修改", false, f.Manager.MoveSlot(1, 1));
            r.Equal("负源下标拒绝", false, f.Manager.MoveSlot(-1, 0));
            r.Equal("负目标下标拒绝", false, f.Manager.MoveSlot(0, -1));
            r.Equal("源下标越界拒绝", false, f.Manager.MoveSlot(3, 0));
            r.Equal("目标下标越界拒绝", false, f.Manager.MoveSlot(0, 3));
            r.Equal("拒绝移动不发整体事件", 0, f.InventoryEvents);
            r.Equal("拒绝移动不发格事件", "", f.Indices());
            r.Equal("拒绝移动不改顺序", "move_c,move_b,move_a", f.ItemIds());
            r.Equal("移动不改a总量", 1L, f.Manager.GetItemCount(a));
        }
        using (var f = new Fixture())
        {
            var a = f.Item<KeyItemData>("locked_a", 1);
            var b = f.Item<KeyItemData>("locked_b", 1);
            var c = f.Item<KeyItemData>("ordinary_c", 1);
            f.Seed(new InventorySlot { item = a, count = 1, locked = true, acquisitionOrder = 1 },
                new InventorySlot { item = b, count = 1, locked = true, acquisitionOrder = 2 },
                new InventorySlot { item = c, count = 1, acquisitionOrder = 3 });
            r.Equal("锁定区内部可移动", true, f.Manager.MoveSlot(0, 1));
            r.Equal("锁定区内部移动结果", "locked_b,locked_a,ordinary_c", f.ItemIds());
            f.ResetEvents();
            r.Equal("锁定移向普通拒绝", false, f.Manager.MoveSlot(1, 2));
            r.Equal("普通移向锁定拒绝", false, f.Manager.MoveSlot(2, 0));
            r.Equal("跨区拒绝不通知", 0, f.InventoryEvents);
            r.Equal("跨区拒绝保持分区", true, f.ValidLockedPrefix());
        }
    }

    private static void CheckSlotLocking(CheckReport r)
    {
        using (var f = new Fixture())
        {
            var a = f.Item<KeyItemData>("lock_a", 1);
            var b = f.Item<KeyItemData>("lock_b", 1);
            var c = f.Item<KeyItemData>("lock_c", 1);
            var material = f.Item<MaterialData>("lock_material", 10);
            f.Manager.AddItem(a, 1); f.Manager.AddItem(b, 1); f.Manager.AddItem(c, 1); // c/b/a。
            f.ResetEvents();
            r.Equal("关键道具锁定成功", true, f.Manager.ToggleLockSlot(2));
            r.Equal("首个锁定置前保留其他顺序", "lock_a,lock_c,lock_b", f.ItemIds());
            r.Equal("锁定标记为true", true, f.Manager.GetSlotSnapshot(0).locked);
            r.Equal("锁定不改取得序号", 1L, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
            r.Equal("锁定通知整个影响区间", "0,1,2", f.Indices());
            r.Equal("锁定整体事件一次", 1, f.InventoryEvents);
            f.Manager.ToggleLockSlot(2); // 锁定b，接在a之后。
            r.Equal("第二个锁定置锁定区末尾", "lock_a,lock_b,lock_c", f.ItemIds());
            r.Equal("新锁定区连续", true, f.ValidLockedPrefix());
            f.ResetEvents();
            r.Equal("解锁返回成功而非标记值", true, f.Manager.ToggleLockSlot(0));
            r.Equal("解锁置普通区最前", "lock_b,lock_a,lock_c", f.ItemIds());
            r.Equal("解锁格标记false", false, f.Manager.GetSlotSnapshot(1).locked);
            r.Equal("解锁不按取得序号重排", 1L, f.Manager.GetSlotSnapshot(1).acquisitionOrder);
            r.Equal("解锁通知最终影响下标", "0,1", f.Indices());
            f.Manager.AddItem(material, 2);
            r.Equal("新物品仍在锁定区之后", "lock_b,lock_material,lock_a,lock_c", f.ItemIds());
            r.Equal("锁定道具仍能消耗", 1, f.Manager.RemoveItem(b, 1));
            r.Equal("锁定道具归零也删格", "lock_material,lock_a,lock_c", f.ItemIds());
            f.ResetEvents();
            material.itemType = ItemCategory.KeyItem; // 显示分类不改变具体C#类型资格。
            r.Equal("材料伪装分类不能锁定", false, f.Manager.ToggleLockSlot(0));
            r.Equal("锁定负下标拒绝", false, f.Manager.ToggleLockSlot(-1));
            r.Equal("锁定越界下标拒绝", false, f.Manager.ToggleLockSlot(3));
            r.Equal("拒绝锁定无整体通知", 0, f.InventoryEvents);
            r.Equal("拒绝锁定无格通知", "", f.Indices());
        }
        using (var f = new Fixture())
        {
            var key = f.Item<KeyItemData>("single_lock", 1);
            f.Manager.AddItem(key, 1); f.ResetEvents();
            r.Equal("不移位的锁定仍成功", true, f.Manager.ToggleLockSlot(0));
            r.Equal("不移位的锁定也发格通知", "0", f.Indices());
            r.Equal("不移位的锁定整体一次", 1, f.InventoryEvents);
            f.ResetEvents();
            r.Equal("全锁定单格解锁成功", true, f.Manager.ToggleLockSlot(0));
            r.Equal("全锁定单格解锁后false", false, f.Manager.GetSlotSnapshot(0).locked);
            r.Equal("单格解锁通知一次", "0", f.Indices());
            var other = f.Item<KeyItemData>("all_locked", 1);
            f.Manager.AddItem(other, 1); f.Manager.ToggleLockSlot(0);
            f.Manager.ToggleLockSlot(1); // 两格全锁定。
            r.Equal("全部锁定分区合法", true, f.ValidLockedPrefix());
            f.Manager.AddItem(key, 1);
            r.Equal("全锁定时新格仍在末尾普通区", false, f.Manager.GetSlotSnapshot(2).locked);
            r.Equal("锁定只针对格不针对itemId", true, f.Manager.GetSlotSnapshot(1).locked);
        }
    }

    private static void CheckSortingReentry(CheckReport r)
    {
        // 外层增/删/移动/锁定 × 格/整体回调，两项新增修改均不能嵌套。
        for (int outer = 0; outer < 4; outer++)
        for (int notification = 0; notification < 2; notification++)
        {
            using (var f = new Fixture())
            {
                // 临时夹具上限10、共25个形成5/10/10，扣1仍存活，确保格回调实际发生。
                var key = f.Item<KeyItemData>("sorting_reentry", 10);
                f.Manager.AddItem(key, 25); f.ResetEvents();
                bool nestedMove = true, nestedLock = true, allRejected = true;
                Action callback = () =>
                {
                    nestedMove = f.Manager.MoveSlot(0, 1);
                    nestedLock = f.Manager.ToggleLockSlot(0);
                    allRejected &= !nestedMove && !nestedLock
                        && f.Manager.AddItem(key, 1) == 0 && f.Manager.RemoveItem(key, 1) == 0;
                };
                Action<int> slotCallback = index => callback();
                if (notification == 0) f.Manager.OnSlotChanged += slotCallback;
                else f.Manager.OnInventoryChanged += callback;
                bool success = outer == 0 ? f.Manager.AddItem(key, 1) == 1
                    : outer == 1 ? f.Manager.RemoveItem(key, 1) == 1
                    : outer == 2 ? f.Manager.MoveSlot(0, 2) : f.Manager.ToggleLockSlot(2);
                string label = "四种修改保护" + outer + "/" + notification;
                r.Equal(label + "外层成功", true, success);
                r.Equal(label + "嵌套移动拒绝", false, nestedMove);
                r.Equal(label + "嵌套锁定拒绝", false, nestedLock);
                r.Equal(label + "全部嵌套修改拒绝", true, allRejected);
                r.Equal(label + "整体事件不递归", 1, f.InventoryEvents);
                f.Manager.OnSlotChanged -= slotCallback; f.Manager.OnInventoryChanged -= callback;
                r.Equal(label + "退出保护可再锁定", true, f.Manager.ToggleLockSlot(0));
            }
        }
    }

    private static void CheckRemovalBasics(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("remove_single", 10);
            f.Manager.AddItem(item, 8);
            InventorySlot before = f.Manager.GetSlotSnapshot(0);
            f.ResetEvents();
            r.Equal("单格扣3实际返回3", 3, f.Manager.RemoveItem(item, 3));
            r.Equal("单格扣后剩5", 5L, f.Manager.GetItemCount(item));
            r.Equal("部分扣除保留格", 1, f.Manager.SlotCount);
            r.Equal("部分扣除不改取得顺序", before.acquisitionOrder, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
            r.Equal("部分扣除格事件", "0", f.Indices());
            r.Equal("部分扣除整体事件一次", 1, f.InventoryEvents);
            r.Equal("旧查询副本数量仍为8", 8, before.count);
            r.Equal("扣除不改SO上限", 10, item.maxStack);
            MaterialData sameId = f.Item<MaterialData>("remove_single", 10);
            r.Equal("不同SO同编号仍能扣除", 1, f.Manager.RemoveItem(sameId, 1));
            r.Equal("同编号扣后总量", 4L, f.Manager.GetItemCount(item));
        }

        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("remove_cross", 10);
            f.Manager.AddItem(item, 12); // 当前显示2/10。
            f.ResetEvents();
            r.Equal("跨格扣5返回5", 5, f.Manager.RemoveItem(item, 5));
            r.Equal("跨格删第一格后剩1格", 1, f.Manager.SlotCount);
            r.Equal("跨格余量7", 7, f.Manager.GetSlotSnapshot(0).count);
            r.Equal("存活变化格最终下标0", "0", f.Indices());
            r.Equal("跨格整体通知一次", 1, f.InventoryEvents);
            f.ResetEvents();
            r.Equal("刚好扣完返回7", 7, f.Manager.RemoveItem(item, 7));
            r.Equal("扣完不留零格", 0, f.Manager.SlotCount);
            r.Equal("扣完总量0", 0L, f.Manager.GetItemCount(item));
            r.Equal("删除格不发失效下标", "", f.Indices());
            r.Equal("全删仍发一次整体事件", 1, f.InventoryEvents);
            f.ResetEvents();
            r.Equal("空包再扣返回0", 0, f.Manager.RemoveItem(item, 1));
            r.Equal("空包再扣无通知", 0, f.InventoryEvents);
            f.Manager.AddItem(item, 1);
            r.Equal("清空再添加序号不复用", 3L, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
        }

        using (var f = new Fixture())
        {
            KeyItemData item = f.Item<KeyItemData>("remove_keys", 1);
            f.Manager.AddItem(item, 3);
            f.ResetEvents();
            r.Equal("不足时请求5实际扣3", 3, f.Manager.RemoveItem(item, 5));
            r.Equal("连续归零格全部删掉", 0, f.Manager.SlotCount);
            r.Equal("不足扣除整体一次", 1, f.InventoryEvents);
            r.Equal("不足扣除无删除格下标", "", f.Indices());
            MaterialData huge = f.Item<MaterialData>("remove_huge", int.MaxValue);
            f.Manager.AddItem(huge, int.MaxValue);
            f.Manager.AddItem(huge, 1);
            r.Equal("大数量扣除不溢出", int.MaxValue, f.Manager.RemoveItem(huge, int.MaxValue));
            r.Equal("long总量扣后余1", 1L, f.Manager.GetItemCount(huge));
            r.Equal("大数量格仍合法", true, f.AllSlotsValid());
        }
    }

    private static void CheckRemovalValidation(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("remove_valid", 10);
            f.Manager.AddItem(item, 5);
            f.ResetEvents();
            r.Equal("扣除null拒绝", 0, f.Manager.RemoveItem(null, 1));
            r.Equal("扣除0拒绝", 0, f.Manager.RemoveItem(item, 0));
            r.Equal("扣除负数拒绝", 0, f.Manager.RemoveItem(item, -1));
            r.Equal("扣除空编号拒绝", 0, f.Manager.RemoveItem(f.Item<MaterialData>(" ", 10), 1));
            r.Equal("扣除非正上限拒绝", 0, f.Manager.RemoveItem(f.Item<MaterialData>("remove_valid", 0), 1));
            r.Equal("扣除不同上限拒绝", 0, f.Manager.RemoveItem(f.Item<MaterialData>("remove_valid", 9), 1));
            r.Equal("扣除不同类型拒绝", 0, f.Manager.RemoveItem(f.Item<KeyItemData>("remove_valid", 10), 1));
            r.Equal("扣除不存在物品返回0", 0, f.Manager.RemoveItem(f.Item<MaterialData>("missing", 10), 1));
            r.Equal("拒绝后数量不变", 5L, f.Manager.GetItemCount(item));
            r.Equal("拒绝后格数不变", 1, f.Manager.SlotCount);
            r.Equal("拒绝后无整体事件", 0, f.InventoryEvents);
            r.Equal("拒绝后无格事件", "", f.Indices());
            item.maxStack = 4; // 仅修改临时SO，验证坏定义不会被偷偷裁剪。
            r.Equal("扣除超上限坏定义拒绝", 0, f.Manager.RemoveItem(item, 1));
            r.Equal("坏定义拒绝后保留原数量", 5L, f.Manager.GetItemCount(item));
            item.maxStack = 10;
            r.Equal("拒绝后保护可复位", 1, f.Manager.RemoveItem(item, 1));
        }
    }

    private static void CheckRemovalOrderAndEvents(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("remove_order", 10);
            KeyItemData other = f.Item<KeyItemData>("other", 1);
            // 非连续同类格/锁定状态只由测试夹具准备，不新增锁定/移动API。
            f.Seed(new InventorySlot { item = item, count = 2, locked = true, acquisitionOrder = 1 },
                new InventorySlot { item = other, count = 1, acquisitionOrder = 4 },
                new InventorySlot { item = item, count = 3, acquisitionOrder = 3 },
                new InventorySlot { item = item, count = 8, acquisitionOrder = 2 });
            bool callbacksSeeFinalData = true;
            f.Manager.OnSlotChanged += index => callbacksSeeFinalData &=
                index == 1 && f.Manager.SlotCount == 2 && f.Manager.GetItemCount(item) == 7;
            f.Manager.OnInventoryChanged += () => callbacksSeeFinalData &=
                f.Manager.SlotCount == 2 && f.Manager.GetItemCount(item) == 7;
            r.Equal("非连续格扣6", 6, f.Manager.RemoveItem(item, 6));
            r.Equal("不漏删非连续归零格", 2, f.Manager.SlotCount);
            r.Equal("其他物品保持相对顺序", "other", f.Manager.GetSlotSnapshot(0).item.itemId);
            r.Equal("其他物品数量不变", 1L, f.Manager.GetItemCount(other));
            r.Equal("存活同类余7", 7, f.Manager.GetSlotSnapshot(1).count);
            r.Equal("存活格取得序号不变", 2L, f.Manager.GetSlotSnapshot(1).acquisitionOrder);
            r.Equal("变化格最终下标而非旧下标", "1", f.Indices());
            r.Equal("所有回调只见最终状态", true, callbacksSeeFinalData);
            r.Equal("非连续扣除合批一次", 1, f.InventoryEvents);
        }

        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("remove_locked", 10);
            KeyItemData other = f.Item<KeyItemData>("other", 1);
            f.Seed(new InventorySlot { item = item, count = 4, locked = true, acquisitionOrder = 2 },
                new InventorySlot { item = other, count = 1, acquisitionOrder = 1 });
            r.Equal("锁定不禁止正常消耗", 1, f.Manager.RemoveItem(item, 1));
            r.Equal("部分扣除保留锁定", true, f.Manager.GetSlotSnapshot(0).locked);
            f.ResetEvents();
            r.Equal("只删末格返回1", 1, f.Manager.RemoveItem(other, 1));
            r.Equal("删末格不发越界格事件", "", f.Indices());
            r.Equal("删末格整体通知一次", 1, f.InventoryEvents);
            r.Equal("未变化锁定格仍在", 3, f.Manager.GetSlotSnapshot(0).count);
        }
    }

    private static void CheckRemovalReentry(CheckReport r)
    {
        // 外层增/删 × 格/整体回调：每种情况下，两种嵌套修改都必须拒绝。
        for (int outer = 0; outer < 2; outer++)
        for (int notification = 0; notification < 2; notification++)
        {
            using (var f = new Fixture())
            {
                MaterialData item = f.Item<MaterialData>("remove_reentry", 10);
                f.Manager.AddItem(item, 5);
                f.ResetEvents();
                int nestedAdded = -1, nestedRemoved = -1;
                Action callback = () =>
                {
                    nestedAdded = f.Manager.AddItem(item, 1);
                    nestedRemoved = f.Manager.RemoveItem(item, 1);
                };
                Action<int> slotCallback = index => callback();
                if (notification == 0) f.Manager.OnSlotChanged += slotCallback;
                else f.Manager.OnInventoryChanged += callback;
                string label = "外层" + (outer == 0 ? "增" : "删") + (notification == 0 ? "格" : "整体") + "回调";
                int result = outer == 0 ? f.Manager.AddItem(item, 1) : f.Manager.RemoveItem(item, 1);
                r.Equal(label + "外层返回1", 1, result);
                r.Equal(label + "拒绝嵌套增", 0, nestedAdded);
                r.Equal(label + "拒绝嵌套删", 0, nestedRemoved);
                r.Equal(label + "库存无嵌套改动", outer == 0 ? 6L : 4L, f.Manager.GetItemCount(item));
                r.Equal(label + "无嵌套通知", 1, f.InventoryEvents);
                f.Manager.OnSlotChanged -= slotCallback;
                f.Manager.OnInventoryChanged -= callback;
                r.Equal(label + "退出后仍可扣除", 1, f.Manager.RemoveItem(item, 1));
            }
        }
    }

    private static void CheckMixedAddRemove(CheckReport r)
    {
        using (var f = new Fixture())
        {
            var items = new MaterialData[4];
            var expected = new long[4];
            for (int i = 0; i < items.Length; i++) items[i] = f.Item<MaterialData>("mixed_" + i, 7);
            var random = new System.Random(20261003);
            bool returnsCorrect = true, valid = true, totalsCorrect = true, indicesValid = true;
            int expectedEvents = 0;
            f.Manager.OnSlotChanged += index => indicesValid &= index >= 0 && index < f.Manager.SlotCount;
            for (int i = 0; i < 1000; i++)
            {
                int kind = random.Next(items.Length);
                int count = random.Next(1, 21);
                bool add = random.Next(2) == 0;
                int amount = add ? count : (int)Math.Min(expected[kind], count);
                int actual = add ? f.Manager.AddItem(items[kind], count) : f.Manager.RemoveItem(items[kind], count);
                returnsCorrect &= actual == amount;
                expected[kind] += add ? amount : -amount;
                if (amount > 0) expectedEvents++;
                valid &= f.AllSlotsValid() && f.DescendingOrders();
                for (int k = 0; k < items.Length; k++) totalsCorrect &= expected[k] == f.Manager.GetItemCount(items[k]);
            }
            r.Equal("1000次混合增删实际量", true, returnsCorrect);
            r.Equal("每一步所有物品总量正确", true, totalsCorrect);
            r.Equal("每一步无零负超限格且顺序保持", true, valid);
            r.Equal("混合增删所有格通知下标有效", true, indicesValid);
            r.Equal("仅实际修改发整体事件", expectedEvents, f.InventoryEvents);
        }
    }

    private static void CheckStacking(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("stone", 10);
            r.Equal("初始格数", 0, f.Manager.SlotCount);
            r.Equal("初始物品总量", 0L, f.Manager.GetItemCount(item));
            r.Equal("首次添加返回本次数量", 5, f.Manager.AddItem(item, 5));
            r.Equal("首次添加格数", 1, f.Manager.SlotCount);
            long order = f.Manager.GetSlotSnapshot(0).acquisitionOrder;
            f.ResetEvents();
            r.Equal("追加1的返回值", 1, f.Manager.AddItem(item, 1));
            r.Equal("5+1总量", 6L, f.Manager.GetItemCount(item));
            r.Equal("5+1仍在同一格", 1, f.Manager.SlotCount);
            r.Equal("堆叠不改变取得顺序", order, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
            r.Equal("一次追加整体事件", 1, f.InventoryEvents);
            r.Equal("一次追加格事件下标", "0", f.Indices());

            InventorySlot copy = f.Manager.GetSlotSnapshot(0);
            copy.count = 999;
            copy.locked = true;
            copy.acquisitionOrder = 999;
            r.Equal("查询副本不能修改真实数量", 6L, f.Manager.GetItemCount(item));
            r.Equal("查询副本不能修改真实锁定", false, f.Manager.GetSlotSnapshot(0).locked);
            r.Equal("查询副本不能修改真实顺序", order, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
            r.Equal("查询副本仍共享物品定义", true, ReferenceEquals(item, copy.item));

            MaterialData sameId = f.Item<MaterialData>("stone", 10);
            r.Equal("同编号同类型不同SO可堆叠", 2, f.Manager.AddItem(sameId, 2));
            r.Equal("同编号合计", 8L, f.Manager.GetItemCount(sameId));
            r.Equal("不因SO引用不同多开格", 1, f.Manager.SlotCount);
            r.Equal("入库不修改物品SO上限", 10, item.maxStack);
        }

        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("split", 10);
            r.Equal("25个实际入库", 25, f.Manager.AddItem(item, 25));
            r.Equal("25/10拆成3格", 3, f.Manager.SlotCount);
            r.Equal("拆格不丢数量", 25L, f.Manager.GetItemCount(item));
            r.Equal("拆格均未超上限", true, f.AllSlotsValid());
            r.Equal("拆格整体事件一次", 1, f.InventoryEvents);
            r.Equal("拆格每格事件一次", "0,1,2", f.Indices());
            r.Equal("同批新格按取得顺序倒序", true, f.DescendingOrders());
            f.ResetEvents();
            r.Equal("再次入库先用剩余空间", 5, f.Manager.AddItem(item, 5));
            r.Equal("填满后不新开格", 3, f.Manager.SlotCount);
            r.Equal("填满后总量", 30L, f.Manager.GetItemCount(item));
            r.Equal("只通知被补满的格", "0", f.Indices());
            f.ResetEvents();
            f.Manager.AddItem(item, 1);
            r.Equal("全满后才新开格", 4, f.Manager.SlotCount);
            r.Equal("新开格数量", 1, f.Manager.GetSlotSnapshot(0).count);
        }

        using (var f = new Fixture())
        {
            KeyItemData key = f.Item<KeyItemData>("key", 1);
            f.Manager.AddItem(key, 3);
            r.Equal("不堆叠钥匙3个3格", 3, f.Manager.SlotCount);
            r.Equal("不堆叠数量未丢", 3L, f.Manager.GetItemCount(key));
            r.Equal("不堆叠每格1个", true, f.AllSlotsValid());
            MaterialData huge = f.Item<MaterialData>("huge", int.MaxValue);
            r.Equal("int最大数量入库不溢出", int.MaxValue, f.Manager.AddItem(huge, int.MaxValue));
            f.Manager.AddItem(huge, 1);
            r.Equal("多格总数支持long", 2147483648L, f.Manager.GetItemCount(huge));
            r.Equal("大数量每格仍合法", true, f.AllSlotsValid());
        }
    }

    private static void CheckInvalidInput(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("valid", 10);
            f.Manager.AddItem(item, 5);
            f.ResetEvents();
            r.Equal("null物品拒绝", 0, f.Manager.AddItem(null, 1));
            r.Equal("0数量拒绝", 0, f.Manager.AddItem(item, 0));
            r.Equal("负数量拒绝", 0, f.Manager.AddItem(item, -1));
            r.Equal("空编号拒绝", 0, f.Manager.AddItem(f.Item<MaterialData>(" ", 10), 1));
            r.Equal("0上限拒绝", 0, f.Manager.AddItem(f.Item<MaterialData>("zero", 0), 1));
            r.Equal("负上限拒绝", 0, f.Manager.AddItem(f.Item<MaterialData>("negative", -1), 1));
            r.Equal("同编号不同上限拒绝", 0, f.Manager.AddItem(f.Item<MaterialData>("valid", 9), 1));
            r.Equal("同编号不同具体类型拒绝", 0, f.Manager.AddItem(f.Item<KeyItemData>("valid", 10), 1));
            r.Equal("拒绝不改变数量", 5L, f.Manager.GetItemCount(item));
            r.Equal("拒绝不增加格", 1, f.Manager.SlotCount);
            r.Equal("拒绝不发整体事件", 0, f.InventoryEvents);
            r.Equal("拒绝不发格事件", "", f.Indices());
            r.Equal("null查询为0", 0L, f.Manager.GetItemCount(null));
            r.Equal("空编号查询为0", 0L, f.Manager.GetItemCount(f.Item<MaterialData>("", 10)));
            r.Equal("负下标明确报越界", true, ThrowsRange(() => f.Manager.GetSlotSnapshot(-1)));
            r.Equal("末尾之外下标明确报越界", true, ThrowsRange(() => f.Manager.GetSlotSnapshot(1)));
            item.maxStack = 4; // 只修改本测试的临时SO，模拟运行中改坏共享定义。
            r.Equal("定义上限低于已有数量时拒绝", 0, f.Manager.AddItem(item, 1));
            r.Equal("拒绝不偷偷裁剪已有数量", 5L, f.Manager.GetItemCount(item));
        }
    }

    private static void CheckOrderingAndEvents(CheckReport r)
    {
        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("partial", 10);
            KeyItemData old = f.Item<KeyItemData>("old", 1);
            // 仅测试夹具注入尚未开放整理API才能形成的多未满格与锁定区。
            f.Seed(new InventorySlot { item = old, count = 1, locked = true, acquisitionOrder = 1 },
                new InventorySlot { item = item, count = 4, acquisitionOrder = 3 },
                new InventorySlot { item = item, count = 8, acquisitionOrder = 2 });
            bool callbacksSeeFinalData = true;
            f.Manager.OnSlotChanged += index => callbacksSeeFinalData &=
                f.Manager.GetItemCount(item) == 21 && index >= 0 && index < f.Manager.SlotCount;
            r.Equal("填多个未满格后拆新格返回9", 9, f.Manager.AddItem(item, 9));
            r.Equal("多未满格填充后总量", 21L, f.Manager.GetItemCount(item));
            r.Equal("锁定区保持首位", "old", f.Manager.GetSlotSnapshot(0).item.itemId);
            r.Equal("新格在锁定区之后", 1, f.Manager.GetSlotSnapshot(1).count);
            r.Equal("第一未满格被补满", 10, f.Manager.GetSlotSnapshot(2).count);
            r.Equal("第二未满格被补满", 10, f.Manager.GetSlotSnapshot(3).count);
            r.Equal("格事件用最终下标无重复", "1,2,3", f.Indices());
            r.Equal("多格合批整体事件一次", 1, f.InventoryEvents);
            r.Equal("所有格回调看到最终数据", true, callbacksSeeFinalData);
            r.Equal("新格取得序号继续递增", 4L, f.Manager.GetSlotSnapshot(1).acquisitionOrder);
        }

        using (var f = new Fixture())
        {
            MaterialData item = f.Item<MaterialData>("locked", 10);
            f.Seed(new InventorySlot { item = item, count = 4, locked = true, acquisitionOrder = 1 });
            f.Manager.AddItem(item, 2);
            r.Equal("锁定不是禁止同类堆叠", 6, f.Manager.GetSlotSnapshot(0).count);
            r.Equal("堆叠保持锁定", true, f.Manager.GetSlotSnapshot(0).locked);
            r.Equal("锁定堆叠保持顺序", 1L, f.Manager.GetSlotSnapshot(0).acquisitionOrder);
        }

        using (var f = new Fixture())
        {
            KeyItemData first = f.Item<KeyItemData>("first", 1);
            KeyItemData second = f.Item<KeyItemData>("second", 1);
            f.Manager.AddItem(first, 1);
            f.Manager.AddItem(second, 1);
            r.Equal("后来取得的新物品排前", "second", f.Manager.GetSlotSnapshot(0).item.itemId);
            r.Equal("旧物品未丢失", 1L, f.Manager.GetItemCount(first));
            f.ResetEvents();
            int nestedResult = -1;
            f.Manager.OnInventoryChanged += () => nestedResult = f.Manager.AddItem(first, 1);
            r.Equal("外层入库成功", 1, f.Manager.AddItem(second, 1));
            r.Equal("通知期间重入被拒绝", 0, nestedResult);
            r.Equal("重入不额外增加数量", 1L, f.Manager.GetItemCount(first));
            r.Equal("重入不额外发整体事件", 1, f.InventoryEvents);
        }

        using (var f = new Fixture())
        {
            KeyItemData item = f.Item<KeyItemData>("overflow", 1);
            f.Seed(new InventorySlot { item = item, count = 1, acquisitionOrder = long.MaxValue });
            r.Equal("取得序号溢出前拒绝新格", 0, f.Manager.AddItem(item, 1));
            r.Equal("序号拒绝不修改存量", 1L, f.Manager.GetItemCount(item));
            r.Equal("序号拒绝不发整体事件", 0, f.InventoryEvents);
        }
    }

    private static void CheckCapacityAndIsolation(CheckReport r)
    {
        using (var f = new Fixture())
        {
            for (int i = 0; i < 35; i++) f.Manager.AddItem(f.Item<KeyItemData>("kind_" + i, 1), 1);
            r.Equal("超过30种仍可入库", 35, f.Manager.SlotCount);
            r.Equal("35次入库35次整体事件", 35, f.InventoryEvents);
            r.Equal("35种每格数据合法", true, f.AllSlotsValid());
            r.Equal("35种按最新取得排列", true, f.DescendingOrders());
        }

        using (var f = new Fixture())
        {
            var items = new MaterialData[4];
            var expected = new long[4];
            for (int i = 0; i < items.Length; i++) items[i] = f.Item<MaterialData>("random_" + i, 7);
            var random = new System.Random(20261002);
            bool returnsCorrect = true;
            for (int i = 0; i < 100; i++)
            {
                int kind = random.Next(items.Length);
                int count = random.Next(1, 21);
                expected[kind] += count;
                returnsCorrect &= f.Manager.AddItem(items[kind], count) == count;
            }
            r.Equal("100次混合添加返回值", true, returnsCorrect);
            for (int i = 0; i < items.Length; i++)
                r.Equal("混合添加第" + i + "种总量", expected[i], f.Manager.GetItemCount(items[i]));
            r.Equal("混合添加所有格数量合法", true, f.AllSlotsValid());
            r.Equal("100次添加整体事件次数", 100, f.InventoryEvents);
            r.Equal("混合添加新旧顺序保持", true, f.DescendingOrders());
        }

        using (var first = new Fixture())
        using (var second = new Fixture())
        {
            MaterialData shared = first.Item<MaterialData>("shared", 10);
            first.Manager.AddItem(shared, 5);
            second.Manager.AddItem(shared, 2);
            r.Equal("共享SO但第一个背包数量独立", 5L, first.Manager.GetItemCount(shared));
            r.Equal("共享SO但第二个背包数量独立", 2L, second.Manager.GetItemCount(shared));
        }
    }

    private static bool ThrowsRange(Action action)
    {
        try { action(); }
        catch (ArgumentOutOfRangeException) { return true; }
        return false;
    }

    // 测试专用：所有资源归本夹具所有，不读取或写入用户的真实背包。
    private sealed class Fixture : IDisposable
    {
        private readonly GameObject _object;
        private readonly List<ItemData> _items = new List<ItemData>();
        private readonly List<int> _changed = new List<int>();
        public readonly InventoryManager Manager;
        public int InventoryEvents;

        public Fixture()
        {
            _object = new GameObject("S1c_Check_Temporary");
            _object.hideFlags = HideFlags.HideAndDontSave;
            _object.SetActive(false);
            Manager = _object.AddComponent<InventoryManager>();
            Manager.OnInventoryChanged += () => InventoryEvents++;
            Manager.OnSlotChanged += index => _changed.Add(index);
        }

        public T Item<T>(string id, int maxStack) where T : ItemData
        {
            T item = ScriptableObject.CreateInstance<T>();
            _items.Add(item);
            item.hideFlags = HideFlags.HideAndDontSave;
            item.name = "S1c_Check_" + id;
            item.itemId = id;
            item.maxStack = maxStack;
            return item;
        }

        public void ResetEvents() { InventoryEvents = 0; _changed.Clear(); }
        public string Indices() { return string.Join(",", _changed); }

        public string ItemIds()
        {
            var ids = new List<string>();
            for (int i = 0; i < Manager.SlotCount; i++) ids.Add(Manager.GetSlotSnapshot(i).item.itemId);
            return string.Join(",", ids);
        }

        public bool ValidLockedPrefix()
        {
            bool ordinarySeen = false;
            for (int i = 0; i < Manager.SlotCount; i++)
            {
                bool locked = Manager.GetSlotSnapshot(i).locked;
                if (ordinarySeen && locked) return false;
                if (!locked) ordinarySeen = true;
            }
            return true;
        }

        public bool AllSlotsValid()
        {
            for (int i = 0; i < Manager.SlotCount; i++)
            {
                InventorySlot slot = Manager.GetSlotSnapshot(i);
                if (slot.item == null || slot.count <= 0 || slot.count > slot.item.maxStack) return false;
            }
            return true;
        }

        public bool DescendingOrders()
        {
            for (int i = 1; i < Manager.SlotCount; i++)
                if (Manager.GetSlotSnapshot(i - 1).acquisitionOrder <= Manager.GetSlotSnapshot(i).acquisitionOrder)
                    return false;
            return true;
        }

        public void Seed(params InventorySlot[] slots)
        {
            // 反射只用于构造边界夹具，不给正式管理器增加SetSlot/任意修改存量接口。
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var list = (List<InventorySlot>)typeof(InventoryManager).GetField("_slots", flags).GetValue(Manager);
            list.AddRange(slots);
            long lastOrder = 0;
            foreach (InventorySlot slot in slots) lastOrder = Math.Max(lastOrder, slot.acquisitionOrder);
            typeof(InventoryManager).GetField("_lastAcquisitionOrder", flags).SetValue(Manager, lastOrder);
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(_object);
            foreach (ItemData item in _items) UnityEngine.Object.DestroyImmediate(item);
        }
    }

    private sealed class CheckReport
    {
        private readonly string _stage;
        private readonly StringBuilder _details = new StringBuilder();
        private int _passed;
        private int _failed;

        public CheckReport(string stage = "S1c") { _stage = stage; }

        public void Equal<T>(string name, T expected, T actual)
        {
            bool pass = EqualityComparer<T>.Default.Equals(expected, actual);
            if (pass) _passed++; else _failed++;
            _details.AppendLine((pass ? "PASS " : "FAIL ") + name
                + "；期望=" + expected + "；实际=" + actual);
        }

        public override string ToString()
        {
            return _stage + "数据检查：通过=" + _passed + "，失败=" + _failed
                + "\n只验证数据，不代表拾取/UI/装备/使用验收完成。\n" + _details;
        }
    }
}
