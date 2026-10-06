using UnityEngine;

/// <summary>
/// 交互物体控制器
/// 用于宝箱、拉杆等不需要完整角色逻辑的环境交互对象
/// </summary>
public class InteractiveObjectController : MonoBehaviour
{
    /// <summary>
    /// Timeline 中物体动画轨道要绑定的 Animator
    /// </summary>
    [Header("交互动画")]
    public Animator animator;

    /// <summary>
    /// 通过 Animator 设置 Lock 状态，供 Timeline 的脚本轨道调用
    /// </summary>
    public void LockUnLockActorController(bool value)
    {
        if (animator != null)
        {
            animator.SetBool("Lock", value);
        }
    }
}
