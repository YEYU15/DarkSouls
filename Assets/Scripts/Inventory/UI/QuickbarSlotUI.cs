using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>显示主快捷栏或随身包的一个绑定；编辑格接收库存拖入、右键解绑和原生Button确认，数量为零时仍显示绑定物品。</summary>
public class QuickbarSlotUI : InventorySlotUI, IDropHandler, IPointerClickHandler
{
    /// <summary>这个快捷格属于主快捷栏还是随身包，不是物品分类。</summary>
    public QuickUseBarType barType;
    /// <summary>这个快捷格在所属栏内的下标，主栏为0到4，随身包为0到5，不是库存下标。</summary>
    public int slotIndex;

    /// <summary>
    /// 背包编辑区域的原生Button通过On Click调用本方法，手柄按叉号或鼠标左键点击都会执行。
    /// 格子通过所属HUD找到当前玩家的背包面板，把自身交给SubmitQuickbarSlot；面板决定绑定到这个位置，或打开解绑菜单。
    /// 普通游戏画面中的道具格没有Button，不接收这里的确认操作。
    /// </summary>
    public void ConfirmSelection()
    {
        GetComponentInParent<QuickbarHUD>().inventory.panelUI.SubmitQuickbarSlot(this);
    }

    /// <summary>先复用原格子显示图标和名称，再显示真实库存总量；已绑定但没有库存时保留图标并显示0。</summary>
    public void RenderBinding(ItemData item, long count)
    {
        base.Render(item, 1);
        DisplayCount = count;
        if (item == null || countText == null) return;
        countText.text = count.ToString();
        countText.enabled = true;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            ShowDetails();
    }

    /// <summary>玩家把库存物品拖到这个快捷格时，格子把栏类型、栏内下标和物品定义交给HUD请求绑定。</summary>
    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || eventData.pointerDrag == null) return;
        InventoryItemDragUI source = eventData.pointerDrag.GetComponent<InventoryItemDragUI>();
        if (source != null) GetComponentInParent<QuickbarHUD>().BindSlot(barType, slotIndex, source.Item);
    }

    /// <summary>玩家右键点击快捷格时，格子请求解除绑定；库存物品和数量保持原样。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
            GetComponentInParent<QuickbarHUD>().BindSlot(barType, slotIndex, null);
    }
}
