using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>平时显示四向装备和当前道具，长按时显示随身包前四格，打开背包时显示全部绑定位置供编辑。</summary>
[DefaultExecutionOrder(100)] // HUD在InputManager的LateUpdate复制长按状态之后再切换显示。
public class QuickbarHUD : MonoBehaviour
{
    /// <summary>HUD查询和编辑的玩家背包；在Inspector绑定当前玩家的InventoryManager。</summary>
    public InventoryManager inventory;
    /// <summary>当前玩家的输入代理，提供随身包长按状态和界面提示设备。</summary>
    public InputManager input;
    /// <summary>背包打开时显示的绑定编辑区域，包含主栏十格、随身包六格和编辑提示。</summary>
    public GameObject bindingEditor;
    /// <summary>普通游戏状态显示的四向区域：左手、右手、法术占位和当前道具。</summary>
    public GameObject gameplayDisplay;
    /// <summary>长按E或三角键进入随身包模式时显示的四向区域，松开后隐藏。</summary>
    public GameObject pouchDisplay;
    /// <summary>普通四向区域的左手装备视图，只显示已有装备，不接收换装或卸下操作。</summary>
    public InventorySlotUI leftHandSlot;
    /// <summary>普通四向区域的右手装备视图，只显示已有装备，不接收换装或卸下操作。</summary>
    public InventorySlotUI rightHandSlot;
    /// <summary>普通四向区域下方的道具视图，显示主栏当前选中物品及真实库存总量。</summary>
    public QuickbarSlotUI currentItemSlot;
    /// <summary>当前道具的标题，显示该道具在主栏中的编号。</summary>
    public TMP_Text currentItemLabel;
    /// <summary>长按时显示的随身包前四格，数组按上、下、左、右排列，对应栏内下标0到3。</summary>
    public QuickbarSlotUI[] pouchDisplaySlots;
    /// <summary>主快捷栏视图按栏内下标排列，运行时复制现有格补齐第二排。</summary>
    public QuickbarSlotUI[] quickbarSlots;
    /// <summary>背包打开时用于编辑的随身包六个视图，数组按栏内下标0到5排列。</summary>
    public QuickbarSlotUI[] pouchSlots;
    /// <summary>显示绑定失败的原因或“物品已用完”；提示位于三个显示区域之外，主栏与随身包模式都能看到，可不配置。</summary>
    public TMP_Text bindingFeedback;
    /// <summary>背包底栏的操作提示，显示最近使用设备的按键。</summary>
    [SerializeField] private TMP_Text controlsHint;
    /// <summary>按键提示上方的当前操作说明。</summary>
    private TMP_Text _referenceInstruction;
    /// <summary>实际轮换目标的缩略图，随当前格与绑定记录刷新。</summary>
    private Image _nextQuickbarIcon;
    /// <summary>轮换缩略图的独立格底，没有其他绑定时与图标一起隐藏。</summary>
    private Image _nextQuickbarFrame;
    /// <summary>左上角玩家状态区域根节点，包含大卢恩八角空框、血量条和耐力条。</summary>
    private GameObject _playerStatusGroup;
    /// <summary>左上角法环样式玩家血量条，带延迟金黄残影与末端亮线。</summary>
    private ResourceBarWidget _healthBar;
    /// <summary>左上角法环样式玩家耐力条，带延迟金黄残影与末端亮线。</summary>
    private ResourceBarWidget _staminaBar;
    /// <summary>快捷格、栏标题和背景当前是否显示，底栏提示单独保留。</summary>
    private bool _bindingContentsVisible = true;
    /// <summary>主菜单直接打开了随身包绑定编辑。</summary>
    private bool _pouchEditor;
    /// <summary>随身包编辑格当前是否出现在方向导航中。</summary>
    internal bool ReferencePouchVisible { get; private set; }

    /// <summary>背包编辑区域的快捷格共用右侧固定物品详情；普通四向游戏视图不接收鼠标射线。</summary>
    public TooltipUI tooltip;

