using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>负责在玩家靠近场景篝火时显示底部交互提示条，并在与篝火交互后呈现与项目现有UI风格一致的篝火休息及传送菜单。</summary>
public sealed class BonfireMenuUI : MonoBehaviour
{
    /// <summary>当前关卡HUD上激活的唯一篝火界面组件实例。</summary>
    public static BonfireMenuUI Instance { get; private set; }

    /// <summary>篝火休息与传送菜单当前是否处于打开暂停状态。</summary>
    public bool IsOpen { get; private set; }

    /// <summary>最近一次打开或关闭篝火菜单的帧号，防止同一帧按键重复触发局内交互或菜单关闭。</summary>
    public int LastToggleFrame { get; private set; } = -1;

    /// <summary>所属快捷栏HUD引用，用于读取画布根节点、输入设备提示类型及玩家引用。</summary>
    private QuickbarHUD _ownerHud;

    /// <summary>玩家走近篝火触发圈时在屏幕下方居中浮现的交互提示条根节点。</summary>
    private GameObject _promptBar;

    /// <summary>底部交互提示条内的说明文字（例如“E ：点燃篝火”或“E ：在篝火旁休息”）。</summary>
    private TMP_Text _promptText;

    /// <summary>打开篝火菜单时覆盖在画布上的1600×900居中设计容器根节点。</summary>
    private GameObject _menuRoot;

    /// <summary>铺满整个窗口宽度的左右暗角透景遮罩图像。</summary>
    private RectTransform _fullScreenShade;

    /// <summary>左侧篝火标题横带中的当前篝火中文名称文本。</summary>
    private TMP_Text _bonfireTitleText;

    /// <summary>左侧“在篝火旁休息”“传送”“离开”三个主功能按钮。</summary>
    private Button[] _primaryButtons;

    /// <summary>点击“传送”后在左侧主列旁展开的目标篝火选择子窗口根节点。</summary>
    private GameObject _teleportSubPanel;

    /// <summary>传送子窗口内对应三座正式篝火的选项按钮数组。</summary>
    private Button[] _teleportButtons;

    /// <summary>传送子窗口内每个选项按钮对应的标题文本组件。</summary>
    private TMP_Text[] _teleportLabels;

    /// <summary>传送子窗口内每个选项按钮对应的固定篝火编号。</summary>
    private string[] _teleportBonfireIds;

    /// <summary>右下角显示当前聚焦项说明与键鼠或手柄按键提示的文本组件。</summary>
    private TMP_Text _helpText;

    /// <summary>本次交互对应的场景篝火事件触发器。</summary>
    private EventCasterManager _activeBonfire;

    /// <summary>打开篝火菜单前保存的时间缩放值，关闭菜单时恢复。</summary>
    private float _timeScaleBeforeOpen = 1f;

    /// <summary>打开篝火菜单前保存的角色普通输入开关值，关闭菜单时恢复。</summary>
    private bool _inputEnabledBeforeOpen = true;

    /// <summary>打开篝火菜单前保存的鼠标锁定状态，关闭菜单时恢复。</summary>
    private CursorLockMode _cursorLockBeforeOpen = CursorLockMode.Locked;

    /// <summary>打开篝火菜单前保存的鼠标可见状态，关闭菜单时恢复。</summary>
    private bool _cursorVisibleBeforeOpen;

    /// <summary>打开篝火菜单时锁定的玩家控制器引用，关闭时通过该引用恢复普通操作。</summary>
    private ActorController _pausedActor;

    /// <summary>打开篝火菜单时锁定的输入管理器引用。</summary>
    private InputManager _pausedInput;

    /// <summary>记录当前焦点所在的菜单按钮，防止空白点击丢失键盘和手柄焦点。</summary>
    private GameObject _lastSelected;

    /// <summary>在指定快捷栏HUD上按需挂载并初始化篝火底部交互提示条与篝火休息传送菜单。</summary>
    public static void EnsureCreated(QuickbarHUD ownerHud)
    {
        if (ownerHud == null) return;
        BonfireMenuUI existing = ownerHud.GetComponent<BonfireMenuUI>();
        if (existing == null)
            existing = ownerHud.gameObject.AddComponent<BonfireMenuUI>();
        existing.Initialize(ownerHud);
    }

