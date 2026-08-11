using UnityEngine;

/// <summary>
/// 玩家输入控制脚本
/// 负责读取键盘输入，进行平滑处理，并输出给其他组件（如动画控制器、移动控制）使用
/// </summary>
public class PlayerInput : MonoBehaviour
{
    [Header("按键绑定")]
    public string KeyUp = "w";      // 向前移动按键
    public string KeyDown = "s";    // 向后移动按键
    public string KeyLeft = "a";    // 向左移动按键
    public string KeyRight = "d";   // 向右移动按键

    public string KeyA = "left shift";
    public string KeyB = "j";
    public string KeyC;
    public string KeyD;

    [Header("输出数据 (供其他脚本读取)")]
    // 当前平滑后的前后方向输入值
    public float DirectionForward;
    // 当前平滑后的左右方向输入值
    public float DirectionRight;
    // 输入向量的总长度（用于驱动动画 BlendTree 的速度表现）
    public float DirectionMagnitude;
    // 基于当前物体朝向的世界空间移动方向向量（用于驱动物理或模型位移）
    public Vector3 DirectionVector;

    [Header("输入开关")]
    // 是否允许玩家输入（比如在播放剧情CG、死亡状态时可以设为 false 切断输入）
    public bool inputEnabled = true;
    public bool run;
    public bool jump;

    // 玩家实际按下的目标值 (非 1 即 0 或 -1，没有过渡)
    private float targetDirectionForward;
    private float targetDirectionRight;
    // SmoothDamp 内部使用的当前速度引用（必须存在，由 Unity 内部计算并更新）
    private float velocityForward;
    private float velocityRight;


    void Update()
    {
        // 1. 获取原始按键输入
        targetDirectionForward = (Input.GetKey(KeyUp) ? 1.0f : 0) - (Input.GetKey(KeyDown) ? 1.0f : 0);
        targetDirectionRight = (Input.GetKey(KeyRight) ? 1.0f : 0) - (Input.GetKey(KeyLeft) ? 1.0f : 0);

        // 2. 检查输入是否被禁用
        if (!inputEnabled)
        {
            targetDirectionForward = 0;
            targetDirectionRight = 0;
        }

        // 3. 平滑处理
        DirectionForward = Mathf.SmoothDamp(DirectionForward, targetDirectionForward, ref velocityForward, 0.1f);
        DirectionRight = Mathf.SmoothDamp(DirectionRight, targetDirectionRight, ref velocityRight, 0.1f);

        // 将方形输入区域映射成圆形，避免斜向移动时速度过快
        // 采用新的变量，避免把映射的结果反写回插值变量中
        Vector2 tempOutput = SquareToCircle(new Vector2(DirectionRight, DirectionForward));
        float tempDirectionRight = tempOutput.x;
        float tempDirectionForward = tempOutput.y;

        // 4. 计算输入向量的长度
        DirectionMagnitude = Mathf.Sqrt(tempDirectionForward * tempDirectionForward + tempDirectionRight * tempDirectionRight);

        // 5. 计算最终的世界坐标方向
        DirectionVector = tempDirectionForward * transform.forward + tempDirectionRight * transform.right;

        // Input.GetKey(key)（持续按住）,只要手指没离开键盘，每一帧都会返回 true
        run = Input.GetKey(KeyA);
        // Input.GetKeyDown(key)（瞬间按下）,只在按键被按下去的那一帧返回 true
        jump = Input.GetKeyDown(KeyB);
    }

    // 把方形输入区域映射成半径为 1 的圆形
    private Vector2 SquareToCircle(Vector2 input)
    {
        Vector2 output = Vector2.zero;
        // 将方形内的点映射到单位圆内，且保持方向不变
        output.x = input.x * Mathf.Sqrt(1 - (input.y * input.y) / 2.0f);
        output.y = input.y * Mathf.Sqrt(1 - (input.x * input.x) / 2.0f);

        return output;
    }
}