    /// <summary>HUD启用时登记绑定、库存、当前道具选择、物品用完提示和装备监听，再读取最新内容；登记监听本身不会执行刷新。</summary>
    private void OnEnable()
    {
        if (inventory.panelUI != null && inventory.panelUI.UsesReferenceLayout)
        {
            CompleteMainQuickbar();
            if (_playerStatusGroup == null) ConfigureGameplayAppearance();
        }
        foreach (QuickbarSlotUI view in quickbarSlots) view.BindTooltip(tooltip);
        foreach (QuickbarSlotUI view in pouchSlots) view.BindTooltip(tooltip);
        inventory.OnQuickbarChanged += RefreshSlot;
        inventory.OnInventoryChanged += RefreshAll;
        inventory.OnCurrentQuickbarChanged += RefreshCurrentItem;
        inventory.OnItemDepleted += ShowItemDepleted;
        inventory.OnActiveHandChanged += RefreshHands;
        RefreshAll();
        RefreshHands();
        RefreshVisibility();
        BonfireMenuUI.EnsureCreated(this);
    }

    /// <summary>HUD停用时取消监听，避免停用的画面继续接收数据更新。</summary>
    private void OnDisable()
    {
        inventory.OnQuickbarChanged -= RefreshSlot;
        inventory.OnInventoryChanged -= RefreshAll;
        inventory.OnCurrentQuickbarChanged -= RefreshCurrentItem;
        inventory.OnItemDepleted -= ShowItemDepleted;
        inventory.OnActiveHandChanged -= RefreshHands;
    }

    /// <summary>每帧在界面显示前读取背包开合和已有的长按状态，选择本帧显示的区域；不查询库存数量。</summary>
    private void LateUpdate()
    {
        RefreshVisibility();
        RefreshPlayerStatus();
        if (!inventory.IsInventoryVisible)
        {
            _pouchEditor = false;
            return;
        }
        var panel = inventory.panelUI;
        GameObject focus = EventSystem.current?.currentSelectedGameObject;
        if (panel.UsesReferenceLayout) UpdateReferenceBindingVisibility();
        else SetBindingContentsVisible(!panel.IsCompactDisplay || panel.IsEditingQuickbar ||
            (focus != null && focus.transform.IsChildOf(bindingEditor.transform)));
        if (controlsHint == null) return;
        if (_referenceInstruction != null)
            _referenceInstruction.text = bindingFeedback != null && !string.IsNullOrEmpty(bindingFeedback.text)
                ? bindingFeedback.text : panel.ReferenceInstruction;

        bool gamepad = input.UIPromptSource == InputSource.Gamepad;
        string task = panel.SelectionTask;
        if (task != null)
            controlsHint.text = gamepad ? $"十字键 / 摇杆 选择    × {task}    ○ 取消"
                : $"方向键 选择    E / Enter {task}    Q / Backspace 取消";
        else if (panel.IsChoosingInventorySort)
            controlsHint.text = gamepad ? "十字键 选择顺序    × 确认    ○ 取消" : "方向键 选择顺序    E / Enter / 左键 确认    Q / Backspace 取消";
        else if (gamepad)
            controlsHint.text = panel.IsEquipmentPage && !panel.IsPickingEquipment
                ? "十字键 / 摇杆 选择    × 确认    □ 卸下    ○ 返回    Options 关闭"
                : "十字键 / 摇杆 选择    × 确认" +
                    (panel.CanBrowseInventory ? "    L1 / R1 分类" : "") +
                    (panel.CanSwitchCentralDisplay ? "    □ 详情" : "") +
                    (panel.CanSortInventory ? "    L3 排序" : "") +
                    (panel.CanPageDescription ? "    L2 / R2 说明翻页" : panel.CanPageInventory ? "    L2 / R2 列表翻页" : "") +
                    "    ○ 返回    Options 关闭";
        else if (panel.IsPickingEquipment)
            controlsHint.text = "方向键 选择    E / Enter / 左键 确认    Q / Backspace 返回    Esc 关闭";
        else if (panel.IsEquipmentPage)
            controlsHint.text = "方向键 选择    E / Enter / 左键 确认    R 卸下    右键 菜单    Q / Backspace 返回    Esc 关闭";
        else
            controlsHint.text = "方向键 选择    E/Enter/左键 确认" +
                (panel.CanBrowseInventory ? "    Z/X 分类" : "") +
                (panel.CanSwitchCentralDisplay ? "    R 详情" : "") +
                (panel.CanSortInventory ? "    T 排序" : "") +
                (panel.CanPageDescription ? "    C/V/滚轮 说明翻页" : panel.CanPageInventory ? "    C/V 列表翻页" : "") +
                "    右键 菜单    Q/Backspace 返回    Esc 关闭";

        if (panel.CanSwitchRightSummary) controlsHint.text += gamepad ? "    △ 右栏" : "    F 右栏";
        if (panel.CanSwitchDisplay)
            controlsHint.text += (gamepad ? "    R3 " : "    Y ") + (panel.IsCompactDisplay ? "详细显示" : "简易显示");
    }