    /// <summary>构建屏幕下方居中交互提示条与1600×900逻辑坐标的篝火休息及传送界面。</summary>
    private void Initialize(QuickbarHUD ownerHud)
    {
        Instance = this;
        _ownerHud = ownerHud;
        if (_menuRoot != null) return;

        Canvas rootCanvas = ownerHud.GetComponentInParent<Canvas>();
        Transform canvasTransform = rootCanvas != null ? rootCanvas.transform : ownerHud.transform;

        BuildBottomPromptBar(canvasTransform);
        BuildBonfireMenuOverlay(canvasTransform);
    }

    /// <summary>构建与背包弹窗同款CreatePopupSurface暗底和SimSun宋体的屏幕底部居中交互提示条。</summary>
    private void BuildBottomPromptBar(Transform canvasParent)
    {
        GameObject container = new GameObject("BonfirePromptContainer", typeof(RectTransform));
        container.transform.SetParent(canvasParent, false);
        InventoryPageStyle.CenterReferenceColumns((RectTransform)container.transform);

        _promptBar = new GameObject("BonfirePromptBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _promptBar.transform.SetParent(container.transform, false);
        InventoryPageStyle.ReferenceRect(_promptBar.transform, 630f, 804f, 340f, 46f);
        InventoryPageStyle.StylePopup(_promptBar, confirmation: false);
        _promptBar.GetComponent<Image>().raycastTarget = false;

        GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(_promptBar.transform, false);
        InventoryPageStyle.ReferenceRect(labelObj.transform, 0f, 0f, 340f, 46f);
        _promptText = labelObj.GetComponent<TextMeshProUGUI>();
        InventoryPageStyle.ReferenceText(_promptText, 20f, TextAlignmentOptions.Center);
        _promptText.raycastTarget = false;

        _promptBar.SetActive(false);
    }

    /// <summary>构建与MainMenuUI及背包排序子窗口完全同风格的篝火休息与传送覆盖层。</summary>
    private void BuildBonfireMenuOverlay(Transform canvasParent)
    {
        _menuRoot = new GameObject("BonfireMenuOverlay", typeof(RectTransform));
        _menuRoot.transform.SetParent(canvasParent, false);
        RectTransform rootRect = (RectTransform)_menuRoot.transform;
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        // 全屏左右暗角遮罩，超宽屏下同样铺满两侧并留出中央篝火画面。
        GameObject shadeObj = new GameObject("Shade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        shadeObj.transform.SetParent(_menuRoot.transform, false);
        _fullScreenShade = (RectTransform)shadeObj.transform;
        _fullScreenShade.anchorMin = Vector2.zero;
        _fullScreenShade.anchorMax = Vector2.one;
        _fullScreenShade.offsetMin = Vector2.zero;
        _fullScreenShade.offsetMax = Vector2.zero;
        InventoryPageStyle.StyleMainMenuShade(shadeObj.GetComponent<Image>());

        // 居中1600×900参考排版区。
        GameObject columnRoot = new GameObject("ReferenceArea", typeof(RectTransform));
        columnRoot.transform.SetParent(_menuRoot.transform, false);
        InventoryPageStyle.CenterReferenceColumns((RectTransform)columnRoot.transform);

        // 左上方篝火名称横带（位于左上角血量与耐力条下方，互不遮挡）。
        Image titleBand = InventoryPageStyle.AddIcon(columnRoot.transform, "BonfireTitleBand", InventoryPageStyle.HeaderBand, 43f, 102f, 420f, 52f);
        titleBand.preserveAspect = false;
        Image iconFrame = InventoryPageStyle.AddIcon(columnRoot.transform, "BonfireEmblemFrame", InventoryPageStyle.DetailFrame, 43f, 105f, 44f, 46f);
        iconFrame.preserveAspect = false;
        InventoryPageStyle.AddIcon(columnRoot.transform, "BonfireEmblem", InventoryPageStyle.Emblem(6), 47f, 109f, 36f, 38f);

        GameObject titleObj = new GameObject("BonfireTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(columnRoot.transform, false);
        InventoryPageStyle.ReferenceRect(titleObj.transform, 100f, 104f, 350f, 48f);
        _bonfireTitleText = titleObj.GetComponent<TextMeshProUGUI>();
        InventoryPageStyle.ReferenceText(_bonfireTitleText, 23f, TextAlignmentOptions.MidlineLeft);
        _bonfireTitleText.raycastTarget = false;

        // 左侧三项主按钮（复用MainMenuUI同款SlotSurface + 原创徽记 + HeaderBand）。
        string[] primaryNames = { "在篝火旁休息", "传送", "离开" };
        int[] emblemIndices = { 3, 6, 2 };
        _primaryButtons = new Button[3];
        for (int i = 0; i < 3; i++)
        {
            _primaryButtons[i] = CreateMainMenuEntryButton(columnRoot.transform, "Entry" + i, primaryNames[i], emblemIndices[i], 43f, 184f + i * 80f);
        }

        _primaryButtons[0].onClick.AddListener(OnRestClicked);
        _primaryButtons[1].onClick.AddListener(OnOpenTeleportSubMenu);
        _primaryButtons[2].onClick.AddListener(CloseMenu);

        for (int i = 0; i < 3; i++)
        {
            SetExplicitNavigation(
                _primaryButtons[i],
                up: i > 0 ? _primaryButtons[i - 1] : null,
                down: i < 2 ? _primaryButtons[i + 1] : null,
                left: null,
                right: null);
        }

        // 右侧紧邻展开的目标篝火选择子窗口（复用背包排序窗口同款StylePopup + StyleMenuRows）。
        _teleportSubPanel = new GameObject("TeleportSubPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _teleportSubPanel.transform.SetParent(columnRoot.transform, false);
        InventoryPageStyle.ReferenceRect(_teleportSubPanel.transform, 308f, 176f, 304f, 248f);
        InventoryPageStyle.StylePopup(_teleportSubPanel, confirmation: false);

        GameObject subHeadingObj = new GameObject("SubHeading", typeof(RectTransform), typeof(TextMeshProUGUI));
        subHeadingObj.transform.SetParent(_teleportSubPanel.transform, false);
        InventoryPageStyle.ReferenceRect(subHeadingObj.transform, 0f, 14f, 304f, 32f);
        TMP_Text subHeading = subHeadingObj.GetComponent<TextMeshProUGUI>();
        subHeading.text = "选择目标篝火";
        InventoryPageStyle.ReferenceText(subHeading, 19f, TextAlignmentOptions.Center);
        subHeading.raycastTarget = false;

        int bonfireCount = BonfireCatalog.Entries.Length;
        _teleportButtons = new Button[bonfireCount];
        _teleportLabels = new TMP_Text[bonfireCount];
        _teleportBonfireIds = new string[bonfireCount];

        for (int i = 0; i < bonfireCount; i++)
        {
            int capturedIndex = i;
            _teleportBonfireIds[i] = BonfireCatalog.Entries[i].Id;

            GameObject rowObj = new GameObject("BonfireOption_" + _teleportBonfireIds[i], typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            rowObj.transform.SetParent(_teleportSubPanel.transform, false);
            InventoryPageStyle.ReferenceRect(rowObj.transform, 22f, 58f + i * 56f, 260f, 44f);

            Button rowBtn = rowObj.GetComponent<Button>();
            rowBtn.onClick.AddListener(() => OnConfirmTeleportTarget(capturedIndex));
            AttachFocusOnPointerEnter(rowBtn);
            _teleportButtons[i] = rowBtn;

            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(rowObj.transform, false);
            InventoryPageStyle.ReferenceRect(labelObj.transform, 8f, 0f, 244f, 44f);
            TMP_Text rowText = labelObj.GetComponent<TextMeshProUGUI>();
            rowText.text = BonfireCatalog.Entries[i].DisplayName;
            InventoryPageStyle.ReferenceText(rowText, 19f, TextAlignmentOptions.Center);
            rowText.raycastTarget = false;
            _teleportLabels[i] = rowText;
        }

        InventoryPageStyle.StyleMenuRows(_teleportSubPanel, destructive: null);
        _teleportSubPanel.SetActive(false);

        // 右下角操作说明与按键提示（与MainMenuUI完全一致的双行右对齐格式）。
        GameObject helpObj = new GameObject("HelpText", typeof(RectTransform), typeof(TextMeshProUGUI));
        helpObj.transform.SetParent(columnRoot.transform, false);
        InventoryPageStyle.ReferenceRect(helpObj.transform, 985f, 797f, 575f, 72f);
        _helpText = helpObj.GetComponent<TextMeshProUGUI>();
        InventoryPageStyle.ReferenceText(_helpText, 18f, TextAlignmentOptions.TopRight);
        _helpText.raycastTarget = false;

        _menuRoot.SetActive(false);
    }

    /// <summary>创建一个与MainMenuUI样式一致的带左侧铜质浮雕框与右侧渐隐横带的菜单按钮。</summary>
    private static Button CreateMainMenuEntryButton(Transform parent, string name, string caption, int emblemIndex, float x, float y)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(btnObj.transform, x, y, 246f, 60f);

        Image bg = btnObj.GetComponent<Image>();
        bg.sprite = InventoryPageStyle.HeaderBand;
        bg.type = Image.Type.Simple;

        Button button = btnObj.GetComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color32(255, 255, 255, 72);
        colors.highlightedColor = new Color32(221, 199, 155, 168);
        colors.selectedColor = new Color32(245, 222, 178, 238);
        colors.pressedColor = colors.selectedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.055f;
        button.colors = colors;

        InventoryPageStyle.AddIcon(btnObj.transform, "EmblemFrame", InventoryPageStyle.SlotSurface, 0f, 0f, 60f, 60f);
        InventoryPageStyle.AddIcon(btnObj.transform, "Emblem", InventoryPageStyle.Emblem(emblemIndex), -4f, -4f, 68f, 68f);

        GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(btnObj.transform, false);
        InventoryPageStyle.ReferenceRect(titleObj.transform, 73f, 0f, 170f, 60f);
        TMP_Text title = titleObj.GetComponent<TextMeshProUGUI>();
        title.text = caption;
        InventoryPageStyle.ReferenceText(title, 22f, TextAlignmentOptions.MidlineLeft);
        title.raycastTarget = false;

        AttachFocusOnPointerEnter(button);
        return button;
    }

    /// <summary>当鼠标真实移动滑入按钮时同步EventSystem选中焦点，静止光标不抢夺键盘和手柄焦点。</summary>
    private static void AttachFocusOnPointerEnter(Button button)
    {
        EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
        EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(data =>
        {
            if (button.interactable && data is ExtendedPointerEventData { device: Mouse } pointer && pointer.IsPointerMoving())
                EventSystem.current.SetSelectedGameObject(button.gameObject, data);
        });
        trigger.triggers.Add(enter);
    }

    /// <summary>为按钮显式指定上下左右四个方向的导航目标，防止焦点跳出当前活动列。</summary>
    private static void SetExplicitNavigation(Button button, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };
    }

    /// <summary>玩家与场景篝火交互时由ActorManager调用：冻结周围敌人与角色普通动作，显示当前篝火菜单。</summary>
    public void OpenForBonfire(EventCasterManager bonfireCaster)
    {
        if (IsOpen || bonfireCaster == null || _ownerHud == null || _ownerHud.inventory == null) return;
        ActorManager player = _ownerHud.inventory.actorManager;
        if (player == null || player.actorController == null) return;

        _activeBonfire = bonfireCaster;
        _pausedActor = player.actorController;
        _pausedInput = _pausedActor.PI as InputManager;

        _timeScaleBeforeOpen = Time.timeScale > 0f ? Time.timeScale : 1f;
        _inputEnabledBeforeOpen = _pausedInput != null && _pausedInput.inputEnabled;
        _cursorLockBeforeOpen = Cursor.lockState;
        _cursorVisibleBeforeOpen = Cursor.visible;

        Time.timeScale = 0f;
        if (_pausedInput != null)
            _pausedInput.inputEnabled = false;
        _pausedActor.ResetGameplayForInventory();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        string displayName = ResolveBonfireName(bonfireCaster);
        _bonfireTitleText.text = "篝火 · " + displayName;

        IsOpen = true;
        LastToggleFrame = Time.frameCount;
        if (_promptBar != null) _promptBar.SetActive(false);
        _teleportSubPanel.SetActive(false);
        _menuRoot.SetActive(true);
        _menuRoot.transform.SetAsLastSibling();
        _ownerHud.RefreshVisibility();

        _lastSelected = _primaryButtons[0].gameObject;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_primaryButtons[0].gameObject);
    }

    /// <summary>处理Q、Backspace或手柄圆圈键的逐级返回请求：若传送子列表正在展开则先收起子列表，否则关闭整个篝火菜单。</summary>
    public void HandleBackRequest()
    {
        if (!IsOpen) return;
        if (_teleportSubPanel != null && _teleportSubPanel.activeSelf)
        {
            _teleportSubPanel.SetActive(false);
            _lastSelected = _primaryButtons[1].gameObject;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_primaryButtons[1].gameObject);
            return;
        }
        CloseMenu();
    }

    /// <summary>关闭篝火菜单并恢复打开前的时间流速、光标锁定与玩家普通输入。</summary>
    public void CloseMenu()
    {
        if (!IsOpen) return;

        IsOpen = false;
        LastToggleFrame = Time.frameCount;
        _teleportSubPanel.SetActive(false);
        _menuRoot.SetActive(false);
        if (_ownerHud != null)
            _ownerHud.RefreshVisibility();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_pausedActor != null)
            _pausedActor.ResetGameplayForInventory();
        if (_pausedInput != null && (_pausedActor == null || !_pausedActor.IsDead))
            _pausedInput.inputEnabled = _inputEnabledBeforeOpen;

        Time.timeScale = _timeScaleBeforeOpen;
        Cursor.lockState = _cursorLockBeforeOpen;
        Cursor.visible = _cursorVisibleBeforeOpen;
        _activeBonfire = null;
    }

