using TMPro;
using UnityEngine;

/// <summary>共用物品说明框，显示格子传入的物品和数量；只移动界面，不查询或修改库存。</summary>
public class TooltipUI : MonoBehaviour
{
    /// <summary>说明框的背景矩形，左上角为轴心；隐藏时只关闭这个子物体。</summary>
    public RectTransform panel;
    /// <summary>背景内的中文文本，显示名称、数量、装备重量和物品描述。</summary>
    public TMP_Text label;

    /// <summary>格子收到鼠标进入事件后调用，填写物品信息、按文字调整高度，并把说明框放到鼠标旁边。</summary>
    public void Show(ItemData item, long count, Vector2 screenPosition, Camera eventCamera)
    {
        string content = $"{item.itemName}\n数量：{count}";
        if (item is EquipmentData equipment) content += $"\n重量：{equipment.weight:0.##}";
        if (!string.IsNullOrEmpty(item.description)) content += "\n\n" + item.description;
        label.text = content;

        RectTransform root = (RectTransform)transform;
        float width = Mathf.Min(360, root.rect.width);
        float height = Mathf.Min(label.GetPreferredValues(content, width - 24, Mathf.Infinity).y + 24, root.rect.height);
        panel.sizeDelta = new Vector2(width, height);
        panel.gameObject.SetActive(true);
        FollowMouse(screenPosition, eventCamera);
    }

    /// <summary>格子收到鼠标移动事件后调用，把屏幕坐标转换为说明框根物体内的坐标，并把背景限制在可见区域内。</summary>
    public void FollowMouse(Vector2 screenPosition, Camera eventCamera)
    {
        if (!panel.gameObject.activeSelf) return;
        RectTransform root = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPosition, eventCamera, out Vector2 position);
        position += new Vector2(16, -16);
        Rect bounds = root.rect;
        panel.anchoredPosition = new Vector2(
            Mathf.Clamp(position.x, bounds.xMin, bounds.xMax - panel.rect.width),
            Mathf.Clamp(position.y, bounds.yMin + panel.rect.height, bounds.yMax));
    }

    /// <summary>鼠标移开、开始拖拽、格子刷新或关闭背包时调用，隐藏共用说明框。</summary>
    public void Hide()
    {
        panel.gameObject.SetActive(false);
    }
}
