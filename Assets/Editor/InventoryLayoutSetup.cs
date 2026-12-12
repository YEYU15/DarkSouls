using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在SampleScene上调整背包布局，复用已有选择和操作入口；已经接入角色摘要后不重复覆盖人工排版。</summary>
public static class InventoryLayoutSetup
{
    /// <summary>标题、分隔线与重要信息共用的暖金色。</summary>
    private static readonly Color Gold = new Color(0.72f, 0.64f, 0.43f);
    /// <summary>物品名称与正文使用的暖灰白色。</summary>
    private static readonly Color Ink = new Color(0.87f, 0.84f, 0.76f);

    /// <summary>在 SampleScene 把原联合面板排成装备页和背包页，保留共用的详情、摘要和快捷栏。</summary>
    public static void InstallSeparatePages(InventoryPanelUI panel)
    {
        if (panel.gameObject.scene.path != "Assets/UnityDefaults/Scenes/SampleScene.unity")
            throw new System.InvalidOperationException("只在 SampleScene 接入分页布局。");
        var data = new SerializedObject(panel);
        if (data.FindProperty("equipmentArea").objectReferenceValue != null) return;

        var root = panel.transform;
        var area = root.Find("EquipmentArea");
        var heading = root.Find("InventoryHeading").GetComponent<TMP_Text>();
        var inventoryTitle = root.Find("InventoryTitle").GetComponent<TMP_Text>();
        heading.text = "背包";
        Place(heading.transform, 0.025f, 0.925f, 0.35f, 0.985f);
        root.Find("InventorySubtitle").gameObject.SetActive(false);
        panel.GetComponent<Image>().color = new Color(0.035f, 0.033f, 0.028f, 0.86f);
        Place(area, 0.025f, 0.29f, 0.365f, 0.885f);
        Place(inventoryTitle.transform, 0.025f, 0.835f, 0.365f, 0.885f);
        Place(panel.scrollRect.transform, 0.025f, 0.29f, 0.365f, 0.77f);
        Place(panel.emptyState.transform, 0.025f, 0.29f, 0.365f, 0.77f);
        Place(panel.equipmentFeedback.transform, 0.025f, 0.245f, 0.975f, 0.285f);
        Place(panel.tooltip.transform, 0.385f, 0.29f, 0.745f, 0.885f);
        Place(root.Find("CharacterSummary"), 0.765f, 0.29f, 0.975f, 0.885f);
        Place(panel.itemMenu.transform, 0.156f, 0.315f, 0.364f, 0.79f);

        for (int index = 0; index < panel.categoryButtons.Length; index++)
        {
            float x = 0.025f + index * 0.057f;
            Place(panel.categoryButtons[index].transform, x, 0.785f, x + 0.054f, 0.828f);
        }

        Place(area.Find("EquipmentTitle"), 0.04f, 0.89f, 0.96f, 0.99f);
        for (int index = 0; index < panel.equipmentSlots.Length; index++)
        {
            var slot = panel.equipmentSlots[index];
            float x = 0.04f + index % 2 * 0.47f;
            float y = 0.86f - index / 2 * 0.207f;
            Place(slot.transform, x, y - 0.19f, x + 0.45f, y);
            Place(slot.iconImage.transform, 0.05f, 0.1f, 0.37f, 0.9f);
            Place(slot.transform.Find("PositionLabel"), 0.41f, 0.57f, 0.96f, 0.93f);
            Place(slot.itemNameText.transform, 0.41f, 0.10f, 0.96f, 0.55f);
        }

        Place(panel.tooltip.icon.transform, 0.65f, 0.57f, 0.94f, 0.87f);
        Place(panel.tooltip.title.transform, 0.07f, 0.75f, 0.63f, 0.86f);
        Place(panel.tooltip.metadata.transform, 0.07f, 0.54f, 0.63f, 0.73f);
        Place(panel.tooltip.label.transform, 0.07f, 0.09f, 0.94f, 0.48f);
        Place(panel.tooltip.transform.Find("TooltipPanel/DetailsRule"), 0.07f, 0.51f, 0.94f, 0.511f);

        var back = PageButton("PageBack", "返回", root, heading.font, 0.875f, 0.932f, 0.975f, 0.98f);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(back.onClick, panel.GoBack);
        var unequip = PageButton("PageUnequip", "卸下", root, heading.font, 0.28f, 0.835f, 0.365f, 0.885f);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(unequip.onClick, panel.UnequipSelectedSlot);
        unequip.gameObject.SetActive(false);

        data.FindProperty("equipmentArea").objectReferenceValue = area.gameObject;
        data.FindProperty("pageHeading").objectReferenceValue = heading;
        data.FindProperty("inventoryHeading").objectReferenceValue = inventoryTitle;
        data.FindProperty("backButton").objectReferenceValue = back;
        data.FindProperty("unequipButton").objectReferenceValue = unequip;
        data.ApplyModifiedProperties();
        area.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
    }

