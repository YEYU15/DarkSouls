using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

[RequireComponent(typeof(PlayableDirector))]
public class DirectorManager : ActorManagerInterface
{
    /// <summary>播放 Timeline 的 PlayableDirector 组件（会在 Start 里自动获取）</summary>
    public PlayableDirector playableDirector;

    /// <summary>处决用的 Timeline 资产模板（正面处决） 注意：运行时会被 Instantiate 成独立副本，避免多个对象共享同一份数据</summary>
    [Header("Timeline Assets")]
    public TimelineAsset StabFront;
    /// <summary>开箱用的Timeline资产模板，播放时创建独立副本。</summary>
    public TimelineAsset OpenBox;
    /// <summary>拉杆用的Timeline资产模板，播放时创建独立副本。</summary>
    public TimelineAsset LeverUp;

    /// <summary>导演管理器预留的攻击方引用；当前PlayTimeline使用方法参数传入的角色。</summary>
    [Header("Assets Settings")]
    public ActorManager Attacker;
    /// <summary>导演管理器预留的受击方引用；当前PlayTimeline使用方法参数传入的角色。</summary>
    public ActorManager Victim;

    void Start()
    {
        playableDirector = GetComponent<PlayableDirector>();

        // 关闭自动播放，改由玩家按键触发
        playableDirector.playOnAwake = false;
    }

    void Update()
    {

    }

    public bool IsPlaying()
    {
        if (playableDirector.state == PlayState.Playing)
        {
            return true;
        }
        return false;
    }

