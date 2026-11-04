using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>绑定并播放角色交互Timeline；处决与背刺共用同一动画、伤害时点和双方锁定流程。</summary>
[RequireComponent(typeof(PlayableDirector))]
public class DirectorManager : ActorManagerInterface
{
    /// <summary>正面处决和背刺允许发起的最大水平距离。</summary>
    [Header("处决与背刺")]
    [Range(0.5f, 2f)]
    public float executionRange = 1.6f;
    /// <summary>双方对齐后保留的水平间距；正面处决站在敌人前面，背刺站在敌人后面。</summary>
    [Range(0.4f, 1.4f)]
    public float executionSpacing = 0.9f;
    /// <summary>敌人正面或背后允许交互的半角；玩家同时必须面向敌人。</summary>
    [Range(10f, 80f)]
    public float executionHalfAngle = 45f;
    /// <summary>处决开始后第几秒结算一次伤害，按现有刺入动画先设为1.2秒，可在Inspector微调。</summary>
    [Range(0.1f, 3.5f)]
    public float executionHitTime = 1.2f;
    /// <summary>处决和背刺相对右手武器普通命中伤害的倍率，包含角色基础攻击力。</summary>
    [Range(1f, 10f)]
    public float executionDamageMultiplier = 3f;
    /// <summary>本导演当前是否正在主持一段处决，控制伤害与停止回调只处理一次。</summary>
    private bool executionActive;
    /// <summary>本次处决是否已经结算伤害；每帧达到命中时点后也不会重复扣血。</summary>
    private bool executionDamageApplied;
    /// <summary>本次处决的攻击者；在结束或中断时解除其角色锁定。</summary>
    private ActorManager executionAttacker;
    /// <summary>本次处决的受击者；伤害从本导演统一结算，受击者自身的导演不需要播放。</summary>
    private ActorManager executionVictim;
    /// <summary>本次处决使用的右手武器，避免把空手或盾牌当作处决攻击。</summary>
    private WeaponController executionWeapon;
    /// <summary>处决前的Timeline结束模式；处决使用None触发停止回调，结束后恢复原配置。</summary>
    private DirectorWrapMode previousWrapMode;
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

    /// <summary>处决播放时按导演的时间结算一次伤害；参与者被隐藏或销毁时结束本次锁定。</summary>
    void Update()
    {
        if (!executionActive) return;
        if (executionAttacker == null || executionVictim == null ||
            !executionAttacker.gameObject.activeInHierarchy || !executionVictim.gameObject.activeInHierarchy)
        {
            playableDirector.Stop();
            return;
        }
        if (playableDirector.time >= executionHitTime) ApplyExecutionDamage();
    }

