using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>主菜单显示已有功能入口和随身包摘要；确认后进入原背包，暂停由InventoryManager统一管理。</summary>
public class MainMenuUI : MonoBehaviour
{
    /// <summary>左侧装备、背包和返回游戏按钮。</summary>
    public Button[] menuButtons;
    /// <summary>右侧六个随身包入口，确认后选中背包里的对应编辑位置。</summary>
    public Button[] pouchButtons;
    /// <summary>随身包真实物品图标；空绑定时隐藏。</summary>
    public Image[] pouchIcons;
    /// <summary>每格的名称和库存数量。</summary>
    public TMP_Text[] pouchLabels;
    /// <summary>底部显示当前入口的说明和最近使用设备的按键。</summary>
    public TMP_Text helpText;
    /// <summary>当前玩家的库存与界面管理器，由打开入口传入。</summary>
    private InventoryManager _inventory;
    /// <summary>进入背包前的主菜单选择，返回时恢复。</summary>
    private GameObject _lastSelected;

    /// <summary>为现有按钮登记一次确认回调；按钮方向导航使用预制体中的显式关系。</summary>
    private void Awake()
    {
        ApplyAppearance();
        menuButtons[0].onClick.AddListener(OpenEquipment);
        menuButtons[1].onClick.AddListener(OpenInventory);
        menuButtons[2].onClick.AddListener(CloseMenu);
        for (int i = 0; i < pouchButtons.Length; i++)
        {
            int index = i;
            pouchButtons[i].onClick.AddListener(() => OpenPouch(index));
        }
    }

    /// <summary>用原有按钮布置左侧入口和右上六格随身包，中央保留游戏画面。</summary>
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
        entries.Find("Heading").gameObject.SetActive(false);
        entries.Find("Rule").gameObject.SetActive(false);
        pouch.Find("Rule").gameObject.SetActive(false);
        pouch.Find("PouchNote").gameObject.SetActive(false);
        InventoryPageStyle.ReferenceRect(entries, 43f, 180f, 240f, 240f);
        InventoryPageStyle.ReferenceRect(pouch, -200f, 178f, 177f, 255f);
        var pouchRect = (RectTransform)pouch;
        pouchRect.anchorMin = pouchRect.anchorMax = Vector2.one;
        InventoryPageStyle.ReferenceRect(footer, -575f, -103f, 535f, 69f);
        var footerRect = (RectTransform)footer;
        footerRect.anchorMin = footerRect.anchorMax = Vector2.right;
        InventoryPageStyle.ReferenceRect(helpText.transform, 0f, 0f, 535f, 69f);
        InventoryPageStyle.ReferenceText(helpText, 18f, TextAlignmentOptions.TopRight);

        for (int i = 0; i < menuButtons.Length; i++)
        {
            var button = menuButtons[i];
            InventoryPageStyle.ReferenceRect(button.transform, 0f, i * 80f, 236f, 60f);
            var title = button.transform.Find("Title").GetComponent<TMP_Text>();
            InventoryPageStyle.ReferenceRect(title.transform, 73f, 0f, 159f, 60f);
            InventoryPageStyle.ReferenceText(title, 22f, TextAlignmentOptions.MidlineLeft);
            button.transform.Find("Description").gameObject.SetActive(false);
            InventoryPageStyle.AddIcon(button.transform, "EmblemFrame", InventoryPageStyle.SlotSurface, 0f, 0f, 60f, 60f);
            InventoryPageStyle.AddIcon(button.transform, "Emblem", InventoryPageStyle.Emblem(i), -4f, -4f, 68f, 68f);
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
    }

    /// <summary>鼠标主动移入时同步焦点，停着的指针不会抢走键盘或手柄焦点。</summary>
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

    /// <summary>读取真实随身包绑定后显示菜单；不使用物品，不修改库存。</summary>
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

    /// <summary>记录当前菜单焦点，并按最近使用的设备更新底部按键提示。</summary>
    private void LateUpdate()
    {
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(transform)) _lastSelected = selected;
        int pouch = System.Array.FindIndex(pouchButtons, button => button.gameObject == selected);
        bool gamepad = _inventory.panelUI.quickbarHUD.input.UIPromptSource == InputSource.Gamepad;
        string slot = pouch >= 0 ? (_inventory.GetPouchSlot(pouch)?.itemName ?? "未绑定") + " · 编辑随身包\n" : string.Empty;
        helpText.text = slot + (gamepad ? "十字键 / 摇杆 选择    × 确认    ○ 返回    Options 关闭"
            : "方向键 选择    E / Enter / 左键 确认    Q / Esc 关闭");
    }

    /// <summary>装备入口显示装备页，并把焦点交给第一个装备位置。</summary>
    private void OpenEquipment()
    {
        _inventory.EnterInventory(equipment: true);
        _lastSelected = menuButtons[0].gameObject;
        EventSystem.current.SetSelectedGameObject(_inventory.panelUI.equipmentSlots[0].gameObject);
    }

    /// <summary>背包入口进入已有分类和物品列表。</summary>
    private void OpenInventory()
    {
        _inventory.EnterInventory();
        _lastSelected = menuButtons[1].gameObject;
    }

    /// <summary>随身包入口进入原快捷编辑区域；主菜单中不直接使用或解绑物品。</summary>
    private void OpenPouch(int index)
    {
        _inventory.EnterInventory();
        _lastSelected = pouchButtons[index].gameObject;
        _inventory.panelUI.quickbarHUD.FocusPouchEditor(index);
    }

    /// <summary>返回游戏按钮复用管理器的关闭入口，恢复时间和鼠标状态。</summary>
    private void CloseMenu()
    {
        _inventory.Close();
    }

    /// <summary>隐藏时清理本菜单的焦点，避免不可见按钮继续接收确认。</summary>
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
