using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[Serializable]
public class StabPlayableClip : PlayableAsset, ITimelineClipAsset
{
    // 改这里改的是 template，不是运行时 Behaviour。
    // CreatePlayable 会克隆 template，运行时用的是 clone，两者是两个对象。
    // Myfloat 这类普通字段会从 template 拷贝到 clone，所以能生效；
    // 但 MyCamera 会在 CreatePlayable 里被 ExposedReference.Resolve() 覆盖，所以改这里没用。
    public StabPlayableBehaviour template = new StabPlayableBehaviour();

    // ExposedReference 用于引用场景对象，必须通过 PlayableDirector.SetReferenceValue 设置 exposedName 的值。
    // 如果没有设置过，Resolve 会返回 null。
    public ExposedReference<ActorManager> actorManager;

    // 交互物体版本
    public ExposedReference<InteractiveObjectController> interactiveObjectController;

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

        return playable;
    }
}
