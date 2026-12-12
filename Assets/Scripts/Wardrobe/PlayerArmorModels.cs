using UnityEngine;

/// <summary>为玩家换装提供原始骨架、头盔和四套护甲的模型引用，供编辑器和打包后的游戏共用。</summary>
public sealed class PlayerArmorModels : ScriptableObject
{
    /// <summary>提供骨骼绑定姿势的 YBot 原始模型。</summary>
    public GameObject bodyReference;
    /// <summary>K22 的五片刚性头盔来自原始骑士模型。</summary>
    public GameObject helmetReference;
    /// <summary>K21 到 K24 的玩家护甲模型，依照编号排列；K22 还提供身体分区。</summary>
    public GameObject[] kits;
}
