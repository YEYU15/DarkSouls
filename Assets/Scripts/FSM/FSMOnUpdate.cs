using UnityEngine;

public class FSMOnUpdate : StateMachineBehaviour
{
    public string[] OnUpdateMessages;

    override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        foreach (var msg in OnUpdateMessages)
        {
            animator.SendMessageUpwards(msg);
        }
    }
}
