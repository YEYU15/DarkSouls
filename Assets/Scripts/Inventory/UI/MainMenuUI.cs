using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>局内暂停一级主菜单：左侧提供装备、背包、脱离卡死、返回标题画面与返回游戏五项入口，右上显示六格随身包摘要。</summary>
public class MainMenuUI : MonoBehaviour
{
    /// <summary>左侧装备、背包、脱离卡死、返回标题画面和返回游戏五个按钮。</summary>
    public Button[] menuButtons;

    /// <summary>右侧六个随身包入口，确认后进入背包里的对应编辑位置。</summary>
    public Button[] pouchButtons;

    /// <summary>随身包真实物品图标；空绑定时显示空槽浮雕。</summary>
    public Image[] pouchIcons;

    /// <summary>每格随身包的当前库存数量文本。</summary>
    public TMP_Text[] pouchLabels;

    /// <summary>右下角显示当前聚焦入口说明与最近使用设备按键提示的文本。</summary>
    public TMP_Text helpText;

    /// <summary>当前玩家的库存与暂停会话管理器，由打开入口传入。</summary>
    private InventoryManager _inventory;

    /// <summary>进入二级页面前记录的主菜单按钮焦点，返回一级菜单时恢复。</summary>
    private GameObject _lastSelected;

    /// <summary>补齐旧预制体缺失的脱离卡死与返回标题按钮，布置视觉样式并登记按钮确认回调。</summary>
    private void Awake()
    {
        EnsureFiveMenuButtons();
        ApplyAppearance();

        menuButtons[0].onClick.AddListener(OpenEquipment);
        menuButtons[1].onClick.AddListener(OpenInventory);
        menuButtons[2].onClick.AddListener(ExecuteUnstuck);
        menuButtons[3].onClick.AddListener(ReturnToTitleScreen);
        menuButtons[4].onClick.AddListener(CloseMenu);

        for (int i = 0; i < pouchButtons.Length; i++)
        {
            int index = i;
            pouchButtons[i].onClick.AddListener(() => OpenPouch(index));
        }
    }

    /// <summary>兼容仅序列化了三项按钮的现有场景实例或预制体，在运行时自动补齐“脱离卡死”与“返回标题画面”两项按钮并重建方向键导航。</summary>
    private void EnsureFiveMenuButtons()
    {
        if (menuButtons == null || menuButtons.Length == 5 || menuButtons.Length < 3)
            return;

        Button equipBtn = menuButtons[0];
        Button invBtn = menuButtons[1];
        Button returnGameBtn = menuButtons[2];
        Transform parent = equipBtn.transform.parent;

        Button unstuckBtn = CloneMenuEntryButton(invBtn, parent, "Entry_Unstuck", "脱离卡死");
        Button returnTitleBtn = CloneMenuEntryButton(invBtn, parent, "Entry_ReturnTitle", "返回标题画面");
        returnGameBtn.transform.SetAsLastSibling();

        menuButtons = new[] { equipBtn, invBtn, unstuckBtn, returnTitleBtn, returnGameBtn };
    }

    /// <summary>从现有主菜单按钮复制出干净的新条目按钮并清空旧持久化监听。</summary>
    private static Button CloneMenuEntryButton(Button template, Transform parent, string objectName, string titleText)
    {
        GameObject cloneObj = Instantiate(template.gameObject, parent, false);
        cloneObj.name = objectName;
        // 清理可能随模板复制过来的重复子图标，随后由ApplyAppearance统一布置。
        Transform oldFrame = cloneObj.transform.Find("EmblemFrame");
        if (oldFrame != null) DestroyImmediate(oldFrame.gameObject);
        Transform oldEmblem = cloneObj.transform.Find("Emblem");
        if (oldEmblem != null) DestroyImmediate(oldEmblem.gameObject);

        TMP_Text title = cloneObj.transform.Find("Title")?.GetComponent<TMP_Text>();
        if (title != null) title.text = titleText;

        Button btn = cloneObj.GetComponent<Button>();
        btn.onClick = new Button.ButtonClickedEvent();
        return btn;
    }

