
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class EnemyB1PlayCheck
{
    private const string Key = "EnemyB1PlayCheckStage";
    private static double start;
    private static EnemyB1Player player;
    private static Animator animator;
    private static Vector3 firstRoot;
    private static Vector3 stoppedRoot;

    static EnemyB1PlayCheck()
    {
        EditorApplication.playModeStateChanged += OnMode;
    }

    public static void Run()
    {
        File.WriteAllText("Evidence/play-check.txt", "");
        Open(1);
    }

    private static void Open(int stage)
    {
        SessionState.SetInt(Key, stage);
        string group = stage == 1 ? "YBot" : "GolemHumanoid";
        EditorSceneManager.OpenScene($"Assets/B1Preview/{group}_Preview.unity");
        EditorApplication.EnterPlaymode();
    }

    private static void OnMode(PlayModeStateChange mode)
    {
        int stage = SessionState.GetInt(Key, 0);
        if (stage == 0) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            start = -1;
            EditorApplication.update += Tick;
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            if (stage == 1) Open(2);
            else
            {
                SessionState.EraseInt(Key);
                EditorApplication.Exit(stage == 2 ? 0 : 1);
            }
        }
    }

    private static void Tick()
    {
        int stage = SessionState.GetInt(Key, 0);
        try
        {
            if (start < 0)
            {
                player = UnityEngine.Object.FindAnyObjectByType<EnemyB1Player>();
                animator = player.GetComponent<Animator>();
                var method = typeof(EnemyB1Player).GetMethod("Play", BindingFlags.Instance | BindingFlags.NonPublic);
                var find = typeof(EnemyB1Player).GetMethod("Find", BindingFlags.Instance | BindingFlags.NonPublic);
                var clip = (AnimationClip)find.Invoke(player, new object[] { stage == 1 ? "Combo_Attack_01_01" : "Stun_Start" });
                if (stage == 2)
                    typeof(EnemyB1Player).GetField("stunStep", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, 1);
                method.Invoke(player, new object[] { clip, 0f, true });
                firstRoot = animator.transform.position;
                stoppedRoot = new Vector3(float.NaN, 0, 0);
                start = EditorApplication.timeSinceStartup;
                return;
            }

            double elapsed = EditorApplication.timeSinceStartup - start;
            if (stage == 1)
            {
                if (elapsed > 2.65 && float.IsNaN(stoppedRoot.x))
                    stoppedRoot = animator.transform.position;
                if (elapsed < 3.4) return;
                float moved = Vector3.Distance(stoppedRoot, firstRoot);
                float afterEnd = Vector3.Distance(stoppedRoot, animator.transform.position);
                if (moved < 2 || afterEnd > 0.015f) throw new InvalidOperationException($"first attack root {moved:F3}; movement after end {afterEnd:F3}");
                File.AppendAllText("Evidence/play-check.txt", $"YBot attack played once, moved {moved:F3} m; movement after stop {afterEnd:F3} m\n");
            }
            else
            {
                if (elapsed < 6.4) return;
                int step = (int)typeof(EnemyB1Player).GetField("stunStep", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(player);
                float hips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
                if (step != 0 || hips < 0.75f) throw new InvalidOperationException($"stun step {step}; ending hips {hips:F3}");
                File.AppendAllText("Evidence/play-check.txt", $"Golem stun sequence reached standing; ending hips {hips:F3} m\n");
            }
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
        }
        catch (Exception e)
        {
            File.AppendAllText("Evidence/play-check.txt", e + "\n");
            SessionState.SetInt(Key, -1);
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
        }
    }
}

