using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>组装两套验收 Animator 共用的选招入口和子状态机出口。</summary>
internal static class EnemyAnimatorGraph
{
    internal static AnimatorStateMachine Group(AnimatorStateMachine root, string name, float x, float y)
    {
        var existing = root.stateMachines.FirstOrDefault(child => child.stateMachine.name == name).stateMachine;
        if (existing != null) return existing;
        var group = root.AddStateMachine(name, new Vector3(x, y));
        group.entryPosition = new Vector3(25, 80);
        group.exitPosition = new Vector3(950, 80);
        group.parentStateMachinePosition = new Vector3(25, 0);
        return group;
    }

    internal static void LayoutRoot(AnimatorStateMachine root, params (string name, float x, float y)[] nodes)
    {
        var states = root.states;
        for (int index = 0; index < states.Length; index++)
        {
            var node = nodes.Single(node => node.name == states[index].state.name);
            states[index].position = new Vector3(node.x, node.y);
        }
        root.states = states;
        root.entryPosition = new Vector3(40, 105);
        root.anyStatePosition = new Vector3(40, 235);
        root.exitPosition = new Vector3(750, 310);
        EditorUtility.SetDirty(root);
    }

    internal static AnimatorState Find(AnimatorStateMachine owner, string name) =>
        owner.states.FirstOrDefault(child => child.state.name == name).state;

    // 将旧版状态移入子图，继续使用原状态、剪辑、事件和连线对象。
    internal static AnimatorState Move(AnimatorStateMachine root, AnimatorStateMachine group, string name)
    {
        var state = Find(group, name);
        if (state != null) return state;
        var old = root.states.FirstOrDefault(child => child.state.name == name);
        if (old.state == null) return null;
        int index = group.states.Length;
        old.position = new Vector3(300 + index / 9 * 310, 45 + index % 9 * 62);
        group.states = group.states.Append(old).ToArray();
        root.states = root.states.Where(child => child.state != old.state).ToArray();
        EditorUtility.SetDirty(root);
        EditorUtility.SetDirty(group);
        return old.state;
    }

    // 同一类招式共用外部触发器。子图 Entry 只读取本次请求的编号。
    internal static void Choose(AnimatorState source, AnimatorStateMachine group, AnimatorState target,
        string trigger, string parameter, int slot, float duration)
    {
        foreach (var old in source.transitions.Where(edge => edge.destinationState == target).ToArray())
            source.RemoveTransition(old);

        if (!source.transitions.Any(edge => edge.destinationStateMachine == group))
        {
            var edge = source.AddTransition(group);
            edge.hasExitTime = false;
            edge.hasFixedDuration = true;
            edge.duration = duration;
            edge.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
            edge.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        if (group.entryTransitions.Any(edge => edge.destinationState == target)) return;
        if (group.defaultState == null) group.defaultState = target;
        var entry = group.AddEntryTransition(target);
        entry.AddCondition(AnimatorConditionMode.Equals, slot, parameter);
    }

    internal static void Return(AnimatorStateMachine root, AnimatorStateMachine group,
        AnimatorState state, AnimatorState ground, float duration)
    {
        if (!root.GetStateMachineTransitions(group).Any(edge => edge.destinationState == ground))
            root.AddStateMachineTransition(group, ground);

        if (state.transitions.Any(edge => edge.isExit)) return;
        var transition = state.transitions.FirstOrDefault(edge => edge.destinationState == ground);
        if (transition != null)
        {
            transition.destinationState = null;
            transition.isExit = true;
            EditorUtility.SetDirty(transition);
            return;
        }
        transition = state.AddExitTransition();
        transition.hasExitTime = true;
        transition.exitTime = .98f;
        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
    }

    internal static void Interrupt(AnimatorStateMachine root, AnimatorStateMachine group,
        AnimatorState first, string trigger)
    {
        group.defaultState = first;
        if (root.anyStateTransitions.Any(edge => edge.destinationStateMachine == group)) return;
        var edge = root.anyStateTransitions.SingleOrDefault(item => item.destinationState == first)
            ?? root.AddAnyStateTransition(group);
        edge.destinationState = null;
        edge.destinationStateMachine = group;
        edge.hasExitTime = false;
        edge.hasFixedDuration = true;
        edge.duration = .07f;
        edge.canTransitionToSelf = false;
        edge.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        if (edge.conditions.Length == 0) edge.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        EditorUtility.SetDirty(edge);
    }

    public static void Apply()
    {
        GreatswordPackSetup.ConfigureAnimator(false);
        GolemB3Setup.ConfigureAnimator(out _, false);
        AssetDatabase.SaveAssets();
    }

    internal static void RemoveParameter(AnimatorController controller, string name)
    {
        int index = System.Array.FindIndex(controller.parameters, parameter => parameter.name == name);
        if (index >= 0) controller.RemoveParameter(index);
    }
}
