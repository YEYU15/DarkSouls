using UnityEngine;

// 输入来源枚举：键盘鼠标 / 手柄
public enum InputSource { Keyboard, Gamepad }

// 输入管理器：统一管理键鼠和手柄两套输入，自动检测当前使用的输入源并复制对应输入
public class InputManager : UserInputInterface
{
    // 键鼠输入组件
    public KeyboardInput keyboardInput;

    // 手柄（PS）输入组件
    public PSInput psInput;

    // 当前生效的输入源（外部只读，内部可改）
    public InputSource CurrentSource { get; private set; }

    [Header("输入源切换设置")]
    // 输入源切换冷却时间：手柄/键鼠需持续输入超过这个时间才切换，避免误触
    public float switchCooldown = 0.15f;

    // 摇杆死区：小于这个值视为没有输入
    public float stickDeadzone = 0.1f;

    // 鼠标死区：小于这个值视为没有移动
    public float mouseDeadzone = 0.5f;

    // 是否使用右摇杆切换锁定目标（由当前输入源决定，键鼠为 false，手柄为 true）
    private bool useRightStickLockSwitch;

    // 覆盖基类属性，让外部读取到由当前输入源决定的值
    public override bool UseRightStickLockSwitch => useRightStickLockSwitch;

    // 最后一次切换输入源的时间，用于冷却期内防止反复横跳
    private float lastSwitchTime;

    // 初始化时默认使用键鼠输入
    void Awake()
    {
        CurrentSource = InputSource.Keyboard;
    }

    // 每帧末尾检测输入源并复制对应输入（LateUpdate 保证在输入采集之后执行）
    void LateUpdate()
    {
        // 如果输入总开关被关闭，只清空移动/动作输入，但保留视角输入
        // 这样开箱子/拉杆时玩家不能移动，但仍然可以转动视角
        if (!inputEnabled)
        {
            ClearOutput();
            CopyCameraInput();
            return;
        }

        DetectSource();
        CopyActiveInput();
    }

    // 清空所有输出字段，用于输入被禁用时
    void ClearOutput()
    {
        DirectionForward = 0;
        DirectionRight = 0;
        DirectionMagnitude = 0;
        DirectionVector = Vector3.zero;

        // 视角输入（JForward/JRight）不在这里清空，
        // 它由 CameraInputEnabled 单独控制，避免开箱子/拉杆等
        // 只需要禁用移动和动作的场景中，玩家无法转动视角。
        // 如果需要彻底禁用视角，把 CameraInputEnabled 设为 false 即可。

        run = false;
        jump = false;
        roll = false;
        defense = false;
        action = false;

        LB = false;
        LT = false;
        RB = false;
        RT = false;

        lockOn = false;
        lockOnLongPress = false;
        lockOnSwitch = 0;
    }

    // 检测当前应该使用哪个输入源
    // 核心规则：新源有输入，且当前源不是新源，就立即切换
    // 冷却时间只用来防止两个源反复横跳，切换后的一段时间内不再响应新的切换请求
    void DetectSource()
    {
        float now = Time.time;

        // 冷却期间不切换，防止两个输入源反复横跳
        if (now - lastSwitchTime < switchCooldown) return;

        // 本帧键鼠是否有输入
        bool keyboardActive = CheckKeyboardActive();

        // 本帧手柄是否有输入
        bool gamepadActive = CheckGamepadActive();

        // 如果两个源同时有输入，保持当前源不变，避免冲突
        if (keyboardActive && gamepadActive) return;

        // 新源有输入，且当前源不是新源，就切换
        if (keyboardActive && CurrentSource != InputSource.Keyboard)
        {
            CurrentSource = InputSource.Keyboard;
            lastSwitchTime = now;
        }
        else if (gamepadActive && CurrentSource != InputSource.Gamepad)
        {
            CurrentSource = InputSource.Gamepad;
            lastSwitchTime = now;
        }
    }

    // 判断键鼠输入组件本帧是否有实际输入
    bool CheckKeyboardActive()
    {
        if (keyboardInput == null) return false;

        return
            keyboardInput.DirectionMagnitude > 0.01f ||
            Mathf.Abs(keyboardInput.JRight) > mouseDeadzone ||
            Mathf.Abs(keyboardInput.JForward) > mouseDeadzone ||
            keyboardInput.run ||
            keyboardInput.jump ||
            keyboardInput.roll ||
            keyboardInput.defense ||
            keyboardInput.action ||
            keyboardInput.LB ||
            keyboardInput.LT ||
            keyboardInput.RB ||
            keyboardInput.RT ||
            keyboardInput.lockOn ||
            keyboardInput.lockOnLongPress ||
            Mathf.Abs(keyboardInput.lockOnSwitch) > 0.01f;
    }

    // 判断手柄输入组件本帧是否有实际输入
    bool CheckGamepadActive()
    {
        if (psInput == null) return false;

        return
            psInput.DirectionMagnitude > stickDeadzone ||
            Mathf.Abs(psInput.JRight) > stickDeadzone ||
            Mathf.Abs(psInput.JForward) > stickDeadzone ||
            psInput.run ||
            psInput.jump ||
            psInput.roll ||
            psInput.defense ||
            psInput.action ||
            psInput.LB ||
            psInput.LT ||
            psInput.RB ||
            psInput.RT ||
            psInput.lockOn ||
            psInput.lockOnLongPress ||
            Mathf.Abs(psInput.lockOnSwitch) > 0.01f;
    }

    // 单独复制视角输入（JForward / JRight）
    // 用于 inputEnabled = false 时仍然保留转视角能力
    void CopyCameraInput()
    {
        UserInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;
        if (source == null) return;

        JForward = source.JForward;
        JRight = source.JRight;
    }

    // 把当前生效输入源的数据复制到本管理器（对外暴露统一接口）
    void CopyActiveInput()
    {
        // 根据当前输入源选择对应的输入组件
        UserInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;

        // 输入组件为空则直接返回，避免空引用
        if (source == null) return;

        // 复制移动方向相关数据
        DirectionForward = source.DirectionForward;
        DirectionRight = source.DirectionRight;
        DirectionMagnitude = source.DirectionMagnitude;
        DirectionVector = source.DirectionVector;

        // 复制视角输入
        JForward = source.JForward;
        JRight = source.JRight;

        // 复制动作按键
        run = source.run;
        jump = source.jump;
        roll = source.roll;
        defense = source.defense;
        action = source.action;

        // 复制肩键/扳机键
        LB = source.LB;
        LT = source.LT;
        RB = source.RB;
        RT = source.RT;

        // 复制锁定相关输入
        lockOn = source.lockOn;
        lockOnLongPress = source.lockOnLongPress;
        lockOnSwitch = source.lockOnSwitch;

        // 右摇杆切锁定目标只应该来自手柄
        if (CurrentSource == InputSource.Keyboard)
            useRightStickLockSwitch = false;
        else
            useRightStickLockSwitch = source.UseRightStickLockSwitch;
    }
}
