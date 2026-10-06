using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>背包面板显示真实库存，启用时监听整体变化并自动刷新；停用时取消监听。不读取游戏按键，不修改库存。</summary>
public class InventoryPanelUI : MonoBehaviour
{
    /// <summary>面板把生成的物品格子放在Scroll View的Content下面；Content上的布局组件排列格子。</summary>
    [Header("物品列表（在Unity中手动绑定）")]
    public RectTransform contentRoot;
    /// <summary>面板复制这个格子预制体，不使用场景中带测试预览组件的格子实例。</summary>
    public InventorySlotUI slotPrefab;
    /// <summary>面板在每次刷新列表时停止旧滚动，把列表位置恢复到顶部，包括打开和库存自动更新。</summary>
    public ScrollRect scrollRect;
    /// <summary>库存没有物品时显示这个提示物体；这个引用可以不配置，提示物体不要放在Content下面。</summary>
    public GameObject emptyState;

    /// <summary>面板读取当前玩家的背包管理器；背包管理器在打开面板前传入自己，不需要在Inspector重复绑定玩家。</summary>
    private InventoryManager _inventory;
    /// <summary>面板只记录自己生成的格子，清理列表时不删除Content下面用户放置的其他物体。</summary>
    private readonly List<InventorySlotUI> _generatedSlots = new List<InventorySlotUI>();

    /// <summary>绑定面板要显示的库存；取消旧库存监听，面板启用时监听并显示新库存，不改变面板显示状态。</summary>
    public void Bind(InventoryManager inventory)
    {
        // 面板先取消旧库存的监听，避免换绑后仍被原来的背包通知。
        if (_inventory != null) _inventory.OnInventoryChanged -= HandleInventoryChanged;
        _inventory = inventory;

        // 面板已经启用：面板立即显示新库存；面板隐藏时，等下次启用再读取。
        if (isActiveAndEnabled)
        {
            SubscribeInventory();
            RefreshInventory();
        }
    }

    /// <summary>面板启用后监听整体库存变化，并显示已绑定库存的最新内容。</summary>
    private void OnEnable()
    {
        // 面板重新启用时，先监听库存，再读取最新数据，包括隐藏期间发生的修改。
        SubscribeInventory();
        if (_inventory != null) RefreshInventory();
    }

    /// <summary>面板或组件停用后取消库存监听，并清理自己生成的格子。</summary>
    private void OnDisable()
    {
        // 面板或组件停用时取消监听，隐藏期间不生成格子；销毁已启用的面板也会经过这里。
        if (_inventory != null) _inventory.OnInventoryChanged -= HandleInventoryChanged;
        ClearGeneratedSlots();
    }

    /// <summary>
    /// 面板通过InventoryManager，把HandleInventoryChanged登记到InventoryStorage的库存变化事件中。
    /// 本方法只登记监听，不立即刷新列表；之后库存发生变化时，InventoryStorage才调用HandleInventoryChanged，由它刷新列表。
    /// 面板登记前先取消同一个监听，避免重复调用本方法时重复登记。
    /// </summary>
    private void SubscribeInventory()
    {
        if (_inventory == null) return;

        // 面板通过InventoryManager，把HandleInventoryChanged的取消监听和登记监听交给InventoryStorage。
        // InventoryStorage先移除这个监听方法，再登记一次，避免重复绑定或启用面板时重复登记。
        _inventory.OnInventoryChanged -= HandleInventoryChanged;
        _inventory.OnInventoryChanged += HandleInventoryChanged;
    }

    /// <summary>库存整体变化后，仍启用的面板重新读取数据并重建列表。</summary>
    private void HandleInventoryChanged()
    {
        // 库存可能已经缓存本轮回调，但面板刚被其他回调关闭；面板停用后不再刷新。
        if (!isActiveAndEnabled) return;
        RefreshInventory();
    }

    /// <summary>背包管理器控制面板根物体的显示状态；脚本挂在InventoryPanel上。</summary>
    public void SetVisible(bool visible)
    {
        // 面板记住切换前是否启用；首次激活后的刷新由OnEnable完成，避免同一次打开生成两遍列表。
        bool wasActive = isActiveAndEnabled;
        // 面板脚本不在Awake里自动隐藏，避免首次打开激活物体时，又把自己关闭。
        gameObject.SetActive(visible);
        // 面板原本已启用，或当前组件无法触发OnEnable：面板在这里执行一次显式刷新。
        if (visible && (wasActive || !isActiveAndEnabled)) RefreshInventory();
        else if (!visible) ClearGeneratedSlots();
    }