    /// <summary>将现有四向格定位到屏幕左下，并在左上显示角色真实生命值。</summary>
    private void ConfigureGameplayAppearance()
    {
        InventoryPageStyle.ConfigureCanvas(GetComponentInParent<CanvasScaler>());
        var offsets = new[] { new Vector2(79f, 0f), new Vector2(79f, 90f), new Vector2(0f, 45f), new Vector2(158f, 45f) };
        foreach (GameObject display in new[] { gameplayDisplay, pouchDisplay })
        {
            InventoryPageStyle.ReferenceRect(display.transform, 41f, -230f, 230f, 209f);
            var rect = (RectTransform)display.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
        }
        var spell = gameplayDisplay.transform.Find("Spell").GetComponent<InventorySlotUI>();
        StyleGameplaySlot(spell, offsets[0], "法术");
        spell.GetComponent<Image>().color = new Color32(145, 145, 139, 148);
        StyleGameplaySlot(currentItemSlot, offsets[1], "");
        StyleGameplaySlot(leftHandSlot, offsets[2], "");
        StyleGameplaySlot(rightHandSlot, offsets[3], "");
        string[] directions = { "↑", "↓", "←", "→" };
        for (int i = 0; i < pouchDisplaySlots.Length; i++)
        {
            var slot = pouchDisplaySlots[i];
            slot.ReferenceEmptyIcon = InventoryPageStyle.EmptyRelief(8);
            StyleGameplaySlot(slot, offsets[i], directions[i]);
        }
        var name = currentItemSlot.itemNameText;
        name.gameObject.SetActive(true);
        InventoryPageStyle.ReferenceRect(name.transform, 2f, 88f, 222f, 25f);
        InventoryPageStyle.ReferenceText(name, 18f);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        currentItemLabel.gameObject.SetActive(true);

        _nextQuickbarFrame = InventoryPageStyle.AddIcon(gameplayDisplay.transform, "NextQuickbarFrame", InventoryPageStyle.SlotSurface, 154f, 139f, 35f, 37f);
        _nextQuickbarFrame.preserveAspect = false;
        _nextQuickbarFrame.color = new Color32(177, 170, 146, 219);
        _nextQuickbarIcon = InventoryPageStyle.AddIcon(_nextQuickbarFrame.transform, "NextQuickbarItem", null, 3f, 3f, 29f, 31f);

        _playerStatusGroup = new GameObject("PlayerStatusBars", typeof(RectTransform));
        _playerStatusGroup.transform.SetParent(transform, false);
        InventoryPageStyle.ReferenceRect(_playerStatusGroup.transform, 0f, 0f, 440f, 110f);

        // 左上角大卢恩八角空框与右方两根斜切端帽状态条按图5比例排列。
        Image runeFrame = InventoryPageStyle.AddIcon(_playerStatusGroup.transform, "GreatRuneFrame", CombatHudStyle.GreatRuneFrame, 41f, 22f, 70f, 70f);
        runeFrame.preserveAspect = false;
        runeFrame.color = Color.white;

        _healthBar = CombatHudStyle.CreatePlayerBar(_playerStatusGroup.transform, "PlayerHealthBar", 116f, 39f, 256f, 12.5f, CombatHudStyle.HealthFill);
        _staminaBar = CombatHudStyle.CreatePlayerBar(_playerStatusGroup.transform, "PlayerStaminaBar", 116f, 55f, 224f, 12.5f, CombatHudStyle.StaminaFill);
        if (bindingFeedback == null) return;
        InventoryPageStyle.ReferenceRect(bindingFeedback.transform, 41f, -260f, 322f, 27f);
        bindingFeedback.rectTransform.anchorMin = bindingFeedback.rectTransform.anchorMax = Vector2.zero;
        InventoryPageStyle.ReferenceText(bindingFeedback, 18f);
        bindingFeedback.color = InventoryPageStyle.MutedText;
    }

