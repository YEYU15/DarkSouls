using UnityEngine;

public class LeftArmAnimatorFix : MonoBehaviour
{
    /// <summary>左手持盾且没有举盾防御时，对左前臂施加的欧拉角修正。</summary>
    public Vector3 angle;
    /// <summary>同物体的Animator组件，用于读取防御状态并覆盖骨骼旋转。</summary>
    private Animator animator;
    /// <summary>父物体上的角色控制器，用于判断左手是否持盾。</summary>
    private ActorController actorController;

    void Awake()
    {
        animator = GetComponent<Animator>();
        actorController = GetComponentInParent<ActorController>();
    }

    void OnAnimatorIK()
    {
        if (actorController.leftIsShield)
        {
            if (animator.GetBool("Defense") == false)
            {
                Transform leftLowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                leftLowerArm.localEulerAngles += angle;
                // 这一行的作用是强行覆写 , 否则不起作用 , 仍会按照原来的动作
                animator.SetBoneLocalRotation(HumanBodyBones.LeftLowerArm, (Quaternion.Euler(leftLowerArm.localEulerAngles)));
            }
        }
    }
}
