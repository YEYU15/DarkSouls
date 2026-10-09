using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 每个库存格都可以拖动，也可以接收其他库存格放下的物品。
/// 来源格的OnBeginDrag、OnDrag、OnEndDrag负责预览；接收格的OnDrop通知面板调整库存顺序。
/// 拖到装备位置时由装备格请求换装，拖到快捷位置时由快捷格请求绑定。
/// </summary>
public class InventoryItemDragUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler
{
    /// <summary>生成这个库存格子的面板；来源格把预览请求交给面板，接收格把库存排序请求交给面板。</summary>
    private InventoryPanelUI _panel;
    /// <summary>面板生成格子时传入的真实库存下标；排序时作为来源或目标下标，换装时作为来源下标，不是分类后的显示序号。</summary>
    public int SourceIndex { get; private set; } = -1;
    /// <summary>这个格子显示的物品定义；面板用它显示预览，放下位置决定排序、换装或快捷绑定。</summary>
    public ItemData Item { get; private set; }

    /// <summary>面板生成每个库存格子后传入真实库存下标和物品定义；不由Inspector填写下标。</summary>
    public void Bind(InventoryPanelUI panel, int sourceIndex, ItemData item)
    {
        _panel = panel;
        SourceIndex = sourceIndex;
        Item = item;
    }

    /// <summary>Unity在左键拖动超过距离阈值时调用这个方法，来源格通知面板显示物品预览。</summary>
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

    /// <summary>Unity在松开鼠标后回调来源格；排序、换装或绑定由接收位置的OnDrop处理，这里只清理拖拽预览。</summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        _panel.CancelItemDrag();
    }

    /// <summary>
    /// 玩家把一个库存格拖到这个库存格后松开左键，Unity调用接收格的OnDrop。
    /// 接收格读取来源格的真实库存下标，把来源下标和自己的下标交给面板的MoveInventorySlot。
    /// 已装备物品没有InventoryItemDragUI，不在这里排序，仍由装备格自己的OnEndDrag请求卸下。
    /// </summary>
    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || eventData.pointerDrag == null) return;
        // pointerDrag是玩家拖起来的来源物体，source是来源格子上的组件，不是目标格子。
        InventoryItemDragUI source = eventData.pointerDrag.GetComponent<InventoryItemDragUI>();
        // 例如把原素瓶拖到长剑格：source是原素瓶格，执行这个OnDrop的this是长剑目标格。
        // source.SourceIndex是原素瓶的真实库存下标；这里的SourceIndex等于this.SourceIndex，是长剑的真实库存下标。
        if (source != null) _panel.MoveInventorySlot(source.SourceIndex, SourceIndex);
    }

    /// <summary>玩家右键点击库存格时，Unity调用这个方法；格子把真实库存下标交给面板，打开该物品的锁定或丢弃菜单。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
            _panel.OpenItemMenu(SourceIndex);
    }
}
