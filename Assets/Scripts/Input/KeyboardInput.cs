using UnityEngine;

/// <summary>
/// 玩家输入控制脚本
/// 负责读取键盘输入，进行平滑处理，并输出给其他组件（如动画控制器、移动控制）使用
/// </summary>
public class KeyboardInput : UserInputInterface
{
    [Header("键盘设置")]
    public string KeyUp = "w";
    public string KeyDown = "s";
    public string KeyLeft = "a";
    public string KeyRight = "d";

    public string KeyA = "space";
    public string KeyB = "mouse 0";
    public string KeyC = "e";
    public string KeyD = "mouse 1";

    [Header("鼠标设置")]
    public bool MouseEnable = true;
    public float MouseSensitivityX = 10.0f;
    public float MouseSensitivityY = 10.0f;

    [Header("黑魂键位")]
    public string KeyLockOn = "q";

    public ButtonClass buttonClassRun = new ButtonClass();
    public ButtonClass buttonClassLockOn = new ButtonClass();

    void Update()
    {
        if (MouseEnable)
        {
            // 取反 Mouse Y，让鼠标上移时镜头向上看
            JForward = -Input.GetAxis("Mouse Y") * MouseSensitivityY;
            JRight = Input.GetAxis("Mouse X") * MouseSensitivityX;
        }
        else
        {
            JForward = 0;
            JRight = 0;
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

        CalculateDirectionMagVec();

        // KeyA 作为 Cross 键：长按跑 / 连按跳 / 短按滚（与手柄一致的黑魂操作逻辑）
        buttonClassRun.Tick(Input.GetKey(KeyA));
        // 按一会才会开始跑, 另外保留惯性, 避免松手马上就停止跑步
        run = (buttonClassRun.IsPressing && !buttonClassRun.IsDelaying) || (run && buttonClassRun.IsExtending);
        // 按两次 run 就跳跃(黑魂操作逻辑)
        jump = buttonClassRun.OnPressed && buttonClassRun.IsExtending;
        // 短按 run 为翻滚
        roll = buttonClassRun.OnReleased && buttonClassRun.IsDelaying;

        action = Input.GetKey(KeyC);

        // 鼠标左键：右手轻击；Shift+鼠标左键：右手重击
        RB = Input.GetKeyDown(KeyB) && !Input.GetKey("left shift");
        RT = Input.GetKey(KeyB) && Input.GetKey("left shift");

        // 鼠标右键：左手轻击/防御；Shift+鼠标右键：左手重击/战技架势
        LB = Input.GetKeyDown(KeyD) && !Input.GetKey("left shift");
        LT = Input.GetKey(KeyD) && Input.GetKey("left shift");
        defense = Input.GetKey(KeyD) && !Input.GetKey("left shift");

        // Q 键：短按切换锁定目标，长按取消锁定
        buttonClassLockOn.Tick(Input.GetKey(KeyLockOn));
        lockOn = buttonClassLockOn.OnPressed;
        lockOnLongPress = buttonClassLockOn.OnLongPress;

        // 鼠标滚轮：在锁定目标间切换
        lockOnSwitch = Input.GetAxis("Mouse ScrollWheel");
    }
}