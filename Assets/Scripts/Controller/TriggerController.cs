using UnityEngine;

public class TriggerController : MonoBehaviour
{
    /// <summary>同物体的Animator组件，用于重置指定的动画触发器。</summary>
    private Animator animator;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void ResetTrigger(string triggerName)
    {
        // 清空累计的 Attack , 只有攻击的后半段才可以继续连段
        animator.ResetTrigger(triggerName);
    }
}
