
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
using Object = UnityEngine.Object;

/// <summary>为验收项目的大剑兵动作图追加连斩和奔袭斩。</summary>
public static class GreatswordMoveSetup
{
    /// <summary>大剑兵动作图和工作剪辑所在目录。</summary>
    private const string Output = "Assets/Art/Animator/Enemies/Greatsword";

    /// <summary>大剑动画素材包路径。</summary>
    private const string Source = "Assets/ThirdParty/GreatSwordAnimations/Animation/Humanoid/02_Attack";

    /// <summary>载入验收场景，记录两段新动画的姿势和刀尖轨迹。</summary>
    public static void Sample()
    {
        EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        var panel = Object.FindAnyObjectByType<GreatswordB2TestPanel>();
        var animator = panel.swordsman.PlayerModel.GetComponent<Animator>();
        var sword = animator.GetComponentInChildren<BoxCollider>(true);
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = true;
        using var rows = new StreamWriter("Evidence/B2/expanded-moves.tsv");
        rows.WriteLine("clip\tframe\troot\tswordTip\tlocalHips\tlocalHead\tlocalRightHand\tlocalLeftFoot\tlocalRightFoot");
        SampleClip(AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Output}/Combo_Attack_01_01.anim"), animator, sword, rows);
        SampleClip(AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Source}/01_Combo_Attack_01/Combo_Attack_01_02.anim"), animator, sword, rows);
        SampleClip(AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Source}/12_Run_Attack/Run_Attack_01.anim"), animator, sword, rows);
    }

    /// <summary>逐帧求值并记录水平根运动、刀尖和关节相对于根的位置。</summary>
    private static void SampleClip(AnimationClip clip, Animator animator, BoxCollider sword, StreamWriter rows)
    {
        animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        animator.Rebind();
        var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.RightHand,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.Select(animator.GetBoneTransform).ToArray();
        int axis = sword.size.x > sword.size.y ? 0 : 1;
        if (sword.size.z > sword.size[axis]) axis = 2;
        var tip = sword.center;
        tip[axis] += Mathf.Sign(tip[axis]) * sword.size[axis] * 0.5f;
        var graph = PlayableGraph.Create(clip.name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var animation = AnimationClipPlayable.Create(graph, clip);
        AnimationPlayableOutput.Create(graph, "sample", animator).SetSourcePlayable(animation);
        graph.Play();
        graph.Evaluate(0f);
        for (int frame = 0; frame < Mathf.RoundToInt(clip.length * 60); frame++)
        {
            if (frame > 0) graph.Evaluate(1f / 60f);
            var samples = bones.Select(bone => Format(animator.transform.InverseTransformPoint(bone.position)));
            rows.WriteLine($"{clip.name}\t{frame}\t{Format(animator.transform.position)}\t{Format(sword.transform.TransformPoint(tip))}\t{string.Join("\t", samples)}");
        }
        graph.Destroy();
    }

    /// <summary>以固定小数格式记录坐标。</summary>
    private static string Format(Vector3 point) =>
        string.Format(CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4}", point.x, point.y, point.z);

    /// <summary>用选定的动画帧更新现有控制器，保留场景和控制器的引用。</summary>
    internal static void Apply(AnimatorController controller, AnimatorStateMachine graph,
        AnimatorStateMachine attacks, AnimatorState ground)
    {
        var first = EnemyAnimatorGraph.Move(graph, attacks, "GreatswordAttack");
        // 第一刀退出时先关窗。回到地面时再清理整个攻击请求。
        var enter = ground.behaviours.OfType<FSMOnEnter>().Single();
        enter.OnEnterMessages = new[] { "OnGroundEnter", "OnGreatswordGroundEnter" };
        EditorUtility.SetDirty(enter);
        if (!controller.parameters.Any(parameter => parameter.name == "ContinueGreatswordCombo"))
            controller.AddParameter("ContinueGreatswordCombo", AnimatorControllerParameterType.Bool);
        var second = EnemyAnimatorGraph.Move(graph, attacks, "GreatswordComboSecond") ??
            AttackState(attacks, "GreatswordComboSecond", "01_Combo_Attack_01/Combo_Attack_01_02", 17, 25, new Vector3(610, 45));
        var secondClip = (AnimationClip)second.motion;
        // 两段连斩在第二刀自己的剪辑内瞄准，避免沿用第一刀结束时的玩家站位。
        var secondEvents = AnimationUtility.GetAnimationEvents(secondClip)
            .Where(animationEvent => animationEvent.functionName != "AimGreatswordComboStrike")
            .Prepend(new AnimationEvent { time = 4f / 60f, functionName = "AimGreatswordComboStrike" }).ToArray();
        AnimationUtility.SetAnimationEvents(secondClip, secondEvents);
        EditorUtility.SetDirty(secondClip);
        var rush = EnemyAnimatorGraph.Move(graph, attacks, "GreatswordRush") ??
            AttackState(attacks, "GreatswordRush", "12_Run_Attack/Run_Attack_01", 25, 33, new Vector3(300, 170));
        foreach (var transition in first.transitions.Where(transition => transition.destinationState == second).ToArray())
            first.RemoveTransition(transition);
        var link = first.AddTransition(second);
        SetupTransition(link, 0.10f);
        link.hasExitTime = true;
        link.exitTime = 27 / (60f * ((AnimationClip)first.motion).length);
        link.offset = 0 / (60f * ((AnimationClip)second.motion).length);
        link.AddCondition(AnimatorConditionMode.If, 0f, "ContinueGreatswordCombo");

        EnemyAnimatorGraph.Choose(ground, attacks, first, "GreatswordUseMove", "GreatswordMoveSlot", 0, .035f);
        EnemyAnimatorGraph.Choose(ground, attacks, rush, "GreatswordUseMove", "GreatswordMoveSlot", -1, .035f);
        EnemyAnimatorGraph.Return(graph, attacks, first, ground, GreatswordB2Build.GroundReturnSeconds);
        EnemyAnimatorGraph.Return(graph, attacks, second, ground, GreatswordB2Build.GroundReturnSeconds);
        EnemyAnimatorGraph.Return(graph, attacks, rush, ground, GreatswordB2Build.GroundReturnSeconds);
    }

    /// <summary>建立带独立伤害窗口的一次性攻击状态。</summary>
    private static AnimatorState AttackState(AnimatorStateMachine graph, string stateName, string source, int open, int close, Vector3 position)
    {
        var original = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Source}/{source}.anim");
        var path = $"{Output}/{original.name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = Object.Instantiate(original);
            clip.name = original.name;
            AssetDatabase.CreateAsset(clip, path);
        }
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new[] {
            new AnimationEvent { time = open / 60f, functionName = "OpenGreatswordWindow" },
            new AnimationEvent { time = close / 60f, functionName = "WeaponDisable" }
        });
        var state = graph.states.Select(item => item.state).FirstOrDefault(item => item.name == stateName);
        if (state == null) state = graph.AddState(stateName, position);
        state.motion = clip;
        state.tag = "AttackTagR";
        return state;
    }

    /// <summary>配置可被受击和死亡中断的固定时长过渡。</summary>
    private static void SetupTransition(AnimatorStateTransition transition, float duration)
    {
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.orderedInterruption = true;
    }

}
