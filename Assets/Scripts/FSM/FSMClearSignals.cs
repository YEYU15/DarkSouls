using UnityEngine;

public class FSMClearSignals : StateMachineBehaviour
{
    public string[] ClearAtEnter = new string[] { "Jump" };
    public string[] ClearAtExit;
    // OnStateEnter (进入状态时触发)
    // 当角色刚刚开始过渡到这个动画状态时，Unity 会自动调用这个方法，避免 Jump 两次
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var signal in ClearAtEnter)
        {
            animator.ResetTrigger(signal);
        }
    }

    // OnStateExit is called when a transition ends and the state machine finishes evaluating this state
    override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var signal in ClearAtExit)
        {
            animator.ResetTrigger(signal);
        }
    }
}
