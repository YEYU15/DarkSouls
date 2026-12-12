
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class EnemyB1Preview
{
    private const string SwordPack = "Assets/ThirdParty/GreatSwordAnimations";
    private const string GolemPack = "Assets/ThirdParty/Gient_Golem_AnimSet/Animation";
    private const string Output = "Assets/B1Preview";
    private static readonly string[] SwordNames = {
        "Idle_Combat", "Walk_Combat_Loop_F_0", "Walk_Combat_Loop_F_L_90",
        "Walk_Combat_Loop_F_R_90", "Combo_Attack_01_01", "Hit_Combat_F", "Hit_Combat_Death"
    };
    private static readonly string[] GolemNames = {
        "idle", "walk_front", "Walk_Left", "Walk_Right", "atk_front01", "atk_ground02",
        "hit_light_front", "dead01", "Stun_Start", "Stun_Loop", "Stun_End"
    };
    private static readonly string[] InPlaceNames = {
        "idle_inplace", "Walk_Front_inplace", "Walk_Left_inplace", "Walk_Right_inplace",
        "atk_front01_inplace", "atk_ground02_inplace"
    };
    private static readonly HumanBodyBones[] SampleBones = {
        HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot
    };

    public static void Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Directory.CreateDirectory("Evidence");
        if (AssetDatabase.IsValidFolder(Output)) AssetDatabase.DeleteAsset(Output);
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        using var metrics = new StreamWriter("Evidence/clips.tsv");
        using var poses = new StreamWriter("Evidence/poses.tsv");
        using var transitions = new StreamWriter("Evidence/transitions.tsv");
        metrics.WriteLine("group\tclip\tseconds\tfps\thuman\tsourceLoop\tpreviewLoop\trootNetX\trootNetY\trootNetZ\trootSpanX\trootSpanY\trootSpanZ\tevents\tminFootY\tmaxFootY\tleftPlantedTravel\trightPlantedTravel");
        poses.WriteLine("group\tclip\ttime\troot\thips\thead\tleftHand\trightHand\tleftFoot\trightFoot\tgripDistance\tswordTip");
        transitions.WriteLine("first\tfirstTime\tsecond\tsecondTime\tbodyMeanDifference\tmaxBoneDifference");
        string ybotPath = "Assets/Art/Models/YBot/ybot.fbx";
        string golemPath = GolemPack + "/Humanoid/00_T-pose_golem.FBX";
        PreviewGroup("YBot", ybotPath, SwordPack + "/Animation/Humanoid", SwordNames, metrics, poses, true);
        PreviewGroup("GolemHumanoid", golemPath, GolemPack + "/Humanoid", GolemNames.Concat(InPlaceNames).ToArray(), metrics, poses, true, transitions);
        PreviewGroup("GolemGeneric", GolemPack + "/Generic/00_T-pose_golem.FBX", GolemPack + "/Generic", GolemNames.Concat(InPlaceNames).ToArray(), metrics, poses, false);
        AssetDatabase.SaveAssets();
        File.WriteAllText("Evidence/completed.txt", Application.unityVersion);
    }

    private static void PreviewGroup(string group, string modelPath, string folder, string[] names,
        StreamWriter metrics, StreamWriter poses, bool makeScene, StreamWriter transitions = null)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var model = Spawn(modelPath);
        var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
        if (animator.avatar == null || !animator.avatar.isValid || (group != "GolemGeneric" && !animator.isHuman))
            throw new InvalidOperationException("目标模型没有可用的人形 Avatar " + modelPath);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = true;
        animator.runtimeAnimatorController = null;
        animator.Rebind();
        Transform sword = null;
        Vector3 swordTip = Vector3.zero;
        Vector3 swordGrip = Vector3.zero;
        if (group == "YBot")
            (sword, swordTip, swordGrip) = AttachPreviewSword(animator);

        var clips = new List<AnimationClip>();
        var samples = new Dictionary<string, Vector3[][]>();
        foreach (string name in names)
        {
            var source = FindClip(folder, name);
            var clip = UnityEngine.Object.Instantiate(source);
            clip.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            bool sourceLoop = settings.loopTime;
            settings.loopTime = name.StartsWith("idle", StringComparison.OrdinalIgnoreCase) ||
                                name.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (makeScene)
            {
                AssetDatabase.CreateAsset(clip, $"{Output}/{group}_{name}.anim");
                clip.name = name;
                EditorUtility.SetDirty(clip);
            }

            samples[name] = Sample(group, animator, clip, sourceLoop, sword, swordTip, swordGrip, metrics, poses);
            clips.Add(clip);
        }

        if (transitions != null)
        {
            var start = samples["Stun_Start"];
            var loop = samples["Stun_Loop"];
            var end = samples["Stun_End"];
            WriteJoin(transitions, "Stun_Start", 1f, start.Last(), "Stun_Loop", 0f, loop[0]);
            WriteJoin(transitions, "Stun_Loop", 1f, loop.Last(), "Stun_End", 0f, end[0]);
            WriteJoin(transitions, "Stun_Loop", 1f, loop.Last(), "Stun_Loop", 0f, loop[0]);
            foreach (int frame in new[] { 1, 2, 4, 8, 12, 16, 20 })
            {
                WriteJoin(transitions, "Stun_Start", 1f, start.Last(), "Stun_Loop", frame / (float)(loop.Length - 1), loop[frame]);
                WriteJoin(transitions, "Stun_Loop", 1f, loop.Last(), "Stun_Loop", frame / (float)(loop.Length - 1), loop[frame]);
                WriteJoin(transitions, "Stun_Loop", 1f, loop.Last(), "Stun_End", frame / (float)(end.Length - 1), end[frame]);
            }
        }

        if (makeScene)
            SavePreviewScene(group, animator, clips);
    }

    private static GameObject Spawn(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new FileNotFoundException(path);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
    }

    private static AnimationClip FindClip(string folder, string name)
    {
        var clip = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path).Equals(".fbx", StringComparison.OrdinalIgnoreCase) ||
                           Path.GetExtension(path).Equals(".anim", StringComparison.OrdinalIgnoreCase))
            .Where(path => Path.GetFileNameWithoutExtension(path).Equals(name, StringComparison.OrdinalIgnoreCase))
            .SelectMany(path => AssetDatabase.LoadAllAssetsAtPath(path.Replace('\\', '/')).OfType<AnimationClip>())
            .FirstOrDefault(value => !value.name.StartsWith("__preview__", StringComparison.Ordinal));
        if (clip == null) throw new FileNotFoundException(folder + "/" + name);
        return clip;
    }

    private static (Transform, Vector3, Vector3) AttachPreviewSword(Animator target)
    {
        var demo = Spawn(SwordPack + "/Prefabs/9CG_Great_Sword.prefab");
        var source = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Great_Sword");
        var right = target.GetBoneTransform(HumanBodyBones.RightHand);
        var middle = target.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var thumb = target.GetBoneTransform(HumanBodyBones.RightThumbProximal);
        var sword = new GameObject("临时大剑挂点");
        sword.transform.SetParent(right, false);
        var sourceRight = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "hand_r");
        var sourceMiddle = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "middle_01_r");
        var sourceThumb = demo.GetComponentsInChildren<Transform>(true).Single(t => t.name == "thumb_01_r");
        var sourceFrame = GripFrame(sourceRight, sourceMiddle, sourceThumb);
        var targetFrame = GripFrame(right, middle, thumb);
        var sourceOffset = Quaternion.Inverse(sourceFrame) * (source.position - sourceRight.position);
        sword.transform.SetPositionAndRotation(right.position + targetFrame * sourceOffset,
            targetFrame * Quaternion.Inverse(sourceFrame) * source.rotation);
        sword.transform.localScale = new Vector3(
            source.lossyScale.x / right.lossyScale.x, source.lossyScale.y / right.lossyScale.y,
            source.lossyScale.z / right.lossyScale.z);
        var mesh = source.GetComponent<MeshFilter>().sharedMesh;
        sword.AddComponent<MeshFilter>().sharedMesh = mesh;
        sword.AddComponent<MeshRenderer>().sharedMaterial = source.GetComponent<MeshRenderer>().sharedMaterial;
        var vertices = mesh.vertices;
        var grip = vertices.OrderBy(v => (sword.transform.TransformPoint(v) - right.position).sqrMagnitude).First();
        var tip = vertices.OrderByDescending(v => (v - grip).sqrMagnitude).First();
        UnityEngine.Object.DestroyImmediate(demo);
        return (sword.transform, tip, grip);
    }

    private static Quaternion GripFrame(Transform hand, Transform middle, Transform thumb)
    {
        return Quaternion.LookRotation(middle.position - hand.position, thumb.position - hand.position);
    }

    private static Vector3[][] Sample(string group, Animator animator, AnimationClip clip, bool sourceLoop,
        Transform sword, Vector3 swordTip, Vector3 swordGrip, StreamWriter metrics, StreamWriter poses)
    {
        animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        animator.Rebind();
        var graph = PlayableGraph.Create(clip.name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var animation = AnimationClipPlayable.Create(graph, clip);
        animation.SetApplyFootIK(false);
        var output = AnimationPlayableOutput.Create(graph, "B1", animator);
        output.SetSourcePlayable(animation);
        graph.Play();
        try
        {
            graph.Evaluate(0);
            var rootStart = animator.transform.position;
            var min = Vector3.zero;
            var max = Vector3.zero;
            float floor = float.PositiveInfinity;
            float upper = float.NegativeInfinity;
            var left = new List<Vector3>();
            var right = new List<Vector3>();
            var bodyFrames = new List<Vector3[]>();
            var bones = PreviewBones(animator);
            if (group == "GolemGeneric" && clip.name == "walk_front")
            {
                var bindings = AnimationUtility.GetCurveBindings(clip).Select(b => b.path).Distinct().Take(10);
                File.WriteAllLines("Evidence/generic-paths.txt", bindings.Concat(new[] { "-- model --" }).Concat(
                    animator.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, animator.transform))));
            }
            int count = Mathf.CeilToInt(clip.length * 60);
            float step = clip.length / count;
            for (int frame = 0; frame <= count; frame++)
            {
                if (frame > 0)
                    graph.Evaluate(frame == count ? step * 0.999f : step);
                Vector3 root = animator.transform.position - rootStart;
                min = Vector3.Min(min, root);
                max = Vector3.Max(max, root);
                var world = bones.Select(b => b.position).ToArray();
                var body = world.Select(animator.transform.InverseTransformPoint).ToArray();
                bodyFrames.Add(body);
                left.Add(world[4]);
                right.Add(world[5]);
                floor = Mathf.Min(floor, world[4].y, world[5].y);
                upper = Mathf.Max(upper, world[4].y, world[5].y);
                float grip = sword == null ? -1f : Vector3.Distance(world[2], sword.TransformPoint(swordGrip));
                poses.WriteLine($"{group}\t{clip.name}\t{frame * step:F4}\t{Vector(root)}\t" +
                    string.Join("\t", world.Select(Vector)) +
                    $"\t{grip:F4}\t{(sword == null ? "-" : Vector(sword.TransformPoint(swordTip)))}");
            }

            var net = animator.transform.position - rootStart;
            var span = max - min;
            metrics.WriteLine($"{group}\t{clip.name}\t{clip.length:F4}\t{clip.frameRate}\t{clip.humanMotion}\t" +
                $"{sourceLoop}\t{clip.isLooping}\t{net.x:F4}\t{net.y:F4}\t{net.z:F4}\t{span.x:F4}\t{span.y:F4}\t{span.z:F4}\t" +
                $"{AnimationUtility.GetAnimationEvents(clip).Length}\t{floor:F4}\t{upper:F4}\t{PlantedTravel(left):F4}\t{PlantedTravel(right):F4}");
            return bodyFrames.ToArray();
        }
        finally
        {
            graph.Destroy();
        }
    }

    private static Transform[] PreviewBones(Animator animator)
    {
        if (animator.isHuman)
            return SampleBones.Select(animator.GetBoneTransform).ToArray();
        var transforms = animator.GetComponentsInChildren<Transform>(true);
        return new[] { "Bip001 Pelvis", "Bip001 Head", "Bip001 L Hand", "Bip001 R Hand", "Bip001 L Foot", "Bip001 R Foot" }
            .Select(name => transforms.Single(t => t.name == name)).ToArray();
    }

    private static float PlantedTravel(List<Vector3> points)
    {
        float minY = points.Min(p => p.y);
        float travel = 0;
        for (int i = 1; i < points.Count; i++)
        {
            if (Mathf.Max(points[i].y, points[i - 1].y) <= minY + 0.025f)
                travel += Vector2.Distance(new Vector2(points[i].x, points[i].z),
                    new Vector2(points[i - 1].x, points[i - 1].z));
        }
        return travel;
    }

    private static void WriteJoin(StreamWriter file, string first, float firstTime, Vector3[] a,
        string second, float secondTime, Vector3[] b)
    {
        var distances = a.Zip(b, Vector3.Distance).ToArray();
        file.WriteLine($"{first}\t{firstTime:F3}\t{second}\t{secondTime:F3}\t{distances.Average():F4}\t{distances.Max():F4}");
    }

    private static string Vector(Vector3 value)
    {
        return $"{value.x:F4},{value.y:F4},{value.z:F4}";
    }

    private static void SavePreviewScene(string group, Animator animator, List<AnimationClip> clips)
    {
        animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        animator.Rebind();
        var controller = AnimatorController.CreateAnimatorControllerAtPath($"{Output}/{group}_Preview.controller");
        var machine = controller.layers[0].stateMachine;
        var idle = machine.AddState(clips[0].name, new Vector3(220, 60));
        idle.motion = clips[0];
        machine.defaultState = idle;
        for (int i = 1; i < clips.Count; i++)
        {
            var clip = clips[i];
            var state = machine.AddState(clip.name, new Vector3(470 + (i / 8) * 290, 30 + i % 8 * 62));
            state.motion = clip;
        }
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = true;
        animator.gameObject.AddComponent<EnemyB1Player>().Configure(clips.ToArray(), group != "YBot");
        var height = animator.GetBoneTransform(HumanBodyBones.Head).position.y;
        var camera = new GameObject("预览相机").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = height * 1.12f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.16f, .19f, .23f);
        camera.transform.position = new Vector3(height * 2.0f, height * 1.18f, height * 2.8f);
        camera.transform.LookAt(new Vector3(0f, height * .48f, .7f));
        var light = new GameObject("主光").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.35f;
        light.transform.rotation = Quaternion.Euler(35f, -35f, 0f);
        var stage = GameObject.CreatePrimitive(PrimitiveType.Plane);
        stage.name = "地面参照";
        stage.transform.position = Vector3.down * 0.02f;
        stage.transform.localScale = Vector3.one * (height / 2f);
        if (!EditorSceneManager.SaveScene(animator.gameObject.scene, $"{Output}/{group}_Preview.unity"))
            throw new IOException("不能保存预览场景 " + group);
    }
}

