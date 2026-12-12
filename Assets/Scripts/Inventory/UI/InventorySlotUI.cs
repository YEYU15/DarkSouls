using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 单个物品格子视图，显示传入物品的图标、名称和数量，把鼠标指向和手柄选择交给固定详情。
/// 这个脚本不拥有库存、不读取按键，也不负责添加、扣除、装备或使用物品。
/// </summary>
public class InventorySlotUI : MonoBehaviour, IPointerMoveHandler, ISelectHandler, IDeselectHandler
{
    /// <summary>显示物品图标；空位置显示已配置的emptyIcon，两种图标都没有时隐藏图片，避免显示白色方块。</summary>
    [Header("格子内的显示组件")]
    public Image iconImage;
    /// <summary>格子视图把物品名称交给这个TextMeshPro文字组件显示。</summary>
    public TMP_Text itemNameText;
    /// <summary>格子视图把大于1的数量显示在角标上；数量为1时隐藏角标。</summary>
    public TMP_Text countText;

    /// <summary>库存格的边框图片，由原生Selectable改变颜色来区分普通、悬浮和选中状态。</summary>
    public Image focusFrame;
    /// <summary>库存格左上角的小锁图标，面板根据真实格子的锁定状态显示；装备和快捷格不配置。</summary>
    public Image lockIcon;
    /// <summary>空装备或空快捷位置的淡色图标；没有配置时仍隐藏图片。</summary>
    public Sprite emptyIcon;
    /// <summary>装备与快捷道具格使用的浮雕轮廓，保留原有空位图供其他界面使用。</summary>
    internal Sprite ReferenceEmptyIcon { get; set; }
    /// <summary>用于保留空槽浮雕的层次，并与真实装备图标区分。</summary>
    internal Color ReferenceEmptyIconColor { get; set; } = new Color32(111, 106, 91, 127);
    /// <summary>空位置图标的颜色和透明度；装备轮廓可以略微提亮，快捷空位仍与真实物品区分。</summary>
    public Color emptyIconColor = new Color(0.5f, 0.47f, 0.42f, 0.35f);
    /// <summary>没有物品时显示的说明，例如未装备或未绑定；默认留空，保留普通战斗HUD的原有显示。</summary>
    public string emptyLabel = string.Empty;

    /// <summary>面板或HUD交给格子的共用说明框；没有绑定时保留原来的格子显示。</summary>
    private TooltipUI _tooltip;
    /// <summary>只在换装候选格绑定，选中时更新负重预览，离开格子时清除预览。</summary>
    private InventoryPanelUI _replacementPanel;
    /// <summary>格子最后一次显示的物品定义，只用于固定详情，不保存库存身份。</summary>
    private ItemData _displayedItem;
    /// <summary>物品格右上区域的未查看标记，第一次需要显示时才生成。</summary>
    private TMP_Text _newBadge;
    /// <summary>格子显示的数量；库存格是当前堆叠数量，装备格为1，快捷绑定格是真实库存总量。</summary>
    protected long DisplayCount { get; set; }

    /// <summary>面板或HUD绑定共用说明框；换装候选格同时绑定负责预览的面板。</summary>
    public void BindTooltip(TooltipUI tooltip, InventoryPanelUI replacementPanel = null)
    {
        _tooltip = tooltip;
        _replacementPanel = replacementPanel;
    }

    /// <summary>鼠标移动到可操作的格子时同步界面焦点，让详情、确认和卸下使用同一个目标。</summary>
    public void OnPointerMove(PointerEventData eventData)
    {
        if (eventData.dragging || !eventData.IsPointerMoving() ||
            eventData is ExtendedPointerEventData { device: not Mouse }) return;

        // Unity也向上一帧悬停的格子发送移动事件，只处理这一帧实际命中的格子。
        var hit = eventData.pointerCurrentRaycast.gameObject;
        if (hit == null || !hit.transform.IsChildOf(transform)) return;

        var events = EventSystem.current;
        if (events == null || !TryGetComponent<Selectable>(out var selectable) || !selectable.IsActive() || !selectable.IsInteractable()) return;

        if (events.currentSelectedGameObject != gameObject)
            events.SetSelectedGameObject(gameObject, eventData);
        if (selectable is InventoryItemDragUI slot) slot.MarkViewed();
    }

