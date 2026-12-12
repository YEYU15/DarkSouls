using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>背包中的固定物品详情，显示鼠标指向或手柄选中的物品；只展示格子传入的数据，不查询或修改库存。</summary>
public class TooltipUI : MonoBehaviour, IScrollHandler
{
    /// <summary>详情中的大图标；没有选择物品或物品没有图标时隐藏。</summary>
    public Image icon;
    /// <summary>物品名称；没有选择物品时显示选择提示。</summary>
    public TMP_Text title;
    /// <summary>物品分类、数量以及装备重量，和名称、说明分别排版。</summary>
    public TMP_Text metadata;
    /// <summary>物品说明正文；没有选择物品时显示鼠标和手柄操作提示。</summary>
    public TMP_Text label;
    /// <summary>固定详情正在使用说明阅读布局。</summary>
    internal bool ReadingMode { get; private set; }
    /// <summary>采用参考图的详情坐标时，阅读模式也按相同区域重新排版。</summary>
    internal bool UsesReferenceLayout { get; set; }
    /// <summary>说明阅读模式下有多页正文时，滚轮和翻页键可以翻动说明。</summary>
    internal bool CanPageDescription => ReadingMode && label.isActiveAndEnabled && label.textInfo.pageCount > 1;
    /// <summary>最后显示的物品，用于在切换物品时回到说明第一页。</summary>
    private ItemData _shownItem;
    /// <summary>上次传给详情的格内数量，更新途中玩家保持选中时用于刷新说明。</summary>
    private long _shownCount;

    /// <summary>面板打开时订阅内容切换，并补上面板隐藏期间发生的更新。</summary>
    private void OnEnable()
    {
        FlaskDetailContent.Changed += RefreshFlask;
        RefreshFlask();
    }

    /// <summary>面板关闭后取消订阅，防止内容系统继续持有已销毁的界面。</summary>
    private void OnDisable() => FlaskDetailContent.Changed -= RefreshFlask;

    /// <summary>只刷新当前已选中的原素瓶，沿用格子的数量、焦点和阅读位置。</summary>
    private void RefreshFlask()
    {
        if (_shownItem != null && _shownItem.itemId == "estus_flask_test") Show(_shownItem, _shownCount);
    }

    /// <summary>简易布局使用的物品名称，沿用完整详情的字体和颜色。</summary>
    private TMP_Text _compactTitle;
    /// <summary>固定详情原来的区域标题，阅读时借用它显示当前页码。</summary>
    private TMP_Text _detailsHeading;
    /// <summary>阅读前的原区域标题文字，退出时恢复。</summary>
    private string _normalHeading;
    /// <summary>正文与属性之间原来显示的分隔线，展开正文时暂时隐藏。</summary>
    private GameObject _detailsRule;
    /// <summary>原正文区域的右上锚点，退出阅读时恢复原高度。</summary>
    private Vector2 _normalAnchorMax;
    /// <summary>原正文的溢出显示方式，退出阅读时恢复。</summary>
    private TextOverflowModes _normalOverflow;
    /// <summary>原正文是否会按区域自动调整字号。</summary>
    private bool _normalAutoSize;
    /// <summary>原正文的字号，退出阅读时恢复。</summary>
    private float _normalFontSize;
    /// <summary>原正文是否接收鼠标射线，退出阅读时恢复。</summary>
    private bool _normalRaycastTarget;
    /// <summary>上次计算说明页码时的正文区域大小。</summary>
    private Vector2 _readingAreaSize;
    /// <summary>参考布局中大图后面的细边和暗底。</summary>
    private Image _iconFrame;
    /// <summary>切换预览图标时复用，用于读取 Sprite 从可见轮廓生成的顶点。</summary>
    private readonly System.Collections.Generic.List<Vector2> _iconOutline = new();
    /// <summary>参考布局中数量和重量的右对齐数值栏。</summary>
    private TMP_Text _metadataValues;
    /// <summary>装备页单独显示攻击力组的标题和属性名。</summary>
    private TMP_Text _heldAttack;
    /// <summary>装备页的攻击力值与上方重量使用同一右边缘。</summary>
    private TMP_Text _heldAttackValue;

