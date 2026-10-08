using TMPro;
using UnityEngine;

/// <summary>常驻显示主快捷栏五格和随身包六格，监听绑定及库存变化；背包打开时允许编辑，本批不使用道具。</summary>
public class QuickbarHUD : MonoBehaviour
{
    /// <summary>HUD查询和编辑的玩家背包；在Inspector绑定当前玩家的InventoryManager。</summary>
    public InventoryManager inventory;
    /// <summary>主快捷栏五个固定视图，数组按栏内下标0到4排列。</summary>
    public QuickbarSlotUI[] quickbarSlots;
    /// <summary>随身包六个固定视图，数组按栏内下标0到5排列。</summary>
    public QuickbarSlotUI[] pouchSlots;
    /// <summary>显示绑定失败的原因；可不配置，不参与鼠标射线检测。</summary>
    public TMP_Text bindingFeedback;

    /// <summary>HUD启用时登记绑定和库存监听，再读取最新内容；登记监听本身不会执行刷新。</summary>
    private void OnEnable()
    {
        inventory.OnQuickbarChanged += RefreshSlot;
        inventory.OnInventoryChanged += RefreshAll;
        RefreshAll();
    }

    /// <summary>HUD停用时取消监听，避免停用的画面继续接收数据更新。</summary>
    private void OnDisable()
    {
        inventory.OnQuickbarChanged -= RefreshSlot;
        inventory.OnInventoryChanged -= RefreshAll;
    }

    /// <summary>快捷格调用本方法请求绑定或解绑；管理器检查背包开合、类型和存量，成功后由绑定事件刷新显示。</summary>
    public void BindSlot(QuickUseBarType barType, int index, ItemData item)
    {
        bool bound = barType == QuickUseBarType.Main ? inventory.BindQuickbar(index, item) : inventory.BindPouch(index, item);
        if (bindingFeedback != null)
            bindingFeedback.text = bound ? string.Empty : "请打开背包，只能绑定库存中的消耗品。";
    }

    /// <summary>HUD根据栏类型和栏内下标刷新一个快捷格，显示该格绑定的物品和背包里的总数量。</summary>
    public void RefreshSlot(QuickUseBarType barType, int index)
    {
        // barType为Main时查询主快捷栏，否则查询随身包；index是该栏内的格子下标，不是背包下标。
        // item只表示这个快捷格绑定了哪种物品，不保存数量；没有绑定时为null。
        ItemData item = barType == QuickUseBarType.Main ? inventory.GetQuickbarSlot(index) : inventory.GetPouchSlot(index);

        // HUD从对应的视图数组中取出同一下标的格子，确定这次更新屏幕上的哪个位置。
        QuickbarSlotUI view = barType == QuickUseBarType.Main ? quickbarSlots[index] : pouchSlots[index];

        // GetItemCount查询这种物品在整个背包里的总数量，RenderBinding把物品和数量显示到这个快捷格。
        // 多个快捷格绑定同一种物品时，它们显示同一份库存总量，不各自保存一份数量。
        view.RenderBinding(item, inventory.GetItemCount(item));
    }

    /// <summary>库存变化或HUD启用时刷新两栏数量；不修改绑定，也不发送绑定变化事件。</summary>
    private void RefreshAll()
    {
        for (int i = 0; i < quickbarSlots.Length; i++) RefreshSlot(QuickUseBarType.Main, i);
        for (int i = 0; i < pouchSlots.Length; i++) RefreshSlot(QuickUseBarType.Pouch, i);
    }
}
