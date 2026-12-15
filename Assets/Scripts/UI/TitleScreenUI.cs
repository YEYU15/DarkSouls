using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>驱动《又是类魂》独立入口场景的开始主界面、1600×900三栏多存档读取与新建选槽界面，以及备份恢复、覆盖和删除二次确认弹窗。</summary>
public sealed class TitleScreenUI : MonoBehaviour
{
    /// <summary>区分三栏存档槽位页面当前用于“读取已有存档”还是“选择槽位开启新的游戏”。</summary>
    private enum SlotPageMode
    {
        /// <summary>读取游戏模式：仅有效存档槽可确认进入，空槽不可读取。</summary>
        LoadGame,
        /// <summary>新的游戏模式：空槽直接创建新档，已有记录的槽位先弹出覆盖确认窗。</summary>
        NewGame
    }

    /// <summary>区分二次确认弹窗当前等待玩家确认的具体业务动作。</summary>
    private enum ConfirmActionType
    {
        /// <summary>无待执行确认操作。</summary>
        None,
        /// <summary>正式档损坏后确认从同槽位备份恢复并进入游戏。</summary>
        RecoverFromBackup,
        /// <summary>在已有存档的槽位上确认覆盖并开始新的游戏。</summary>
        OverwriteNewGame,
        /// <summary>确认永久删除当前选定槽位的存档与备份文件。</summary>
        DeleteSlot
    }

    /// <summary>单个存档槽位卡片内部持有的UI控件引用集合。</summary>
    private sealed class SlotCardWidgets
    {
        /// <summary>整张存档卡片的按钮组件。</summary>
        public Button button;
        /// <summary>整张存档卡片的底纹图像。</summary>
        public Image background;
        /// <summary>左侧方形头像格的装备或空槽浮雕图标。</summary>
        public Image portraitIcon;
        /// <summary>卡片主标题文本（例如“存档 1”）。</summary>
        public TMP_Text titleText;
        /// <summary>卡片副标题文本（所在区域与最近篝火，或“空存档槽”）。</summary>
        public TMP_Text subtitleText;
        /// <summary>卡片右上角累计游玩时长文本。</summary>
        public TMP_Text playTimeText;
        /// <summary>卡片右下角当前生命值或状态文本。</summary>
        public TMP_Text statusText;
    }

    /// <summary>中央详情栏单个装备预览方格内部持有的UI控件引用集合。</summary>
    private sealed class GearPreviewWidgets
    {
        /// <summary>装备方格内的物品或空槽浮雕图标。</summary>
        public Image icon;
        /// <summary>手持装备左上角显示的“1 · 持用”角标。</summary>
        public TMP_Text topMarker;
        /// <summary>消耗品右下角显示的库存总数量文本。</summary>
        public TMP_Text countLabel;
    }

    /// <summary>《又是类魂》开始主界面使用的全屏原创螺旋残剑日蚀尖拱背景图。</summary>
    [Header("主界面背景与目录资源")]
    public Sprite titleBackdropSprite;

    /// <summary>用于在标题界面解析存档内武器、防具和原素瓶真实图标的物品目录资产。</summary>
    public ItemCatalog itemCatalog;

    /// <summary>《又是类魂》首页容器（包含背景画、居中四项菜单与底角提示）。</summary>
    private GameObject _titlePage;

    /// <summary>首页居中纵向排列的“继续游戏”“读取游戏”“新的游戏”“退出游戏”四个按钮。</summary>
    private Button[] _titleMenuButtons;

    /// <summary>首页右下角按键操作提示文本。</summary>
    private TMP_Text _titlePromptText;

    /// <summary>三栏多存档读取与新游戏选槽页面根容器。</summary>
    private GameObject _slotPage;

    /// <summary>存档槽页面左上角页头横带标题（“读取游戏”或“新的游戏”）。</summary>
    private TMP_Text _slotPageHeadingText;

    /// <summary>存档槽页面左栏上方的分组小标题。</summary>
    private TMP_Text _leftSubHeadingText;

    /// <summary>存档槽页面左栏上方当前高亮槽位的完整名称。</summary>
    private TMP_Text _leftSelectedHeadingText;

    /// <summary>左栏自上而下排列的三个存档槽位卡片控件数组。</summary>
    private readonly SlotCardWidgets[] _slotCards = new SlotCardWidgets[SaveFile.SlotCount];

    /// <summary>中央详情栏顶部的大标题文本。</summary>
    private TMP_Text _centerTitleText;

    /// <summary>中央详情栏左侧的四行属性标签文本。</summary>
    private TMP_Text _centerMetaLabelsText;

    /// <summary>中央详情栏右侧右对齐的四行属性数值文本。</summary>
    private TMP_Text _centerMetaValuesText;

    /// <summary>中央详情栏右上角双层细边大框背景。</summary>
    private Image _centerBigIconFrame;

    /// <summary>中央详情栏右上角展示代表性胸甲或主手武器的大图标。</summary>
    private Image _centerBigIcon;

    /// <summary>中央详情栏中部2×5排列的十个已穿戴装备与快捷道具预览格。</summary>
    private readonly GearPreviewWidgets[] _gearPreviews = new GearPreviewWidgets[10];

    /// <summary>中央详情栏底部的存档状态与操作说明正文。</summary>
    private TMP_Text _centerNoteText;

    /// <summary>右栏角色生命值与基础攻击标签文本。</summary>
    private TMP_Text _rightStatsLabelsText;

    /// <summary>右栏角色生命值与基础攻击右对齐数值文本。</summary>
    private TMP_Text _rightStatsValuesText;

    /// <summary>右栏分隔线下方装备负重、篝火、宝箱与拉杆进度标签文本。</summary>
    private TMP_Text _rightProgressLabelsText;

    /// <summary>右栏分隔线下方装备负重、篝火、宝箱与拉杆进度右对齐数值文本。</summary>
    private TMP_Text _rightProgressValuesText;

    /// <summary>存档槽页面底栏第一行当前操作说明文本。</summary>
    private TMP_Text _slotBottomInstructionText;

    /// <summary>存档槽页面底栏第二行键鼠或手柄按键提示文本。</summary>
    private TMP_Text _slotBottomControlsText;

    /// <summary>存档槽页面右下角鼠标可点击的“返回”按钮。</summary>
    private Button _slotBackButton;

    /// <summary>二次确认弹窗的全屏半透明黑幕遮罩与弹窗根节点。</summary>
    private GameObject _confirmOverlay;

    /// <summary>二次确认弹窗中央的双行提示文字。</summary>
    private TMP_Text _confirmMessageText;

    /// <summary>二次确认弹窗左侧的“确认”按钮。</summary>
    private Button _confirmYesButton;

    /// <summary>二次确认弹窗右侧的“取消”按钮。</summary>
    private Button _confirmNoButton;

    /// <summary>确认进入关卡后异步加载场景期间显示的全屏黑金加载过渡层。</summary>
    private GameObject _loadingOverlay;

    /// <summary>加载过渡层右下角显示的进度文字。</summary>
    private TMP_Text _loadingText;

    /// <summary>三个槽位最近一次从磁盘扫描得到的完整摘要数组。</summary>
    private readonly SaveSlotSummary[] _summaries = new SaveSlotSummary[SaveFile.SlotCount];

    /// <summary>当前存档槽页面所处的业务模式（读取游戏或新的游戏）。</summary>
    private SlotPageMode _currentSlotMode = SlotPageMode.LoadGame;

    /// <summary>当前在三栏存档页面中高亮选中的槽位下标（0至2）。</summary>
    private int _focusedSlotIndex;

    /// <summary>二次确认弹窗当前绑定的操作类型。</summary>
    private ConfirmActionType _pendingConfirmAction = ConfirmActionType.None;

    /// <summary>二次确认弹窗针对的目标存档槽位下标。</summary>
    private int _pendingConfirmSlotIndex;

    /// <summary>打开二次确认弹窗前选中的按钮对象，取消弹窗后恢复焦点。</summary>
    private GameObject _selectionBeforeConfirm;

    /// <summary>当前菜单界面中记住的最近有效选中按钮，防止点击空白区域丢失键盘与手柄焦点。</summary>
    private GameObject _lastValidSelection;

    /// <summary>最近一次操作界面的输入设备类型，用于切换键鼠或手柄按键提示文本。</summary>
    private InputSource _promptSource = InputSource.Keyboard;