    /// <summary>格子获得界面焦点或刷新内容时调用；空格显示选择提示，已有信息保持在详情区供阅读。</summary>
    public void Show(ItemData item, long count)
    {
        if (_shownItem != item) label.pageToDisplay = 1;
        _shownItem = item;
        _shownCount = count;
        if (_heldAttack != null)
        {
            _heldAttack.gameObject.SetActive(false);
            _heldAttackValue.enabled = false;
        }
        if (_metadataValues != null) _metadataValues.text = string.Empty;
        Sprite nextIcon = item != null ? item.icon : null;
        string description = item != null ? item.description : "指向物品，或使用方向键选择，\n在这里查看说明。";
        FlaskDetailContent.Apply(item, count, ref nextIcon, ref description);
        if (icon.sprite != nextIcon)
        {
            icon.sprite = nextIcon;
            if (_iconFrame != null) CenterIcon();
        }
        icon.enabled = !ReadingMode && icon.sprite != null;
        if (_iconFrame != null) _iconFrame.enabled = icon.enabled;
        title.text = item != null ? item.itemName : "选择物品";
        if (_compactTitle != null) _compactTitle.text = title.text;
        label.text = description;
        if (ReadingMode && label.isActiveAndEnabled) RefreshReadingPages();
        if (item == null)
        {
            metadata.text = string.Empty;
            return;
        }

        string category = item.itemType switch
        {
            ItemCategory.Consumable => "消耗品",
            ItemCategory.Equipment when item is EquipmentData { handEquipmentType: HandEquipmentType.Weapon } => "武器",
            ItemCategory.Equipment when item is EquipmentData { handEquipmentType: HandEquipmentType.Shield } => "盾牌",
            ItemCategory.Equipment => "装备",
            ItemCategory.KeyItem => "关键道具",
            ItemCategory.Material => "材料",
            _ => "其他"
        };
        if (_metadataValues != null)
        {
            metadata.text = $"{category}\n\n数量";
            _metadataValues.text = $"\n\n{count}";
            if (item is EquipmentData equipment)
            {
                metadata.text += "\n装备重量";
                _metadataValues.text += $"\n{equipment.weight:0.##}";
            }
        }
        else
        {
            metadata.text = $"{category}    数量 {count}";
            if (item is EquipmentData equipment) metadata.text += $"\n装备重量  {equipment.weight:0.##}";
        }
    }

    /// <summary>装备详情显示目标槽中武器自己的攻击力。</summary>
    internal void ShowHeldAttack(float? attack)
    {
        if (_shownItem is not EquipmentData item || attack == null) return;
        string category = item.handEquipmentType == HandEquipmentType.Shield ? "盾牌" : "武器";
        metadata.text = $"{category}\n\n\n\n\n\n装备重量";
        _metadataValues.text = $"\n\n\n\n\n\n{item.weight:0.##}";
        _heldAttack.text = "<color=#D9C69E>攻击力</color>\n装备攻击力";
        _heldAttackValue.text = $"\n{attack:0.##}";
        _heldAttack.gameObject.SetActive(true);
        _heldAttackValue.enabled = true;
    }

    /// <summary>给大图配置背景，选择空槽或展开说明时同步隐藏。</summary>
    internal void SetIconFrame(Image frame)
    {
        _iconFrame = frame;
        frame.enabled = icon.enabled;
        RectTransform preview = icon.rectTransform;
        preview.SetParent(frame.transform, false);
        preview.anchorMin = preview.anchorMax = preview.pivot = new Vector2(0.5f, 0.5f);
        preview.sizeDelta = new Vector2(112f, 130f);
        icon.raycastTarget = false;
        CenterIcon();
        _metadataValues = AddDetailText("ItemValues", 168f, 37f, 87f, 165f, TextAlignmentOptions.TopRight);
        _heldAttack = AddDetailText("EquipmentAttack", 24f, 209f, 230f, 65f, TextAlignmentOptions.TopLeft);
        _heldAttackValue = AddDetailText("EquipmentAttackValue", 168f, 209f, 87f, 65f, TextAlignmentOptions.TopRight);
        _heldAttack.richText = true;
        InventoryPageStyle.AddDivider(_heldAttack.transform, -13f, 23f, 35f);
        _heldAttack.gameObject.SetActive(false);
        _heldAttackValue.enabled = false;
    }

