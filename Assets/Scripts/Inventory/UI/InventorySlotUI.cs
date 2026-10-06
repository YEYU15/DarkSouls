using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 单个背包格子视图，显示传入物品的图标、名称和数量，并记录它在本次列表中的下标。
/// 这个脚本不拥有库存、不读取按键，也不负责添加、扣除、装备或使用物品。
/// </summary>
public class InventorySlotUI : MonoBehaviour
{
    /// <summary>格子视图把物品图标交给这个Image组件显示；没有图标时隐藏图片，避免显示白色方块。</summary>
    [Header("格子内的显示组件")]
    public Image iconImage;
    /// <summary>格子视图把物品名称交给这个TextMeshPro文字组件显示。</summary>
    public TMP_Text itemNameText;
    /// <summary>格子视图把大于1的数量显示在角标上；数量为1时隐藏角标。</summary>
    public TMP_Text countText;

    /// <summary>这个格子在本次库存列表中的下标；单格预览或清空显示时为-1，不是物品编号。</summary>
    public int SlotIndex { get; private set; } = -1;

    /// <summary>面板生成真实列表格子时传入下标及显示数据；下标只对应本次列表，库存整理后需要重新生成。</summary>
    public void Render(int slotIndex, ItemData item, int count)
    {
        Render(item, count);
        SlotIndex = item != null && count > 0 ? slotIndex : -1;
    }

    /// <summary>显示一个物品及其数量；物品为空或数量不是正数时清空显示，不修改物品定义或真实库存。</summary>
    public void Render(ItemData item, int count)
    {
        // 只传物品和数量的入口用于单格预览；格子没有绑定真实库存下标。
        SlotIndex = -1;
        // 没有物品或数量已经归零：格子视图清空旧显示，不保留上一件物品的图标和文字。
        if (item == null || count <= 0)
        {
            Clear();
            return;
        }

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
        SlotIndex = -1;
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
