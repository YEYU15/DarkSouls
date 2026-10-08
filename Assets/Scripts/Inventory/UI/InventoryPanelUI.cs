using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>背包面板显示库存和当前装备；装备和消耗品共用拖拽预览，装备位置和快捷位置各自接收放下请求。</summary>
public class InventoryPanelUI : MonoBehaviour
{
    /// <summary>面板把生成的物品格子放在Scroll View的Content下面；Content上的布局组件排列格子。</summary>
    [Header("物品列表（在Unity中手动绑定）")]
    public RectTransform contentRoot;
    /// <summary>面板复制这个格子预制体，不使用场景中带测试预览组件的格子实例。</summary>
    public InventorySlotUI slotPrefab;
    /// <summary>面板在刷新列表时停止滚动并回到顶部；它的viewport也是拖回装备时允许卸下的库存区域。</summary>
    public ScrollRect scrollRect;
    /// <summary>库存没有物品时显示这个提示物体；这个引用可以不配置，提示物体不要放在Content下面。</summary>
    public GameObject emptyState;

    /// <summary>面板显示这些固定装备位置；每个视图用自己的slotId查询装备，不把装备格放进库存滚动列表。</summary>
    [Header("装备显示（在Unity中绑定七个位置）")]
    public EquipmentSlotUI[] equipmentSlots = new EquipmentSlotUI[0];

    /// <summary>显示装备部位不匹配、换装或卸下失败的提示；提示不参与鼠标射线检测，不挡住装备位置。</summary>
    [Header("装备操作提示")]
    public TMP_Text equipmentFeedback;

    /// <summary>面板读取当前玩家的背包管理器；背包管理器在打开面板前传入自己，不需要在Inspector重复绑定玩家。</summary>
    private InventoryManager _inventory;
    /// <summary>面板只记录自己生成的格子，清理列表时不删除Content下面用户放置的其他物体。</summary>
    private readonly List<InventorySlotUI> _generatedSlots = new List<InventorySlotUI>();

    /// <summary>跟随鼠标的格子副本，只显示物品内容，不接收鼠标射线，不代表另一份库存。</summary>
    private InventorySlotUI _dragPreview;
    /// <summary>拖拽预览所在根Canvas的矩形，用于把鼠标屏幕位置转换为预览的世界位置。</summary>
    private RectTransform _dragCanvas;

    /// <summary>绑定面板要显示的背包；取消旧库存和装备监听，面板启用时监听并显示新数据，不改变面板显示状态。</summary>
    public void Bind(InventoryManager inventory)
    {
        ShowEquipmentFeedback(string.Empty);
        // 面板先取消旧库存和装备的监听，避免换绑后仍被原来的背包通知。
        if (_inventory != null)
        {
            _inventory.OnInventoryChanged -= HandleInventoryChanged;
            _inventory.OnEquipmentChanged -= HandleEquipmentChanged;
        }
        _inventory = inventory;

        // 面板已经启用：面板立即显示新库存；面板隐藏时，等下次启用再读取。
        if (isActiveAndEnabled)
        {
            SubscribeChanges();
            RefreshInventory();
            RefreshEquipment();
        }
    }

    /// <summary>面板启用后监听库存和装备变化，并显示最新内容，包括隐藏期间发生的修改。</summary>
    private void OnEnable()
    {
        // 面板重新启用时，先监听变化，再读取最新库存和装备。
        SubscribeChanges();
        if (_inventory != null) RefreshInventory();
        RefreshEquipment();
    }

    /// <summary>面板或组件停用后取消库存和装备监听，并清理自己生成的库存格子。</summary>
    private void OnDisable()
    {
        // 面板或组件停用时取消监听，隐藏期间不生成格子；销毁已启用的面板也会经过这里。
        if (_inventory != null)
        {
            _inventory.OnInventoryChanged -= HandleInventoryChanged;
            _inventory.OnEquipmentChanged -= HandleEquipmentChanged;
        }
        ClearGeneratedSlots();
    }

    /// <summary>
    /// 面板通过InventoryManager登记库存和装备变化的监听，不立即刷新画面。
    /// 库存变化刷新物品列表，装备变化刷新七个固定位置；不订阅负责人物模型通知的武器事件。
    /// </summary>
    private void SubscribeChanges()
    {
        if (_inventory == null) return;

        _inventory.OnInventoryChanged += HandleInventoryChanged;
        _inventory.OnEquipmentChanged += HandleEquipmentChanged;
    }

    /// <summary>库存整体变化后，面板重新读取数据并重建列表。</summary>
    private void HandleInventoryChanged()
    {
        RefreshInventory();
    }

    /// <summary>装备提交完成后，面板刷新装备区域。</summary>
    private void HandleEquipmentChanged(EquipSlotType slot, EquipmentData previous, EquipmentData next)
    {
        RefreshEquipment();
    }

    /// <summary>逐个查询固定位置的当前装备，复用物品格显示图标和名称；空位置清掉旧显示，不重建库存列表。</summary>
    public void RefreshEquipment()
    {
        if (equipmentSlots == null) return;
        foreach (EquipmentSlotUI view in equipmentSlots)
        {
            if (view == null) continue;
            EquipmentData item = _inventory != null ? _inventory.GetEquipped(view.slotId) : null;
            // 装备每个位置只有一件，格子视图只负责显示。
            view.Render(item, 1);
        }
    }

