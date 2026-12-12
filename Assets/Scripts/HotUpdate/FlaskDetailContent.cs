using System;
using System.IO;
using UnityEngine;
using XLua;

/// <summary>加载原素瓶图标和说明函数，供背包按格内数量显示详情。</summary>
internal static class FlaskDetailContent
{
    /// <summary>本次运行加载的原素瓶图标资源包。</summary>
    private static AssetBundle bundle;
    /// <summary>当前版本供背包详情使用的图标。</summary>
    private static Sprite icon;
    /// <summary>随包图标用固定标记，新图标用清单指纹。同一内容只加载一个 AssetBundle。</summary>
    private static string iconKey;
    /// <summary>切换成功后通知已经打开的详情面板，使用原来的格内数量重画。</summary>
    internal static event Action Changed;

    /// <summary>运行原素瓶说明脚本的 Lua 环境。</summary>
    private static LuaEnv lua;
    /// <summary>接收物品编号、格内数量、原说明并返回显示文字的 Lua 函数。</summary>
    private static LuaFunction describe;

    /// <summary>Windows 编辑器或客户端启动时，一起准备 V1 的图标和 Lua 函数。</summary>
    internal static void LoadBuiltIn()
    {
        try
        {
            // 随包资源目录：StreamingAssets/HotUpdate/V1
            string folder = Path.Combine(Application.streamingAssetsPath, "HotUpdate", "V1");
            string path = Path.Combine(folder, "flask-icons.bundle");
            if (!File.Exists(path)) throw new FileNotFoundException("请先制作随包 V1 图标包。", path);

            // 原客户端把多个图标放在同一张图集里，只取名为 HealingFlask 的 Sprite。
            bundle = AssetBundle.LoadFromFile(path);
            icon = ReadIcon(bundle);
            iconKey = "builtin";

            // 3) 建立 Lua 环境，执行 FlaskDetail.lua
            //    脚本约定：整个文件返回一个函数 (itemId, count, desc) -> string
            lua = new LuaEnv();
            describe = LoadFunction(lua, File.ReadAllText(Path.Combine(folder, "FlaskDetail.lua")));

            // 4) 注册退出回调，游戏关闭时统一释放
            Application.quitting += Release;
            Debug.Log("原素瓶详情：已加载随包 V1 的图标和 Lua。");
        }
        catch (Exception error)
        {
            // 加载失败属于可降级情况：先清掉半成品，再打警告，游戏继续用原始图标和说明
            Release();
            Debug.LogWarning($"原素瓶详情使用物品原图和原说明。{error.Message}");
        }
    }

    /// <summary>新版包用固定地址存放一张 Sprite，旧包继续按图集和切片名称读取。</summary>
    private static Sprite ReadIcon(AssetBundle source)
    {
        if (source == null) throw new InvalidDataException("Unity 无法打开原素瓶图标包。");
        Sprite result;
        if (source.Contains("flask-detail-icon"))
            result = source.LoadAsset<Sprite>("flask-detail-icon");
        else
        {
            var sprites = source.LoadAssetWithSubAssets<Sprite>("Assets/Art/Textures/Inventory/InventoryIcons.png");
            result = Array.Find(sprites, sprite => sprite.name == "HealingFlask");
        }
        if (result == null) throw new InvalidDataException("图标包中找不到原素瓶 Sprite。");
        return result;
    }

    /// <summary>在指定的 Lua 环境中执行脚本，取出它返回的说明函数。</summary>
    private static LuaFunction LoadFunction(LuaEnv environment, string script)
    {
        // 此处执行文件最外层的 return function，module[0] 保存函数本身。此时还没有传入瓶数。
        object[] module = environment.DoString(script, "FlaskDetail");
        if (module.Length == 1 && module[0] is LuaFunction function) return function;
        throw new InvalidDataException("FlaskDetail.lua 需要返回一个说明函数。");
    }

