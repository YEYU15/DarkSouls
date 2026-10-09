using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个物品格子视图，显示传入物品的图标、名称和数量，并把鼠标悬浮事件交给共用说明框。
/// 这个脚本不拥有库存、不读取按键，也不负责添加、扣除、装备或使用物品。
/// </summary>
public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
{
    /// <summary>格子视图把物品图标交给这个Image组件显示；没有图标时隐藏图片，避免显示白色方块。</summary>
    [Header("格子内的显示组件")]
    public Image iconImage;
    /// <summary>格子视图把物品名称交给这个TextMeshPro文字组件显示。</summary>
    public TMP_Text itemNameText;
    /// <summary>格子视图把大于1的数量显示在角标上；数量为1时隐藏角标。</summary>
    public TMP_Text countText;

    /// <summary>面板或HUD交给格子的共用说明框；没有绑定时保留原来的格子显示。</summary>
    private TooltipUI _tooltip;
    /// <summary>格子最后一次显示的物品定义，只用于悬浮说明，不保存库存身份。</summary>
    private ItemData _displayedItem;
    /// <summary>格子显示的数量；库存格是当前堆叠数量，装备格为1，快捷绑定格是真实库存总量。</summary>
    protected long DisplayCount { get; set; }

    /// <summary>面板生成格子或HUD启用时，把同一个说明框交给视图，不创建独立说明框。</summary>
    public void BindTooltip(TooltipUI tooltip)
    {
        _tooltip = tooltip;
    }

    /// <summary>鼠标进入有物品的格子时显示说明；正在拖拽物品时不显示目标格的说明。</summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_tooltip != null && _displayedItem != null && !eventData.dragging)
            _tooltip.Show(_displayedItem, DisplayCount, eventData.position, eventData.enterEventCamera);
    }

    /// <summary>鼠标在格子内移动时移动说明框；拖拽开始后隐藏说明框，不挡住拖拽预览。</summary>
    public void OnPointerMove(PointerEventData eventData)
    {
        if (_tooltip == null) return;
        if (eventData.dragging) _tooltip.Hide();
        else _tooltip.FollowMouse(eventData.position, eventData.enterEventCamera);
    }

    /// <summary>鼠标离开格子时隐藏共用说明框。</summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        _tooltip?.Hide();
    }

    /// <summary>格子被隐藏或销毁时隐藏说明，避免列表重建或界面关闭后留下旧物品信息。</summary>
    protected void OnDisable()
    {
        _tooltip?.Hide();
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

        _tooltip?.Hide();
        _displayedItem = item;
        DisplayCount = count;

        // 格子视图更新图标；物品没有配置图标时，名称和数量仍可以正常显示。
        if (iconImage != null)
        {
            iconImage.sprite = item.icon;
            iconImage.enabled = item.icon != null;
        }

        // 格子视图直接显示物品定义里的名称，不把名称当成物品编号。
        if (itemNameText != null) itemNameText.text = item.itemName;

        // 数量大于1：格子视图写入数量并显示角标；数量为1：格子视图清掉旧数字并隐藏角标。
        if (countText != null)
        {
            countText.text = count > 1 ? count.ToString() : string.Empty;
            countText.enabled = count > 1;
        }
    }

    /// <summary>清空图标、名称和数量角标；不关闭格子根物体，也不删除库存中的物品。</summary>
    public void Clear()
    {
        _tooltip?.Hide();
        _displayedItem = null;
        DisplayCount = 0;
        if (iconImage != null)
        {
            iconImage.sprite = null;
            iconImage.enabled = false;
        }

        if (itemNameText != null) itemNameText.text = string.Empty;

        if (countText != null)
        {
            countText.text = string.Empty;
            countText.enabled = false;
        }
    }
}