    /// <summary>让图标的可见轮廓居中。图标没有轮廓数据时，使用整张图的中心。</summary>
    private void CenterIcon()
    {
        RectTransform preview = icon.rectTransform;
        preview.anchoredPosition = Vector2.zero;
        Sprite sprite = icon.sprite;
        if (sprite == null) return;

        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        int shapeCount = sprite.GetPhysicsShapeCount();
        for (int shape = 0; shape < shapeCount; shape++)
        {
            sprite.GetPhysicsShape(shape, _iconOutline);
            foreach (Vector2 point in _iconOutline)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }
        if (min.x > max.x) return;

        Vector2 spriteSize = sprite.rect.size;
        float scale = Mathf.Min(preview.sizeDelta.x / spriteSize.x, preview.sizeDelta.y / spriteSize.y);
        Vector2 visibleCenter = (min + max) * (0.5f * sprite.pixelsPerUnit) + sprite.pivot;
        preview.anchoredPosition = (spriteSize * 0.5f - visibleCenter) * scale;
    }

    /// <summary>沿用属性文字的样式添加独立文本，保持标题、标签和数值的对齐方式。</summary>
    private TMP_Text AddDetailText(string name, float x, float y, float width, float height, TextAlignmentOptions alignment)
    {
        var text = Instantiate(metadata, metadata.transform.parent, false);
        text.name = name;
        text.text = string.Empty;
        text.raycastTarget = false;
        InventoryPageStyle.ReferenceRect(text.transform, x, y, width, height);
        InventoryPageStyle.ReferenceText(text, 19f, alignment);
        return text;
    }

    /// <summary>对比单件重量。手持装备另外对比自身攻击力，空位或缺数据使用横线。</summary>
    internal void ShowEquipmentComparison(EquipmentData current, EquipmentData candidate, float? currentAttack, float? candidateAttack)
    {
        string currentName = current == null ? "未装备" : current.itemName;
        float currentWeight = current == null ? 0 : current.weight;
        if (_metadataValues != null) _metadataValues.text = string.Empty;
        metadata.text = $"当前：{currentName}\n重量：{currentWeight:0.##} → {candidate.weight:0.##}";
        if (candidate.handEquipmentType != HandEquipmentType.None)
            metadata.text += $"\n装备攻击力：{currentAttack?.ToString("0.##") ?? "—"} → {candidateAttack?.ToString("0.##") ?? "—"}";
    }

