using UnityEngine;

/// <summary>
/// 根骨骼运动（Root Motion）数据同步脚本
/// 
/// 【为何需要此脚本？】
/// 在本项目“父物体统管物理碰撞，子物体负责视觉动画”的层级架构下，
/// 若直接启用 Animator 的 Root Motion，动画产生的位移将仅直接作用于子物体，
/// 导致模型与父物体的碰撞胶囊体产生空间分离。
/// 此脚本的核心作用是充当“数据桥梁”：它拦截了本该作用于子物体的动画位移，
/// 并将其向上转交给父物体的物理控制器统一处理，从而确保物理判定与视觉表现的绝对同步。
/// 注意：此脚本必须挂载于包含 Animator 组件的子物体（视觉模型）上。
/// </summary>
public class RootMotionController : MonoBehaviour
{
    /// <summary>同物体的Animator组件，用于读取动画根运动位移并向父物体转交。</summary>
    private Animator animator;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    /// <summary>
    /// Unity 动画系统内置回调函数（用于接管 Root Motion）
    /// 一旦脚本中声明了此函数，Unity 引擎将停止对该模型的自动位移处理，
    /// 转由开发者在此函数中接管并自定义运动逻辑，从而防止模型与父级物理碰撞体发生脱节。
    /// </summary>
    void OnAnimatorMove()
    {
        // animator.deltaPosition：获取动画片段在当前渲染帧中所产生的根骨骼位移变化量。
        SendMessageUpwards("OnUpdateRootMotion", (object)animator.deltaPosition);
    }
}
