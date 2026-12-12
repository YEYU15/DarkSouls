using UnityEngine;

/// <summary>
/// 地面检测传感器
/// 玩家分支使用球形投射检测脚下可承重表面，非玩家分支使用 Physics.CheckCapsule 生成跟随角色的隐形胶囊体检测是否接触地面。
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
/// S1已删除Jump -> Roll自动落地翻滚和Fall -> Roll转换。
/// 跳跃或下落接地后返回Ground，本阶段不实现主动落地受身。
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
public class OnGroundSensor : MonoBehaviour
{
    /// <summary>玩家处于已接地状态时向下探测台阶与石板高差的容错距离，单位为米。</summary>
    private const float PlayerGroundedStepDownOffset = 0.18f;

    /// <summary>玩家从空中重新接地时允许的地面距离，单位为米。</summary>
    private const float PlayerLandingOffset = 0.03f;

    /// <summary>玩家脚下探测的起点抬升量，单位为米。</summary>
    private const float PlayerGroundProbeLift = 0.05f;

    /// <summary>从跳跃第18帧起允许转入下落。此时的姿势与Fall开头接近。</summary>
    private const float JumpFallCheckProgress = 18f / 48f;

    /// <summary>当前玩家控制器的完整跳跃路径。旧角色控制器仍使用自己的接地逻辑。</summary>
    private static readonly int PlayerJumpState = Animator.StringToHash("Base Layer.LocalMotion.Jumping.Jump");

    /// <summary>通知玩家 Animator 提前从Jump转入Fall的参数。</summary>
    private static readonly int JumpLongFall = Animator.StringToHash("JumpLongFall");

    /// <summary>判断附近落脚面时，在正常跳跃高度之外允许的落差，单位为米。</summary>
    private const float JumpLandingMargin = 0.10f;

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
    /// <summary>传感器所属的玩家控制器，用于区分贴地移动和从空中落地。</summary>
    private PlayerController playerController;
    /// <summary>传感器所属的角色控制器（同物体或父物体）；非玩家分支直接调用IsGround与IsNotGround，避免每帧使用SendMessageUpwards字符串反射查找。</summary>
    private ActorController actorController;
    /// <summary>Ground层的图层掩码缓存；在Awake中解析一次，避免每次物理更新调用LayerMask.GetMask分配临时字符串数组。</summary>
    private int groundLayerMask;

    /// <summary>读取玩家的竖直速度，确认角色已经开始下降。</summary>
    private Rigidbody playerBody;

    /// <summary>球形接地投射复用缓冲区，避免贴近峡谷陡壁或墓碑侧面时首个陡坡碰撞遮蔽正下方的可行走路面。</summary>
    private readonly RaycastHit[] supportHits = new RaycastHit[16];

    /// <summary>脚底脱离楔入卡死检测复用的碰撞体缓冲区。</summary>
    private readonly Collider[] wedgeColliders = new Collider[12];

    /// <summary>玩家处于空中状态但竖直下落已被脚下实体阻停的持续秒数，超过阈值后自动恢复接地。</summary>
    private float stuckFallTimer;

    /// <summary>缓存检测半径、地面层掩码以及所属的角色控制器与刚体。</summary>
    void Awake()
    {
        // 【核心细节 1：让探测器“变瘦”】
        // 半径减去 0.05f，是为了让隐形探测器比真实的物理胶囊体稍微细一圈。
        // 这样当角色紧贴墙壁摩擦时，只有外层的物理胶囊体会碰到墙壁，内部的探测器碰不到，
        // 从而完美避免了把“垂直墙壁”误判成“地面”的 Bug。
        radius = playerCollider.radius - 0.05f;
        groundLayerMask = LayerMask.GetMask("Ground");
        actorController = GetComponentInParent<ActorController>();
        playerController = playerCollider.GetComponent<PlayerController>();
        playerBody = playerCollider.attachedRigidbody;
    }

    /// <summary>向脚下投射球体并遍历全部命中点，跳过侧面陡坡岩壁后选择最近的可承重地面，必要时用中心射线兜底。</summary>
    private bool HasSupportBelow(PhysicsScene physics, Vector3 origin, float distance, int groundMask, out RaycastHit hit)
    {
        hit = default;
        bool found = false;
        float bestDistance = float.PositiveInfinity;

        int hitCount = physics.SphereCast(
            origin,
            radius,
            -transform.up,
            supportHits,
            distance,
            groundMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidate = supportHits[i];
            if (candidate.collider == null || (playerBody != null && candidate.collider.attachedRigidbody == playerBody))
                continue;
            // 球体起点已与陡壁重叠时 distance 为 0 且法线无效，跳过交给后续候选或中心射线判断。
            if (candidate.distance <= 0f && candidate.point == Vector3.zero)
                continue;
            if (Vector3.Dot(candidate.normal, transform.up) < 0.45f)
                continue;
            if (candidate.distance < bestDistance)
            {
                bestDistance = candidate.distance;
                hit = candidate;
                found = true;
            }
        }

        if (found) return true;

        // 狭窄岩沟或两侧陡石夹角挡住球体边缘时，从脚底中心向下发射细射线确认正下方是否存在可行走地面。
        Vector3 rayOrigin = origin + transform.up * 0.10f;
        float rayDistance = radius + distance + 0.16f;
        if (physics.Raycast(rayOrigin, -transform.up, out RaycastHit centerHit, rayDistance, groundMask, QueryTriggerInteraction.Ignore)
            && (playerBody == null || centerHit.collider.attachedRigidbody != playerBody)
            && Vector3.Dot(centerHit.normal, transform.up) >= 0.45f)
        {
            hit = centerHit;
            return true;
        }

        return false;
    }

