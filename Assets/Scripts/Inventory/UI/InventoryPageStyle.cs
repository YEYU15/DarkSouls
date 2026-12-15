using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>背包和装备页共用的暗色材质、细边与选中反馈。</summary>
internal static class InventoryPageStyle
{
    /// <summary>详情和主信息使用的暖白色。</summary>
    internal static readonly Color Text = new Color32(242, 236, 222, 255);
    /// <summary>分类、部位和次要信息使用的灰铜色。</summary>
    internal static readonly Color MutedText = new Color32(217, 198, 158, 255);
    /// <summary>当前持用角标使用的淡金色。</summary>
    internal static readonly Color HeldText = new Color32(235, 207, 147, 255);
    /// <summary>共享的暗色明暗渐变。</summary>
    private static Sprite _panel;
    /// <summary>共享的格底材质。</summary>
    private static Sprite _slot;
    /// <summary>装备和主快捷栏编辑格使用的新版织纹与金属压边。</summary>
    private static Sprite _equipmentSlotSurface;
    /// <summary>装备和主快捷栏编辑格使用的新版空槽浮雕图集。</summary>
    private static Sprite[] _equipmentReliefs;
    /// <summary>共用图集中的九种空槽浮雕，运行时切成独立的图标。</summary>
    private static Sprite[] _emptyReliefs;
    /// <summary>一级菜单、背包分类和信息标题共用的九个原创徽记。</summary>
    private static Sprite[] _emblems;
    /// <summary>一级菜单的左右暗角，中央保留场景。</summary>
    private static Sprite _menuShade;
    /// <summary>共享的渐隐细边。</summary>
    private static Sprite _focus;
    /// <summary>操作菜单使用的横向渐隐行底。</summary>
    private static Sprite _menuBand;
    /// <summary>物品操作与排序窗口的渐隐暗底。</summary>
    private static Sprite _actionPopup;
    /// <summary>丢弃确认窗使用的高遮盖暗底。</summary>
    private static Sprite _confirmationPopup;
    /// <summary>标题左侧向场景渐隐的暖灰底纹。</summary>
    private static Sprite _headerBand;
    /// <summary>详情和角色数据使用的局部渐隐分隔线。</summary>
    private static Sprite _divider;
    /// <summary>大图标使用比普通物品格更细的双层压边。</summary>
    private static Sprite _detailFrame;
    /// <summary>Windows上的宋体，系统缺少字体时保留项目随包提供的字体。</summary>
    private static TMP_FontAsset _referenceFont;
    /// <summary>记录本次运行是否已查找系统字体，避免每次生成格子时重复查找。</summary>
    private static bool _searchedReferenceFont;

    /// <summary>返回装备、随身包及战斗格子共用的磨损底纹。</summary>
    internal static Sprite SlotSurface => _slot != null ? _slot : _slot = LoadSlotSurface();

    /// <summary>优先加载新版装备格底纹，资源缺失时使用原底纹。</summary>
    internal static Sprite EquipmentSlotSurface => _equipmentSlotSurface != null ? _equipmentSlotSurface
        : _equipmentSlotSurface = LoadEquipmentSlotSurface();

    /// <summary>返回全屏二级页面共用的暗色雾带背景贴图。</summary>
    internal static Sprite PanelBackdrop => _panel != null ? _panel : _panel = CreatePanelBackdrop();

    /// <summary>返回栏目分隔使用的局部渐隐细线贴图。</summary>
    internal static Sprite DividerSprite => _divider != null ? _divider : _divider = CreateSprite(64, "Inventory Divider",
        (u, v, grain) => new Color(0.80f, 0.75f, 0.60f, Mathf.Sin(u * Mathf.PI) * (1f - v) * 0.52f));

    /// <summary>返回页头徽记与中央大图预览共用的双层细压边暗框贴图。</summary>
    internal static Sprite DetailFrame => _detailFrame != null ? _detailFrame : _detailFrame = CreateDetailFrame();

