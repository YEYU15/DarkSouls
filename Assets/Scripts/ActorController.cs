using UnityEditor;
using UnityEngine;

/// <summary>
/// 角色控制器脚本
/// 负责将 PlayerInput（玩家输入）的数据传递给角色的动画和模型，控制最终的视觉表现
/// </summary>
public class ActorController : MonoBehaviour
{
    // 玩家的视觉模型（通常作为当前物体的子物体，只负责显示和播放动画）
    public GameObject PlayerModel;
    public float MoveSpeed = 3.0f;
    public float RunSpeedMultiplier = 2.0f;
    public float JumpVelocity = 3.0f;
    public float RollVelocity = 3.0f;
    public float BackJumpVelocity = 3.0f;

    // 负责处理玩家输入的脚本组件
    public PlayerInput PI;

    // 动画控制器，用于驱动角色走、跑、待机等动画
    [SerializeField]
    private Animator animator;
    private Rigidbody playerRigidbody;
    private Vector3 moveSpeedVector;
    // 跳跃、翻滚时的推力向量（用于施加一个向上的力，模拟跳跃、翻滚效果）
    private Vector3 thrustVector;

    // 锁死角色在空中的水平移动方向和速度（禁止空中转向/禁止空中控制）
    private bool isJumping = false;

    void Awake()
    {
        // 获取挂载在当前 GameObject 上的 PlayerInput 组件
        PI = GetComponent<PlayerInput>();

        // 从子物体 PlayerModel 上获取 Animator 动画组件
        animator = PlayerModel.GetComponent<Animator>();
        playerRigidbody = GetComponent<Rigidbody>();
    }

    void Update()
    {
        // 1. 动画状态控制 
        // 传递给 Animator 的 "Forward" 参数，用于驱动 BlendTree 
        // 计算目标速度值
        float targetSpeed = PI.DirectionMagnitude * (PI.run ? RunSpeedMultiplier : 1.0f);
        // 将当前速度向目标速度进行线性插值，并设置到动画器
        animator.SetFloat("Forward", Mathf.Lerp(animator.GetFloat("Forward"), targetSpeed, 2 * Time.deltaTime));

        // 空中速度较快时翻滚
        if (playerRigidbody.linearVelocity.magnitude > 5.0f)
        {
            animator.SetTrigger("Roll");
        }

        if (PI.jump)
        {
            animator.SetTrigger("Jump");
        }

        // 2. 模型朝向控制 
        // 防止输入为 0 时 Vector3.zero 导致 Unity 警告
        if (PI.DirectionMagnitude > 0.01f)
        {
            // 在两个方向向量之间，沿着球面最短路径进行插值，使旋转过渡更自然
            Vector3 targetForward = Vector3.Slerp(PlayerModel.transform.forward, PI.DirectionVector, 2 * Time.deltaTime);
            PlayerModel.transform.forward = targetForward;
        }
        // 只有当角色在地面（未跳跃）时，才允许玩家的摇杆/按键输入实时改变速度
        // 如果没有 isJumping ，跳跃时速度会被赋值为0
        if (isJumping == false)
        {
            // 实时计算最终的移动速度向量：
            // 输入方向向量 (含平滑进度) * 基础步速 * (若正在按住奔跑键则乘以奔跑倍率，否则乘 1 保持原速)
            moveSpeedVector = PI.DirectionVector * MoveSpeed * (PI.run ? RunSpeedMultiplier : 1.0f);
        }
    }

    void FixedUpdate()
    {
        // 直接设置刚体的速度，改变水平移动，同时加上跳跃时的推力向量
        playerRigidbody.linearVelocity = new Vector3(moveSpeedVector.x, playerRigidbody.linearVelocity.y, moveSpeedVector.z) + thrustVector;
        // 推力向量只在一帧内生效，下一帧就清零
        thrustVector = Vector3.zero;
    }

    // Message 处理模块
    public void OnJumpEnter()
    {
        PI.inputEnabled = false;
        isJumping = true;
        thrustVector = new Vector3(0, JumpVelocity, 0);
    }

    public void OnRollEnter()
    {
        PI.inputEnabled = false;
        isJumping = true;
        thrustVector = new Vector3(0, RollVelocity, 0);
    }

    public void OnJBackJumpEnter()
    {
        PI.inputEnabled = false;
        isJumping = true;
        thrustVector = PlayerModel.transform.forward * -BackJumpVelocity;
    }

    public void IsGround()
    {
        animator.SetBool("IsGround", true);
    }

    public void IsNotGround()
    {
        animator.SetBool("IsGround", false);
    }

    // 挂载在 Animator 的 Ground 状态的 FSMOnEnter 上
    // 无论是从 Jump 直接落地，还是从 Fall 落地，只要脚踩实了地面就会触发
    public void OnGroundEnter()
    {
        // 1. 恢复玩家的摇杆/键盘输入，让 PlayerInput 重新开始计算方向进度
        PI.inputEnabled = true;
        // 2. 解除空中移动锁（把 isJumping 当作“空中状态”的标志位）
        isJumping = false;
    }

    // 挂载在 Animator 的 Fall 状态的 FSMOnEnter 上
    // 触发场景：1. 跳跃达到最高点转为下落； 2. 没有按跳跃键，直接从悬崖/边缘跑出去（走下平台）
    public void OnFallEnter()
    {
        // 1. 禁用玩家输入，切断空中变向
        PI.inputEnabled = false;
        // 2. 开启空中移动锁
        // 核心作用：避免玩家跑下平台马上松开按键，因为离开了地面导致移动逻辑被切断而出现“垂直掉落”。
        isJumping = true;
    }

    // 旧的情况下 Jump -> Fall 会调用这个函数把水平速度清0，故删除，采用 OnGroundEnter 来判断
    /*public void OnJumpExit()
    {
        PI.inputEnabled = true;
        isJumping = false;
    }*/
}