    /// <summary>从同一份角色状态管理器刷新左上角血量条与耐力条的主填充和延迟残影。</summary>
    private void RefreshPlayerStatus()
    {
        if (_healthBar == null || _staminaBar == null) return;
        StateManager state = inventory.actorManager != null ? inventory.actorManager.stateManager : null;
        float hpRatio = state != null && state.MaxHP > 0f ? state.HP / state.MaxHP : 0f;
        float staminaRatio = state != null && state.MaxStamina > 0f ? state.Stamina / state.MaxStamina : 0f;
        float dt = Time.deltaTime;
        _healthBar.UpdateRatio(hpRatio, dt);
        _staminaBar.UpdateRatio(staminaRatio, dt);
    }

    /// <summary>战斗格显示真实图标和数量，细边和方向文字不接收鼠标事件。</summary>
    private static void StyleGameplaySlot(InventorySlotUI view, Vector2 offset, string direction)
    {
        InventoryPageStyle.ReferenceRect(view.transform, offset.x, offset.y, 73f, 86f);
        var image = view.GetComponent<Image>();
        image.sprite = InventoryPageStyle.SlotSurface;
        image.type = Image.Type.Simple;
        image.color = new Color32(228, 221, 203, 221);
        image.raycastTarget = false;
        view.itemNameText.gameObject.SetActive(false);
        InventoryPageStyle.ReferenceRect(view.iconImage.transform, 6f, 5f, 61f, 73f);
        view.iconImage.preserveAspect = true;
        InventoryPageStyle.ReferenceRect(view.countText.transform, 31f, 64f, 36f, 18f);
        InventoryPageStyle.ReferenceText(view.countText, 16f, TextAlignmentOptions.BottomRight);
        var hint = view.transform.Find("DirectionLabel").GetComponent<TMP_Text>();
        hint.text = direction;
        InventoryPageStyle.ReferenceRect(hint.transform, 4f, 3f, 62f, 17f);
        InventoryPageStyle.ReferenceText(hint, 12f);
        hint.color = InventoryPageStyle.MutedText;
        hint.gameObject.SetActive(!string.IsNullOrEmpty(direction));
        for (int y = 1; y < 86; y += 83)
        {
            Image line = InventoryPageStyle.AddIcon(view.transform, "HudRim", InventoryPageStyle.MenuBand, 3f, y, 67f, 1.4f);
            line.preserveAspect = false;
            line.color = new Color32(167, 148, 108, 170);
        }
    }

    /// <summary>用现有格子的资源和确认入口补齐十个独立的道具位置。</summary>
    private void CompleteMainQuickbar()
    {
        int existingCount = quickbarSlots.Length;
        if (existingCount >= InventoryManager.MainQuickbarSlotCount) return;

        System.Array.Resize(ref quickbarSlots, InventoryManager.MainQuickbarSlotCount);
        QuickbarSlotUI template = quickbarSlots[0];
        for (int index = existingCount; index < quickbarSlots.Length; index++)
        {
            QuickbarSlotUI view = Instantiate(template, template.transform.parent, false);
            view.name = $"Main {index + 1}";
            view.slotIndex = index;
            var number = view.transform.Find("DirectionLabel")?.GetComponent<TMP_Text>();
            if (number != null) number.text = (index + 1).ToString();
            Button button = view.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(view.ConfirmSelection);
            quickbarSlots[index] = view;
        }
    }

    /// <summary>按参考图布置操作提示与装备页左栏的两排快捷道具。</summary>
    internal void ConfigureReferenceLayout()
    {
        InventoryPageStyle.CenterReferenceColumns((RectTransform)bindingEditor.transform);
        InventoryPageStyle.ReferenceRect(controlsHint.transform, 101f, -46f, 1295f, 33f);
        controlsHint.rectTransform.anchorMin = controlsHint.rectTransform.anchorMax = Vector2.zero;
        InventoryPageStyle.ReferenceText(controlsHint, 18f);
        _referenceInstruction = Instantiate(controlsHint, controlsHint.transform.parent, false);
        _referenceInstruction.name = "InventoryInstruction";
        InventoryPageStyle.ReferenceText(_referenceInstruction, 18f);
        InventoryPageStyle.ReferenceRect(_referenceInstruction.transform, 101f, -81f, 1295f, 30f);
        _referenceInstruction.rectTransform.anchorMin = _referenceInstruction.rectTransform.anchorMax = Vector2.zero;
        foreach (Transform child in bindingEditor.transform)
            if (child != controlsHint.transform && child != _referenceInstruction.transform && child.GetComponent<QuickbarSlotUI>() == null)
                child.gameObject.SetActive(false);
        for (int index = 0; index < quickbarSlots.Length; index++)
        {
            var view = quickbarSlots[index];
            PlaceMainSlot(view, index, 580f);
            InventoryPageStyle.LayoutInventorySlot(view, view.GetComponent<Button>());
        }
        for (int index = 0; index < pouchSlots.Length; index++)
        {
            var view = pouchSlots[index];
            InventoryPageStyle.ReferenceRect(view.transform, 648f + index * 100f, 690f, 94f, 98f);
            InventoryPageStyle.LayoutInventorySlot(view, view.GetComponent<Button>());
        }
        RefreshAll();
    }