    /// <summary>初始化画布缩放、构建开始主界面、三栏多存档界面与二次确认弹窗，并刷新初始存档状态。</summary>
    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (itemCatalog == null && SaveGameManager.Instance != null)
            itemCatalog = SaveGameManager.Instance.catalog;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            canvas = GetComponent<Canvas>();

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
            InventoryPageStyle.ConfigureCanvas(scaler);

        BuildTitleMainPage(canvas.transform);
        BuildThreeColumnSlotPage(canvas.transform);
        BuildConfirmationModal(canvas.transform);
        BuildLoadingOverlay(canvas.transform);
    }

    /// <summary>启用标题界面时订阅Input System动作变化，以便实时切换键鼠与手柄按键提示。</summary>
    private void OnEnable()
    {
        InputSystem.onActionChange += HandleInputActionChange;
    }

    /// <summary>停用标题界面时取消Input System动作变化订阅。</summary>
    private void OnDisable()
    {
        InputSystem.onActionChange -= HandleInputActionChange;
    }

    /// <summary>首帧读取磁盘存档状态并展示《又是类魂》开始主界面。</summary>
    private void Start()
    {
        if (itemCatalog == null && SaveGameManager.Instance != null)
            itemCatalog = SaveGameManager.Instance.catalog;

        RefreshDiskSummaries();
        ShowTitlePage();
    }

    /// <summary>监听UI输入动作的实际触发设备，自动在键鼠与手柄提示文本之间切换。</summary>
    private void HandleInputActionChange(object obj, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed || obj is not InputAction action) return;
        InputControl ctrl = action.activeControl;
        if (ctrl == null) return;

        if (ctrl.device is Gamepad or Joystick)
            _promptSource = InputSource.Gamepad;
        else if (ctrl.device is Keyboard)
            _promptSource = InputSource.Keyboard;
        else if (ctrl.device is Mouse mouse && ((ctrl is ButtonControl btn && btn.isPressed) || mouse.delta.ReadValue().sqrMagnitude >= 4f))
            _promptSource = InputSource.Keyboard;
    }

    /// <summary>构建《又是类魂》开始主界面：全屏原创残剑日蚀尖拱底图、居中四项渐隐菜单与底角版本及按键提示。</summary>
    private void BuildTitleMainPage(Transform canvasParent)
    {
        _titlePage = new GameObject("TitleMainPage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _titlePage.transform.SetParent(canvasParent, false);
        StretchFullScreen((RectTransform)_titlePage.transform);
        _titlePage.GetComponent<Image>().color = new Color32(5, 5, 4, 255);

        if (titleBackdropSprite != null)
        {
            GameObject artObj = new GameObject("TitleBackdropArtwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter));
            artObj.transform.SetParent(_titlePage.transform, false);
            RectTransform artRect = (RectTransform)artObj.transform;
            artRect.anchorMin = Vector2.zero;
            artRect.anchorMax = Vector2.one;
            artRect.pivot = new Vector2(0.5f, 0.5f);
            artRect.offsetMin = Vector2.zero;
            artRect.offsetMax = Vector2.zero;

            Image artImg = artObj.GetComponent<Image>();
            artImg.sprite = titleBackdropSprite;
            artImg.raycastTarget = false;

            AspectRatioFitter fitter = artObj.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = titleBackdropSprite.rect.width / titleBackdropSprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
        else
        {
            // 未绑定背景图资产时的纯代码标题兜底，防止场景资源缺失导致空白。
            GameObject fallbackCol = CreateCenteredReferenceRoot("FallbackTitleTextRoot", _titlePage.transform);
            TMP_Text fallbackTitle = CreateLabel(fallbackCol.transform, "FallbackTitle", "又 是 类 魂", 500f, 250f, 600f, 80f, 58f, TextAlignmentOptions.Center, InventoryPageStyle.Text);
            fallbackTitle.characterSpacing = 6f;
        }

        GameObject refRoot = CreateCenteredReferenceRoot("TitleReferenceColumns", _titlePage.transform);

        string[] labels = { "继续游戏", "读取游戏", "新的游戏", "退出游戏" };
        _titleMenuButtons = new Button[4];
        for (int i = 0; i < 4; i++)
        {
            _titleMenuButtons[i] = CreateCenteredBandButton(refRoot.transform, "TitleBtn_" + i, labels[i], 610f, 584f + i * 50f, 380f, 42f, 22f);
        }

        _titleMenuButtons[0].onClick.AddListener(OnTitleContinueClicked);
        _titleMenuButtons[1].onClick.AddListener(OnTitleLoadGameClicked);
        _titleMenuButtons[2].onClick.AddListener(OnTitleNewGameClicked);
        _titleMenuButtons[3].onClick.AddListener(OnTitleQuitClicked);

        CreateLabel(refRoot.transform, "VersionText", "App Ver. 1.0", 48f, 842f, 240f, 30f, 16f, TextAlignmentOptions.MidlineLeft, new Color32(166, 152, 122, 220));
        _titlePromptText = CreateLabel(refRoot.transform, "TitleControlsPrompt", "", 960f, 842f, 592f, 30f, 18f, TextAlignmentOptions.MidlineRight, InventoryPageStyle.Text);
    }

    /// <summary>构建与游戏内装备页、背包页1:1一致的1600×900三栏无外框多存档读取与选槽页面。</summary>
    private void BuildThreeColumnSlotPage(Transform canvasParent)
    {
        _slotPage = new GameObject("SlotSelectionPage", typeof(RectTransform));
        _slotPage.transform.SetParent(canvasParent, false);
        StretchFullScreen((RectTransform)_slotPage.transform);

        // 铺满窗口的暗色雾带与灰烬墓地废墟底图（与装备页、背包页完全一致）。
        GameObject shadeObj = new GameObject("FullWindowBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        shadeObj.transform.SetParent(_slotPage.transform, false);
        StretchFullScreen((RectTransform)shadeObj.transform);
        Image backdropImg = shadeObj.GetComponent<Image>();
        backdropImg.sprite = InventoryPageStyle.PanelBackdrop;
        backdropImg.type = Image.Type.Simple;
        backdropImg.color = Color.white;

        Sprite ruins = Resources.Load<Sprite>("EquipmentBackdropRuins");
        if (ruins != null)
        {
            GameObject ruinsObj = new GameObject("EquipmentBackdropRuins", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter));
            ruinsObj.transform.SetParent(shadeObj.transform, false);
            StretchFullScreen((RectTransform)ruinsObj.transform);
            Image ruinsImg = ruinsObj.GetComponent<Image>();
            ruinsImg.sprite = ruins;
            ruinsImg.color = new Color(1f, 1f, 1f, 0.96f);
            ruinsImg.raycastTarget = false;
            AspectRatioFitter fit = ruinsObj.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = ruins.rect.width / ruins.rect.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        GameObject refRoot = CreateCenteredReferenceRoot("ReferenceColumns", _slotPage.transform);

        // 左上角页头横带 + 沙漏徽记（Emblem 7）。
        Image headerBand = InventoryPageStyle.AddIcon(refRoot.transform, "HeaderBand", InventoryPageStyle.HeaderBand, 0f, 17f, 620f, 60f);
        headerBand.preserveAspect = false;
        Image pageFrame = InventoryPageStyle.AddIcon(refRoot.transform, "PageIconFrame", InventoryPageStyle.DetailFrame, 41f, 21f, 49f, 51f);
        pageFrame.preserveAspect = false;
        InventoryPageStyle.AddIcon(refRoot.transform, "PageIcon", InventoryPageStyle.Emblem(7), 46f, 26f, 39f, 41f);
        _slotPageHeadingText = CreateLabel(refRoot.transform, "PageHeading", "读取游戏", 103f, 22f, 360f, 50f, 26f, TextAlignmentOptions.MidlineLeft, InventoryPageStyle.Text);

        // --- 左栏：3个存档槽位卡片 ---
        _leftSubHeadingText = CreateLabel(refRoot.transform, "LeftSubHeading", "存档记录", 40f, 94f, 320f, 26f, 18f, TextAlignmentOptions.TopLeft, InventoryPageStyle.MutedText);
        _leftSelectedHeadingText = CreateLabel(refRoot.transform, "LeftSelectedHeading", "存档 1", 40f, 122f, 520f, 32f, 22f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);

        for (int i = 0; i < SaveFile.SlotCount; i++)
        {
            int capturedSlot = i;
            _slotCards[i] = CreateSlotCard(refRoot.transform, capturedSlot, 40f, 168f + i * 132f, 536f, 116f);
        }

        // --- 中栏（x=620, y=92, w=550，对齐TooltipUI） ---
        GameObject centerCol = new GameObject("CenterDetailsColumn", typeof(RectTransform));
        centerCol.transform.SetParent(refRoot.transform, false);
        InventoryPageStyle.ReferenceRect(centerCol.transform, 620f, 92f, 550f, 705f);

        _centerTitleText = CreateLabel(centerCol.transform, "SlotDetailTitle", "存档 1", 0f, 0f, 390f, 36f, 24f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);
        InventoryPageStyle.AddDivider(centerCol.transform, 11f, 34f, 168f);
        _centerMetaLabelsText = CreateLabel(centerCol.transform, "MetaLabels", "", 24f, 38f, 180f, 168f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);
        _centerMetaLabelsText.lineSpacing = 18f;
        _centerMetaValuesText = CreateLabel(centerCol.transform, "MetaValues", "", 175f, 38f, 195f, 168f, 19f, TextAlignmentOptions.TopRight, InventoryPageStyle.Text);
        _centerMetaValuesText.lineSpacing = 18f;

        _centerBigIconFrame = InventoryPageStyle.AddIcon(centerCol.transform, "BigPreviewFrame", InventoryPageStyle.DetailFrame, 402f, 38f, 130f, 151f);
        _centerBigIconFrame.preserveAspect = false;
        _centerBigIcon = InventoryPageStyle.AddIcon(_centerBigIconFrame.transform, "BigPreviewIcon", null, 11f, 11f, 108f, 129f);

        CreateLabel(centerCol.transform, "GearSectionHeading", "已穿戴装备与快捷道具", 24f, 252f, 320f, 28f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.MutedText);
        InventoryPageStyle.AddDivider(centerCol.transform, 11f, 276f, 206f);

        for (int gi = 0; gi < 10; gi++)
        {
            int col = gi % 5;
            int row = gi / 5;
            _gearPreviews[gi] = CreateGearPreviewBox(centerCol.transform, "Gear_" + gi, 26f + col * 94f, 290f + row * 100f, 86f, 90f);
        }

        CreateLabel(centerCol.transform, "NoteHeading", "存档说明", 24f, 536f, 260f, 26f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.MutedText);
        InventoryPageStyle.AddDivider(centerCol.transform, 11f, 560f, 92f);
        _centerNoteText = CreateLabel(centerCol.transform, "NoteBody", "", 24f, 568f, 506f, 96f, 18f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);

        // --- 右栏（x=1192, y=92, w=393，对齐CharacterSummary） ---
        GameObject rightCol = new GameObject("RightSummaryColumn", typeof(RectTransform));
        rightCol.transform.SetParent(refRoot.transform, false);
        InventoryPageStyle.ReferenceRect(rightCol.transform, 1192f, 92f, 393f, 705f);

        InventoryPageStyle.AddIcon(rightCol.transform, "CharacterEmblem", InventoryPageStyle.Emblem(8), 1f, 1f, 21f, 25f);
        CreateLabel(rightCol.transform, "RightHeading", "角色与关卡摘要", 26f, 1f, 330f, 30f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);
        InventoryPageStyle.AddDivider(rightCol.transform, 7f, 29f, 671f);

        _rightStatsLabelsText = CreateLabel(rightCol.transform, "StatsLabels", "生命值\n基础攻击", 21f, 331f, 160f, 74f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);
        _rightStatsLabelsText.lineSpacing = 12f;
        _rightStatsValuesText = CreateLabel(rightCol.transform, "StatsValues", "", 151f, 331f, 170f, 74f, 19f, TextAlignmentOptions.TopRight, InventoryPageStyle.Text);
        _rightStatsValuesText.lineSpacing = 12f;
        CreateLabel(rightCol.transform, "AttackNote", "基础攻击不含武器攻击", 21f, 396f, 300f, 26f, 16f, TextAlignmentOptions.TopLeft, InventoryPageStyle.MutedText);

        Image loadRule = InventoryPageStyle.AddIcon(rightCol.transform, "LoadRule", InventoryPageStyle.MenuBand, 21f, 427f, 300f, 1.5f);
        loadRule.preserveAspect = false;
        loadRule.color = new Color32(194, 175, 131, 115);

        _rightProgressLabelsText = CreateLabel(rightCol.transform, "ProgressLabels", "装备负重\n\n已点燃篝火\n已开启宝箱\n已启动拉杆", 21f, 438f, 160f, 190f, 19f, TextAlignmentOptions.TopLeft, InventoryPageStyle.Text);
        _rightProgressLabelsText.lineSpacing = 12f;
        _rightProgressValuesText = CreateLabel(rightCol.transform, "ProgressValues", "", 131f, 438f, 190f, 190f, 19f, TextAlignmentOptions.TopRight, InventoryPageStyle.Text);
        _rightProgressValuesText.lineSpacing = 12f;

        // --- 底栏两行操作提示与右下角“返回”按钮 ---
        _slotBottomInstructionText = CreateLabel(refRoot.transform, "BottomInstruction", "", 40f, 804f, 1280f, 28f, 19f, TextAlignmentOptions.MidlineLeft, InventoryPageStyle.Text);
        _slotBottomControlsText = CreateLabel(refRoot.transform, "BottomControls", "", 40f, 838f, 1360f, 28f, 18f, TextAlignmentOptions.MidlineLeft, InventoryPageStyle.Text);

        _slotBackButton = CreateFlatBorderButton(refRoot.transform, "BackButton", "返回", 1432f, 832f, 126f, 40f, new Color32(48, 43, 34, 235), new Color32(84, 75, 58, 175));
        _slotBackButton.onClick.AddListener(ShowTitlePage);

        // 连接左栏三个存档槽位与右下角返回按钮的显式方向键导航。
        for (int i = 0; i < SaveFile.SlotCount; i++)
        {
            SetExplicitNavigation(
                _slotCards[i].button,
                up: i > 0 ? _slotCards[i - 1].button : null,
                down: i < SaveFile.SlotCount - 1 ? _slotCards[i + 1].button : _slotBackButton,
                left: null,
                right: _slotBackButton);
        }
        SetExplicitNavigation(_slotBackButton, up: _slotCards[SaveFile.SlotCount - 1].button, down: null, left: _slotCards[SaveFile.SlotCount - 1].button, right: null);

        _slotPage.SetActive(false);
    }

    /// <summary>创建单张存档槽位卡片，并在鼠标滑入或方向键聚焦时实时刷新右侧装备与进度预览。</summary>
    private SlotCardWidgets CreateSlotCard(Transform parent, int slotIndex, float x, float y, float w, float h)
    {
        GameObject cardObj = new GameObject($"SaveSlotCard_{slotIndex}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        cardObj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(cardObj.transform, x, y, w, h);

        Image bg = cardObj.GetComponent<Image>();
        bg.sprite = InventoryPageStyle.EquipmentSlotSurface;
        bg.type = Image.Type.Simple;

        Button btn = cardObj.GetComponent<Button>();
        Image focus = InventoryPageStyle.AddIcon(cardObj.transform, "SlotFocus", null, 0f, 0f, w, h);
        focus.preserveAspect = false;
        InventoryPageStyle.StyleSlotFocus(btn, focus);

        Image portraitBg = InventoryPageStyle.AddIcon(cardObj.transform, "PortraitFrame", InventoryPageStyle.SlotSurface, 14f, 14f, 86f, 88f);
        portraitBg.preserveAspect = false;
        Image portraitIcon = InventoryPageStyle.AddIcon(portraitBg.transform, "PortraitIcon", null, 9f, 9f, 68f, 70f);

        TMP_Text title = CreateLabel(cardObj.transform, "Title", $"存档 {slotIndex + 1}", 116f, 22f, 220f, 30f, 22f, TextAlignmentOptions.MidlineLeft, InventoryPageStyle.Text);
        TMP_Text sub = CreateLabel(cardObj.transform, "Subtitle", "空存档槽", 116f, 62f, 250f, 28f, 18f, TextAlignmentOptions.MidlineLeft, InventoryPageStyle.MutedText);
        TMP_Text time = CreateLabel(cardObj.transform, "PlayTime", "—", 356f, 24f, 160f, 28f, 19f, TextAlignmentOptions.MidlineRight, InventoryPageStyle.Text);
        TMP_Text status = CreateLabel(cardObj.transform, "Status", "尚无保存记录", 316f, 64f, 200f, 26f, 16f, TextAlignmentOptions.MidlineRight, InventoryPageStyle.MutedText);

        btn.onClick.AddListener(() => OnSlotCardSubmitted(slotIndex));

        EventTrigger trigger = cardObj.AddComponent<EventTrigger>();
        var onSelect = new EventTrigger.Entry { eventID = EventTriggerType.Select };
        onSelect.callback.AddListener(_ => SetFocusedSlot(slotIndex));
        trigger.triggers.Add(onSelect);

        var onEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        onEnter.callback.AddListener(data =>
        {
            if (data is ExtendedPointerEventData { device: Mouse } pointer && pointer.IsPointerMoving())
            {
                EventSystem.current?.SetSelectedGameObject(cardObj, data);
                SetFocusedSlot(slotIndex);
            }
        });
        trigger.triggers.Add(onEnter);

        return new SlotCardWidgets
        {
            button = btn,
            background = bg,
            portraitIcon = portraitIcon,
            titleText = title,
            subtitleText = sub,
            playTimeText = time,
            statusText = status
        };
    }

    /// <summary>创建中央详情栏的一个86×90只读装备与道具快照预览方格。</summary>
    private static GearPreviewWidgets CreateGearPreviewBox(Transform parent, string name, float x, float y, float w, float h)
    {
        Image box = InventoryPageStyle.AddIcon(parent, name, InventoryPageStyle.EquipmentSlotSurface, x, y, w, h);
        box.preserveAspect = false;
        Image icon = InventoryPageStyle.AddIcon(box.transform, "Icon", null, 9f, 8f, w - 18f, h - 16f);
        TMP_Text top = CreateLabel(box.transform, "TopMarker", "", 6f, 3f, w - 12f, 18f, 13f, TextAlignmentOptions.TopLeft, InventoryPageStyle.HeldText);
        TMP_Text count = CreateLabel(box.transform, "Count", "", 36f, h - 24f, w - 42f, 20f, 15f, TextAlignmentOptions.BottomRight, InventoryPageStyle.Text);
        return new GearPreviewWidgets { icon = icon, topMarker = top, countLabel = count };
    }

    /// <summary>构建与背包丢弃确认窗1:1同款的窄渐隐高遮盖二次确认弹窗。</summary>
    private void BuildConfirmationModal(Transform canvasParent)
    {
        _confirmOverlay = new GameObject("ConfirmModalOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _confirmOverlay.transform.SetParent(canvasParent, false);
        StretchFullScreen((RectTransform)_confirmOverlay.transform);
        _confirmOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.58f);

        GameObject refRoot = CreateCenteredReferenceRoot("ConfirmReference", _confirmOverlay.transform);
        GameObject dialog = new GameObject("DialogBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        dialog.transform.SetParent(refRoot.transform, false);
        InventoryPageStyle.ReferenceRect(dialog.transform, 490f, 325f, 620f, 250f);
        InventoryPageStyle.StylePopup(dialog, confirmation: true);

        _confirmMessageText = CreateLabel(dialog.transform, "Message", "", 36f, 40f, 548f, 92f, 21f, TextAlignmentOptions.Center, InventoryPageStyle.Text);
        _confirmMessageText.lineSpacing = 10f;

        _confirmYesButton = CreateConfirmChoiceButton(dialog.transform, "YesButton", "确认", 52f, 156f, 240f, 48f, destructive: true);
        _confirmNoButton = CreateConfirmChoiceButton(dialog.transform, "NoButton", "取消", 328f, 156f, 240f, 48f, destructive: false);

        _confirmYesButton.onClick.AddListener(OnConfirmModalAccepted);
        _confirmNoButton.onClick.AddListener(CloseConfirmModal);

        SetExplicitNavigation(_confirmYesButton, up: null, down: null, left: null, right: _confirmNoButton);
        SetExplicitNavigation(_confirmNoButton, up: null, down: null, left: _confirmYesButton, right: null);

        _confirmOverlay.SetActive(false);
    }

    /// <summary>构建异步加载主关卡期间显示的全屏纯黑过渡层。</summary>
    private void BuildLoadingOverlay(Transform canvasParent)
    {
        _loadingOverlay = new GameObject("LoadingTransitionOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        _loadingOverlay.transform.SetParent(canvasParent, false);
        StretchFullScreen((RectTransform)_loadingOverlay.transform);
        _loadingOverlay.GetComponent<Image>().color = new Color32(5, 5, 4, 255);

        GameObject refRoot = CreateCenteredReferenceRoot("LoadingReference", _loadingOverlay.transform);
        _loadingText = CreateLabel(refRoot.transform, "LoadingStatus", "正在载入进度……", 1120f, 825f, 420f, 40f, 20f, TextAlignmentOptions.MidlineRight, InventoryPageStyle.MutedText);

        _loadingOverlay.SetActive(false);
    }

    /// <summary>重新扫描磁盘上全部三个存档槽位的文件状态与数据摘要。</summary>
    private void RefreshDiskSummaries()
    {
        for (int i = 0; i < SaveFile.SlotCount; i++)
        {
            _summaries[i] = SaveFile.InspectSlot(i);
        }
    }

    /// <summary>切换到《又是类魂》开始主界面，并根据磁盘是否存在存档动态显隐“继续游戏”“读取游戏”并连接导航。</summary>
    private void ShowTitlePage()
    {
        CloseConfirmModal();
        RefreshDiskSummaries();

        bool hasAnySave = SaveFile.HasAnySaveSlot();
        int recentSlot = SaveFile.FindMostRecentSlotIndex();

        _titleMenuButtons[0].gameObject.SetActive(recentSlot >= 0);
        _titleMenuButtons[1].gameObject.SetActive(hasAnySave);
        _titleMenuButtons[2].gameObject.SetActive(true);
        _titleMenuButtons[3].gameObject.SetActive(true);

        var visibleButtons = new List<Button>(4);
        for (int i = 0; i < _titleMenuButtons.Length; i++)
        {
            if (_titleMenuButtons[i].gameObject.activeSelf)
                visibleButtons.Add(_titleMenuButtons[i]);
        }

        // 将当前可见的主菜单按钮在首页下方居中整齐重排并建立上下显式导航。
        float startY = visibleButtons.Count >= 4 ? 584f : 632f;
        for (int i = 0; i < visibleButtons.Count; i++)
        {
            InventoryPageStyle.ReferenceRect(visibleButtons[i].transform, 610f, startY + i * 52f, 380f, 42f);
            SetExplicitNavigation(
                visibleButtons[i],
                up: i > 0 ? visibleButtons[i - 1] : null,
                down: i < visibleButtons.Count - 1 ? visibleButtons[i + 1] : null,
                left: null,
                right: null);
        }

        _slotPage.SetActive(false);
        _titlePage.SetActive(true);

        GameObject defaultFocus = visibleButtons[0].gameObject;
        _lastValidSelection = defaultFocus;
        EventSystem.current?.SetSelectedGameObject(defaultFocus);
    }

    /// <summary>切换到三栏多存档页面（读取游戏或新的游戏选槽），刷新三张卡片与右侧预览。</summary>
    private void ShowSlotPage(SlotPageMode mode)
    {
        _currentSlotMode = mode;
        RefreshDiskSummaries();

        _slotPageHeadingText.text = mode == SlotPageMode.LoadGame ? "读取游戏" : "新的游戏";
        _leftSubHeadingText.text = mode == SlotPageMode.LoadGame ? "存档记录" : "选择保存槽位";

        RefreshAllSlotCards();

        int initialSlot = 0;
        if (mode == SlotPageMode.LoadGame)
        {
            int recent = SaveFile.FindMostRecentSlotIndex();
            if (recent >= 0) initialSlot = recent;
        }
        else
        {
            // 新游戏模式默认指向第一个空槽位；三个槽位均已占用时指向槽位0。
            for (int i = 0; i < SaveFile.SlotCount; i++)
            {
                if (!_summaries[i].exists)
                {
                    initialSlot = i;
                    break;
                }
            }
        }

        _titlePage.SetActive(false);
        _slotPage.SetActive(true);

        SetFocusedSlot(initialSlot);
        _lastValidSelection = _slotCards[initialSlot].button.gameObject;
        EventSystem.current?.SetSelectedGameObject(_lastValidSelection);
    }

    /// <summary>根据最新扫描到的SaveSlotSummary刷新左栏全部三张存档卡片的头像、区域、时长与生命值文字。</summary>
    private void RefreshAllSlotCards()
    {
        for (int i = 0; i < SaveFile.SlotCount; i++)
        {
            SaveSlotSummary s = _summaries[i];
            SlotCardWidgets card = _slotCards[i];
            card.titleText.text = $"存档 {i + 1}";

            if (!s.exists)
            {
                card.background.color = new Color(1f, 1f, 1f, 0.62f);
                card.titleText.color = InventoryPageStyle.MutedText;
                card.subtitleText.text = _currentSlotMode == SlotPageMode.NewGame ? "空存档槽 · 点击创建新游戏" : "空存档槽";
                card.playTimeText.text = "—";
                card.playTimeText.color = InventoryPageStyle.MutedText;
                card.statusText.text = "尚无保存记录";
                card.portraitIcon.sprite = InventoryPageStyle.EquipmentRelief(2);
                card.portraitIcon.color = new Color(1f, 1f, 1f, 0.25f);
                card.portraitIcon.enabled = card.portraitIcon.sprite != null;
            }
            else if (!s.isValid || s.data == null)
            {
                card.background.color = new Color(0.95f, 0.78f, 0.75f, 0.85f);
                card.titleText.color = InventoryPageStyle.Text;
                card.subtitleText.text = "存档文件损坏";
                card.playTimeText.text = "—";
                card.playTimeText.color = InventoryPageStyle.MutedText;
                card.statusText.text = "无法解析数据";
                card.portraitIcon.sprite = InventoryPageStyle.EquipmentRelief(2);
                card.portraitIcon.color = new Color(1f, 0.5f, 0.4f, 0.35f);
                card.portraitIcon.enabled = card.portraitIcon.sprite != null;
            }
            else
            {
                card.background.color = new Color(0.92f, 0.90f, 0.86f, 0.90f);
                card.titleText.color = InventoryPageStyle.Text;
                string sceneName = BonfireCatalog.GetSceneDisplayName(s.data.player.scenePath);
                string cpName = BonfireCatalog.GetCheckpointDisplayName(s.data);
                card.subtitleText.text = $"{sceneName} · {cpName}";
                card.playTimeText.text = BonfireCatalog.FormatPlayTime(s.data.playTimeSeconds);
                card.playTimeText.color = InventoryPageStyle.Text;

                float curHp = Mathf.Max(0f, s.data.player.hp);
                float maxHp = s.data.maxHp > 0f ? s.data.maxHp : Mathf.Max(curHp, 15f);
                card.statusText.text = s.usesBackup
                    ? "备份可恢复"
                    : $"生命值  {curHp:0} / {maxHp:0}";

                Sprite portrait = ResolveRepresentativePortrait(s.data);
                if (portrait != null)
                {
                    card.portraitIcon.sprite = portrait;
                    card.portraitIcon.color = Color.white;
                }
                else
                {
                    card.portraitIcon.sprite = InventoryPageStyle.EquipmentRelief(2);
                    card.portraitIcon.color = new Color(1f, 1f, 1f, 0.31f);
                }
                card.portraitIcon.enabled = card.portraitIcon.sprite != null;
            }
        }
    }

    /// <summary>切换当前聚焦的存档槽位下标，同步刷新中央装备快照与右栏角色关卡摘要。</summary>
    private void SetFocusedSlot(int slotIndex)
    {
        _focusedSlotIndex = SaveFile.ClampSlot(slotIndex);
        SaveSlotSummary s = _summaries[_focusedSlotIndex];
        string slotLabel = $"存档 {_focusedSlotIndex + 1}";

        if (!s.exists)
        {
            _leftSelectedHeadingText.text = $"{slotLabel} · 空存档槽";
            _centerTitleText.text = slotLabel;
            _centerMetaLabelsText.text = "<color=#D9C69E>槽位状态</color>\n所在区域\n累计游玩时长\n最后保存时间";
            _centerMetaValuesText.text = "空白可用\n—\n—\n—";
            _centerBigIcon.sprite = InventoryPageStyle.EquipmentRelief(3);
            _centerBigIcon.color = new Color(1f, 1f, 1f, 0.26f);
            _centerBigIcon.enabled = _centerBigIcon.sprite != null;

            ClearGearPreviewGrid();
            _centerNoteText.text = _currentSlotMode == SlotPageMode.NewGame
                ? "当前槽位尚未保存记录。\n确认后将在此槽位创建新角色并进入《灰烬墓地》。"
                : "当前槽位没有可读取的存档记录。\n请返回主界面选择“新的游戏”开启新进度。";

            _rightStatsValuesText.text = "—\n—";
            _rightProgressValuesText.text = "—\n\n0 / 3\n0\n0";
            return;
        }

        if (!s.isValid || s.data == null)
        {
            _leftSelectedHeadingText.text = $"{slotLabel} · 损坏记录";
            _centerTitleText.text = $"{slotLabel}（无法读取）";
            _centerMetaLabelsText.text = "<color=#D9C69E>槽位状态</color>\n所在区域\n累计游玩时长\n最后保存时间";
            _centerMetaValuesText.text = "数据损坏\n—\n—\n—";
            _centerBigIcon.enabled = false;
            ClearGearPreviewGrid();
            _centerNoteText.text = s.statusMessage + "\n可按删除键清理此损坏槽位，或在新的游戏模式下覆盖它。";
            _rightStatsValuesText.text = "—\n—";
            _rightProgressValuesText.text = "—\n\n—\n—\n—";
            return;
        }

        SaveData d = s.data;
        string areaName = BonfireCatalog.GetSceneDisplayName(d.player.scenePath);
        string bonfireName = BonfireCatalog.GetCheckpointDisplayName(d);

        _leftSelectedHeadingText.text = $"{slotLabel} · {areaName}";
        _centerTitleText.text = s.usesBackup ? $"{slotLabel}（备份档）" : slotLabel;
        _centerMetaLabelsText.text = "<color=#D9C69E>所在区域</color>\n最近休息篝火\n累计游玩时长\n最后保存时间";
        _centerMetaValuesText.text = $"{areaName}\n{bonfireName}\n{BonfireCatalog.FormatPlayTime(d.playTimeSeconds)}\n{s.displaySavedTime}";

        Sprite bigSprite = ResolveEquippedSprite(d, EquipSlotType.Body) ?? ResolveRepresentativePortrait(d);
        if (bigSprite != null)
        {
            _centerBigIcon.sprite = bigSprite;
            _centerBigIcon.color = Color.white;
            _centerBigIcon.enabled = true;
        }
        else
        {
            _centerBigIcon.sprite = InventoryPageStyle.EquipmentRelief(3);
            _centerBigIcon.color = new Color(1f, 1f, 1f, 0.30f);
            _centerBigIcon.enabled = _centerBigIcon.sprite != null;
        }

        PopulateGearPreviewGrid(d);

        if (s.usesBackup)
        {
            _centerNoteText.text = "<color=#EBCF93>检测到该槽位正式档损坏，已从上一份有效备份读取摘要。</color>\n确认读取时将弹出恢复确认提示，进入游戏后自动保存为正式档。";
        }
        else if (_currentSlotMode == SlotPageMode.NewGame)
        {
            _centerNoteText.text = "<color=#EBCF93>该槽位已有保存记录。</color>\n在此槽位确认开始“新的游戏”时，会先弹出二次覆盖确认提示。";
        }
        else
        {
            _centerNoteText.text = "记录玩家退出或自动保存时的场景位置、已穿戴装备、库存与篝火机关进度。\n确认后进入对应关卡并完整恢复该槽位状态。";
        }

        float hp = Mathf.Max(0f, d.player.hp);
        float maxHp = d.maxHp > 0f ? d.maxHp : Mathf.Max(hp, 15f);
        float atk = d.baseAttack > 0f ? d.baseAttack : 10f;
        _rightStatsValuesText.text = $"{hp:0} / {maxHp:0}\n{atk:0.##}";

        double weight = CalculateSavedEquipWeight(d);
        float maxLoad = d.equipLoadMax > 0f ? d.equipLoadMax : 30f;
        double ratio = maxLoad > 0f ? weight / maxLoad : 0.0;
        string loadLabel = InventoryManager.GetLoadLevel(ratio) switch
        {
            EquipLoadLevel.Light => "轻负重",
            EquipLoadLevel.Medium => "中负重",
            EquipLoadLevel.Heavy => "重负重",
            _ => "超重"
        };

        int litCount = d.litBonfireIds != null ? d.litBonfireIds.Count : 0;
        int chestCount = d.openedChestIds != null ? d.openedChestIds.Count : 0;
        int leverCount = d.activatedLeverIds != null ? d.activatedLeverIds.Count : 0;

        _rightProgressValuesText.text = $"{weight:0.#} / {maxLoad:0.#}\n{ratio * 100.0:0.0}%  {loadLabel}\n{litCount} / {BonfireCatalog.Entries.Length}\n{chestCount}\n{leverCount}";
    }

    /// <summary>清空中央详情栏的十个装备与道具预览格，全部恢复为低透明度空槽浮雕。</summary>
    private void ClearGearPreviewGrid()
    {
        int[] reliefs = { 0, 1, 6, 8, 8, 2, 3, 4, 5, 7 };
        for (int i = 0; i < _gearPreviews.Length; i++)
        {
            _gearPreviews[i].icon.sprite = InventoryPageStyle.EquipmentRelief(reliefs[i]);
            _gearPreviews[i].icon.color = new Color(1f, 1f, 1f, 0.25f);
            _gearPreviews[i].icon.enabled = _gearPreviews[i].icon.sprite != null;
            _gearPreviews[i].topMarker.text = string.Empty;
            _gearPreviews[i].countLabel.text = string.Empty;
        }
    }

    /// <summary>从SaveData与ItemCatalog解析当前持用左右手武器、护符、前两格快捷道具及四件防具图标并填入中央2×5预览格。</summary>
    private void PopulateGearPreviewGrid(SaveData data)
    {
        EquipSlotType activeRight = HandWeaponSlots.At("R", Mathf.Clamp(data.rightWeaponIndex, 0, HandWeaponSlots.Count - 1));
        EquipSlotType activeLeft = HandWeaponSlots.At("L", Mathf.Clamp(data.leftWeaponIndex, 0, HandWeaponSlots.Count - 1));

        SetEquipPreviewSlot(_gearPreviews[0], data, activeRight, 0, $"{data.rightWeaponIndex + 1} · 持用");
        SetEquipPreviewSlot(_gearPreviews[1], data, activeLeft, 1, $"{data.leftWeaponIndex + 1} · 持用");
        SetEquipPreviewSlot(_gearPreviews[2], data, EquipSlotType.Talisman, 6, string.Empty);

        // 第3、第4和第9格展示主快捷栏与随身包中前三个非空消耗品及库存总数量。
        var boundIds = new List<string>(3);
        if (data.quickbar != null)
        {
            for (int i = 0; i < data.quickbar.Length && boundIds.Count < 3; i++)
            {
                if (!string.IsNullOrEmpty(data.quickbar[i]) && !boundIds.Contains(data.quickbar[i]))
                    boundIds.Add(data.quickbar[i]);
            }
        }
        if (data.pouch != null)
        {
            for (int i = 0; i < data.pouch.Length && boundIds.Count < 3; i++)
            {
                if (!string.IsNullOrEmpty(data.pouch[i]) && !boundIds.Contains(data.pouch[i]))
                    boundIds.Add(data.pouch[i]);
            }
        }

        SetConsumablePreviewSlot(_gearPreviews[3], data, boundIds.Count > 0 ? boundIds[0] : null, 8);
        SetConsumablePreviewSlot(_gearPreviews[4], data, boundIds.Count > 1 ? boundIds[1] : null, 8);

        SetEquipPreviewSlot(_gearPreviews[5], data, EquipSlotType.Head, 2, string.Empty);
        SetEquipPreviewSlot(_gearPreviews[6], data, EquipSlotType.Body, 3, string.Empty);
        SetEquipPreviewSlot(_gearPreviews[7], data, EquipSlotType.Hands, 4, string.Empty);
        SetEquipPreviewSlot(_gearPreviews[8], data, EquipSlotType.Legs, 5, string.Empty);
        SetConsumablePreviewSlot(_gearPreviews[9], data, boundIds.Count > 2 ? boundIds[2] : null, 7);
    }

    /// <summary>为单个装备预览方格设置真实装备图标或部位空槽浮雕。</summary>
    private void SetEquipPreviewSlot(GearPreviewWidgets widget, SaveData data, EquipSlotType slot, int reliefIdx, string marker)
    {
        Sprite sp = ResolveEquippedSprite(data, slot);
        if (sp != null)
        {
            widget.icon.sprite = sp;
            widget.icon.color = Color.white;
            widget.topMarker.text = marker;
        }
        else
        {
            widget.icon.sprite = InventoryPageStyle.EquipmentRelief(reliefIdx);
            widget.icon.color = new Color(1f, 1f, 1f, 0.31f);
            widget.topMarker.text = string.Empty;
        }
        widget.icon.enabled = widget.icon.sprite != null;
        widget.countLabel.text = string.Empty;
    }

    /// <summary>为单个快捷消耗品预览方格设置物品图标并统计存档背包内的同编号总数量。</summary>
    private void SetConsumablePreviewSlot(GearPreviewWidgets widget, SaveData data, string itemId, int reliefIdx)
    {
        widget.topMarker.text = string.Empty;
        ItemData item = (!string.IsNullOrEmpty(itemId) && itemCatalog != null) ? itemCatalog.Find(itemId) : null;
        if (item != null && item.icon != null)
        {
            widget.icon.sprite = item.icon;
            widget.icon.color = Color.white;
            widget.icon.enabled = true;
            int total = CountSavedItem(data, itemId);
            widget.countLabel.text = total.ToString();
        }
        else
        {
            widget.icon.sprite = InventoryPageStyle.EquipmentRelief(reliefIdx);
            widget.icon.color = new Color(1f, 1f, 1f, 0.31f);
            widget.icon.enabled = widget.icon.sprite != null;
            widget.countLabel.text = string.Empty;
        }
    }

    /// <summary>为存档卡片左侧方形头像框挑选最具代表性的图标（优先头盔，其次胸甲，再次当前右手主武器）。</summary>
    private Sprite ResolveRepresentativePortrait(SaveData data)
    {
        return ResolveEquippedSprite(data, EquipSlotType.Head)
            ?? ResolveEquippedSprite(data, EquipSlotType.Body)
            ?? ResolveEquippedSprite(data, EquipSlotType.WeaponR);
    }

    /// <summary>在存档装备列表中查找指定槽位的物品编号并通过ItemCatalog返回对应图标。</summary>
    private Sprite ResolveEquippedSprite(SaveData data, EquipSlotType targetSlot)
    {
        if (data == null || data.equipmentSlots == null || itemCatalog == null) return null;
        for (int i = 0; i < data.equipmentSlots.Count; i++)
        {
            EquipmentSlotSaveData rec = data.equipmentSlots[i];
            if (rec != null && rec.slot == targetSlot && !string.IsNullOrEmpty(rec.itemId))
            {
                ItemData item = itemCatalog.Find(rec.itemId);
                return item != null ? item.icon : null;
            }
        }
        return null;
    }

    /// <summary>通过ItemCatalog累加存档已穿戴全部装备的重量总和。</summary>
    private double CalculateSavedEquipWeight(SaveData data)
    {
        if (data == null || data.equipmentSlots == null || itemCatalog == null) return 0.0;
        double sum = 0.0;
        for (int i = 0; i < data.equipmentSlots.Count; i++)
        {
            EquipmentSlotSaveData rec = data.equipmentSlots[i];
            if (rec == null || string.IsNullOrEmpty(rec.itemId)) continue;
            if (itemCatalog.Find(rec.itemId) is EquipmentData eq)
                sum += eq.weight;
        }
        return sum;
    }

    /// <summary>统计存档库存格列表中指定物品编号的总堆叠数量。</summary>
    private static int CountSavedItem(SaveData data, string itemId)
    {
        if (data == null || data.inventorySlots == null || string.IsNullOrEmpty(itemId)) return 0;
        int total = 0;
        for (int i = 0; i < data.inventorySlots.Count; i++)
        {
            InventorySlotSaveData slot = data.inventorySlots[i];
            if (slot != null && slot.itemId == itemId)
                total += slot.count;
        }
        return total;
    }

    /// <summary>首页点击“继续游戏”：定位最近存档槽位，正常正式档直接进入，备份恢复档先弹出确认提示。</summary>
    private void OnTitleContinueClicked()
    {
        RefreshDiskSummaries();
        int recent = SaveFile.FindMostRecentSlotIndex();
        if (recent < 0) return;

        SaveSlotSummary s = _summaries[recent];
        if (!s.isValid || s.data == null)
        {
            // 若最近槽位彻底损坏，自动打开三栏读取界面让玩家查看具体原因或切换其他槽位。
            ShowSlotPage(SlotPageMode.LoadGame);
            SetFocusedSlot(recent);
            return;
        }

        if (s.usesBackup)
        {
            OpenConfirmModal(
                ConfirmActionType.RecoverFromBackup,
                recent,
                $"正式存档损坏，已读取上一份有效备份（存档 {recent + 1}）。\n备份进度可能较早，确定恢复并进入游戏？");
            return;
        }

        BeginLoadSlotTransition(recent, s.data);
    }

    /// <summary>首页点击“读取游戏”：进入三栏读取存档页面。</summary>
    private void OnTitleLoadGameClicked()
    {
        ShowSlotPage(SlotPageMode.LoadGame);
    }

    /// <summary>首页点击“新的游戏”：进入三栏槽位选择页面（空槽一键开新档，非空槽弹出覆盖确认）。</summary>
    private void OnTitleNewGameClicked()
    {
        ShowSlotPage(SlotPageMode.NewGame);
    }

    /// <summary>首页点击“退出游戏”：关闭应用程序或在Unity编辑器中退出Play运行模式。</summary>
    private void OnTitleQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>在三栏存档页面点击或按确认键提交某张槽位卡片时的分发逻辑。</summary>
    private void OnSlotCardSubmitted(int slotIndex)
    {
        SetFocusedSlot(slotIndex);
        SaveSlotSummary s = _summaries[slotIndex];

        if (_currentSlotMode == SlotPageMode.NewGame)
        {
            if (s.exists)
            {
                OpenConfirmModal(
                    ConfirmActionType.OverwriteNewGame,
                    slotIndex,
                    $"存档 {slotIndex + 1} 已存在保存记录。\n确定覆盖该槽位并开始新的游戏？");
            }
            else
            {
                BeginNewGameTransition(slotIndex);
            }
            return;
        }

        // 读取游戏模式
        if (!s.exists || !s.isValid || s.data == null)
            return;

        if (s.usesBackup)
        {
            OpenConfirmModal(
                ConfirmActionType.RecoverFromBackup,
                slotIndex,
                $"正式存档损坏，已读取上一份有效备份（存档 {slotIndex + 1}）。\n备份进度可能较早，确定恢复并进入游戏？");
            return;
        }

        BeginLoadSlotTransition(slotIndex, s.data);
    }

    /// <summary>打开二次确认弹窗并将初始焦点放在安全选项或确认按钮上。</summary>
    private void OpenConfirmModal(ConfirmActionType actionType, int targetSlot, string message)
    {
        _pendingConfirmAction = actionType;
        _pendingConfirmSlotIndex = targetSlot;
        _selectionBeforeConfirm = EventSystem.current?.currentSelectedGameObject;
        _confirmMessageText.text = message;
        _confirmOverlay.SetActive(true);
        _confirmOverlay.transform.SetAsLastSibling();

        // 备份恢复默认聚焦“确认”，覆盖或删除危险操作默认聚焦“取消”防止连按误删。
        GameObject initial = actionType == ConfirmActionType.RecoverFromBackup
            ? _confirmYesButton.gameObject
            : _confirmNoButton.gameObject;
        _lastValidSelection = initial;
        EventSystem.current?.SetSelectedGameObject(initial);
    }

    /// <summary>关闭二次确认弹窗并把焦点还给打开弹窗之前的界面按钮。</summary>
    private void CloseConfirmModal()
    {
        _pendingConfirmAction = ConfirmActionType.None;
        if (_confirmOverlay == null || !_confirmOverlay.activeSelf) return;

        _confirmOverlay.SetActive(false);
        if (_selectionBeforeConfirm != null && _selectionBeforeConfirm.activeInHierarchy)
        {
            _lastValidSelection = _selectionBeforeConfirm;
            EventSystem.current?.SetSelectedGameObject(_selectionBeforeConfirm);
        }
    }

    /// <summary>点击二次确认弹窗“确认”按钮后执行对应的备份恢复、覆盖开新档或删除槽位操作。</summary>
    private void OnConfirmModalAccepted()
    {
        ConfirmActionType action = _pendingConfirmAction;
        int slot = _pendingConfirmSlotIndex;
        CloseConfirmModal();

        if (action == ConfirmActionType.RecoverFromBackup)
        {
            SaveSlotSummary s = _summaries[slot];
            if (s.isValid && s.data != null)
                BeginLoadSlotTransition(slot, s.data);
        }
        else if (action == ConfirmActionType.OverwriteNewGame)
        {
            BeginNewGameTransition(slot);
        }
        else if (action == ConfirmActionType.DeleteSlot)
        {
            if (SaveFile.TryDeleteSlot(slot, out string err))
            {
                RefreshDiskSummaries();
                RefreshAllSlotCards();
                SetFocusedSlot(slot);
                EventSystem.current?.SetSelectedGameObject(_slotCards[slot].button.gameObject);
            }
            else
            {
                _slotBottomInstructionText.text = err;
            }
        }
    }

    /// <summary>显示全屏黑金加载层并交由SaveGameManager在指定槽位启动新游戏。</summary>
    private void BeginNewGameTransition(int slotIndex)
    {
        _loadingText.text = $"正在创建存档 {slotIndex + 1} 并载入《灰烬墓地》……";
        _loadingOverlay.SetActive(true);
        _loadingOverlay.transform.SetAsLastSibling();
        SaveGameManager.Instance.StartNewGameInSlot(slotIndex, BonfireCatalog.MainLevelScenePath);
    }

    /// <summary>显示全屏黑金加载层并交由SaveGameManager读取指定槽位存档进入对应关卡。</summary>
    private void BeginLoadSlotTransition(int slotIndex, SaveData preloadedData)
    {
        string area = BonfireCatalog.GetSceneDisplayName(preloadedData.player.scenePath);
        _loadingText.text = $"正在读取存档 {slotIndex + 1}（{area}）……";
        _loadingOverlay.SetActive(true);
        _loadingOverlay.transform.SetAsLastSibling();
        SaveGameManager.Instance.LoadSlotFromTitle(slotIndex, preloadedData);
    }

    /// <summary>每帧处理返回快捷键（Esc/Q/Backspace/手柄○）、删除存档快捷键（R/Delete/手柄□）、焦点兜底与底部提示文本刷新。</summary>
    private void LateUpdate()
    {
        if (_loadingOverlay != null && _loadingOverlay.activeSelf)
            return;

        MaintainValidFocus();
        HandlePageShortcuts();
        RefreshDynamicPrompts();
    }

    /// <summary>当玩家点击空白处导致EventSystem选中项变为空时，自动恢复当前页最近一次有效按钮焦点。</summary>
    private void MaintainValidFocus()
    {
        if (EventSystem.current == null) return;
        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy)
        {
            _lastValidSelection = current;
            return;
        }

        if (_lastValidSelection != null && _lastValidSelection.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(_lastValidSelection);
    }

    /// <summary>检测键盘与手柄的取消返回按键和删除存档快捷键。</summary>
    private void HandlePageShortcuts()
    {
        bool cancelPressed = false;
        bool deletePressed = false;
        bool confirmKeyE = false;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                cancelPressed = true;
            if (kb.rKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame)
                deletePressed = true;
            if (kb.eKey.wasPressedThisFrame)
                confirmKeyE = true;
        }

        Gamepad gp = Gamepad.current;
        if (gp != null)
        {
            if (gp.buttonEast.wasPressedThisFrame)
                cancelPressed = true;
            if (gp.buttonWest.wasPressedThisFrame)
                deletePressed = true;
        }

        if (_confirmOverlay != null && _confirmOverlay.activeSelf)
        {
            if (cancelPressed)
            {
                CloseConfirmModal();
                return;
            }
            if (confirmKeyE && EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>() is Button modalBtn)
            {
                modalBtn.onClick.Invoke();
            }
            return;
        }

        if (confirmKeyE && EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>() is Button focusedBtn && focusedBtn.interactable)
        {
            focusedBtn.onClick.Invoke();
            return;
        }

        if (_slotPage != null && _slotPage.activeSelf)
        {
            if (cancelPressed)
            {
                ShowTitlePage();
                return;
            }

            if (deletePressed && _summaries[_focusedSlotIndex].exists)
            {
                OpenConfirmModal(
                    ConfirmActionType.DeleteSlot,
                    _focusedSlotIndex,
                    $"确定删除 存档 {_focusedSlotIndex + 1} 的保存记录？\n删除后角色装备与关卡进度将无法恢复。");
            }
        }
    }

    /// <summary>按当前输入设备（键鼠或手柄）和聚焦槽位状态刷新首页与三栏页面的底栏说明文字。</summary>
    private void RefreshDynamicPrompts()
    {
        bool gamepad = _promptSource == InputSource.Gamepad;
        if (_titlePage != null && _titlePage.activeSelf)
        {
            _titlePromptText.text = gamepad
                ? "十字键 / 摇杆 选择    × 确认"
                : "方向键 选择    E / Enter / 左键 确认";
            return;
        }

        if (_slotPage != null && _slotPage.activeSelf)
        {
            SaveSlotSummary s = _summaries[_focusedSlotIndex];
            if (_currentSlotMode == SlotPageMode.NewGame)
            {
                _slotBottomInstructionText.text = s.exists
                    ? $"在 存档 {_focusedSlotIndex + 1} 开启新游戏将覆盖原有记录。"
                    : $"选择 存档 {_focusedSlotIndex + 1} 创建新游戏并进入《灰烬墓地》。";
            }
            else
            {
                _slotBottomInstructionText.text = !s.exists
                    ? "该存档槽为空，请选择已有记录的槽位读取。"
                    : s.usesBackup
                        ? "正式档已损坏，确认后可从上一份有效备份恢复进度。"
                        : "选择要读取的存档记录。";
            }

            string delHint = s.exists ? (gamepad ? "    □ 删除记录" : "    R 删除记录") : string.Empty;
            _slotBottomControlsText.text = gamepad
                ? $"十字键 / 摇杆 选择    × 确认{delHint}    ○ 返回标题"
                : $"方向键 选择    E / Enter / 左键 确认{delHint}    Q / Backspace / Esc 返回标题";
        }
    }

    /// <summary>把指定RectTransform拉伸为铺满父容器四角全屏。</summary>
    private static void StretchFullScreen(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>创建一个水平居中、宽度固定为1600逻辑像素、纵向贴齐窗口上下的参考排版根节点。</summary>
    private static GameObject CreateCenteredReferenceRoot(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        InventoryPageStyle.CenterReferenceColumns((RectTransform)obj.transform);
        return obj;
    }

    /// <summary>在1600×900参考坐标系中创建一个不接收鼠标射线的SimSun宋体文本标签。</summary>
    private static TMP_Text CreateLabel(
        Transform parent,
        string name,
        string content,
        float x,
        float y,
        float width,
        float height,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(obj.transform, x, y, width, height);
        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        InventoryPageStyle.ReferenceText(tmp, fontSize, alignment);
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    /// <summary>创建《又是类魂》主界面居中的横向渐隐金雾选中条按钮。</summary>
    private static Button CreateCenteredBandButton(Transform parent, string name, string caption, float x, float y, float w, float h, float fontSize)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(obj.transform, x, y, w, h);

        Image bg = obj.GetComponent<Image>();
        bg.sprite = InventoryPageStyle.MenuBand;
        bg.type = Image.Type.Simple;

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color32(77, 70, 57, 32);
        colors.highlightedColor = new Color32(148, 129, 92, 145);
        colors.selectedColor = new Color32(189, 164, 114, 188);
        colors.pressedColor = colors.selectedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.06f;
        btn.colors = colors;

        CreateLabel(obj.transform, "Caption", caption, 0f, 0f, w, h, fontSize, TextAlignmentOptions.Center, InventoryPageStyle.Text);
        AttachPointerHoverFocus(btn);
        return btn;
    }

    /// <summary>创建右下角“返回”同款的平底细框矩形按钮。</summary>
    private static Button CreateFlatBorderButton(
        Transform parent,
        string name,
        string caption,
        float x,
        float y,
        float w,
        float h,
        Color32 fillColor,
        Color32 borderColor)
    {
        GameObject borderObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        borderObj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(borderObj.transform, x, y, w, h);

        Image borderImg = borderObj.GetComponent<Image>();
        borderImg.color = borderColor;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObj.transform.SetParent(borderObj.transform, false);
        RectTransform fillRect = (RectTransform)fillObj.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(1f, 1f);
        fillRect.offsetMax = new Vector2(-1f, -1f);
        Image fillImg = fillObj.GetComponent<Image>();
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        CreateLabel(borderObj.transform, "Caption", caption, 0f, 0f, w, h, 19f, TextAlignmentOptions.Center, InventoryPageStyle.Text);

        Button btn = borderObj.GetComponent<Button>();
        btn.targetGraphic = borderImg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color32(232, 210, 158, 255);
        cb.selectedColor = new Color32(245, 224, 173, 255);
        cb.pressedColor = cb.selectedColor;
        cb.fadeDuration = 0.05f;
        btn.colors = cb;

        AttachPointerHoverFocus(btn);
        return btn;
    }

    /// <summary>创建与背包丢弃确认窗一致的带细亮金选中描边的“确认”或“取消”按钮。</summary>
    private static Button CreateConfirmChoiceButton(Transform parent, string name, string caption, float x, float y, float w, float h, bool destructive)
    {
        Color32 fill = destructive ? new Color32(72, 24, 19, 238) : new Color32(14, 14, 14, 238);
        Color32 border = destructive ? new Color32(138, 78, 62, 210) : new Color32(78, 70, 54, 195);

        GameObject borderObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        borderObj.transform.SetParent(parent, false);
        InventoryPageStyle.ReferenceRect(borderObj.transform, x, y, w, h);

        Image borderImg = borderObj.GetComponent<Image>();
        borderImg.color = Color.white;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObj.transform.SetParent(borderObj.transform, false);
        RectTransform fillRect = (RectTransform)fillObj.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(1.5f, 1.5f);
        fillRect.offsetMax = new Vector2(-1.5f, -1.5f);
        Image fillImg = fillObj.GetComponent<Image>();
        fillImg.color = fill;
        fillImg.raycastTarget = false;

        CreateLabel(borderObj.transform, "Caption", caption, 0f, 0f, w, h, 20f, TextAlignmentOptions.Center, InventoryPageStyle.Text);

        Button btn = borderObj.GetComponent<Button>();
        btn.targetGraphic = borderImg;
        ColorBlock cb = btn.colors;
        cb.normalColor = border;
        cb.highlightedColor = new Color32(196, 170, 114, 240);
        cb.selectedColor = new Color32(224, 196, 134, 255);
        cb.pressedColor = cb.selectedColor;
        cb.fadeDuration = 0.05f;
        btn.colors = cb;

        AttachPointerHoverFocus(btn);
        return btn;
    }

    /// <summary>当鼠标真实移动进入按钮范围时同步EventSystem焦点。</summary>
    private static void AttachPointerHoverFocus(Button button)
    {
        EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(data =>
        {
            if (button.interactable && data is ExtendedPointerEventData { device: Mouse } pointer && pointer.IsPointerMoving())
                EventSystem.current?.SetSelectedGameObject(button.gameObject, data);
        });
        trigger.triggers.Add(enter);
    }

    /// <summary>设置单个按钮的显式四方向导航目标。</summary>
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
}
