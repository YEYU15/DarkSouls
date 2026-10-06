using UnityEngine;

/// <summary>
/// 地面检测传感器
/// 使用 Physics.OverlapCapsule 生成一个跟随角色的隐形胶囊体，用于精准检测是否接触地面。
/// 
/// 【💡 关联 Animator 状态机连线逻辑说明】
/// 在动画状态机中，通常有以下几条关键的连线配合此脚本工作：
/// 
/// 路径 1：Jump -> Ground (提前落地)
/// - 触发条件：IsGround == true
/// - 设置：取消 Has Exit Time，优先级第一位。
/// 如果勾选了 Has Exit Time，当角色跳到一个比较高的台子上时，脚已经碰到台子了（IsGround 变成了 true），但系统依然会强行等待跳跃动画播完
/// - 作用：当角色向高台跳跃时，可能动画还没播完脚就碰到了台子，此时必须立刻打断跳跃动作进入落地。
/// 
/// 路径 2：Jump -> Fall (自然下落)
/// - 触发条件：无 
/// - 设置：勾选 Has Exit Time，优先级在第二位。并且 Interruption Source 设置为 Current State。
/// - 作用：这是正常跳跃的“默认后路”，上升动作播完后自然过渡到下落。
///   【高阶设置作用】：开启 Current State 中断意味着，在 Jump 动画向 Fall 动画进行混合过渡（Blend）的那零点几秒内，如果角色突然碰到了高台（满足了路径 1 的条件），系统能瞬间斩断这个混合过程，强行执行 Jump -> Ground，完美解决极限跳跃时的“延迟落地”问题。
///
/// 路径 3：Fall -> Ground (真正触地)
/// - 触发条件：IsGround == true
/// - 设置：取消勾选 Has Exit Time。
/// - 作用：角色在空中下落时，通过本脚本检测到脚底碰到 Ground 层，瞬间触发落地动作，并解锁 ActorController 中的空中水平移动锁定。
/// 
/// 路径 4：Fall -> Roll (落地受身翻滚 / 缓冲)
/// - 触发条件：Roll 触发器 (Trigger)
/// - 设置：取消勾选 Has Exit Time，优先级高于 Fall -> Ground。
/// - 作用：速度较快时翻滚。
/// 
/// 针对翻滚动画的 Inspector -> Animation -> Root Transform Position (Y) 设置：
/// 必须将 [Based Upon] 设置为 -> Original
/// - 为什么选 Original：
///   Original 强制要求 Unity 使用动画师在 3D 软件中设定的原始 Root 骨骼作为对齐基准（通常是稳稳贴在地面上的）。
///   这样可以无视身体和脚的翻滚扭曲，确保角色在执行翻滚时，能贴紧地面。
/// 
/// 【💡 动画资产导入设置备忘录：BackJump (后撤步/闪避) 动画】
/// 
/// 针对该动画的 Inspector -> Animation 导入设置，已进行了高阶动作游戏优化：
/// 
/// 1. Root Transform Rotation (旋转) ---------------------------------------
///    - [☑️ Bake Into Pose]: 已勾选（烘焙到姿势）
///    - [作用]: 剥夺动画对角色朝向的控制权。无视动作中的身体扭动，确保角色的逻辑
///              朝向（transform.forward）100% 听从 C# 代码指挥，防止落地时方向锁死或错乱。
/// 
/// 2. Root Transform Position (Y) (垂直位移) -------------------------------
///    - [☑️ Bake Into Pose]: 已勾选（烘焙到姿势）
///    - [Based Upon]: 必须设置为 -> Original
///    - [作用]: 剥夺动画对垂直高度的控制权。Unity 将完全忽略动作中双脚腾空或身体蜷缩
///              带来的重心变化，强制使用美术师在软件中定死在地面原点的 Root 骨骼。
///              这能确保在后撤步全过程中，物理胶囊体底盘死死【贴紧地面】，彻底杜绝穿模和画面抖动。
/// 
/// 3. Root Transform Position (XZ) (水平位移) ------------------------------
///    - [🔲 Bake Into Pose]: 未勾选（不烘焙，需开启 Apply Root Motion）
///    - [Based Upon]: 必须设置为 -> Original
///    - [作用]: 激活 Root Motion（根运动）。将后撤步的水平位移控制权完全交给动画本身。
///              C# 代码通过读取 Curves 曲线 "BackJumpVelocity"（最小值 -3）来驱动 moveSpeedVector。
///              利用向量乘法（正前方 * 负数速度 = 完美正后方），实现带有“爆发后跃 -> 减速缓冲 -> 稳稳站住”
///              的、由美术精雕细琢的 3A 级丝滑闪避手感。
/// </summary>
/// </summary>
public class OnGroundSensor : MonoBehaviour
{
    /// <summary>角色的物理胶囊体；地面传感器读取它的半径和高度。</summary>
    [Tooltip("角色的物理胶囊体，用于同步获取检测半径和高度")]
    public CapsuleCollider playerCollider;

    /// <summary>地面检测胶囊体的向下偏移量，用于提高贴地检测的容错。</summary>
    [Tooltip("向下偏移量，建议值 0.1~0.2。用于把检测器深插进地下，解决下坡悬空和贴地判定狂闪的问题")]
    public float offset = 0.1f;

    /// <summary>地面检测胶囊体的底部球心，使用世界坐标。</summary>
    private Vector3 point1;
    /// <summary>地面检测胶囊体的顶部球心，使用世界坐标。</summary>
    private Vector3 point2;
    /// <summary>检测胶囊体的实际半径</summary>
    private float radius;

    void Awake()
    {
        // 【核心细节 1：让探测器“变瘦”】
        // 半径减去 0.05f，是为了让隐形探测器比真实的物理胶囊体稍微细一圈。
        // 这样当角色紧贴墙壁摩擦时，只有外层的物理胶囊体会碰到墙壁，内部的探测器碰不到，
        // 从而完美避免了把“垂直墙壁”误判成“地面”的 Bug。
        radius = playerCollider.radius - 0.05f;
    }

    void FixedUpdate()
    {
        // 1. 实时计算检测胶囊体的上下两个球心位置

        // 【核心细节 2：让探测器“往下插”】
        // 底部球心：正常情况下是 transform.up * radius。
        // 这里减去 offset，相当于把整个隐形胶囊体强行往下拽了一段距离，使其深插进地下。
        // 这赋予了角色一定的“脚底容错”，在下楼梯或跑下坡时不会因为瞬间的微小悬空而触发下落动作。
        point1 = transform.position + transform.up * (radius - offset);

        // 顶部球心：同理，整体往下偏移 offset 的距离，保持胶囊体总高度不变
        point2 = transform.position + transform.up * (playerCollider.height - offset - radius);

        // 2. 形状投射扫描：生成隐形胶囊体，且【仅检测 Ground 层】，自动过滤掉玩家自身和其他无关物体
        Collider[] colliders = Physics.OverlapCapsule(point1, point2, radius, LayerMask.GetMask("Ground"));

        // 3. 判断是否碰到了地面，并向父级（ActorController）发送消息
        if (colliders.Length > 0)
        {
            // 如果数组里有东西，说明碰到了地面
            // SendMessageUpwards 会在当前物体及所有父物体上寻找名为 "IsGround" 的方法并执行
            SendMessageUpwards("IsGround");
        }
        else
        {
            // 如果数组为空，说明在半空中（且距离地面的高度已经超过了 offset 容错值）
            SendMessageUpwards("IsNotGround");
        }
    }
}