    /// <summary>普通装备页显示快捷道具；随身包只在指定的编辑流程中展开。</summary>
    internal void UpdateReferenceBindingVisibility()
    {
        var panel = inventory.panelUI;
        if (!panel.UsesReferenceLayout) return;
        bool equipment = panel.IsEquipmentPage && !panel.IsPickingEquipment;
        bool editing = !panel.IsEquipmentPage && (panel.IsEditingQuickbar || _pouchEditor || panel.IsDraggingConsumable);
        if (ReferencePouchVisible != editing) panel.LayoutReferenceInventory(editing);
        ReferencePouchVisible = editing;
        for (int index = 0; index < quickbarSlots.Length; index++)
        {
            var view = quickbarSlots[index];
            PlaceMainSlot(view, index, equipment ? 580f : 585f);
            view.gameObject.SetActive(equipment || editing);
        }
        foreach (var view in pouchSlots) view.gameObject.SetActive(editing);
    }

    /// <summary>以五列为一排安放主栏；更换页面只调整首排高度。</summary>
    private static void PlaceMainSlot(QuickbarSlotUI view, int index, float top)
    {
        int columns = InventoryManager.MainQuickbarColumns;
        InventoryPageStyle.ReferenceRect(view.transform,
            100f + (index % columns) * 100f, top + (index / columns) * 105f, 94f, 98f);
    }

    /// <summary>从主菜单进入随身包编辑，刷新方向关系后选中指定格。</summary>
    internal void FocusPouchEditor(int index)
    {
        if (inventory.panelUI.UsesReferenceLayout)
        {
            _pouchEditor = true;
            UpdateReferenceBindingVisibility();
            inventory.panelUI.RefreshInventory();
        }
        else SetBindingContentsVisible(true);
        EventSystem.current.SetSelectedGameObject(pouchSlots[index].gameObject);
    }

    /// <summary>简易布局收起快捷栏编辑内容，保留按键提示。打开快捷位置时立即展开。</summary>
    internal void SetBindingContentsVisible(bool visible)
    {
        if (inventory.panelUI.UsesReferenceLayout)
        {
            UpdateReferenceBindingVisibility();
            return;
        }
        if (controlsHint == null || _bindingContentsVisible == visible) return;

        _bindingContentsVisible = visible;
        foreach (Transform child in bindingEditor.transform)
            if (child != controlsHint.transform) child.gameObject.SetActive(visible);
    }

    /// <summary>打开背包或篝火菜单时切换显示：背包编辑显示绑定编辑区，篝火菜单隐藏左下四向格并保留左上血耐条。</summary>
    internal void RefreshVisibility()
    {
        bool editing = inventory.IsInventoryVisible;
        bool bonfireOpen = BonfireMenuUI.Instance != null && BonfireMenuUI.Instance.IsOpen;
        bool showPouch = !inventory.IsOpen && !bonfireOpen && input.PouchMode;
        bindingEditor.SetActive(editing);
        gameplayDisplay.SetActive(!inventory.IsOpen && !bonfireOpen && !showPouch);
        pouchDisplay.SetActive(showPouch);
        if (_playerStatusGroup != null)
        {
            _playerStatusGroup.SetActive(!editing);
            if (bindingFeedback != null) bindingFeedback.enabled = !inventory.IsOpen && !bonfireOpen;
        }
    }

    /// <summary>进入换装选择时停用快捷格按钮，离开选择后恢复鼠标与手柄焦点。</summary>
    internal void SetBindingButtonsEnabled(bool enabled)
    {
        foreach (var slot in quickbarSlots) slot.GetComponent<UnityEngine.UI.Button>().interactable = enabled;
        foreach (var slot in pouchSlots) slot.GetComponent<UnityEngine.UI.Button>().interactable = enabled;
    }

