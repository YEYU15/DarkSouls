using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>背包面板显示库存和当前装备；操作菜单支持换装、卸下、快捷绑定、解绑、移动库存、锁定和丢弃，鼠标拖拽仍使用原入口。</summary>
public class InventoryPanelUI : MonoBehaviour
{
    /// <summary>背包列表可以沿用实际库存顺序，或按显示名称及格内数量排列。</summary>
    private enum InventorySort { Manual, Name, Quantity }
    /// <summary>最近获得放在普通分类的最后，使用同一排按钮和方向导航。</summary>
    private const int RecentCategory = (int)ItemCategory.Other + 1;

    /// <summary>面板把生成的物品格子放在Scroll View的Content下面；Content上的布局组件排列格子。</summary>
    [Header("物品列表（在Unity中手动绑定）")]
    public RectTransform contentRoot;
    /// <summary>面板复制这个格子预制体，不使用场景中带测试预览组件的格子实例。</summary>
    public InventorySlotUI slotPrefab;
    /// <summary>面板在刷新列表时停止滚动并回到顶部；它的viewport也是拖回装备时允许卸下的库存区域。</summary>
    public ScrollRect scrollRect;
    /// <summary>当前分类没有物品时显示这个提示物体；这个引用可以不配置，提示物体不要放在Content下面。</summary>
    public GameObject emptyState;

    /// <summary>场景绑定六个普通分类，运行时在末尾添加最近获得。数组下标减一对应分类编号。</summary>
    [Header("物品分类（按画面从左到右排列）")]
    public Button[] categoryButtons = new Button[0];

    /// <summary>当前筛选值。-1 显示全部，0 至 4 对应物品分类，最后一个编号显示最近获得。</summary>
    private int _selectedCategory = -1;
    /// <summary>本次运行中使用的背包显示顺序。</summary>
    private InventorySort _inventorySort;
    /// <summary>背包标题右侧打开排序菜单的鼠标按钮。</summary>
    private Button _sortButton;
    /// <summary>复用物品菜单外观的排序窗口，显示在同一遮罩下。</summary>
    private GameObject _sortMenu;
    /// <summary>排序窗口中依次对应手动、名称、数量和取消的按钮。</summary>
    private Button[] _sortChoices;
    /// <summary>打开排序窗口前的界面焦点，关闭时选回同一库存格或分类。</summary>
    private GameObject _sortOrigin;
    /// <summary>鼠标点击排序按钮清除原生焦点时，用最近选中的库存格恢复焦点。</summary>
    private GameObject _lastInventorySlot;

    /// <summary>场景绑定原有装备位置，独立装备页会补齐左右手的新增槽。</summary>
    [Header("装备显示（在Unity中绑定基础位置）")]
    public EquipmentSlotUI[] equipmentSlots = new EquipmentSlotUI[0];

    /// <summary>装备页左栏。配置此引用的场景使用分开的装备与背包视图。</summary>
    [SerializeField] private GameObject equipmentArea;
    /// <summary>只在初始化时布置装备位置和材质。</summary>
    private bool _styled;
    /// <summary>装备左栏上方显示当前部位和装备名称。</summary>
    private TMP_Text _equipmentHeading;
    /// <summary>装备左栏上方的物品名称，位于部位名称下面。</summary>
    private TMP_Text _equippedItemHeading;
    /// <summary>分类下方显示选中的物品名，格内只保留图标和数量。</summary>
    private TMP_Text _selectedItemHeading;
    /// <summary>分类横带两端显示最近使用设备的上一类和下一类按键。</summary>
    private TMP_Text _categoryPreviousHint;
    /// <summary>分类横带右端的下一类按键文字。</summary>
    private TMP_Text _categoryNextHint;
    /// <summary>当前分类下方的短亮线，物品格获得焦点时仍标记当前筛选。</summary>
    private RectTransform _categoryMarker;
    /// <summary>铺满窗口的背景，三栏内容居中时仍遮住超宽屏两侧。</summary>
    private RectTransform _referenceShade;
    /// <summary>背包父级的可用画布尺寸，背景以此宽度铺满窗口。</summary>
    private RectTransform _referenceViewport;
    /// <summary>右栏的右对齐数值，与左侧属性名共用行距。</summary>
    private TMP_Text _characterValues;
    /// <summary>负重的比值与档位和角色数值右对齐。</summary>
    private TMP_Text _loadValues;
    /// <summary>页标题左侧根据当前入口显示装备或背包图标。</summary>
    private Image _pageIcon;
    /// <summary>独立背包和装备页沿用参考图的布局。</summary>
    internal bool UsesReferenceLayout => equipmentArea != null;
    /// <summary>装备列表能向下连接快捷道具，库存普通浏览只显示物品格。</summary>
    private bool ShowQuickbarInNavigation => equipmentArea == null || (ShowingEquipment && !IsPickingEquipment) ||
        IsEditingQuickbar || quickbarHUD.ReferencePouchVisible;
    /// <summary>底栏首行显示当前操作或需要反馈的结果。</summary>
    internal string ReferenceInstruction => !string.IsNullOrEmpty(equipmentFeedback.text) ? equipmentFeedback.text
        : ShowingEquipment ? "选择装备部位。游戏中按方向键／十字键左右切换武器。" : "选择要操作的物品。";
    /// <summary>拖动消耗品时临时显示可放置的快捷道具和随身包格。</summary>
    internal bool IsDraggingConsumable { get; private set; }
    /// <summary>顶部页面标题，随装备或背包入口切换。</summary>
    [SerializeField] private TMP_Text pageHeading;
    /// <summary>库存栏标题，选择替换装备时显示当前任务。</summary>
    [SerializeField] private TMP_Text inventoryHeading;
    /// <summary>鼠标可以点击的返回按钮。候选列表为空时也是默认焦点。</summary>
    [SerializeField] private Button backButton;
    /// <summary>候选页上的卸下按钮，使手柄和键盘也能卸下当前部位。</summary>
    [SerializeField] private Button unequipButton;
    /// <summary>本次二级界面从装备入口打开。</summary>
    private bool _equipmentPage;
    /// <summary>玩家在本次游戏运行中选择的简易显示设置。</summary>
    private bool _compactDisplay;
    /// <summary>右栏是否显示手部装备摘要。</summary>
    private bool _equipmentSummary;
    /// <summary>供底栏选择装备页的确认与卸下提示。</summary>
    public bool IsEquipmentPage => _equipmentPage;
    /// <summary>选择替换物品时保存目标装备格，返回后用它恢复焦点。</summary>
    private EquipmentSlotUI _replacementSlot;
    /// <summary>从装备页打开消耗品候选时，保存要更换的主快捷格。</summary>
    private QuickbarSlotUI _replacementQuickbar;
    /// <summary>从装备页选择装备或消耗品时，直接确认库存候选。</summary>
    public bool IsChoosingReplacement => _replacementSlot != null || _replacementQuickbar != null;
    /// <summary>换装步骤只操作左栏，底部快捷绑定暂不接收操作。</summary>
    public bool IsPickingEquipment => IsChoosingReplacement || (equipmentArea != null && _choosingEquipmentSlot);
    /// <summary>左栏当前显示装备位置，或正在从背包选择要放入的部位。</summary>
    private bool ShowingEquipment => equipmentArea != null && (_choosingEquipmentSlot || (_equipmentPage && !IsChoosingReplacement));
    /// <summary>玩家正在浏览背包列表，可以切换分类和翻页。</summary>
    internal bool CanBrowseInventory => !_equipmentPage && !IsPickingEquipment &&
        (itemActionsOverlay == null || !itemActionsOverlay.activeSelf);
    /// <summary>库存超过一页时，底栏显示翻页操作。</summary>
    internal bool CanPageInventory => CanBrowseInventory && _generatedSlots.Count > 0 &&
        _generatedSlots.Count > GetInventoryPageSize();
    /// <summary>有物品可浏览时显示排序入口。</summary>
    internal bool CanSortInventory => CanBrowseInventory && !IsRecentCategory && _generatedSlots.Count > 0;
    /// <summary>查看最近获得时按入库时间展示，换装候选仍按部位筛选。</summary>
    private bool IsRecentCategory => _selectedCategory == RecentCategory && !IsChoosingReplacement;
    /// <summary>只允许在普通分类的手动顺序下移动库存格。</summary>
    private bool CanMoveInventorySlots => _inventorySort == InventorySort.Manual && !IsRecentCategory;
    /// <summary>排序窗口打开时，底栏显示排序选择的操作。</summary>
    internal bool IsChoosingInventorySort => _sortMenu != null && _sortMenu.activeInHierarchy;
    /// <summary>中央说明阅读模式下，长说明使用原有的翻页键。</summary>
    internal bool CanPageDescription => CanSwitchCentralDisplay && tooltip != null && tooltip.CanPageDescription;
    /// <summary>背包或装备普通页面可以切换显示，操作窗口和目标选择期间保留当前布局。</summary>
    internal bool CanSwitchDisplay => equipmentArea != null && tooltip != null && !IsPickingEquipment &&
        (itemActionsOverlay == null || !itemActionsOverlay.activeSelf) && _dragPreview == null;
    /// <summary>换装候选暂时展开完整详情，返回后恢复玩家选择的简易显示。</summary>
    internal bool IsCompactDisplay => _compactDisplay && !IsChoosingReplacement;
    /// <summary>完整布局中才允许切换右栏。</summary>
    internal bool CanSwitchRightSummary => CanSwitchDisplay && !IsCompactDisplay && characterStatsText != null;
    /// <summary>背包的完整布局允许切换中央说明。</summary>
    internal bool CanSwitchCentralDisplay => CanBrowseInventory && !IsCompactDisplay;
    /// <summary>正在选择绑定位置或操作已绑定快捷格时，简易显示也会保留快捷编辑区。</summary>
    internal bool IsEditingQuickbar => _choosingQuickbarSlot || _quickbarMenuSlot != null;
    /// <summary>底栏根据正在选择的目标显示移动或绑定的确认提示。</summary>
    internal string SelectionTask => _choosingInventorySlot ? "移动" : _choosingQuickbarSlot ? "绑定" : null;

    /// <summary>场景已有的快捷栏HUD；面板使用它的两栏编辑格设置手柄导航，并复用BindSlot请求绑定或解绑。</summary>
    [Header("快捷绑定编辑区域")]
    public QuickbarHUD quickbarHUD;

    /// <summary>显示选择装备、快捷或库存位置的说明，以及操作失败的提示；文字不参与鼠标射线检测。</summary>
    [Header("装备操作提示")]
    public TMP_Text equipmentFeedback;

    /// <summary>背包内显示装备总重量、上限、百分比和档位；打开背包或装备变化后刷新，可不配置。</summary>
    [Header("装备负重显示")]
    public TMP_Text equipLoadText;

    /// <summary>右侧角色摘要显示生命值和基础攻击；旧场景可以不配置，打开背包和刷新装备时读取角色状态。</summary>
    public TMP_Text characterStatsText;

    /// <summary>库存格、装备格和快捷绑定格共用的固定物品详情，随背包面板显示。</summary>
    [Header("物品详情")]
    public TooltipUI tooltip;

