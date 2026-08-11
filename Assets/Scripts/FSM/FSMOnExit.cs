using UnityEngine;
// 挂载于 animator 的 Jump 状态上，进入该状态时会调用 OnJumpEnter ，退出该状态时会调用 OnJumpExit
// 这里暂时不需要了，由 FSMOnEnter 的 OnGroundEnter 接手
public class FSMOnExit : StateMachineBehaviour
{
    public string[] OnExitMessages = new string[] { "OnJumpExit" };

    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var message in OnExitMessages)
        {
            animator.gameObject.SendMessageUpwards(message);
        }
    }
}
