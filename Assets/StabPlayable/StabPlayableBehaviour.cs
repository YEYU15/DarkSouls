using System;
using UnityEngine;
using UnityEngine.InputSystem.Interactions;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[Serializable]
// 想要执行下面的函数必须挂载 Clip
public class StabPlayableBehaviour : PlayableBehaviour
{
    /// <summary>片段模板中的浮点示例值；混合器读取并加权累加，目前不应用到角色。</summary>
    public float Myfloat;
    /// <summary>片段控制的角色管理器；运行时由片段的场景引用解析后传入。</summary>
    public ActorManager actorManager;
    /// <summary>片段控制的交互物体；运行时由片段的场景引用解析后传入。</summary>
    public InteractiveObjectController interactiveObjectController;

    public override void OnPlayableCreate(Playable playable)
    {

    }

    public override void OnGraphStart(Playable playable)
    {

    }

    public override void OnGraphStop(Playable playable)
    {

    }

    public override void OnBehaviourPlay(Playable playable, FrameData frameData)
    {
        // 锁人物移动在 FSM 里面执行
        actorManager?.LockUnLockActorController(true);
        interactiveObjectController?.LockUnLockActorController(true);
    }

    public override void OnBehaviourPause(Playable playable, FrameData frameData)
    {
        actorManager?.LockUnLockActorController(false);
        interactiveObjectController?.LockUnLockActorController(false);
    }

    public override void PrepareFrame(Playable playable, FrameData frameData)
    {

    }
}