    /// <summary>用格内数量调用说明函数，检查背包收到的是一段文字。</summary>
    private static string Describe(LuaFunction function, string itemId, long count, string original)
    {
        // 到这里才进入 Lua 函数体。格子数量来自背包；result[0] 是交给界面显示的字符串。
        object[] result = function.Call(itemId, count, original);
        if (result.Length == 1 && result[0] is string text) return text;
        throw new InvalidDataException("原素瓶说明函数需要返回一段文字。");
    }

    /// <summary>试加载新图标并用一瓶、两瓶调用 Lua。两项通过且版本记录写入成功后，一起切换。</summary>
    internal static string Activate(string path, string key, string script, string version, Action afterTrial)
    {
        bool changeIcon = icon == null || iconKey != key;
        AssetBundle candidate = null;
        Sprite nextIcon = icon;
        var nextLua = new LuaEnv();
        LuaFunction nextFunction = null;
        string oneBottle;
        string twoBottles;
        try
        {
            // 旧图标仍在详情中显示。新包先放在局部变量里，任何一步失败都能只释放候选内容。
            if (changeIcon)
            {
                candidate = AssetBundle.LoadFromFile(path);
                nextIcon = ReadIcon(candidate);
            }
            nextFunction = LoadFunction(nextLua, script);
            oneBottle = Describe(nextFunction, "estus_flask_test", 1, "原说明");
            twoBottles = Describe(nextFunction, "estus_flask_test", 2, "原说明");
            // 下载完成只代表字节完整。试用成功才写 active.json；离线恢复时无需重新写记录。
            afterTrial?.Invoke();
        }
        catch
        {
            if (candidate != null) candidate.Unload(true);
            nextFunction?.Dispose();
            nextLua.Dispose();
            throw;
        }

        AssetBundle oldBundle = bundle;
        LuaFunction oldFunction = describe;
        LuaEnv oldLua = lua;
        if (changeIcon) bundle = candidate;
        icon = nextIcon;
        iconKey = key;
        describe = nextFunction;
        lua = nextLua;
        Application.quitting -= Release;
        Application.quitting += Release;
        // 主线程先交给界面一整套新内容，再释放旧对象，避免详情短暂指向已卸载的 Sprite。
        try { Changed?.Invoke(); }
        catch (Exception error) { Debug.LogException(error); }
        if (changeIcon && oldBundle != null) oldBundle.Unload(true);
        oldFunction?.Dispose();
        oldLua?.Dispose();
        return $"原素瓶详情：已启用 {version} 的图标和 Lua。图标：{icon.name}。\n试读 1 瓶：{oneBottle}\n试读 2 瓶：{twoBottles}";
    }

    /// <summary>选中原素瓶时，用实际格内数量取得说明；其他物品沿用背包传入的显示内容。</summary>
    internal static void Apply(ItemData item, long count, ref Sprite displayIcon, ref string description)
    {
        // 只处理原素瓶；describe 未加载成功时也直接放行，让背包用原图/原说明
        if (item == null || item.itemId != "estus_flask_test" || describe == null) return;
        try
        {
            // 调用 Lua 函数，把结果写回 ref 参数，UI 直接就能显示
            string text = Describe(describe, item.itemId, count, description);
            displayIcon = icon;
            description = text;
        }
        catch (Exception error)
        {
            // Lua 出错时不影响本次显示：沿用原始图标和说明
            Debug.LogWarning($"原素瓶详情沿用物品原图和原说明。{error.Message}");
        }
    }

    /// <summary>退出或加载失败时释放本次读取的 Lua 函数、运行环境和图标包。</summary>
    private static void Release()
    {
        // 先解绑退出事件，防止重复触发
        Application.quitting -= Release;
        // 释放 Lua 函数和环境（顺序：先函数后环境）
        describe?.Dispose();
        describe = null;
        lua?.Dispose();
        lua = null;
        // 图标只是 Sprite 引用，置空即可
        icon = null;
        iconKey = null;
        // 卸载 AssetBundle，true 表示连已加载的资产一并卸载
        if (bundle != null) bundle.Unload(true);
        bundle = null;
    }
}