    /// <summary>返回一级菜单和物品操作菜单的渐隐行底。</summary>
    internal static Sprite MenuBand => _menuBand != null ? _menuBand : _menuBand = CreateSprite(96, "Inventory Menu Band", (u, v, grain) =>
    {
        float ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 9f);
        float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) * 8f);
        return new Color(1f, 1f, 1f, ends * edge * (0.89f + grain * 0.11f));
    });

    /// <summary>菜单入口和页头使用从左向右渐隐的暖灰纹理。</summary>
    internal static Sprite HeaderBand => _headerBand != null ? _headerBand : _headerBand = CreateSprite(160, "Inventory Header Band", (u, v, grain) =>
    {
        float edge = Mathf.Min(v, 1f - v);
        float light = (0.20f + 0.34f * Mathf.Pow(grain, 13f)) *
            (1f - Mathf.SmoothStep(0f, 1f, u)) * Mathf.SmoothStep(0f, 1f, edge * 7f);
        return new Color(0.52f, 0.49f, 0.37f, light);
    });

    /// <summary>从战斗到菜单都使用同一逻辑分辨率，屏幕缩放不改变字形和格子的比例。</summary>
    internal static void ConfigureCanvas(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    /// <summary>将三栏内容保留在居中的 1600 宽设计区，纵向仍可贴住窗口上下边缘。</summary>
    internal static void CenterReferenceColumns(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(1600f, 0f);
    }

    /// <summary>用左右较暗、中间较透的底纹承载一级菜单，保留原遮罩的射线范围。</summary>
    internal static void StyleMainMenuShade(Image image)
    {
        if (_menuShade == null) _menuShade = CreateSprite(128, "Main Menu Shade", (u, v, grain) =>
        {
            float edges = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 3.15f);
            float bottom = (1f - Mathf.SmoothStep(0f, 1f, v * 5f)) * 0.12f;
            return new Color(0.13f, 0.118f, 0.090f, 0.19f + 0.66f * edges + bottom);
        });
        image.sprite = _menuShade;
        image.type = Image.Type.Simple;
        image.color = Color.white;
    }

    /// <summary>采用官方参考图的1600×900坐标，控件尺寸随画布等比缩放。</summary>
    internal static void ReferenceRect(Transform transform, float x, float y, float width, float height)
    {
        if (transform is not RectTransform rect) return;
        rect.anchorMin = rect.anchorMax = Vector2.up;
        rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    /// <summary>按参考图中的字高设定固定字号，由画布统一缩放。</summary>
    internal static void ReferenceText(TMP_Text text, float size, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        if (text == null) return;
        if (!_searchedReferenceFont)
        {
            _searchedReferenceFont = true;
            if (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer)
            {
                _referenceFont = TMP_FontAsset.CreateFontAsset("SimSun", "Regular");
                if (_referenceFont != null)
                {
                    _referenceFont.name = "SimSun (Inventory)";
                    _referenceFont.hideFlags = HideFlags.HideAndDontSave;
                    _referenceFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { text.font };
                }
            }
        }
        if (_referenceFont != null) text.font = _referenceFont;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.fontStyle = FontStyles.Normal;
        text.alignment = alignment;
        text.margin = Vector4.zero;
        text.characterSpacing = 0.3f;
        text.lineSpacing = 6f;
        text.color = Text;
    }

    /// <summary>添加不接收输入的界面图标，使用项目自己的物品素材。</summary>
    internal static Image AddIcon(Transform parent, string name, Sprite sprite, float x, float y, float width, float height)
    {
        var icon = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(parent, false);
        ReferenceRect(icon.transform, x, y, width, height);
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }

    /// <summary>按参考图定位中央物品详情和右侧角色数据。</summary>
    internal static void LayoutDetails(TooltipUI details, TMP_Text summary, TMP_Text load, bool equipment)
    {
        if (details != null)
        {
            details.UsesReferenceLayout = true;
            ReferenceRect(details.transform, 620f, 92f, 550f, equipment ? 705f : 518f);
            var panel = details.title.transform.parent;
            float descriptionTop = equipment ? 583f : 209f;
            ReferenceRect(panel.Find("DetailsHeading"), 24f, descriptionTop, 290f, 25f);
            if (panel.Find("DetailsHeading")?.GetComponent<TMP_Text>() is TMP_Text heading)
            {
                heading.text = "物品说明";
                ReferenceText(heading, 19f);
                heading.color = MutedText;
            }
            if (panel.Find("DetailsRule")?.GetComponent<Image>() is Image descriptionRule)
                PlaceDivider(descriptionRule, 11f, descriptionTop + 22f, equipment ? 96f : 165f);
            ReferenceRect(details.title.transform, 0f, 0f, 385f, 37f);
            ReferenceRect(details.metadata.transform, 24f, 37f, 366f, 165f);
            Place(details.label.rectTransform, 24f / 550f, 0.035f, 0.96f,
                1f - (descriptionTop + 27f) / (equipment ? 705f : 518f));
            ReferenceText(details.title, 24f);
            details.title.textWrappingMode = TextWrappingModes.NoWrap;
            details.title.overflowMode = TextOverflowModes.Ellipsis;
            ReferenceText(details.metadata, 19f);
            details.metadata.overflowMode = TextOverflowModes.Ellipsis;
            ReferenceText(details.label, 19f);
            details.metadata.color = Text;
        }
        if (summary == null) return;
        Transform area = summary.transform.parent;
        ReferenceRect(area, 1192f, 92f, 393f, 705f);
        ReferenceRect(area.Find("Heading"), 22f, 1f, 346f, 30f);
        ReferenceText(area.Find("Heading")?.GetComponent<TMP_Text>(), 19f);
        ReferenceRect(summary.transform, 21f, 331f, 300f, 80f);
        ReferenceText(summary, 19f);
        ReferenceRect(load?.transform, 21f, 433f, 300f, 85f);
        ReferenceText(load, 19f);
        if (area.Find("LoadRule")?.GetComponent<Image>() is Image loadRule)
        {
            ReferenceRect(loadRule.transform, 21f, 425f, 297f, 1f);
            loadRule.sprite = MenuBand;
            loadRule.color = new Color32(194, 175, 131, 106);
            loadRule.raycastTarget = false;
        }
        var note = area.Find("AttackNote")?.GetComponent<TMP_Text>();
        ReferenceRect(note?.transform, 21f, 391f, 302f, 29f);
        ReferenceText(note, 16f);
        if (note != null) note.color = MutedText;
        area.Find("TopRule")?.gameObject.SetActive(false);
    }

    /// <summary>生成全屏二级页面共用的连续暗底与暖灰雾带贴图。</summary>
    private static Sprite CreatePanelBackdrop()
    {
        return CreateSprite(192, "Inventory Panel", (u, v, grain) =>
        {
            float center = 1f - Mathf.Abs(u * 2f - 1f);
            float haze = Mathf.Exp(-Mathf.Pow((v - 0.15f) * 5.6f, 2f)) * (0.14f + 0.16f * center);
            float wear = Mathf.PerlinNoise(u * 5.5f, v * 7f) * 0.029f +
                Mathf.PerlinNoise(u * 22f, v * 18f) * 0.010f + grain * 0.014f;
            return new Color(0.095f + wear + haze, 0.091f + wear + haze * 0.97f,
                0.070f + wear + haze * 0.70f, Mathf.Lerp(0.78f, 0.93f, Mathf.Abs(v - 0.44f) * 1.8f));
        });
    }

    /// <summary>生成页头徽记与大图预览共用的双层压边暗框贴图。</summary>
    private static Sprite CreateDetailFrame()
    {
        return CreateSprite(128, "Inventory Detail Frame", (u, v, grain) =>
        {
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float rim = Mathf.Exp(-Mathf.Pow((edge - 0.037f) / 0.014f, 2f)) +
                0.57f * Mathf.Exp(-Mathf.Pow((edge - 0.067f) / 0.010f, 2f));
            float value = 0.092f + 0.245f * rim + grain * 0.015f;
            float opacity = Mathf.SmoothStep(0f, 0.86f, edge / 0.045f);
            return new Color(value, value * 0.95f, value * 0.80f, opacity);
        });
    }

    /// <summary>用连续暗底和暖灰雾带透出场景，分隔线仅标识信息组。</summary>
    internal static void ApplyPanel(Image backdrop, Image equipment, Image list, TooltipUI details, TMP_Text summary)
    {
        _ = PanelBackdrop;
        _ = DividerSprite;
        if (backdrop != null)
        {
            backdrop.sprite = _panel;
            backdrop.type = Image.Type.Simple;
            backdrop.color = Color.white;
            Sprite ruins = Resources.Load<Sprite>("EquipmentBackdropRuins");
            if (ruins != null)
            {
                Image artwork = AddIcon(backdrop.transform, "EquipmentBackdropRuins", ruins, 0f, 0f, 1600f, 900f);
                artwork.preserveAspect = false;
                artwork.color = new Color(1f, 1f, 1f, 0.96f);
                artwork.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                var fit = artwork.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectRatio = ruins.rect.width / ruins.rect.height;
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            Image band = AddIcon(backdrop.transform.parent, "HeaderBand", HeaderBand, 0f, 17f, 620f, 60f);
            band.preserveAspect = false;
            band.transform.SetSiblingIndex(1);
        }
        ApplySection(equipment, 0f);
        ApplySection(list, 0.26f);
        if (list != null) list.sprite = MenuBand;
        if (details != null)
        {
            var body = details.title.transform.parent;
            ApplySection(body.GetComponent<Image>(), 0f);
            details.title.color = Text;
            details.label.color = Text;
            details.icon.preserveAspect = true;
            _ = DetailFrame;
            Image frame = AddIcon(body, "DetailIconFrame", _detailFrame, 402f, 38f, 130f, 151f);
            frame.preserveAspect = false;
            frame.transform.SetSiblingIndex(details.icon.transform.GetSiblingIndex());
            details.SetIconFrame(frame);
            AddDivider(body, 11f, 30f, 164f);
            if (backdrop != null)
            {
                var page = backdrop.transform.parent;
                var pageIcon = page.Find("PageIcon");
                Image emblem = AddIcon(page, "PageIconFrame", _detailFrame, 41f, 21f, 49f, 51f);
                emblem.transform.SetSiblingIndex(pageIcon.GetSiblingIndex());
            }
        }
        if (summary != null)
        {
            var body = summary.transform.parent;
            ApplySection(body.GetComponent<Image>(), 0f);
            AddDivider(body, 7f, 29f, 671f);
            AddIcon(body, "CharacterEmblem", Emblem(8), 1f, 1f, 21f, 25f);
            summary.color = Text;
        }
    }

    /// <summary>在文字组左侧添加细线，线条不接收鼠标事件。</summary>
    internal static void AddDivider(Transform parent, float x, float y, float height)
    {
        Image line = AddIcon(parent, "SectionDivider", _divider, x, y, 1f, height);
        PlaceDivider(line, x, y, height);
    }

    /// <summary>将分隔线旋转为竖线并对齐所属文字组的顶部。</summary>
    private static void PlaceDivider(Image line, float x, float y, float height)
    {
        ReferenceRect(line.transform, x, y + height, height, 1.5f);
        line.sprite = _divider;
        line.type = Image.Type.Simple;
        line.color = Color.white;
        line.preserveAspect = false;
        line.raycastTarget = false;
        line.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f);
    }

    /// <summary>保留栏目原有的输入区域，只移除可见的四边包围框。</summary>
    private static void ApplySection(Image image, float opacity)
    {
        if (image == null) return;
        image.type = Image.Type.Simple;
        image.color = new Color(0.065f, 0.060f, 0.048f, opacity);
        var border = image.transform.Find("FocusFrame")?.GetComponent<Image>();
        if (border != null) border.enabled = false;
    }

    /// <summary>为库存和装备格设置各自的材质，沿用同一套图标比例和选中反馈。</summary>
    private static void ApplySlot(InventorySlotUI view, Selectable selectable, Sprite slotSurface)
    {
        if (view.TryGetComponent<Image>(out var surface))
        {
            surface.sprite = slotSurface;
            surface.type = Image.Type.Simple;
            surface.color = slotSurface != null ? Color.white : new Color32(44, 43, 37, 255);
        }
        if (view.iconImage != null) view.iconImage.preserveAspect = true;
        if (view.itemNameText != null) view.itemNameText.color = Text;
        if (view.countText != null) view.countText.color = Text;
        if (view.focusFrame != null) StyleSlotFocus(selectable, view.focusFrame);
    }

    /// <summary>把库存和随身包格的选中、悬停与按下反馈交给同一个高亮图层。</summary>
    internal static void StyleSlotFocus(Selectable selectable, Image frame)
    {
        if (_focus == null) _focus = CreateSprite(128, "Inventory Focus", (u, v, grain) =>
        {
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float wear = Mathf.PerlinNoise(u * 23f, v * 23f);
            float rim = Mathf.Exp(-Mathf.Abs(edge - (0.025f + wear * 0.015f)) * 82f) * (0.14f + grain * 0.13f);
            float glow = Mathf.Exp(-Mathf.Max(0f, edge - 0.019f) * 10f) * (0.35f + wear * 0.15f);
            float outerFade = Mathf.SmoothStep(0f, 1f, edge * 45f);
            return new Color(1f, 1f, 1f, outerFade * (rim + glow));
        });
        frame.sprite = _focus;
        frame.enabled = true;
        frame.type = Image.Type.Simple;
        frame.color = Color.white;
        frame.raycastTarget = false;
        selectable.targetGraphic = frame;
        selectable.transition = Selectable.Transition.ColorTint;
        ColorBlock palette = selectable.colors;
        palette.normalColor = Color.clear;
        palette.highlightedColor = new Color32(210, 199, 158, 115);
        palette.selectedColor = new Color32(245, 227, 173, 245);
        palette.pressedColor = palette.selectedColor;
        palette.disabledColor = Color.clear;
        palette.colorMultiplier = 1f;
        palette.fadeDuration = 0.055f;
        selectable.colors = palette;
    }

    /// <summary>根据参考图提亮格底织纹，保持磨损边框深于内侧面。</summary>
    private static Sprite LoadSlotSurface()
    {
        Texture2D source = Resources.Load<Texture2D>("InventorySlotSurface");
        if (source == null) return null;
        return CreateSprite(source.width, "Inventory Worn Slot", (u, v, grain) =>
        {
            Color color = source.GetPixelBilinear(u, v);
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float lift = Mathf.Lerp(0.044f, 0.085f, Mathf.SmoothStep(0f, 1f, edge * 15f));
            return new Color(color.r + lift, color.g + lift, color.b + lift * 0.80f, color.a);
        });
    }

    /// <summary>只淡化装备格底纹最外层，保留织纹、压边和独立的选中光。</summary>
    private static Sprite LoadEquipmentSlotSurface()
    {
        Texture2D source = Resources.Load<Texture2D>("EquipmentSlotSurfaceV2");
        if (source == null) return SlotSurface;
        return CreateSprite(source.width, source.name, (u, v, grain) =>
        {
            Color pixel = source.GetPixelBilinear(u, v);
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            pixel.a *= Mathf.SmoothStep(0f, 1f, edge / 0.026f);
            return pixel;
        });
    }

    /// <summary>按参考图的固定网格摆放装备格，格内显示图标和当前持用状态。</summary>
    internal static void LayoutEquipmentSlot(EquipmentSlotUI view, Vector2Int position)
    {
        ReferenceRect(view.transform, 40f + position.x * 100f, 68f + position.y * 105f, 94f, 98f);
        ApplySlot(view, view.GetComponent<Button>(), EquipmentSlotSurface);
        int relief = view.slotId.Side() switch
        {
            "R" => 0,
            "L" => 1,
            _ => 2 + (int)view.slotId - (int)EquipSlotType.Head
        };
        SetEquipmentRelief(view, relief);
        if (view.iconImage != null) Place(view.iconImage.rectTransform, 0.11f, 0.09f, 0.89f, 0.91f);

        var marker = view.transform.Find("PositionLabel")?.GetComponent<TMP_Text>();
        if (marker != null)
        {
            marker.color = MutedText;
            ReferenceText(marker, 13f);
            Place(marker.rectTransform, 0.075f, 0.74f, 0.94f, 0.98f);
            if (view.slotId.Side() != null) view.BindHandMarker(marker);
            else marker.gameObject.SetActive(false);
        }
        if (view.itemNameText != null) view.itemNameText.gameObject.SetActive(false);
    }

    /// <summary>物品格保留数量及角标，完整物品名显示在格子上方和中央详情。</summary>
    internal static void LayoutInventorySlot(InventorySlotUI view, Selectable selectable)
    {
        bool mainQuickbar = view is QuickbarSlotUI { barType: QuickUseBarType.Main };
        ApplySlot(view, selectable, mainQuickbar ? EquipmentSlotSurface : SlotSurface);
        if (mainQuickbar)
            SetEquipmentRelief(view, 7);
        else if (view is QuickbarSlotUI)
            view.ReferenceEmptyIcon = EmptyRelief(8);
        else if (view.TryGetComponent<Image>(out var surface))
            surface.color = new Color(0.77f, 0.74f, 0.68f, 0.73f);
        if (view.itemNameText != null) view.itemNameText.gameObject.SetActive(false);
        if (view.iconImage != null) Place(view.iconImage.rectTransform, 0.10f, 0.09f, 0.90f, 0.91f);
        ReferenceText(view.countText, 15f, TextAlignmentOptions.BottomRight);
        if (view.countText != null) Place(view.countText.rectTransform, 0.51f, 0.045f, 0.94f, 0.28f);
    }

    /// <summary>按部位编号返回新版装备空槽浮雕贴图，资源缺失时回退原空槽浮雕。</summary>
    internal static Sprite EquipmentRelief(int index)
    {
        _equipmentReliefs ??= SliceAtlas("EquipmentSlotReliefsV2", "Equipment etched relief");
        return _equipmentReliefs?[index] ?? EmptyRelief(index);
    }

    /// <summary>选择相应部位的新版浮雕，保留可辨识的空位轮廓和透明度。</summary>
    private static void SetEquipmentRelief(InventorySlotUI view, int index)
    {
        view.ReferenceEmptyIcon = EquipmentRelief(index);
        if (_equipmentReliefs != null) view.ReferenceEmptyIconColor = new Color(1f, 1f, 1f, 0.31f);
    }

    /// <summary>按从左到右、从上到下的顺序读取空槽浮雕图集。</summary>
    internal static Sprite EmptyRelief(int index)
    {
        if (_emptyReliefs == null || _emptyReliefs[0] == null)
            _emptyReliefs = SliceAtlas("InventorySlotGhosts", "Equipment relief");
        return _emptyReliefs?[index];
    }

    /// <summary>读取按行编号的原创分类徽记，供菜单和信息栏共用。</summary>
    internal static Sprite Emblem(int index)
    {
        if (_emblems == null || _emblems[0] == null)
            _emblems = SliceAtlas("InventoryMenuEmblems", "Menu emblem");
        return _emblems?[index];
    }

    /// <summary>将三行三列的贴图按从左到右、从上到下的顺序切成九张等大的图片。</summary>
    private static Sprite[] SliceAtlas(string resource, string spriteName)
    {
        Texture2D atlas = Resources.Load<Texture2D>(resource);
        if (atlas == null) return null;
        int cell = atlas.width / 3;
        var sprites = new Sprite[9];
        for (int i = 0; i < sprites.Length; i++)
        {
            var rect = new Rect(i % 3 * cell, (2 - i / 3) * cell, cell, cell);
            Sprite sprite = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = $"{spriteName} {i}";
            sprite.hideFlags = HideFlags.HideAndDontSave;
            sprites[i] = sprite;
        }
        return sprites;
    }

    /// <summary>窗口使用渐隐暗底，隐藏原先独立的硬描边。排序窗口继承物品菜单的底图。</summary>
    internal static void StylePopup(GameObject popup, bool confirmation = false)
    {
        var backdrop = popup.GetComponent<Image>();
        backdrop.sprite = confirmation
            ? (_confirmationPopup ??= CreatePopupSurface(true))
            : (_actionPopup ??= CreatePopupSurface(false));
        backdrop.type = Image.Type.Simple;
        backdrop.color = Color.white;
        var outline = popup.transform.Find("FocusFrame")?.GetComponent<Image>();
        if (outline != null) outline.enabled = false;
    }

    /// <summary>操作窗口两侧淡出并保留上下淡线，确认窗用窄渐隐和较深的中心托住警告文字。</summary>
    private static Sprite CreatePopupSurface(bool confirmation)
    {
        return CreateSprite(256, confirmation ? "Inventory Confirmation Surface" : "Inventory Action Surface", (u, v, grain) =>
        {
            float side = Mathf.Min(u, 1f - u);
            float end = Mathf.Min(v, 1f - v);
            float coverage = Mathf.SmoothStep(0f, 1f, side / (confirmation ? 0.025f : 0.075f)) *
                Mathf.SmoothStep(0f, 1f, end / (confirmation ? 0.036f : 0.035f));
            float rule = confirmation ? 0f : 0.155f * Mathf.Exp(-Mathf.Pow((end - 0.026f) / 0.009f, 2f));
            float shade = (confirmation ? 0.071f : 0.090f) + rule + grain * 0.008f;
            return new Color(shade, shade * 0.93f, shade * 0.79f, coverage);
        });
    }

    /// <summary>操作菜单用渐隐行底提示焦点，保留丢弃行的暗红区分。</summary>
    internal static void StyleMenuRows(GameObject menu, Button destructive)
    {
        foreach (Button button in menu.GetComponentsInChildren<Button>(true))
        {
            if (button.gameObject == menu) continue;
            Image surface = button.GetComponent<Image>();
            if (surface == null) continue;
            if (button.targetGraphic != null && button.targetGraphic != surface) button.targetGraphic.enabled = false;
            surface.sprite = MenuBand;
            surface.type = Image.Type.Simple;
            surface.color = Color.white;
            button.targetGraphic = surface;
            ColorBlock colors = button.colors;
            colors.normalColor = button == destructive ? new Color32(95, 35, 29, 150) : new Color32(77, 70, 57, 88);
            colors.highlightedColor = new Color32(133, 118, 87, 154);
            colors.selectedColor = new Color32(181, 158, 112, 165);
            colors.pressedColor = colors.selectedColor;
            colors.disabledColor = new Color32(68, 62, 52, 74);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.055f;
            button.colors = colors;
        }
    }

    /// <summary>用归一化坐标摆放同一栏内的非布局组控件。</summary>
    private static void Place(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>按固定图样生成可复用的材质图，不依赖随机状态或每帧更新。</summary>
    private static Sprite CreateSprite(int size, string name, System.Func<float, float, float, Color> paint)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float grain = ((x * 1877 + y * 5147 + x * y * 157) % 251) / 250f;
            pixels[y * size + x] = paint(x / (size - 1f), y / (size - 1f), grain);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
