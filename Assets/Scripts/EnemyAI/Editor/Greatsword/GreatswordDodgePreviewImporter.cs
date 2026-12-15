using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>为四个闪身预览素材配置 Humanoid 和原地姿势，并提供导入结果检查。</summary>
public sealed class GreatswordDodgePreviewImporter : AssetPostprocessor
{
    /// <summary>只处理本次导入的侧闪原地素材，不影响其他动画包。</summary>
    private bool IsCandidate => assetPath.StartsWith(GreatswordDodgePreview.Pack, StringComparison.Ordinal) &&
        (assetPath.EndsWith("Lt_90.fbx") || assetPath.EndsWith("Rt_90.fbx"));

    /// <summary>从各 FBX 自身骨架创建 Avatar，避免引用未导入的示例模型。</summary>
    private void OnPreprocessModel()
    {
        if (!IsCandidate) return;
        var importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.sourceAvatar = null;
    }

    /// <summary>保留起跳的身体高度变化并烘入姿势，根刚体只由侧闪代码执行水平位移。</summary>
    private void OnPreprocessAnimation()
    {
        if (!IsCandidate) return;
        var importer = (ModelImporter)assetImporter;
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.loopTime = false;
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalPositionXZ = true;
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;
            clip.heightFromFeet = false;
        }
        importer.clipAnimations = clips;
    }

    /// <summary>检查四个导入素材的 Avatar、Humanoid 曲线和时长，不进入或退出播放模式。</summary>
    [MenuItem("Tools/Enemy/检查闪身对比素材")]
    public static void Validate()
    {
        var guids = AssetDatabase.FindAssets("t:Model", new[] { GreatswordDodgePreview.Pack.TrimEnd('/') });
        if (guids.Length != 4) throw new InvalidOperationException("应有四个闪身候选 FBX。");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            var avatar = assets.OfType<Avatar>().FirstOrDefault();
            var clip = assets.OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (avatar == null || !avatar.isValid || !avatar.isHuman || clip == null || !clip.isHumanMotion || clip.length <= 0f)
                throw new InvalidOperationException("闪身素材未成功导入为 Humanoid：" + path);
            Debug.Log($"闪身素材检查通过：{clip.name}，{clip.length:0.000} 秒。此检查不代表实机观感已验证。");
        }
    }
}
