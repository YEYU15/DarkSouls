using UnityEngine;

/// <summary>持盾但没有举盾时修正对应前臂；右手盾使用左手修正角的镜像。</summary>
public class LeftArmAnimatorFix : MonoBehaviour
{
    /// <summary>左手持盾且没有举盾防御时，对左前臂施加的欧拉角修正。</summary>
    public Vector3 angle;
    /// <summary>同物体的Animator组件，用于读取防御状态并覆盖骨骼旋转。</summary>
    private Animator animator;
    /// <summary>父物体上的角色管理器，用于查询实际持盾的手。</summary>
    private ActorManager actorManager;

    /// <summary>缓存模型和角色组件。</summary>
    void Awake()
    {
        animator = GetComponent<Animator>();
        actorManager = GetComponentInParent<ActorManager>();
    }

    /// <summary>沿用原持盾前臂修正，按实际盾牌所在手选择骨骼。</summary>
    void OnAnimatorIK()
    {
        string side = actorManager.weaponManager.ShieldSide;
        // 新挡击片段已包含持盾前臂姿势，输入在挡击中锁住时也保持原片旋转。
        if (side == null || animator.GetBool("Defense") || animator.GetCurrentAnimatorStateInfo(0).IsName("Block") ||
            animator.GetNextAnimatorStateInfo(0).IsName("Block")) return;
        HumanBodyBones bone = side == "L" ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
        Transform arm = animator.GetBoneTransform(bone);
        Vector3 correction = side == "L" ? angle : new Vector3(angle.x, -angle.y, -angle.z);
        animator.SetBoneLocalRotation(bone, Quaternion.Euler(arm.localEulerAngles + correction));
    }
}
