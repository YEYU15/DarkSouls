using UnityEngine;
// 挂载于 animator 的 Jump 状态上，进入该状态时会调用 OnJumpEnter ，退出该状态时会调用 OnJumpExit
// 挂载于 animator 的 Ground 状态上，进入该状态时会调用 OnGroundEnter
// 挂载于 animator 的 Roll 状态上，进入该状态时会调用 OnRollEnter
public class FSMOnEnter : StateMachineBehaviour
{
    /// <summary>这里不同模块初始化的内容不同</summary>
    public string[] OnEnterMessages = new string[] { "OnJumpEnter" };
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var message in OnEnterMessages)
        {
            animator.gameObject.SendMessageUpwards(message);
        }
    }
}
