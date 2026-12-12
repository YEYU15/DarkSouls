using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// 显示固定装备位置，把放下装备、辅助菜单和拖回库存的请求交给所属面板。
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

    /// <summary>手部槽角标，独立显示实际持有状态。</summary>
    private TMP_Text _handMarker;
    /// <summary>这个槽中装备的攻击力，用于普通装备详情。</summary>
    internal float? EquipmentAttack { get; set; }

    /// <summary>沿用现有部位文字组件显示槽位编号。</summary>
    internal void BindHandMarker(TMP_Text label)
    {
        _handMarker = label;
        SetHeldMarker(false);
    }

    /// <summary>更新真实持有状态；角标独立于鼠标及手柄焦点框。</summary>
    internal void SetHeldMarker(bool held)
    {
        if (_handMarker == null) return;
        _handMarker.text = held ? $"{slotId.Index() + 1} · 持用" : $"{slotId.Index() + 1}";
        _handMarker.color = held ? InventoryPageStyle.HeldText : InventoryPageStyle.MutedText;
    }

    /// <summary>
    /// 装备格上的原生Button通过Inspector中的On Click调用本方法；手柄按叉号确认或鼠标左键点击都会执行。
    /// 背包正在选择部位时确认换装，从装备页选择部位时打开候选列表。
    /// </summary>
    public void ConfirmSelection()
    {
        GetComponentInParent<InventoryPanelUI>().SubmitEquipmentSlot(this);
    }

    /// <summary>右键点击装备格时打开辅助菜单，由玩家确认卸下。</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right) return;
        GetComponentInParent<InventoryPanelUI>().OpenEquipmentMenu(this);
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