    /// <summary>背包管理器控制面板根物体的显示状态；脚本挂在InventoryPanel上。</summary>
    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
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

            // 格子视图显示物品和数量；拖拽组件单独保存来源下标。
            view.Render(snapshot.item, snapshot.count);

            // 装备可以拖到装备位置，消耗品可以拖到快捷位置；其余物品继续把拖动交给滚动列表。
            if (snapshot.item is EquipmentData || snapshot.item is ConsumableData)
                view.gameObject.AddComponent<InventoryItemDragUI>().Bind(this, index, snapshot.item);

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
        CancelItemDrag();
        foreach (InventorySlotUI view in _generatedSlots)
        {
            if (view == null) continue;
            // Unity会在当前帧结束时销毁物体；面板先隐藏旧格子，让布局组件立即忽略它们。
            view.gameObject.SetActive(false);
            Destroy(view.gameObject);
        }
        _generatedSlots.Clear();
    }

    /// <summary>面板查询玩家拖起的已装备物品；空位置不显示预览，有装备时复用BeginItemDrag。</summary>
    public void BeginEquippedDrag(EquipmentSlotUI source, PointerEventData eventData)
    {
        EquipmentData item = _inventory.GetEquipped(source.slotId);
        if (item == null) return;
        BeginItemDrag(source, item, eventData);
    }

    /// <summary>面板在玩家松开左键时检查鼠标是否落在库存可见区域；落在区域内才卸下装备，随后清理预览。</summary>
    public void EndEquippedDrag(EquipSlotType slot, PointerEventData eventData)
    {
        if (_dragPreview != null && RectTransformUtility.RectangleContainsScreenPoint(
            scrollRect.viewport, eventData.position, eventData.pressEventCamera))
            UnequipEquipment(slot);
        CancelItemDrag();
    }

    /// <summary>面板复制传入的格子并显示物品预览；库存装备、消耗品和已装备物品共用这个方法。</summary>
    public void BeginItemDrag(InventorySlotUI view, ItemData item, PointerEventData eventData)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;

        _dragCanvas = (RectTransform)canvas.rootCanvas.transform;
        _dragPreview = Instantiate(view, _dragCanvas, false);
        _dragPreview.name = "ItemDragPreview";
        _dragPreview.Render(item, 1);
        _dragPreview.enabled = false;
        // 给拖拽预览添加 CanvasGroup，用于统一控制整个预览的透明度、射线拦截和交互性，CanvasGroup 可以影响所有子物体。
        CanvasGroup group = _dragPreview.gameObject.AddComponent<CanvasGroup>();
        // 0.65 表示半透明，让玩家知道这是拖拽中的“影子”，不是实际格子。
        group.alpha = 0.65f;
        // 让鼠标事件直接穿透这个预览，不挡住下面的装备槽，这样目标槽才能收到 OnDrop。
        group.blocksRaycasts = false;
        // 预览里的按钮等也全部禁用，不会响应点击或拖拽。
        group.interactable = false;
        ShowEquipmentFeedback(string.Empty);
        UpdateItemDrag(eventData);
    }

    /// <summary>InventoryPanelUI使用Unity传入的鼠标位置移动物品预览；游戏暂停时预览仍能跟随鼠标。</summary>
    public void UpdateItemDrag(PointerEventData eventData)
    {
        if (_dragPreview == null) return;
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(_dragCanvas, eventData.position,
            eventData.pressEventCamera, out Vector3 position))
            _dragPreview.transform.position = position;
    }

    /// <summary>玩家放下装备后，InventoryPanelUI检查目标部位并调用TryEquip，把格子保存的库存下标和装备定义交给原换装流程。</summary>
    public void OnItemDroppedToEquip(InventoryItemDragUI source, EquipSlotType target)
    {
        int index = source.SourceIndex;
        EquipmentData item = source.Item as EquipmentData;
        if (item == null || !item.CanEquipIn(target))
        {
            ShowEquipmentFeedback("这件装备不能放入该装备位置。");
            return;
        }
        bool equipped = _inventory.TryEquip(index, target, item);
        ShowEquipmentFeedback(equipped ? string.Empty : "暂时无法装备，请检查角色状态或装备资源。");
    }

    /// <summary>右键点击或拖回库存后，面板调用TryUnequip卸下装备；空位置不操作，失败时显示提示。</summary>
    public void UnequipEquipment(EquipSlotType slot)
    {
        if (_inventory.GetEquipped(slot) == null) return;
        bool unequipped = _inventory.TryUnequip(slot);
        ShowEquipmentFeedback(unequipped ? string.Empty : "暂时无法卸下装备。");
    }

    /// <summary>InventoryPanelUI取消玩家当前正在进行的物品拖拽，并隐藏、销毁跟随鼠标的预览格子。</summary>
    public void CancelItemDrag()
    {
        _dragCanvas = null;
        if (_dragPreview == null) return;
        _dragPreview.gameObject.SetActive(false);
        Destroy(_dragPreview.gameObject);
        _dragPreview = null;
    }

    /// <summary>更新当前面板的装备操作提示，不改变库存、装备或面板显示状态。</summary>
    private void ShowEquipmentFeedback(string message)
    {
        if (equipmentFeedback != null) equipmentFeedback.text = message;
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
