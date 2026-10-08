using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>给库存中的装备和消耗品添加拖拽入口；装备位置负责换装，快捷位置负责绑定，本组件只把拖拽预览交给面板。</summary>
public class InventoryItemDragUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    /// <summary>生成这个库存格子的面板；格子把显示、移动和清理拖拽预览的请求交给这个面板。</summary>
    private InventoryPanelUI _panel;
    /// <summary>面板生成格子时传入的库存下标；玩家放下装备后，面板把这个下标交给TryEquip。</summary>
    public int SourceIndex { get; private set; } = -1;
    /// <summary>这个格子显示的物品定义；面板用它显示预览，放下位置决定换装或快捷绑定。</summary>
    public ItemData Item { get; private set; }

    /// <summary>面板生成装备或消耗品格子后传入库存下标和物品定义；不由Inspector填写下标。</summary>
    public void Bind(InventoryPanelUI panel, int sourceIndex, ItemData item)
    {
        _panel = panel;
        SourceIndex = sourceIndex;
        Item = item;
    }

    /// <summary>Unity在左键拖动超过距离阈值时调用这个方法，格子通知面板显示装备预览。</summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            _panel.BeginItemDrag(GetComponent<InventorySlotUI>(), Item, eventData);
    }

    /// <summary>Unity在拖动过程中回调，让预览跟随鼠标；不移动库存格子的实际位置。</summary>
    public void OnDrag(PointerEventData eventData)
    {
        _panel.UpdateItemDrag(eventData);
    }

    /// <summary>Unity在松开鼠标后回调；换装或绑定由目标的OnDrop处理，这里只清理拖拽预览。</summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        _panel.CancelItemDrag();
    }
}
