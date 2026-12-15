using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>在大剑兵动画求值后协调右手、武器和收势位置，供实际战斗与手动验收共用。</summary>
public class GreatswordGripPose
{
    /// <summary>本批地面单段攻击的入口、名称和收势秒数；均从伤害窗口关闭后开始，不修改起手。</summary>
    public static readonly (string Id, string Label, float RecoveryStart, float RecoveryEnd)[] GroundSingles =
    {
        ("Run_Attack_01", "奔袭斩 1", .85f, 1.65f),
        ("Run_Attack_02", "奔袭斩二", .55f, 1.43f),
        ("Attack_Up", "地面上挑", .65f, 1.50f)
    };
    /// <summary>地面连招的完整入口与末段收势时间；武器刀路另由生成器校正，中间各段不启用收剑修正。</summary>
    public static readonly (string Id, string ClipId, string Label, float RecoveryStart, float RecoveryEnd)[] GroundCombos =
    {
        ("Combo_Attack_01_Two", "Combo_Attack_01_02", "两段连斩", .75f, 1.90f),
        ("Combo_Attack_01_All", "Combo_Attack_01_All", "地面四连斩 1", 2.70f, 3.96f),
        ("Combo_Attack_02_All", "Combo_Attack_02_All", "地面四连斩 2", 3.30f, 4.12f),
        ("Combo_Attack_03_All", "Combo_Attack_03_All", "地面四连斩 3", 2.55f, 3.40f),
        ("Combo_Attack_04_All", "Combo_Attack_04_All", "地面四连斩 4", 4.12f, 4.72f),
        ("Tornado_Attack", "Tornado_Attack_End", "地面旋风斩", .60f, 1.57f)
    };
    /// <summary>空中流程最终回到地面待机的四个收势片段；中间连招不背剑。</summary>
    public static readonly (string Id, string Label, float RecoveryStart, float RecoveryEnd)[] AirRecoveries =
    {
        ("Attack_Air_to_Floor_01_End", "下劈一落地收势", .60f, 1.42f),
        ("Attack_Air_to_Floor_02_End", "下劈二落地收势", .65f, 1.66f),
        ("Attack_Air_to_Floor_03_End", "下劈三落地收势", .55f, 1.34f),
        ("Jump_Combat_End_0", "公共落地收势", .20f, .54f)
    };
    /// <summary>实际执行动作和原伤害窗口的大剑兵。</summary>
    protected readonly GreatswordEnemyController sword;
    /// <summary>播放当前角色动作的 Animator。</summary>
    protected readonly Animator animator;
    /// <summary>持剑网格上的靠肩组件，提供受击衔接与握点记录。</summary>
    protected GreatswordShoulderCarry carry;
    /// <summary>当前角色使用的动画覆盖器。</summary>
    protected AnimatorOverrideController temporary;
    /// <summary>验收待机剪辑标定的剑网格默认肩后局部位置，供尚未进入静止待机时初始化使用。</summary>
    private static readonly Vector3 DefaultIdleBladePosition = new Vector3(0.06619835f, -0.03186017f, 0.009412613f);
    /// <summary>验收待机剪辑标定的剑网格默认肩后局部旋转，供尚未进入静止待机时初始化使用。</summary>
    private static readonly Quaternion DefaultIdleBladeRotation = new Quaternion(-0.6195381f, 0.77325517f, -0.0008540045f, 0.13508956f);
    /// <summary>承载可见刀身与攻击盒的父节点，攻击时把它的独立转角转交给手腕。</summary>
    protected Transform blade;
    /// <summary>右手大剑攻击碰撞盒，仅在伤害窗口关闭后才启用收招刀身角度单调收敛。</summary>
    private BoxCollider bladeCollider;
    /// <summary>当前正在执行收招刀身角度单调收敛的攻击动画剪辑。</summary>
    private AnimationClip recoveryClip;
    /// <summary>当前收招刀身角度收敛对应的动画循环轮次，确保同帧重复恢复和求值时结果一致。</summary>
    private int recoveryLoopIndex = -1;
    /// <summary>进入收招起点时记录的武器父节点局部旋转，收招期间直接单调插值回绑定角度，消除先摆向中间角度再折返到待机角度的抖动。</summary>
    private Quaternion recoveryStartBladeLocal = Quaternion.identity;
    /// <summary>本轮半血强化是否已锁定起播前一帧的可见大剑与手腕姿态。</summary>
    private bool buffPoseCaptured;
    /// <summary>进入半血强化前一帧可见大剑相对角色模型的朝向。</summary>
    private Quaternion buffEntryModelSwordRotation = Quaternion.identity;
    /// <summary>进入半血强化前一帧右手腕的局部旋转。</summary>
    private Quaternion buffEntryWristLocal = Quaternion.identity;
    /// <summary>进入半血强化前一帧大剑握点在右手腕局部坐标系中的位置。</summary>
    private Vector3 buffEntryGripInWrist;
    /// <summary>右肩至右手腕的四个骨骼节点，供半血强化收势同步对齐至待机扛肩手臂姿态。</summary>
    private Transform[] swordArm;
    /// <summary>待机扛肩剪辑首帧的右臂四关节局部旋转，消除强化结束切回Ground时的手臂与大剑跳变。</summary>
    private readonly Quaternion[] idleEntryArmLocal = new Quaternion[4];
    /// <summary>是否已成功从待机扛肩剪辑采样到右臂四关节首帧局部旋转。</summary>
    private bool hasIdleEntryArm;
    /// <summary>半血强化收势修正前的右肩、右上臂与右前臂局部旋转，供下一帧动画求值前还原。</summary>
    private readonly Quaternion[] uncorrectedBuffArm = new Quaternion[3];
    /// <summary>本帧是否对右肩至右前臂施加了半血强化收势修正。</summary>
    private bool buffArmApplied;
    /// <summary>待机扛肩剪辑首帧的可见大剑局部位置。</summary>
    private Vector3 idleEntryBladePosition;
    /// <summary>待机扛肩剪辑首帧的可见大剑局部旋转。</summary>
    private Quaternion idleEntryBladeRotation = Quaternion.identity;
    /// <summary>本轮死亡过程是否已记录进入死亡状态前一帧的可见手腕与大剑姿态。</summary>
    private bool deathPoseCaptured;
    /// <summary>进入死亡状态前一帧可见大剑相对角色模型的朝向。</summary>
    private Quaternion deathEntryModelSwordRotation = Quaternion.identity;
    /// <summary>进入死亡状态前一帧右手腕的局部旋转。</summary>
    private Quaternion deathEntryWristLocal = Quaternion.identity;
    /// <summary>进入死亡状态前一帧大剑握点在右手腕局部坐标系中的位置。</summary>
    private Vector3 deathEntryGripInWrist;
    /// <summary>首次进入死亡握姿接管时的游戏时间，用于从死前姿态平滑过渡到倒地握剑。</summary>
    private float deathStartedAt;
    /// <summary>场景原有的手中绑定角度；协同修正后武器相对手保持这个角度。</summary>
    protected Quaternion combatBladeRotation;
    /// <summary>本帧是否已经施加攻击握姿修正，下一次动画求值前需要撤销。</summary>
    private bool attackGripApplied;
    /// <summary>动画原始右手局部旋转，供下一物理帧恢复。</summary>
    private Quaternion uncorrectedAttackHand;
    /// <summary>动画给出的武器父节点局部位置，恢复时不影响角色刚体。</summary>
    private Vector3 uncorrectedBladePosition;
    /// <summary>动画给出的武器父节点局部旋转，供恢复与实际播放检查使用。</summary>
    private Quaternion uncorrectedBladeRotation;
    /// <summary>当前帧动画本身给出的武器旋转，不包含手剑协同修正。</summary>
    public Quaternion AnimatedBladeRotation => attackGripApplied ? uncorrectedBladeRotation : blade.localRotation;
    /// <summary>本帧手剑协同前后的武器世界旋转差，用于确认没有改变刀路。</summary>
    public float AttackGripRotationError { get; private set; }
    /// <summary>本帧手剑协同前后的武器世界位置差，用于确认没有改变攻击盒位置。</summary>
    public float AttackGripPositionError { get; private set; }
    /// <summary>试验期间只旋转这根右手骨骼，不旋转前臂。</summary>
    private Transform hand;
    /// <summary>用于确定手腕纵向旋转轴的中指根骨骼。</summary>
    private Transform middleFinger;
    /// <summary>和中指近节一起定位握住剑柄的掌心。</summary>
    private Transform middleTip;
    /// <summary>食指与小指的根骨决定握拳时剑尖应朝向哪一侧。</summary>
    private Transform indexFinger;
    /// <summary>与右手食指根骨一起定位剑柄在掌心里的轴线。</summary>
    private Transform littleFinger;
    /// <summary>武器原装握姿相对右手的旋转，保留剑刃绕握柄的朝向。</summary>
    private Quaternion bladeInHand;
    /// <summary>强化前一帧的掌心位置和手腕朝向，都以剑身为参照。</summary>
    private Pose heldGrip;
    /// <summary>验收待机剪辑写入的剑身局部位置，强化与这段待机混合时使用。</summary>
    private Vector3 idleBladePosition;
    /// <summary>验收待机剪辑写入的剑身局部旋转。</summary>
    private Quaternion idleBladeRotation;
    /// <summary>上一帧是否施加了手腕修正，下一帧求值前需要撤销。</summary>
    private bool wristApplied;
    /// <summary>Animator 本帧给出的原始手腕局部旋转。</summary>
    private Quaternion uncorrectedHand;
    /// <summary>施加手腕修正前，动画给出的剑网格局部位置。</summary>
    private Vector3 uncorrectedSwordPosition;
    /// <summary>施加手腕修正前，动画给出的剑网格局部旋转。</summary>
    private Quaternion uncorrectedSwordRotation;
    /// <summary>E03 旋风斩末帧相对认可待机的水平骨盆偏移补偿，单位为模型局部坐标；只在关窗后的收势使用。</summary>
    public static readonly Vector3 TornadoExitOffset = new Vector3(-.2703f, 0f, .0505f);
    /// <summary>收势位置对齐作用于骨盆及子骨骼，不移动角色刚体。</summary>
    private Transform hips;
    /// <summary>当前动画帧是否应用了最终收势位置修正。</summary>
    private bool hipsAdjusted;
    /// <summary>本帧动画给出的骨盆局部位置，下一次求值前恢复。</summary>
    private Vector3 uncorrectedHipsPosition;
    /// <summary>Animator 当前是否使用本次游玩的收剑覆盖器。</summary>
    public bool Active => temporary != null;