    /// <summary>创建分页中的返回和卸下按钮，两者共用背景及字体。</summary>
    private static Button PageButton(string name, string caption, Transform parent, TMP_FontAsset font,
        float left, float bottom, float right, float top)
    {
        var rect = NewRect(name, parent, left, bottom, right, top);
        var background = rect.gameObject.AddComponent<Image>();
        background.color = new Color(0.24f, 0.21f, 0.16f, 0.95f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        Label("Label", rect, font, caption, 0.06f, 0.05f, 0.94f, 0.95f, 22, Gold).alignment = TextAlignmentOptions.Center;
        return button;
    }

    /// <summary>调整选择、详情、角色摘要和快捷绑定区域；保持已有按钮事件、导航顺序及库存逻辑。</summary>
    public static void Install(InventoryPanelUI panel)
    {
        if (panel.gameObject.scene.path != "Assets/UnityDefaults/Scenes/SampleScene.unity")
            throw new System.InvalidOperationException("只在SampleScene接入本批布局。");
        if (panel.characterStatsText != null) return;
        var root = panel.transform;
        var font = panel.tooltip.title.font;
        panel.GetComponent<Image>().color = new Color(0.035f, 0.033f, 0.028f, 0.94f);
        Place(root.Find("EquipmentArea"), 0.025f, 0.29f, 0.155f, 0.85f);
        Place(root.Find("InventoryTitle"), 0.17f, 0.85f, 0.51f, 0.90f);
        Place(panel.scrollRect.transform, 0.17f, 0.29f, 0.51f, 0.78f);
        Place(panel.emptyState.transform, 0.17f, 0.29f, 0.51f, 0.78f);
        Place(panel.tooltip.transform, 0.53f, 0.29f, 0.78f, 0.85f);
        Place(panel.equipmentFeedback.transform, 0.17f, 0.245f, 0.975f, 0.285f);
        Place(root.Find("InventoryHeading"), 0.025f, 0.925f, 0.155f, 0.985f);
        Place(root.Find("InventorySubtitle"), 0.17f, 0.935f, 0.78f, 0.975f);
        for (int i = 0; i < panel.categoryButtons.Length; i++)
        {
            float x = 0.17f + i * 0.057f;
            Place(panel.categoryButtons[i].transform, x, 0.795f, x + 0.054f, 0.835f);
            Style(panel.categoryButtons[i].GetComponentInChildren<TMP_Text>(), 18, Ink);
        }
        var grid = panel.contentRoot.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(112, 130);
        grid.spacing = new Vector2(10, 10);
        grid.padding = new RectOffset(10, 10, 10, 10);
        panel.slotPrefab = CreateCompactSlot(panel.slotPrefab);
        foreach (var slot in panel.equipmentSlots)
        {
            Place(slot.iconImage.transform, 0.02f, 0.1f, 0.27f, 0.9f);
            Style(slot.itemNameText, 18, Ink);
            Style(slot.transform.Find("PositionLabel").GetComponent<TMP_Text>(), 17, Gold);
        }
        Style(root.Find("EquipmentArea/EquipmentTitle").GetComponent<TMP_Text>(), 24, Gold);
        Style(root.Find("InventoryTitle").GetComponent<TMP_Text>(), 26, Gold);
        Style(panel.emptyState.GetComponent<TMP_Text>(), 22, Ink);
        Style(panel.equipmentFeedback, 21, Gold);
        var details = panel.tooltip.transform.Find("TooltipPanel");
        Style(details.Find("DetailsHeading").GetComponent<TMP_Text>(), 24, Gold);
        Style(panel.tooltip.title, 27, Ink);
        Style(panel.tooltip.metadata, 21, Gold);
        Style(panel.tooltip.label, 22, Ink);
        panel.tooltip.label.alignment = TextAlignmentOptions.TopLeft;
        panel.tooltip.label.overflowMode = TextOverflowModes.Ellipsis;

        var summary = NewRect("CharacterSummary", root, 0.80f, 0.29f, 0.975f, 0.85f);
        summary.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.065f, 0.053f, 0.85f);
        Label("Heading", summary, font, "角色摘要", 0.08f, 0.90f, 0.92f, 0.99f, 24, Gold);
        Rule(summary, "TopRule", 0.88f);
        panel.characterStatsText = Label("Statistics", summary, font, "生命值\n—\n\n基础攻击\n—", 0.08f, 0.49f, 0.92f, 0.84f, 24, Ink);
        Rule(summary, "LoadRule", 0.45f);
        panel.equipLoadText.transform.SetParent(summary, false);
        Place(panel.equipLoadText.transform, 0.08f, 0.20f, 0.92f, 0.42f);
        Style(panel.equipLoadText, 23, Gold);
        panel.equipLoadText.alignment = TextAlignmentOptions.TopLeft;
        Label("AttackNote", summary, font, "基础攻击不含武器攻击", 0.08f, 0.04f, 0.92f, 0.15f, 17, Ink);

        var editor = panel.quickbarHUD.bindingEditor.transform;
        Place(editor, 0.025f, 0.065f, 0.975f, 0.235f);
        var hint = editor.Find("InventoryControlsHint");
        // 提示留在BindingEditor内，跟随已有的显示开关；底部使用父区域外的空白位置。
        Place(hint, 0, -0.27f, 1, -0.05f);
        var hintText = hint.GetComponent<TMP_Text>();
        hintText.text = "方向键 / 摇杆 选择    Enter / × 操作    Esc / 圆圈 返回    Tab / Options 关闭    鼠标拖拽调整位置";
        Style(hintText, 20, Ink);
        foreach (var slot in editor.GetComponentsInChildren<QuickbarSlotUI>(true))
        {
            Place(slot.itemNameText.transform, 0.06f, 0.02f, 0.94f, 0.38f);
            Place(slot.iconImage.transform, 0.23f, 0.39f, 0.77f, 0.93f);
            Place(slot.countText.transform, 0.69f, 0.62f, 0.95f, 0.97f);
            var direction = slot.transform.Find("DirectionLabel");
            Place(direction, 0.05f, 0.62f, 0.31f, 0.97f);
            Style(direction.GetComponent<TMP_Text>(), 16, Gold);
            Style(slot.itemNameText, 19, Ink);
            slot.itemNameText.textWrappingMode = TextWrappingModes.NoWrap;
            slot.itemNameText.overflowMode = TextOverflowModes.Ellipsis;
            Style(slot.countText, 17, Ink);
        }
        foreach (Transform child in editor)
        {
            var label = child.GetComponent<TMP_Text>();
            if (label != null && child != hint) Style(label, 23, Gold);
        }
        foreach (var scope in new[] { root, editor })
            foreach (var component in scope.GetComponentsInChildren<Component>(true))
            {
                EditorUtility.SetDirty(component);
                if (PrefabUtility.IsPartOfPrefabInstance(component))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
    }

    /// <summary>复制原物品格为紧凑版本，只给SampleScene使用，保留其他场景引用的旧预制体。</summary>
    private static InventorySlotUI CreateCompactSlot(InventorySlotUI source)
    {
        const string path = "Assets/Art/Prefabs/UI/InventorySlotCompact.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing.GetComponent<InventorySlotUI>();
        var copy = Object.Instantiate(source);
        copy.name = "InventorySlotCompact";
        ((RectTransform)copy.transform).sizeDelta = new Vector2(112, 130);
        Place(copy.iconImage.transform, 0.10f, 0.30f, 0.90f, 0.92f);
        Place(copy.itemNameText.transform, 0.06f, 0.04f, 0.94f, 0.28f);
        Place(copy.countText.transform, 0.50f, 0.75f, 0.93f, 0.96f);
        Style(copy.itemNameText, 18, Ink);
        copy.itemNameText.alignment = TextAlignmentOptions.Center;
        copy.itemNameText.overflowMode = TextOverflowModes.Ellipsis;
        Style(copy.countText, 19, Ink);
        copy.countText.alignment = TextAlignmentOptions.TopRight;
        var result = PrefabUtility.SaveAsPrefabAsset(copy.gameObject, path);
        Object.DestroyImmediate(copy.gameObject);
        return result.GetComponent<InventorySlotUI>();
    }

    /// <summary>设置相对父区域的矩形位置，清除旧像素偏移。</summary>
    private static void Place(Transform target, float left, float bottom, float right, float top)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>创建由比例定位的界面矩形。</summary>
    private static RectTransform NewRect(string name, Transform parent, float left, float bottom, float right, float top)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, left, bottom, right, top);
        return rect;
    }

    /// <summary>统一文字颜色和尺寸，小区域允许有限缩小，文字不接收鼠标射线。</summary>
    private static void Style(TMP_Text text, float size, Color color)
    {
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.72f;
        text.fontSizeMax = size;
        text.color = color;
        text.raycastTarget = false;
    }

    /// <summary>创建使用现有中文字体的正文或标题。</summary>
    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string value, float left, float bottom, float right, float top, float size, Color color)
    {
        var text = NewRect(name, parent, left, bottom, right, top).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.alignment = TextAlignmentOptions.TopLeft;
        Style(text, size, color);
        return text;
    }

    /// <summary>创建一像素高的摘要分隔线。</summary>
    private static void Rule(Transform parent, string name, float height)
    {
        var rect = NewRect(name, parent, 0.08f, height, 0.92f, height);
        rect.sizeDelta = new Vector2(0, 1);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Gold * new Color(1, 1, 1, 0.45f);
        image.raycastTarget = false;
    }
}
