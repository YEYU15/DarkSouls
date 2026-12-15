using System;
using BehaviorDesigner.Editor;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using UnityEditor;
using UnityEngine;

/// <summary>验证 Behavior Designer 能否通过编辑器脚本创建、保存和读取带连线的行为树。</summary>
public static class BehaviorDesignerGraphCheck
{
    /// <summary>保存行为树编辑示例的位置。</summary>
    private const string AssetPath = "Assets/BehaviorDesignerGraphExample.asset";

    /// <summary>创建包含 Selector、Sequence 和 Wait 的示例。通过插件保存后，重新读取节点及其顺序。</summary>
    public static void Run()
    {
        var asset = AssetDatabase.LoadAssetAtPath<ExternalBehaviorTree>(AssetPath);
        if (asset != null && asset.GetBehaviorSource().TaskData.JSONSerialization != "{}")
        {
            Verify();
            return;
        }

        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ExternalBehaviorTree>();
            AssetDatabase.CreateAsset(asset, AssetPath);
        }

        var source = new BehaviorSource(asset);
        asset.SetBehaviorSource(source);

        var entry = Place(new EntryTask(), 0, "入口", 340, 30);
        var selector = Place(new Selector(), 1, "按顺序尝试分支", 0, 100);
        var sequence = Place(new Sequence(), 2, "主要分支", -165, 125);
        sequence.AddChild(Place(new Wait { waitTime = 0.2f }, 3, "等待 0.2 秒", -100, 125), 0);
        sequence.AddChild(Place(new Wait { waitTime = 0.4f }, 4, "等待 0.4 秒", 100, 125), 1);
        selector.AddChild(sequence, 0);
        selector.AddChild(Place(new Wait { waitTime = 1f }, 5, "候补等待", 165, 125), 1);
        // 初始化序列化状态，再写入节点，否则首次保存会先尝试从空数据读取。
        source.CheckForSerialization(false);
        source.Save(entry, selector, null);
        JSONSerialization.Save(source);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        Resources.UnloadAsset(asset);
        Verify();
    }

    /// <summary>从磁盘重新读取树，并使用插件编辑器的图形模型检查入口和根节点。</summary>
    public static void Verify()
    {
        var saved = AssetDatabase.LoadAssetAtPath<ExternalBehaviorTree>(AssetPath);
        var source = saved.GetBehaviorSource();
        source.Owner = saved;
        source.CheckForSerialization(true);

        if (source.EntryTask is not EntryTask ||
            source.RootTask is not Selector root ||
            root.Children.Count != 2 ||
            root.Children[0] is not Sequence main ||
            main.Children.Count != 2 ||
            main.Children[0] is not Wait first || !Mathf.Approximately(first.waitTime.Value, 0.2f) ||
            main.Children[1] is not Wait second || !Mathf.Approximately(second.waitTime.Value, 0.4f) ||
            root.Children[1] is not Wait fallback || !Mathf.Approximately(fallback.waitTime.Value, 1f))
            throw new InvalidOperationException("行为树重新读取后，节点、连线或等待时长与预期不符。");

        var graph = ScriptableObject.CreateInstance<GraphDesigner>();
        try
        {
            if (!graph.Load(source, false, Vector2.zero) || graph.RootNode == null || !graph.HasEntryNode())
                throw new InvalidOperationException("Behavior Designer 编辑器未能读取示例行为树。");
        }
        finally
        {
            graph.DestroyNodeDesigners();
            UnityEngine.Object.DestroyImmediate(graph);
        }

        Debug.Log("Behavior Designer graph check PASS: Entry, Selector, Sequence and ordered Wait children loaded.");
    }

    /// <summary>为刚创建的节点设置编号、显示名称和相对于父节点的编辑器坐标。</summary>
    private static T Place<T>(T task, int id, string name, float x, float y) where T : Task
    {
        task.ID = id;
        task.FriendlyName = name;
        task.NodeData = new NodeData { Offset = new Vector2(x, y), FriendlyName = name };
        return task;
    }
}
