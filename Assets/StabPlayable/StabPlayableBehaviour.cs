using System;
using UnityEngine;
using UnityEngine.InputSystem.Interactions;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[Serializable]
// 想要执行下面的函数必须挂载 Clip
public class StabPlayableBehaviour : PlayableBehaviour
{
    public float Myfloat;
    public ActorManager actorManager;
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
