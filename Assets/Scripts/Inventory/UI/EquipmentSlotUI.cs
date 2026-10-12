using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 显示固定装备位置，把放下装备、右键卸下和拖回库存的请求交给所属面板。
/// 从左侧装备格拖回右侧库存时，这个装备格是拖拽来源：
/// OnBeginDrag → OnDrag（反复执行）→ OnEndDrag。
/// 面板依次创建预览、移动预览，最后判断是否卸下装备并清理预览。
/// 从右侧库存拖到左侧装备格时，这个装备格是接收位置：
/// EquipmentSlotUI.OnDrop → InventoryPanelUI.OnItemDroppedToEquip → 已有TryEquip。
/// 面板把库存中的装备装到这个装备位置。
/// 装备格上的原生Button把手柄确认或鼠标左键点击交给ConfirmSelection，再由面板决定换装或打开卸下菜单。
/// </summary>
public class EquipmentSlotUI : InventorySlotUI, IDropHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    /// <summary>这个视图显示的装备位置；面板用它查询当前装备，数组中的排列顺序不决定装备位置。</summary>
    [Header("装备位置")]
    public EquipSlotType slotId;

    /// <summary>
    /// 装备格上的原生Button通过Inspector中的On Click调用本方法；手柄按叉号确认或鼠标左键点击都会执行。
    /// 面板正在选择装备部位时，本方法请求把库存装备装到slotId；平时本方法请求打开这个位置的卸下菜单。
    /// </summary>
    public void ConfirmSelection()
    {
        GetComponentInParent<InventoryPanelUI>().SubmitEquipmentSlot(this);
    }

    /// <summary>玩家右键点击装备格时，EquipmentSlotUI把自己的装备位置交给面板，请求卸下该位置的装备。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right) return;
        GetComponentInParent<InventoryPanelUI>().UnequipEquipment(slotId);
    }

    /// <summary>玩家左键拖动装备位置时，装备格通知面板显示当前装备的拖拽预览。</summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            GetComponentInParent<InventoryPanelUI>().BeginEquippedDrag(this, eventData);
    }

    /// <summary>玩家移动鼠标时，装备格通知面板移动预览，不移动原装备格。</summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            GetComponentInParent<InventoryPanelUI>().UpdateItemDrag(eventData);
    }

    /// <summary>玩家松开左键时，装备格把装备位置和鼠标落点交给面板，决定卸下装备或取消拖拽。</summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            GetComponentInParent<InventoryPanelUI>().EndEquippedDrag(slotId, eventData);
    }

    /// <summary>Unity在装备格上松开拖拽时回调；把左键拖动的库存物品和slotId交给面板，面板检查物品能否装备。</summary>
    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || eventData.pointerDrag == null) return;
        InventoryItemDragUI source = eventData.pointerDrag.GetComponent<InventoryItemDragUI>();
        InventoryPanelUI panel = GetComponentInParent<InventoryPanelUI>();
        if (source != null && panel != null) panel.OnItemDroppedToEquip(source, slotId);
    }
}
