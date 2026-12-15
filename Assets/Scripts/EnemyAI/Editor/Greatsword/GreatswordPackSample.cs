using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

/// <summary>记录大剑素材在验收模型上的逐帧刀刃和姿势数据。</summary>
public static class GreatswordPackSample
{
    /// <summary>采样攻击组及用于空中动作的起落片段。</summary>
    public static void Run()
    {
        EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        var actor = Object.FindAnyObjectByType<GreatswordB2TestPanel>().swordsman;
        var animator = actor.PlayerModel.GetComponent<Animator>();
        var sword = animator.GetComponentInChildren<BoxCollider>(true);
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = true;
        animator.fireEvents = false;
        var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand,
            HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
        int axis = sword.size.x > sword.size.y ? 0 : 1;
        if (sword.size.z > sword.size[axis]) axis = 2;
        var tip = sword.center;
        var heel = sword.center;
        tip[axis] += Mathf.Sign(tip[axis]) * sword.size[axis] * 0.5f;
        heel[axis] -= Mathf.Sign(heel[axis]) * sword.size[axis] * 0.5f;
        var folder = "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid";
        using var rows = new StreamWriter("Evidence/B2/pack-attack-samples.tsv");
        rows.WriteLine("clip\tframe\troot\ttip\theel\thips\thead\tleftHand\trightHand\tleftFoot\trightFoot");
        foreach (var file in Directory.GetFiles(folder + "/02_Attack", "*.anim", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(folder + "/05_Jump/02_Jump_Combat/01_Jump_Combat_0", "*.anim")))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\','/'));
            animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator.Rebind();
            var graph = PlayableGraph.Create(clip.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var animation = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput.Create(graph, "sample", animator).SetSourcePlayable(animation);
            graph.Play();
            graph.Evaluate(0f);
            var joints = bones.Select(animator.GetBoneTransform).ToArray();
            for (int frame = 0; frame < Mathf.RoundToInt(clip.length * 60); frame++)
            {
                if (frame > 0) graph.Evaluate(1f / 60f);
                var points = joints.Select(bone => Format(animator.transform.InverseTransformPoint(bone.position)));
                var h = Format(animator.transform.InverseTransformPoint(sword.transform.TransformPoint(heel)));
                var t = Format(animator.transform.InverseTransformPoint(sword.transform.TransformPoint(tip)));
                rows.WriteLine($"{clip.name}\t{frame}\t{Format(animator.deltaPosition)}\t{t}\t{h}\t{string.Join("\t",points)}");
            }
            graph.Destroy();
        }
    }

    /// <summary>使用固定格式输出坐标。</summary>
    private static string Format(Vector3 point) =>
        string.Format(CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4}", point.x, point.y, point.z);
}
