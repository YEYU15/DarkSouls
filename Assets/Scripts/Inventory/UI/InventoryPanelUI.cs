using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>背包面板显示库存和当前装备；拖拽请求排序、换装或绑定，右键库存格打开锁定与丢弃菜单，确认后才执行丢弃。</summary>
public class InventoryPanelUI : MonoBehaviour
{
    /// <summary>面板把生成的物品格子放在Scroll View的Content下面；Content上的布局组件排列格子。</summary>
    [Header("物品列表（在Unity中手动绑定）")]
    public RectTransform contentRoot;
    /// <summary>面板复制这个格子预制体，不使用场景中带测试预览组件的格子实例。</summary>
    public InventorySlotUI slotPrefab;
    /// <summary>面板在刷新列表时停止滚动并回到顶部；它的viewport也是拖回装备时允许卸下的库存区域。</summary>
    public ScrollRect scrollRect;
    /// <summary>当前分类没有物品时显示这个提示物体；这个引用可以不配置，提示物体不要放在Content下面。</summary>
    public GameObject emptyState;

    /// <summary>六个筛选按钮依次为全部、消耗品、装备、关键道具、材料、其他；当前选择显示金色，所有按钮都可以点击。</summary>
    [Header("物品分类（全部在前，其余按枚举值排列）")]
    public Button[] categoryButtons = new Button[0];

    /// <summary>当前筛选值；-1显示全部物品，0到4对应ItemCategory枚举值；首次显示全部，关闭背包后保留最后选择。</summary>
    private int _selectedCategory = -1;

    /// <summary>面板显示这些固定装备位置；每个视图用自己的slotId查询装备，不把装备格放进库存滚动列表。</summary>
    [Header("装备显示（在Unity中绑定七个位置）")]
    public EquipmentSlotUI[] equipmentSlots = new EquipmentSlotUI[0];

    /// <summary>显示装备部位不匹配、换装或卸下失败的提示；提示不参与鼠标射线检测，不挡住装备位置。</summary>
    [Header("装备操作提示")]
    public TMP_Text equipmentFeedback;

    /// <summary>背包内显示装备总重量、上限、百分比和档位；打开背包或装备变化后刷新，可不配置。</summary>
    [Header("装备负重显示")]
    public TMP_Text equipLoadText;

    /// <summary>库存格、装备格和快捷绑定格共用的物品说明框；场景在Canvas下配置。</summary>
    [Header("物品悬浮说明")]
    public TooltipUI tooltip;