    /// <summary>快捷格调用本方法请求绑定或解绑；管理器检查背包开合、类型和存量，成功后由绑定事件刷新显示。</summary>
    public void BindSlot(QuickUseBarType barType, int index, ItemData item)
    {
        if (inventory.panelUI.IsPickingEquipment) return;
        bool bound = barType == QuickUseBarType.Main ? inventory.BindQuickbar(index, item) : inventory.BindPouch(index, item);
        if (bindingFeedback != null)
            bindingFeedback.text = bound ? string.Empty : "请打开背包，只能绑定库存中的消耗品。";
    }

    /// <summary>HUD根据栏类型和栏内下标刷新一个快捷格，显示该格绑定的物品和背包里的总数量。</summary>
    public void RefreshSlot(QuickUseBarType barType, int index)
    {
        // barType为Main时查询主快捷栏，否则查询随身包；index是该栏内的格子下标，不是背包下标。
        // item只表示这个快捷格绑定了哪种物品，不保存数量；没有绑定时为null。
        ItemData item = barType == QuickUseBarType.Main ? inventory.GetQuickbarSlot(index) : inventory.GetPouchSlot(index);

        // HUD从对应的视图数组中取出同一下标的格子，确定这次更新屏幕上的哪个位置。
        QuickbarSlotUI[] views = barType == QuickUseBarType.Main ? quickbarSlots : pouchSlots;

        // GetItemCount查询这种物品在整个背包里的总数量，RenderBinding把物品和数量显示到这个快捷格。
        // 多个快捷格绑定同一种物品时，它们显示同一份库存总量，不各自保存一份数量。
        if (index < views.Length) views[index].RenderBinding(item, inventory.GetItemCount(item));

        // 同一个绑定也可能显示在游戏画面中：主栏只显示当前道具，随身包只显示有方向键的前四格。
        if (barType == QuickUseBarType.Main)
        {
            if (index == inventory.CurrentQuickbarIndex) RefreshCurrentItem();
            else RefreshNextQuickbarItem();
        }
        if (barType == QuickUseBarType.Pouch && index < pouchDisplaySlots.Length)
            pouchDisplaySlots[index].RenderBinding(item, inventory.GetItemCount(item));
    }

    /// <summary>玩家使用的绑定物品已经没有库存时，在主栏和随身包共用的提示位置显示“物品已用完”。</summary>
    private void ShowItemDepleted()
    {
        if (bindingFeedback != null) bindingFeedback.text = "物品已用完";
    }

    /// <summary>主栏轮换或当前绑定变化后，刷新普通四向区域下方的道具名称、数量和位置编号。</summary>
    private void RefreshCurrentItem()
    {
        ItemData item = inventory.GetQuickbarSlot(inventory.CurrentQuickbarIndex);
        currentItemSlot.RenderBinding(item, inventory.GetItemCount(item));
        currentItemLabel.text = (_nextQuickbarIcon == null ? "道具 " : "") +
            $"{inventory.CurrentQuickbarIndex + 1}/{InventoryManager.MainQuickbarSlotCount}";
        RefreshNextQuickbarItem();
        // 选择或库存刷新后清除上一次使用提示；道具标题始终显示主栏位置编号。
        if (bindingFeedback != null) bindingFeedback.text = string.Empty;
    }

    /// <summary>缩略图跟随实际轮换规则，空位和只有一处绑定时隐藏。</summary>
    private void RefreshNextQuickbarItem()
    {
        if (_nextQuickbarIcon == null) return;
        int next = inventory.GetNextQuickbarIndex();
        _nextQuickbarIcon.sprite = next >= 0 ? inventory.GetQuickbarSlot(next)?.icon : null;
        _nextQuickbarIcon.enabled = _nextQuickbarIcon.sprite != null;
        _nextQuickbarFrame.enabled = _nextQuickbarIcon.enabled;
    }

    /// <summary>装备变化或HUD启用时，读取左右手的真实装备记录并刷新普通四向区域；法术暂时只显示占位。</summary>
    private void RefreshHands()
    {
        leftHandSlot.Render(inventory.GetHeldWeapon("L"), 1);
        rightHandSlot.Render(inventory.GetHeldWeapon("R"), 1);
    }

    /// <summary>库存变化或HUD启用时刷新两栏数量；不修改绑定，也不发送绑定变化事件。</summary>
    private void RefreshAll()
    {
        for (int i = 0; i < quickbarSlots.Length; i++) RefreshSlot(QuickUseBarType.Main, i);
        for (int i = 0; i < pouchSlots.Length; i++) RefreshSlot(QuickUseBarType.Pouch, i);
    }
}
