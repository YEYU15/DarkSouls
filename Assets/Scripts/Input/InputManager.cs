using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// 输入来源枚举：键盘鼠标 / 手柄
public enum InputSource { Keyboard, Gamepad }

/// <summary>输入管理器：统一管理键鼠和手柄两套输入，自动检测当前使用的输入源并复制对应输入。</summary>
[DefaultExecutionOrder(-100)]
public class InputManager : PlayerInputInterface
{
    /// <summary>键鼠输入组件</summary>
    public KeyboardInput keyboardInput;

    /// <summary>手柄（PS）输入组件</summary>
    public PSInput psInput;

    /// <summary>当前生效的输入源（外部只读，内部可改）</summary>
    public InputSource CurrentSource { get; private set; }
    /// <summary>最近操作界面的设备，用于按键提示。游戏暂停时仍会更新。</summary>
    public InputSource UIPromptSource { get; private set; }
    /// <summary>提交本帧动作的输入设备。蓄力开始后由玩家控制器保留这个设备。</summary>
    internal PlayerInputInterface ActiveDevice => CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;

    /// <summary>普通输入锁定期间，当前设备本帧按下右手轻击。供空中轻击和滚攻判断。</summary>
    public bool LockedLightAttackPressed { get; private set; }
    /// <summary>普通输入锁定期间，当前设备本帧按下左手轻击。</summary>
    public bool LockedLeftLightAttackPressed { get; private set; }
    /// <summary>普通输入锁定时保留本帧重击按下，供举盾受击后的反击使用。</summary>
    public bool LockedHeavyAttackPressed { get; private set; }

    /// <summary>普通输入锁定期间保留左手重击按下，供右手持盾后的左剑反击。</summary>
    public bool LockedLeftHeavyAttackPressed { get; private set; }

    /// <summary>距离上一次切换输入源的最短间隔，单位为秒；冷却期间不再次切换。</summary>
    [Header("输入源切换设置")]
    public float switchCooldown = 0.15f;

    /// <summary>摇杆死区：小于这个值视为没有输入</summary>
    public float stickDeadzone = 0.1f;

    /// <summary>鼠标死区：小于这个值视为没有移动</summary>
    public float mouseDeadzone = 0.5f;

    /// <summary>是否使用右摇杆切换锁定目标（由当前输入源决定，键鼠为 false，手柄为 true）</summary>
    private bool useRightStickLockSwitch;

    /// <summary>覆盖基类属性，让外部读取到由当前输入源决定的值</summary>
    public override bool UseRightStickLockSwitch => useRightStickLockSwitch;

    /// <summary>最后一次切换输入源的时间，用于冷却期内防止反复横跳</summary>
    private float lastSwitchTime;

    /// <summary>输入代理把请求合并、过滤和快照管理交给普通辅助类；每个代理各有一份，不共享请求。</summary>
    private readonly InventoryInputBuffer inventoryInputBuffer = new InventoryInputBuffer();

    /// <summary>输入代理记住开关背包的帧号；这一帧只接开合，不重新复制普通动作或旧视角。</summary>
    private int gameplayResetFrame = -1;
    /// <summary>同角色玩家控制器的引用，用于在帧头刚体插值后优先恢复镜头水平偏航角。</summary>
    private PlayerController ownerPlayerController;

    /// <summary>初始化默认输入源并缓存同物体的玩家控制器引用。</summary>
    void Awake()
    {
        CurrentSource = InputSource.Keyboard;
        ownerPlayerController = GetComponent<PlayerController>();
    }

    /// <summary>在刚体完成本帧帧头插值后、两个输入源与玩家控制器Update执行前，还原镜头水平偏航角以保持移动基准方向与模型朝向稳定。</summary>
    private void Update()
    {
        if (ownerPlayerController != null && ownerPlayerController.cameraController != null)
            ownerPlayerController.cameraController.RestoreHorizontalYawBeforeUpdate();
    }

    /// <summary>启用输入代理时监听 Input System 的界面动作。</summary>
    private void OnEnable()
    {
        InputSystem.onActionChange += TrackUIAction;
    }

