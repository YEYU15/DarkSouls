using UnityEngine;

/// <summary>大剑兵待机、强化和普通受击时把剑托在右肩后方，移动和出招时使用战斗握姿。</summary>
public sealed class GreatswordShoulderCarry : MonoBehaviour
{
    /// <summary>待机姿势相对于战斗握姿的旋转，以握柄为轴，保留右手挂点。</summary>
    [SerializeField] private Quaternion shoulderRotation = Quaternion.identity;
    /// <summary>待机时把原挂点修正到手指之间的局部偏移，出招时恢复为零。</summary>
    [SerializeField] private Vector3 shoulderGripOffset;
    /// <summary>右手战斗握姿下剑网格相对于握柄的偏移，单独保存以免读到编辑器展示姿势。</summary>
    [SerializeField] private Vector3 gripOffset;
    /// <summary>原战斗握姿的局部旋转，移动和攻击时恢复此旋转。</summary>
    [SerializeField] private Quaternion gripRotation = Quaternion.identity;
    /// <summary>是否已记录原战斗握姿，重复应用工具时不把肩后姿势当成原姿势。</summary>
    [SerializeField] private bool hasGripPose;
    /// <summary>提供 Animator 姿势与当前地面行动许可的大剑兵。</summary>
    private GreatswordEnemyController enemy;
    /// <summary>剑攻击盒，开启时渲染剑必须立即与伤害范围对齐。</summary>
    private BoxCollider blade;
    /// <summary>此角色已校准的攻击与待机剪辑。使用角色自己的覆盖器，避免两个大剑兵相互切换第一刀。</summary>
    [SerializeField] private AnimatorOverrideController combatAnimations;
    /// <summary>两段连斩的第一刀，不带单刀独有的靠肩收势。</summary>
    [SerializeField] private AnimationClip comboOpening;
    /// <summary>本角色的握姿求解，复用手动验收时的手腕修正。</summary>
    private GreatswordGripPose combatPose;
    /// <summary>存活起身后，将处决末帧的身体和剑柄接回地面动作。</summary>
    private GreatswordGetUpBlend getUpBlend;
    /// <summary>运行时只给本角色切换单刀或连斩第一刀。</summary>
    private AnimatorOverrideController activeClips;
    /// <summary>单刀完整收势剪辑，连斩之后再次出单刀时恢复。</summary>
    private AnimationClip singleAttack;
    /// <summary>离开肩后握姿的最长时间，单位为游戏秒。伤害窗口先开启时提前结束。</summary>
    private const float DrawDuration = .19f;
    /// <summary>记录本招拔剑的时长，开窗早的刺击和旋风起手需要提早结束。</summary>
    private float drawDuration;
    /// <summary>四连斩四的第一刀在拔剑未结束时就接触目标，开窗后仍保留当时可见的拔剑曲线。</summary>
    private bool maintainDrawThroughOpen;
    /// <summary>上一帧剑刃相对模型的朝向，角色转身时随模型一起转。</summary>
    private Quaternion visibleBladeRotation;
    /// <summary>上一帧动画和握姿修正共同给出的手腕局部旋转。</summary>
    private Quaternion visibleWristRotation;
    /// <summary>上一帧剑柄握点在手掌坐标中的位置。</summary>
    private Vector3 visibleGrip;
    /// <summary>拔剑过渡的起始动画时间，无过渡时为负无穷。</summary>
    private float drawStart = float.NegativeInfinity;
    /// <summary>上一幅拔剑姿势的动画时间，物理帧未推进时沿用同一结果。</summary>
    private float drawSample;
    /// <summary>本帧是否在动画握姿之上施加了拔剑过渡。</summary>
    private bool drawApplied;
    /// <summary>拔剑修正前的手腕局部旋转，供下次动画求值前恢复。</summary>
    private Quaternion drawnWrist;
    /// <summary>拔剑修正前的刀身局部位置和旋转。</summary>
    private Pose drawnMesh;
    /// <summary>与 Animator 更新阶段一致的游戏时间。</summary>
    private float AnimationTime => enemy.animator.updateMode == AnimatorUpdateMode.Fixed ? Time.fixedTime : Time.time;
    /// <summary>当前肩后握姿的权重，零表示战斗握姿。</summary>
    private float shoulderWeight;
    /// <summary>肩后握姿只修正人形骨架的右手腕。</summary>
    private Transform wrist;
    /// <summary>与中指末节一起估算剑柄在手掌内应经过的位置。</summary>
    private Transform middleFinger;
    /// <summary>本帧动画给出的手腕局部旋转，在下次动画求值前恢复。</summary>
    private Quaternion animatedWristRotation;
    /// <summary>标记是否需要还原上一帧的握柄修正，避免在同一个动画姿势上叠加。</summary>
    private bool wristAligned;
    /// <summary>右肩至手腕的四个关节。受击时只校正持剑臂，躯干仍播放原有后仰动作。</summary>
    private Transform[] swordArm;
    /// <summary>最近一次稳定扛剑时，动画给出的右臂局部姿势。</summary>
    private readonly Quaternion[] restArm = new Quaternion[4];
    /// <summary>本帧校正前的受击姿势，在下次动画求值前还原。</summary>
    private readonly Quaternion[] animatedArm = new Quaternion[4];
    /// <summary>已经从正常待机采到肩后握姿。</summary>
    private bool hasRestArm;
    /// <summary>当前帧对右臂应用了受击校正。</summary>
    private bool armAdjusted;
    /// <summary>肩后待机时右上臂相对于角色朝向的旋转。</summary>
    private Quaternion restUpperArm;
    /// <summary>待机时剑相对于已对准剑柄的手腕的旋转。</summary>
    private Quaternion restSword;
    /// <summary>待机时握点相对于手掌中心的剑柄轴向距离。</summary>
    private float gripSlide;
    /// <summary>受击前各持剑关节的姿势，上臂记世界旋转，其余记相对父骨的旋转。</summary>
    private readonly Quaternion[] hitArm = new Quaternion[4];
    /// <summary>上一幅实际画面里的持剑关节姿势，物理受击时仍可读取手腕修正后的结果。</summary>
    private readonly Quaternion[] visibleArm = new Quaternion[4];
    /// <summary>上一幅画面中剑相对于手腕的旋转。</summary>
    private Quaternion visibleSword;
    /// <summary>上一幅画面中剑身的世界方向。</summary>
    private Vector3 visibleAxis;
    /// <summary>受击前剑相对于手腕的旋转。</summary>
    private Quaternion hitSword;
    /// <summary>受击前剑刃的世界方向，供上臂沿较短路径收剑。</summary>
    private Vector3 startBladeAxis;
    /// <summary>待机时剑刃相对于角色朝向的方向。</summary>
    private Vector3 restBladeAxis;
    /// <summary>剑尖在网格内的位置，受击后仰时用来检查是否低过脚底。</summary>
    private Vector3 tipLocal;
    /// <summary>最近一次受击请求的游戏时间，连续受击时重新从当前握姿过渡。</summary>
    private float hitStart;
    /// <summary>上一帧完整受击姿势的时间，回待机的混合可延续到 Ground 的开头。</summary>
    private float lastHitPose = float.NegativeInfinity;
    /// <summary>受击起点脚下的地表。射线未命中时法线为零，不调整剑尖高度。</summary>
    private Plane hitFloor;
    /// <summary>限制受击地表查询只命中场景地面。</summary>
    private int groundMask;
    /// <summary>受击修正前的网格局部位置，供下一次动画求值使用。</summary>
    private Vector3 animatedBladePosition;
    /// <summary>受击修正前的网格局部旋转。</summary>
    private Quaternion animatedBladeRotation;
    /// <summary>网格上实际被握住的位置。</summary>
    private Vector3 gripLocal;
    /// <summary>配合中指近节定位手掌围握中心。</summary>
    private Transform middleTip;
    /// <summary>是否已至少保存过一帧实际画面中的手腕与大剑姿态。</summary>
    private bool hasVisiblePose;
    /// <summary>外部握姿求解器读取是否已保存上一幅实际画面的持剑姿态。</summary>
    internal bool HasVisiblePose => hasVisiblePose;
    /// <summary>右手战斗握姿下剑网格相对父节点的局部位置偏移。</summary>
    internal Vector3 CombatGripOffset => gripOffset;
    /// <summary>右手战斗握姿下剑网格相对父节点的局部旋转。</summary>
    internal Quaternion CombatGripRotation => gripRotation;
    /// <summary>可见剑网格上实际被手掌围握的局部握点坐标。</summary>
    internal Vector3 GripLocal => gripLocal;
    /// <summary>上一幅实际画面中剑网格相对角色模型的旋转。</summary>
    internal Quaternion VisibleBladeRotation => visibleBladeRotation;
    /// <summary>上一幅实际画面中右手腕的局部旋转。</summary>
    internal Quaternion VisibleWristRotation => visibleWristRotation;
    /// <summary>上一幅实际画面中剑柄握点在右手腕局部坐标系中的位置。</summary>
    internal Vector3 VisibleGrip => visibleGrip;

