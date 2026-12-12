using System;
using UnityEngine;

/// <summary>保存验收场景与决策调用方共用的大剑招式目录。</summary>
public sealed class GreatswordMoveCatalog : ScriptableObject
{
    /// <summary>按测试面板显示顺序保存招式。</summary>
    public GreatswordMove[] moves;
}

/// <summary>记录一套可以提交给大剑兵动作图的招式。</summary>
[Serializable]
public sealed class GreatswordMove
{
    /// <summary>稳定的招式标识，用于查找和提交请求。</summary>
    public string id;

    /// <summary>验收面板显示的中文名称。</summary>
    public string label;

    /// <summary>由 Animator 参数选择的入口序号。</summary>
    public int slot;

    /// <summary>使用源动画水平根位移的比例。</summary>
    public float motionScale;

    /// <summary>招式所需的姿势或战斗条件。</summary>
    public GreatswordMoveKind kind;
}

/// <summary>大剑兵接收招式时检查的执行条件。</summary>
public enum GreatswordMoveKind
{
    Ground,
    Air,
    Counter,
    Execution
}
