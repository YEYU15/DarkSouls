using UnityEngine;

public class PSInput : UserInputInterface
{
    [Header("手柄设置")]
    public string AxisX = "PSLSHorizontal";
    public string AxisY = "PSLSVertical";
    public string AxisJX = "PSRSHorizontal";
    public string AxisJY = "PSRSVertical";
    public string AxisDPadX = "PSDPadHorizontal";
    public string AxisDPadY = "PSDPadVertical";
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

    [Header("交互与随身包（默认长按0.3秒）")]
    public ButtonClass buttonClassAction = new ButtonClass();
    private bool interactionChordUsed;
    private bool ignoreInteractionUntilRelease;

    // 十字键在当前项目中是轴，不是四个独立Button；记录原始方向，自己判断按下沿。
    private const float DPadPressThreshold = 0.5f;
    private bool previousDPadLeft;
    private bool previousDPadRight;
    private bool previousDPadUp;
    private bool previousDPadDown;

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

        RB = Input.GetButtonDown(R1);
        RT = Input.GetButton(R2);
        LB = Input.GetButtonDown(L1);
        LT = Input.GetButton(L2);
        defense = Input.GetButton(L1);

        // R3 短按锁定，长按取消锁定
        buttonClassLockOn.Tick(Input.GetButton(R3));
        lockOn = buttonClassLockOn.OnPressed;
        lockOnLongPress = buttonClassLockOn.OnLongPress;

        ReadInventoryRequests();
    }

    /// <summary>方向轴按下沿分流到普通切换或长按随身包；短按Triangle松开时交互。</summary>
    private void ReadInventoryRequests()
    {
        float dpadX = Input.GetAxis(AxisDPadX);
        float dpadY = Input.GetAxis(AxisDPadY);
        bool left = dpadX <= -DPadPressThreshold;
        bool right = dpadX >= DPadPressThreshold;
        bool up = dpadY >= DPadPressThreshold;
        bool down = dpadY <= -DPadPressThreshold;
        bool leftPressed = left && !previousDPadLeft;
        bool rightPressed = right && !previousDPadRight;
        bool upPressed = up && !previousDPadUp;
        bool downPressed = down && !previousDPadDown;

        buttonClassAction.Tick(Input.GetButton(Triangle), Time.unscaledDeltaTime);
        bool modifierHeld = buttonClassAction.IsPressing;
        if (buttonClassAction.OnPressed) interactionChordUsed = false;
        PouchMode = !ignoreInteractionUntilRelease && modifierHeld && !buttonClassAction.IsDelaying;
        if (modifierHeld && (left || right || up || down || PouchMode)) interactionChordUsed = true;
        action = !ignoreInteractionUntilRelease && buttonClassAction.OnReleased &&
            buttonClassAction.IsDelaying && !interactionChordUsed;
        if (!modifierHeld) ignoreInteractionUntilRelease = false;

        // 只有“这一帧有、上一帧没有”才是新按下；按住Triangle时屏蔽普通切换。
        // 只有当十字键左方向新按下，并且 Triangle 键没有按住时，才生成一次“切换左手武器/盾牌”的请求。
        SwitchLeftHandRequest = leftPressed && !modifierHeld;
        SwitchRightHandRequest = rightPressed && !modifierHeld;
        SwitchSpellRequest = upPressed && !modifierHeld;
        QuickbarCycleRequest = downPressed && !modifierHeld;
        QuickbarUseRequest = Input.GetButtonDown(Square);

        // 上1、下2、左3、右4；另外两格不分配方向快捷键。
        pouchUse1 = PouchMode && upPressed;
        pouchUse2 = PouchMode && downPressed;
        pouchUse3 = PouchMode && leftPressed;
        pouchUse4 = PouchMode && rightPressed;
        pouchUse5 = false;
        pouchUse6 = false;

        // 屏蔽期间也更新原始状态，避免松开Triangle时冒出一次假方向请求。
        previousDPadLeft = left;
        previousDPadRight = right;
        previousDPadUp = up;
        previousDPadDown = down;
    }

    /// <summary>停用后等待Triangle松开再接受新交互，不保留旧模式或随身包请求。</summary>
    private void OnDisable()
    {
        ignoreInteractionUntilRelease = true;
        action = false;
        PouchMode = false;
        pouchUse1 = pouchUse2 = pouchUse3 = pouchUse4 = pouchUse5 = pouchUse6 = false;
    }
}