    /// <summary>点击“在篝火旁休息”：先解除篝火菜单暂停，再交由SaveGameManager回满状态、记录复活点并刷新场景敌人。</summary>
    private void OnRestClicked()
    {
        EventCasterManager target = _activeBonfire;
        CloseMenu();
        if (target != null && SaveGameManager.Instance != null)
            SaveGameManager.Instance.RestAtBonfire(target.bonfireId, target.checkpointSpawnPoint);
    }

    /// <summary>点击“传送”：刷新当前存档各座篝火的点燃状态，展开右侧目标选择子窗口并将焦点移入首个可传送目标。</summary>
    private void OnOpenTeleportSubMenu()
    {
        if (_activeBonfire == null) return;

        string currentId = _activeBonfire.bonfireId;
        var navigableButtons = new List<Button>();

        for (int i = 0; i < BonfireCatalog.Entries.Length; i++)
        {
            BonfireCatalog.BonfireEntry entry = BonfireCatalog.Entries[i];
            bool isCurrent = entry.Id == currentId;
            bool isLit = isCurrent || (SaveGameManager.Instance != null && SaveGameManager.Instance.IsBonfireLit(entry.Id));

            Button btn = _teleportButtons[i];
            TMP_Text label = _teleportLabels[i];

            if (isCurrent)
            {
                label.text = entry.DisplayName + "（当前）";
                label.color = InventoryPageStyle.MutedText;
                btn.interactable = false;
            }
            else if (isLit)
            {
                label.text = entry.DisplayName;
                label.color = InventoryPageStyle.Text;
                btn.interactable = true;
                navigableButtons.Add(btn);
            }
            else
            {
                label.text = entry.DisplayName + "（未点燃）";
                label.color = new Color32(142, 131, 108, 175);
                btn.interactable = false;
            }
        }

        // 将所有可交互的目标篝火按上下顺序连成显式导航链，按左键可退回主菜单“传送”按钮。
        for (int i = 0; i < navigableButtons.Count; i++)
        {
            SetExplicitNavigation(
                navigableButtons[i],
                up: i > 0 ? navigableButtons[i - 1] : null,
                down: i < navigableButtons.Count - 1 ? navigableButtons[i + 1] : null,
                left: _primaryButtons[1],
                right: null);
        }

        SetExplicitNavigation(
            _primaryButtons[1],
            up: _primaryButtons[0],
            down: _primaryButtons[2],
            left: null,
            right: navigableButtons.Count > 0 ? navigableButtons[0] : null);

        _teleportSubPanel.SetActive(true);
        if (navigableButtons.Count > 0 && EventSystem.current != null)
        {
            _lastSelected = navigableButtons[0].gameObject;
            EventSystem.current.SetSelectedGameObject(navigableButtons[0].gameObject);
        }
    }

