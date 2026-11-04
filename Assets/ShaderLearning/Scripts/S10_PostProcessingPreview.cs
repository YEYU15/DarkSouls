using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>S10新增：只在独立场景播放现有效果，并切换原生后处理观察画面差异。</summary>
public class S10_PostProcessingPreview : MonoBehaviour
{
    /// <summary>S10新增：左侧角色的正式消融与余烬入口。</summary>
    [SerializeField]
    private CharacterDissolve leftCharacter = null;
    /// <summary>S10新增：右侧角色的正式消融与余烬入口。</summary>
    [SerializeField]
    private CharacterDissolve rightCharacter = null;
    /// <summary>S10新增：复用正式血液效果，按钮只调用已有播放入口。</summary>
    [SerializeField]
    private BloodHitEffect bloodEffect = null;
    /// <summary>S10新增：固定相机的URP附加数据，用于切换全部后处理。</summary>
    [SerializeField]
    private UniversalAdditionalCameraData cameraData = null;
    /// <summary>S10新增：本验证场景独立的全局Volume。</summary>
    [SerializeField]
    private Volume previewVolume = null;
    /// <summary>S10新增：Volume创建的运行时Profile副本，按钮不修改资产。</summary>
    private VolumeProfile runtimeProfile;
    /// <summary>S10新增：运行时副本中的原生Bloom组件。</summary>
    private Bloom bloom;
    /// <summary>S10新增：运行时副本中的原生Tonemapping组件。</summary>
    private Tonemapping tonemapping;
    /// <summary>S10新增：开启Bloom时恢复场景配置中的原强度。</summary>
    private float configuredBloomIntensity;

    /// <summary>S10新增：Unity初始化时取得独立运行副本，再缓存本场景保证存在的后处理组件。</summary>
    private void Awake()
    {
        runtimeProfile = previewVolume.profile;
        runtimeProfile.TryGet(out bloom);
        runtimeProfile.TryGet(out tonemapping);
        configuredBloomIntensity = bloom.intensity.value;
    }

    /// <summary>S10新增：Unity绘制按钮；点击时调用正式效果入口或切换原生参数。</summary>
    private void OnGUI()
    {
        if (GUI.Button(new Rect(20, 20, 130, 36), "播放左侧消融")) leftCharacter.PlayDissolve();
        if (GUI.Button(new Rect(160, 20, 130, 36), "播放右侧消融")) rightCharacter.PlayDissolve();
        if (GUI.Button(new Rect(300, 20, 130, 36), "重置两个角色"))
        {
            leftCharacter.ResetDissolve();
            rightCharacter.ResetDissolve();
        }
        if (GUI.Button(new Rect(440, 20, 130, 36), "右侧喷血一次"))
            bloodEffect.Play(rightCharacter.transform.position + new Vector3(0, 1, -0.15f), new Vector3(0, 0.1f, 1).normalized);
        if (GUI.Button(new Rect(580, 20, 130, 36), "固定45%消融"))
        {
            leftCharacter.ResetDissolve();
            rightCharacter.ResetDissolve();
            leftCharacter.SetDissolveAmount(0.45f);
            rightCharacter.SetDissolveAmount(0.45f);
        }

        if (GUI.Button(new Rect(20, 64, 160, 36), "全部后处理：" + (cameraData.renderPostProcessing ? "开" : "关")))
            cameraData.renderPostProcessing = !cameraData.renderPostProcessing;
        if (GUI.Button(new Rect(190, 64, 160, 36), "Bloom：" + (bloom.intensity.value > 0 ? "开" : "关")))
            bloom.intensity.value = bloom.intensity.value > 0 ? 0 : configuredBloomIntensity;
        if (GUI.Button(new Rect(360, 64, 210, 36), "色调映射：" + tonemapping.mode.value))
            tonemapping.mode.value = tonemapping.mode.value == TonemappingMode.Neutral ? TonemappingMode.ACES : TonemappingMode.Neutral;

        GUI.Label(new Rect(20, 106, 820, 26),
            "固定相机与灯光；先播放效果，再切换对照。按钮仅修改运行副本，退出后恢复初始参数。");
    }

    /// <summary>S10新增：退出预览时释放本场景创建的Profile与组件副本，保留原配置资产。</summary>
    private void OnDestroy()
    {
        foreach (VolumeComponent component in runtimeProfile.components) Destroy(component);
        Destroy(runtimeProfile);
    }
}