    /// <summary>按1600×900参考坐标布置左侧五项入口与右上六格随身包，中央保留游戏实机画面，并建立完整的双向键盘手柄导航。</summary>
    private void ApplyAppearance()
    {
        InventoryPageStyle.StyleMainMenuShade(transform.Find("Shade").GetComponent<Image>());
        Transform entries = menuButtons[0].transform.parent;
        Transform pouch = pouchButtons[0].transform.parent;
        Transform footer = helpText.transform.parent;
        foreach (Transform region in new[] { entries, pouch, footer })
        {
            var image = region.GetComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = false;
        }

        entries.Find("Heading")?.gameObject.SetActive(false);
        entries.Find("Rule")?.gameObject.SetActive(false);
        pouch.Find("Rule")?.gameObject.SetActive(false);
        pouch.Find("PouchNote")?.gameObject.SetActive(false);

        InventoryPageStyle.ReferenceRect(entries, 43f, 156f, 254f, 396f);
        InventoryPageStyle.ReferenceRect(pouch, -200f, 178f, 177f, 255f);
        var pouchRect = (RectTransform)pouch;
        pouchRect.anchorMin = pouchRect.anchorMax = Vector2.one;

        InventoryPageStyle.ReferenceRect(footer, -595f, -103f, 555f, 72f);
        var footerRect = (RectTransform)footer;
        footerRect.anchorMin = footerRect.anchorMax = Vector2.right;
        InventoryPageStyle.ReferenceRect(helpText.transform, 0f, 0f, 555f, 72f);
        InventoryPageStyle.ReferenceText(helpText, 18f, TextAlignmentOptions.TopRight);

        int[] emblemMap = { 0, 1, 6, 7, 2 };
        string[] expectedTitles = { "装备", "背包", "脱离卡死", "返回标题画面", "返回游戏" };

        for (int i = 0; i < menuButtons.Length; i++)
        {
            var button = menuButtons[i];
            InventoryPageStyle.ReferenceRect(button.transform, 0f, i * 78f, 250f, 60f);
            var title = button.transform.Find("Title").GetComponent<TMP_Text>();
            if (i < expectedTitles.Length)
                title.text = expectedTitles[i];
            InventoryPageStyle.ReferenceRect(title.transform, 73f, 0f, 174f, 60f);
            InventoryPageStyle.ReferenceText(title, 22f, TextAlignmentOptions.MidlineLeft);
            button.transform.Find("Description")?.gameObject.SetActive(false);

            int emblemIdx = i < emblemMap.Length ? emblemMap[i] : 2;
            InventoryPageStyle.AddIcon(button.transform, "EmblemFrame", InventoryPageStyle.SlotSurface, 0f, 0f, 60f, 60f);
            InventoryPageStyle.AddIcon(button.transform, "Emblem", InventoryPageStyle.Emblem(emblemIdx), -4f, -4f, 68f, 68f);

            button.image.sprite = InventoryPageStyle.HeaderBand;
            button.image.type = Image.Type.Simple;
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color32(221, 199, 155, 148);
            colors.selectedColor = new Color32(245, 222, 178, 235);
            colors.pressedColor = colors.selectedColor;
            colors.colorMultiplier = 1f;
            button.colors = colors;
            FocusOnPointerEnter(button);
        }

        var heading = pouch.Find("PouchHeading").GetComponent<TMP_Text>();
        InventoryPageStyle.ReferenceRect(heading.transform, 27f, 0f, 146f, 26f);
        InventoryPageStyle.ReferenceText(heading, 20f);
        InventoryPageStyle.AddIcon(pouch, "PouchEmblem", InventoryPageStyle.Emblem(1), 3f, 1f, 23f, 23f);

        for (int i = 0; i < pouchButtons.Length; i++)
        {
            var button = pouchButtons[i];
            InventoryPageStyle.ReferenceRect(button.transform, 26f + i % 2 * 68f, 32f + i / 2 * 74f, 65f, 70f);
            button.image.sprite = InventoryPageStyle.SlotSurface;
            button.image.type = Image.Type.Simple;
            Image focus = InventoryPageStyle.AddIcon(button.transform, "PouchFocus", null, 0f, 0f, 65f, 70f);
            focus.preserveAspect = false;
            focus.transform.SetAsFirstSibling();
            InventoryPageStyle.StyleSlotFocus(button, focus);
            InventoryPageStyle.ReferenceRect(pouchIcons[i].transform, 7f, 7f, 51f, 56f);
            InventoryPageStyle.ReferenceRect(pouchLabels[i].transform, 24f, 47f, 36f, 19f);
            InventoryPageStyle.ReferenceText(pouchLabels[i], 14f, TextAlignmentOptions.BottomRight);
            var direction = button.transform.Find("Direction").GetComponent<TMP_Text>();
            direction.gameObject.SetActive(i < 4);
            direction.text = i switch { 0 => "↑", 1 => "↓", 2 => "←", _ => "→" };
            InventoryPageStyle.ReferenceRect(direction.transform, 4f, 3f, 19f, 17f);
            InventoryPageStyle.ReferenceText(direction, 14f);
            direction.color = InventoryPageStyle.MutedText;
            FocusOnPointerEnter(button);
        }

        RebuildExplicitNavigation();
    }

