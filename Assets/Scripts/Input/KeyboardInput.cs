using UnityEngine;

/// <summary>
/// 玩家输入控制脚本
/// 负责读取键盘输入，进行平滑处理，并输出给其他组件（如动画控制器、移动控制）使用
/// </summary>
public class KeyboardInput : UserInput
{
    [Header("键盘设置")]
    public string KeyUp = "w";
    public string KeyDown = "s";
    public string KeyLeft = "a";
    public string KeyRight = "d";

    public string KeyA = "left shift";
    public string KeyB = "j";
    public string KeyC = "k";
    public string KeyD = "l";

    public string KeyJUp = "up";
    public string KeyJDown = "down";
    public string KeyJLeft = "left";
    public string KeyJRight = "right";

    [Header("鼠标设置")]
    public bool MouseEnable = false;
    public float MouseSensitivityX = 1.5f;
    public float MouseSensitivityY = 1.0f;

    void Update()
    {
        if (MouseEnable == true)
        {
            JForward = Input.GetAxis("Mouse Y") * MouseSensitivityY;
            JRight = Input.GetAxis("Mouse X") * MouseSensitivityX;
        }
        else
        {
            JForward = (Input.GetKey(KeyJUp) ? 1.0f : 0) - (Input.GetKey(KeyJDown) ? 1.0f : 0);
            JRight = (Input.GetKey(KeyJRight) ? 1.0f : 0) - (Input.GetKey(KeyJLeft) ? 1.0f : 0);
        }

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
        // attack = Input.GetKeyDown(KeyC);
        defense = Input.GetKey(KeyD);
    }
}