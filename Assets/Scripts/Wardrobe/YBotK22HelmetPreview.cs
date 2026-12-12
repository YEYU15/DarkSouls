using System;
using System.Linq;
using UnityEngine;

/// <summary>将 K22 的硬质头盔挂到 YBot 的头骨上。</summary>
internal static class YBotK22HelmetPreview
{
    /// <summary>用 YBot 原始姿势对位时，避开头部表面所用的头盔缩放比例。</summary>
    private const float HelmetScale = 1.22f;

    /// <summary>在玩家头骨下创建五片刚性头盔。五片共用头骨运动，并保留 K22 的网格和材质。</summary>
    internal static GameObject Create(Animator wearer, GameObject source, GameObject reference)
    {
        if (source == null || reference == null)
            throw new InvalidOperationException("未找到 K22 或 YBot 的原始模型。");

        var sourceHead = source.GetComponentsInChildren<Transform>(true).Single(bone => bone.name == "head");
        var referenceHead = reference.GetComponentsInChildren<Transform>(true)
            .Single(bone => bone.name == "mixamorig:Head");
        var wearerHead = wearer.GetBoneTransform(HumanBodyBones.Head);
        if (wearerHead == null)
            throw new InvalidOperationException("当前玩家的人形骨架缺少头骨。");

        var renderers = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var parts = Enumerable.Range(1, 5)
            .Select(index => renderers.Single(renderer => renderer.name == $"SKM_K22_Head.{index:000}"))
            .ToArray();
        var sourceHeadPosition = source.transform.InverseTransformPoint(sourceHead.position);
        var referenceHeadRotation = Quaternion.Inverse(reference.transform.rotation) * referenceHead.rotation;

        var helmet = new GameObject("K22 头盔试装");
        helmet.transform.SetParent(wearerHead, false);
        helmet.transform.localRotation = Quaternion.Inverse(referenceHeadRotation);
        // 以上、前各 5 毫米为初始对位，让头盔避开 YBot 的头部表面。
        helmet.transform.localPosition = helmet.transform.localRotation * new Vector3(0f, .005f, .005f);
        helmet.transform.localScale = Vector3.one * HelmetScale;

        foreach (var part in parts)
        {
            var meshToSource = source.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var visual = new GameObject(part.name);
            visual.transform.SetParent(helmet.transform, false);
            visual.transform.SetLocalPositionAndRotation(
                (Vector3)meshToSource.GetColumn(3) - sourceHeadPosition, meshToSource.rotation);
            visual.transform.localScale = meshToSource.lossyScale;
            visual.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            visual.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
        }

        return helmet;
    }
}
