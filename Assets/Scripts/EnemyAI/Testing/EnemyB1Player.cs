
using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>在 B1 验证场景中按按钮预览剪辑和石像失衡片段。</summary>
[RequireComponent(typeof(Animator))]
public sealed class EnemyB1Player : MonoBehaviour
{
    /// <summary>预览控制器使用的剪辑副本。</summary>
    [SerializeField] private AnimationClip[] clips;

    /// <summary>此场景是否显示石像的失衡衔接按钮。</summary>
    [SerializeField] private bool golem;

    /// <summary>接收剪辑播放的模型动画组件。</summary>
    private Animator animator;

    /// <summary>当前预览使用的手动更新动画图。</summary>
    private PlayableGraph graph;

    /// <summary>当前播放的片段。</summary>
    private AnimationClipPlayable playable;

    /// <summary>当前剪辑超过此时间时停在末帧或进入下一段。</summary>
    private float endTime;

    /// <summary>石像三段预览的当前步骤，零表示单独播放。</summary>
    private int stunStep;

    /// <summary>失衡保持段的起点，跳过原片段的站姿首帧。</summary>
    private const float StunOffset = 1f / 30f;

    /// <summary>编辑器生成场景时传入当前角色的剪辑。</summary>
    public void Configure(AnimationClip[] previewClips, bool isGolem)
    {
        clips = previewClips;
        golem = isGolem;
    }

    /// <summary>进入播放模式后启动待机预览。</summary>
    private void Start()
    {
        animator = GetComponent<Animator>();
        animator.runtimeAnimatorController = null;
        Play(clips[0]);
    }

    /// <summary>每帧推进预览，单次动作在末帧停止。</summary>
    private void Update()
    {
        if (!graph.IsValid() || playable.GetTime() >= endTime) return;
        graph.Evaluate(Mathf.Min(Time.deltaTime, endTime - (float)playable.GetTime()));
        if (playable.GetTime() + 0.0001 < endTime || stunStep == 0) return;
        if (stunStep == 1)
        {
            stunStep = 2;
            Play(Find("Stun_Loop"), StunOffset, false);
        }
        else if (stunStep == 2)
        {
            stunStep = 3;
            Play(Find("Stun_End"), StunOffset, false);
        }
        else
        {
            stunStep = 0;
        }
    }

    /// <summary>显示当前场景可预览的片段。</summary>
    private void OnGUI()
    {
        if (animator == null) return;
        GUILayout.BeginArea(new Rect(14, 14, 250, Screen.height - 28), GUI.skin.box);
        GUILayout.Label(golem ? "Golem action preview" : "YBot greatsword preview");
        if (golem && GUILayout.Button("Stun: Start > Hold > End"))
        {
            stunStep = 1;
            Play(Find("Stun_Start"));
        }
        foreach (var clip in clips)
        {
            if (!GUILayout.Button(clip.name)) continue;
            stunStep = 0;
            Play(clip);
        }
        GUILayout.EndArea();
    }

    /// <summary>查找石像失衡预览指定的剪辑。</summary>
    private AnimationClip Find(string clipName) => Array.Find(clips, clip => clip.name == clipName);

    /// <summary>从指定时间播放剪辑，并按需要回到初始预览位置。</summary>
    private void Play(AnimationClip clip, float offset = 0f, bool reset = true)
    {
        if (graph.IsValid()) graph.Destroy();
        if (reset)
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator.Rebind();
        }
        graph = PlayableGraph.Create(clip.name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        playable.SetTime(offset);
        var output = AnimationPlayableOutput.Create(graph, "B1", animator);
        output.SetSourcePlayable(playable);
        graph.Play();
        graph.Evaluate(0f);
        endTime = clip.name.StartsWith("idle", StringComparison.OrdinalIgnoreCase) ? float.PositiveInfinity : clip.length - 0.001f;
    }

    /// <summary>退出预览场景时释放动画图。</summary>
    private void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}

