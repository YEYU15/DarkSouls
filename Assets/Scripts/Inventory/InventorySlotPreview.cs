using UnityEngine;

/// <summary>
/// S4b-1临时单格预览入口，只把Inspector里的测试物品和数量交给格子视图。
/// 这个脚本不读取真实背包；正式列表使用格子预制体时，不保留这个测试组件。
/// </summary>
[RequireComponent(typeof(InventorySlotUI))]
public class InventorySlotPreview : MonoBehaviour
{
    /// <summary>单格预览使用的测试物品定义，不代表真实玩家已经获得物品。</summary>
    [Header("仅用于单格显示测试，不代表玩家持有数量")]
    public ItemData testItem;
    /// <summary>单格预览显示的测试数量，不修改真实库存。</summary>
    [Min(0)]
    public int testCount = 1;

    private void OnEnable()
    {
        // 测试格子随背包面板显示时，预览脚本重新显示测试物品；游戏暂停不影响这次方法调用。
        RefreshPreview();
    }

    /// <summary>把当前测试物品和数量交给同一物体上的格子视图；修改Inspector后可以手动调用。</summary>
    [ContextMenu("刷新单格测试显示")]
    public void RefreshPreview()
    {
        // RequireComponent保证同一物体有InventorySlotUI；预览脚本不寻找玩家或背包管理器。
        GetComponent<InventorySlotUI>().Render(testItem, testCount);
    }

    /// <summary>只清空格子的画面；保留测试字段，下次刷新时仍可显示原测试物品。</summary>
    [ContextMenu("清空单格测试显示")]
    public void ClearPreview()
    {
        GetComponent<InventorySlotUI>().Clear();
    }
}