    /// <summary>简易显示时收起中央详情，只显示列表旁的物品名称。</summary>
    internal void SetCompactDisplay(bool compact)
    {
        if (_compactTitle == null)
        {
            if (!compact) return;

            _compactTitle = Instantiate(title, transform, false);
            _compactTitle.name = "CompactItemTitle";
            _compactTitle.raycastTarget = false;
            RectTransform rect = _compactTitle.rectTransform;
            rect.anchorMin = new Vector2(0.04f, 0.84f);
            rect.anchorMax = new Vector2(0.96f, 0.98f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        title.transform.parent.gameObject.SetActive(!compact);
        _compactTitle.gameObject.SetActive(compact);
        if (!compact && ReadingMode) RefreshReadingPages();
    }

    /// <summary>切换中央详情布局，阅读时扩大正文区域并由 TextMeshPro 按固定字号分页。</summary>
    internal void SetReadingMode(bool reading)
    {
        if (ReadingMode == reading) return;

        ReadingMode = reading;
        if (reading)
        {
            _detailsHeading = label.transform.parent.Find("DetailsHeading")?.GetComponent<TMP_Text>();
            _normalHeading = _detailsHeading != null ? _detailsHeading.text : null;
            _detailsRule = label.transform.parent.Find("DetailsRule")?.gameObject;
            if (_detailsRule != null && !_detailsRule.activeSelf) _detailsRule = null;
            _detailsRule?.SetActive(false);

            _normalAnchorMax = label.rectTransform.anchorMax;
            _normalOverflow = label.overflowMode;
            _normalAutoSize = label.enableAutoSizing;
            _normalFontSize = label.fontSize;
            _normalRaycastTarget = label.raycastTarget;
            if (UsesReferenceLayout)
            {
                InventoryPageStyle.ReferenceRect(_detailsHeading?.transform, 24f, 72f, 480f, 25f);
                label.rectTransform.anchorMax = new Vector2(_normalAnchorMax.x, 0.79f);
            }
            else
                label.rectTransform.anchorMax = new Vector2(_normalAnchorMax.x,
                    Mathf.Max(_normalAnchorMax.y, metadata.rectTransform.anchorMax.y));
            label.enableAutoSizing = false;
            if (_normalAutoSize) label.fontSize = label.fontSizeMax;
            label.overflowMode = TextOverflowModes.Page;
            label.raycastTarget = true;
        }
        else
        {
            if (_detailsHeading != null) _detailsHeading.text = _normalHeading;
            if (UsesReferenceLayout)
                InventoryPageStyle.ReferenceRect(_detailsHeading?.transform, 24f, 209f, 290f, 25f);
            _detailsRule?.SetActive(true);
            label.rectTransform.anchorMax = _normalAnchorMax;
            label.fontSize = _normalFontSize;
            label.enableAutoSizing = _normalAutoSize;
            label.overflowMode = _normalOverflow;
            label.raycastTarget = _normalRaycastTarget;
        }

        icon.enabled = !reading && icon.sprite != null;
        if (_iconFrame != null) _iconFrame.enabled = icon.enabled;
        metadata.enabled = !reading;
        if (_metadataValues != null) _metadataValues.enabled = !reading;
        label.pageToDisplay = 1;
        if (reading) RefreshReadingPages();
    }

    /// <summary>按当前正文区域重新分页，并在中央标题显示页码。</summary>
    private void RefreshReadingPages()
    {
        _readingAreaSize = label.rectTransform.rect.size;
        label.ForceMeshUpdate();
        int pageCount = Mathf.Max(1, label.textInfo.pageCount);
        label.pageToDisplay = Mathf.Clamp(label.pageToDisplay, 1, pageCount);
        if (_detailsHeading != null)
            _detailsHeading.text = pageCount > 1 ? $"物品说明  {label.pageToDisplay} / {pageCount}" : "物品说明";
    }

    /// <summary>窗口大小变化后按新的正文区域计算页码。</summary>
    private void LateUpdate()
    {
        if (ReadingMode && label.isActiveAndEnabled && label.rectTransform.rect.size != _readingAreaSize)
            RefreshReadingPages();
    }

    /// <summary>说明翻到相邻一页，第一页和最后一页停在原位置。</summary>
    internal void StepDescriptionPage(int direction)
    {
        if (!CanPageDescription) return;

        label.pageToDisplay += direction;
        RefreshReadingPages();
    }

    /// <summary>鼠标在说明区滚动时翻动正文，左侧库存仍由原滚动视图处理。</summary>
    public void OnScroll(PointerEventData eventData)
    {
        if (!CanPageDescription || eventData.scrollDelta.y == 0) return;

        StepDescriptionPage(eventData.scrollDelta.y > 0 ? -1 : 1);
        eventData.Use();
    }

    /// <summary>面板在打开、关闭或分类按钮保留焦点时调用，清除旧物品信息；详情背景随背包根物体一起隐藏。</summary>
    public void Hide()
    {
        Show(null, 0);
    }
}
