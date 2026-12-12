using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 每个库存格都可以拖动，也可以接收其他库存格放下的物品。
/// 来源格的OnBeginDrag、OnDrag、OnEndDrag负责预览；接收格的OnDrop通知面板调整库存顺序。
/// 拖到装备位置时由装备格请求换装，拖到快捷位置时由快捷格请求绑定。
/// 同时继承Unity的Selectable，让原生界面输入模块移动选中位置并显示高亮。
/// 手柄确认键通过OnSubmit请求面板打开菜单，或确认库存移动的目标位置。
/// </summary>
public class InventoryItemDragUI : Selectable, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler, ISubmitHandler
{
    /// <summary>生成这个库存格子的面板；来源格把预览请求交给面板，接收格把库存排序请求交给面板。</summary>
    private InventoryPanelUI _panel;
    /// <summary>面板生成格子时传入的真实库存下标；排序时作为来源或目标下标，换装时作为来源下标，不是分类后的显示序号。</summary>
    public int SourceIndex { get; private set; } = -1;
    /// <summary>这个格子显示的物品定义；面板用它显示预览，放下位置决定排序、换装或快捷绑定。</summary>
    public ItemData Item { get; private set; }
    /// <summary>当前显示的这一堆物品的标识，供面板刷新后恢复选中位置。</summary>
    internal object SlotIdentity { get; private set; }

    /// <summary>面板生成每个库存格子后传入真实库存下标和格子快照。</summary>
    public void Bind(InventoryPanelUI panel, int sourceIndex, InventorySlot snapshot)
    {
        _panel = panel;
        SourceIndex = sourceIndex;
        Item = snapshot.item;
        SlotIdentity = snapshot.Identity;
        // 原生Selectable只改变细边框的颜色，格子底色和物品图标保持原样。
        targetGraphic = GetComponent<InventorySlotUI>().focusFrame;
        ColorBlock slotColors = colors;
        slotColors.normalColor = new Color(0.35f, 0.29f, 0.21f);
        slotColors.highlightedColor = new Color(0.65f, 0.52f, 0.32f);
        slotColors.selectedColor = new Color(1f, 0.76f, 0.36f);
        slotColors.pressedColor = slotColors.selectedColor;
        // 方向键切换时立即显示边框颜色，避免颜色渐变让选中反馈显得滞后。
        slotColors.fadeDuration = 0f;
        targetGraphic.color = Color.white;
        colors = slotColors;
    }

    /// <summary>Unity选中格子时显示高亮；方向导航时滚动到可见区域，鼠标选中时保留列表位置。</summary>
    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        _panel.RememberInventorySlot(gameObject);
        if (eventData is AxisEventData) MarkViewed();
        if (eventData is not PointerEventData)
            _panel.ScrollToInventorySlot((RectTransform)transform);
    }

    /// <summary>
    /// Submit表示“确认操作”；OnSubmit是当前选中的UI收到确认操作后，由Unity调用的方法。
    /// 当前场景使用Unity的默认UI输入配置：PS手柄叉号键（×）是手柄下方的buttonSouth按钮，Unity给它标记了Submit用途。
    /// 玩家选中这个库存格并按叉号后，EventSystem的UI输入模块通过ISubmitHandler接口调用本方法，不需要我们手动调用。
    /// 本方法把当前格子交给面板的SubmitInventorySlot；平时打开操作菜单，正在移动物品时把这个格子作为目标位置。
    /// </summary>
    public void OnSubmit(BaseEventData eventData)
    {
        MarkViewed();
        _panel.SubmitInventorySlot(this);
    }

    /// <summary>通知面板玩家主动查看了这一格，程序自动选中格子时不调用。</summary>
    internal void MarkViewed()
    {
        _panel.MarkAcquisitionViewed(Item);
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

    /// <summary>左键执行确认，右键打开库存辅助菜单。拖拽由 Unity 的拖拽事件处理。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            MarkViewed();
            _panel.OpenItemMenu(SourceIndex);
        }
        else if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging)
        {
            MarkViewed();
            _panel.SubmitInventorySlot(this);
        }
    }
}