    /// <summary>从 UI 动作读取实际触发设备，忽略鼠标按钮松开、滚轮归零和微小位移。</summary>
    private void TrackUIAction(object value, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed || value is not InputAction action ||
            action.actionMap?.name != "UI") return;

        var control = action.activeControl;
        switch (control?.device)
        {
            case Keyboard:
                UIPromptSource = InputSource.Keyboard;
                break;
            case Gamepad:
            case Joystick:
                UIPromptSource = InputSource.Gamepad;
                break;
            case Mouse mouse:
                if ((control is ButtonControl button && button.isPressed) ||
                    (action.name == "ScrollWheel" && action.ReadValue<Vector2>() != Vector2.zero) ||
                    (action.name == "Point" && mouse.delta.ReadValue().sqrMagnitude >= 4f))
                    UIPromptSource = InputSource.Keyboard;
                break;
        }
    }

    // 每帧末尾检测输入源并复制对应输入（LateUpdate 保证在输入采集之后执行）
    void LateUpdate()
    {
        // 输入代理先清自身的开合字段与随身包长按状态；本帧的一次性请求由辅助类重新采集为快照。
        ClearInventoryRequests();

        // 输入代理提供两个输入源和当前状态；辅助类合并请求、过滤并保存本帧快照，不执行玩法。
        inventoryInputBuffer.Capture(keyboardInput, psInput, Time.frameCount,
            isPaused: Time.timeScale <= 0, inputEnabled: inputEnabled,
            gameplayResetThisFrame: gameplayResetFrame == Time.frameCount);

        // 输入代理关闭普通操作或游戏暂停时清普通动作；背包开合只通过上面的快照传递。
        // 开箱/拉杆仍保留当前设备的视角；打开背包时相机随timeScale=0停止，不做S3迁移。
        if (!inputEnabled || Time.timeScale <= 0 || gameplayResetFrame == Time.frameCount)
        {
            // 输入代理清移动、战斗、交互和随身包长按状态，不让角色继续执行普通操作。
            ClearOutput();
            // 仅在游戏未暂停、且本帧不是开关背包重置帧时（即跳跃、翻滚、后跳或举盾受击把 inputEnabled 关掉的情况），
            // 单独把当前生效设备本帧刚按下的左右手轻击和重击保留到 Locked*AttackPressed 字段里；
            // 这样普通移动和常规地面连招仍然被 ClearOutput() 拦截，而 PlayerController 可以从这四个字段读取跳劈、滚攻、后撤攻和防御反击的按键。
            if (Time.timeScale > 0 && gameplayResetFrame != Time.frameCount)
            {
                PlayerInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;
                // 排除在打开背包暂停期间采集到的旧按键，避免恢复游戏的同一帧误触发派生攻击。
                if (source != null && source.isActiveAndEnabled && !source.InventoryRequestsCapturedWhilePaused)
                {
                    LockedLightAttackPressed = source.RB;
                    LockedLeftLightAttackPressed = source.LB;
                    LockedHeavyAttackPressed = source.RT;
                    LockedLeftHeavyAttackPressed = source.LeftHeavyAttackPressed;
                }
            }
            // 暂停时取消旧闪避按压；普通跳跃或受击只清代理输出，允许按住快跑键恢复移动。
            if (Time.timeScale <= 0) SuppressSourceLocomotion();

            // 输入代理仍复制当前设备的视角信号；相机是否实际转动由相机脚本决定。
            if (gameplayResetFrame != Time.frameCount) CopyCameraInput();
            else JForward = JRight = 0;

            // 输入代理结束本帧处理，不再进入下面的普通输入复制。
            return;
        }

        // 输入正常时，先选设备，再复制该设备的动作和持续状态。
        DetectSource();
        CopyActiveInput();
    }

    /// <summary>清空所有输出字段，用于输入被禁用时</summary>
    void ClearOutput()
    {
        HasMovementInput = false;
        DodgeDirection = Vector3.zero;
        DirectionForward = 0;
        DirectionRight = 0;
        DirectionMagnitude = 0;
        DirectionVector = Vector3.zero;

        // 输入代理在这里不清JForward/JRight，开箱/拉杆期间仍可另外复制当前设备的视角。
        // 原始输入源的CameraInputEnabled控制视角采集；代理的同名字段没有统一控制两个输入源的作用。
        // 开关背包时由ResetGameplayInputForInventory立即清视角，并阻止同帧重新复制。

        run = false;
        jump = false;
        roll = false;
        defense = false;
        InteractRequest = false;

        LB = false;
        LT = false;
        RB = false;
        RT = false;
        LockedLightAttackPressed = LockedLeftLightAttackPressed = LockedHeavyAttackPressed = LockedLeftHeavyAttackPressed = false;
        RightDefenseHeld = HeavyAttackHeld = LeftHeavyAttackPressed = LeftHeavyAttackHeld = false;

        lockOn = false;
        lockOnLongPress = false;
        lockOnSwitch = 0;

        // 输入代理清普通动作时，也清随身包长按状态；背包开合只保存在辅助类管理的快照中。
        PouchMode = false;
    }

    /// <summary>清输入代理上的背包开合字段和随身包长按状态；一次性请求只通过快照传递。</summary>
    private void ClearInventoryRequests()
    {
        // 输入代理先清玩家输入基类中的聚合开合信号，再清随身包长按状态。
        InventoryToggleRequest = false;
        PouchMode = false;

        // 输入代理不再对外转发开合bool；玩家输入基类与输入源共享，所以保留字段但让代理上的值为false。
        InventoryOpenRequested = false;
        MainMenuRequested = false;
        InventoryCloseRequested = false;
    }

    /// <summary>玩法消费方仍通过输入代理领取快照；辅助类负责一次领取、有效期和按当前状态再次过滤。</summary>
    public bool TryConsumeInventorySnapshot(out InventoryInputSnapshot snapshot)
    {
        // 输入代理传入领取时的最新状态，避免采集后刚打开背包，旧动作仍被交出去。
        if (!inventoryInputBuffer.TryConsume(Time.frameCount, isActiveAndEnabled,
            isPaused: Time.timeScale <= 0, inputEnabled: inputEnabled,
            gameplayResetThisFrame: gameplayResetFrame == Time.frameCount, snapshot: out snapshot)) return false;

        // 这些按键从旧输入系统进入。按 PlayerController 的处理顺序记录开关或返回的来源。
        if (snapshot.HasRequest(InventoryInputRequest.ToggleMainMenuFromKeyboard)) UIPromptSource = InputSource.Keyboard;
        else if (snapshot.HasRequest(InventoryInputRequest.ToggleMainMenu)) UIPromptSource = InputSource.Gamepad;
        else if (snapshot.HasRequest(InventoryInputRequest.OpenInventory | InventoryInputRequest.CloseInventory)) UIPromptSource = InputSource.Keyboard;
        else if (snapshot.HasRequest(InventoryInputRequest.KeyboardUnequip)) UIPromptSource = InputSource.Keyboard;
        else if (snapshot.HasRequest(InventoryInputRequest.CancelInventoryAction | InventoryInputRequest.UnequipSelectedEquipment |
            InventoryInputRequest.GamepadListNavigation))
            UIPromptSource = InputSource.Gamepad;
        else if (snapshot.HasRequest(InventoryInputBuffer.ListNavigationRequests)) UIPromptSource = InputSource.Keyboard;
        return true;
    }

    /// <summary>玩法消费方通过输入代理丢弃快照；辅助类清除唯一的待领取引用，不在恢复后重放。</summary>
    public void DiscardInventorySnapshot()
    {
        inventoryInputBuffer.Discard();
    }

    /// <summary>开关背包时立即清普通动作、旧视角和待领取快照；本帧不重新转发这些输入。</summary>
    public void ResetGameplayInputForInventory()
    {
        // 输入代理不能等LateUpdate才清输入，否则关闭背包的同帧可能执行旧攻击或转动镜头。
        gameplayResetFrame = Time.frameCount;
        SuppressSourceLocomotion();
        DiscardInventorySnapshot();
        ClearOutput();
        JForward = JRight = 0;
        useRightStickLockSwitch = false;

        // 两个输入源取消旧交互组合，玩家松开E/Triangle时不补发交互。
        if (keyboardInput != null) keyboardInput.SuppressInteractionUntilRelease();
        if (psInput != null) psInput.SuppressInteractionUntilRelease();
    }

    /// <summary>清除两个设备的当前动作请求，并取消旧闪避按压，防止恢复输入时释放按键补发闪避。</summary>
    private void SuppressSourceLocomotion()
    {
        if (keyboardInput != null) keyboardInput.SuppressLocomotionUntilRelease();
        if (psInput != null) psInput.SuppressLocomotionUntilRelease();
    }

    /// <summary>停用输入代理时取消界面动作监听，并清理待领取的玩法输入。</summary>
    private void OnDisable()
    {
        InputSystem.onActionChange -= TrackUIAction;
        SuppressSourceLocomotion();
        // 输入代理组件被停用：输入代理丢弃快照，并清请求、普通动作和视角输出。
        // 只把inputEnabled设为false不会触发OnDisable。
        DiscardInventorySnapshot();
        ClearInventoryRequests();
        ClearOutput();
        JForward = JRight = 0;
        useRightStickLockSwitch = false;
    }

    /// <summary>
    /// 汇总检查某个输入源当前是否有任何物品栏/装备/随身包相关请求。
    /// 键盘和手柄都继承自PlayerInputInterface，各自已经把原始按键转成统一字段，
    /// 这里直接复用这些字段，不直接读取原始按键，避免重复查询输入系统。
    /// </summary>
    private bool HasInventoryRequest(PlayerInputInterface source)
    {
        return source.InventoryToggleRequest || source.ToggleTwoHandRequest || source.ToggleTwoHandLeftRequest || source.PouchMode ||
            source.SwitchLeftHandRequest || source.SwitchRightHandRequest ||
            source.SwitchSpellRequest || source.QuickbarCycleRequest || source.QuickbarUseRequest ||
            source.pouchUse1 || source.pouchUse2 || source.pouchUse3 ||
            source.pouchUse4 || source.pouchUse5 || source.pouchUse6;
    }

    // 检测当前应该使用哪个输入源
    // 核心规则：新源有输入，且当前源不是新源，就立即切换
    // 冷却时间只用来防止两个源反复横跳，切换后的一段时间内不再响应新的切换请求
    void DetectSource()
    {
        float now = Time.time;

        // 重击只有按下这一帧能起手。只收到一个设备的重击时，优先保留这次输入。
        bool keyboardHeavy = HasHeavyAttackPress(keyboardInput);
        bool gamepadHeavy = HasHeavyAttackPress(psInput);
        if (keyboardHeavy != gamepadHeavy)
        {
            InputSource pressedSource = gamepadHeavy ? InputSource.Gamepad : InputSource.Keyboard;
            if (CurrentSource != pressedSource)
            {
                CurrentSource = pressedSource;
                lastSwitchTime = now;
            }
            return;
        }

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

    private static bool HasHeavyAttackPress(PlayerInputInterface source)
    {
        return source != null && source.isActiveAndEnabled && (source.RT || source.LeftHeavyAttackPressed) && !source.InventoryRequestsCapturedWhilePaused;
    }

    // 判断键鼠输入组件本帧是否有实际输入
    bool CheckKeyboardActive()
    {
        // isActiveAndEnabled 是 Unity 中 Behaviour 的一个属性，它同时判断两件事：
        // 组件所在的 GameObject 是否激活：gameObject.activeInHierarchy
        // 组件本身是否启用：enabled
        if (keyboardInput == null || !keyboardInput.isActiveAndEnabled) return false;

        return
            keyboardInput.DirectionMagnitude > 0.01f ||
            Mathf.Abs(keyboardInput.JRight) > mouseDeadzone ||
            Mathf.Abs(keyboardInput.JForward) > mouseDeadzone ||
            keyboardInput.run ||
            keyboardInput.jump ||
            keyboardInput.roll ||
            keyboardInput.defense || keyboardInput.RightDefenseHeld ||
            keyboardInput.InteractRequest ||
            keyboardInput.LB ||
            keyboardInput.LT ||
            keyboardInput.RB ||
            keyboardInput.RT || keyboardInput.HeavyAttackHeld ||
            keyboardInput.lockOn ||
            keyboardInput.lockOnLongPress ||
            Mathf.Abs(keyboardInput.lockOnSwitch) > 0.01f ||
            HasInventoryRequest(keyboardInput);
    }

    // 判断手柄输入组件本帧是否有实际输入
    bool CheckGamepadActive()
    {
        if (psInput == null || !psInput.isActiveAndEnabled) return false;

        return
            psInput.DirectionMagnitude > stickDeadzone ||
            Mathf.Abs(psInput.JRight) > stickDeadzone ||
            Mathf.Abs(psInput.JForward) > stickDeadzone ||
            psInput.run ||
            psInput.jump ||
            psInput.roll ||
            psInput.defense || psInput.RightDefenseHeld ||
            psInput.InteractRequest ||
            psInput.LB ||
            psInput.LT ||
            psInput.RB ||
            psInput.RT || psInput.HeavyAttackHeld ||
            psInput.lockOn ||
            psInput.lockOnLongPress ||
            Mathf.Abs(psInput.lockOnSwitch) > 0.01f ||
            HasInventoryRequest(psInput);
    }

    // 单独复制视角输入（JForward / JRight）
    // 用于 inputEnabled = false 时仍然保留转视角能力
    void CopyCameraInput()
    {
        PlayerInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;
        if (source == null || !source.isActiveAndEnabled)
        {
            JForward = 0;
            JRight = 0;
            return;
        }

        JForward = source.JForward;
        JRight = source.JRight;
    }

    // 把当前生效输入源的数据复制到本管理器（对外暴露统一接口）
    void CopyActiveInput()
    {
        LockedLightAttackPressed = LockedLeftLightAttackPressed = LockedHeavyAttackPressed = LockedLeftHeavyAttackPressed = false;
        RightDefenseHeld = HeavyAttackHeld = LeftHeavyAttackPressed = LeftHeavyAttackHeld = false;
        // 根据当前输入源选择对应的输入组件
        PlayerInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;

        // 失效源不能沿用旧动作/请求或视角；不自动代替用户修改组件引用。
        if (source == null || !source.isActiveAndEnabled)
        {
            ClearOutput();
            JForward = 0;
            JRight = 0;
            useRightStickLockSwitch = false;
            return;
        }

        // 复制移动方向相关数据
        DirectionForward = source.DirectionForward;
        DirectionRight = source.DirectionRight;
        DirectionMagnitude = source.DirectionMagnitude;
        DirectionVector = source.DirectionVector;

        // 复制视角输入
        JForward = source.JForward;
        JRight = source.JRight;

        // 复制动作按键
        HasMovementInput = source.HasMovementInput;
        DodgeDirection = source.DodgeDirection;
        run = source.run;
        jump = source.jump;
        roll = source.roll;
        defense = source.defense;
        RightDefenseHeld = source.RightDefenseHeld;
        HeavyAttackHeld = source.HeavyAttackHeld;
        LeftHeavyAttackPressed = source.LeftHeavyAttackPressed;
        LeftHeavyAttackHeld = source.LeftHeavyAttackHeld;
        InteractRequest = source.InteractRequest;

        // 复制肩键/扳机键
        LB = source.LB;
        LT = source.LT;
        RB = source.RB;
        RT = source.RT;

        // 复制锁定相关输入
        lockOn = source.lockOn;
        lockOnLongPress = source.lockOnLongPress;
        lockOnSwitch = source.lockOnSwitch;

        // 随身包长按模式是持续状态，输入代理仍转发；快捷操作和双手持请求只通过快照传递。
        PouchMode = source.PouchMode;

        // 当前设备在暂停中采集：输入代理清刚复制的普通输出，视角仍保留。
        // 作用：同帧关闭背包恢复时间后，输入代理也不补发暂停期间的攻击/道具/双手持请求。
        if (source.InventoryRequestsCapturedWhilePaused) ClearOutput();

        // 右摇杆切锁定目标只应该来自手柄
        if (CurrentSource == InputSource.Keyboard)
            useRightStickLockSwitch = false;
        else
            useRightStickLockSwitch = source.UseRightStickLockSwitch;
    }
}
