using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>背包右侧的固定物品详情，显示鼠标指向或手柄选中的物品；只展示格子传入的数据，不查询或修改库存。</summary>
public class TooltipUI : MonoBehaviour
{
    /// <summary>详情中的大图标；没有选择物品或物品没有图标时隐藏。</summary>
    public Image icon;
    /// <summary>物品名称；没有选择物品时显示选择提示。</summary>
    public TMP_Text title;
    /// <summary>物品分类、数量以及装备重量，和名称、说明分别排版。</summary>
    public TMP_Text metadata;
    /// <summary>物品说明正文；没有选择物品时显示鼠标和手柄操作提示。</summary>
    public TMP_Text label;

    /// <summary>格子在鼠标进入、原生界面焦点选中或当前内容刷新时调用；空格显示选择提示，已有信息保持在右侧供阅读。</summary>
    public void Show(ItemData item, long count)
    {
        icon.sprite = item != null ? item.icon : null;
        icon.enabled = icon.sprite != null;
        title.text = item != null ? item.itemName : "选择物品";
        label.text = item != null ? item.description : "指向物品，或使用方向键选择，\n在这里查看说明。";
        if (item == null)
        {
            metadata.text = string.Empty;
            return;
        }

        string category = item.itemType switch
        {
            ItemCategory.Consumable => "消耗品",
            ItemCategory.Equipment => "装备",
            ItemCategory.KeyItem => "关键道具",
            ItemCategory.Material => "材料",
            _ => "其他"
        };
        metadata.text = $"{category}    数量 {count}";
        if (item is EquipmentData equipment)
            metadata.text += $"\n装备重量  {equipment.weight:0.##}";
    }

    /// <summary>面板在打开、关闭或分类按钮保留焦点时调用，清除旧物品信息；详情背景随背包根物体一起隐藏。</summary>
    public void Hide()
    {
        Show(null, 0);
    }
}