    /// <summary>Unity在手柄方向移动或鼠标选择格子时调用，装备、库存和快捷位置共用同一个详情入口。</summary>
    public void OnSelect(BaseEventData eventData)
    {
        ShowDetails();
    }

    /// <summary>候选格失去焦点时恢复实际负重，后续选中的候选格会填写自己的预览。</summary>
    public void OnDeselect(BaseEventData eventData)
    {
        _replacementPanel?.ClearReplacementPreview();
    }

    /// <summary>格子选择或当前内容刷新后，把最后显示的物品和数量交给固定详情区；不改变界面焦点。</summary>
    public void ShowDetails()
    {
        _tooltip?.Show(_displayedItem, DisplayCount);
        if (this is EquipmentSlotUI { EquipmentAttack: float attack } && _tooltip is { UsesReferenceLayout: true })
            _tooltip.ShowHeldAttack(attack);
        if (_replacementPanel != null && _displayedItem is EquipmentData candidate)
            _replacementPanel.ShowReplacementPreview(candidate);
    }

    /// <summary>在锁定图标和数量之间显示未查看标记，沿用物品格的字体。</summary>
    internal void SetNewBadge(bool visible)
    {
        if (_newBadge == null)
        {
            if (!visible || countText == null) return;

            _newBadge = Instantiate(countText, transform, false);
            _newBadge.name = "NewBadge";
            _newBadge.text = "新";
            _newBadge.color = new Color(1f, 0.8f, 0.42f);
            _newBadge.alignment = TextAlignmentOptions.Center;
            _newBadge.raycastTarget = false;
            _newBadge.rectTransform.anchorMin = new Vector2(0.23f, 0.75f);
            _newBadge.rectTransform.anchorMax = new Vector2(0.48f, 0.96f);
            _newBadge.rectTransform.offsetMin = _newBadge.rectTransform.offsetMax = Vector2.zero;
            _newBadge.enabled = true;
        }
        _newBadge.gameObject.SetActive(visible);
    }

    /// <summary>显示一个物品及其数量；物品为空或数量不是正数时清空显示，不修改物品定义或真实库存。</summary>
    public void Render(ItemData item, int count)
    {
        // 没有物品或数量已经归零：格子视图清空旧显示，不保留上一件物品的图标和文字。
        if (item == null || count <= 0)
        {
            Clear();
            return;
        }

        _displayedItem = item;
        DisplayCount = count;

        // 格子视图更新图标并恢复正常颜色；空位置的淡色图案不能影响下一件物品。
        if (iconImage != null)
        {
            iconImage.sprite = item.icon;
            iconImage.enabled = item.icon != null;
            iconImage.color = Color.white;
        }

        // 格子视图直接显示物品定义里的名称，不把名称当成物品编号。
        if (itemNameText != null) itemNameText.text = item.itemName;

        // 数量大于1：格子视图写入数量并显示角标；数量为1：格子视图清掉旧数字并隐藏角标。
        if (countText != null)
        {
            countText.text = count > 1 ? count.ToString() : string.Empty;
            countText.enabled = count > 1;
        }
        if (lockIcon != null) lockIcon.enabled = false;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            ShowDetails();
    }

    /// <summary>清空物品名称和数量，显示已配置的空位图案与说明；不关闭格子根物体，也不删除库存中的物品。</summary>
    public void Clear()
    {
        _displayedItem = null;
        DisplayCount = 0;
        SetNewBadge(false);
        if (iconImage != null)
        {
            iconImage.sprite = ReferenceEmptyIcon != null ? ReferenceEmptyIcon : emptyIcon;
            iconImage.enabled = iconImage.sprite != null;
            iconImage.color = ReferenceEmptyIcon != null ? ReferenceEmptyIconColor : emptyIconColor;
        }

        if (itemNameText != null) itemNameText.text = emptyLabel;

        if (countText != null)
        {
            countText.text = string.Empty;
            countText.enabled = false;
        }
        if (lockIcon != null) lockIcon.enabled = false;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            ShowDetails();
    }
}