    /// <summary>编辑器写入肩后方向并立即显示，原握姿只在首次配置时记录。</summary>
    public void ConfigureShoulderPose(Quaternion rotation, Vector3 gripPosition)
    {
        if (!hasGripPose)
        {
            gripOffset = transform.localPosition;
            gripRotation = transform.localRotation;
            hasGripPose = true;
        }
        shoulderRotation = rotation;
        shoulderGripOffset = gripPosition;
        ApplyPose(1f);
    }

    /// <summary>进入游戏或重新加载脚本后获取角色引用，使用已保存的原握姿，不读取展示后的变换。</summary>
    private void OnEnable()
    {
        enemy = GetComponentInParent<GreatswordEnemyController>();
        blade = GetComponentInParent<BoxCollider>();
        if (!hasGripPose) return;
        var bounds = GetComponent<MeshFilter>().sharedMesh.bounds;
        gripLocal = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z);
        tipLocal = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        groundMask = LayerMask.GetMask("Ground");
        if (combatPose == null) ApplyPose(blade.enabled ? 0f : 1f);
    }

    /// <summary>角色初始化后装入已经调过的动画，使行为树直接出招时也使用正确的腕部和剑位曲线。</summary>
    private void Start()
    {
        if (!hasGripPose || combatAnimations == null) return;
        ApplyPose(0f);
        activeClips = Instantiate(combatAnimations);
        singleAttack = activeClips["Combo_Attack_01_01"];
        combatPose = new GreatswordGripPose(enemy);
        combatPose.Bind(this, activeClips);
        enemy.animator.runtimeAnimatorController = activeClips;
    }

    /// <summary>地面出招时从上一幅可见握姿开始拔剑，共用第一刀的招式还要按是否连斩选择收势。</summary>
    internal void BeginAttack(int slot, bool combo)
    {
        if (activeClips == null || enemy.animator.runtimeAnimatorController != activeClips) return;
        if (hasRestArm && enemy.animator.GetCurrentAnimatorStateInfo(0).IsName("Ground"))
        {
            // 奔袭斩二和旋风斩很早开窗，先完成拔剑，避免开窗帧切掉尚未完成的角度混合。
            drawDuration = slot switch { 5 => .06f, 6 => .10f, _ => DrawDuration };
            maintainDrawThroughOpen = slot == 4;
            drawStart = drawSample = AnimationTime;
        }
        if (slot != 0) return;
        AnimationClip opening = combo ? comboOpening : singleAttack;
        if (activeClips["Combo_Attack_01_01"] != opening)
            activeClips["Combo_Attack_01_01"] = opening;
    }

    /// <summary>角色销毁时释放属于这名大剑兵的动画覆盖器。</summary>
    private void OnDestroy()
    {
        if (activeClips != null) Destroy(activeClips);
    }

    /// <summary>在控制器强制同步调用animator.Update(0f)切回Ground前，先撤回上一帧的起身骨骼与手腕显示修正。</summary>
    internal void RestoreBeforeImmediateEvaluate()
    {
        getUpBlend?.Restore();
        RestoreDraw();
        if (combatPose != null) combatPose.RestoreWrist();
        else RestoreWrist();
    }

    /// <summary>Animator 使用普通更新时，在下一次求值前恢复未修正的握姿。</summary>
    private void Update()
    {
        getUpBlend?.Restore();
        if (enemy.animator.updateMode != AnimatorUpdateMode.Fixed)
        {
            RestoreDraw();
            if (combatPose != null) combatPose.BeforeAnimation(false);
            else RestoreWrist();
        }
    }

    /// <summary>Animator 使用物理帧更新时，在下一次求值前恢复未修正的握姿。</summary>
    private void FixedUpdate()
    {
        if (enemy.animator.updateMode == AnimatorUpdateMode.Fixed)
        {
            getUpBlend?.Restore();
            RestoreDraw();
            if (combatPose != null) combatPose.BeforeAnimation(true);
            else RestoreWrist();
        }
    }

    /// <summary>收剑验收接管动画或组件停用时，恢复手腕和剑身的局部姿势。</summary>
    private void OnDisable()
    {
        getUpBlend?.Cancel();
        RestoreDraw();
        drawStart = float.NegativeInfinity;
        if (combatPose != null) combatPose.RestoreWrist();
        else RestoreWrist();
    }

    /// <summary>动画更新后调整剑身和右手，伤害盒开启时使用原战斗握姿。</summary>
    private void LateUpdate()
    {
        if (combatPose != null && enemy.animator.runtimeAnimatorController == activeClips)
        {
            combatPose.ApplyWrist();
            if (enemy.IsExecutionVictim) drawStart = float.NegativeInfinity;
            else ApplyDraw();
        }
        else ApplyCarryPose();

        if (enemy.IsExecutionVictim && hasGripPose && !enemy.IsDead)
        {
            getUpBlend ??= new GreatswordGetUpBlend(enemy, transform, gripLocal);
            getUpBlend.Capture();
        }
        else if (getUpBlend != null && (enemy.IsDead || enemy.IsExecuting || blade.enabled)) getUpBlend?.Cancel();
        else getUpBlend?.Blend(Time.deltaTime);
        RememberVisiblePose();
    }

    /// <summary>在前摇中逐帧接近这一刻的攻击握姿，让剑柄随手移动，开窗后直接使用原刀路。</summary>
    private void ApplyDraw()
    {
        if (drawApplied || float.IsNegativeInfinity(drawStart)) return;
        float now = AnimationTime;
        float left = drawDuration - (now - drawStart);
        if (left <= 0f || (blade.enabled && !maintainDrawThroughOpen) || enemy.IsPlayingBuff || armAdjusted || enemy.IsDead)
        {
            drawStart = float.NegativeInfinity;
            return;
        }
        float delta = Mathf.Max(0f, now - drawSample);
        float remaining = left / (left + delta);
        float blend = 1f - remaining * remaining;
        drawSample = now;
        drawnWrist = wrist.localRotation;
        drawnMesh = new Pose(transform.localPosition, transform.localRotation);
        Quaternion targetRotation = transform.rotation;
        Vector3 targetGrip = wrist.InverseTransformPoint(transform.TransformPoint(gripLocal));
        wrist.localRotation = Quaternion.Slerp(visibleWristRotation, drawnWrist, blend);
        transform.rotation = Quaternion.Slerp(enemy.PlayerModel.transform.rotation * visibleBladeRotation, targetRotation, blend);
        transform.position += wrist.TransformPoint(Vector3.Lerp(visibleGrip, targetGrip, blend)) - transform.TransformPoint(gripLocal);
        drawApplied = true;
    }

    /// <summary>动画求值或退出前先撤掉覆盖在常规握姿之上的前摇修正。</summary>
    private void RestoreDraw()
    {
        if (!drawApplied) return;
        wrist.localRotation = drawnWrist;
        transform.SetLocalPositionAndRotation(drawnMesh.position, drawnMesh.rotation);
        drawApplied = false;
    }

    /// <summary>根据当前动作选择待机、受击、强化或战斗握姿，并将修正应用到本帧。</summary>
    private void ApplyCarryPose()
    {
        if (!hasGripPose) return;
        RestoreWrist();
        var animator = enemy.animator;
        if (ApplyHitPose()) return;
        // 走跑混合越多，越接近原移动握姿。
        float movement = Mathf.Max(Mathf.Abs(animator.GetFloat("Forward")), Mathf.Abs(animator.GetFloat("Right")));
        float targetWeight = enemy.IsReadyForMove ? 1f - Mathf.InverseLerp(.08f, .40f, movement) : 0f;
        if (enemy.IsPlayingBuff) targetWeight = 1f;
        float blendSeconds = targetWeight < shoulderWeight ? .06f : .14f;
        ApplyPose(blade.enabled
            ? 0f
            : Mathf.MoveTowards(shoulderWeight, targetWeight, Time.deltaTime / blendSeconds));
        if (shoulderWeight <= 0f) return;

        wrist ??= animator.GetBoneTransform(HumanBodyBones.RightHand);
        middleFinger ??= animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        middleTip ??= animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
        bool rest = !enemy.IsPlayingBuff && shoulderWeight >= .999f && targetWeight >= .999f && !animator.IsInTransition(0);
        animatedWristRotation = wrist.localRotation;
        TurnWrist(wrist, middleFinger, transform, shoulderWeight);
        wristAligned = true;
        if (rest) RememberRestPose();
    }

    /// <summary>保存当前画面中已经对齐手腕的靠肩姿势，供被击中时从同一把剑和手臂继续过渡。</summary>
    internal void RememberRestPose()
    {
        var animator = enemy.animator;
        wrist ??= animator.GetBoneTransform(HumanBodyBones.RightHand);
        middleFinger ??= animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        middleTip ??= animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
        swordArm ??= new[] { animator.GetBoneTransform(HumanBodyBones.RightShoulder),
            animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm), wrist };
        for (int i = 0; i < swordArm.Length; i++) restArm[i] = swordArm[i].localRotation;
        restUpperArm = Quaternion.Inverse(enemy.PlayerModel.transform.rotation) * swordArm[1].rotation;
        restSword = Quaternion.Inverse(wrist.rotation) * transform.rotation;
        restBladeAxis = enemy.PlayerModel.transform.InverseTransformDirection(transform.up);
        Vector3 palm = (middleFinger.position + middleTip.position) * .5f;
        gripSlide = Vector3.Dot(transform.TransformPoint(gripLocal) - palm, transform.up);
        hasRestArm = true;
    }

    /// <summary>持剑修正完成后保存画面中的姿势，避免物理碰撞读到临时还原给 Animator 的手腕。</summary>
    public void RememberVisiblePose()
    {
        wrist ??= enemy.animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (wrist != null)
        {
            visibleBladeRotation = Quaternion.Inverse(enemy.PlayerModel.transform.rotation) * transform.rotation;
            visibleWristRotation = wrist.localRotation;
            visibleGrip = wrist.InverseTransformPoint(transform.TransformPoint(gripLocal));
            hasVisiblePose = true;
        }
        if (!hasRestArm) return;
        for (int i = 0; i < swordArm.Length; i++)
            visibleArm[i] = i == 1 ? swordArm[i].rotation : swordArm[i].localRotation;
        visibleSword = Quaternion.Inverse(wrist.rotation) * transform.rotation;
        visibleAxis = transform.up;
    }

    /// <summary>受击请求提交前锁定上一幅画面实际显示的握姿，同时记录脚下地表。</summary>
    public void BeginHit()
    {
        if (!hasRestArm) return;
        visibleArm.CopyTo(hitArm, 0);
        hitSword = visibleSword;
        startBladeAxis = visibleAxis;
        hitStart = Time.time;
        hitFloor = Physics.Raycast(enemy.transform.position + Vector3.up * .5f, Vector3.down, out var ground,
            1f, groundMask, QueryTriggerInteraction.Ignore) ? new Plane(ground.normal, ground.point) : default;
    }

    /// <summary>受击和接回待机时校正持剑臂，已应用修正时返回真。验收动画已写入待机剑位，直接读取这一帧的网格姿势。</summary>
    public bool ApplyHitPose(bool hasAnimatedGrip = false)
    {
        if (!hasRestArm) return false;
        var animator = enemy.animator;
        var current = animator.GetCurrentAnimatorStateInfo(0);
        bool mixing = animator.IsInTransition(0);
        var next = animator.GetNextAnimatorStateInfo(0);
        bool reacting = mixing ? next.IsName("OnHit") : current.IsName("OnHit");
        bool returning = mixing ? current.IsName("OnHit") && next.IsName("Ground") : current.IsName("Ground") && enemy.IsReadyForMove;
        if (blade.enabled || (!reacting && !returning))
        {
            lastHitPose = float.NegativeInfinity;
            return false;
        }
        // 验收剪辑会同时混合剑网格本身，等它进入待机，再读取剪辑里已经对齐的剑柄。
        if (reacting || (hasAnimatedGrip && mixing && returning)) lastHitPose = Time.time;
        float elapsed = Time.time - lastHitPose;
        if (elapsed >= .20f) return false;
        float release = Mathf.SmoothStep(0f, 1f, elapsed / .20f);
        if (armAdjusted) RestoreWrist();
        animatedBladePosition = transform.localPosition;
        animatedBladeRotation = transform.localRotation;
        // 最后几帧接向此刻的待机手腕。待机呼吸仍在播放，受击前记下的姿势已经与它不同。
        Quaternion idleWrist = restArm[3], idleSword = restSword;
        float idleSlide = gripSlide;
        if (release > 0f)
        {
            Quaternion rawWrist = wrist.localRotation;
            if (!hasAnimatedGrip) ApplyPose(1f);
            TurnWrist(wrist, middleFinger, transform, 1f);
            idleWrist = wrist.localRotation;
            idleSword = Quaternion.Inverse(wrist.rotation) * transform.rotation;
            idleSlide = Vector3.Dot(transform.TransformPoint(gripLocal) - (middleFinger.position + middleTip.position) * .5f, transform.up);
            wrist.localRotation = rawWrist;
            transform.SetLocalPositionAndRotation(animatedBladePosition, animatedBladeRotation);
        }
        float blend = Mathf.SmoothStep(0f, 1f, (Time.time - hitStart) / .36f);
        Quaternion nativeUpper = swordArm[1].rotation;
        for (int i = 0; i < swordArm.Length; i++)
        {
            animatedArm[i] = swordArm[i].localRotation;
            if (i == 1)
            {
                var target = Quaternion.Slerp(enemy.PlayerModel.transform.rotation * restUpperArm, nativeUpper, .13f);
                var held = Quaternion.Slerp(hitArm[i], target, blend);
                swordArm[i].rotation = Quaternion.Slerp(held, nativeUpper, release);
            }
            else
            {
                var target = i == 3 ? restArm[i] : Quaternion.Slerp(restArm[i], animatedArm[i], .14f);
                var held = Quaternion.Slerp(hitArm[i], target, blend);
                swordArm[i].localRotation = Quaternion.Slerp(held, i == 3 ? idleWrist : animatedArm[i], release);
            }
        }
        transform.rotation = wrist.rotation * Quaternion.Slerp(Quaternion.Slerp(hitSword, restSword, blend), idleSword, release);
        Vector3 palm = (middleFinger.position + middleTip.position) * .5f;
        transform.position += palm + transform.up * Mathf.Lerp(gripSlide, idleSlide, release) - transform.TransformPoint(gripLocal);
        Vector3 axis = Vector3.Slerp(startBladeAxis, enemy.PlayerModel.transform.TransformDirection(restBladeAxis), blend);
        var upperArm = swordArm[1];
        upperArm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(transform.up, axis), .85f * (1f-release)) * upperArm.rotation;
        // 后仰会把手拉低。用上臂轻轻托高剑尖，手腕和剑柄保持同一握姿。
        Vector3 tip = transform.TransformPoint(tipLocal);
        float lift = (.07f - hitFloor.GetDistanceToPoint(tip)) * (1f - release);
        if (hitFloor.normal.sqrMagnitude > .5f) LiftSwordTip(upperArm, tip, hitFloor.normal, lift);
        shoulderWeight = 1f;
        armAdjusted = true;
        return true;
    }

    /// <summary>撤销运行时手腕修正，并让剑身恢复肩后权重对应的局部变换。</summary>
    public void RestoreWrist()
    {
        if (wristAligned)
        {
            wrist.localRotation = animatedWristRotation;
            ApplyPose(shoulderWeight);
            wristAligned = false;
        }
        if (armAdjusted)
        {
            for (int i = 0; i < swordArm.Length; i++) swordArm[i].localRotation = animatedArm[i];
            transform.SetLocalPositionAndRotation(animatedBladePosition, animatedBladeRotation);
            armAdjusted = false;
        }
    }

    /// <summary>处决受击、硬直和死亡倒地的动画只驱动骨骼。把剑柄对准掌心，剑尖沿小指指向食指，剑刃保留原握姿的朝向。</summary>
    internal void AlignExecutionGrip(Transform hand, Quaternion heldRotation, Vector3 fingerRow, Vector3 palm)
    {
        transform.rotation = Quaternion.FromToRotation(heldRotation * Vector3.down, fingerRow) * heldRotation;
        transform.position += palm - transform.TransformPoint(gripLocal);
        EnsureSwordTipAboveGround(hand);
    }

    /// <summary>倒地或跪地时检查剑尖离地高度，若低于地面则绕手腕抬高武器，保持五指握柄不穿地。</summary>
    internal void EnsureSwordTipAboveGround(Transform hand)
    {
        Vector3 tip = transform.TransformPoint(tipLocal);
        Vector3 origin = new Vector3(tip.x, Mathf.Max(hand.position.y, tip.y) + .3f, tip.z);
        if (!Physics.Raycast(origin, Vector3.down, out var ground, 4f, groundMask, QueryTriggerInteraction.Ignore)) return;
        float clearance = Vector3.Dot(tip - ground.point, ground.normal);
        LiftSwordTip(hand, tip, ground.normal, .02f - clearance);
    }

    /// <summary>绕关节抬高剑尖，让手臂和武器一起转动，并保留本帧的相对握姿。</summary>
    private void LiftSwordTip(Transform joint, Vector3 tip, Vector3 normal, float lift)
    {
        if (lift <= 0f) return;
        Vector3 lever = tip - joint.position;
        float length = lever.magnitude;
        if (length < .0001f) return;
        Vector3 axis = Vector3.Cross(lever, normal);
        if (axis.sqrMagnitude < .000001f) axis = Vector3.Cross(enemy.PlayerModel.transform.forward, normal);
        float height = Vector3.Dot(lever, normal);
        float from = Mathf.Asin(Mathf.Clamp(height / length, -1f, 1f));
        float to = Mathf.Asin(Mathf.Clamp((height + lift) / length, -1f, 1f));
        joint.rotation = Quaternion.AngleAxis((to - from) * Mathf.Rad2Deg, axis) * joint.rotation;
    }

    /// <summary>围绕握柄旋转网格和网格偏移，使右手握持点不因剑身转动而移动。</summary>
    internal void ApplyPose(float weight)
    {
        shoulderWeight = weight;
        Quaternion offset = Quaternion.Slerp(Quaternion.identity, shoulderRotation, weight);
        transform.SetLocalPositionAndRotation(offset * gripOffset + shoulderGripOffset * weight, offset * gripRotation);
    }

    /// <summary>只旋转手掌，把围握中心对到剑柄轴线上，并让四指沿剑柄排列；剑、手腕位置和手臂保持不变。</summary>
    public static void TurnWrist(Transform wrist, Transform middle, Transform blade, float weight)
    {
        if (weight <= 0f) return;
        Vector3 position = blade.position;
        Quaternion rotation = blade.rotation;
        var animator = wrist.GetComponentInParent<Animator>();
        Vector3 palm = (middle.position + animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal).position) * .5f;
        Vector3 fingerRow = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal).position -
            animator.GetBoneTransform(HumanBodyBones.RightLittleProximal).position;
        var bounds = blade.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 grip = blade.TransformPoint(new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .895f), bounds.center.z));
        Vector3 axis = blade.up;

        // 手只能绕腕转动，围握中心到手腕的长度不变；在剑柄轴线上选距离相符且靠近原握点的一侧。
        Vector3 closest = grip + axis * Vector3.Dot(wrist.position - grip, axis);
        float radiusSquared = (palm - wrist.position).sqrMagnitude;
        float along = Mathf.Sqrt(Mathf.Max(0f, radiusSquared - (closest - wrist.position).sqrMagnitude));
        Vector3 target = closest + axis * (Vector3.Dot(palm - closest, axis) >= 0f ? along : -along);
        Quaternion from = Quaternion.LookRotation(palm - wrist.position, fingerRow);
        Quaternion to = Quaternion.LookRotation(target - wrist.position, -axis);
        Quaternion correction = to * Quaternion.Inverse(from);
        wrist.rotation = Quaternion.Slerp(Quaternion.identity, correction, Mathf.Clamp01(weight)) * wrist.rotation;
        blade.SetPositionAndRotation(position, rotation);
    }
}
