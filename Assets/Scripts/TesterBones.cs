using UnityEngine;

public class TesterBones : MonoBehaviour
{
    /// <summary>提供骨骼数组的蒙皮渲染器。</summary>
    public SkinnedMeshRenderer sourceSkinnedMeshRenderer;
    /// <summary>接收源骨骼数组的目标蒙皮渲染器。</summary>
    public SkinnedMeshRenderer targetSkinnedMeshRenderer;

    void Start()
    {
        targetSkinnedMeshRenderer.bones = sourceSkinnedMeshRenderer.bones;
    }
}
