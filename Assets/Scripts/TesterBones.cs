using UnityEngine;

public class TesterBones : MonoBehaviour
{
    public SkinnedMeshRenderer sourceSkinnedMeshRenderer;
    public SkinnedMeshRenderer targetSkinnedMeshRenderer;

    void Start()
    {
        targetSkinnedMeshRenderer.bones = sourceSkinnedMeshRenderer.bones;
    }
}
