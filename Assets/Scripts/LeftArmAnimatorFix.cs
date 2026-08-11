using UnityEngine;

public class LeftArmAnimatorFix : MonoBehaviour
{
    public Vector3 angle;
    private Animator animator;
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
