using System.Collections.Generic;
using UnityEngine;

/// <summary>记录大剑兵在处决轨道中最后显示的姿势，并在起身后逐渐交回当前地面动画。</summary>
internal sealed class GreatswordGetUpBlend
{
    /// <summary>从起身末帧混合到地面动作所用的游戏秒数。</summary>
    private const float BlendSeconds = .36f;
    /// <summary>用于记录骨盆相对位置和朝向的大剑兵根节点。</summary>
    private readonly Transform root;
    /// <summary>动画驱动的骨盆，处决交回 Animator 时可能随模型根节点一起转向。</summary>
    private readonly Transform hips;
    /// <summary>持剑右手，剑柄以手腕为参照进行混合。</summary>
    private readonly Transform hand;
    /// <summary>需要跟随掌心的可见剑身。</summary>
    private readonly Transform mesh;
    /// <summary>剑柄握点在网格内的局部位置。</summary>
    private readonly Vector3 grip;
    /// <summary>除骨盆之外需要混合的所有人形骨骼，包含手指。</summary>
    private readonly Transform[] bones;
    /// <summary>处决受击轨道最后显示的各骨骼的局部位置和世界朝向。</summary>
    private readonly Pose[] source;
    /// <summary>这一帧 Animator 和握剑修正给出的局部姿势，下次求值前还原。</summary>
    private readonly Pose[] target;
    /// <summary>目标骨骼在本帧的世界朝向，在覆盖父骨骼之前读取。</summary>
    private readonly Quaternion[] targetRotation;
    /// <summary>坐标交回角色控制器时的根节点朝向，用于让过渡跟随之后的转身。</summary>
    private Quaternion startRoot;
    /// <summary>处决刚结束，需以控制器恢复后的根节点定位末帧骨盆。</summary>
    private bool needsAnchor;
    /// <summary>末帧骨盆初始记录世界姿势，交接时将位置换算到恢复后的角色根节点下。</summary>
    private Pose sourceHips;
    /// <summary>末帧剑柄位置和剑刃朝向，以右手为参照。</summary>
    private Pose sourceGrip;
    /// <summary>混合前的骨盆局部姿势。</summary>
    private Pose targetHips;
    /// <summary>混合前的剑身局部姿势。</summary>
    private Pose targetMesh;
    /// <summary>从起身交回地面动作以来经过的游戏秒数。</summary>
    private float elapsed;
    /// <summary>已记录这一轮处决的姿势，等待或正在混合。</summary>
    private bool hasSource;
    /// <summary>骨骼上还有上一次显示用的混合结果，需要还原。</summary>
    private bool applied;

    /// <summary>首次被处决时缓存动画实际使用的骨骼和握柄。</summary>
    internal GreatswordGetUpBlend(GreatswordEnemyController enemy, Transform mesh, Vector3 grip)
    {
        root = enemy.transform;
        this.mesh = mesh;
        this.grip = grip;
        hips = enemy.animator.GetBoneTransform(HumanBodyBones.Hips);
        hand = enemy.animator.GetBoneTransform(HumanBodyBones.RightHand);
        var mapped = new List<Transform>();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            var bone = enemy.animator.GetBoneTransform((HumanBodyBones)i);
            if (bone != null && bone != hips) mapped.Add(bone);
        }
        // 父骨骼先写入世界朝向，随后写入子骨骼，各关节才会沿最短路径转到目标。
        var ordered = new List<Transform>(mapped.Count);
        foreach (var node in hips.GetComponentsInChildren<Transform>(true))
            if (mapped.Contains(node)) ordered.Add(node);
        bones = ordered.ToArray();
        targetRotation = new Quaternion[bones.Length];
        source = new Pose[bones.Length];
        target = new Pose[bones.Length];
    }

    /// <summary>在剑柄和手腕完成本帧修正后，记录实际显示的起身姿势。</summary>
    internal void Capture()
    {
        for (int i = 0; i < bones.Length; i++) source[i] = new Pose(bones[i].localPosition, bones[i].rotation);
        sourceHips = new Pose(hips.position, hips.rotation);
        needsAnchor = true;
        sourceGrip = HandGrip();
        hasSource = true;
        elapsed = 0f;
    }

    /// <summary>将起身末帧混入本帧的实际地面姿势，握柄在两帧各自的掌心位置之间移动。</summary>
    internal void Blend(float deltaTime)
    {
        if (!hasSource) return;
        if (elapsed >= BlendSeconds)
        {
            hasSource = false;
            return;
        }

        float weight = Mathf.SmoothStep(0f, 1f, elapsed / BlendSeconds);
        elapsed += deltaTime;
        if (needsAnchor)
        {
            sourceHips.position = root.InverseTransformPoint(sourceHips.position);
            startRoot = root.rotation;
            needsAnchor = false;
        }
        Quaternion turn = root.rotation * Quaternion.Inverse(startRoot);
        for (int i = 0; i < bones.Length; i++)
        {
            target[i] = LocalPose(bones[i]);
            targetRotation[i] = bones[i].rotation;
        }
        targetHips = LocalPose(hips);
        targetMesh = LocalPose(mesh);
        Pose targetGrip = HandGrip();
        hips.SetPositionAndRotation(Vector3.Lerp(root.TransformPoint(sourceHips.position), hips.position, weight),
            Quaternion.Slerp(turn * sourceHips.rotation, hips.rotation, weight));
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].localPosition = Vector3.Lerp(source[i].position, target[i].position, weight);
            bones[i].rotation = Quaternion.Slerp(turn * source[i].rotation, targetRotation[i], weight);
        }

        mesh.rotation = hand.rotation * Quaternion.Slerp(sourceGrip.rotation, targetGrip.rotation, weight);
        mesh.position += hand.TransformPoint(Vector3.Lerp(sourceGrip.position, targetGrip.position, weight)) - mesh.TransformPoint(grip);
        applied = true;
    }

    /// <summary>在动画或握剑逻辑再次求值前，撤回仅供显示的混合。</summary>
    internal void Restore()
    {
        if (!applied) return;
        hips.SetLocalPositionAndRotation(targetHips.position, targetHips.rotation);
        for (int i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(target[i].position, target[i].rotation);
        mesh.SetLocalPositionAndRotation(targetMesh.position, targetMesh.rotation);
        applied = false;
    }

    /// <summary>死亡、再次发起处决或武器已经开窗时，直接显示当前动作。</summary>
    internal void Cancel()
    {
        Restore();
        hasSource = false;
    }

    /// <summary>读取右手坐标里的实际握点和剑身朝向。</summary>
    private Pose HandGrip() => new Pose(hand.InverseTransformPoint(mesh.TransformPoint(grip)), Quaternion.Inverse(hand.rotation) * mesh.rotation);

    /// <summary>读取动画节点当前的局部位置和旋转。</summary>
    private static Pose LocalPose(Transform node) => new Pose(node.localPosition, node.localRotation);
}