    /// <summary>交互选择和播放入口共用：正面只允许弹反者处决，后方允许背刺，同时检查存活、武器、距离、朝向和墙体。</summary>
    public bool CanExecute(ActorManager victim, out bool backstab)
    {
        // 先给 out 参数一个默认值：任何提前 return false 的路径下，调用方拿到的都是“不是背刺”。
        backstab = false;
        ActorController attacker = actorManager.actorController;

        // 身份与目标合法性：
        // - 只有 Player 能发起处决；
        // - victim 不能为空、不能是自己；
        // - victim 必须是敌人（EnemyController），且自身处于启用状态。
        // 这些是“谁能处决谁”的最外层约束。
        if (!actorManager.CompareTag("Player") || victim == null || victim == actorManager ||
            !(victim.actorController is EnemyController) || !victim.isActiveAndEnabled) return false;
        ActorController target = victim.actorController;

        // 运行状态校验，任何一条不满足都不允许进入处决。
        if (!attacker.isActiveAndEnabled || !target.isActiveAndEnabled || attacker.IsDead || target.IsDead ||
            actorManager.stateManager.HP <= 0 || victim.stateManager.HP <= 0 ||
            attacker.IsExecuting || target.IsExecuting || Time.timeScale <= 0 || !attacker.PI.inputEnabled ||
            attacker.animator.GetBool("Lock") || target.animator.GetBool("Lock") ||
            !attacker.CheckState("Ground") || attacker.animator.IsInTransition(0) ||
            !target.animator.GetBool("IsGround") || IsPlaying() || victim.directorManager.IsPlaying()) return false;

        // 武器校验：处决必须用右手武器，且该手当前允许攻击、武器攻击力 > 0。
        // 空手、武器被禁用、或武器没有伤害时不允许处决。
        WeaponController weapon = actorManager.weaponManager.weaponControllerRight;
        if (weapon == null || !attacker.CanAttackWithHand("R") || weapon.GetAtk() <= 0) return false;

        // 距离校验：
        // - 先看垂直高度差，超过 0.6 视为不在同一层，拒绝（防止上下楼/高低差误判）；
        // - 去掉 y 后取水平偏移 offset；
        // - 水平距离过近（sqrMagnitude < 0.01，约 0.1m）或超过 executionRange 都拒绝。
        Vector3 offset = attacker.transform.position - target.transform.position;
        if (Mathf.Abs(offset.y) > 0.6f) return false;
        offset.y = 0;
        if (offset.sqrMagnitude < 0.01f || offset.sqrMagnitude > executionRange * executionRange) return false;

        // 取双方水平朝向，后面的角度判断都在水平面上做，避免模型俯仰影响结果。
        Vector3 targetForward = Vector3.ProjectOnPlane(target.PlayerModel.transform.forward, Vector3.up);
        Vector3 attackerForward = Vector3.ProjectOnPlane(attacker.PlayerModel.transform.forward, Vector3.up);

        // 攻击者必须大致“面向目标”：
        // offset 是“目标指向攻击者”的方向，-offset 是“攻击者指向目标”的方向；
        // 攻击者朝向与 -offset 的夹角必须在 executionHalfAngle 内，否则视为没对准，拒绝。
        if (Vector3.Angle(attackerForward, -offset) > executionHalfAngle) return false;

        // 背刺判定：攻击者站在目标背后。
        // -targetForward 是目标背后方向，offset 是目标指向攻击者的方向；
        // 两者夹角够小，说明攻击者确实在目标后方。
        backstab = Vector3.Angle(-targetForward, offset) <= executionHalfAngle;

        // 正面处决（弹反处决）判定：
        // 攻击者在目标正面（targetForward 与 offset 夹角小），
        // 并且目标允许被当前攻击者弹反处决（CanBeRipostedBy，通常依赖目标处于被弹反/硬直状态）。
        bool riposte = Vector3.Angle(targetForward, offset) <= executionHalfAngle && victim.CanBeRipostedBy(actorManager);

        // 最终必须满足“背刺 或 正面弹反处决”之一，
        // 并且从攻击者到目标之间有一条通畅的攻击路径（HasClearAttackPath，防止隔墙/隔障碍处决）。
        return (backstab || riposte) && actorManager.battleManager.HasClearAttackPath(victim.transform);
    }

    /// <summary>通过同一入口的条件后，对齐双方并锁定位置；复用StabFront动画，背刺只改变攻击者在敌人后方的站位和朝向。</summary>
    private bool BeginExecution(ActorManager attacker, ActorManager victim)
    {
        // 入口校验：调用者必须是本组件所属角色（防止拿别人的引用误触发），
        // 且目标满足处决条件。CanExecute 顺带用 out 带出本次是否背刺，
        // 后面算站位和攻击者朝向都要用它。
        // 任一条件不满足直接返回，不留下任何半初始化状态。
        if (attacker != actorManager || !CanExecute(victim, out bool backstab)) return false;

        // 取受害者朝向并投影到水平面：即使模型有俯仰/倾斜，这里也得到干净的水平方向，
        // 保证后面 LookRotation 得到的角色是竖直站立的，不会歪着。
        Vector3 forward = Vector3.ProjectOnPlane(victim.actorController.PlayerModel.transform.forward, Vector3.up).normalized;

        // 以受害者位置为基准，沿其正前方偏移 executionSpacing 作为攻击者站位：
        // - 正面处决：站到受害者前方（+forward）
        // - 背刺：站到受害者后方（-forward）
        // 注意：背刺只改站位和朝向，动画仍复用 StabFront，没有第二套背刺动画。
        Vector3 position = victim.transform.position + forward * (backstab ? -executionSpacing : executionSpacing);

        // 对齐路径也要通畅，不能因为自动调整站位而把玩家挪到墙的另一侧。
        // 从攻击者当前位置到目标站位做线检测，只挡 Ground/Obstacle 两层，忽略触发器；
        // 两端都抬高到身体高度附近，避免贴地检测误判。
        // 若被挡，说明这次“自动吸附站位”会穿墙，直接放弃本次处决。
        if (Physics.Linecast(attacker.transform.position + Vector3.up, position + Vector3.up,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore)) return false;

        // 记录本次处决的运行时状态，供后续跨帧/时间轴事件使用：
        executionAttacker = attacker;
        executionVictim = victim;
        // 记录处决使用的是右手武器，动画事件里按它结算伤害/特效。
        executionWeapon = attacker.weaponManager.weaponControllerRight;
        // 幂等闸门：标记本帧尚未结算伤害，动画事件里检查它，确保一次处决只打一次伤害。
        executionDamageApplied = false;
        // 标记处决进行中，供输入/AI/移动等系统判断“当前处于处决状态”。
        executionActive = true;

        // 时间轴配置：先保存原来的外推模式，结束时要还原，避免污染共享的 Director。
        previousWrapMode = playableDirector.extrapolationMode;
        // 设为 None：处决动画播完停在最后一帧，不循环、不外推，保证只执行一次。
        playableDirector.extrapolationMode = DirectorWrapMode.None;
        // 时间轴停止时回调 EndExecution 做收尾（还原状态、解绑事件、清字段等）。
        playableDirector.stopped += EndExecution;

        // 把双方摆到位并锁定：
        // - 受害者：位置不变，保持自己的正面朝向 forward。
        // - 攻击者：正面处决时朝向 -forward（面向受害者）；
        //           背刺时朝向 +forward（与受害者同向，从背后捅）。
        // BeginExecution 会让角色进入处决锁定状态（移动/转向/常规输入被接管）。
        victim.actorController.BeginExecution(victim.transform.position, Quaternion.LookRotation(forward));
        attacker.actorController.BeginExecution(position, Quaternion.LookRotation(backstab ? forward : -forward));
        return true;
    }