    /// <summary>库存操作菜单和丢弃确认窗共用的全屏遮罩；打开时拦住下层库存、装备及快捷格的鼠标操作。</summary>
    [Header("库存操作菜单与丢弃确认")]
    public GameObject itemActionsOverlay;
    /// <summary>右键库存格后显示的操作菜单，包含锁定、丢弃和取消按钮。</summary>
    public GameObject itemMenu;
    /// <summary>操作菜单显示当前选择的物品名称。</summary>
    public TMP_Text itemMenuTitle;
    /// <summary>所有库存物品都显示这个按钮；点击后切换所选格子的锁定状态。</summary>
    public Button lockItemButton;
    /// <summary>根据当前格是否锁定，显示锁定置顶或解锁。</summary>
    public TMP_Text lockItemButtonText;
    /// <summary>打开丢弃确认窗的按钮；关键道具的按钮不可点击。</summary>
    public Button dropItemButton;
    /// <summary>丢弃确认窗；玩家可以选择一个或本格全部，确认后才生成地面掉落物并扣除库存。</summary>
    public GameObject dropDialog;
    /// <summary>确认窗显示物品名称、所选数量及掉落后可以拾回的说明。</summary>
    public TMP_Text dropDialogText;
    /// <summary>选择丢弃一个物品的按钮；当前数量选择通过背景颜色显示。</summary>
    public Button dropOneButton;
    /// <summary>选择丢弃本格全部数量的按钮，不包含其他同种物品格。</summary>
    public Button dropAllButton;
    /// <summary>右键打开操作菜单时记录的真实库存下标；遮罩打开期间玩家不能调整下层库存。</summary>
    private int _actionSlotIndex;
    /// <summary>操作菜单打开时读取的格子副本，用于显示名称、锁定状态和本格数量，不直接修改真实库存。</summary>
    private InventorySlot _actionSlot;
    /// <summary>玩家在确认窗选择的丢弃数量，默认为一个。</summary>
    private int _dropCount;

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
        CloseItemActions();
        tooltip?.Hide();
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
        RefreshEquipLoad();
        if (equipmentSlots == null) return;
        foreach (EquipmentSlotUI view in equipmentSlots)
        {
            if (view == null) continue;
            view.BindTooltip(tooltip);
            EquipmentData item = _inventory != null ? _inventory.GetEquipped(view.slotId) : null;
            // 装备每个位置只有一件，格子视图只负责显示。
            view.Render(item, 1);
        }
    }

    /// <summary>从当前背包读取负重数据并显示；不另存重量，也不把库存物品算进装备重量。</summary>
    private void RefreshEquipLoad()
    {
        if (_inventory == null || equipLoadText == null) return;
        string level = _inventory.LoadLevel switch
        {
            EquipLoadLevel.Light => "轻负重",
            EquipLoadLevel.Medium => "中负重",
            EquipLoadLevel.Heavy => "重负重",
            _ => "超重"
        };
        equipLoadText.text = $"装备负重：{_inventory.EquipWeight:0.##} / {_inventory.equipLoadMax:0.##}" +
            $"（{_inventory.EquipLoadRatio * 100:0.0}%，{level}）";
    }

    /// <summary>背包管理器控制面板根物体的显示状态；脚本挂在InventoryPanel上。</summary>
    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    /// <summary>
    /// 这个方法配置在分类按钮的Inspector → Button → On Click()中，不由其他C#方法直接调用。
    /// 玩家点击按钮后，Unity传入配置的整数：全部为-1、装备为1、消耗品为0，其余对应ItemCategory枚举值。
    /// 玩家再次点击当前分类时，面板取消筛选并显示全部；点击其他分类时，面板改为显示该分类。
    /// 面板保存选择后调用RefreshInventory重新显示物品。
    /// </summary>
    public void SelectCategory(int category)
    {
        _selectedCategory = _selectedCategory == category ? -1 : category;
        RefreshInventory();
    }

    /// <summary>
    /// 重新读取真实库存并生成只读列表；面板启用、换绑库存或收到整体变化通知时调用。
    /// 每次调用都会先清空旧格子，再根据当前库存快照生成所选分类的格子。
    /// 该方法只读取库存数据，不会修改任何真实库存内容。
    /// </summary>
    public void RefreshInventory()
    {
        // 面板先清掉自己生成的旧格子，避免重复打开或手动刷新时叠加两份列表。
        ClearGeneratedSlots();

        // 数组第0个是全部按钮，后面的按钮对应枚举0到4；只改变背景颜色，当前分类仍可再次点击。
        for (int index = 0; index < categoryButtons.Length; index++)
            categoryButtons[index].image.color = index - 1 == _selectedCategory
                ? new Color(0.5f, 0.39f, 0.2f) : new Color(0.16f, 0.19f, 0.25f);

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
            if (_selectedCategory >= 0 && (int)snapshot.item.itemType != _selectedCategory) continue;

            // 在 contentRoot 下实例化格子预制体，worldPositionStays 为 false 以适配 UI 布局。
            InventorySlotUI view = Instantiate(slotPrefab, contentRoot, false);
            view.BindTooltip(tooltip);

            // 记录生成的格子，便于后续清空或刷新时统一管理。
            _generatedSlots.Add(view);

            // 格子视图显示物品和数量；拖拽组件保存真实库存下标，不使用筛选后的显示顺序。
            view.Render(snapshot.item, snapshot.count);
            if (snapshot.locked && view.itemNameText != null)
                view.itemNameText.text = "[锁定] " + snapshot.item.itemName;

            // 所有库存格都可以拖拽排序；装备位置和快捷位置仍由各自入口检查物品类型。
            view.gameObject.AddComponent<InventoryItemDragUI>().Bind(this, index, snapshot.item);

            // 确保生成的格子处于激活状态（预制体可能默认未激活）。
            view.gameObject.SetActive(true);
        }

        // 其他分类可能仍有库存；只根据当前分类实际生成的格子决定是否显示空提示。
        if (emptyState != null) emptyState.SetActive(_generatedSlots.Count == 0);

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

    /// <summary>
    /// 玩家右键点击库存格时，InventoryItemDragUI.OnPointerClick调用本方法，传入该格在真实库存中的下标。
    /// 面板保存所选下标和格子副本，显示物品名称和锁定按钮；关键道具的丢弃按钮不能点击。
    /// 最后打开操作菜单和背景遮罩；此时只显示菜单，没有执行锁定或丢弃。
    /// </summary>
    public void OpenItemMenu(int slotIndex)
    {
        // 保存真实库存下标，玩家之后点击锁定或确认丢弃时，面板用这个下标指定要操作的库存格。
        _actionSlotIndex = slotIndex;
        // 读取格子副本，用其中的物品、数量和锁定状态填写窗口内容；副本不是实际库存格。
        _actionSlot = _inventory.GetSlotSnapshot(slotIndex);
        // 隐藏鼠标悬停时显示的物品详情，避免物品详情与操作菜单同时显示。
        tooltip?.Hide();
        itemMenuTitle.text = _actionSlot.item.itemName;

        // 所有库存物品都可以锁定置顶，打开菜单时始终显示锁定按钮。
        lockItemButton.gameObject.SetActive(true);
        // 当前格已经锁定时，按钮提示“解锁”；当前格没有锁定时，按钮提示“锁定置顶”。
        lockItemButtonText.text = _actionSlot.locked ? "解锁" : "锁定置顶";
        // 关键道具不能丢弃，因此丢弃按钮显示为灰色且不能点击；其他物品的丢弃按钮可以点击。
        dropItemButton.interactable = !(_actionSlot.item is KeyItemData);

        // 先设置两个窗口的显示状态：显示操作菜单，隐藏丢弃确认窗。
        itemMenu.SetActive(true);
        dropDialog.SetActive(false);
        // 最后显示两个窗口共同的父物体及背景遮罩，让操作菜单出现在屏幕上，并挡住背后的格子点击。
        itemActionsOverlay.SetActive(true);
    }

    /// <summary>操作菜单的锁定按钮通过On Click调用；面板先关闭菜单，再把所选下标交给已有ToggleLockSlot，库存事件负责刷新和显示锁定标记。</summary>
    public void ToggleSelectedItemLock()
    {
        int index = _actionSlotIndex;
        CloseItemActions();
        _inventory.ToggleLockSlot(index);
    }

    /// <summary>操作菜单的丢弃按钮通过On Click调用；面板切换到确认窗并默认选择一个，此时不扣库存也不生成掉落物。</summary>
    public void OpenDropDialog()
    {
        itemMenu.SetActive(false);
        dropDialog.SetActive(true);
        SelectDropQuantity(false);
    }

    /// <summary>确认窗的数量按钮通过On Click传入false或true，分别选择一个或本格全部；面板更新确认文字和按钮背景，不修改库存。</summary>
    public void SelectDropQuantity(bool all)
    {
        _dropCount = all ? _actionSlot.count : 1;
        Color selected = new Color(0.5f, 0.39f, 0.2f);
        Color normal = new Color(0.16f, 0.19f, 0.25f);
        dropOneButton.image.color = all ? normal : selected;
        dropAllButton.image.color = all ? selected : normal;
        dropDialogText.text = $"确定丢弃 {_actionSlot.item.itemName} × {_dropCount}？\n物品会掉落在人物前方，可以重新拾取。";
    }

    /// <summary>确认按钮通过On Click调用；面板记住所选下标和数量，关闭窗口后调用TryDrop，只有成功生成掉落物才扣除所选库存格。</summary>
    public void ConfirmDrop()
    {
        int index = _actionSlotIndex;
        int count = _dropCount;
        CloseItemActions();
        bool dropped = _inventory.TryDrop(index, count);
        ShowEquipmentFeedback(dropped ? string.Empty : "暂时无法丢弃，请检查地面拾取物预制体配置。");
    }

    /// <summary>菜单取消按钮、确认窗取消按钮和遮罩的On Click调用；关闭操作界面，不丢弃物品，背包保持打开。关闭背包时也调用它清理窗口。</summary>
    public void CloseItemActions()
    {
        if (itemActionsOverlay != null) itemActionsOverlay.SetActive(false);
        _actionSlot = null;
    }

    /// <summary>玩家按Esc时由角色控制器调用；有操作菜单或确认窗就关闭它并返回true，让本次Esc不继续关闭背包。</summary>
    public bool TryCancelItemActions()
    {
        if (itemActionsOverlay == null || !itemActionsOverlay.activeSelf) return false;
        CloseItemActions();
        return true;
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

    /// <summary>面板复制传入的格子并显示物品预览；所有库存物品和已装备物品共用这个方法。</summary>
    public void BeginItemDrag(InventorySlotUI view, ItemData item, PointerEventData eventData)
    {
        tooltip?.Hide();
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

    /// <summary>库存接收格调用本方法，面板把来源和目标的真实下标交给已有MoveSlot插入移动；成功后库存事件自动刷新列表，同位置或跨锁定分区由MoveSlot拒绝。</summary>
    public void MoveInventorySlot(int sourceIndex, int targetIndex)
    {
        _inventory.MoveSlot(sourceIndex, targetIndex);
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
