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
    /// <summary>本次开箱的OpenBox事件；DirectorManager写入运行时模板，CreatePlayable传给行为，奖励成功入库后用它记录宝箱编号，不写回Timeline资产。</summary>
    [NonSerialized]
    public EventCasterManager rewardChest;
    /// <summary>本次拉动的LeverUp事件；DirectorManager只写入拉杆Player Script的运行时模板，片段完成后交给存档协调组件记录。</summary>
    [NonSerialized]
    public EventCasterManager activatedLever;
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
        // 拉杆Player Script到末尾后才记录；提前停止或创建时的暂停不算完成。
        // Timeline按时间刻度计算末尾，比较时允许百万分之一秒的舍入差异。
        if (activatedLever != null && playable.GetTime() >= playable.GetDuration() - 0.000001)
            SaveGameManager.Instance.RecordActivatedLever(activatedLever);
        // 开箱Timeline播放期间玩家无敌，不会被敌人打断；播放自然结束时OnBehaviourPause触发，据此发奖一次。
        // _rewarded防止OnBehaviourPause被重复调用时重复入包。
        if (isRewardClip && !_rewarded && rewardItem != null && rewardCount > 0
            && actorManager != null && actorManager.inventoryManager != null)
        {
            int added = actorManager.inventoryManager.AddItem(rewardItem, rewardCount);
            _rewarded = true;
            // 奖励确实加入库存后才记录宝箱，避免存档只保存打开状态却没有奖励。
            if (added > 0) actorManager.inventoryManager.ChestSave.RecordOpened(rewardChest);
        }
    }

    public override void PrepareFrame(Playable playable, FrameData frameData)
    {

    }
}