    /// <summary>操作菜单和确认窗共用的全屏遮罩；选择装备、快捷或库存位置时遮罩透明但仍拦住鼠标，点击遮罩或按圆圈可以取消选择。</summary>
    [Header("库存操作菜单与丢弃确认")]
    public GameObject itemActionsOverlay;
    /// <summary>库存菜单按类型增加装备或绑定快捷位置，共同选项为移动、锁定、丢弃和取消；装备格菜单显示卸下，快捷格菜单显示解绑。</summary>
    public GameObject itemMenu;
    /// <summary>排序窗口复用的标题，旧布局也用它显示操作对象。</summary>
    public TMP_Text itemMenuTitle;
    /// <summary>库存装备的菜单显示“装备”，已装备位置的菜单显示“卸下”；按钮通过On Click调用SelectEquipmentAction。</summary>
    public Button equipmentActionButton;
    /// <summary>根据菜单来源显示“装备”或“卸下”，不改变按钮调用的方法。</summary>
    public TMP_Text equipmentActionButtonText;
    /// <summary>消耗品菜单显示绑定快捷位置，快捷格菜单显示解绑；On Click调用SelectQuickbarAction。</summary>
    public Button quickbarActionButton;
    /// <summary>根据菜单来源显示“绑定快捷位置”或“解绑”，不改变按钮调用的方法。</summary>
    public TMP_Text quickbarActionButtonText;
    /// <summary>所有库存物品的菜单都显示移动按钮；On Click调用SelectMoveAction，开始选择目标库存格。</summary>
    public Button moveItemButton;
    /// <summary>所有库存物品都显示这个按钮；点击后切换所选格子的锁定状态。</summary>
    public Button lockItemButton;
    /// <summary>根据当前格是否锁定，显示锁定置顶或解锁。</summary>
    public TMP_Text lockItemButtonText;
    /// <summary>打开丢弃确认窗的按钮；关键道具的按钮不可点击。</summary>
    public Button dropItemButton;
    /// <summary>操作菜单的取消按钮；关键道具禁止丢弃时，锁定按钮向下直接移动到这个按钮。</summary>
    public Button itemMenuCancelButton;
    /// <summary>丢弃确认窗；玩家可以选择一个或本格全部，确认后才生成地面掉落物并扣除库存。</summary>
    public GameObject dropDialog;
    /// <summary>确认窗显示物品名称、所选数量及掉落后可以拾回的说明。</summary>
    public TMP_Text dropDialogText;
    /// <summary>选择丢弃一个物品的按钮；当前数量选择通过背景颜色显示。</summary>
    public Button dropOneButton;
    /// <summary>选择丢弃本格全部数量的按钮，不包含其他同种物品格。</summary>
    public Button dropAllButton;
    /// <summary>打开操作菜单时记录的真实库存下标；遮罩打开期间玩家不能调整下层库存。</summary>
    private int _actionSlotIndex;
    /// <summary>操作菜单打开时读取的格子副本，用于显示名称、锁定状态和本格数量，不直接修改真实库存。</summary>
    private InventorySlot _actionSlot;
    /// <summary>玩家在确认窗选择的丢弃数量，默认为一个。</summary>
    private int _dropCount;
    /// <summary>玩家已选择库存装备，正在用方向键选择兼容装备位置；此时确认装备格执行换装，圆圈键取消选择。</summary>
    private bool _choosingEquipmentSlot;
    /// <summary>打开卸下菜单的装备格；菜单关闭后选回这个固定格子，库存物品菜单不使用此引用。</summary>
    private EquipmentSlotUI _equipmentMenuSlot;
    /// <summary>玩家已选择库存消耗品，正在用左右键选择主快捷栏或随身包位置；确认快捷格后才执行绑定。</summary>
    private bool _choosingQuickbarSlot;
    /// <summary>绑定选择期间临时把快捷格移到遮罩前面，关闭后用此下标恢复层级。</summary>
    private int _quickbarSiblingIndex;
    /// <summary>打开解绑菜单的快捷编辑格；关闭菜单后选回这个固定格子，库存物品菜单不使用此引用。</summary>
    private QuickbarSlotUI _quickbarMenuSlot;
    /// <summary>玩家已经选择要移动的库存物品，正在用方向键选择目标库存格；确认后才调用MoveSlot，圆圈取消不修改库存。</summary>
    private bool _choosingInventorySlot;

    /// <summary>面板读取当前玩家的背包管理器；背包管理器在打开面板前传入自己，不需要在Inspector重复绑定玩家。</summary>
    private InventoryManager _inventory;
    /// <summary>面板只记录自己生成的格子，清理列表时不删除Content下面用户放置的其他物体。</summary>
    private readonly List<InventorySlotUI> _generatedSlots = new List<InventorySlotUI>();
    /// <summary>上次设置库存方向导航时使用的列数；库存区域变宽或变窄、能容纳的列数改变后，面板重新连接方向目标。</summary>
    private int _navigationColumns;

