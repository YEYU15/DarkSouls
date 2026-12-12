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
[DefaultExecutionOrder(100)]
public class RootMotionController : MonoBehaviour
{
    /// <summary>同物体的Animator组件，用于读取动画根运动位移并向父物体转交。</summary>
    private Animator animator;
    /// <summary>缓存父物体上的角色控制器，用于每动画帧直接传递 Vector3 根位移，避免装箱与 SendMessageUpwards 字符串反射。</summary>
    private ActorController actorController;

    /// <summary>只有玩家模型使用随朝向变化开关的脚部稳定。</summary>
    private bool usePlayerFootStability;
    /// <summary>大剑兵使用右手逆向运动学协调刺击握姿，其余模型沿用动画。</summary>
    private GreatswordEnemyController greatsword;

    /// <summary>上一次动画更新时模型的世界水平朝向。</summary>
    private float lastAnimatedYaw;

    /// <summary>缓存Animator与父级角色控制器，并为玩家记录初始朝向和开启脚部稳定。</summary>
    void Awake()
    {
        animator = GetComponent<Animator>();
        actorController = GetComponentInParent<ActorController>();
        greatsword = actorController as GreatswordEnemyController;
        usePlayerFootStability = actorController is PlayerController;
        if (usePlayerFootStability)
        {
            lastAnimatedYaw = transform.eulerAngles.y;
            animator.stabilizeFeet = true;
        }
    }

    /// <summary>基础层开始求解手臂前，让大剑兵设置本次砸地或刺击的手部目标。</summary>
    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex == 0 && greatsword != null) greatsword.AlignAttackHand();
    }

    /// <summary>镜头处理完锁定转向后，固定步Animator开始计算姿势前，根据模型朝向决定是否稳定双脚。</summary>
    private void FixedUpdate()
    {
        if (!usePlayerFootStability) return;

        // 模型转身时先让双脚跟着整个骨架旋转。停转后等当前混合结束，再为后续混合恢复脚部稳定。
        float turn = Mathf.DeltaAngle(lastAnimatedYaw, transform.eulerAngles.y);
        if (Mathf.Abs(turn) >= 0.01f)
            animator.stabilizeFeet = false;
        else if (!animator.stabilizeFeet && !animator.IsInTransition(0))
            animator.stabilizeFeet = true;
    }

    /// <summary>
    /// Unity 动画系统内置回调函数（用于接管 Root Motion）
    /// 一旦脚本中声明了此函数，Unity 引擎将停止对该模型的自动位移处理，
    /// 转由开发者在此函数中接管并自定义运动逻辑，从而防止模型与父级物理碰撞体发生脱节。
    /// </summary>
    void OnAnimatorMove()
    {
        if (usePlayerFootStability) lastAnimatedYaw = transform.eulerAngles.y;
        // animator.deltaPosition：获取动画片段在当前渲染帧中所产生的根骨骼位移变化量；直接传 Vector3 消除装箱与反射。
        if (actorController != null) actorController.OnUpdateRootMotion(animator.deltaPosition);
    }
}