    /// <summary>检查玩家是否在空中状态下被岩石夹缝或非地面装饰碰撞体托住脚底而停止竖直下落。</summary>
    private bool HasSolidWedgeUnderFeet(PhysicsScene physics)
    {
        Vector3 footCenter = transform.position + transform.up * (radius * 0.55f);
        int count = physics.OverlapSphere(
            footCenter,
            radius + 0.08f,
            wedgeColliders,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore);

        int playerLayer = playerController.gameObject.layer;
        for (int i = 0; i < count; i++)
        {
            Collider col = wedgeColliders[i];
            if (col == null) continue;
            if (playerBody != null && col.attachedRigidbody == playerBody) continue;
            if (Physics.GetIgnoreLayerCollision(playerLayer, col.gameObject.layer)) continue;
            return true;
        }
        return false;
    }

    /// <summary>根据角色当前是否在空中选择检测距离，同步脚下坡面法线并报告接地结果。</summary>
    void FixedUpdate()
    {
        // 已接地时使用贴地台阶容错距离保持下楼梯与跨石板贴地；玩家在空中时等胶囊底接近地面再恢复接地。
        float probeOffset = offset;
        if (playerController != null)
        {
            Animator animator = playerController.animator;
            bool wasGrounded = animator.GetBool("IsGround");
            probeOffset = wasGrounded ? Mathf.Max(offset, PlayerGroundedStepDownOffset) : Mathf.Min(offset, PlayerLandingOffset);

            float contactDistance = probeOffset + PlayerGroundProbeLift;
            Vector3 origin = transform.position + transform.up * (radius + PlayerGroundProbeLift);
            PhysicsScene physics = gameObject.scene.GetPhysicsScene();
            bool grounded = HasSupportBelow(physics, origin, contactDistance, groundLayerMask, out RaycastHit supportHit);

            // 玩家在山道岩缝、墓碑夹角或非Ground层静态表面上被托住且竖直速度接近零持续超过0.22秒时，维持接地状态避免每0.22秒反复切入下落动作。
            if (!grounded && playerBody != null)
            {
                float verticalSpeed = Vector3.Dot(playerBody.linearVelocity, transform.up);
                if (verticalSpeed > -0.35f && verticalSpeed < 0.20f && HasSolidWedgeUnderFeet(physics))
                {
                    if (!wasGrounded)
                        stuckFallTimer += Time.fixedDeltaTime;
                    if (stuckFallTimer >= 0.22f)
                    {
                        grounded = true;
                        supportHit.normal = transform.up;
                    }
                }
                else
                {
                    stuckFallTimer = 0f;
                }
            }
            else
            {
                stuckFallTimer = 0f;
            }

            playerController.SetGroundSurfaceNormal(grounded ? supportHit.normal : transform.up);

            if (animator.HasState(0, PlayerJumpState))
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                Vector3 velocity = playerBody.linearVelocity;
                float fallSpeed = Vector3.Dot(velocity, transform.up);
                bool checkLongFall = !grounded && !wasGrounded && fallSpeed < 0f &&
                    state.fullPathHash == PlayerJumpState && state.normalizedTime >= JumpFallCheckProgress;
                bool longFall = false;
                if (checkLongFall)
                {
                    float jumpSpeed = playerController.JumpVelocity;
                    float gravity = Mathf.Max(0.01f, -Vector3.Dot(Physics.gravity, transform.up));
                    float timeToLanding = Mathf.Max(0f, (jumpSpeed + fallSpeed) / gravity);
                    float jumpHeight = jumpSpeed * jumpSpeed / (2f * gravity);
                    // 检查按当前速度落到起跳高度时的位置，避免把仍在身后的台边当成落脚点。
                    Vector3 landingProbe = origin + Vector3.ProjectOnPlane(velocity, transform.up) * timeToLanding;
                    longFall = !HasSupportBelow(physics, landingProbe, jumpHeight + JumpLandingMargin + PlayerGroundProbeLift, groundLayerMask, out _);
                }
                animator.SetBool(JumpLongFall, longFall);
            }

            if (grounded) playerController.IsGround();
            else playerController.IsNotGround();
            return;
        }

        // 1. 实时计算检测胶囊体的上下两个球心位置

        // 【核心细节 2：让探测器“往下插”】
        // 底部球心：正常情况下是 transform.up * radius。
        // 减去本次的检测偏移，将检测胶囊体向下移动。
        // 这赋予了角色一定的“脚底容错”，在下楼梯或跑下坡时不会因为瞬间的微小悬空而触发下落动作。
        point1 = transform.position + transform.up * (radius - probeOffset);

        // 顶部球心使用相同偏移，保持胶囊体总高度不变。
        point2 = transform.position + transform.up * (playerCollider.height - probeOffset - radius);

        // 2. 形状投射扫描：使用无托管内存分配的 CheckCapsule 检测是否接触 Ground 层，自动过滤掉角色自身和其他无关物体
        bool isGrounded = Physics.CheckCapsule(point1, point2, radius, groundLayerMask);

        // 3. 判断是否碰到了地面，并直接通知已缓存的角色控制器（ActorController）
        if (actorController == null) return;
        if (isGrounded)
        {
            actorController.IsGround();
        }
        else
        {
            actorController.IsNotGround();
        }
    }
}
