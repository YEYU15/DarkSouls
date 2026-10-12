using UnityEngine;

/// <summary>玩家和敌人共用的角色方向、动作请求与输入开关；玩家视角、锁定、交互和背包输入另放在PlayerInputInterface中。</summary>
public abstract class UserInputInterface : MonoBehaviour
{
    /// <summary>相对角色根物体的前后方向输入；玩家输入经过平滑，敌人输入由追击方向计算。</summary>
    [Header("角色运动输出信号")]
    public float DirectionForward;
    /// <summary>相对角色根物体的左右方向输入；玩家输入经过平滑，敌人输入由追击方向计算。</summary>
    public float DirectionRight;
    /// <summary>输入向量的总长度 (用于驱动动画 BlendTree 的速度表现)</summary>
    public float DirectionMagnitude;
    /// <summary>世界空间移动方向向量；玩家从方向按键或摇杆计算，敌人直接输出指向目标的方向，用于驱动角色移动。</summary>
    public Vector3 DirectionVector;

    /// <summary>普通角色动作的输入开关；玩家关闭此开关时仍可传递背包开合请求，敌人关闭时不更新行为判断。</summary>
    [Header("角色动作输入")]
    public bool inputEnabled = true;
    /// <summary>奔跑按键状态</summary>
    public bool run;
    /// <summary>跳跃按键状态</summary>
    public bool jump;
    // public bool attack;
    /// <summary>输入源输出的持续防御信号，不表示防御动画已经生效。</summary>
    public bool defense;
    /// <summary>输入源输出的单帧翻滚请求，角色控制器根据当前状态决定是否执行。</summary>
    public bool roll;
    /// <summary>左手轻攻击的单帧请求；键盘默认鼠标右键，手柄默认L1。</summary>
    public bool LB;
    /// <summary>左手重攻击的持续输入；键盘默认Shift加鼠标右键，手柄默认L2。</summary>
    public bool LT;
    /// <summary>右手轻攻击的单帧请求；键盘默认鼠标左键，手柄默认R1。</summary>
    public bool RB;
    /// <summary>右手重攻击的持续输入；键盘默认Shift加鼠标左键，手柄默认R2。</summary>
    public bool RT;

    // 把方形输入区域映射成半径为 1 的圆形
    protected Vector2 SquareToCircle(Vector2 input)
    {
        Vector2 output = Vector2.zero;
        // 将方形内的点映射到单位圆内，且保持方向不变
        output.x = input.x * Mathf.Sqrt(1 - (input.y * input.y) / 2.0f);
        output.y = input.y * Mathf.Sqrt(1 - (input.x * input.x) / 2.0f);

        return output;
    }

    protected void CalculateDirectionMagVec()
    {
        // 将方形输入区域映射成圆形，避免斜向移动时速度过快
        // 采用新的变量，避免把映射的结果反写回插值变量中
        Vector2 tempOutput = SquareToCircle(new Vector2(DirectionRight, DirectionForward));
        float tempDirectionRight = tempOutput.x;
        float tempDirectionForward = tempOutput.y;

        // 计算输入向量的长度
        DirectionMagnitude = Mathf.Sqrt(tempDirectionForward * tempDirectionForward + tempDirectionRight * tempDirectionRight);

        // 计算最终的世界坐标方向
        DirectionVector = tempDirectionForward * transform.forward + tempDirectionRight * transform.right;
    }
}
