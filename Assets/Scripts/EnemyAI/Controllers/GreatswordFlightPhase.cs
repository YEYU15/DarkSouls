using UnityEngine;

/// <summary>进入指定动画状态时切换大剑兵的起跳、空中保持或下落。</summary>
public sealed class GreatswordFlightPhase : StateMachineBehaviour
{
    /// <summary>起跳使用正值，保持使用零，下落使用负值。</summary>
    public float verticalSpeed;

    /// <summary>通知大剑兵按当前片段切换刚体竖直运动。</summary>
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        animator.GetComponentInParent<GreatswordEnemyController>().SetFlightPhase(verticalSpeed);
    }
}
