using UnityEngine;

public abstract class UserInputInterface : MonoBehaviour
{
    [Header("角色运动输出信号")]
    // DirectionForward   : 当前平滑后的前后方向输入值
    // DirectionRight     : 当前平滑后的左右方向输入值
    // DirectionMagnitude : 输入向量的总长度 (用于驱动动画 BlendTree 的速度表现)
    // DirectionVector    : 基于当前物体朝向的世界空间移动方向向量 (用于驱动物理或模型位移)
    public float DirectionForward;
    public float DirectionRight;
    public float DirectionMagnitude;
    public Vector3 DirectionVector;

    [Header("视角控制信号")]
    // JForward : 控制摄像机上下的输入值
    // JRight   : 控制摄像机左右的输入值
    public float JForward;
    public float JRight;

    // CameraInputEnabled : 是否启用视角控制输入（键鼠对应鼠标、手柄对应右摇杆）
    public bool CameraInputEnabled = true;

    [Header("玩家操作与状态标记")]
    // inputEnabled : 玩家输入总开关 (剧情CG、死亡等状态时设为 false 切断所有操作)
    // run          : 奔跑按键状态
    // jump         : 跳跃按键状态
    // attack       : 攻击按键状态
    // lockOn       : 锁定按键状态
    public bool inputEnabled = true;
    public bool run;
    public bool jump;
    // public bool attack;
    public bool defense;
    public bool action;
    public bool roll;
    public bool LB;
    public bool LT;
    public bool RB;
    public bool RT;
    public bool lockOn;
    public bool lockOnLongPress;
    // 滚轮向上时 lockOnSwitch > 0，切换到上一个锁定目标；滚轮向下时切换到下一个
    public float lockOnSwitch;

    [Header("锁定切换输入源")]
    // 是否使用右摇杆进行锁定目标切换（手柄输入为 true，键鼠输入为 false）
    public virtual bool UseRightStickLockSwitch => false;

    [Header("平滑过渡缓存 (内部计算使用)")]
    // targetDirectionForward / Right : 玩家实际按下的目标绝对值 (非1即0或-1，无过渡)
    // velocityForward / Right        : SmoothDamp 内部使用的当前速度引用 (由引擎计算更新)
    protected float targetDirectionForward;
    protected float targetDirectionRight;
    protected float velocityForward;
    protected float velocityRight;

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