    /// <summary>
    /// 重新读取真实库存并生成只读列表；面板启用、换绑库存或收到整体变化通知时调用。
    /// 每次调用都会先清空旧格子，再根据当前库存快照重建 UI。
    /// 该方法只读取库存数据，不会修改任何真实库存内容。
    /// </summary>
    public void RefreshInventory()
    {
        // 面板先清掉自己生成的旧格子，避免重复打开或手动刷新时叠加两份列表。
        ClearGeneratedSlots();

        // 默认隐藏空库存提示，等生成完格子后再根据实际数量决定是否显示。
        if (emptyState != null) emptyState.SetActive(false);

        // 列表还没有配置完整：面板跳过生成，但不阻止已有的背包开合与暂停恢复。
        // 同时输出警告，方便在 Inspector 中检查引用是否遗漏。
        if (_inventory == null || contentRoot == null || slotPrefab == null)
        {
            Debug.LogWarning("背包列表未生成：请确认库存绑定、Content Root和Slot Prefab引用。", this);
            return;
        }

        // 获取当前库存的格子总数，用于遍历生成对应数量的 UI 格子。
        int slotCount = _inventory.SlotCount;

        for (int index = 0; index < slotCount; index++)
        {
            // 面板读取格子副本，再复制预制体；画面不保存或修改另一份真实库存。
            // GetSlotSnapshot 返回的是数据快照，避免 UI 直接持有库存内部对象。
            InventorySlot snapshot = _inventory.GetSlotSnapshot(index);

            // 在 contentRoot 下实例化格子预制体，worldPositionStays 为 false 以适配 UI 布局。
            InventorySlotUI view = Instantiate(slotPrefab, contentRoot, false);

            // 记录生成的格子，便于后续清空或刷新时统一管理。
            _generatedSlots.Add(view);

            // 将快照中的物品和数量渲染到格子上；index 可传入用于显示序号或调试。
            view.Render(index, snapshot.item, snapshot.count);

            // 确保生成的格子处于激活状态（预制体可能默认未激活）。
            view.gameObject.SetActive(true);
        }

        // 空库存没有占位格子，只显示可选的空库存提示。
        // 如果库存格子数为 0，则显示 emptyState；否则隐藏。
        if (emptyState != null) emptyState.SetActive(slotCount == 0);

        // 将滚动视图重置到顶部，避免刷新后停留在上次的滚动位置。
        ResetScrollPosition();
    }

    private void ClearGeneratedSlots()
    {
        foreach (InventorySlotUI view in _generatedSlots)
        {
            if (view == null) continue;
            // Unity会在当前帧结束时销毁物体；面板先隐藏旧格子，让布局组件立即忽略它们。
            view.gameObject.SetActive(false);
            Destroy(view.gameObject);
        }
        _generatedSlots.Clear();
    }

    /// <summary>
    /// 将滚动视图重置到左上角（纵向顶部、横向左侧），并取消当前的滚动惯性。
    /// 通常在刷新背包列表后调用，确保玩家每次都从第一格开始浏览。
    /// 该方法使用立即执行的 API，不依赖帧更新，因此游戏暂停时也能正常工作。
    /// </summary>
    private void ResetScrollPosition()
    {
        // 强制 Canvas 立即处理所有待处理的布局和图形更新，而不是等到本帧末尾。
        Canvas.ForceUpdateCanvases();

        // 强制 contentRoot 上的布局组件立刻重新计算并排列子物体。
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRoot);

        // 如果 ScrollRect 没有在 Inspector 中赋值，直接返回，避免空引用异常。
        if (scrollRect == null) return;

        // 面板取消上次滚动的惯性，并把纵向列表放回顶部、横向位置放回左侧。

        // 立即停止滚动，取消当前的速度和惯性。
        // 这样用户如果正在快速滑动列表，刷新时不会继续滑下去。
        scrollRect.StopMovement();

        // 纵向归一化位置：0 表示底部，1 表示顶部。
        // 设为 1 即回到列表顶部。
        scrollRect.verticalNormalizedPosition = 1;

        // 横向归一化位置：0 表示左侧，1 表示右侧。
        // 设为 0 即回到最左边。
        scrollRect.horizontalNormalizedPosition = 0;
    }
}
