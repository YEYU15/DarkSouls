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
    /// <summary>宝箱奖励物品；运行时由片段的场景引用解析后传入，未配置时为null。</summary>
    public ItemData rewardItem;
    /// <summary>本次播放的奖励数量；CreatePlayable从Clip的Reward Count配置赋值，小于等于0时不发奖励。</summary>
    public int rewardCount;
    /// <summary>本次播放是否允许发放宝箱奖励；CreatePlayable从Clip的Is Reward Clip配置赋值。</summary>
    public bool isRewardClip;
    /// <summary>本次播放是否已发过奖；防止OnBehaviourPause重复调用导致重复入包。</summary>
    private bool _rewarded = false;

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
        // 开箱Timeline播放期间玩家无敌，不会被敌人打断；播放自然结束时OnBehaviourPause触发，据此发奖一次。
        // _rewarded防止OnBehaviourPause被重复调用时重复入包。
        if (isRewardClip && !_rewarded && rewardItem != null && rewardCount > 0
            && actorManager != null && actorManager.inventoryManager != null)
        {
            actorManager.inventoryManager.AddItem(rewardItem, rewardCount);
            _rewarded = true;
        }
    }

    public override void PrepareFrame(Playable playable, FrameData frameData)
    {

    }
}
