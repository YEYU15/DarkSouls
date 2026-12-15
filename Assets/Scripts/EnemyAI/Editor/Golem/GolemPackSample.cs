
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

/// <summary>在石像模型上采样拳脚轨迹和跃击姿势。</summary>
public static class GolemPackSample
{
    /// <summary>记录所有石像攻击的实际逐帧手脚位置。</summary>
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/B1Preview/GolemHumanoid_Preview.unity");
        var animator = Object.FindAnyObjectByType<Animator>();
        animator.runtimeAnimatorController = null;
        animator.fireEvents = false;
        animator.applyRootMotion = true;
        Directory.CreateDirectory("Evidence/B3");
        using var rows = new StreamWriter("Evidence/B3/golem-attack-samples.tsv");
        rows.WriteLine("clip\tframe\troot\tleftHand\trightHand\tleftFoot\trightFoot\thips");
        foreach (var file in Directory.GetFiles("Assets/ThirdParty/Gient_Golem_AnimSet/Animation/Humanoid", "atk_*.fbx"))
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\','/')).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator.Rebind();
            var graph = PlayableGraph.Create(clip.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var animation = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput.Create(graph, "sample", animator).SetSourcePlayable(animation);
            graph.Play();
            graph.Evaluate(0f);
            var joints = new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Hips }.Select(animator.GetBoneTransform).ToArray();
            for (int frame = 0; frame < Mathf.RoundToInt(clip.length * 60); frame++)
            {
                if (frame > 0) graph.Evaluate(1f / 60f);
                rows.WriteLine($"{Path.GetFileNameWithoutExtension(file)}\t{frame}\t{Format(animator.deltaPosition)}\t" +
                    string.Join("\t", joints.Select(bone => Format(animator.transform.InverseTransformPoint(bone.position)))));
            }
            graph.Destroy();
        }
    }

    /// <summary>统一输出坐标格式。</summary>
    private static string Format(Vector3 v) =>
        string.Format(CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4}", v.x, v.y, v.z);
}