    /// <summary>绑定实际播放角色，直到装备的动画覆盖器准备好后才开始校正。</summary>
    public GreatswordGripPose(GreatswordEnemyController controller)
    {
        sword = controller;
        animator = controller.PlayerModel.GetComponent<Animator>();
    }

    /// <summary>读取持剑骨骼和攻击盒的原绑定角度，后续每帧按同一组动画曲线对齐手与剑。</summary>
    internal void Bind(GreatswordShoulderCarry weapon, AnimatorOverrideController clips)
    {
        carry = weapon;
        temporary = clips;
        bladeCollider = carry.GetComponentInParent<BoxCollider>();
        blade = bladeCollider.transform;
        combatBladeRotation = blade.localRotation;
        idleBladePosition = DefaultIdleBladePosition;
        idleBladeRotation = DefaultIdleBladeRotation;
        idleEntryBladePosition = DefaultIdleBladePosition;
        idleEntryBladeRotation = DefaultIdleBladeRotation;
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        swordArm = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.RightShoulder),
            animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
            animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
            hand
        };
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        middleFinger = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        middleTip = animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
        indexFinger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        littleFinger = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        bladeInHand = Quaternion.Inverse(hand.rotation) * carry.transform.rotation;
        SampleIdleEntryPose(clips);
    }

    /// <summary>初始化时采样一次待机扛肩剪辑首帧的右臂四关节与剑身局部变换，采样后立即还原骨骼现场。</summary>
    private void SampleIdleEntryPose(AnimatorOverrideController clips)
    {
        AnimationClip idleClip = clips != null ? clips["Idle_Combat"] : null;
        if (idleClip == null || animator == null || carry == null) return;

        Transform[] nodes = animator.GetComponentsInChildren<Transform>(true);
        var savedPos = new Vector3[nodes.Length];
        var savedRot = new Quaternion[nodes.Length];
        var savedScale = new Vector3[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            savedPos[i] = nodes[i].localPosition;
            savedRot[i] = nodes[i].localRotation;
            savedScale[i] = nodes[i].localScale;
        }

        bool prevEvents = animator.fireEvents;
        animator.fireEvents = false;
        try
        {
            idleClip.SampleAnimation(animator.gameObject, 0f);
            carry.transform.GetLocalPositionAndRotation(out idleEntryBladePosition, out idleEntryBladeRotation);
            idleBladePosition = idleEntryBladePosition;
            idleBladeRotation = idleEntryBladeRotation;

            bool allValid = true;
            for (int i = 0; i < swordArm.Length; i++)
            {
                if (swordArm[i] == null)
                {
                    allValid = false;
                    break;
                }
                idleEntryArmLocal[i] = swordArm[i].localRotation;
            }
            hasIdleEntryArm = allValid;
        }
        finally
        {
            animator.fireEvents = prevEvents;
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i].SetLocalPositionAndRotation(savedPos[i], savedRot[i]);
                nodes[i].localScale = savedScale[i];
            }
        }
    }

    /// <summary>在稳定待机时记录动画里的靠肩剑位，供后续强化时与持剑手连续混合。</summary>
    internal void RememberIdleGrip() => carry.transform.GetLocalPositionAndRotation(out idleBladePosition, out idleBladeRotation);

    /// <summary>在 Animator 所属的更新阶段开始前撤销修正，Fixed 动画必须在 FixedUpdate 中处理。</summary>
    public void BeforeAnimation(bool fixedStep)
    {
        if ((animator.updateMode == AnimatorUpdateMode.Fixed) == fixedStep) RestoreWrist();
    }

    /// <summary>撤销上一帧骨盆位置及手腕修正；仅在匹配的动画更新阶段或退出试验时调用。</summary>
    public void RestoreWrist()
    {
        if (Active && carry != null) carry.RestoreWrist();
        if (hipsAdjusted)
        {
            if (hips != null) hips.localPosition = uncorrectedHipsPosition;
            hipsAdjusted = false;
        }
        if (buffArmApplied)
        {
            for (int i = 0; i < 3; i++)
            {
                if (swordArm != null && swordArm[i] != null)
                    swordArm[i].localRotation = uncorrectedBuffArm[i];
            }
            buffArmApplied = false;
        }
        if (wristApplied)
        {
            if (hand != null) hand.localRotation = uncorrectedHand;
            if (carry != null) carry.transform.SetLocalPositionAndRotation(uncorrectedSwordPosition, uncorrectedSwordRotation);
            wristApplied = false;
        }
        if (attackGripApplied)
        {
            if (hand != null) hand.localRotation = uncorrectedAttackHand;
            if (blade != null) blade.SetLocalPositionAndRotation(uncorrectedBladePosition, uncorrectedBladeRotation);
            attackGripApplied = false;
        }
    }

    /// <summary>动画更新后协调攻击握姿，再处理收势位置与握柄；攻击协同保留刀路，收势位置补偿仅在关窗后启用。</summary>
    public void ApplyWrist()
    {
        if (!Active || animator.runtimeAnimatorController != temporary) return;
        ApplyAnimatedPose();
        if (!sword.IsPlayingBuff)
        {
            var mesh = carry.transform;
            heldGrip = new Pose(mesh.InverseTransformPoint((middleFinger.position + middleTip.position) * .5f),
                Quaternion.Inverse(mesh.rotation) * hand.rotation);
        }
        if (!carry.enabled) carry.RememberVisiblePose();
    }

    /// <summary>在当前动画上应用攻击握姿和收势补偿，受击时优先接续受击姿势。</summary>
    private void ApplyAnimatedPose()
    {
        // 物理帧尚未推进时保留上一帧结果，不在同一份动画姿势上重复叠加。
        if (wristApplied || hipsAdjusted || attackGripApplied || buffArmApplied || animator.runtimeAnimatorController != temporary) return;
        if (!sword.IsPlayingBuff) buffPoseCaptured = false;
        if (!sword.IsDead) deathPoseCaptured = false;
        // 关窗后逐渐对齐下一姿势：地面消除水平挪动，挑斩消除切入空中等待时的高度跳变。
        if (sword.IsExecutionVictim)
        {
            uncorrectedAttackHand = hand.localRotation;
            uncorrectedBladePosition = blade.localPosition;
            uncorrectedBladeRotation = blade.localRotation;
            blade.localRotation = combatBladeRotation;
            attackGripApplied = true;

            uncorrectedHand = hand.localRotation;
            carry.transform.GetLocalPositionAndRotation(out uncorrectedSwordPosition, out uncorrectedSwordRotation);
            carry.AlignExecutionGrip(hand, hand.rotation * bladeInHand, indexFinger.position - littleFinger.position,
                (middleFinger.position + middleTip.position) * .5f);
            wristApplied = true;
            return;
        }
        if (ApplyDeathGrip()) return;
        if (ApplyStaggerGrip()) return;
        if (carry.ApplyHitPose(hasAnimatedGrip: true)) return;
        if (sword.IsPlayingBuff)
        {
            ApplyBuffGrip();
            return;
        }
        ReadWeights(false, out Vector3 settle, out float weight, out float attack);
        if (animator.IsInTransition(0))
        {
            ReadWeights(true, out Vector3 nextSettle, out float nextWeight, out float nextAttack);
            float blend = animator.GetAnimatorTransitionInfo(0).normalizedTime;
            settle = Vector3.Lerp(settle, nextSettle, blend);
            weight = Mathf.Lerp(weight, nextWeight, blend);
            attack = Mathf.Lerp(attack, nextAttack, blend);
        }
        if (settle != Vector3.zero)
        {
            uncorrectedHipsPosition = hips.localPosition;
            hips.position += animator.transform.TransformVector(settle);
            hipsAdjusted = true;
        }
        bool rest = sword.IsReadyForMove && !animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).IsName("Ground") &&
            Mathf.Max(Mathf.Abs(animator.GetFloat("Forward")), Mathf.Abs(animator.GetFloat("Right"))) < .08f;
        if (rest) RememberIdleGrip();
        bool inBladeRecovery = ReadBladeRecovery(out float bladeRecovery);
        ApplyAttackGrip(attack, inBladeRecovery, bladeRecovery);
        float parryRecovery = ReadParryCounterRecoveryWeight();
        if (weight <= 0f) return;
        uncorrectedHand = hand.localRotation;
        uncorrectedSwordPosition = carry.transform.localPosition;
        uncorrectedSwordRotation = carry.transform.localRotation;
        if (parryRecovery > 0f)
        {
            carry.transform.SetLocalPositionAndRotation(
                Vector3.Lerp(carry.CombatGripOffset, idleBladePosition, parryRecovery),
                Quaternion.Slerp(carry.CombatGripRotation, idleBladeRotation, parryRecovery));
        }
        TurnWrist(hand, middleFinger, carry.transform, weight);
        wristApplied = true;
        if (rest && weight >= .999f) carry.RememberRestPose();
    }

    /// <summary>在破韧跪地与起身阶段保持右手紧握剑柄并防止剑尖穿地，起身末段平滑托回右肩待机角度。</summary>
    private bool ApplyStaggerGrip()
    {
        var current = animator.GetCurrentAnimatorStateInfo(0);
        bool inTransition = animator.IsInTransition(0);
        var next = inTransition ? animator.GetNextAnimatorStateInfo(0) : default;
        bool currentStagger = current.IsName("Stunned") || current.IsName("StunnedIdle") || current.IsName("StunnedRecover");
        bool nextStagger = inTransition && (next.IsName("Stunned") || next.IsName("StunnedIdle") || next.IsName("StunnedRecover"));
        if (!currentStagger && !nextStagger) return false;

        uncorrectedAttackHand = hand.localRotation;
        uncorrectedBladePosition = blade.localPosition;
        uncorrectedBladeRotation = blade.localRotation;
        blade.localRotation = combatBladeRotation;
        attackGripApplied = true;

        uncorrectedHand = hand.localRotation;
        carry.transform.GetLocalPositionAndRotation(out uncorrectedSwordPosition, out uncorrectedSwordRotation);
        wristApplied = true;

        float recoverToShoulder = 0f;
        if (current.IsName("StunnedRecover"))
            recoverToShoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.92f, Mathf.Clamp01(current.normalizedTime)));
        if (inTransition && next.IsName("StunnedRecover"))
        {
            float nextRecover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.92f, Mathf.Clamp01(next.normalizedTime)));
            recoverToShoulder = Mathf.Lerp(recoverToShoulder, nextRecover, animator.GetAnimatorTransitionInfo(0).normalizedTime);
        }
        else if (inTransition && currentStagger && next.IsName("Ground"))
        {
            recoverToShoulder = Mathf.Lerp(recoverToShoulder, 1f, animator.GetAnimatorTransitionInfo(0).normalizedTime);
        }

        carry.AlignExecutionGrip(hand, hand.rotation * bladeInHand, indexFinger.position - littleFinger.position,
            (middleFinger.position + middleTip.position) * .5f);
        if (recoverToShoulder <= 0.0001f) return true;

        Quaternion staggerHandLocal = hand.localRotation;
        Quaternion staggerSwordRotation = carry.transform.rotation;
        Vector3 staggerGripInHand = hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));

        hand.localRotation = uncorrectedHand;
        carry.transform.SetLocalPositionAndRotation(idleBladePosition, idleBladeRotation);
        TurnWrist(hand, middleFinger, carry.transform, 1f);
        Quaternion idleHandLocal = hand.localRotation;
        Quaternion idleSwordRotation = carry.transform.rotation;
        Vector3 idleGripInHand = hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));

        hand.localRotation = Quaternion.Slerp(staggerHandLocal, idleHandLocal, recoverToShoulder);
        carry.transform.rotation = Quaternion.Slerp(staggerSwordRotation, idleSwordRotation, recoverToShoulder);
        Vector3 blendedGrip = hand.TransformPoint(Vector3.Lerp(staggerGripInHand, idleGripInHand, recoverToShoulder));
        carry.transform.position += blendedGrip - carry.transform.TransformPoint(carry.GripLocal);
        return true;
    }

    /// <summary>在普通死亡、处决致死及消融阶段覆盖Animator默认的背剑反向偏角，让右手掌握住剑柄并抬起触地剑尖。</summary>
    private bool ApplyDeathGrip()
    {
        var current = animator.GetCurrentAnimatorStateInfo(0);
        bool inTransition = animator.IsInTransition(0);
        var next = inTransition ? animator.GetNextAnimatorStateInfo(0) : default;
        bool currentDeath = IsDeathGripState(current);
        bool nextDeath = inTransition && IsDeathGripState(next);
        if (!sword.IsDead && !currentDeath && !nextDeath)
        {
            deathPoseCaptured = false;
            return false;
        }

        var model = sword.PlayerModel.transform;
        if (!deathPoseCaptured)
        {
            bool alreadyPalmAligned = current.IsName("RiposteDeath") || current.IsName("BackstabDeath") ||
                current.IsName("Stunned") || current.IsName("StunnedIdle") || current.IsName("StunnedRecover") ||
                current.IsName("Execution_Target_01") || current.IsName("Execution_Target_02") || current.IsName("Execution_Target_03");
            deathEntryModelSwordRotation = carry.HasVisiblePose
                ? carry.VisibleBladeRotation
                : Quaternion.Inverse(model.rotation) * carry.transform.rotation;
            deathEntryWristLocal = carry.HasVisiblePose ? carry.VisibleWristRotation : hand.localRotation;
            deathEntryGripInWrist = carry.HasVisiblePose
                ? carry.VisibleGrip
                : hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));
            deathStartedAt = alreadyPalmAligned ? Time.time - 1f : Time.time;
            deathPoseCaptured = true;
        }

        uncorrectedAttackHand = hand.localRotation;
        uncorrectedBladePosition = blade.localPosition;
        uncorrectedBladeRotation = blade.localRotation;
        blade.localRotation = combatBladeRotation;
        attackGripApplied = true;

        uncorrectedHand = hand.localRotation;
        carry.transform.GetLocalPositionAndRotation(out uncorrectedSwordPosition, out uncorrectedSwordRotation);
        wristApplied = true;

        carry.transform.SetLocalPositionAndRotation(carry.CombatGripOffset, carry.CombatGripRotation);
        carry.AlignExecutionGrip(hand, hand.rotation * bladeInHand, indexFinger.position - littleFinger.position,
            (middleFinger.position + middleTip.position) * .5f);

        float entryBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - deathStartedAt) / 0.18f));
        if (entryBlend < 0.9999f)
        {
            Quaternion targetWrist = hand.localRotation;
            Quaternion targetSword = carry.transform.rotation;
            Vector3 targetGrip = hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));

            hand.localRotation = Quaternion.Slerp(deathEntryWristLocal, targetWrist, entryBlend);
            carry.transform.rotation = Quaternion.Slerp(model.rotation * deathEntryModelSwordRotation, targetSword, entryBlend);
            Vector3 gripWorld = hand.TransformPoint(Vector3.Lerp(deathEntryGripInWrist, targetGrip, entryBlend));
            carry.transform.position += gripWorld - carry.transform.TransformPoint(carry.GripLocal);
            carry.EnsureSwordTipAboveGround(hand);
        }

        return true;
    }

    /// <summary>判断基础层状态是否属于普通死亡、正反面处决致死或配对处决致死状态。</summary>
    private static bool IsDeathGripState(AnimatorStateInfo state)
    {
        return state.IsName("Die") || state.IsName("RiposteDeath") || state.IsName("BackstabDeath") ||
            state.IsName("Execution_Target_01") || state.IsName("Execution_Target_02") || state.IsName("Execution_Target_03");
    }

    /// <summary>半血转阶段期间从进入前一帧的可见姿态平滑切入蓄力战斗握剑，点火咆哮结束后同步将右臂四关节与剑身收回到Ground待机扛肩位置。</summary>
    private void ApplyBuffGrip()
    {
        var model = sword.PlayerModel.transform;
        if (!buffPoseCaptured)
        {
            buffEntryModelSwordRotation = carry.HasVisiblePose
                ? carry.VisibleBladeRotation
                : Quaternion.Inverse(model.rotation) * carry.transform.rotation;
            buffEntryWristLocal = carry.HasVisiblePose ? carry.VisibleWristRotation : hand.localRotation;
            buffEntryGripInWrist = carry.HasVisiblePose
                ? carry.VisibleGrip
                : hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));
            buffPoseCaptured = true;
        }

        uncorrectedAttackHand = hand.localRotation;
        uncorrectedBladePosition = blade.localPosition;
        uncorrectedBladeRotation = blade.localRotation;
        blade.localRotation = combatBladeRotation;
        attackGripApplied = true;

        if (hasIdleEntryArm)
        {
            for (int i = 0; i < 3; i++)
                uncorrectedBuffArm[i] = swordArm[i].localRotation;
            buffArmApplied = true;
        }
        uncorrectedHand = hand.localRotation;
        carry.transform.GetLocalPositionAndRotation(out uncorrectedSwordPosition, out uncorrectedSwordRotation);
        wristApplied = true;

        var current = animator.GetCurrentAnimatorStateInfo(0);
        bool inTransition = animator.IsInTransition(0);
        var next = inTransition ? animator.GetNextAnimatorStateInfo(0) : default;
        const float buffClipLength = 1.3333334f;
        float buffClipTime = 0f;
        if (current.IsName("Pack_Buff"))
            buffClipTime = Mathf.Clamp01(current.normalizedTime) * buffClipLength;
        else if (inTransition && next.IsName("Pack_Buff"))
            buffClipTime = Mathf.Clamp01(next.normalizedTime) * buffClipLength;

        float returnToShoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1.28f, buffClipTime));
        if (inTransition && current.IsName("Pack_Buff") && next.IsName("Ground"))
            returnToShoulder = 1f;

        if (hasIdleEntryArm && returnToShoulder > 0f)
        {
            for (int i = 0; i < swordArm.Length; i++)
                swordArm[i].localRotation = Quaternion.Slerp(swordArm[i].localRotation, idleEntryArmLocal[i], returnToShoulder);
        }

        carry.transform.SetLocalPositionAndRotation(
            Vector3.Lerp(carry.CombatGripOffset, idleEntryBladePosition, returnToShoulder),
            Quaternion.Slerp(carry.CombatGripRotation, idleEntryBladeRotation, returnToShoulder));
        if (returnToShoulder > 0f)
            TurnWrist(hand, middleFinger, carry.transform, returnToShoulder);
        if (returnToShoulder >= 0.999f)
            carry.RememberRestPose();

        float entryBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(buffClipTime / 0.26f));
        if (inTransition && !current.IsName("Pack_Buff") && next.IsName("Pack_Buff"))
            entryBlend *= animator.GetAnimatorTransitionInfo(0).normalizedTime;

        if (entryBlend < 0.9999f)
        {
            Quaternion targetWrist = hand.localRotation;
            Quaternion targetSword = carry.transform.rotation;
            Vector3 targetGrip = hand.InverseTransformPoint(carry.transform.TransformPoint(carry.GripLocal));

            hand.localRotation = Quaternion.Slerp(buffEntryWristLocal, targetWrist, entryBlend);
            carry.transform.rotation = Quaternion.Slerp(model.rotation * buffEntryModelSwordRotation, targetSword, entryBlend);
            Vector3 gripWorld = hand.TransformPoint(Vector3.Lerp(buffEntryGripInWrist, targetGrip, entryBlend));
            carry.transform.position += gripWorld - carry.transform.TransformPoint(carry.GripLocal);
        }
    }

    /// <summary>在伤害盒关闭后的攻击收招区间内记录起始刀身转角并计算单调归位进度，防止刀身先偏转到中间角度再跳回待机角度。</summary>
    private bool ReadBladeRecovery(out float progress)
    {
        progress = 0f;
        if (bladeCollider != null && bladeCollider.enabled)
        {
            recoveryClip = null;
            recoveryLoopIndex = -1;
            recoveryStartBladeLocal = blade.localRotation;
            return false;
        }

        var state = animator.GetCurrentAnimatorStateInfo(0);
        animator.GetCurrentAnimatorClipInfo(0, clipBuffer);
        AnimationClip primary = null;
        float bestWeight = 0f;
        foreach (var info in clipBuffer)
        {
            if (info.weight > bestWeight && info.clip != null)
            {
                bestWeight = info.weight;
                primary = info.clip;
            }
        }

        if (primary == null)
        {
            recoveryClip = null;
            recoveryLoopIndex = -1;
            return false;
        }

        if (!clipNames.TryGetValue(primary, out string name))
            clipNames.Add(primary, name = primary.name);

        if (!TryGetBladeRecoveryWindow(name, out Vector2 window))
        {
            recoveryClip = null;
            recoveryLoopIndex = -1;
            return false;
        }

        float time = state.normalizedTime * primary.length;
        if (time <= window.x)
        {
            recoveryClip = null;
            recoveryLoopIndex = -1;
            recoveryStartBladeLocal = blade.localRotation;
            return false;
        }

        int loopIndex = Mathf.FloorToInt(state.normalizedTime);
        if (recoveryClip != primary || recoveryLoopIndex != loopIndex)
        {
            recoveryClip = primary;
            recoveryLoopIndex = loopIndex;
            Quaternion rawStart = blade.localRotation;
            if (Quaternion.Dot(rawStart, combatBladeRotation) < 0f)
                rawStart = new Quaternion(-rawStart.x, -rawStart.y, -rawStart.z, -rawStart.w);
            recoveryStartBladeLocal = rawStart;
        }

        progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, time));
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Ground"))
            progress = Mathf.Lerp(progress, 1f, animator.GetAnimatorTransitionInfo(0).normalizedTime);
        return true;
    }

    /// <summary>查询指定攻击片段的刀身父节点收招归位时间区间；四连斩一在第五段砸地仰角补偿结束后开始归位。</summary>
    private static bool TryGetBladeRecoveryWindow(string clipName, out Vector2 window)
    {
        if (clipName == "Combo_Attack_01_All_ShoulderRecovery")
        {
            window = new Vector2(3.32f, 3.96f);
            return true;
        }
        return RecoveryWindows.TryGetValue(clipName, out window);
    }

    /// <summary>供静态 BlendedWeight 复用的片段列表，避免每帧调用 GetCurrentAnimatorClipInfo 分配新数组。</summary>
    private static readonly List<AnimatorClipInfo> sharedClipBuffer = new(8);
    /// <summary>供静态 BlendedWeight 复用的片段名称缓存，避免每帧读取 clip.name 产生临时字符串分配。</summary>
    private static readonly Dictionary<AnimationClip, string> sharedClipNames = new();
    /// <summary>弹反反击收招权重回调缓存，供 BlendedWeight 复用，避免重复创建委托。</summary>
    private static readonly Func<string, float, float> parryCounterRecoveryMeasure =
        (name, time) => name == "Parry_Counter_Attack" ? RecoveryWeight(name, time) : 0f;

    /// <summary>读取未烘焙肩后剑位曲线的弹反反击收招权重，使其在返回Ground前同样平滑背回右肩。</summary>
    private float ReadParryCounterRecoveryWeight()
    {
        return BlendedWeight(animator, parryCounterRecoveryMeasure);
    }

    /// <summary>四连斩一触地时用原片仰角抵消手臂向地面伸展造成的偏转。横轴为每秒六十帧的帧号。</summary>
    private static readonly AnimationCurve slamPitch = new(
        new Keyframe(165f, 117.5f), new Keyframe(166f, 79.6f),
        new Keyframe(167f, 34.8f), new Keyframe(168f, 7.6f), new Keyframe(169f, -2.6f),
        new Keyframe(172f, 6.6f), new Keyframe(175f, -2.3f),
        new Keyframe(193f, -1.9f), new Keyframe(196f, -3.6f), new Keyframe(199f, -10.2f));

    /// <summary>把刀路校正的转角交给右手，剑保持固定握角；保存剑的世界位置和旋转，因此攻击盒不换轨迹。</summary>
    private void ApplyAttackGrip(float active, bool inBladeRecovery, float bladeRecovery)
    {
        AttackGripRotationError = 0f;
        AttackGripPositionError = 0f;
        if (active <= 0f && !inBladeRecovery) return;
        uncorrectedAttackHand = hand.localRotation;
        uncorrectedBladePosition = blade.localPosition;
        uncorrectedBladeRotation = blade.localRotation;
        if (inBladeRecovery)
        {
            blade.localRotation = Quaternion.Slerp(recoveryStartBladeLocal, combatBladeRotation, bladeRecovery);
        }
        Vector3 position = blade.position;
        Quaternion rotation = blade.rotation;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.IsName("Pack_Combo_Attack_01_All") && !inBladeRecovery)
        {
            float frame = sword.AttackAnimationSeconds(state) * 60f;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(165f, 166f, frame)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(196f, 199f, frame)));
            if (weight > 0f)
            {
                float pitch = slamPitch.Evaluate(frame) * Mathf.Deg2Rad;
                Vector3 axis = animator.transform.forward * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
                Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(-carry.transform.up, axis), weight);
                position = hand.position + tilt * (position - hand.position);
                rotation = tilt * rotation;
                // 保持已经验收的平砸刀路，只把剑面转回接近原片的立刃。
                Vector3 swordAxis = tilt * -carry.transform.up;
                Vector3 face = Vector3.ProjectOnPlane(-animator.transform.right, swordAxis);
                Quaternion upright = Quaternion.LookRotation(face, -swordAxis) * Quaternion.Inverse(carry.transform.localRotation);
                rotation = Quaternion.Slerp(rotation, upright, weight);
            }
        }
        // Animator 已经混合了武器曲线，这里不重复乘过渡权重，只改变由哪个关节承担转角。
        Quaternion correction = rotation * Quaternion.Inverse(blade.parent.rotation * combatBladeRotation);
        if (state.IsName("Pack_Combo_Attack_02_All") && !inBladeRecovery)
        {
            // 第二刀接入和退出时逐渐把转角交给手腕，维持动画已经采好的世界剑位。
            hand.rotation = Quaternion.Slerp(Quaternion.identity, correction, active) * hand.rotation;
            blade.rotation = rotation;
        }
        else
        {
            hand.rotation = correction * hand.rotation;
            blade.localRotation = combatBladeRotation;
        }
        blade.position = position;
        AttackGripRotationError = Quaternion.Angle(rotation, blade.rotation);
        AttackGripPositionError = Vector3.Distance(position, blade.position);
        attackGripApplied = true;
    }

    /// <summary>复用 Animator 的片段列表，避免每次读取旋转和位置权重时重新分配数组。</summary>
    private readonly List<AnimatorClipInfo> clipBuffer = new(8);
    /// <summary>同一片段的名字只从 Unity 读取一次。</summary>
    private readonly Dictionary<AnimationClip, string> clipNames = new();

    /// <summary>一次读取当前或下一状态中的剪辑，计算骨盆、靠肩手腕与攻击握柄的权重。</summary>
    private void ReadWeights(bool next, out Vector3 settle, out float wristWeight, out float attack)
    {
        var state = next ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (next) animator.GetNextAnimatorClipInfo(0, clipBuffer);
        else animator.GetCurrentAnimatorClipInfo(0, clipBuffer);
        settle = Vector3.zero;
        wristWeight = attack = 0f;
        float total = 0f;
        foreach (var info in clipBuffer)
        {
            if (info.weight <= 0f) continue;
            var clip = info.clip;
            if (!clipNames.TryGetValue(clip, out string name)) clipNames.Add(clip, name = clip.name);
            float time = state.normalizedTime * clip.length;
            if (name == "Combo_Attack_02_All_ShoulderRecovery")
                attack += info.weight * Mathf.Max(
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, .87f, time)) *
                        (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.52f, 1.62f, time))),
                    time >= 3.30f ? 1f : 0f);
            wristWeight += WristWeight(name, time) * info.weight;
            settle += ExitOffset(name) * (ExitWeight(name, time) * info.weight);
            if (name is "SingleAttack_ShoulderRecovery" or "Combo_Attack_01_All_ShoulderRecovery" or
            "Combo_Attack_03_All_ShoulderRecovery" or
            "Combo_Attack_04_All_ShoulderRecovery" or "Attack_Up_Floor_To_Air_AttackGrip" or
            "Combo_Attack_01_01_AttackGrip" or "Attack_Up_ShoulderRecovery" or "Attack_Up_Air_To_Air_AttackGrip" or
            "Run_Attack_01_ShoulderRecovery" or
            "Combo_Attack_01_02_ShoulderRecovery" or "Execution_01" or "Execution_03" or
            "Attack_Air_to_Floor_01_Start_AttackGrip" or "Attack_Air_to_Floor_01_Loop_AttackGrip" or
            "Attack_Air_to_Floor_02_Start_AttackGrip" or "Attack_Air_to_Floor_02_Loop_AttackGrip" or
            "Attack_Air_to_Floor_03_Start_AttackGrip" or "Attack_Air_to_Floor_03_Loop_AttackGrip" or
            "Attack_Air_to_Floor_01_End_ShoulderRecovery" or
            "Attack_Air_to_Floor_02_End_ShoulderRecovery" or "Attack_Air_to_Floor_03_End_ShoulderRecovery") attack += info.weight;
            total += info.weight;
        }
        if (total <= .00001f) return;
        settle /= total;
        wristWeight /= total;
        attack /= total;
    }

    /// <summary>先归一化状态内部片段权重，再混合前后状态；复用静态列表与名称缓存，避免每帧产生托管内存分配。</summary>
    public static float BlendedWeight(Animator animator, Func<string, float, float> measure)
    {
        float ReadWeight(AnimatorStateInfo state, bool next)
        {
            sharedClipBuffer.Clear();
            if (next) animator.GetNextAnimatorClipInfo(0, sharedClipBuffer);
            else animator.GetCurrentAnimatorClipInfo(0, sharedClipBuffer);

            float value = 0f, total = 0f;
            for (int i = 0; i < sharedClipBuffer.Count; i++)
            {
                AnimatorClipInfo info = sharedClipBuffer[i];
                if (info.weight <= 0f || info.clip == null) continue;
                AnimationClip clip = info.clip;
                if (!sharedClipNames.TryGetValue(clip, out string clipName))
                {
                    clipName = clip.name;
                    sharedClipNames.Add(clip, clipName);
                }
                value += measure(clipName, state.normalizedTime * clip.length) * info.weight;
                total += info.weight;
            }
            // ClipInfo 可能已带状态过渡权重；先还原状态内权重，再对前后状态混合一次。
            return total > .00001f ? value / total : 0f;
        }
        float value = ReadWeight(animator.GetCurrentAnimatorStateInfo(0), next: false);
        if (animator.IsInTransition(0))
            value = Mathf.Lerp(value, ReadWeight(animator.GetNextAnimatorStateInfo(0), next: true),
                Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime));
        return value;
    }

    /// <summary>当前 E03 各动作结束后的姿势位置差；地面补偿水平，挑斩补偿空中等待高度，换模型需重新采样。</summary>
    public static Vector3 ExitOffset(string clipName) => clipName switch
    {
        "Attack_Up_Floor_To_Air_AttackGrip" => new Vector3(0f, .49152f, 0f),
        "Tornado_Attack_End_ShoulderRecovery" => TornadoExitOffset,
        "Run_Attack_01_ShoulderRecovery" => new Vector3(.0048460f, 0f, -.1179968f),
        "Combo_Attack_01_02_ShoulderRecovery" => new Vector3(.0281954f, 0f, .1702315f),
        "Attack_Air_to_Floor_01_End_ShoulderRecovery" => new Vector3(-.01145f, 0f, .06487f),
        "Attack_Air_to_Floor_02_End_ShoulderRecovery" => new Vector3(.06303f, 0f, -.02948f),
        "Attack_Air_to_Floor_03_End_ShoulderRecovery" => new Vector3(.01521f, 0f, .22087f),
        "Jump_Combat_End_0_ShoulderRecovery" => new Vector3(-.00677f, 0f, -.06486f),
        _ => Vector3.zero
    };

    /// <summary>位置对齐只在已标定动作关窗后启用；挑斩接空中等待，地面与落地接待机。</summary>
    public static float ExitWeight(string clipName, float time)
    {
        if (clipName == "Attack_Up_Floor_To_Air_AttackGrip")
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .94f, time));
        return RecoveryWeight(clipName, time);
    }

    /// <summary>按实际前后状态的片段权重混合姿势位置补偿，供运行时和退出检查共同使用。</summary>
    public static Vector3 BlendedExitOffset(Animator animator) => new Vector3(
        BlendedWeight(animator, (name, time) => ExitOffset(name).x * ExitWeight(name, time)),
        BlendedWeight(animator, (name, time) => ExitOffset(name).y * ExitWeight(name, time)),
        BlendedWeight(animator, (name, time) => ExitOffset(name).z * ExitWeight(name, time)));

    /// <summary>旋风斩关窗后的收势逐渐对齐待机位置；其他攻击及旋转阶段不参与。</summary>
    public static float TornadoExitWeight(string clipName, float time) =>
        clipName == "Tornado_Attack_End_ShoulderRecovery"
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, 1.57f, time)) : 0f;

    /// <summary>待机保持握柄对齐；地面攻击仅在各自最终收势区间启用修正，连招中间各段保持零权重。</summary>
    public static float WristWeight(string clipName, float time)
    {
        if (clipName == "Idle_ShoulderRecovery") return 1f;
        if (clipName != "SingleAttack_ShoulderRecovery") return RecoveryWeight(clipName, time);
        return time < .20f ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / .20f))
            : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.85f, 1.98f, time));
    }

    /// <summary>已校准收势片段的名字和时间范围，只在首次加载时组合资源名。</summary>
    private static readonly Dictionary<string, Vector2> RecoveryWindows = CreateRecoveryWindows();

    /// <summary>从验收使用的招式表生成各自的收势起止时间，单位为片段秒。</summary>
    private static Dictionary<string, Vector2> CreateRecoveryWindows()
    {
        var windows = new Dictionary<string, Vector2>();
        foreach (var move in GroundSingles) windows.Add(move.Id + "_ShoulderRecovery", new(move.RecoveryStart, move.RecoveryEnd));
        foreach (var move in GroundCombos) windows.Add(move.ClipId + "_ShoulderRecovery", new(move.RecoveryStart, move.RecoveryEnd));
        foreach (var move in AirRecoveries) windows.Add(move.Id + "_ShoulderRecovery", new(move.RecoveryStart, move.RecoveryEnd));
        windows.Add("Parry_Counter_Attack", new(1.16f, 1.46f));
        return windows;
    }

    /// <summary>已知收势片段内逐渐靠肩，其他片段保持自己的动作。</summary>
    private static float RecoveryWeight(string name, float time) => RecoveryWindows.TryGetValue(name, out var window)
        ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, time)) : 0f;

    /// <summary>让收势验收使用与普通肩后待机相同的手掌对齐方法。</summary>
    public static void TurnWrist(Transform wrist, Transform middle, Transform blade, float weight)
        => GreatswordShoulderCarry.TurnWrist(wrist, middle, blade, weight);

}