    /// <summary>在传送子列表中确认某座已点燃的目标篝火后，关闭菜单并交由SaveGameManager执行传送与自动保存。</summary>
    private void OnConfirmTeleportTarget(int entryIndex)
    {
        if (entryIndex < 0 || entryIndex >= _teleportBonfireIds.Length) return;
        string targetId = _teleportBonfireIds[entryIndex];
        if (_activeBonfire != null && targetId == _activeBonfire.bonfireId) return;
        if (SaveGameManager.Instance == null || !SaveGameManager.Instance.IsBonfireLit(targetId)) return;

        CloseMenu();
        SaveGameManager.Instance.TeleportToBonfire(targetId);
    }

    /// <summary>每帧更新屏幕下方篝火交互提示条的显隐，并在篝火菜单打开期间维护按钮焦点与右下角按键提示。</summary>
    private void LateUpdate()
    {
        if (_ownerHud == null || _ownerHud.inventory == null) return;

        if (IsOpen)
        {
            if (_promptBar != null && _promptBar.activeSelf)
                _promptBar.SetActive(false);
            RefreshOpenMenuFocusAndHelp();
            return;
        }

        RefreshBottomInteractionPrompt();
    }

    /// <summary>篝火菜单打开时保持有效按钮焦点，并根据当前选中按钮和输入设备刷新右下角双行说明文字。</summary>
    private void RefreshOpenMenuFocusAndHelp()
    {
        if (EventSystem.current != null)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(_menuRoot.transform))
            {
                _lastSelected = selected;
            }
            else if (_lastSelected != null && _lastSelected.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(_lastSelected);
                selected = _lastSelected;
            }