    /// <summary>重新连接左侧五项功能按钮与右侧六格随身包之间的上下左右显式导航目标。</summary>
    private void RebuildExplicitNavigation()
    {
        if (menuButtons == null || pouchButtons == null || pouchButtons.Length < 6) return;

        for (int i = 0; i < menuButtons.Length; i++)
        {
            int pouchRow = Mathf.Clamp(i, 0, 2);
            SetNavigation(
                menuButtons[i],
                up: i > 0 ? menuButtons[i - 1] : null,
                down: i < menuButtons.Length - 1 ? menuButtons[i + 1] : null,
                left: null,
                right: pouchButtons[pouchRow * 2]);
        }

        int[] leftMenuTargets = { 0, 2, 4 };
        for (int i = 0; i < 6; i++)
        {
            int row = i / 2;
            int leftTargetIndex = Mathf.Min(leftMenuTargets[row], menuButtons.Length - 1);
            SetNavigation(
                pouchButtons[i],
                up: i >= 2 ? pouchButtons[i - 2] : null,
                down: i < 4 ? pouchButtons[i + 2] : null,
                left: (i % 2 == 0) ? menuButtons[leftTargetIndex] : pouchButtons[i - 1],
                right: (i % 2 == 0) ? pouchButtons[i + 1] : null);
        }
    }

    /// <summary>将单个按钮的导航模式设为Explicit并绑定四个方向的目标控件。</summary>
    private static void SetNavigation(Button button, Selectable up, Selectable down, Selectable left, Selectable right)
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

    /// <summary>鼠标主动移动滑入按钮时同步界面焦点，静止的光标不抢夺键盘或手柄焦点。</summary>
    private static void FocusOnPointerEnter(Button button)
    {
        var trigger = button.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(data =>
        {
            if (data is ExtendedPointerEventData { device: Mouse } pointer && pointer.IsPointerMoving())
                EventSystem.current.SetSelectedGameObject(button.gameObject, data);
        });
        trigger.triggers.Add(enter);
    }

