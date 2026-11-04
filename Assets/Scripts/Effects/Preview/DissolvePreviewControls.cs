using UnityEngine;

/// <summary>仅在独立预览场景提供左右角色播放和重置按钮，正式战斗由自己的流程调用角色效果。</summary>
public class DissolvePreviewControls : MonoBehaviour
{
    /// <summary>左侧角色的正式消融组件，用于验证两个角色的材质进度互不影响。</summary>
    [SerializeField]
    private CharacterDissolve leftCharacter = null;

    /// <summary>右侧角色的正式消融组件，与左侧角色引用同一批材质资产，但运行实例不同。</summary>
    [SerializeField]
    private CharacterDissolve rightCharacter = null;

    /// <summary>Unity调用OnGUI绘制预览按钮；只有点击时才调用对应方法，不在这里推进时间。</summary>
    private void OnGUI()
    {
        if (GUI.Button(new Rect(20f, 20f, 130f, 36f), "播放左侧"))
            leftCharacter.PlayDissolve();

        if (GUI.Button(new Rect(160f, 20f, 130f, 36f), "播放右侧"))
            rightCharacter.PlayDissolve();

        if (GUI.Button(new Rect(300f, 20f, 130f, 36f), "重置两侧"))
        {
            leftCharacter.ResetDissolve();
            rightCharacter.ResetDissolve();
        }

        GUI.Label(new Rect(20f, 62f, 420f, 26f),
            $"左侧进度：{leftCharacter.DissolveAmount:P0}    右侧进度：{rightCharacter.DissolveAmount:P0}");
    }
}
