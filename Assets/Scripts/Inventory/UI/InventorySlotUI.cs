using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个物品格子视图，显示传入物品的图标、名称和数量，把鼠标指向和手柄选择交给右侧详情。
/// 这个脚本不拥有库存、不读取按键，也不负责添加、扣除、装备或使用物品。
/// </summary>
public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, ISelectHandler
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
    /// <summary>空位置图标的颜色和透明度；装备轮廓可以略微提亮，快捷空位仍与真实物品区分。</summary>
    public Color emptyIconColor = new Color(0.5f, 0.47f, 0.42f, 0.35f);
    /// <summary>没有物品时显示的说明，例如未装备或未绑定；默认留空，保留普通战斗HUD的原有显示。</summary>
    public string emptyLabel = string.Empty;

    /// <summary>面板或HUD交给格子的共用说明框；没有绑定时保留原来的格子显示。</summary>
    private TooltipUI _tooltip;
    /// <summary>格子最后一次显示的物品定义，只用于右侧详情，不保存库存身份。</summary>
    private ItemData _displayedItem;
    /// <summary>格子显示的数量；库存格是当前堆叠数量，装备格为1，快捷绑定格是真实库存总量。</summary>
    protected long DisplayCount { get; set; }

    /// <summary>面板生成格子或HUD启用时，把同一个说明框交给视图，不创建独立说明框。</summary>
    public void BindTooltip(TooltipUI tooltip)
    {
        _tooltip = tooltip;
    }

    /// <summary>鼠标进入格子时更新右侧详情；正在拖拽物品时保留来源物品的说明。</summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!eventData.dragging) ShowDetails();
    }

    /// <summary>Unity在手柄方向移动或鼠标选择格子时调用，装备、库存和快捷位置共用同一个详情入口。</summary>
    public void OnSelect(BaseEventData eventData)
    {
        ShowDetails();
    }

    /// <summary>格子选择或当前内容刷新后，把最后显示的物品和数量交给固定详情区；不改变界面焦点。</summary>
    public void ShowDetails()
    {
        _tooltip?.Show(_displayedItem, DisplayCount);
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
        if (iconImage != null)
        {
            iconImage.sprite = emptyIcon;
            iconImage.enabled = emptyIcon != null;
            iconImage.color = emptyIconColor;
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