    /// <summary>读取真实随身包绑定后显示一级主菜单，不消耗物品、不改变库存。</summary>
    public void Show(InventoryManager inventory)
    {
        _inventory = inventory;
        gameObject.SetActive(true);
        for (int i = 0; i < pouchButtons.Length; i++)
        {
            ItemData item = inventory.GetPouchSlot(i);
            pouchIcons[i].sprite = item != null ? item.icon : InventoryPageStyle.EmptyRelief(8);
            pouchIcons[i].color = item != null ? Color.white : new Color32(121, 119, 101, 153);
            pouchIcons[i].enabled = pouchIcons[i].sprite != null;
            pouchLabels[i].text = item != null ? inventory.GetItemCount(item).ToString() : string.Empty;
        }
        EventSystem.current.SetSelectedGameObject(_lastSelected != null ? _lastSelected : menuButtons[0].gameObject);
    }

    /// <summary>记录当前主菜单按钮焦点，并按聚焦功能项与最近使用设备刷新右下角说明文字。</summary>
    private void LateUpdate()
    {
        if (_inventory == null) return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(transform)) _lastSelected = selected;

        int pouch = System.Array.FindIndex(pouchButtons, button => button.gameObject == selected);
        bool gamepad = _inventory.panelUI.quickbarHUD.input.UIPromptSource == InputSource.Gamepad;

        string contextNote = string.Empty;
        if (pouch >= 0)
            contextNote = (_inventory.GetPouchSlot(pouch)?.itemName ?? "未绑定") + " · 编辑随身包\n";
        else if (menuButtons.Length >= 5 && selected == menuButtons[2].gameObject)
            contextNote = "<color=#D9C69E>搜索附近净空地面并恢复角色行动</color>\n";
        else if (menuButtons.Length >= 5 && selected == menuButtons[3].gameObject)
            contextNote = "<color=#D9C69E>保存当前存档进度并返回开始界面</color>\n";

        helpText.text = contextNote + (gamepad
            ? "十字键 / 摇杆 选择    × 确认    ○ 返回    Options 关闭"
            : "方向键 选择    E / Enter / 左键 确认    Q / Esc 关闭");
    }

    /// <summary>装备入口打开装备页并将焦点交给第一个装备槽。</summary>
    private void OpenEquipment()
    {
        _inventory.EnterInventory(equipment: true);
        _lastSelected = menuButtons[0].gameObject;
        EventSystem.current.SetSelectedGameObject(_inventory.panelUI.equipmentSlots[0].gameObject);
    }

    /// <summary>背包入口打开已有分类与物品列表。</summary>
    private void OpenInventory()
    {
        _inventory.EnterInventory();
        _lastSelected = menuButtons[1].gameObject;
    }

    /// <summary>脱离卡死入口：先关闭主菜单解除游戏暂停，再将玩家安全移至附近净空导航地面并恢复站立状态。</summary>
    private void ExecuteUnstuck()
    {
        _lastSelected = menuButtons[0].gameObject;
        _inventory.Close();
        QuickTravelHUD.UnstuckCurrentPlayer();
    }

    /// <summary>返回标题画面入口：同步保存当前激活存档槽位的进度并切回《又是类魂》独立开始界面。</summary>
    private void ReturnToTitleScreen()
    {
        _lastSelected = menuButtons[0].gameObject;
        if (SaveGameManager.Instance != null)
            SaveGameManager.Instance.SaveAndReturnToTitle();
        else
            _inventory.Close();
    }

    /// <summary>随身包入口进入原快捷绑定编辑区域。</summary>
    private void OpenPouch(int index)
    {
        _inventory.EnterInventory();
        _lastSelected = pouchButtons[index].gameObject;
        _inventory.panelUI.quickbarHUD.FocusPouchEditor(index);
    }

    /// <summary>返回游戏按钮复用背包管理器的关闭入口，恢复时间流速与光标状态。</summary>
    private void CloseMenu()
    {
        _inventory.Close();
    }

    /// <summary>隐藏一级主菜单时清理焦点，防止隐藏后的按钮继续接收确认提交。</summary>
    private void OnDisable()
    {
        if (EventSystem.current == null) return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(transform))
        {
            _lastSelected = selected;
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
