using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>为SampleScene创建主菜单预制体并绑定现有背包；重复执行时只返回已有菜单，不覆盖用户调整。</summary>
public static class MainMenuSetup
{
    /// <summary>检查主菜单配置及暂停时的输入筛选；不进入Play，不改变库存。</summary>
    [MenuItem("Tools/UI/Validate Main Menu")]
    public static void Validate()
    {
        var menus = Object.FindObjectsByType<MainMenuUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (menus.Length == 0) throw new System.InvalidOperationException("请先打开SampleScene。");
        foreach (var menu in menus)
        {
            if ((menu.menuButtons.Length != 3 && menu.menuButtons.Length != 5) || menu.pouchButtons.Length != 6 || menu.pouchLabels.Length != 6 || menu.pouchIcons.Length != 6)
                throw new System.InvalidOperationException("菜单入口或随身包引用不完整。");
            var visited = new System.Collections.Generic.HashSet<Selectable>();
            var pending = new System.Collections.Generic.Queue<Selectable>();
            pending.Enqueue(menu.menuButtons[0]);
            while (pending.Count > 0)
            {
                var button = pending.Dequeue();
                if (!visited.Add(button)) continue;
                if (!button.transform.IsChildOf(menu.transform)) throw new System.InvalidOperationException("导航越过主菜单。");
                var nav = button.navigation;
                foreach (var next in new[] { nav.selectOnUp, nav.selectOnDown, nav.selectOnLeft, nav.selectOnRight })
                    if (next != null) pending.Enqueue(next);
            }
            int expectedReachable = menu.menuButtons.Length + menu.pouchButtons.Length;
            if (visited.Count != expectedReachable) throw new System.InvalidOperationException("存在方向键无法到达的菜单入口。");
        }
        var filter = typeof(InventoryInputBuffer).GetMethod("FilterRequests", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var menuRequests = InventoryInputRequest.ToggleMainMenu | InventoryInputRequest.ToggleMainMenuFromKeyboard;
        var request = menuRequests | InventoryInputRequest.UsePouch1 | InventoryInputRequest.Interact;
        var paused = (InventoryInputRequest)filter.Invoke(null, new object[] { request, true, false, false });
        var reset = (InventoryInputRequest)filter.Invoke(null, new object[] { request, false, true, true });
        if (paused != menuRequests || reset != menuRequests)
            throw new System.InvalidOperationException("暂停或恢复帧丢失主菜单请求，或泄漏游戏动作。");
        var testObject = new GameObject("MainMenuInputCheck") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var source = testObject.AddComponent<PSInput>();
            typeof(PlayerInputInterface).GetProperty("MainMenuRequested").SetValue(source, true);
            source.pouchUse1 = true;
            var buffer = new InventoryInputBuffer();
            buffer.Capture(null, source, 100, true, false, false);
            InventoryInputSnapshot snapshot;
            if (!buffer.TryConsume(100, true, true, false, false, out snapshot) || snapshot.Requests != InventoryInputRequest.ToggleMainMenu)
                throw new System.InvalidOperationException("Options请求未从输入源正确传递到暂停快照。");
            if (buffer.TryConsume(100, true, true, false, false, out snapshot))
                throw new System.InvalidOperationException("菜单请求被重复领取。");

            var keyboard = testObject.AddComponent<KeyboardInput>();
            typeof(PlayerInputInterface).GetProperty("MainMenuRequested").SetValue(keyboard, true);
            buffer.Capture(keyboard, null, 101, true, false, false);
            if (!buffer.TryConsume(101, true, true, false, false, out snapshot) || snapshot.Requests != InventoryInputRequest.ToggleMainMenuFromKeyboard)
                throw new System.InvalidOperationException("Esc 请求未在暂停快照中保留一级菜单操作和键盘来源。");
        }
        finally { Object.DestroyImmediate(testObject); }
        Debug.Log("主菜单配置检查通过：九个入口可达，暂停和恢复帧只保留菜单请求。实体操作仍需Play验证。");
    }

    /// <summary>主菜单使用的暖白文字颜色。</summary>
    private static readonly Color TextColor = new Color(0.88f, 0.85f, 0.76f);
    /// <summary>分隔线和标题使用的旧金色。</summary>
    private static readonly Color Gold = new Color(0.62f, 0.52f, 0.32f);