    /// <summary>跟随鼠标的半透明物品图标，使用固定正方形区域，不接收鼠标射线，不代表另一份库存。</summary>
    private Image _dragPreview;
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
            _inventory.OnActiveHandChanged -= RefreshEquipment;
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
        InitializePageAppearance();
        ApplyPage();
        // 先清除上次浏览的信息，再让本次刷新选中的格子填写详情。
        tooltip?.Hide();
        // 面板重新启用时，先监听变化，再读取最新库存和装备。
        SubscribeChanges();
        if (_inventory != null) RefreshInventory();
        RefreshEquipment();
    }

    /// <summary>Unity每帧调用；库存区域能容纳的列数改变时，面板更新方向导航，保留当前焦点，不重新生成库存格。</summary>
    private void LateUpdate()
    {
        RefreshReferenceHeadings();
        if (_inventory == null || ShowingEquipment || GetInventoryColumns() == _navigationColumns) return;
        // 等Unity完成新的排列，再让导航和滚动使用新位置；打开背包暂停游戏时仍可执行。
        Canvas.ForceUpdateCanvases();
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        int selectedIndex = _generatedSlots.FindIndex(view => view.gameObject == selected);
        RebuildNavigation(selectedIndex);
        if (selectedIndex >= 0) ScrollToInventorySlot((RectTransform)selected.transform);
    }

    /// <summary>画布尺寸改变时立即更新背景宽度，三栏保持原来的设计宽度和居中位置。</summary>
    private void OnRectTransformDimensionsChange()
    {
        if (_referenceShade != null && !Mathf.Approximately(_referenceShade.sizeDelta.x, _referenceViewport.rect.width))
            _referenceShade.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _referenceViewport.rect.width);
    }


    /// <summary>RebuildNavigation和LateUpdate调用本方法，按Content宽度计算每行能放下多少完整格子，使用与Unity原生Flexible布局相同的公式。</summary>
    private int GetInventoryColumns()
    {
        GridLayoutGroup grid = contentRoot.GetComponent<GridLayoutGroup>();
        // 扣掉左右边距，加回最后一格后面不需要的间距，再除以每格占用宽度并向下取整。
        // 例如Content宽640、左右边距共20、格子宽200、间距10时，(640-20+10)/(200+10)=3。
        // 0.001与Unity布局组件保持一致，避免浮点误差让刚好放得下的一列被少算。
        return Mathf.Max(1, Mathf.FloorToInt((contentRoot.rect.width - grid.padding.horizontal + grid.spacing.x + 0.001f)
            / (grid.cellSize.x + grid.spacing.x)));
    }

    /// <summary>面板或组件停用后取消库存和装备监听，并清理自己生成的库存格子。</summary>
    private void OnDisable()
    {
        CloseItemActions();
        tooltip?.SetReadingMode(false);
        tooltip?.Hide();
        // 关闭背包时清除属于本面板的选中物体，避免隐藏的格子继续保留界面焦点。
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && (selected.transform.IsChildOf(transform) ||
            selected.transform.IsChildOf(quickbarHUD.bindingEditor.transform) ||
            (itemActionsOverlay != null && selected.transform.IsChildOf(itemActionsOverlay.transform))))
            EventSystem.current.SetSelectedGameObject(null);
        // 面板或组件停用时取消监听，隐藏期间不生成格子；销毁已启用的面板也会经过这里。
        if (_inventory != null)
        {
            _inventory.OnInventoryChanged -= HandleInventoryChanged;
            _inventory.OnEquipmentChanged -= HandleEquipmentChanged;
            _inventory.OnActiveHandChanged -= RefreshEquipment;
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
        _inventory.OnActiveHandChanged += RefreshEquipment;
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
        RefreshCharacterSummary();
        if (equipmentSlots == null) return;
        foreach (EquipmentSlotUI view in equipmentSlots)
        {
            if (view == null) continue;
            view.BindTooltip(tooltip);
            EquipmentData item = _inventory != null ? _inventory.GetEquipped(view.slotId) : null;
            view.EquipmentAttack = item != null ? _inventory.GetHandAttackComparison(view.slotId, null).Current : null;
            // 装备每个位置只有一件，格子视图只负责显示。
            view.Render(item, 1);
            string side = view.slotId.Side();
            if (side != null)
                view.SetHeldMarker(item != null && _inventory.GetActiveHandSlot(side) == view.slotId);
        }
        if (IsChoosingReplacement)
            EventSystem.current.currentSelectedGameObject?.GetComponent<InventorySlotUI>()?.ShowDetails();
    }

    /// <summary>显示当前负重或候选装备替换后的负重，两种显示使用相同的档位规则。</summary>
    private void RefreshEquipLoad(double? replacementWeight = null)
    {
        if (_inventory == null || equipLoadText == null) return;
        double weight = replacementWeight ?? _inventory.EquipWeight;
        double ratio = weight / _inventory.equipLoadMax;
        string level = InventoryManager.GetLoadLevel(ratio) switch
        {
            EquipLoadLevel.Light => "轻负重",
            EquipLoadLevel.Medium => "中负重",
            EquipLoadLevel.Heavy => "重负重",
            _ => "超重"
        };
        string heading = replacementWeight.HasValue ? "换装后负重" : "装备负重";
        string weightText = $"{weight:0.##} / {_inventory.equipLoadMax:0.##}";
        string load = $"{ratio * 100:0.0}%  {level}";
        if (_loadValues != null)
        {
            equipLoadText.text = heading;
            _loadValues.text = $"{weightText}\n{load}";
        }
        else equipLoadText.text = equipmentArea != null ? $"{heading}\n{weightText}\n{load}" : $"{heading}：{weightText}（{load}）";
    }

    /// <summary>选中候选时，中央对比单件重量和手持装备攻击力，右栏预览替换后的负重。</summary>
    internal void ShowReplacementPreview(EquipmentData candidate)
    {
        EquipSlotType slot = _replacementSlot.slotId;
        if (tooltip != null)
        {
            var (currentAttack, candidateAttack) = _inventory.GetHandAttackComparison(slot, candidate);
            tooltip.ShowEquipmentComparison(_inventory.GetEquipped(slot), candidate, currentAttack, candidateAttack);
        }
        RefreshEquipLoad(_inventory.GetEquipWeightWithReplacement(slot, candidate));
    }

    /// <summary>失去候选焦点或离开候选页时清除对比，右侧恢复角色的实际负重。</summary>
    internal void ClearReplacementPreview()
    {
        tooltip?.Hide();
        RefreshEquipLoad();
    }

    /// <summary>装备区域刷新时读取所属角色的真实状态；基础攻击不包含武器攻击，未绑定角色时不显示示例数值。</summary>
    private void RefreshCharacterSummary()
    {
        if (characterStatsText == null) return;
        var heading = characterStatsText.transform.parent.Find("Heading")?.GetComponent<TMP_Text>();
        if (heading != null) heading.text = _equipmentSummary ? "装备摘要" : "角色摘要";
        if (_characterValues != null)
        {
            float top = _equipmentSummary ? 39f : 331f;
            InventoryPageStyle.ReferenceRect(characterStatsText.transform, 21f, top, 300f, 80f);
            InventoryPageStyle.ReferenceRect(_characterValues.transform, 124f, top, 194f, 80f);
            characterStatsText.transform.parent.Find("AttackNote")?.gameObject.SetActive(!_equipmentSummary);
        }
        if (_equipmentSummary)
        {
            string left = _inventory?.GetHeldWeapon("L")?.itemName ?? "未装备";
            string right = _inventory?.GetHeldWeapon("R")?.itemName ?? "未装备";
            characterStatsText.text = _characterValues != null ? "右手\n左手" : $"左手\n{left}\n\n右手\n{right}";
            if (_characterValues != null) _characterValues.text = $"{right}\n{left}";
            return;
        }

        StateManager state = _inventory != null && _inventory.actorManager != null
            ? _inventory.actorManager.stateManager : null;
        if (_characterValues != null)
        {
            characterStatsText.text = "生命值\n基础攻击";
            _characterValues.text = state != null ? $"{state.HP:0.##} / {state.MaxHP:0.##}\n{state.ATK:0.##}" : "—\n—";
            return;
        }
        characterStatsText.text = state != null
            ? $"生命值\n{state.HP:0.##} / {state.MaxHP:0.##}\n\n基础攻击\n{state.ATK:0.##}"
            : "生命值\n—\n\n基础攻击\n—";
    }

    /// <summary>背包管理器控制面板根物体的显示状态；脚本挂在InventoryPanel上。</summary>
    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    /// <summary>背包管理器在显示面板前指定入口，让面板在启用时生成相应视图。</summary>
    public void SetPage(bool equipment)
    {
        _equipmentPage = equipment && equipmentArea != null;
    }

    /// <summary>鼠标点击页面返回按钮时使用与 Q、Backspace 和圆圈相同的返回流程。</summary>
    public void GoBack()
    {
        _inventory.ReturnFromMenu();
    }

    /// <summary>从候选页卸下当前部位，然后回到装备格。</summary>
    public void UnequipSelectedSlot()
    {
        if (_replacementQuickbar != null)
        {
            int index = _replacementQuickbar.slotIndex;
            CloseItemActions();
            quickbarHUD.BindSlot(QuickUseBarType.Main, index, null);
            return;
        }
        EquipSlotType slot = _replacementSlot.slotId;
        CloseItemActions();
        UnequipEquipment(slot);
    }

    /// <summary>方块键或键盘 R 卸下装备槽页面选中的部位。</summary>
    public void UnequipFocusedEquipment()
    {
        if (!_equipmentPage || IsPickingEquipment) return;

        var focused = EventSystem.current.currentSelectedGameObject;
        var slot = focused != null ? focused.GetComponent<EquipmentSlotUI>() : null;
        if (slot != null && slot.transform.IsChildOf(equipmentArea.transform))
            UnequipEquipment(slot.slotId);
        else if (focused != null && focused.GetComponent<QuickbarSlotUI>() is { barType: QuickUseBarType.Main } quickbar)
            quickbarHUD.BindSlot(QuickUseBarType.Main, quickbar.slotIndex, null);
    }

    /// <summary>背包页切换中央说明，装备页沿用当前部位的卸下入口。</summary>
    public void HandleCenterDisplayShortcut()
    {
        if (_equipmentPage) UnequipFocusedEquipment();
        else if (CanSwitchCentralDisplay && tooltip != null) tooltip.SetReadingMode(!tooltip.ReadingMode);
    }

    /// <summary>切换右栏角色和装备摘要，继续显示当前负重。</summary>
    internal void ToggleRightSummary()
    {
        if (!CanSwitchRightSummary) return;
        _equipmentSummary = !_equipmentSummary;
        RefreshCharacterSummary();
    }

    /// <summary>在完整和简易布局间切换，当前列表和选中格继续使用原来的界面对象。</summary>
    internal void ToggleCompactDisplay()
    {
        if (!CanSwitchDisplay) return;
        _compactDisplay = !_compactDisplay;
        ApplyDisplayMode();
    }

    /// <summary>简易布局收起详情和右栏，换装候选继续显示详情与负重。</summary>
    private void ApplyDisplayMode()
    {
        tooltip?.SetCompactDisplay(IsCompactDisplay);
        if (characterStatsText != null) characterStatsText.transform.parent.gameObject.SetActive(!IsCompactDisplay);
    }

    /// <summary>沿用场景里的装备格，补足每只手的三格并在原有装备左栏内分组。</summary>
    private void InitializePageAppearance()
    {
        if (_styled || equipmentArea == null) return;
        _styled = true;
        InventoryPageStyle.ConfigureCanvas(GetComponentInParent<CanvasScaler>());
        InventoryPageStyle.CenterReferenceColumns((RectTransform)transform);
        _referenceViewport = (RectTransform)transform.parent;
        AddRecentCategoryButton();
        InventoryPageStyle.ReferenceRect(pageHeading.transform, 101f, 34f, 330f, 41f);
        InventoryPageStyle.ReferenceText(pageHeading, 26f);
        transform.Find("HeaderRule")?.gameObject.SetActive(false);
        InventoryPageStyle.ReferenceRect(inventoryHeading.transform, 101f, 92f, 386f, 33f);
        InventoryPageStyle.ReferenceText(inventoryHeading, 19f);
        inventoryHeading.color = InventoryPageStyle.MutedText;
        InventoryPageStyle.ReferenceRect(backButton.transform, -170f, -65f, 104f, 34f);
        var backRect = (RectTransform)backButton.transform;
        backRect.anchorMin = backRect.anchorMax = Vector2.right;
        InventoryPageStyle.ReferenceRect(unequipButton.transform, 468f, 92f, 116f, 30f);
        InventoryPageStyle.ReferenceRect(itemMenu.transform, 283f, 239f, 306f, 329f);
        itemMenuTitle.gameObject.SetActive(false);
        itemActionsOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.16f);
        InventoryPageStyle.StylePopup(itemMenu);
        InventoryPageStyle.StylePopup(dropDialog, confirmation: true);
        InventoryPageStyle.StyleMenuRows(itemMenu, dropItemButton);
        foreach (TMP_Text label in itemMenu.GetComponentsInChildren<TMP_Text>(true))
            InventoryPageStyle.ReferenceText(label, 18f, TextAlignmentOptions.Center);
        InventoryPageStyle.ReferenceText(backButton.GetComponentInChildren<TMP_Text>(), 17f, TextAlignmentOptions.Center);
        InventoryPageStyle.ReferenceText(unequipButton.GetComponentInChildren<TMP_Text>(), 17f, TextAlignmentOptions.Center);
        InventoryPageStyle.ReferenceRect(equipmentFeedback.transform, 100f, 818f, 1185f, 26f);
        InventoryPageStyle.ReferenceText(equipmentFeedback, 18f);
        equipmentFeedback.enabled = false;
        InventoryPageStyle.ReferenceRect(equipmentArea.transform, 60f, 92f, 543f, 705f);
        InventoryPageStyle.ReferenceRect(emptyState?.transform, 101f, 260f, 488f, 44f);
        var grid = contentRoot.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(86f, 96f);
        grid.spacing = new Vector2(3f, 12f);
        grid.padding = new RectOffset(11, 9, 0, 0);
        var catalog = SaveGameManager.Instance?.catalog;
        Sprite bag = quickbarHUD.pouchSlots[0].emptyIcon;
        var categoryIcons = new[]
        {
            InventoryPageStyle.Emblem(1) ?? bag,
            InventoryPageStyle.Emblem(3) ?? catalog?.Find("estus_flask_test")?.icon,
            InventoryPageStyle.Emblem(0) ?? catalog?.Find("long_sword_test")?.icon,
            InventoryPageStyle.Emblem(4) ?? catalog?.Find("gate_key_test")?.icon,
            InventoryPageStyle.Emblem(5) ?? catalog?.Find("upgrade_stone_test")?.icon,
            InventoryPageStyle.Emblem(6), InventoryPageStyle.Emblem(7)
        };
        var tabs = InventoryPageStyle.AddIcon(transform, "CategoryBand", InventoryPageStyle.MenuBand, 90f, 128f, 490f, 68f);
        tabs.preserveAspect = false;
        tabs.color = new Color(0.07f, 0.065f, 0.05f, 0.44f);
        tabs.transform.SetAsFirstSibling();
        foreach (float y in new[] { 0f, 66f })
        {
            Image rule = InventoryPageStyle.AddIcon(tabs.transform, "CategoryRule", InventoryPageStyle.MenuBand, 0f, y, 490f, 1.5f);
            rule.preserveAspect = false;
            rule.color = new Color32(194, 175, 131, 121);
        }
        _categoryPreviousHint = AddCategoryHint(tabs.transform, "PreviousCategoryHint", 4f);
        _categoryNextHint = AddCategoryHint(tabs.transform, "NextCategoryHint", 457f);
        var marker = InventoryPageStyle.AddIcon(tabs.transform, "ActiveCategoryRule", InventoryPageStyle.MenuBand, 40f, 65f, 42f, 2.6f);
        marker.preserveAspect = false;
        marker.color = InventoryPageStyle.HeldText;
        _categoryMarker = marker.rectTransform;
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            Button button = categoryButtons[index];
            InventoryPageStyle.ReferenceRect(button.transform, 124f + index * 61f, 130f, 53f, 63f);
            button.image.sprite = dropItemButton.image.sprite;
            button.image.type = Image.Type.Simple;
            var label = button.GetComponentInChildren<TMP_Text>();
            InventoryPageStyle.ReferenceText(label, 16f, TextAlignmentOptions.Center);
            if (index == RecentCategory + 1) label.text = "最近";
            Sprite icon = index < categoryIcons.Length ? categoryIcons[index] : null;
            if (icon != null)
            {
                InventoryPageStyle.AddIcon(button.transform, "CategoryIcon", icon, 2f, 7f, 49f, 49f);
                label.enabled = false;
            }
        }
        _pageIcon = InventoryPageStyle.AddIcon(transform, "PageIcon", InventoryPageStyle.Emblem(1) ?? bag, 41f, 22f, 47f, 48f);
        if (characterStatsText != null)
        {
            _characterValues = Instantiate(characterStatsText, characterStatsText.transform.parent, false);
            _characterValues.name = "CharacterValues";
            _characterValues.raycastTarget = false;
            InventoryPageStyle.ReferenceText(_characterValues, 19f, TextAlignmentOptions.TopRight);
        }
        if (equipLoadText != null)
        {
            _loadValues = Instantiate(equipLoadText, equipLoadText.transform.parent, false);
            _loadValues.name = "EquipLoadValues";
            _loadValues.raycastTarget = false;
            InventoryPageStyle.ReferenceRect(_loadValues.transform, 124f, 433f, 194f, 85f);
            InventoryPageStyle.ReferenceText(_loadValues, 19f, TextAlignmentOptions.TopRight);
        }
        _equipmentHeading = equipmentArea.transform.Find("EquipmentTitle")?.GetComponent<TMP_Text>();
        InventoryPageStyle.ReferenceRect(_equipmentHeading?.transform, 40f, 2f, 465f, 33f);
        InventoryPageStyle.ReferenceText(_equipmentHeading, 19f);
        if (_equipmentHeading != null) _equipmentHeading.color = InventoryPageStyle.MutedText;
        _selectedItemHeading = transform.Find("InventorySubtitle")?.GetComponent<TMP_Text>();
        InventoryPageStyle.ReferenceText(_selectedItemHeading, 19f);
        if (_selectedItemHeading != null)
        {
            _selectedItemHeading.textWrappingMode = TextWrappingModes.NoWrap;
            _selectedItemHeading.overflowMode = TextOverflowModes.Ellipsis;
        }
        quickbarHUD.ConfigureReferenceLayout();
        var oldBackdrop = GetComponent<Image>();
        var shade = InventoryPageStyle.AddIcon(transform, "InventoryBackdrop", null, 0f, 0f, 1600f, 900f);
        shade.enabled = true;
        shade.preserveAspect = false;
        shade.raycastTarget = oldBackdrop.raycastTarget;
        oldBackdrop.enabled = false;
        _referenceShade = shade.rectTransform;
        InventoryPageStyle.CenterReferenceColumns(_referenceShade);
        _referenceShade.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _referenceViewport.rect.width);
        _referenceShade.SetAsFirstSibling();
        InventoryPageStyle.ApplyPanel(shade, equipmentArea.GetComponent<Image>(),
            scrollRect.GetComponent<Image>(), tooltip, characterStatsText);
        var slots = new List<EquipmentSlotUI>();
        foreach (string side in new[] { "R", "L" })
        {
            EquipSlotType firstId = HandWeaponSlots.At(side, 0);
            EquipmentSlotUI first = System.Array.Find(equipmentSlots, view => view != null && view.slotId == firstId);
            for (int index = 0; index < HandWeaponSlots.Count; index++)
            {
                EquipSlotType id = HandWeaponSlots.At(side, index);
                EquipmentSlotUI view = System.Array.Find(equipmentSlots, slot => slot != null && slot.slotId == id);
                if (view == null)
                {
                    if (first == null) continue;
                    view = Instantiate(first, first.transform.parent, false);
                    view.name = id.ToString();
                    view.slotId = id;
                    Button button = view.GetComponent<Button>();
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(view.ConfirmSelection);
                }
                slots.Add(view);
            }
        }
        foreach (var view in equipmentSlots)
            if (view != null && view.slotId.Side() == null) slots.Add(view);
        equipmentSlots = slots.ToArray();

        if (_equipmentHeading != null)
        {
            _equippedItemHeading = Instantiate(_selectedItemHeading, equipmentArea.transform, false);
            _equippedItemHeading.name = "EquippedItemHeading";
            InventoryPageStyle.ReferenceRect(_equippedItemHeading.transform, 40f, 33f, 465f, 30f);
            _equippedItemHeading.gameObject.SetActive(true);
        }
        foreach (var view in equipmentSlots)
        {
            Vector2Int position = EquipmentGridPosition(view.slotId);
            InventoryPageStyle.LayoutEquipmentSlot(view, position);
        }
    }

    /// <summary>分类提示沿用栏目字体和可用输入绑定，标签不接收鼠标事件。</summary>
    private TMP_Text AddCategoryHint(Transform parent, string name, float x)
    {
        var hint = Instantiate(inventoryHeading, parent, false);
        hint.name = name;
        hint.raycastTarget = false;
        InventoryPageStyle.ReferenceRect(hint.transform, x, 0f, 29f, 68f);
        InventoryPageStyle.ReferenceText(hint, 15f, TextAlignmentOptions.Center);
        hint.color = InventoryPageStyle.MutedText;
        return hint;
    }

    /// <summary>装备槽在左栏中的列与行，方向导航和绘制共用同一排列。</summary>
    private static Vector2Int EquipmentGridPosition(EquipSlotType slot)
    {
        string side = slot.Side();
        if (side != null) return new Vector2Int(slot.Index(), side == "R" ? 0 : 1);
        return slot == EquipSlotType.Talisman ? new Vector2Int(0, 3) : new Vector2Int((int)slot - (int)EquipSlotType.Head, 2);
    }

    /// <summary>在同一左栏切换库存、装备位置或装备候选项。详情和角色摘要共用。</summary>
    private void ApplyPage()
    {
        if (equipmentArea == null) return;
        AddRecentCategoryButton();
        equipmentArea.SetActive(ShowingEquipment);
        scrollRect.gameObject.SetActive(!ShowingEquipment);
        foreach (var button in categoryButtons)
            button.gameObject.SetActive(!_equipmentPage && !_choosingEquipmentSlot);
        pageHeading.text = _choosingEquipmentSlot ? "选择装备部位" : _equipmentPage ? "装备" : "背包";
        if (_pageIcon != null)
        {
            _pageIcon.sprite = _equipmentPage || ShowingEquipment
                ? InventoryPageStyle.Emblem(0) ?? equipmentSlots[0].emptyIcon
                : InventoryPageStyle.Emblem(1) ?? quickbarHUD.pouchSlots[0].emptyIcon;
            _pageIcon.enabled = _pageIcon.sprite != null;
        }
        inventoryHeading.gameObject.SetActive(!ShowingEquipment);
        inventoryHeading.text = IsChoosingReplacement ? GetReplacementHeading() : CategoryHeading();
        transform.Find("CategoryBand").gameObject.SetActive(!_equipmentPage && !_choosingEquipmentSlot);
        InventoryPageStyle.ReferenceRect(_selectedItemHeading?.transform, 101f, IsChoosingReplacement ? 130f : 205f, 488f, 30f);
        if (_selectedItemHeading != null) _selectedItemHeading.gameObject.SetActive(!ShowingEquipment);
        if (ShowingEquipment || _equipmentPage) tooltip?.SetReadingMode(false);
        InventoryPageStyle.LayoutDetails(tooltip, characterStatsText, equipLoadText, ShowingEquipment);
        unequipButton.gameObject.SetActive(_replacementQuickbar != null
            ? _inventory.GetQuickbarSlot(_replacementQuickbar.slotIndex) != null
            : _replacementSlot != null && _inventory.GetEquipped(_replacementSlot.slotId) != null);
        unequipButton.GetComponentInChildren<TMP_Text>(true).text = _replacementQuickbar != null ? "移除绑定" : "卸下";
        if (_sortButton == null)
        {
            _sortButton = Instantiate(unequipButton, unequipButton.transform.parent, false);
            _sortButton.name = "InventorySort";
            _sortButton.image.sprite = InventoryPageStyle.MenuBand;
            _sortButton.image.color = Color.white;
            _sortButton.colors = moveItemButton.colors;
            _sortButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _sortButton.onClick = new Button.ButtonClickedEvent();
            _sortButton.onClick.AddListener(OpenInventorySort);
        }
        _sortButton.gameObject.SetActive(!_equipmentPage && !ShowingEquipment && !IsRecentCategory);
        quickbarHUD.SetBindingButtonsEnabled(!IsPickingEquipment);
        quickbarHUD.UpdateReferenceBindingVisibility();
        LayoutReferenceInventory(quickbarHUD.ReferencePouchVisible);
        ApplyDisplayMode();
        if (ShowingEquipment && emptyState != null) emptyState.SetActive(false);
    }

    /// <summary>快捷道具绑定时把库存视口截在第一排绑定格上方，保留滚轮和方向键滚动。</summary>
    internal void LayoutReferenceInventory(bool binding)
    {
        float top = IsChoosingReplacement ? 160f : 245f;
        float bottom = binding ? 569f : IsChoosingReplacement ? 700f : 785f;
        InventoryPageStyle.ReferenceRect(scrollRect.transform, 90f, top, 490f, bottom - top);
    }

    /// <summary>分类图例上方显示实际分类名称。</summary>
    private string CategoryHeading() => _selectedCategory switch
    {
        -1 => "全部",
        (int)ItemCategory.Consumable => "消耗品",
        (int)ItemCategory.Equipment => "装备",
        (int)ItemCategory.KeyItem => "关键道具",
        (int)ItemCategory.Material => "材料",
        (int)ItemCategory.Other => "其他",
        _ => "最近获得"
    };

    /// <summary>更新格子上方的部位或物品名，随鼠标和方向焦点同时变化。</summary>
    private void RefreshReferenceHeadings()
    {
        if (equipmentArea == null || EventSystem.current == null) return;
        if (_categoryPreviousHint.isActiveAndEnabled)
        {
            bool gamepad = quickbarHUD.input.UIPromptSource == InputSource.Gamepad;
            _categoryPreviousHint.text = gamepad ? "L1" : "Z";
            _categoryNextHint.text = gamepad ? "R1" : "X";
        }
        var focus = EventSystem.current.currentSelectedGameObject;
        if (ShowingEquipment)
        {
            var slot = focus != null ? focus.GetComponent<EquipmentSlotUI>() : null;
            string name = slot != null ? _inventory?.GetEquipped(slot.slotId)?.itemName : null;
            string position = slot != null ? EquipmentPositionName(slot.slotId) : "选择装备部位";
            if (focus != null && focus.GetComponent<QuickbarSlotUI>() is QuickbarSlotUI quickbar)
            {
                position = $"快捷道具 {quickbar.slotIndex + 1}";
                name = _inventory?.GetQuickbarSlot(quickbar.slotIndex)?.itemName;
            }
            if (_equipmentHeading != null) _equipmentHeading.text = position;
            if (_equippedItemHeading != null) _equippedItemHeading.text = name ?? string.Empty;
        }
        else if (_selectedItemHeading != null)
        {
            var item = focus != null ? focus.GetComponent<InventoryItemDragUI>() : null;
            _selectedItemHeading.text = item != null ? item.Item.itemName
                : itemMenu.activeInHierarchy && _actionSlot != null ? _actionSlot.item?.itemName ?? string.Empty : string.Empty;
        }
    }

    /// <summary>将装备槽编号转成左栏显示的部位名称。</summary>
    private static string EquipmentPositionName(EquipSlotType slot)
    {
        string hand = slot.Side();
        if (hand != null) return $"{(hand == "L" ? "左手武器" : "右手武器")} {slot.Index() + 1}";
        return slot switch
        {
            EquipSlotType.Head => "头部",
            EquipSlotType.Body => "身体",
            EquipSlotType.Hands => "手部",
            EquipSlotType.Legs => "腿部",
            _ => "护符"
        };
    }

    /// <summary>候选页标题标明目标手和槽位编号。</summary>
    private string GetReplacementHeading()
    {
        if (_replacementQuickbar != null) return $"快捷道具 {_replacementQuickbar.slotIndex + 1} · 选择消耗品";
        EquipSlotType slot = _replacementSlot.slotId;
        string hand = slot.Side() switch { "L" => "左手武器", "R" => "右手武器", _ => null };
        return hand != null ? $"{hand} {slot.Index() + 1} · 选择替换装备" : "选择替换装备";
    }

    /// <summary>复制现有按钮样式，在原分类栏宽度内加入最近获得，鼠标和方向导航共用此按钮。</summary>
    private void AddRecentCategoryButton()
    {
        if (categoryButtons.Length != RecentCategory + 1) return;

        var first = (RectTransform)categoryButtons[0].transform;
        var second = (RectTransform)categoryButtons[1].transform;
        Button last = categoryButtons[categoryButtons.Length - 1];
        float start = first.anchorMin.x;
        float end = ((RectTransform)last.transform).anchorMax.x;
        float gap = second.anchorMin.x - first.anchorMax.x;

        Button recent = Instantiate(last, last.transform.parent, false);
        recent.name = "CategoryRecent";
        recent.GetComponentInChildren<TMP_Text>(true).text = "最近获得";
        recent.onClick = new Button.ButtonClickedEvent();
        recent.onClick.AddListener(() => SelectCategory(RecentCategory));
        System.Array.Resize(ref categoryButtons, categoryButtons.Length + 1);
        categoryButtons[categoryButtons.Length - 1] = recent;

        float step = (end - start + gap) / categoryButtons.Length;
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            var rect = (RectTransform)categoryButtons[index].transform;
            float left = start + step * index;
            rect.anchorMin = new Vector2(left, rect.anchorMin.y);
            rect.anchorMax = new Vector2(left + step - gap, rect.anchorMax.y);
        }
    }

    /// <summary>
    /// 分类按钮和快捷键共用此入口，最后一项为最近获得。
    /// 切换分类时刷新列表。确认当前分类时保留筛选，并进入首件物品或留在空分类标签。
    /// </summary>
    public void SelectCategory(int category)
    {
        if (_selectedCategory != category)
        {
            _selectedCategory = category;
            EventSystem.current.SetSelectedGameObject(null);
            RefreshInventory();
        }
        EventSystem.current.SetSelectedGameObject(_generatedSlots.Count > 0
            ? _generatedSlots[0].gameObject
            : categoryButtons[_selectedCategory + 1].gameObject);
    }

    /// <summary>在背包页切到相邻分类，切换后选中新分类的首件物品或空分类标签。</summary>
    public void StepCategory(int direction)
    {
        if (!CanBrowseInventory) return;
        int category = Mathf.Clamp(_selectedCategory + direction, -1, categoryButtons.Length - 2);
        if (category == _selectedCategory) return;
        SelectCategory(category);
    }

    /// <summary>按实际列数和可见完整行数计算一页物品格的数量。</summary>
    private int GetInventoryPageSize()
    {
        GridLayoutGroup grid = contentRoot.GetComponent<GridLayoutGroup>();
        int rows = Mathf.Max(1, Mathf.FloorToInt(
            (scrollRect.viewport.rect.height - grid.padding.vertical + grid.spacing.y) / (grid.cellSize.y + grid.spacing.y)));
        return rows * GetInventoryColumns();
    }

    /// <summary>在背包页按窗口可见行数前后翻页，选中目标格并将它滚入视野。</summary>
    public void StepInventoryPage(int direction)
    {
        if (!CanBrowseInventory || _generatedSlots.Count == 0) return;
        if (CanPageDescription)
        {
            tooltip.StepDescriptionPage(direction);
            return;
        }
        int pageSize = GetInventoryPageSize();
        if (_generatedSlots.Count <= pageSize) return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        int index = Mathf.Max(0, _generatedSlots.FindIndex(view => view.gameObject == selected));
        int target = Mathf.Clamp(index + direction * pageSize, 0, _generatedSlots.Count - 1);
        EventSystem.current.SetSelectedGameObject(_generatedSlots[target].gameObject);
        ScrollToInventorySlot((RectTransform)_generatedSlots[target].transform);
    }

    /// <summary>从背包打开显示顺序选择，焦点默认落在当前使用的顺序。</summary>
    public void OpenInventorySort()
    {
        if (!CanSortInventory || _dragPreview != null) return;
        if (_sortMenu == null) CreateSortMenu();
        _sortOrigin = EventSystem.current.currentSelectedGameObject;
        if (_sortOrigin == null && _lastInventorySlot != null && _lastInventorySlot.activeInHierarchy)
            _sortOrigin = _lastInventorySlot;
        itemMenu.SetActive(false);
        dropDialog.SetActive(false);
        _sortMenu.SetActive(true);
        itemActionsOverlay.GetComponent<Image>().color = new Color(0, 0, 0, 0.12f);
        itemActionsOverlay.SetActive(true);
        EventSystem.current.SetSelectedGameObject(_sortChoices[(int)_inventorySort].gameObject);
    }

    /// <summary>背包库存格获得焦点时记录该格，鼠标打开排序后可以选回它。</summary>
    internal void RememberInventorySlot(GameObject slot)
    {
        if (CanBrowseInventory) _lastInventorySlot = slot;
    }

    /// <summary>玩家主动查看物品后，同时去掉列表中该编号各堆的标记，保留获得顺序和选中格。</summary>
    internal void MarkAcquisitionViewed(ItemData item)
    {
        if (!CanBrowseInventory || !_inventory.AcquisitionHistory.MarkViewed(item.itemId)) return;

        foreach (InventorySlotUI view in _generatedSlots)
            if (view.GetComponent<InventoryItemDragUI>().Item.itemId == item.itemId) view.SetNewBadge(false);
    }

    /// <summary>从物品操作窗口复制背景、标题和按钮外观，使用独立的排序回调。</summary>
    private void CreateSortMenu()
    {
        _sortMenu = Instantiate(itemMenu, itemActionsOverlay.transform, false);
        _sortMenu.name = "InventorySortMenu";
        if (UsesReferenceLayout)
            ((RectTransform)_sortMenu.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 329f);
        var heading = _sortMenu.transform.GetChild(itemMenuTitle.transform.GetSiblingIndex()).GetComponent<TMP_Text>();
        heading.text = "背包排序";
        heading.gameObject.SetActive(true);
        foreach (Button button in _sortMenu.GetComponentsInChildren<Button>(true))
            if (button.gameObject != _sortMenu) button.gameObject.SetActive(false);

        string[] names = { "手动顺序", "按名称", "按格内数量", "取消" };
        _sortChoices = new Button[names.Length];
        for (int index = 0; index < names.Length; index++)
        {
            Button choice = Instantiate(moveItemButton, _sortMenu.transform, false);
            choice.name = names[index];
            choice.GetComponentInChildren<TMP_Text>(true).text = names[index];
            RectTransform rect = (RectTransform)choice.transform;
            float top = 0.82f - index * 0.18f;
            rect.anchorMin = new Vector2(0.06f, top - 0.14f);
            rect.anchorMax = new Vector2(0.94f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            choice.onClick = new Button.ButtonClickedEvent();
            if (index == names.Length - 1) choice.onClick.AddListener(CloseItemActions);
            else
            {
                InventorySort order = (InventorySort)index;
                choice.onClick.AddListener(() => SelectInventorySort(order));
            }
            choice.gameObject.SetActive(true);
            _sortChoices[index] = choice;
        }
        for (int index = 0; index < _sortChoices.Length; index++)
        {
            _sortChoices[index].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = index > 0 ? _sortChoices[index - 1] : null,
                selectOnDown = index + 1 < _sortChoices.Length ? _sortChoices[index + 1] : null
            };
        }
    }

    /// <summary>切换列表显示顺序，保留排序按钮或原先选中的库存格。</summary>
    private void SelectInventorySort(InventorySort order)
    {
        CloseItemActions();
        if (_inventorySort == order) return;

        _inventorySort = order;
        RefreshInventory();
    }

    /// <summary>最近获得按入库时间排。普通排序先分锁定组，再按所选方式排列。</summary>
    private int CompareInventorySlots((int Index, InventorySlot Slot) left, (int Index, InventorySlot Slot) right)
    {
        if (IsRecentCategory)
        {
            long leftOrder = _inventory.AcquisitionHistory.Get(left.Slot.item.itemId).Order;
            long rightOrder = _inventory.AcquisitionHistory.Get(right.Slot.item.itemId).Order;
            int recentOrder = rightOrder.CompareTo(leftOrder);
            return recentOrder != 0 ? recentOrder : left.Index.CompareTo(right.Index);
        }

        int locked = right.Slot.locked.CompareTo(left.Slot.locked);
        if (locked != 0) return locked;

        int order = _inventorySort == InventorySort.Name
            ? System.StringComparer.CurrentCulture.Compare(left.Slot.item.itemName, right.Slot.item.itemName)
            : right.Slot.count.CompareTo(left.Slot.count);
        return order != 0 ? order : left.Index.CompareTo(right.Index);
    }

    /// <summary>
    /// 重新读取真实库存并生成只读列表；面板启用、换绑库存或收到整体变化通知时调用。
    /// 每次调用都会先清空旧格子，再根据当前库存快照生成所选分类的格子。
    /// 该方法只读取库存数据，不会修改任何真实库存内容。
    /// </summary>
    public void RefreshInventory()
    {
        if (ShowingEquipment)
        {
            RebuildNavigation(-1);
            return;
        }
        if (equipmentArea != null && !IsChoosingReplacement) inventoryHeading.text = CategoryHeading();
        // 刷新前记住选中的那堆物品。物品消失后，用旧的显示位置选择相邻格子。
        int selectedIndex = _generatedSlots.FindIndex(view => view.gameObject == EventSystem.current.currentSelectedGameObject);
        object selectedIdentity = selectedIndex >= 0
            ? _generatedSlots[selectedIndex].GetComponent<InventoryItemDragUI>().SlotIdentity
            : null;
        // 面板先清掉自己生成的旧格子，避免重复打开或手动刷新时叠加两份列表。
        ClearGeneratedSlots();

        // 第0个按钮是全部（编号-1），后面按分类编号0到4排列；数组下标减1就是该按钮对应的分类编号。
        if (_categoryMarker != null)
            _categoryMarker.anchoredPosition = new Vector2(39.5f + (_selectedCategory + 1) * 61f, -65f);
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            Button button = categoryButtons[index];
            ColorBlock buttonColors = button.colors;
            buttonColors.normalColor = index - 1 == _selectedCategory
                ? new Color(0.32f, 0.28f, 0.20f) : new Color(0.14f, 0.13f, 0.11f);
            buttonColors.highlightedColor = new Color(0.42f, 0.37f, 0.27f);
            buttonColors.selectedColor = new Color(0.48f, 0.41f, 0.30f);
            if (UsesReferenceLayout)
            {
                buttonColors.normalColor = index - 1 == _selectedCategory
                    ? new Color32(166, 147, 102, 123) : Color.clear;
                buttonColors.highlightedColor = new Color32(185, 164, 118, 139);
                buttonColors.selectedColor = new Color32(218, 198, 144, 184);
            }
            buttonColors.pressedColor = buttonColors.selectedColor;
            buttonColors.fadeDuration = 0;
            button.image.color = Color.white;
            button.colors = buttonColors;
        }

        // 默认隐藏空库存提示，等生成完格子后再根据实际数量决定是否显示。
        if (emptyState != null) emptyState.SetActive(false);

        // 列表还没有配置完整：面板跳过生成，但不阻止已有的背包开合与暂停恢复。
        // 同时输出警告，方便在 Inspector 中检查引用是否遗漏。
        if (_inventory == null || contentRoot == null || slotPrefab == null)
        {
            Debug.LogWarning("背包列表未生成：请确认库存绑定、Content Root和Slot Prefab引用。", this);
            return;
        }

        // 筛选和排序只改变列表的显示顺序，每个显示格仍保留真实库存下标。
        var visibleSlots = new List<(int Index, InventorySlot Slot)>();
        int slotCount = _inventory.SlotCount;

        for (int index = 0; index < slotCount; index++)
        {
            // 面板读取格子副本，再复制预制体；画面不保存或修改另一份真实库存。
            // GetSlotSnapshot 返回的是数据快照，避免 UI 直接持有库存内部对象。
            InventorySlot snapshot = _inventory.GetSlotSnapshot(index);
            if (_replacementQuickbar != null)
            {
                if (snapshot.item is not ConsumableData) continue;
            }
            else if (_replacementSlot != null)
            {
                if (snapshot.item is not EquipmentData item || !item.CanEquipIn(_replacementSlot.slotId)) continue;
            }
            else if (IsRecentCategory)
            {
                if (_inventory.AcquisitionHistory.Get(snapshot.item.itemId).Order == 0) continue;
            }
            else if (_selectedCategory >= 0 && (int)snapshot.item.itemType != _selectedCategory) continue;
            visibleSlots.Add((index, snapshot));
        }
        if (!IsChoosingReplacement && (IsRecentCategory || _inventorySort != InventorySort.Manual))
            visibleSlots.Sort(CompareInventorySlots);

        if (selectedIdentity != null)
        {
            int updatedIndex = visibleSlots.FindIndex(entry => ReferenceEquals(entry.Slot.Identity, selectedIdentity));
            if (updatedIndex >= 0) selectedIndex = updatedIndex;
        }

        foreach (var (index, snapshot) in visibleSlots)
        {
            // 在 contentRoot 下实例化格子预制体，worldPositionStays 为 false 以适配 UI 布局。
            InventorySlotUI view = Instantiate(slotPrefab, contentRoot, false);
            view.BindTooltip(tooltip, _replacementSlot != null ? this : null);

            // 记录生成的格子，便于后续清空或刷新时统一管理。
            _generatedSlots.Add(view);

            // 格子视图显示物品和数量；拖拽组件保存真实库存下标，不使用筛选后的显示顺序。
            view.Render(snapshot.item, snapshot.count);
            if (view.lockIcon != null) view.lockIcon.enabled = snapshot.locked;
            if (!IsChoosingReplacement) view.SetNewBadge(_inventory.AcquisitionHistory.Get(snapshot.item.itemId).IsNew);

            // 所有库存格都可以拖拽排序；装备位置和快捷位置仍由各自入口检查物品类型。
            view.gameObject.AddComponent<InventoryItemDragUI>().Bind(this, index, snapshot);
            if (equipmentArea != null) InventoryPageStyle.LayoutInventorySlot(view, view.GetComponent<InventoryItemDragUI>());

            // 确保生成的格子处于激活状态（预制体可能默认未激活）。
            view.gameObject.SetActive(true);
        }
        if (_sortButton != null)
        {
            _sortButton.gameObject.SetActive(!_equipmentPage && !IsRecentCategory);
            _sortButton.interactable = visibleSlots.Count > 0;
            _sortButton.GetComponentInChildren<TMP_Text>(true).text = _inventorySort switch
            {
                InventorySort.Name => "排序 · 名称",
                InventorySort.Quantity => "排序 · 数量",
                _ => "排序 · 手动"
            };
        }

        // 其他分类可能仍有库存；只根据当前分类实际生成的格子决定是否显示空提示。
        if (emptyState != null)
        {
            if (equipmentArea != null)
                emptyState.GetComponent<TMP_Text>().text = _replacementQuickbar != null ? "背包中没有可绑定的消耗品"
                    : IsChoosingReplacement ? "没有适合这个部位的装备"
                    : IsRecentCategory ? "暂无最近获得的物品" : "此分类暂无物品";
            emptyState.SetActive(_generatedSlots.Count == 0);
        }

        // 将滚动视图重置到顶部，避免刷新后停留在上次的滚动位置。
        ResetScrollPosition();
        RebuildNavigation(selectedIndex);
        // 分类按钮保留焦点时清掉上一分类的详情；焦点仍在装备或快捷格时，保留该格的信息。
        InventorySlotUI selectedSlot = EventSystem.current.currentSelectedGameObject?.GetComponent<InventorySlotUI>();
        if (selectedSlot != null) selectedSlot.ShowDetails();
        else if (IsChoosingReplacement) ClearReplacementPreview();
        else tooltip?.Hide();
    }

    /// <summary>
    /// RefreshInventory生成库存格并完成布局后调用本方法；LateUpdate在可用列数改变后也调用本方法。
    /// 本方法告诉Unity：每个库存格或分类按钮被选中时，按上、下、左、右分别应该选中哪个物体。
    /// selectedIndex是要选中的画面列表位置；首次打开时为-1。
    /// 选择库存移动目标期间，把库存边缘通往其他区域的目标设为null；确认或取消后重新调用本方法恢复连接。
    /// 设置完方向关系后，保留当前分类、排序按钮、装备格、快捷格或操作窗口的选中状态，否则选中库存格；没有库存格时选中当前分类按钮。
    /// </summary>
    private void RebuildNavigation(int selectedIndex)
    {
        if (ShowingEquipment)
        {
            Button first = RebuildEquipmentNavigation();
            RebuildQuickbarNavigation();
            GameObject focus = EventSystem.current.currentSelectedGameObject;
            if (focus == null || !focus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : backButton.gameObject);
            return;
        }
        // GridLayoutGroup按可用宽度排满每一行，导航也用同样的宽度规则计算列数。
        int columns = GetInventoryColumns();
        _navigationColumns = columns;
        // 分类按钮向下移动时优先进入第一件物品；空分类的firstItem为null，后面改为进入快捷编辑区域。
        // InventoryItemDragUI继承Selectable，因此它可以作为Unity的方向移动目标。
        Selectable firstItem = _generatedSlots.Count > 0
            ? _generatedSlots[0].GetComponent<InventoryItemDragUI>() : null;
        // 全部的分类编号为-1，对应数组位置0；消耗品编号0对应位置1，装备编号1对应位置2。
        // 因为最前面多了一个全部按钮，所以分类编号加1就是对应按钮的数组下标。
        Button currentCategory = categoryButtons[_selectedCategory + 1];
        // 面板启用时子按钮的 OnEnable 可能尚未执行，因此按按钮物体的显示状态建立连接。
        Button sort = _sortButton != null && _sortButton.gameObject.activeInHierarchy && _sortButton.interactable && !IsPickingEquipment
            ? _sortButton : null;
        if (sort != null)
            sort.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = backButton, selectOnDown = currentCategory,
                selectOnLeft = currentCategory, selectOnRight = backButton
            };
        Button candidateHeader = IsChoosingReplacement && unequipButton.gameObject.activeInHierarchy ? unequipButton : backButton;
        if (backButton != null)
        {
            var back = backButton.navigation;
            back.selectOnDown = IsChoosingReplacement
                ? candidateHeader != backButton ? candidateHeader : firstItem
                : currentCategory;
            backButton.navigation = back;
            if (candidateHeader == unequipButton)
                unequipButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = backButton, selectOnDown = firstItem
                };
        }
        if (equipmentArea == null) RebuildEquipmentNavigation();
        RebuildQuickbarNavigation();

        // ==================== 上面：库存格导航 ====================
        // 给每一个实际显示出来的库存格设置四个方向的目标；index是画面位置，分类筛选后也从0开始。
        for (int index = 0; index < _generatedSlots.Count; index++)
        {
            InventoryItemDragUI slot = _generatedSlots[index].GetComponent<InventoryItemDragUI>();
            // navigation只保存方向关系，不会在赋值时移动选中位置。
            // Unity之后收到方向输入，才会按下面的目标切换选中物体。目标为null表示这个方向没有格子。
            slot.navigation = new Navigation
            {
                // Explicit表示使用这里明确填写的目标，不让Unity根据距离自动寻找其他按钮。
                mode = Navigation.Mode.Explicit,
                // index % columns得到当前格所在列，从0开始。不是第一列时，左边就是index-1。
                // 例如两列布局中，位置3在第二列，向左到位置2；第一列平时向左进入装备区域，选择移动目标时不能离开库存。
                selectOnLeft = index % columns > 0 ? _generatedSlots[index - 1].GetComponent<InventoryItemDragUI>()
                    : _choosingInventorySlot || equipmentArea != null ? null : equipmentSlots[Mathf.Min(index / columns, equipmentSlots.Length - 1)].GetComponent<Button>(),
                // 不是最后一列，并且后面确实还有物品时，右边就是index+1。
                // 第二个条件用于最后一行只有一件物品的情况，避免把不存在的下一格当成目标。
                selectOnRight = index % columns < columns - 1 && index + 1 < _generatedSlots.Count
                    ? _generatedSlots[index + 1].GetComponent<InventoryItemDragUI>() : null,
                // 不在第一行时，上一行同一列的位置是index-columns；第一行平时向上进入分类，选择移动目标时不能离开库存。
                // 例如两列布局中，位置3向上到位置1。
                selectOnUp = index >= columns ? _generatedSlots[index - columns].GetComponent<InventoryItemDragUI>()
                    : _choosingInventorySlot ? null : IsChoosingReplacement ? candidateHeader : currentCategory,
                // 下一行同一列的位置是index+columns；这个位置存在时进入它，否则平时进入快捷区，选择移动目标时停在库存。
                // 例如两列布局中，位置1向下到位置3；下面没有库存格时，向下进入底部主快捷栏第一格。
                selectOnDown = index + columns < _generatedSlots.Count
                    ? _generatedSlots[index + columns].GetComponent<InventoryItemDragUI>()
                    : _choosingInventorySlot || IsChoosingReplacement || !ShowQuickbarInNavigation ? null : quickbarHUD.quickbarSlots[0].GetComponent<Button>()
            };
        }

        // ==================== 下面：分类按钮（分类格子）导航 ====================
        // 场景中的数组已经按画面顺序排列，直接使用前一个和后一个按钮，不再复制列表或按坐标排序。
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            categoryButtons[index].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                // 左侧按钮存在时，按左选中它；最左侧的全部按钮向左进入第一个装备位置。
                selectOnLeft = index > 0 ? categoryButtons[index - 1] : equipmentArea == null ? equipmentSlots[0].GetComponent<Button>() : null,
                // 右侧按钮存在时，按右选中它；最右侧按钮没有右侧目标。
                selectOnRight = index + 1 < categoryButtons.Length ? categoryButtons[index + 1] : null,
                // 分类向下进入库存或快捷栏，向上优先进入可用的排序按钮。
                selectOnDown = firstItem != null ? firstItem : ShowQuickbarInNavigation ? quickbarHUD.quickbarSlots[0].GetComponent<Button>() : null,
                selectOnUp = sort ?? backButton
            };
        }

        // 如果玩家现在选中的是分类按钮、装备格或快捷格，就保持不动；否则把焦点放到库存格上。
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        // 调整窗口大小时也会重新连接导航；此时玩家正在操作菜单或确认窗，就保留窗口中的按钮焦点。
        if (selected != null && selected.transform.IsChildOf(itemActionsOverlay.transform)) return;
        if (sort != null && selected == sort.gameObject) return;

        // 检查当前选中的是不是某个分类按钮。
        // 如果是，说明玩家正在分类栏操作，导航也已经设好了，直接结束方法，不抢走焦点。
        // 这里的 return 只是结束这个方法，不会关背包，也不会取消分类。
        foreach (Button button in categoryButtons)
            if (button.gameObject.activeInHierarchy && selected == button.gameObject) return;
        // 卸下装备会刷新库存；玩家正在左侧装备区域时，保留装备格的焦点。
        foreach (EquipmentSlotUI view in equipmentSlots)
            if (view.gameObject.activeInHierarchy && selected == view.gameObject) return;
        // 快捷格位于独立HUD下面；库存刷新时也保留快捷编辑区域的焦点。
        if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(quickbarHUD.bindingEditor.transform)) return;

        // 如果库存里有物品，就尽量选中之前选中的那一格。
        // 用 Clamp 把索引限制在 0 到最后一格之间：
        // - 如果索引是 -1（比如第一次打开背包），就变成 0，也就是选中第一格；
        // - 如果物品变少，原来的索引超了，就改成选中最后一格。
        // 如果库存为空，就选中当前分类按钮，这样手柄还能左右切换分类。
        GameObject target = _generatedSlots.Count > 0
            ? _generatedSlots[Mathf.Clamp(selectedIndex, 0, _generatedSlots.Count - 1)].gameObject
            : IsChoosingReplacement ? candidateHeader.gameObject : currentCategory.gameObject;

        // 这里才真正把焦点设过去。
        // 如果目标是库存格，Unity 会调用它的 OnSelect，显示高亮，并自动滚动到可见位置。
        EventSystem.current.SetSelectedGameObject(target);
    }

    /// <summary>
    /// RebuildNavigation、SelectEquipmentAction和CloseItemActions调用本方法，设置装备格的原生Button导航。
    /// 平时七个装备位置上下相连，底部向下进入快捷区域；向右回到库存第一格，库存为空时向右回到当前分类。
    /// 选择装备部位时，只连接CanEquipIn允许的位置，关闭向右离开装备区域的连接，并返回第一个兼容按钮供调用方选中。
    /// </summary>
    private Button RebuildEquipmentNavigation()
    {
        if (equipmentArea != null) return RebuildEquipmentGridNavigation();
        Button first = null;       // 记录第一个可交互的装备按钮，最后返回它作为默认焦点
        Button previous = null;    // 记录上一个可交互的装备按钮，用来连接上下导航
        // 如果正在选择装备槽，就取出当前要装备的物品；否则 item 为 null
        EquipmentData item = _choosingEquipmentSlot ? (EquipmentData)_actionSlot.item : null;
        // 装备槽按右时要跳到的目标：库存有物品就跳第一格，否则跳到当前分类按钮
        Selectable inventoryTarget = _generatedSlots.Count > 0
            ? _generatedSlots[0].GetComponent<InventoryItemDragUI>() : categoryButtons[_selectedCategory + 1];

        // 数组按画面从上到下排列，所以直接按顺序遍历即可，不需要按坐标排序
        foreach (EquipmentSlotUI view in equipmentSlots)
        {
            Button button = view.GetComponent<Button>();
            // 如果正在选择装备槽，只有当前物品能装备到这个槽时才可交互；否则全部可交互
            button.interactable = !_choosingEquipmentSlot || item.CanEquipIn(view.slotId);
            // 先清空导航，后面再按需要重新连接。Navigation 是结构体，必须整体赋值回去
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            // 不可交互的槽直接跳过，不参与导航连接
            if (!button.interactable) continue;

            // 取出当前按钮的导航结构体（值类型，复制一份）
            Navigation navigation = button.navigation;
            // 向上：指向上一个可交互的装备按钮；如果是第一个，则为 null
            navigation.selectOnUp = previous;
            // 向右：如果正在选择装备槽，则禁止向右；否则跳到库存第一格或当前分类按钮
            navigation.selectOnRight = _choosingEquipmentSlot ? null : inventoryTarget;
            // 把修改后的导航赋值回按钮
            button.navigation = navigation;

            // 如果存在上一个可交互按钮，就把它的向下导航指向当前按钮，形成上下连接
            if (previous != null)
            {
                Navigation previousNavigation = previous.navigation;
                previousNavigation.selectOnDown = button;
                previous.navigation = previousNavigation;
            }

            // 第一个可交互按钮记录为 first，最后返回它
            if (first == null) first = button;
            // 更新 previous，供下一个可交互按钮使用
            previous = button;
        }
        // 平时装备区最后一格向下进入快捷编辑区域；选择装备部位时不离开兼容部位。
        if (!_choosingEquipmentSlot)
        {
            Navigation navigation = previous.navigation;
            navigation.selectOnDown = quickbarHUD.quickbarSlots[0].GetComponent<Button>();
            previous.navigation = navigation;
        }
        return first;
    }

    /// <summary>按画面行列连接可用装备格；上下移动优先选择相同列。</summary>
    private Button RebuildEquipmentGridNavigation()
    {
        var buttons = new Button[equipmentSlots.Length];
        EquipmentData item = _choosingEquipmentSlot ? (EquipmentData)_actionSlot.item : null;
        Button first = null;
        for (int index = 0; index < buttons.Length; index++)
        {
            var slot = equipmentSlots[index];
            var button = slot.GetComponent<Button>();
            button.interactable = item == null || item.CanEquipIn(slot.slotId);
            if (!button.interactable) continue;
            buttons[index] = button;
            if (first == null) first = button;
        }

        for (int index = 0; index < buttons.Length; index++)
        {
            Button button = buttons[index];
            if (button == null) continue;
            Vector2Int position = EquipmentGridPosition(equipmentSlots[index].slotId);
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = FindEquipmentNeighbor(buttons, position, Vector2Int.left),
                selectOnRight = FindEquipmentNeighbor(buttons, position, Vector2Int.right),
                selectOnUp = FindEquipmentNeighbor(buttons, position, Vector2Int.down) ?? backButton,
                selectOnDown = FindEquipmentNeighbor(buttons, position, Vector2Int.up)
                    ?? (_choosingEquipmentSlot ? null : quickbarHUD.quickbarSlots[0].GetComponent<Button>())
            };
        }

        var back = backButton.navigation;
        back.selectOnDown = first;
        backButton.navigation = back;
        return first;
    }

    /// <summary>横向在同一行取最近槽位；纵向先取最近行，再取其中最近的列。</summary>
    private Button FindEquipmentNeighbor(Button[] buttons, Vector2Int position, Vector2Int direction)
    {
        Button best = null;
        int bestDistance = int.MaxValue;
        for (int index = 0; index < buttons.Length; index++)
        {
            if (buttons[index] == null) continue;
            Vector2Int offset = EquipmentGridPosition(equipmentSlots[index].slotId) - position;
            int distance = offset.x * direction.x + offset.y * direction.y;
            if (distance <= 0 || (direction.x != 0 && offset.y != 0)) continue;
            int rank = distance * 4 + (direction.y != 0 ? Mathf.Abs(offset.x) : 0);
            if (rank >= bestDistance) continue;
            bestDistance = rank;
            best = buttons[index];
        }
        return best;
    }

    /// <summary>
    /// RebuildNavigation、SelectQuickbarAction和CloseItemActions调用本方法，设置快捷编辑格的原生Button导航。
    /// 装备页和绑定流程的主栏按两排五列导航，从第二排右端进入随身包。
    /// 选择绑定位置时保留主栏两排之间的上下导航，其余模式可向上返回库存或装备区。
    /// </summary>
    private void RebuildQuickbarNavigation()
    {
        int mainCount = quickbarHUD.quickbarSlots.Length;
        Selectable inventoryTarget = _generatedSlots.Count > 0
            ? _generatedSlots[_generatedSlots.Count - 1].GetComponent<InventoryItemDragUI>() : categoryButtons[_selectedCategory + 1];
        if (ShowingEquipment) inventoryTarget = equipmentSlots[equipmentSlots.Length - 1].GetComponent<Button>();
        int pouchCount = equipmentArea == null || quickbarHUD.ReferencePouchVisible ? quickbarHUD.pouchSlots.Length : 0;
        if (equipmentArea != null)
        {
            RebuildQuickbarGrid(inventoryTarget, pouchCount);
            return;
        }
        Button previous = null;
        for (int index = 0; index < mainCount + pouchCount; index++)
        {
            // index从0连续数完两栏。前mainCount个取主栏；后面减去mainCount，得到随身包自己的下标。
            QuickbarSlotUI view = index < mainCount
                ? quickbarHUD.quickbarSlots[index] : quickbarHUD.pouchSlots[index - mainCount];
            Button button = view.GetComponent<Button>();
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = previous,
                selectOnUp = _choosingQuickbarSlot ? null : inventoryTarget
            };
            // 当前格向左连接上一格，上一格向右连接当前格，因此主栏末格与随身包首格也会相连。
            if (previous != null)
            {
                Navigation navigation = previous.navigation;
                navigation.selectOnRight = button;
                previous.navigation = navigation;
            }
            previous = button;
        }
    }

    /// <summary>两排主栏按同列上下移动，随身包在编辑时接在主栏第二排右侧。</summary>
    private void RebuildQuickbarGrid(Selectable inventoryTarget, int pouchCount)
    {
        Button Main(int index) => quickbarHUD.quickbarSlots[index].GetComponent<Button>();
        Button Pouch(int index) => quickbarHUD.pouchSlots[index].GetComponent<Button>();
        int columns = InventoryManager.MainQuickbarColumns;
        int count = quickbarHUD.quickbarSlots.Length;
        Selectable up = _choosingQuickbarSlot ? null : inventoryTarget;
        for (int index = 0; index < count; index++)
        {
            int column = index % columns;
            Main(index).navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = column > 0 ? Main(index - 1) : null,
                selectOnRight = column < columns - 1 ? Main(index + 1)
                    : index == count - 1 && pouchCount > 0 ? Pouch(0) : null,
                selectOnUp = index >= columns ? Main(index - columns) : up,
                selectOnDown = index + columns < count ? Main(index + columns) : null
            };
        }
        for (int index = 0; index < pouchCount; index++)
        {
            Pouch(index).navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = index > 0 ? Pouch(index - 1) : Main(count - 1),
                selectOnRight = index + 1 < pouchCount ? Pouch(index + 1) : null,
                selectOnUp = up
            };
        }
    }

    /// <summary>
    /// 玩家选中库存格后，InventoryItemDragUI.OnSelect把该格的矩形传给本方法。
    /// 本方法比较格子与库存可见窗口的上下边界；格子超出窗口时移动整个Content，让格子完整显示。
    /// 格子已经完整可见时不移动；本方法不切换选中格，也不修改库存顺序、下标或数量。
    /// </summary>
    public void ScrollToInventorySlot(RectTransform slot)
    {
        // 把格子的边界换算到Viewport的坐标中，才能与窗口边界使用同一套坐标进行比较。
        // bounds.max.y是格子顶部，bounds.min.y是格子底部。
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scrollRect.viewport, slot);
        // viewport.yMax是可见窗口顶部，viewport.yMin是可见窗口底部；坐标向上增大。
        Rect viewport = scrollRect.viewport.rect;
        // 格子顶部高于窗口顶部：窗口顶部减去格子顶部得到负数，Content向下移动相应距离。
        // 否则，格子底部低于窗口底部：窗口底部减去格子底部得到正数，Content向上移动相应距离。
        // 两种情况都没有出现：格子完整可见，offset为0，Content不移动。
        float offset = bounds.max.y > viewport.yMax ? viewport.yMax - bounds.max.y
            : bounds.min.y < viewport.yMin ? viewport.yMin - bounds.min.y : 0;
        // 先停止鼠标滚动留下的惯性，避免Content移动到目标位置后又继续滑动。
        scrollRect.StopMovement();
        // Vector2.up是(0, 1)，乘offset只改变Content的纵向位置；所有库存格随Content一起移动。
        contentRoot.anchoredPosition += Vector2.up * offset;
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
    /// 玩家右键点击库存格时，InventoryItemDragUI.OnPointerClick直接调用；手柄确认先经过SubmitInventorySlot，再传入真实库存下标。
    /// 面板保存所选下标和格子副本，显示物品名称和锁定按钮；关键道具的丢弃按钮不能点击。
    /// 装备物品默认选中装备按钮，消耗品默认选中绑定快捷位置，其他类型选中移动。此时只显示菜单，没有修改库存、装备或绑定。
    /// </summary>
    public void OpenItemMenu(int slotIndex)
    {
        if (IsChoosingReplacement) return;
        // 保存真实库存下标，玩家之后确认锁定或丢弃时，面板用这个下标指定要操作的库存格。
        _actionSlotIndex = slotIndex;
        // 读取格子副本，用其中的物品、数量和锁定状态填写窗口内容；副本不是实际库存格。
        _actionSlot = _inventory.GetSlotSnapshot(slotIndex);
        SetActionSourceHighlight(true);
        // 固定详情保留菜单来源物品，玩家操作时仍能阅读名称、重量和说明。
        tooltip?.Show(_actionSlot.item, _actionSlot.count);
        if (!UsesReferenceLayout) itemMenuTitle.text = _actionSlot.item.itemName;
        bool manual = CanMoveInventorySlots;
        Button commonAction = manual ? moveItemButton : lockItemButton;
        equipmentActionButton.gameObject.SetActive(_actionSlot.item is EquipmentData);
        equipmentActionButtonText.text = "装备";
        Navigation equipmentNavigation = equipmentActionButton.navigation;
        equipmentNavigation.selectOnDown = commonAction;
        equipmentActionButton.navigation = equipmentNavigation;
        quickbarActionButton.gameObject.SetActive(_actionSlot.item is ConsumableData);
        quickbarActionButtonText.text = "绑定快捷位置";
        Navigation quickbarNavigation = quickbarActionButton.navigation;
        quickbarNavigation.selectOnDown = commonAction;
        quickbarActionButton.navigation = quickbarNavigation;
        // 装备和消耗品先显示自己的操作，其他类型从移动或锁定开始。
        Button firstAction = equipmentActionButton.gameObject.activeSelf ? equipmentActionButton
            : quickbarActionButton.gameObject.activeSelf ? quickbarActionButton : commonAction;
        moveItemButton.gameObject.SetActive(manual);
        Navigation moveNavigation = moveItemButton.navigation;
        moveNavigation.selectOnUp = firstAction == moveItemButton ? null : firstAction;
        moveItemButton.navigation = moveNavigation;

        // 所有库存物品都可以锁定置顶，打开菜单时始终显示锁定按钮。
        lockItemButton.gameObject.SetActive(true);
        // 当前格已经锁定时，按钮提示“解锁”；当前格没有锁定时，按钮提示“锁定置顶”。
        lockItemButtonText.text = _actionSlot.locked ? "解锁" : "锁定置顶";
        // 关键道具不能丢弃，因此丢弃按钮显示为灰色且不能点击；其他物品的丢弃按钮可以点击。
        dropItemButton.gameObject.SetActive(true);
        dropItemButton.interactable = !(_actionSlot.item is KeyItemData);

        // 移动按钮在锁定上方；关键道具直接在锁定和取消之间移动，跳过不能点击的丢弃按钮。
        Navigation lockNavigation = lockItemButton.navigation;
        lockNavigation.selectOnUp = manual ? moveItemButton : firstAction == lockItemButton ? null : firstAction;
        lockNavigation.selectOnDown = dropItemButton.interactable ? dropItemButton : itemMenuCancelButton;
        lockItemButton.navigation = lockNavigation;
        Navigation cancelNavigation = itemMenuCancelButton.navigation;
        cancelNavigation.selectOnUp = dropItemButton.interactable ? dropItemButton : lockItemButton;
        itemMenuCancelButton.navigation = cancelNavigation;

        if (UsesReferenceLayout) itemActionsOverlay.GetComponent<Image>().color = new Color(0, 0, 0, 0.12f);
        ShowItemActionMenu(firstAction);
    }

    /// <summary>从窗口顶部排列当前可见的操作，并把焦点交给第一个可用操作。</summary>
    private void ShowItemActionMenu(Button firstAction)
    {
        if (UsesReferenceLayout)
        {
            int row = 0;
            foreach (Transform child in itemMenu.transform)
            {
                if (!child.gameObject.activeSelf || !child.TryGetComponent<Button>(out _)) continue;
                InventoryPageStyle.ReferenceRect(child, 24f, 16f + row * 50f, 258f, 40f);
                row++;
            }
            ((RectTransform)itemMenu.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 22f + row * 50f);
        }

        itemMenu.SetActive(true);
        dropDialog.SetActive(false);
        // 显示共用遮罩以挡住背后的格子，再选中窗口内的首个操作。
        itemActionsOverlay.SetActive(true);
        EventSystem.current.SetSelectedGameObject(firstAction.gameObject);
    }

    /// <summary>
    /// 菜单的移动按钮通过On Click调用本方法；隐藏菜单但保留来源下标，选回来源库存格，等待玩家选择目标。
    /// RebuildNavigation暂时断开库存与其他区域的方向连接；这时没有改变库存顺序或数量。
    /// </summary>
    public void SelectMoveAction()
    {
        if (!CanMoveInventorySlots) return;
        _choosingInventorySlot = true;
        itemMenu.SetActive(false);
        itemActionsOverlay.GetComponent<Image>().color = Color.clear;
        ShowEquipmentFeedback("选择要移到的库存格。");
        int sourcePosition = _generatedSlots.FindIndex(view => view.GetComponent<InventoryItemDragUI>().SourceIndex == _actionSlotIndex);
        EventSystem.current.SetSelectedGameObject(null);
        RebuildNavigation(sourcePosition);
    }

    /// <summary>
    /// InventoryItemDragUI.OnSubmit把玩家确认的库存格交给本方法；平时用该格的真实下标打开菜单。
    /// 正在选择移动目标时，先记住来源和目标真实下标，关闭选择并恢复导航，再调用已有MoveSlot；同位置或跨锁定分区由MoveSlot决定是否拒绝。
    /// </summary>
    public void SubmitInventorySlot(InventoryItemDragUI view)
    {
        if (_replacementQuickbar != null)
        {
            int index = _replacementQuickbar.slotIndex;
            CloseItemActions();
            quickbarHUD.BindSlot(QuickUseBarType.Main, index, view.Item);
            return;
        }
        if (_replacementSlot != null)
        {
            EquipSlotType slot = _replacementSlot.slotId;
            int candidateIndex = view.SourceIndex;
            ItemData item = view.Item;
            CloseItemActions();
            bool replaced = _inventory.TryEquip(candidateIndex, slot, item);
            ShowEquipmentFeedback(replaced ? string.Empty : "暂时无法装备，请检查角色状态或装备资源。");
            return;
        }
        if (!_choosingInventorySlot)
        {
            OpenItemMenu(view.SourceIndex);
            return;
        }
        int sourceIndex = _actionSlotIndex;
        int targetIndex = view.SourceIndex;
        CloseItemActions();
        // 成功移动会重建库存格；先选中目标显示位置，让已有刷新逻辑保留这个位置并显示移动后的物品。
        EventSystem.current.SetSelectedGameObject(view.gameObject);
        bool moved = _inventory.MoveSlot(sourceIndex, targetIndex);
        ShowEquipmentFeedback(moved || sourceIndex == targetIndex ? string.Empty : "锁定物品与未锁定物品不能互相移动。");
    }

    /// <summary>
    /// 菜单的装备/卸下按钮通过On Click调用本方法。
    /// 卸下菜单先关闭，再调用已有UnequipEquipment；库存装备菜单隐藏后保留来源下标，改为选择兼容装备位置，此时还不执行换装。
    /// </summary>
    public void SelectEquipmentAction()
    {
        if (_equipmentMenuSlot != null)
        {
            EquipSlotType slot = _equipmentMenuSlot.slotId;
            CloseItemActions();
            UnequipEquipment(slot);
            return;
        }

        _choosingEquipmentSlot = true;
        itemMenu.SetActive(false);
        // 联合布局通过透明遮罩保护库存。分页布局只显示装备格，允许鼠标直接确认。
        itemActionsOverlay.GetComponent<Image>().color = Color.clear;
        if (equipmentArea != null)
        {
            itemActionsOverlay.SetActive(false);
            ApplyPage();
        }
        ShowEquipmentFeedback("选择要放入的装备部位。");
        Button first = RebuildEquipmentNavigation();
        if (first == null)
        {
            CloseItemActions();
            ShowEquipmentFeedback("这件装备没有可用的装备位置。");
            return;
        }
        EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    /// <summary>
    /// EquipmentSlotUI.ConfirmSelection传入玩家确认的固定装备格。
    /// 从背包选择部位时提交换装。从装备页确认部位时显示候选列表。旧联合布局打开卸下菜单。
    /// </summary>
    public void SubmitEquipmentSlot(EquipmentSlotUI view)
    {
        if (!_choosingEquipmentSlot)
        {
            if (_equipmentPage)
            {
                _replacementSlot = view;
                ApplyPage();
                RefreshInventory();
                ShowEquipmentFeedback("确认候选物品即可换装，返回可保留当前装备。");
                return;
            }
            OpenEquipmentMenu(view);
            return;
        }
        int index = _actionSlotIndex;
        ItemData item = _actionSlot.item;
        CloseItemActions();
        bool equipped = _inventory.TryEquip(index, view.slotId, item);
        ShowEquipmentFeedback(equipped ? string.Empty : "暂时无法装备，请检查角色状态或装备资源。");
    }

    /// <summary>SubmitEquipmentSlot在平时确认装备格时调用；空位置不打开菜单，有装备的位置只显示卸下和取消，确认卸下后才修改装备。</summary>
    public void OpenEquipmentMenu(EquipmentSlotUI view)
    {
        if (IsPickingEquipment) return;
        EquipmentData item = _inventory.GetEquipped(view.slotId);
        if (item == null) return;
        _equipmentMenuSlot = view;
        tooltip?.Show(item, 1);
        if (!UsesReferenceLayout) itemMenuTitle.text = item.itemName;
        equipmentActionButton.gameObject.SetActive(true);
        equipmentActionButtonText.text = "卸下";
        quickbarActionButton.gameObject.SetActive(false);
        moveItemButton.gameObject.SetActive(false);
        lockItemButton.gameObject.SetActive(false);
        dropItemButton.gameObject.SetActive(false);
        Navigation navigation = equipmentActionButton.navigation;
        navigation.selectOnDown = itemMenuCancelButton;
        equipmentActionButton.navigation = navigation;
        navigation = itemMenuCancelButton.navigation;
        navigation.selectOnUp = equipmentActionButton;
        itemMenuCancelButton.navigation = navigation;
        ShowItemActionMenu(equipmentActionButton);
    }

    /// <summary>
    /// 菜单的绑定/解绑按钮通过On Click调用本方法。
    /// 解绑菜单先关闭，再向已有HUD.BindSlot传null；库存消耗品菜单隐藏后保留物品副本，选中主栏首格等待玩家选择位置。
    /// </summary>
    public void SelectQuickbarAction()
    {
        if (_quickbarMenuSlot != null)
        {
            QuickbarSlotUI view = _quickbarMenuSlot;
            CloseItemActions();
            quickbarHUD.BindSlot(view.barType, view.slotIndex, null);
            return;
        }
        _choosingQuickbarSlot = true;
        itemMenu.SetActive(false);
        // 透明遮罩继续拦住鼠标，选择期间不能拖动来源物品；点击背景可以取消选择。
        itemActionsOverlay.GetComponent<Image>().color = Color.clear;
        if (equipmentArea != null)
        {
            _quickbarSiblingIndex = quickbarHUD.transform.GetSiblingIndex();
            quickbarHUD.transform.SetSiblingIndex(itemActionsOverlay.transform.GetSiblingIndex());
        }
        ShowEquipmentFeedback("选择要绑定的快捷位置。");
        quickbarHUD.SetBindingContentsVisible(true);
        RebuildQuickbarNavigation();
        EventSystem.current.SetSelectedGameObject(quickbarHUD.quickbarSlots[0].gameObject);
    }

    /// <summary>QuickbarSlotUI.ConfirmSelection传入当前快捷编辑格；选择绑定位置时把库存物品交给已有BindSlot，平时确认则打开该位置的解绑菜单。</summary>
    public void SubmitQuickbarSlot(QuickbarSlotUI view)
    {
        if (IsPickingEquipment) return;
        if (ShowingEquipment && view.barType == QuickUseBarType.Main)
        {
            _replacementQuickbar = view;
            ApplyPage();
            RefreshInventory();
            ShowEquipmentFeedback("确认消耗品即可绑定。返回保留当前绑定。");
            return;
        }
        if (!_choosingQuickbarSlot)
        {
            OpenQuickbarMenu(view);
            return;
        }
        ItemData item = _actionSlot.item;
        CloseItemActions();
        quickbarHUD.BindSlot(view.barType, view.slotIndex, item);
    }

    /// <summary>SubmitQuickbarSlot在平时确认快捷格时调用；已绑定位置只显示解绑和取消，数量为零仍允许解绑，未绑定位置不打开菜单。</summary>
    public void OpenQuickbarMenu(QuickbarSlotUI view)
    {
        if (!isActiveAndEnabled || IsPickingEquipment) return;
        ItemData item = view.barType == QuickUseBarType.Main
            ? _inventory.GetQuickbarSlot(view.slotIndex) : _inventory.GetPouchSlot(view.slotIndex);
        if (item == null) return;
        _quickbarMenuSlot = view;
        view.ShowDetails();
        if (!UsesReferenceLayout) itemMenuTitle.text = item.itemName;
        equipmentActionButton.gameObject.SetActive(false);
        quickbarActionButton.gameObject.SetActive(true);
        quickbarActionButtonText.text = "解绑";
        moveItemButton.gameObject.SetActive(false);
        lockItemButton.gameObject.SetActive(false);
        dropItemButton.gameObject.SetActive(false);
        Navigation navigation = quickbarActionButton.navigation;
        navigation.selectOnDown = itemMenuCancelButton;
        quickbarActionButton.navigation = navigation;
        navigation = itemMenuCancelButton.navigation;
        navigation.selectOnUp = quickbarActionButton;
        itemMenuCancelButton.navigation = navigation;
        ShowItemActionMenu(quickbarActionButton);
    }

    /// <summary>操作菜单的锁定按钮通过On Click调用；面板先关闭菜单，再把所选下标交给已有ToggleLockSlot，库存事件负责刷新和显示锁定标记。</summary>
    public void ToggleSelectedItemLock()
    {
        int index = _actionSlotIndex;
        CloseItemActions();
        _inventory.ToggleLockSlot(index);
    }

    /// <summary>操作菜单的丢弃按钮通过On Click调用；面板切换到确认窗并默认选择一个，把焦点交给数量按钮，此时不扣库存也不生成掉落物。</summary>
    public void OpenDropDialog()
    {
        itemMenu.SetActive(false);
        dropDialog.SetActive(true);
        SelectDropQuantity(false);
        // 第一次进入确认窗选中“丢弃1个”；玩家先选择数量，再移动到确认按钮执行丢弃。
        EventSystem.current.SetSelectedGameObject(dropOneButton.gameObject);
    }

    /// <summary>确认窗的数量按钮通过On Click传入false或true，分别选择一个或本格全部；面板更新确认文字和按钮背景，不修改库存。</summary>
    public void SelectDropQuantity(bool all)
    {
        _dropCount = all ? _actionSlot.count : 1;
        Color selected = new Color(0.3f, 0.23f, 0.14f);
        Color normal = new Color(0.1f, 0.095f, 0.085f);
        // 普通金色表示已选择的数量；按钮当前被手柄选中时，Unity另外使用Selected Color显示较亮的金色。
        // 只改Normal Color与鼠标悬浮颜色，不覆盖原生按钮的焦点颜色。
        ColorBlock buttonColors = dropOneButton.colors;
        buttonColors.normalColor = all ? normal : selected;
        buttonColors.highlightedColor = buttonColors.normalColor;
        dropOneButton.colors = buttonColors;
        buttonColors = dropAllButton.colors;
        buttonColors.normalColor = all ? selected : normal;
        buttonColors.highlightedColor = buttonColors.normalColor;
        dropAllButton.colors = buttonColors;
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

    /// <summary>结束本次物品操作，清理菜单和选择状态并恢复来源焦点。确认操作和关闭面板时也调用。</summary>
    public void CloseItemActions()
    {
        if (_actionSlot != null) SetActionSourceHighlight(false);
        if (itemActionsOverlay != null)
        {
            itemActionsOverlay.SetActive(false);
            itemActionsOverlay.GetComponent<Image>().color = new Color(0, 0, 0, equipmentArea != null ? 0.16f : 0.55f);
        }
        if (_sortMenu != null && _sortMenu.activeSelf)
        {
            _sortMenu.SetActive(false);
            if (isActiveAndEnabled) EventSystem.current.SetSelectedGameObject(_sortOrigin);
            _sortOrigin = null;
        }
        if (IsChoosingReplacement)
        {
            GameObject previousSlot = _replacementQuickbar != null ? _replacementQuickbar.gameObject : _replacementSlot.gameObject;
            _replacementSlot = null;
            _replacementQuickbar = null;
            ClearReplacementPreview();
            if (isActiveAndEnabled)
            {
                ApplyPage();
                ClearGeneratedSlots();
                RebuildNavigation(-1);
                EventSystem.current.SetSelectedGameObject(previousSlot);
            }
            ShowEquipmentFeedback(string.Empty);
        }
        if (_choosingEquipmentSlot)
        {
            _choosingEquipmentSlot = false;
            if (equipmentArea == null) RebuildEquipmentNavigation();
            else if (isActiveAndEnabled)
            {
                ApplyPage();
                RefreshInventory();
            }
            ShowEquipmentFeedback(string.Empty);
        }
        if (_choosingQuickbarSlot)
        {
            _choosingQuickbarSlot = false;
            if (equipmentArea != null) quickbarHUD.transform.SetSiblingIndex(_quickbarSiblingIndex);
            quickbarHUD.UpdateReferenceBindingVisibility();
            RebuildQuickbarNavigation();
            ShowEquipmentFeedback(string.Empty);
        }
        if (_choosingInventorySlot)
        {
            _choosingInventorySlot = false;
            int selectedPosition = _generatedSlots.FindIndex(view => view.gameObject == EventSystem.current.currentSelectedGameObject);
            RebuildNavigation(selectedPosition);
            ShowEquipmentFeedback(string.Empty);
        }
        // 面板仍打开时，取消菜单后选回对应库存格；面板停用时不重新选择即将隐藏的格子。
        if (_actionSlot != null && isActiveAndEnabled)
        {
            InventorySlotUI view = _generatedSlots.Find(slot => slot.GetComponent<InventoryItemDragUI>().SourceIndex == _actionSlotIndex);
            if (view != null) EventSystem.current.SetSelectedGameObject(view.gameObject);
        }
        if (_equipmentMenuSlot != null && isActiveAndEnabled)
            EventSystem.current.SetSelectedGameObject(_equipmentMenuSlot.gameObject);
        if (_quickbarMenuSlot != null && isActiveAndEnabled)
            EventSystem.current.SetSelectedGameObject(_quickbarMenuSlot.gameObject);
        _actionSlot = null;
        _equipmentMenuSlot = null;
        _quickbarMenuSlot = null;
    }

    /// <summary>操作菜单获得焦点后保留来源格的暖色高亮，关闭菜单时恢复格子的常态颜色。</summary>
    private void SetActionSourceHighlight(bool visible)
    {
        if (!UsesReferenceLayout) return;
        var slot = _generatedSlots.Find(view => view.GetComponent<InventoryItemDragUI>().SourceIndex == _actionSlotIndex);
        if (slot == null) return;
        var selectable = slot.GetComponent<InventoryItemDragUI>();
        ColorBlock colors = selectable.colors;
        colors.normalColor = visible ? colors.selectedColor : Color.clear;
        selectable.colors = colors;
    }

    /// <summary>取消按钮和遮罩只返回一层。库存操作的确认或目标选择退回来源物品的操作菜单。</summary>
    public void CancelItemActions()
    {
        Button previousAction = null;
        if (dropDialog != null && dropDialog.activeInHierarchy) previousAction = dropItemButton;
        else if (_choosingEquipmentSlot) previousAction = equipmentActionButton;
        else if (_choosingQuickbarSlot) previousAction = quickbarActionButton;
        else if (_choosingInventorySlot) previousAction = moveItemButton;

        int sourceIndex = _actionSlotIndex;
        ItemData sourceItem = _actionSlot?.item;
        CloseItemActions();
        if (previousAction == null || sourceItem == null || sourceIndex >= _inventory.SlotCount ||
            _inventory.GetSlotSnapshot(sourceIndex).item != sourceItem) return;

        OpenItemMenu(sourceIndex);
        EventSystem.current.SetSelectedGameObject(previousAction.gameObject);
    }

    /// <summary>返回键或页面返回按钮先退回当前操作的上一层，再由背包管理器处理页面返回。</summary>
    public bool TryCancelItemActions()
    {
        if (!IsPickingEquipment && (itemActionsOverlay == null || !itemActionsOverlay.activeSelf)) return false;
        CancelItemActions();
        return true;
    }

    /// <summary>面板查询玩家拖起的已装备物品；空位置不显示预览，有装备时复用BeginItemDrag。</summary>
    public void BeginEquippedDrag(EquipmentSlotUI source, PointerEventData eventData)
    {
        if (equipmentArea != null) return;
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

    /// <summary>面板读取物品图标，创建固定96×96的半透明拖拽预览；库存和装备共用，不复制来源格子的布局或交互组件。</summary>
    public void BeginItemDrag(InventorySlotUI view, ItemData item, PointerEventData eventData)
    {
        if (IsPickingEquipment) return;
        view.ShowDetails();
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;

        _dragCanvas = (RectTransform)canvas.rootCanvas.transform;
        _dragPreview = new GameObject("ItemDragPreview", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        _dragPreview.transform.SetParent(_dragCanvas, false);
        _dragPreview.rectTransform.sizeDelta = new Vector2(96f, 96f);
        _dragPreview.sprite = item.icon;
        _dragPreview.preserveAspect = true;
        _dragPreview.enabled = item.icon != null;
        // 0.65 表示半透明，让玩家知道这是拖拽中的“影子”，不是实际格子。
        _dragPreview.color = new Color(1f, 1f, 1f, 0.65f);
        // 让鼠标事件直接穿透这个预览，不挡住下面的装备槽，这样目标槽才能收到 OnDrop。
        _dragPreview.raycastTarget = false;
        IsDraggingConsumable = item is ConsumableData;
        quickbarHUD.UpdateReferenceBindingVisibility();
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
        if (IsPickingEquipment) return;
        if (!CanMoveInventorySlots)
        {
            ShowEquipmentFeedback(IsRecentCategory ? "请回到普通分类移动库存格。" : "切回手动顺序后可以移动库存格。");
            return;
        }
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
        if (IsPickingEquipment) return;
        if (_inventory.GetEquipped(slot) == null) return;
        bool unequipped = _inventory.TryUnequip(slot);
        ShowEquipmentFeedback(unequipped ? string.Empty : "暂时无法卸下装备。");
    }

    /// <summary>InventoryPanelUI取消玩家当前正在进行的物品拖拽，并隐藏、销毁跟随鼠标的预览图标。</summary>
    public void CancelItemDrag()
    {
        _dragCanvas = null;
        if (_dragPreview == null) return;
        _dragPreview.gameObject.SetActive(false);
        Destroy(_dragPreview.gameObject);
        _dragPreview = null;
        IsDraggingConsumable = false;
        quickbarHUD.UpdateReferenceBindingVisibility();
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
