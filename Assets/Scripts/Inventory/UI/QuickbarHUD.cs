using TMPro;
using UnityEngine;

/// <summary>平时显示四向装备和当前道具，长按时显示随身包前四格，打开背包时显示全部绑定位置供编辑。</summary>
[DefaultExecutionOrder(100)] // HUD在InputManager的LateUpdate复制长按状态之后再切换显示。
public class QuickbarHUD : MonoBehaviour
{
    /// <summary>HUD查询和编辑的玩家背包；在Inspector绑定当前玩家的InventoryManager。</summary>
    public InventoryManager inventory;
    /// <summary>当前玩家的输入代理；HUD只读取它已经采集的PouchMode，不重新判断长按或领取快照。</summary>
    public InputManager input;
    /// <summary>背包打开时显示的绑定编辑区域，包含主栏五格、随身包六格和编辑提示。</summary>
    public GameObject bindingEditor;
    /// <summary>普通游戏状态显示的四向区域：左手、右手、法术占位和当前道具。</summary>
    public GameObject gameplayDisplay;
    /// <summary>长按E或三角键进入随身包模式时显示的四向区域，松开后隐藏。</summary>
    public GameObject pouchDisplay;
    /// <summary>普通四向区域的左手装备视图，只显示已有装备，不接收换装或卸下操作。</summary>
    public InventorySlotUI leftHandSlot;
    /// <summary>普通四向区域的右手装备视图，只显示已有装备，不接收换装或卸下操作。</summary>
    public InventorySlotUI rightHandSlot;
    /// <summary>普通四向区域下方的道具视图，显示主栏当前选中物品及真实库存总量。</summary>
    public QuickbarSlotUI currentItemSlot;
    /// <summary>当前道具的标题，显示该道具在主栏五个绑定位置中的编号。</summary>
    public TMP_Text currentItemLabel;
    /// <summary>长按时显示的随身包前四格，数组按上、下、左、右排列，对应栏内下标0到3。</summary>
    public QuickbarSlotUI[] pouchDisplaySlots;
    /// <summary>背包打开时用于编辑的主栏五个视图，数组按栏内下标0到4排列。</summary>
    public QuickbarSlotUI[] quickbarSlots;
    /// <summary>背包打开时用于编辑的随身包六个视图，数组按栏内下标0到5排列。</summary>
    public QuickbarSlotUI[] pouchSlots;
    /// <summary>显示绑定失败的原因或“物品已用完”；提示位于三个显示区域之外，主栏与随身包模式都能看到，可不配置。</summary>
    public TMP_Text bindingFeedback;

    /// <summary>背包编辑区域的快捷格共用右侧固定物品详情；普通四向游戏视图不接收鼠标射线。</summary>
    public TooltipUI tooltip;

    /// <summary>HUD启用时登记绑定、库存、当前道具选择、物品用完提示和装备监听，再读取最新内容；登记监听本身不会执行刷新。</summary>
    private void OnEnable()
    {
        foreach (QuickbarSlotUI view in quickbarSlots) view.BindTooltip(tooltip);
        foreach (QuickbarSlotUI view in pouchSlots) view.BindTooltip(tooltip);
        inventory.OnQuickbarChanged += RefreshSlot;
        inventory.OnInventoryChanged += RefreshAll;
        inventory.OnCurrentQuickbarChanged += RefreshCurrentItem;
        inventory.OnItemDepleted += ShowItemDepleted;
        inventory.OnEquipmentChanged += RefreshHands;
        RefreshAll();
        RefreshHands(EquipSlotType.WeaponL, null, null);
        RefreshVisibility();
    }

    /// <summary>HUD停用时取消监听，避免停用的画面继续接收数据更新。</summary>
    private void OnDisable()
    {
        inventory.OnQuickbarChanged -= RefreshSlot;
        inventory.OnInventoryChanged -= RefreshAll;
        inventory.OnCurrentQuickbarChanged -= RefreshCurrentItem;
        inventory.OnItemDepleted -= ShowItemDepleted;
        inventory.OnEquipmentChanged -= RefreshHands;
    }

    /// <summary>每帧在界面显示前读取背包开合和已有的长按状态，选择本帧显示的区域；不查询库存数量。</summary>
    private void LateUpdate()
    {
        RefreshVisibility();
    }

    /// <summary>打开背包时显示绑定编辑区域；关闭背包时，按长按状态显示普通四向区域或随身包四向区域。</summary>
    private void RefreshVisibility()
    {
        bool editing = inventory.IsOpen;
        bool showPouch = !editing && input.PouchMode;
        bindingEditor.SetActive(editing);
        gameplayDisplay.SetActive(!editing && !showPouch);
        pouchDisplay.SetActive(showPouch);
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

        // 同一个绑定也可能显示在游戏画面中：主栏只显示当前道具，随身包只显示有方向键的前四格。
        if (barType == QuickUseBarType.Main && index == inventory.CurrentQuickbarIndex) RefreshCurrentItem();
        if (barType == QuickUseBarType.Pouch && index < pouchDisplaySlots.Length)
            pouchDisplaySlots[index].RenderBinding(item, inventory.GetItemCount(item));
    }

    /// <summary>玩家使用的绑定物品已经没有库存时，在主栏和随身包共用的提示位置显示“物品已用完”。</summary>
    private void ShowItemDepleted()
    {
        if (bindingFeedback != null) bindingFeedback.text = "物品已用完";
    }

    /// <summary>主栏轮换或当前绑定变化后，刷新普通四向区域下方的道具名称、数量和位置编号。</summary>
    private void RefreshCurrentItem()
    {
        ItemData item = inventory.GetQuickbarSlot(inventory.CurrentQuickbarIndex);
        currentItemSlot.RenderBinding(item, inventory.GetItemCount(item));
        currentItemLabel.text = $"道具 {inventory.CurrentQuickbarIndex + 1}/5";
        // 选择或库存刷新后清除上一次使用提示；道具标题始终显示主栏位置编号。
        if (bindingFeedback != null) bindingFeedback.text = string.Empty;
    }

    /// <summary>装备变化或HUD启用时，读取左右手的真实装备记录并刷新普通四向区域；法术暂时只显示占位。</summary>
    private void RefreshHands(EquipSlotType slot, EquipmentData previous, EquipmentData current)
    {
        leftHandSlot.Render(inventory.GetEquipped(EquipSlotType.WeaponL), 1);
        rightHandSlot.Render(inventory.GetEquipped(EquipSlotType.WeaponR), 1);
    }

    /// <summary>库存变化或HUD启用时刷新两栏数量；不修改绑定，也不发送绑定变化事件。</summary>
    private void RefreshAll()
    {
        for (int i = 0; i < quickbarSlots.Length; i++) RefreshSlot(QuickUseBarType.Main, i);
        for (int i = 0; i < pouchSlots.Length; i++) RefreshSlot(QuickUseBarType.Pouch, i);
    }
}
