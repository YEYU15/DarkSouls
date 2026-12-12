using UnityEngine;

/// <summary>校正玩家手上盾牌的外观朝向，并为共持时的副手留出空间。</summary>
public sealed class ShieldVisualPose : MonoBehaviour
{
    /// <summary>持有这面盾的角色，用于区分单手和共持。</summary>
    private WeaponManager weapons;
    /// <summary>驱动盾牌挂点及双手的玩家 Animator。</summary>
    private Animator animator;
    /// <summary>共持时另一只手的手指骨骼和手掌。</summary>
    private Transform[] supportHand;

    /// <summary>装备放入挂点后，缓存玩家和副手骨骼。</summary>
    private void Start()
    {
        weapons = GetComponentInParent<WeaponManager>();
        if (weapons == null || !(weapons.actorManager.actorController is PlayerController))
        {
            enabled = false;
            return;
        }

        animator = GetComponentInParent<Animator>();
        bool left = transform.IsChildOf(weapons.WeaponHandleLeft.transform);
        HumanBodyBones first = left ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
        supportHand = new Transform[16];
        supportHand[0] = animator.GetBoneTransform(left ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        for (int i = 1; i < supportHand.Length; i++)
            supportHand[i] = animator.GetBoneTransform(first + i - 1);
    }

    /// <summary>动画更新后校正盾面。攻击使用原来的盾面转动，伤害碰撞体仍在原挂点上。</summary>
    private void LateUpdate()
    {
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        float upright = IsGuardPose(current) ? 1f : 0f;
        if (animator.IsInTransition(0))
        {
            float next = IsGuardPose(animator.GetNextAnimatorStateInfo(0)) ? 1f : 0f;
            upright = Mathf.Lerp(upright, next, animator.GetAnimatorTransitionInfo(0).normalizedTime);
        }

        bool coHeld = weapons.IsTwoHandShield && weapons.TwoHandSide ==
            (transform.IsChildOf(weapons.WeaponHandleLeft.transform) ? "L" : "R");
        ApplyPose(transform, animator.transform.up, upright, coHeld ? supportHand : null);
    }

    /// <summary>站地包含上身举盾层；两种挡击都保留正立的盾牌轮廓。</summary>
    private static bool IsGuardPose(AnimatorStateInfo state) =>
        state.IsName("Ground") || state.IsName("Block") || state.IsName("ShieldBlock");

    /// <summary>沿盾面的正面轴校正宽边方向，再按副手与盾背的距离微调网格。</summary>
    internal static void ApplyPose(Transform surface, Vector3 characterUp, float upright, Transform[] supportHand)
    {
        Transform mount = surface.parent;
        Vector3 front = mount.forward;
        Vector3 up = Vector3.ProjectOnPlane(characterUp, front);
        Quaternion rotation = mount.rotation;
        if (upright > 0f && up.sqrMagnitude > 0.001f)
            rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(front, up), upright);

        // 这些尺寸取自当前盾牌网格，在两只手接触的区域给手指预留约一厘米。
        surface.SetPositionAndRotation(mount.position, rotation);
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
