using UnityEditor;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
public class AutoCompileInBackground
{
    private static bool needsCompile = false;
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