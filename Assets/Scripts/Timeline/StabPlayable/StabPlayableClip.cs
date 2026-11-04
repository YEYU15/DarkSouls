using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[Serializable]
public class StabPlayableClip : PlayableAsset, ITimelineClipAsset
{
    /// <summary>片段的行为模板；CreatePlayable克隆它得到独立的运行时行为。Myfloat从模板复制，角色与交互物体引用随后由ExposedReference.Resolve解析并覆盖。</summary>
    public StabPlayableBehaviour template = new StabPlayableBehaviour();

    /// <summary>ExposedReference 用于引用场景对象，必须通过 PlayableDirector.SetReferenceValue 设置 exposedName 的值。 如果没有设置过，Resolve 会返回 null。</summary>
    public ExposedReference<ActorManager> actorManager;

    /// <summary>交互物体版本</summary>
    public ExposedReference<InteractiveObjectController> interactiveObjectController;

    /// <summary>宝箱奖励物品；只在OpenBox的Player Script末尾Clip上配置，处决和拉杆Clip不配置。</summary>
    public ExposedReference<ItemData> rewardItem;
    /// <summary>宝箱奖励物品数量，默认1；未配置或小于等于0时不发奖。</summary>
    public int rewardCount = 1;
    /// <summary>标记此Clip为宝箱奖励末尾Clip；只有勾选的Clip才在自然完成时发奖一次。</summary>
    public bool isRewardClip = false;

    /// <summary>片段声明支持Timeline混合，不保存角色状态。</summary>
    public ClipCaps clipCaps
    {
        get { return ClipCaps.Blending; }
    }

    // 当 Timeline 播放、时间轴扫过这个 Clip 时，Unity 内部会：
    // 找到 Timeline 上的 StabPlayableClip。
    // 调用它的 CreatePlayable(graph, owner)：
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        // 以 template 为初始值，克隆出运行时独立的 Behaviour 实例。
        var playable = ScriptPlayable<StabPlayableBehaviour>.Create(graph, template);
        StabPlayableBehaviour clone = playable.GetBehaviour();

        // 这行会用 Clip 上 ExposedReference<GameObject> MyCamera 解析出的值，
        // 覆盖 Behaviour 的 MyCamera。由于没有给 ExposedReference 设置过值，
        // Resolve 返回 null，所以 clone.MyCamera 最终被覆盖成 null。
        // 这就是为什么给 template.MyCamera 赋值不生效，而 Myfloat 能生效。
        clone.actorManager = actorManager.Resolve(graph.GetResolver());
        clone.interactiveObjectController = interactiveObjectController.Resolve(graph.GetResolver());
        // DirectorManager先绑定奖励物品，这里解析引用并交给本次播放的行为。
        clone.rewardItem = rewardItem.Resolve(graph.GetResolver());
        // 宝箱引用只用于本次播放，不参与模板序列化，因此显式传给运行时行为。
        clone.rewardChest = template.rewardChest;
        // 拉杆事件也只属于本次播放，显式传给行为，不保存到Timeline资产。
        clone.activatedLever = template.activatedLever;
        // 数量和奖励开关配置在Clip上，不在template里；这里必须分别赋值，否则运行时仍为0和false。
        clone.rewardCount = rewardCount;
        clone.isRewardClip = isRewardClip;

        return playable;
    }
}
