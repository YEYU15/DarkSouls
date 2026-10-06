using UnityEditor;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
public class AutoCompileInBackground
{
    /// <summary>编辑器记录脚本文件是否发生变化；更新回调发现这个标记后触发资源刷新。</summary>
    private static bool needsCompile = false;
    /// <summary>编辑器监听Assets目录下C#脚本变化的文件监视器。</summary>
    private static FileSystemWatcher watcher;

    static AutoCompileInBackground()
    {
        // 监听整个 Assets 文件夹下的所有 .cs 文件
        string path = Application.dataPath;

        watcher = new FileSystemWatcher(path, "*.cs");
        watcher.IncludeSubdirectories = true;

        watcher.Changed += OnChanged;
        watcher.Created += OnChanged;
        watcher.Deleted += OnChanged;
        watcher.Renamed += OnRenamed;

        watcher.EnableRaisingEvents = true;

        // 绑定到 Unity Editor 的刷新周期中
        EditorApplication.update += OnUpdate;
    }

    private static void OnChanged(object sender, FileSystemEventArgs e)
    {
        needsCompile = true;
    }

    private static void OnRenamed(object sender, RenamedEventArgs e)
    {
        needsCompile = true;
    }

    private static void OnUpdate()
    {
        if (needsCompile)
        {
            needsCompile = false;
            // 触发后台刷新和编译
            AssetDatabase.Refresh();
        }
    }
}