    /// <summary>只在指定SampleScene中安装；从现有详情栏复用中文字体。</summary>
    public static MainMenuUI Install(InventoryManager inventory)
    {
        if (inventory.gameObject.scene.path != "Assets/UnityDefaults/Scenes/SampleScene.unity")
            throw new System.InvalidOperationException("主菜单只安装到SampleScene。");
        if (inventory.mainMenuUI != null) return inventory.mainMenuUI;
        var font = inventory.panelUI.tooltip.title.font;
        var root = Rect("MainMenu", inventory.panelUI.transform.parent, Vector2.zero, Vector2.one);
        root.gameObject.SetActive(false);
        var menu = root.gameObject.AddComponent<MainMenuUI>();
        Panel("Shade", root, Vector2.zero, Vector2.one, new Color(0.025f, 0.025f, 0.02f, 0.25f));
        var left = Panel("MenuColumn", root, new Vector2(0.025f, 0.19f), new Vector2(0.285f, 0.84f), new Color(0.045f, 0.043f, 0.035f, 0.87f));
        var right = Panel("PouchColumn", root, new Vector2(0.755f, 0.19f), new Vector2(0.975f, 0.84f), new Color(0.045f, 0.043f, 0.035f, 0.87f));
        Label("Heading", left, font, "主菜单", new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.97f), 34, Gold);
        Panel("Rule", left, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.843f), Gold);
        menu.menuButtons = new Button[3];
        string[] names = { "装备", "背包", "返回游戏" };
        string[] notes = { "查看与更换当前装备", "查看物品与快捷绑定", "关闭菜单，继续探索" };
        for (int i = 0; i < 3; i++)
        {
            float y = 0.63f - i * 0.21f;
            Button button = Button("Entry" + i, left, new Vector2(0.055f, y), new Vector2(0.945f, y + 0.18f));
            Label("Title", button.transform, font, names[i], new Vector2(0.07f, 0.48f), new Vector2(0.93f, 0.93f), 30, TextColor);
            Label("Description", button.transform, font, notes[i], new Vector2(0.07f, 0.08f), new Vector2(0.93f, 0.47f), 19, TextColor * new Color(1, 1, 1, 0.7f));
            menu.menuButtons[i] = button;
        }
        Label("PouchHeading", right, font, "随身包", new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.97f), 32, Gold);
        Panel("Rule", right, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.843f), Gold);
        menu.pouchButtons = new Button[6];
        menu.pouchIcons = new Image[6];
        menu.pouchLabels = new TMP_Text[6];
        string[] directions = { "上", "下", "左", "右", "5", "6" };
        for (int i = 0; i < 6; i++)
        {
            float x = 0.07f + (i % 2) * 0.45f;
            float y = 0.59f - (i / 2) * 0.24f;
            var button = Button("Pouch" + i, right, new Vector2(x, y), new Vector2(x + 0.41f, y + 0.22f));
            Label("Direction", button.transform, font, directions[i], new Vector2(0.04f, 0.7f), new Vector2(0.3f, 0.98f), 20, Gold);
            var icon = Rect("Icon", button.transform, new Vector2(0.22f, 0.29f), new Vector2(0.78f, 0.9f)).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            menu.pouchIcons[i] = icon;
            menu.pouchLabels[i] = Label("Item", button.transform, font, "未绑定", new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.29f), 18, TextColor);
            menu.pouchLabels[i].alignment = TextAlignmentOptions.Center;
            menu.pouchButtons[i] = button;
        }
        Label("PouchNote", right, font, "选择位置，进入背包编辑", new Vector2(0.07f, 0.02f), new Vector2(0.94f, 0.09f), 18, TextColor);
        var footer = Panel("Footer", root, new Vector2(0.025f, 0.04f), new Vector2(0.975f, 0.15f), new Color(0.035f, 0.033f, 0.028f, 0.9f));
        menu.helpText = Label("Help", footer, font, "选择功能，进入对应界面\n方向键 / 摇杆 导航    Enter / × 确认    Esc / 圆圈 返回    Options 关闭", new Vector2(0.025f, 0.1f), new Vector2(0.975f, 0.9f), 23, TextColor);
        for (int i = 0; i < 3; i++)
            Navigation(menu.menuButtons[i], i > 0 ? menu.menuButtons[i - 1] : null, i < 2 ? menu.menuButtons[i + 1] : null, null, menu.pouchButtons[i * 2]);
        for (int i = 0; i < 6; i++)
            Navigation(menu.pouchButtons[i], i >= 2 ? menu.pouchButtons[i - 2] : null, i < 4 ? menu.pouchButtons[i + 2] : null,
                i % 2 == 0 ? menu.menuButtons[i / 2] : menu.pouchButtons[i - 1], i % 2 == 0 ? menu.pouchButtons[i + 1] : null);
        const string folder = "Assets/Art/Prefabs/UI";
        System.IO.Directory.CreateDirectory(folder);
        PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, folder + "/MainMenu.prefab", InteractionMode.AutomatedAction);
        inventory.mainMenuUI = menu;
        EditorUtility.SetDirty(inventory);
        EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
        return menu;
    }

    /// <summary>创建按父区域比例定位的矩形，保持屏幕尺寸变化时的左右分区。</summary>
    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>创建纯色面板；不额外引入贴图，背景接收射线阻止点击穿透。</summary>
    private static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        var rect = Rect(name, parent, min, max);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    /// <summary>创建共用中文字体的文字，允许小屏幕缩小并换行，不拦截鼠标。</summary>
    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string value, Vector2 min, Vector2 max, float size, Color color)
    {
        var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.7f;
        text.fontSizeMax = size;
        text.color = color;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        return text;
    }

    /// <summary>创建可由鼠标和手柄确认的按钮，焦点立即变亮。</summary>
    private static Button Button(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = Panel(name, parent, min, max, Color.white);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = new Color(0.11f, 0.10f, 0.08f, 0.8f);
        colors.highlightedColor = new Color(0.27f, 0.23f, 0.15f, 0.95f);
        colors.selectedColor = new Color(0.36f, 0.29f, 0.17f, 1);
        colors.pressedColor = new Color(0.46f, 0.36f, 0.19f, 1);
        colors.fadeDuration = 0;
        button.colors = colors;
        return button;
    }

    /// <summary>显式连接左右功能区；边缘停留，不跳到隐藏的背包按钮。</summary>
    private static void Navigation(Button button, Selectable up, Selectable down, Selectable left, Selectable right)
    {
        button.navigation = new Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit,
            selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }
}