            string detailLine = "回满生命值与耐力，记录复活点并刷新区域敌人";
            if (selected == _primaryButtons[1].gameObject)
            {
                detailLine = "在当前存档已经点燃的篝火之间直接传送";
            }
            else if (selected == _primaryButtons[2].gameObject)
            {
                detailLine = "关闭篝火菜单，继续探索当前区域";
            }
            else if (selected != null)
            {
                for (int i = 0; i < _teleportButtons.Length; i++)
                {
                    if (selected == _teleportButtons[i].gameObject)
                    {
                        BonfireCatalog.BonfireEntry entry = BonfireCatalog.Entries[i];
                        detailLine = $"{entry.DisplayName} · 传送至{entry.Description}";
                        break;
                    }
                }
            }

            bool gamepad = _ownerHud.input != null && _ownerHud.input.UIPromptSource == InputSource.Gamepad;
            string controls = gamepad
                ? "十字键 / 摇杆 选择    × 确认    ○ 返回    Options 离开"
                : "方向键 选择    E / Enter / 左键 确认    Q / Esc 离开";
            _helpText.text = $"<color=#D9C69E>{detailLine}</color>\n{controls}";
        }
    }

    /// <summary>在普通游玩状态下检测玩家交互范围内优先级最高的目标是否为篝火，动态显示“点燃篝火”或“在篝火旁休息”提示条。</summary>
    private void RefreshBottomInteractionPrompt()
    {
        if (_promptBar == null) return;

        InventoryManager inv = _ownerHud.inventory;
        ActorManager player = inv.actorManager;
        bool canShow = !inv.IsOpen &&
                       (SaveGameManager.Instance == null || !SaveGameManager.Instance.IsTransitioning) &&
                       Time.timeScale > 0f &&
                       player != null &&
                       player.interactionManager != null &&
                       player.actorController != null &&
                       player.actorController.CanProcessActions();

        EventCasterManager bonfireEvt = null;
        if (canShow)
        {
            EventCasterManager topEvt = player.interactionManager.FindHighestPriorityEvent();
            if (topEvt != null && topEvt.EventName == "Checkpoint" && !string.IsNullOrEmpty(topEvt.bonfireId))
                bonfireEvt = topEvt;
        }

        if (bonfireEvt == null)
        {
            if (_promptBar.activeSelf) _promptBar.SetActive(false);
            return;
        }

        bool isLit = SaveGameManager.Instance != null && SaveGameManager.Instance.IsBonfireLit(bonfireEvt.bonfireId);
        bool gamepad = _ownerHud.input != null && _ownerHud.input.UIPromptSource == InputSource.Gamepad;
        string keyLabel = gamepad ? "△" : "E";
        _promptText.text = isLit ? $"{keyLabel} ：在篝火旁休息" : $"{keyLabel} ：点燃篝火";

        if (!_promptBar.activeSelf)
            _promptBar.SetActive(true);
    }

    /// <summary>优先取场景篝火实例配置的显示名，为空时从BonfireCatalog查询标准中文名称。</summary>
    private static string ResolveBonfireName(EventCasterManager bonfireCaster)
    {
        if (bonfireCaster == null) return "篝火";
        if (!string.IsNullOrEmpty(bonfireCaster.bonfireDisplayName))
            return bonfireCaster.bonfireDisplayName;
        if (BonfireCatalog.TryGetById(bonfireCaster.bonfireId, out BonfireCatalog.BonfireEntry entry))
            return entry.DisplayName;
        return "灰烬篝火";
    }

    /// <summary>组件销毁时清理动态添加到画布上的篝火界面与底部提示条节点。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (_menuRoot != null)
            Destroy(_menuRoot);
        if (_promptBar != null && _promptBar.transform.parent != null)
            Destroy(_promptBar.transform.parent.gameObject);
    }
}
