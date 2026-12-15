using UnityEngine;

/// <summary>校正玩家手上盾牌的外观朝向，消除单手垂臂待机时手腕外倾造成的穿臂，并为共持时的副手留出空间。</summary>
public sealed class ShieldVisualPose : MonoBehaviour
{
    /// <summary>单手未举盾时，盾牌定位点从手腕沿前臂向肘部偏移的距离（米），使盾体与背面皮带落在前臂中段。</summary>
    private const float ForearmStrapDistance = 0.220f;

    /// <summary>单手未举盾时，盾牌定位点沿垂直于前臂的外法线向外偏移的距离（米），为护手、肘甲与肩甲留出间隙。</summary>
    private const float ForearmOutwardClearance = 0.122f;

    /// <summary>持有这面盾的角色武器管理器，用于区分单手持盾和双手共持盾牌。</summary>
    private WeaponManager weapons;

    /// <summary>驱动盾牌挂点及双手的玩家 Animator。</summary>
    private Animator animator;

    /// <summary>当前盾牌是否挂在左手挂点下；false 表示挂在右手挂点下。</summary>
    private bool isLeftHand;

    /// <summary>单手举盾防御层的层索引；不存在时为 -1。</summary>
    private int defenseLayer = -1;

    /// <summary>持盾手的手腕骨骼，用于单手未举盾时计算前臂方向。</summary>
    private Transform handBone;

    /// <summary>持盾手的前臂骨骼（肘关节起点），用于单手未举盾时使盾面平行于前臂。</summary>
    private Transform lowerArmBone;

    /// <summary>共持时另一只手的手掌与手指骨骼数组。</summary>
    private Transform[] supportHand;

    /// <summary>装备放入挂点后，缓存玩家 Animator、单手防御层、持盾前臂骨骼与共持副手骨骼。</summary>
    private void Start()
    {
        weapons = GetComponentInParent<WeaponManager>();
        if (weapons == null || !(weapons.actorManager.actorController is PlayerController))
        {
            enabled = false;
            return;
        }

        animator = GetComponentInParent<Animator>();
        isLeftHand = transform.IsChildOf(weapons.WeaponHandleLeft.transform);
        defenseLayer = animator.GetLayerIndex("Defense");
        handBone = animator.GetBoneTransform(isLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        lowerArmBone = animator.GetBoneTransform(isLeftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);

        HumanBodyBones first = isLeftHand ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
        supportHand = new Transform[16];
        supportHand[0] = animator.GetBoneTransform(isLeftHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        for (int i = 1; i < supportHand.Length; i++)
            supportHand[i] = animator.GetBoneTransform(first + i - 1);
    }

    /// <summary>动画更新后校正盾面。单手地面未举盾时使盾面平行于前臂以避免手腕外折把盾顶压入上臂；攻击使用原挂点转动，伤害碰撞体仍在原挂点上。</summary>
    private void LateUpdate()
    {
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        float upright = IsGuardPose(current) ? 1f : 0f;
        float groundWeight = current.IsName("Ground") ? 1f : 0f;
        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo nextState = animator.GetNextAnimatorStateInfo(0);
            float t = animator.GetAnimatorTransitionInfo(0).normalizedTime;
            upright = Mathf.Lerp(upright, IsGuardPose(nextState) ? 1f : 0f, t);
            groundWeight = Mathf.Lerp(groundWeight, nextState.IsName("Ground") ? 1f : 0f, t);
        }

        bool coHeld = weapons.IsTwoHandShield && weapons.TwoHandSide == (isLeftHand ? "L" : "R");
        float guardWeight = defenseLayer >= 0 ? Mathf.Clamp01(animator.GetLayerWeight(defenseLayer)) : 0f;
        float forearmWeight = coHeld ? 0f : groundWeight * (1f - guardWeight);

        ApplyPose(transform, animator.transform.up, upright, coHeld ? supportHand : null, handBone, lowerArmBone, forearmWeight);
    }

    /// <summary>站地包含上身举盾层；两种挡击都保留正立的盾牌轮廓。</summary>
    private static bool IsGuardPose(AnimatorStateInfo state) =>
        state.IsName("Ground") || state.IsName("Block") || state.IsName("ShieldBlock");

    /// <summary>按原挂点方向校正盾面宽边朝向，并在共持时避让副手手指。</summary>
    internal static void ApplyPose(Transform surface, Vector3 characterUp, float upright, Transform[] supportHand) =>
        ApplyPose(surface, characterUp, upright, supportHand, null, null, 0f);

    /// <summary>单手未举盾时将盾面法线投影到前臂垂直平面并沿前臂定位，随后沿盾面正面轴校正宽边方向，共持时再按副手与盾背距离微调网格。</summary>
    internal static void ApplyPose(
        Transform surface,
        Vector3 characterUp,
        float upright,
        Transform[] supportHand,
        Transform hand,
        Transform lowerArm,
        float forearmWeight)
    {
        Transform mount = surface.parent;
        Vector3 position = mount.position;
        Vector3 front = mount.forward;

        // 单手直剑待机等动画的手腕向外弯折，直接跟随手掌挂点会让前臂高度的盾牌上缘向内倾斜穿入上臂。
        // 未举盾时去掉盾面法线沿前臂方向的分量，并沿实际前臂骨骼定位盾心，举盾或离开Ground时按权重平滑过渡回原挂点。
        if (forearmWeight > 0f && hand != null && lowerArm != null)
        {
            Vector3 forearmAxis = lowerArm.position - hand.position;
            if (forearmAxis.sqrMagnitude > 0.0001f)
            {
                forearmAxis.Normalize();
                Vector3 forearmFront = Vector3.ProjectOnPlane(front, forearmAxis);
                if (forearmFront.sqrMagnitude > 0.0001f)
                {
                    forearmFront.Normalize();
                    Vector3 forearmPosition = hand.position + forearmAxis * ForearmStrapDistance + forearmFront * ForearmOutwardClearance;
                    position = Vector3.Lerp(position, forearmPosition, forearmWeight);
                    front = Vector3.Slerp(front, forearmFront, forearmWeight).normalized;
                }
            }
        }

        Vector3 up = Vector3.ProjectOnPlane(characterUp, front);
        Quaternion rotation = mount.rotation;
        if (upright > 0f && up.sqrMagnitude > 0.001f)
            rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(front, up), upright);

        // 这些尺寸取自当前盾牌网格，在两只手接触的区域给手指预留约一厘米。
        surface.SetPositionAndRotation(position, rotation);
        if (supportHand == null) return;
        float shift = 0f;
        foreach (Transform bone in supportHand)
        {
            if (bone == null) continue;
            Vector3 point = surface.InverseTransformPoint(bone.position);
            if (Mathf.Abs(point.x) < 0.32f && point.y > -0.26f && point.y < 0.36f)
                shift = Mathf.Max(shift, point.z + 0.029f);
        }
        surface.localPosition = Vector3.forward * Mathf.Min(shift, 0.12f);
    }
}