    public void PlayTimeline(string timelineName, ActorManager attacker, ActorManager victim)
    {


        if (timelineName == "StabTimeline")
        {
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个角色共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(StabFront);

            TimelineAsset timelineAsset = (TimelineAsset)playableDirector.playableAsset;

            // 遍历 Timeline 中所有输出轨道（outputs），
            // 根据 streamName 找到对应的轨道，再把具体对象绑定上去。
            foreach (var track in timelineAsset.GetOutputTracks())
            {
                if (track.name == "Attacker Script")
                {
                    // 攻击者的行为脚本轨道，绑定攻击方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, attacker);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 之前的:stabPlayableClip.actorManager.exposedName = new PropertyName($"StabCam_{GetEntityId().GetHashCode()}");
                        // GetEntityId() 返回的是 DirectorManager 这个对象的 EntityId，同一个 DirectorManager 里所有 clip 算出来的 hash 都一样, 会导致敌人提前解锁
                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, attacker);
                    }
                }
                else if (track.name == "Victim Script")
                {
                    // 受击者的行为脚本轨道，绑定受害方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, victim);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, victim);
                    }
                }
                else if (track.name == "Attacker Animation")
                {
                    // 攻击者的动画轨道，需要绑定到 Animator 上
                    playableDirector.SetGenericBinding(track, attacker.actorController.animator);
                }
                else if (track.name == "Victim Animation")
                {
                    // 受击者的动画轨道，同样绑定到 Animator
                    playableDirector.SetGenericBinding(track, victim.actorController.animator);
                }
            }

            // Evaluate() = “现在立刻按当前时间把 Timeline 算一次”。
            // 在你这里，它被用来提前触发 CreatePlayable，好让每个 Clip 把自己的唯一 exposedName 先定下来，避免 SetReferenceValue 时 key 撞车。
            playableDirector.Evaluate();

            playableDirector.Play();
        }
        else if (timelineName == "OpenBox")
        {
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个角色共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(OpenBox);

            TimelineAsset timelineAsset = (TimelineAsset)playableDirector.playableAsset;

            // 遍历 Timeline 中所有输出轨道（outputs），
            // 根据 streamName 找到对应的轨道，再把具体对象绑定上去。
            foreach (var track in timelineAsset.GetOutputTracks())
            {
                if (track.name == "Player Script")
                {
                    // 攻击者的行为脚本轨道，绑定攻击方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, attacker);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 之前的:stabPlayableClip.actorManager.exposedName = new PropertyName($"StabCam_{GetEntityId().GetHashCode()}");
                        // GetEntityId() 返回的是 DirectorManager 这个对象的 EntityId，同一个 DirectorManager 里所有 clip 算出来的 hash 都一样, 会导致敌人提前解锁
                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, attacker);
                    }
                }
                else if (track.name == "Box Script")
                {
                    // 受击者的行为脚本轨道，绑定受害方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, victim);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, victim);
                    }
                }
                else if (track.name == "Player Animation")
                {
                    // 攻击者的动画轨道，需要绑定到 Animator 上
                    playableDirector.SetGenericBinding(track, attacker.actorController.animator);
                }
                else if (track.name == "Box Animation")
                {
                    // 受击者的动画轨道，同样绑定到 Animator
                    playableDirector.SetGenericBinding(track, victim.actorController.animator);
                }
            }

            // Evaluate() = “现在立刻按当前时间把 Timeline 算一次”。
            // 在你这里，它被用来提前触发 CreatePlayable，好让每个 Clip 把自己的唯一 exposedName 先定下来，避免 SetReferenceValue 时 key 撞车。
            playableDirector.Evaluate();

            playableDirector.Play();
        }
        else if (timelineName == "LeverUp")
        {
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个角色共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(LeverUp);

            TimelineAsset timelineAsset = (TimelineAsset)playableDirector.playableAsset;

            // 遍历 Timeline 中所有输出轨道（outputs），
            // 根据 streamName 找到对应的轨道，再把具体对象绑定上去。
            foreach (var track in timelineAsset.GetOutputTracks())
            {
                if (track.name == "Player Script")
                {
                    // 攻击者的行为脚本轨道，绑定攻击方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, attacker);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 之前的:stabPlayableClip.actorManager.exposedName = new PropertyName($"StabCam_{GetEntityId().GetHashCode()}");
                        // GetEntityId() 返回的是 DirectorManager 这个对象的 EntityId，同一个 DirectorManager 里所有 clip 算出来的 hash 都一样, 会导致敌人提前解锁
                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, attacker);
                    }
                }
                else if (track.name == "Lever Script")
                {
                    // 受击者的行为脚本轨道，绑定受害方 ActorManager 本身
                    playableDirector.SetGenericBinding(track, victim);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, victim);
                    }
                }
                else if (track.name == "Player Animation")
                {
                    // 攻击者的动画轨道，需要绑定到 Animator 上
                    playableDirector.SetGenericBinding(track, attacker.actorController.animator);
                }
                else if (track.name == "Lever Animation")
                {
                    // 受击者的动画轨道，同样绑定到 Animator
                    playableDirector.SetGenericBinding(track, victim.actorController.animator);
                }
            }

            // Evaluate() = “现在立刻按当前时间把 Timeline 算一次”。
            // 在你这里，它被用来提前触发 CreatePlayable，好让每个 Clip 把自己的唯一 exposedName 先定下来，避免 SetReferenceValue 时 key 撞车。
            playableDirector.Evaluate();

            playableDirector.Play();
        }
    }

    /// <summary>
    /// 播放交互物体相关的 Timeline（开箱、拉杆等）
    /// </summary>
    public void PlayTimeline(string timelineName, ActorManager attacker, InteractiveObjectController victim)
    {
        if (timelineName == "OpenBox")
        {
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个对象共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(OpenBox);

            TimelineAsset timelineAsset = (TimelineAsset)playableDirector.playableAsset;

            // 遍历 Timeline 中所有输出轨道（outputs），
            // 根据 streamName 找到对应的轨道，再把具体对象绑定上去。
            foreach (var track in timelineAsset.GetOutputTracks())
            {
                if (track.name == "Player Script")
                {
                    // 玩家的行为脚本轨道，绑定玩家 ActorManager 本身
                    playableDirector.SetGenericBinding(track, attacker);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, attacker);

                        // 奖励Clip：把模板上配置的奖励物品绑定到运行时引用，CreatePlayable解析后传给Behaviour发奖。
                        // 先取模板上配置的物品值，再生成唯一exposedName并设置ReferenceValue；只给勾选了isRewardClip的Clip绑定。
                        if (stabPlayableClip.isRewardClip)
                        {
                            // 奖励回调需要知道这次打开的是哪个宝箱；只写本次实例化的Timeline模板，不修改原资产。
                            stabPlayableBehaviour.rewardChest = victim.GetComponentInChildren<EventCasterManager>();
                            // defaultValue在序列化上是Object，运行时按ItemData强转；未配置时为null，发奖条件会拦截。
                            ItemData rewardItemValue = stabPlayableClip.rewardItem.defaultValue as ItemData;
                            stabPlayableClip.rewardItem.exposedName = new PropertyName($"RewardItem_{GUID.Generate()}");
                            playableDirector.SetReferenceValue(stabPlayableClip.rewardItem.exposedName, rewardItemValue);
                        }
                    }
                }
                else if (track.name == "Box Script")
                {
                    // 宝箱的行为脚本轨道，绑定 InteractiveObjectController
                    playableDirector.SetGenericBinding(track, victim);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");
                        stabPlayableClip.interactiveObjectController.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, null);
                        playableDirector.SetReferenceValue(stabPlayableClip.interactiveObjectController.exposedName, victim);
                    }
                }
                else if (track.name == "Player Animation")
                {
                    // 玩家的动画轨道，需要绑定到 Animator 上
                    playableDirector.SetGenericBinding(track, attacker.actorController.animator);
                }
                else if (track.name == "Box Animation")
                {
                    // 宝箱的动画轨道，绑定到 InteractiveObjectController 的 animator
                    playableDirector.SetGenericBinding(track, victim.animator);
                }
            }

            // Evaluate() = “现在立刻按当前时间把 Timeline 算一次”。
            // 在你这里，它被用来提前触发 CreatePlayable，好让每个 Clip 把自己的唯一 exposedName 先定下来，避免 SetReferenceValue 时 key 撞车。
            playableDirector.Evaluate();

            playableDirector.Play();
        }
        else if (timelineName == "LeverUp")
        {
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个对象共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(LeverUp);

            TimelineAsset timelineAsset = (TimelineAsset)playableDirector.playableAsset;

            // 遍历 Timeline 中所有输出轨道（outputs），
            // 根据 streamName 找到对应的轨道，再把具体对象绑定上去。
            foreach (var track in timelineAsset.GetOutputTracks())
            {
                if (track.name == "Player Script")
                {
                    // 玩家的行为脚本轨道，绑定玩家 ActorManager 本身
                    playableDirector.SetGenericBinding(track, attacker);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, attacker);
                    }
                }
                else if (track.name == "Lever Script")
                {
                    // 拉杆的行为脚本轨道，绑定 InteractiveObjectController
                    playableDirector.SetGenericBinding(track, victim);
                    foreach (var clip in track.GetClips())
                    {
                        StabPlayableClip stabPlayableClip = (StabPlayableClip)clip.asset;
                        StabPlayableBehaviour stabPlayableBehaviour = stabPlayableClip.template;

                        // 使用 GUID.Generate() 确保每次运行都是唯一的
                        stabPlayableClip.actorManager.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");
                        stabPlayableClip.interactiveObjectController.exposedName = new PropertyName($"StabActor_{GUID.Generate()}");

                        playableDirector.SetReferenceValue(stabPlayableClip.actorManager.exposedName, null);
                        playableDirector.SetReferenceValue(stabPlayableClip.interactiveObjectController.exposedName, victim);
                    }
                }
                else if (track.name == "Player Animation")
                {
                    // 玩家的动画轨道，需要绑定到 Animator 上
                    playableDirector.SetGenericBinding(track, attacker.actorController.animator);
                }
                else if (track.name == "Lever Animation")
                {
                    // 拉杆的动画轨道，绑定到 InteractiveObjectController 的 animator
                    playableDirector.SetGenericBinding(track, victim.animator);
                }
            }

            // Evaluate() = “现在立刻按当前时间把 Timeline 算一次”。
            // 在你这里，它被用来提前触发 CreatePlayable，好让每个 Clip 把自己的唯一 exposedName 先定下来，避免 SetReferenceValue 时 key 撞车。
            playableDirector.Evaluate();

            playableDirector.Play();
        }
    }
}