    /// <summary>达到刺入时点时复用HitOrDie扣血和喷血，不播放普通受击，致死目标等整段处决结束才死亡。</summary>
    private void ApplyExecutionDamage()
    {
        if (executionDamageApplied || executionVictim == null || executionAttacker == null) return;
        executionDamageApplied = true;
        executionVictim.HitOrDie(executionWeapon, false, executionVictim.transform.position + Vector3.up,
            executionAttacker.actorController.PlayerModel.transform.forward, executionDamageMultiplier, true);
    }

    /// <summary>导演自然结束或被停止时解除双方锁定；已致死目标在解除Timeline绑定后进入原死亡、消融流程。</summary>
    private void EndExecution(PlayableDirector director)
    {
        if (!executionActive) return;
        if (director.time >= executionHitTime) ApplyExecutionDamage();
        executionActive = false;
        director.stopped -= EndExecution;
        director.extrapolationMode = previousWrapMode;
        if (executionAttacker != null) executionAttacker.actorController.EndExecution();
        if (executionVictim != null)
        {
            executionVictim.actorController.EndExecution();
            if (executionVictim.stateManager.HP <= 0 && !executionVictim.actorController.IsDead) executionVictim.Die();
        }
        executionAttacker = executionVictim = null;
        executionWeapon = null;
    }

    /// <summary>角色或导演组件停用时停止处决并解除双方锁定，不把未到时点的动作记为命中。</summary>
    private void OnDisable()
    {
        if (!executionActive) return;
        playableDirector.Stop();
        EndExecution(playableDirector);
    }

    public bool IsPlaying()
    {
        if (playableDirector.state == PlayState.Playing)
        {
            return true;
        }
        return false;
    }

    /// <summary>播放角色版本的交互Timeline；处决必须先通过BeginExecution，开箱和拉杆的原有绑定保持不变。</summary>
    public void PlayTimeline(string timelineName, ActorManager attacker, ActorManager victim)
    {


        if (timelineName == "StabTimeline")
        {
            if (!BeginExecution(attacker, victim)) return;
            // 实例化 Timeline 资产。
            // 这样做可以让每个 DirectorManager 拥有独立的 Timeline 副本，
            // 避免多个角色共用同一个 PlayableAsset 导致绑定互相覆盖。
            playableDirector.playableAsset = Instantiate(StabFront);
            // 上一次交互可能以Hold停在末尾；本次处决必须从零开始计算动画与命中时间。
            playableDirector.time = 0;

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
                        // 当前拉杆的Player Script结束后记录存档；只修改本次Timeline副本。
                        stabPlayableBehaviour.activatedLever = victim.GetComponentInChildren<EventCasterManager>();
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
