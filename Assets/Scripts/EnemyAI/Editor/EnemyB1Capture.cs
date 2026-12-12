
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class EnemyB1Capture
{
    public static void Run()
    {
        Capture("YBot", "Idle_Combat", 0.01f);
        Capture("YBot", "Combo_Attack_01_01", 0.29f);
        Capture("YBot", "Combo_Attack_01_01", 0.55f);
        Capture("GolemHumanoid", "atk_ground02", 0.9f);
        Capture("GolemHumanoid", "atk_ground02", 1.6f);
        Capture("GolemHumanoid", "Stun_Loop", 0.7f);
    }

    private static void Capture(string group, string state, float time)
    {
        EditorSceneManager.OpenScene($"Assets/B1Preview/{group}_Preview.unity");
        var animator = Object.FindAnyObjectByType<Animator>();
        var camera = Object.FindAnyObjectByType<Camera>();
        var clip = animator.runtimeAnimatorController.animationClips.Single(c => c.name == state);
        animator.runtimeAnimatorController = null;
        animator.Rebind();
        var graph = PlayableGraph.Create("B1 Capture");
        var source = AnimationClipPlayable.Create(graph, clip);
        var output = AnimationPlayableOutput.Create(graph, "B1", animator);
        output.SetSourcePlayable(source);
        graph.Play();
        graph.Evaluate(0f);
        for (float elapsed = 0; elapsed < time;)
        {
            float step = Mathf.Min(1f / 60f, time - elapsed);
            graph.Evaluate(step);
            elapsed += step;
        }
        var destination = animator.transform.position + Vector3.up * 0.85f;
        camera.transform.position = destination + new Vector3(2.6f, 1.1f, 3.4f);
        camera.transform.LookAt(destination);
        camera.orthographicSize = 1.37f;
        var target = RenderTexture.GetTemporary(960, 640, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(960, 640, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
        File.WriteAllBytes($"Evidence/{group}-{state}-{time:F2}.png", image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(image);
        graph.Destroy();
    }
}

