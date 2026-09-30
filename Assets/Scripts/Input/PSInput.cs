using UnityEngine;

public class PSInput : UserInputInterface
{
    [Header("手柄设置")]
    public string AxisX = "PSLSHorizontal";
    public string AxisY = "PSLSVertical";
    public string AxisJX = "PSRSHorizontal";
    public string AxisJY = "PSRSVertical";
    public string Square = "Square";
    public string Cross = "Cross";
    public string Circle = "Circle";
    public string Triangle = "Triangle";
    public string R1 = "R1";
    public string R2 = "R2";
    public string R3 = "R3";
    public string L1 = "L1";
    public string L2 = "L2";
    public string L3 = "L3";


    public ButtonClass buttonClassRun = new ButtonClass();
    public ButtonClass buttonClassLockOn = new ButtonClass();

    // 手柄使用右摇杆切换锁定目标
    public override bool UseRightStickLockSwitch => true;

    void Update()
    {
        if (CameraInputEnabled)
        {
            JForward = Input.GetAxis(AxisJY);
            JRight = Input.GetAxis(AxisJX);
        }
        else
        {
            JForward = 0;
            JRight = 0;
        }

        // 1. 获取原始按键输入
        targetDirectionForward = Input.GetAxis(AxisY);
        targetDirectionRight = Input.GetAxis(AxisX);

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

        buttonClassRun.Tick(Input.GetButton(Cross));
        // 判断是否成功触发“双击”（在第一次松开的缓冲时间内，再次按下了按键）
        // print(buttonClassRun.IsExtending && buttonClassRun.OnPressed);

        // run = Input.GetButton(Cross);
        // 按一会才会开始跑, 另外保留惯性, 避免松手马上就停止跑步, 参考图为按键波形图中 IsPressing + IsDelaying延迟后的部分 + IsExtending
        // 后半段的判断条件是避免短按松手后角色会跑一会 IsExtending = 0.15s
        run = (buttonClassRun.IsPressing && !buttonClassRun.IsDelaying) || (run && buttonClassRun.IsExtending);
        // 按两次 run 就跳跃(黑魂操作逻辑)
        jump = buttonClassRun.OnPressed && buttonClassRun.IsExtending;
        // 短按 run 为翻滚
        roll = buttonClassRun.OnReleased && buttonClassRun.IsDelaying;
        // 这里得注释掉, 不然会影响跳跃的逻辑
        // jump = Input.GetButtonDown(Circle);

        action = Input.GetButton(Triangle);
        RB = Input.GetButtonDown(R1);
        RT = Input.GetButton(R2);
        LB = Input.GetButtonDown(L1);
        LT = Input.GetButton(L2);
        defense = Input.GetButton(L1);

        // R3 短按锁定，长按取消锁定
        buttonClassLockOn.Tick(Input.GetButton(R3));
        lockOn = buttonClassLockOn.OnPressed;
        lockOnLongPress = buttonClassLockOn.OnLongPress;
    }
}
