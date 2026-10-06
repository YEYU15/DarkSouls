using UnityEngine;

public class FSMOnUpdate : StateMachineBehaviour
{
    /// <summary>动画状态每帧更新时，向Animator所在物体及父物体发送的方法名数组。</summary>
    public string[] OnUpdateMessages;

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var msg in OnUpdateMessages)
        {
            animator.SendMessageUpwards(msg);
        }
    }
}
