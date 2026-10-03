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

    // 输入代理保存最新一批尚未领取的请求；null表示当前没有请求可领。
    private InventoryInputSnapshot pendingInventorySnapshot;

    // 输入代理用这组标记筛选背包请求：OpenInventory来自Tab/Options开合，CloseInventory来自Esc只关闭。
    private const InventoryInputRequest InventoryOpenMask =
        InventoryInputRequest.OpenInventory | InventoryInputRequest.CloseInventory;

    // 输入代理用这组标记筛选四方向切换、主栏使用和六个随身包使用请求。
    // 这组标记不包含双手持和交互，也不代表这些请求一定可以执行。
    private const InventoryInputRequest ShortcutRequestMask =
        InventoryInputRequest.SwitchLeftHand | InventoryInputRequest.SwitchRightHand |
        InventoryInputRequest.SwitchSpell | InventoryInputRequest.CycleQuickbar |
        InventoryInputRequest.UseQuickbarCurrent | InventoryInputRequest.UsePouch1 |
        InventoryInputRequest.UsePouch2 | InventoryInputRequest.UsePouch3 |
        InventoryInputRequest.UsePouch4 | InventoryInputRequest.UsePouch5 | InventoryInputRequest.UsePouch6;

    // 初始化时默认使用键鼠输入
    void Awake()
    {
        CurrentSource = InputSource.Keyboard;
    }

    // 每帧末尾检测输入源并复制对应输入（LateUpdate 保证在输入采集之后执行）
    void LateUpdate()
    {
        // 输入代理先清上一帧的请求，避免旧true残留；本帧的新请求随后重新写入。
        ClearInventoryRequests();

        // 输入代理分别读取键盘和手柄，再用 | 合并请求；两设备发同一种请求时只保留一份。
        InventoryInputRequest requests = ReadInventoryRequests(keyboardInput) | ReadInventoryRequests(psInput);

        // 输入代理把合并结果保存成带帧号的快照，供后续玩法代码一次性领取；这里不执行道具使用。
        CaptureInventorySnapshot(requests);

        // 输入代理在输入总开关关闭或游戏暂停时清普通动作，只接背包开合并保留当前源视角输入。
        // 玩家开箱子/拉杆时仍可转视角；游戏暂停后相机是否实际转动还依赖S3相机改造。
        if (!inputEnabled || Time.timeScale <= 0)
        {
            // 输入代理清移动、战斗、交互和道具/双手持请求，不让角色继续执行普通操作。
            ClearOutput();

            // 输入代理仍复制当前设备的视角信号；相机是否实际转动由相机脚本决定。
            CopyCameraInput();

            // 输入代理只把两设备的背包开合写回输出，让玩家暂停时仍能请求关闭背包。
            CopyInventoryOpenRequests(requests);

            // 输入代理结束本帧处理，不再进入下面的普通输入复制。
            return;
        }

        // 输入正常时，输入代理按原规则选择设备，并复制该设备的动作和持续状态。
        DetectSource();
        CopyActiveInput();

        // 输入代理再写入键盘和手柄合并后的背包打开或关闭请求，避免这些请求受到输入源切换冷却时间的影响。
        CopyInventoryOpenRequests(requests);
        if (SwitchLeftHandRequest) Debug.Log("切左手请求");
        if (SwitchRightHandRequest) Debug.Log("切右手请求");
        if (SwitchSpellRequest) Debug.Log("切法术请求");
        if (QuickbarCycleRequest) Debug.Log("切主栏道具请求");
        if (QuickbarUseRequest) Debug.Log("使用当前道具请求");
    }

    /// <summary>清空所有输出字段，用于输入被禁用时</summary>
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
        InteractRequest = false;

        LB = false;
        LT = false;
        RB = false;
        RT = false;

        lockOn = false;
        lockOnLongPress = false;
        lockOnSwitch = 0;

        // 输入代理清普通动作时，也清道具/双手持输出；背包开合由LateUpdate另行写入。
        ClearInventoryGameplayRequests();
    }

    /// <summary>清上一帧的背包请求和来源元信息；不执行使用，也不生成缓冲。</summary>
    private void ClearInventoryRequests()
    {
        // 输入代理先清聚合开合信号，再清道具/双手持请求及随身包模式。
        InventoryToggleRequest = false;
        ClearInventoryGameplayRequests();

        // 输入代理同时清两种开合来源，避免上一帧的Tab/Options或Esc信息残留。
        InventoryOpenRequested = false;
        InventoryCloseRequested = false;
    }

    /// <summary>输入代理清除切换、道具使用、随身包模式和双手持；背包开合信息由另一方法维护。</summary>
    private void ClearInventoryGameplayRequests()
    {
        // 输入代理清四个普通方向切换请求。
        SwitchLeftHandRequest = false;
        SwitchRightHandRequest = false;
        SwitchSpellRequest = false;
        QuickbarCycleRequest = false;

        // 输入代理清主栏使用、随身包模式和六个随身包使用请求。
        QuickbarUseRequest = false;
        PouchMode = false;
        pouchUse1 = false;
        pouchUse2 = false;
        pouchUse3 = false;
        pouchUse4 = false;
        pouchUse5 = false;
        pouchUse6 = false;

        // 输入代理清双手持请求；双手持不是暂停时允许通过的操作。
        ToggleTwoHandRequest = false;
    }

    /// <summary>输入代理只合并有效源的本帧请求；该方法不读取原始按键、不执行物品逻辑。</summary>
    private InventoryInputRequest ReadInventoryRequests(UserInputInterface source)
    {
        // 输入源为空或组件已停用：输入代理不读取该源的旧字段，返回“没有请求”。
        if (source == null || !source.isActiveAndEnabled) return InventoryInputRequest.None;

        // 输入代理从空结果开始；下面的 |= 只添加请求标记，不覆盖已经记录的其他请求。
        InventoryInputRequest requests = InventoryInputRequest.None;

        // 输入源设置InventoryOpenRequested，或只设聚合信号且没有Esc来源：输入代理记录OpenInventory。
        // OpenInventory和InventoryOpenRequested当前都表示Tab/Options开合，不是只打开背包。
        if (source.InventoryOpenRequested || (source.InventoryToggleRequest && !source.InventoryCloseRequested))
            requests |= InventoryInputRequest.OpenInventory;

        // 输入源发Esc只关闭：输入代理另记CloseInventory，不把它当成Tab/Options来源。
        if (source.InventoryCloseRequested) requests |= InventoryInputRequest.CloseInventory;

        // 输入源在暂停中采集：输入代理只返回上面的开合请求，跳过下面的普通请求。
        // 即使角色已在同帧恢复游戏，输入代理也不把暂停期采集的旧动作补发出去。
        if (source.InventoryRequestsCapturedWhilePaused) return requests;

        // 输入代理把源的四方向切换和主栏使用bool，转成对应的请求标记。
        if (source.SwitchLeftHandRequest) requests |= InventoryInputRequest.SwitchLeftHand;
        if (source.SwitchRightHandRequest) requests |= InventoryInputRequest.SwitchRightHand;
        if (source.SwitchSpellRequest) requests |= InventoryInputRequest.SwitchSpell;
        if (source.QuickbarCycleRequest) requests |= InventoryInputRequest.CycleQuickbar;
        if (source.QuickbarUseRequest) requests |= InventoryInputRequest.UseQuickbarCurrent;

        // 输入代理逐格记录随身包使用请求，不在这里查绑定物品或扣数量。
        if (source.pouchUse1) requests |= InventoryInputRequest.UsePouch1;
        if (source.pouchUse2) requests |= InventoryInputRequest.UsePouch2;
        if (source.pouchUse3) requests |= InventoryInputRequest.UsePouch3;
        if (source.pouchUse4) requests |= InventoryInputRequest.UsePouch4;
        if (source.pouchUse5) requests |= InventoryInputRequest.UsePouch5;
        if (source.pouchUse6) requests |= InventoryInputRequest.UsePouch6;

        // 输入代理记录双手持和已经由输入源判断好的短按交互，不重新判断原始按键。
        if (source.ToggleTwoHandRequest) requests |= InventoryInputRequest.ToggleTwoHand;
        if (source.InteractRequest) requests |= InventoryInputRequest.Interact;
        return requests;
    }

    /// <summary>
    /// 从合并后的输入请求中，拆分出“打开背包”和“关闭背包”标记，
    /// 分别写入对应字段，并生成一个聚合的“任意开合”请求。
    /// </summary>
    private void CopyInventoryOpenRequests(InventoryInputRequest requests)
    {
        // 输入代理用 & 检查合并结果里有没有指定标记，再写回对应bool。
        // OpenInventory来自Tab/Options开合，写入InventoryOpenRequested；CloseInventory来自Esc，写入InventoryCloseRequested。
        // 同帧两种都有时，输入代理分别保留；InventoryToggleRequest仍表示任意开合相关请求。
        InventoryOpenRequested = (requests & InventoryInputRequest.OpenInventory) != 0;
        InventoryCloseRequested = (requests & InventoryInputRequest.CloseInventory) != 0;

        // 任意一种来源存在：输入代理把聚合开合信号设为true；后续代码仍需区分两种来源。
        InventoryToggleRequest = InventoryOpenRequested || InventoryCloseRequested;
    }

    /// <summary>过滤快照:游戏暂停时快照只保留背包开合；角色输入锁定但游戏未暂停时，快照另记录快捷意图。</summary>
    private InventoryInputRequest FilterInventorySnapshot(InventoryInputRequest requests)
    {
        // 游戏暂停：输入代理只留下背包开合，其他请求全部过滤掉。
        if (Time.timeScale <= 0) return requests & InventoryOpenMask;

        // 游戏未暂停、但角色输入关闭：输入代理另保留快捷请求，供后续代码判断是否允许缓冲。
        // 输入代理不在这里执行这些请求，也不保留双手持/交互；死亡或过场时后续代码必须丢弃它们。
        if (!inputEnabled) return requests & (InventoryOpenMask | ShortcutRequestMask);

        // 游戏和输入都正常：输入代理保留传入的全部请求。
        return requests;
    }

    /// <summary>输入代理每帧替换待领取快照；两源同种请求经位或去重，不积累跨帧队列。</summary>
    private void CaptureInventorySnapshot(InventoryInputRequest requests)
    {
        // 输入代理先根据当前暂停/输入开关状态，去掉不能记录的请求。
        requests = FilterInventorySnapshot(requests);

        // 过滤后为空：输入代理清旧快照；否则保存当前帧号和请求，替换上一批。
        // 输入代理只保存最新一批，不把多帧请求排成队列。
        pendingInventorySnapshot = requests == InventoryInputRequest.None ? null :
            new InventoryInputSnapshot(Time.frameCount, requests);
    }

    /// <summary>
    /// 玩法消费方一次性领取采集帧或下一帧的请求；过期/已领取/失活时返回false及null。
    /// 玩法消费方应每帧统一领取一次并分发，不再重复消费同一批PI bool；该方法不会调用Use。
    /// </summary>
    public bool TryConsumeInventorySnapshot(out InventoryInputSnapshot snapshot)
    {
        // 输入代理先把待领取快照交给out参数，再清内部引用；同一批不能领取第二次。
        snapshot = pendingInventorySnapshot;
        pendingInventorySnapshot = null;

        // 没有待领取快照：输入代理返回false，out参数已经是null。
        if (snapshot == null) return false;

        // 输入代理计算快照经过了几帧：0是采集帧，1是下一帧。
        // unchecked允许帧号整数回绕时继续计算相邻帧差值，不因整数溢出抛异常。
        int age = unchecked(Time.frameCount - snapshot.Frame);

        // 输入代理已停用、帧号异常或快照超过一帧：输入代理拒绝领取，并把out参数清为null。
        // 快照超过一帧（age > 1，已经过期）
        if (!isActiveAndEnabled || age < 0 || age > 1)
        {
            snapshot = null;
            return false;
        }
        // 玩法消费方可能在当前帧刚打开背包；输入代理在领取时再次过滤，禁止旧动作穿过暂停。
        InventoryInputRequest requests = FilterInventorySnapshot(snapshot.Requests);

        // 再次过滤后没有请求：输入代理返回false，不交出空快照。
        if (requests == InventoryInputRequest.None)
        {
            snapshot = null;
            return false;
        }

        // 请求被过滤掉一部分：输入代理创建新快照保留剩余请求，仍使用原采集帧号。
        if (requests != snapshot.Requests) snapshot = new InventoryInputSnapshot(snapshot.Frame, requests);

        // 输入代理领取成功：调用方得到快照，但具体开包、换装或使用道具仍由调用方处理。
        return true;
    }

    /// <summary>玩法消费方在开关背包、死亡或过场开始时主动丢弃当前快照，不在恢复后重放。</summary>
    public void DiscardInventorySnapshot()
    {
        // 输入代理直接丢掉尚未领取的请求，不等待恢复后再执行；后续开关背包/死亡/过场流程需主动调用。
        pendingInventorySnapshot = null;
    }

    private void OnDisable()
    {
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
    /// 键盘和手柄都继承自 UserInputInterface，各自已经把原始按键转成统一字段，
    /// 这里直接复用这些字段，不直接读取原始按键，避免重复查询输入系统。
    /// </summary>
    private bool HasInventoryRequest(UserInputInterface source)
    {
        return source.InventoryToggleRequest || source.ToggleTwoHandRequest || source.PouchMode ||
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
            keyboardInput.defense ||
            keyboardInput.InteractRequest ||
            keyboardInput.LB ||
            keyboardInput.LT ||
            keyboardInput.RB ||
            keyboardInput.RT ||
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
            psInput.defense ||
            psInput.InteractRequest ||
            psInput.LB ||
            psInput.LT ||
            psInput.RB ||
            psInput.RT ||
            psInput.lockOn ||
            psInput.lockOnLongPress ||
            Mathf.Abs(psInput.lockOnSwitch) > 0.01f ||
            HasInventoryRequest(psInput);
    }

    // 单独复制视角输入（JForward / JRight）
    // 用于 inputEnabled = false 时仍然保留转视角能力
    void CopyCameraInput()
    {
        UserInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;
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
        // 根据当前输入源选择对应的输入组件
        UserInputInterface source = CurrentSource == InputSource.Gamepad ? psInput : keyboardInput;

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
        run = source.run;
        jump = source.jump;
        roll = source.roll;
        defense = source.defense;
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

        // 输入代理把当前设备的请求和随身包模式复制到自身字段，供现有角色代码读取。
        // 两设备合并的请求另存快照；下面的开合字段随后会被LateUpdate中的合并结果覆盖。
        InventoryToggleRequest = source.InventoryToggleRequest;
        SwitchLeftHandRequest = source.SwitchLeftHandRequest;
        SwitchRightHandRequest = source.SwitchRightHandRequest;
        SwitchSpellRequest = source.SwitchSpellRequest;
        QuickbarCycleRequest = source.QuickbarCycleRequest;
        QuickbarUseRequest = source.QuickbarUseRequest;
        PouchMode = source.PouchMode;
        pouchUse1 = source.pouchUse1;
        pouchUse2 = source.pouchUse2;
        pouchUse3 = source.pouchUse3;
        pouchUse4 = source.pouchUse4;
        pouchUse5 = source.pouchUse5;
        pouchUse6 = source.pouchUse6;
        ToggleTwoHandRequest = source.ToggleTwoHandRequest;
        InventoryOpenRequested = source.InventoryOpenRequested;
        InventoryCloseRequested = source.InventoryCloseRequested;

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
