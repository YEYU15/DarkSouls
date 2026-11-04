using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>背包面板显示库存和当前装备；操作菜单支持换装、卸下、快捷绑定、解绑、移动库存、锁定和丢弃，鼠标拖拽仍使用原入口。</summary>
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

    /// <summary>六个分类按钮按画面从左到右排列：全部、消耗品、装备、关键道具、材料、其他；数组下标减1就是分类编号。</summary>
    [Header("物品分类（按画面从左到右排列）")]
    public Button[] categoryButtons = new Button[0];

    /// <summary>当前筛选值；-1显示全部物品，0到4对应ItemCategory枚举值；首次显示全部，关闭背包后保留最后选择。</summary>
    private int _selectedCategory = -1;

    /// <summary>七个固定装备位置按画面从上到下排列，供手柄上下移动；每个视图仍用自己的slotId查询装备，不使用数组下标作为装备位置。</summary>
    [Header("装备显示（在Unity中绑定七个位置）")]
    public EquipmentSlotUI[] equipmentSlots = new EquipmentSlotUI[0];

    /// <summary>场景已有的快捷栏HUD；面板使用它的两栏编辑格设置手柄导航，并复用BindSlot请求绑定或解绑。</summary>
    [Header("快捷绑定编辑区域")]
    public QuickbarHUD quickbarHUD;

    /// <summary>显示选择装备、快捷或库存位置的说明，以及操作失败的提示；文字不参与鼠标射线检测。</summary>
    [Header("装备操作提示")]
    public TMP_Text equipmentFeedback;

    /// <summary>背包内显示装备总重量、上限、百分比和档位；打开背包或装备变化后刷新，可不配置。</summary>
    [Header("装备负重显示")]
    public TMP_Text equipLoadText;

    /// <summary>库存格、装备格和快捷绑定格共用的右侧固定物品详情，随背包面板显示。</summary>
    [Header("物品详情")]
    public TooltipUI tooltip;

    /// <summary>操作菜单和确认窗共用的全屏遮罩；选择装备、快捷或库存位置时遮罩透明但仍拦住鼠标，点击遮罩或按圆圈可以取消选择。</summary>
    [Header("库存操作菜单与丢弃确认")]
    public GameObject itemActionsOverlay;
    /// <summary>库存菜单按类型增加装备或绑定快捷位置，共同选项为移动、锁定、丢弃和取消；装备格菜单显示卸下，快捷格菜单显示解绑。</summary>
    public GameObject itemMenu;
    /// <summary>操作菜单显示当前选择的物品名称。</summary>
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
        if (_inventory == null || GetInventoryColumns() == _navigationColumns) return;
        // 等Unity完成新的排列，再让导航和滚动使用新位置；打开背包暂停游戏时仍可执行。
        Canvas.ForceUpdateCanvases();
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        int selectedIndex = _generatedSlots.FindIndex(view => view.gameObject == selected);
        RebuildNavigation(selectedIndex);
        if (selectedIndex >= 0) ScrollToInventorySlot((RectTransform)selected.transform);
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
        // selectedIndex：刷新前玩家选中的库存格是第几个。
        // 遍历 _generatedSlots，找到和当前选中对象相同的那个库存格，返回它的下标。
        // 如果当前选中的不是库存格（比如选中的是分类按钮，或者什么都没选），就返回 -1。
        // 后面会用 Mathf.Clamp 把 -1 变成 0，所以首次打开时会选中第一格。
        int selectedIndex = _generatedSlots.FindIndex(view => view.gameObject == EventSystem.current.currentSelectedGameObject);
        // 面板先清掉自己生成的旧格子，避免重复打开或手动刷新时叠加两份列表。
        ClearGeneratedSlots();

        // 第0个按钮是全部（编号-1），后面按分类编号0到4排列；数组下标减1就是该按钮对应的分类编号。
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            Button button = categoryButtons[index];
            ColorBlock buttonColors = button.colors;
            buttonColors.normalColor = index - 1 == _selectedCategory
                ? new Color(0.3f, 0.23f, 0.14f) : new Color(0.1f, 0.095f, 0.085f);
            buttonColors.highlightedColor = new Color(0.38f, 0.3f, 0.19f);
            buttonColors.selectedColor = new Color(0.5f, 0.37f, 0.2f);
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
            if (view.lockIcon != null) view.lockIcon.enabled = snapshot.locked;

            // 所有库存格都可以拖拽排序；装备位置和快捷位置仍由各自入口检查物品类型。
            view.gameObject.AddComponent<InventoryItemDragUI>().Bind(this, index, snapshot.item);

            // 确保生成的格子处于激活状态（预制体可能默认未激活）。
            view.gameObject.SetActive(true);
        }

        // 其他分类可能仍有库存；只根据当前分类实际生成的格子决定是否显示空提示。
        if (emptyState != null) emptyState.SetActive(_generatedSlots.Count == 0);

        // 将滚动视图重置到顶部，避免刷新后停留在上次的滚动位置。
        ResetScrollPosition();
        RebuildNavigation(selectedIndex);
        // 分类按钮保留焦点时清掉上一分类的详情；焦点仍在装备或快捷格时，保留该格的信息。
        InventorySlotUI selectedSlot = EventSystem.current.currentSelectedGameObject?.GetComponent<InventorySlotUI>();
        if (selectedSlot != null) selectedSlot.ShowDetails();
        else tooltip?.Hide();
    }

    /// <summary>
    /// RefreshInventory生成库存格并完成布局后调用本方法；LateUpdate在可用列数改变后也调用本方法。
    /// 本方法告诉Unity：每个库存格或分类按钮被选中时，按上、下、左、右分别应该选中哪个物体。
    /// selectedIndex是刷新前选中格在画面列表中的位置，不是真实库存下标；首次打开时为-1。
    /// 选择库存移动目标期间，把库存边缘通往其他区域的目标设为null；确认或取消后重新调用本方法恢复连接。
    /// 设置完方向关系后，保留当前分类、装备格、快捷格或操作窗口的选中状态，否则选中库存格；没有库存格时选中当前分类按钮。
    /// </summary>
    private void RebuildNavigation(int selectedIndex)
    {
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
        RebuildEquipmentNavigation();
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
                    : _choosingInventorySlot ? null : equipmentSlots[Mathf.Min(index / columns, equipmentSlots.Length - 1)].GetComponent<Button>(),
                // 不是最后一列，并且后面确实还有物品时，右边就是index+1。
                // 第二个条件用于最后一行只有一件物品的情况，避免把不存在的下一格当成目标。
                selectOnRight = index % columns < columns - 1 && index + 1 < _generatedSlots.Count
                    ? _generatedSlots[index + 1].GetComponent<InventoryItemDragUI>() : null,
                // 不在第一行时，上一行同一列的位置是index-columns；第一行平时向上进入分类，选择移动目标时不能离开库存。
                // 例如两列布局中，位置3向上到位置1。
                selectOnUp = index >= columns ? _generatedSlots[index - columns].GetComponent<InventoryItemDragUI>()
                    : _choosingInventorySlot ? null : currentCategory,
                // 下一行同一列的位置是index+columns；这个位置存在时进入它，否则平时进入快捷区，选择移动目标时停在库存。
                // 例如两列布局中，位置1向下到位置3；下面没有库存格时，向下进入底部主快捷栏第一格。
                selectOnDown = index + columns < _generatedSlots.Count
                    ? _generatedSlots[index + columns].GetComponent<InventoryItemDragUI>()
                    : _choosingInventorySlot ? null : quickbarHUD.quickbarSlots[0].GetComponent<Button>()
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
                selectOnLeft = index > 0 ? categoryButtons[index - 1] : equipmentSlots[0].GetComponent<Button>(),
                // 右侧按钮存在时，按右选中它；最右侧按钮没有右侧目标。
                selectOnRight = index + 1 < categoryButtons.Length ? categoryButtons[index + 1] : null,
                // 任意分类按钮按下都进入库存第一格；没有物品时直接进入底部主快捷栏第一格。
                // 没有填写selectOnUp，因此分类按钮向上不移动。
                selectOnDown = firstItem != null ? firstItem : quickbarHUD.quickbarSlots[0].GetComponent<Button>()
            };
        }

        // 如果玩家现在选中的是分类按钮、装备格或快捷格，就保持不动；否则把焦点放到库存格上。
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        // 调整窗口大小时也会重新连接导航；此时玩家正在操作菜单或确认窗，就保留窗口中的按钮焦点。
        if (selected != null && selected.transform.IsChildOf(itemActionsOverlay.transform)) return;

        // 检查当前选中的是不是某个分类按钮。
        // 如果是，说明玩家正在分类栏操作，导航也已经设好了，直接结束方法，不抢走焦点。
        // 这里的 return 只是结束这个方法，不会关背包，也不会取消分类。
        foreach (Button button in categoryButtons)
            if (selected == button.gameObject) return;
        // 卸下装备会刷新库存；玩家正在左侧装备区域时，保留装备格的焦点。
        foreach (EquipmentSlotUI view in equipmentSlots)
            if (selected == view.gameObject) return;
        // 快捷格位于独立HUD下面；库存刷新时也保留快捷编辑区域的焦点。
        if (selected != null && selected.transform.IsChildOf(quickbarHUD.bindingEditor.transform)) return;

        // 如果库存里有物品，就尽量选中之前选中的那一格。
        // 用 Clamp 把索引限制在 0 到最后一格之间：
        // - 如果索引是 -1（比如第一次打开背包），就变成 0，也就是选中第一格；
        // - 如果物品变少，原来的索引超了，就改成选中最后一格。
        // 如果库存为空，就选中当前分类按钮，这样手柄还能左右切换分类。
        GameObject target = _generatedSlots.Count > 0
            ? _generatedSlots[Mathf.Clamp(selectedIndex, 0, _generatedSlots.Count - 1)].gameObject
            : currentCategory.gameObject;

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

    /// <summary>
    /// RebuildNavigation、SelectQuickbarAction和CloseItemActions调用本方法，设置快捷编辑格的原生Button导航。
    /// 按画面顺序从主栏五格连接到随身包六格，左右移动；平时向上返回库存最后一格，空库存返回当前分类。
    /// 选择绑定位置时不设置向上目标，让方向键只在两栏位置之间移动；本方法不修改任何绑定。
    /// </summary>
    private void RebuildQuickbarNavigation()
    {
        int mainCount = quickbarHUD.quickbarSlots.Length;
        Selectable inventoryTarget = _generatedSlots.Count > 0
            ? _generatedSlots[_generatedSlots.Count - 1].GetComponent<InventoryItemDragUI>() : categoryButtons[_selectedCategory + 1];
        Button previous = null;
        for (int index = 0; index < mainCount + quickbarHUD.pouchSlots.Length; index++)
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
        // 保存真实库存下标，玩家之后确认锁定或丢弃时，面板用这个下标指定要操作的库存格。
        _actionSlotIndex = slotIndex;
        // 读取格子副本，用其中的物品、数量和锁定状态填写窗口内容；副本不是实际库存格。
        _actionSlot = _inventory.GetSlotSnapshot(slotIndex);
        // 固定详情保留菜单来源物品，玩家操作时仍能阅读名称、重量和说明。
        tooltip?.Show(_actionSlot.item, _actionSlot.count);
        itemMenuTitle.text = _actionSlot.item.itemName;
        equipmentActionButton.gameObject.SetActive(_actionSlot.item is EquipmentData);
        equipmentActionButtonText.text = "装备";
        Navigation equipmentNavigation = equipmentActionButton.navigation;
        equipmentNavigation.selectOnDown = moveItemButton;
        equipmentActionButton.navigation = equipmentNavigation;
        quickbarActionButton.gameObject.SetActive(_actionSlot.item is ConsumableData);
        quickbarActionButtonText.text = "绑定快捷位置";
        Navigation quickbarNavigation = quickbarActionButton.navigation;
        quickbarNavigation.selectOnDown = moveItemButton;
        quickbarActionButton.navigation = quickbarNavigation;
        // 装备和消耗品分别显示自己的第一项操作；其他类型从共同的移动操作开始。
        Button firstAction = equipmentActionButton.gameObject.activeSelf ? equipmentActionButton
            : quickbarActionButton.gameObject.activeSelf ? quickbarActionButton : moveItemButton;
        moveItemButton.gameObject.SetActive(true);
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
        lockNavigation.selectOnUp = moveItemButton;
        lockNavigation.selectOnDown = dropItemButton.interactable ? dropItemButton : itemMenuCancelButton;
        lockItemButton.navigation = lockNavigation;
        Navigation cancelNavigation = itemMenuCancelButton.navigation;
        cancelNavigation.selectOnUp = dropItemButton.interactable ? dropItemButton : lockItemButton;
        itemMenuCancelButton.navigation = cancelNavigation;

        // 先设置两个窗口的显示状态：显示操作菜单，隐藏丢弃确认窗。
        itemMenu.SetActive(true);
        dropDialog.SetActive(false);
        // 最后显示两个窗口共同的父物体及背景遮罩，让操作菜单出现在屏幕上，并挡住背后的格子点击。
        itemActionsOverlay.SetActive(true);
        // 装备默认选装备，消耗品默认选绑定快捷位置，其他类型选移动；方向输入只在菜单内移动。
        EventSystem.current.SetSelectedGameObject(firstAction.gameObject);
    }

    /// <summary>
    /// 菜单的移动按钮通过On Click调用本方法；隐藏菜单但保留来源下标，选回来源库存格，等待玩家选择目标。
    /// RebuildNavigation暂时断开库存与其他区域的方向连接；这时没有改变库存顺序或数量。
    /// </summary>
    public void SelectMoveAction()
    {
        _choosingInventorySlot = true;
        itemMenu.SetActive(false);
        itemActionsOverlay.GetComponent<Image>().color = Color.clear;
        ShowEquipmentFeedback("方向键选择目标库存格，叉号移动，圆圈取消。");
        int sourcePosition = _generatedSlots.FindIndex(view => view.GetComponent<InventoryItemDragUI>().SourceIndex == _actionSlotIndex);
        RebuildNavigation(sourcePosition);
    }

    /// <summary>
    /// InventoryItemDragUI.OnSubmit把玩家确认的库存格交给本方法；平时用该格的真实下标打开菜单。
    /// 正在选择移动目标时，先记住来源和目标真实下标，关闭选择并恢复导航，再调用已有MoveSlot；同位置或跨锁定分区由MoveSlot决定是否拒绝。
    /// </summary>
    public void SubmitInventorySlot(InventoryItemDragUI view)
    {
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
        // 保留透明遮罩接收鼠标点击并取消选择，避免选择部位期间鼠标调整来源库存；手柄仍可确认装备格。
        itemActionsOverlay.GetComponent<Image>().color = Color.clear;
        ShowEquipmentFeedback("上下选择装备位置，叉号装备，圆圈取消。");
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
    /// 正在选择部位时，保存来源下标和物品定义，关闭选择界面后调用已有TryEquip；否则打开这个位置的卸下菜单。
    /// </summary>
    public void SubmitEquipmentSlot(EquipmentSlotUI view)
    {
        if (!_choosingEquipmentSlot)
        {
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
    private void OpenEquipmentMenu(EquipmentSlotUI view)
    {
        EquipmentData item = _inventory.GetEquipped(view.slotId);
        if (item == null) return;
        _equipmentMenuSlot = view;
        tooltip?.Show(item, 1);
        itemMenuTitle.text = item.itemName;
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
        itemMenu.SetActive(true);
        dropDialog.SetActive(false);
        itemActionsOverlay.SetActive(true);
        EventSystem.current.SetSelectedGameObject(equipmentActionButton.gameObject);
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
        ShowEquipmentFeedback("左右选择快捷位置，叉号绑定，圆圈取消。");
        RebuildQuickbarNavigation();
        EventSystem.current.SetSelectedGameObject(quickbarHUD.quickbarSlots[0].gameObject);
    }

    /// <summary>QuickbarSlotUI.ConfirmSelection传入当前快捷编辑格；选择绑定位置时把库存物品交给已有BindSlot，平时确认则打开该位置的解绑菜单。</summary>
    public void SubmitQuickbarSlot(QuickbarSlotUI view)
    {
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
    private void OpenQuickbarMenu(QuickbarSlotUI view)
    {
        ItemData item = view.barType == QuickUseBarType.Main
            ? _inventory.GetQuickbarSlot(view.slotIndex) : _inventory.GetPouchSlot(view.slotIndex);
        if (item == null) return;
        _quickbarMenuSlot = view;
        view.ShowDetails();
        itemMenuTitle.text = item.itemName;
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
        itemMenu.SetActive(true);
        dropDialog.SetActive(false);
        itemActionsOverlay.SetActive(true);
        EventSystem.current.SetSelectedGameObject(quickbarActionButton.gameObject);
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

    /// <summary>取消按钮、遮罩、返回请求及执行操作前调用；关闭菜单或位置选择，恢复库存、装备与快捷格导航，选回来源库存格、装备格或快捷格，不修改物品，背包保持打开。关闭背包时也调用它清理窗口。</summary>
    public void CloseItemActions()
    {
        if (itemActionsOverlay != null)
        {
            itemActionsOverlay.SetActive(false);
            itemActionsOverlay.GetComponent<Image>().color = new Color(0, 0, 0, 0.55f);
        }
        if (_choosingEquipmentSlot)
        {
            _choosingEquipmentSlot = false;
            RebuildEquipmentNavigation();
            ShowEquipmentFeedback(string.Empty);
        }
        if (_choosingQuickbarSlot)
        {
            _choosingQuickbarSlot = false;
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

    /// <summary>玩家按Esc或手柄圆圈键时由角色控制器调用；有操作菜单、确认窗或任意位置选择就取消它并返回true，让本次返回不继续关闭背包。</summary>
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

    /// <summary>面板读取物品图标，创建固定96×96的半透明拖拽预览；库存和装备共用，不复制来源格子的布局或交互组件。</summary>
    public void BeginItemDrag(InventorySlotUI view, ItemData item, PointerEventData eventData)
    {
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

    /// <summary>InventoryPanelUI取消玩家当前正在进行的物品拖拽，并隐藏、销毁跟随鼠标的预览图标。</summary>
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
