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

    /// <summary>SceneChestSave.Restore在读档时调用；直接把宝箱Animator放到Open状态末尾并更新外观，不播放开箱Timeline，因此不会触发奖励回调。</summary>
    public void RestoreOpenedChest()
    {
        animator.SetBool("Lock", false);
        animator.Play("Base Layer.Open", 0, 1f);
        animator.Update(0f);
    }

    /// <summary>SaveGameManager读档时调用；拉杆沿用TreasureBox状态机，Open状态被替换成LeverOff，直接显示拉动后的姿态，不播放交互Timeline。</summary>
    public void RestoreActivatedLever()
    {
        animator.SetBool("Lock", false);
        animator.Play("Base Layer.Open", 0, 1f);
        animator.Update(0f);
    }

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
