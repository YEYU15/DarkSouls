#if UNITY_EDITOR || (UNITY_STANDALONE_WIN && DEVELOPMENT_BUILD)
using System.IO;
using UnityEngine;
using XLua;

/// <summary>在编辑器或 Windows 开发包启动时，演示如何选择原素瓶提示脚本。</summary>
internal static class EstusLuaTest
{
    /// <summary>本次播放使用的 Lua 环境，退出播放时释放。</summary>
    private static LuaEnv lua;
    /// <summary>背包选中原素瓶时调用的 Lua 提示函数。</summary>
    private static LuaFunction getHint;

    /// <summary>进入播放时读取脚本一次，保存提示函数供背包使用。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadHint()
    {
        Application.quitting += ReleaseHint;
        try
        {
            string source = ReadFlaskScript();
            if (source == null) return;
            lua = new LuaEnv();
            lua.DoString(source, "FlaskHint");
            getHint = lua.Global.Get<LuaFunction>("getFlaskHint");
            if (getHint == null) Debug.LogWarning("Lua 文件中找不到 getFlaskHint 函数。");
        }
        catch (System.Exception error)
        {
            Debug.LogWarning($"原素瓶提示加载失败：{error.Message}");
        }
    }

    /// <summary>传入背包格显示的数量；脚本不可用时让界面只显示原说明。</summary>
    internal static string GetHint(long count)
    {
        try
        {
            return getHint?.Func<long, string>(count);
        }
        catch (LuaException error)
        {
            Debug.LogWarning($"读取原素瓶提示失败：{error.Message}");
            return null;
        }
    }

    /// <summary>退出播放时先释放函数引用，再关闭 Lua 环境。</summary>
    private static void ReleaseHint()
    {
        Application.quitting -= ReleaseHint;
        getHint?.Dispose();
        getHint = null;
        lua?.Dispose();
        lua = null;
    }

    /// <summary>先读明确启用的脚本，再找原来的外部文件，最后使用随包脚本。</summary>
    private static string ReadFlaskScript()
    {
        string folder = Path.Combine(Application.persistentDataPath, "FlaskLesson");
        Directory.CreateDirectory(folder);
        string active = Path.Combine(folder, "Active", "FlaskHint.txt");
        if (File.Exists(active))
        {
            Debug.Log($"原素瓶提示来自已启用的 Lua：{active}");
            return File.ReadAllText(active);
        }

        string path = Path.Combine(folder, "FlaskHint.txt");

        if (File.Exists(path))
        {
            string text = File.ReadAllText(path);
            Debug.Log($"原素瓶提示来自外部文件：{path}");
            return text;
        }

        TextAsset script = Resources.Load<TextAsset>("Lua/FlaskHint");
        if (script == null)
        {
            Debug.LogError("找不到原素瓶脚本 Resources/Lua/FlaskHint.txt");
            return null;
        }

        Debug.Log($"原素瓶提示来自随包文件。外部文件可放在：{path}");
        return script.text;
    }
}
#endif
