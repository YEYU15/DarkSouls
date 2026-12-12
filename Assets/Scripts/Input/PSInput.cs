using UnityEngine;

public class PSInput : PlayerInputInterface
{
    /// <summary>左摇杆水平移动轴在旧Input Manager中的名称。</summary>
    [Header("手柄设置")]
    public string AxisX = "PSLSHorizontal";
    /// <summary>左摇杆纵向移动轴在旧Input Manager中的名称。</summary>
    public string AxisY = "PSLSVertical";
    /// <summary>右摇杆水平视角轴在旧Input Manager中的名称。</summary>
    public string AxisJX = "PSRSHorizontal";
    /// <summary>右摇杆纵向视角轴在旧Input Manager中的名称。</summary>
    public string AxisJY = "PSRSVertical";
    /// <summary>十字键水平轴的名称，用于检测左右方向的按下。</summary>
    public string AxisDPadX = "PSDPadHorizontal";
    /// <summary>十字键纵向轴的名称，用于检测上下方向的按下。</summary>
    public string AxisDPadY = "PSDPadVertical";
    /// <summary>方块键在旧 Input Manager 中的按钮名。游戏中使用主栏道具，装备页卸下。</summary>
    public string Square = "Square";
    /// <summary>叉号键的按钮名，普通状态短按闪避、长按快跑。</summary>
    public string Cross = "Cross";
    /// <summary>圆圈键的按钮名；普通状态按下时独立跳跃，界面中返回上一层。</summary>
    public string Circle = "Circle";
    /// <summary>三角键的按钮名，用于短按交互、长按随身包及与R1组合请求双手持。</summary>
    public string Triangle = "Triangle";
    /// <summary>游戏暂停时，手柄方块键发起卸下或切换中央详情的请求。</summary>
    public bool InventoryUnequipRequested { get; private set; }
    /// <summary>暂停时采集的手柄分类、翻页和排序动作。</summary>
    internal InventoryInputRequest MenuShortcuts { get; private set; }
    /// <summary>右肩键的按钮名，用于右手轻击及与Triangle组合请求双手持。</summary>
    public string R1 = "R1";
    /// <summary>右扳机的按钮名，当前输出右手重攻击输入。</summary>
    public string R2 = "R2";
    /// <summary>右摇杆按下的按钮名，用于锁定及锁定键长按判断。</summary>
    public string R3 = "R3";
    /// <summary>左肩键的按钮名，当前输出左手轻击和持续防御输入。</summary>
    public string L1 = "L1";
    /// <summary>左扳机的按钮名，当前输出左手重攻击输入。</summary>
    public string L2 = "L2";
    /// <summary>左摇杆按下的按钮名，用于打开背包排序。</summary>
    public string L3 = "L3";

    /// <summary>输入源按项目现有PS原生编号映射，默认用JoystickButton9读取Options；玩家可在Inspector校准实机编号。</summary>
    [Header("主菜单按键（PS手柄Options）")]
    public KeyCode InventoryToggleKey = KeyCode.JoystickButton9;


    /// <summary>Cross按钮的状态机，用于区分短按闪避与长按快跑。</summary>
    public ButtonClass buttonClassRun = new ButtonClass();
    /// <summary>R3按钮的状态机，用于产生锁定按下和长按请求。</summary>
    public ButtonClass buttonClassLockOn = new ButtonClass();
    /// <summary>暂停期间使用过的右摇杆按下必须先松开，恢复游戏后才能再次触发锁定。</summary>
    private bool _ignoreLockUntilRelease;

    /// <summary>Triangle按钮的状态机，使用真实时间判断短按交互与长按随身包。</summary>
    [Header("交互与随身包（默认长按0.3秒）")]
    public ButtonClass buttonClassAction = new ButtonClass();
    /// <summary>输入源记录本轮Triangle按压是否参与过方向组合、随身包模式或与R1的组合尝试。 玩家松开Triangle时，输入源若发现该标记为true，就不补发短按交互；下一次新按Triangle时重置。</summary>
    private bool interactionChordUsed;

    /// <summary>输入源组件停用时将该标记设为true；组件重新启用后，输入源先忽略旧Triangle按压的交互、随身包和双手持请求。 玩家松开Triangle后，输入源解除忽略；这次松开也不发交互，下一轮新按压才正常处理。</summary>
    private bool ignoreInteractionUntilRelease;

    /// <summary>输入源记录本轮Triangle按压是否已经产生过双手持请求；该标记不表示装备系统已经完成切换。 输入源据此禁止本轮后续随身包模式；释放交互由上面的interactionChordUsed阻止，下一次新按Triangle时重置。</summary>
    private bool twoHandChordUsed;

    /// <summary>十字键在当前项目中是轴，不是四个独立Button；记录原始方向，自己判断按下沿。</summary>
    private const float DPadPressThreshold = 0.5f;
    /// <summary>上一帧十字键是否处于向左状态，用于检测本帧新按下。</summary>
    private bool previousDPadLeft;
    /// <summary>上一帧十字键是否处于向右状态，用于检测本帧新按下。</summary>
    private bool previousDPadRight;
    /// <summary>上一帧十字键是否处于向上状态，用于检测本帧新按下。</summary>
    private bool previousDPadUp;
    /// <summary>上一帧十字键是否处于向下状态，用于检测本帧新按下。</summary>
    private bool previousDPadDown;

    /// <summary>手柄使用右摇杆切换锁定目标</summary>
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

        HasMovementInput = targetDirectionForward * targetDirectionForward + targetDirectionRight * targetDirectionRight > 0.01f;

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

        ReadDodgeButton(buttonClassRun, Input.GetButton(Cross));
        jump = Input.GetButtonDown(Circle);

        RT = Input.GetButtonDown(R2);
        HeavyAttackHeld = Input.GetButton(R2);
        RightDefenseHeld = Input.GetButton(R1);
        LB = Input.GetButtonDown(L1);
        LT = Input.GetButton(L2);
        LeftHeavyAttackPressed = Input.GetButtonDown(L2);
        LeftHeavyAttackHeld = LT;
        defense = Input.GetButton(L1);

        // R3 短按锁定，长按取消锁定
        bool lockHeld = Input.GetButton(R3);
        if (Time.timeScale <= 0 || !lockHeld) _ignoreLockUntilRelease = lockHeld;
        buttonClassLockOn.Tick(lockHeld && !_ignoreLockUntilRelease);
        lockOn = buttonClassLockOn.OnPressed;
        lockOnLongPress = buttonClassLockOn.OnLongPress;

        ReadInventoryRequests();
    }

    /// <summary>方向轴按下沿分流到普通切换或长按随身包；短按Triangle松开时交互。</summary>
    private void ReadInventoryRequests()
    {
        // 标记：本次背包输入是否是在游戏暂停（timeScale <= 0）时捕获的。
        InventoryRequestsCapturedWhilePaused = Time.timeScale <= 0;

        // Options 与键盘 Esc 共用一级菜单开关。
        MainMenuRequested = Input.GetKeyDown(InventoryToggleKey);
        InventoryOpenRequested = false;

        // Circle在暂停界面中返回上一层；游戏中仍保留跳跃用途。
        InventoryCloseRequested = false;
        InventoryCancelRequested = InventoryRequestsCapturedWhilePaused && Input.GetButtonDown(Circle);
        InventoryUnequipRequested = InventoryRequestsCapturedWhilePaused && Input.GetButtonDown(Square);
        MenuShortcuts = InventoryInputRequest.None;
        if (InventoryRequestsCapturedWhilePaused)
        {
            if (Input.GetButtonDown(L1)) MenuShortcuts |= InventoryInputRequest.PreviousCategory;
            if (Input.GetButtonDown(R1)) MenuShortcuts |= InventoryInputRequest.NextCategory;
            if (Input.GetButtonDown(L2)) MenuShortcuts |= InventoryInputRequest.PreviousInventoryPage;
            if (Input.GetButtonDown(R2)) MenuShortcuts |= InventoryInputRequest.NextInventoryPage;
            if (Input.GetButtonDown(L3)) MenuShortcuts |= InventoryInputRequest.SortInventory;
            if (Input.GetButtonDown(Triangle)) MenuShortcuts |= InventoryInputRequest.ToggleRightSummary;
            if (Input.GetButtonDown(R3)) MenuShortcuts |= InventoryInputRequest.ToggleCompactDisplay;
        }

        // 将“切换背包”请求直接映射为统一的 InventoryToggleRequest。
        // 上层只需要读取 InventoryToggleRequest 即可知道本帧是否有背包开关操作，无需关心具体来源。
        InventoryToggleRequest = MainMenuRequested;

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

        // 手柄输入源更新Triangle的按键状态机，使用真实时间步长；游戏暂停时该计时仍可推进。
        buttonClassAction.Tick(Input.GetButton(Triangle), Time.unscaledDeltaTime);
        // 输入源读取Triangle当前是否按住；IsPressing不是“已经长按”，短按期间也为true。
        bool modifierHeld = buttonClassAction.IsPressing;

        // 玩家新按下Triangle的这一帧，输入源重置两个组合标记。
        if (buttonClassAction.OnPressed)
        {
            interactionChordUsed = false;
            twoHandChordUsed = false;
        }

        // 判断 R1 是否刚按下
        bool rightAttackPressed = Input.GetButtonDown(R1);

        // Triangle 正按住, R1 刚按下: 双持
        ToggleTwoHandRequest = !ignoreInteractionUntilRelease && modifierHeld && rightAttackPressed;
        ToggleTwoHandLeftRequest = !ignoreInteractionUntilRelease && modifierHeld && LB;
        LB &= !modifierHeld;
        defense &= !modifierHeld;

        // Triangle 没有按住, R1 刚按下: 普通右手轻击
        RB = rightAttackPressed && !modifierHeld;
        RT &= !modifierHeld;
        LT &= !modifierHeld;
        RightDefenseHeld &= !modifierHeld;
        HeavyAttackHeld &= !modifierHeld;
        LeftHeavyAttackPressed &= !modifierHeld;
        LeftHeavyAttackHeld &= !modifierHeld;

        // 一旦产生双手持请求，就记住本轮 Triangle 已用于该组合。即使随后松开 R1，标记也保留。
        // 作用：阻止本轮再进入随身包模式。
        if (ToggleTwoHandRequest || ToggleTwoHandLeftRequest) twoHandChordUsed = true;

        // 只要 Triangle 和 R1 同时按住，不管 R1 是不是刚按下、不管有没有产生双手持请求，都把 interactionChordUsed 标记为 true。
        // 这样松开 Triangle 时，InteractRequest 的条件里 !interactionChordUsed 就是 false，不会触发交互。
        if (modifierHeld && (Input.GetButton(R1) || Input.GetButton(L1))) interactionChordUsed = true;

        // 输入源在以下条件全部成立时维持随身包模式：
        // 不在“恢复后屏蔽期”
        // 本轮没产生过双手持请求
        // Triangle 仍按住
        // 短按计时已结束（超过 0.3 秒，确认长按）
        // PouchMode是持续状态，不是OnLongPress的一帧脉冲，也不代表打开背包或已经使用道具。
        PouchMode = !ignoreInteractionUntilRelease && !twoHandChordUsed &&
            modifierHeld && !buttonClassAction.IsDelaying;

        // 即使没有实际方向使用请求，只要方向键按住或 PouchMode 成立,就记录
        if (modifierHeld && (left || right || up || down || PouchMode)) interactionChordUsed = true;

        // 判断短按交互,不直接拾取/开箱；计时达到阈值后松开不会发短按交互。
        InteractRequest = !ignoreInteractionUntilRelease && buttonClassAction.OnReleased &&
            buttonClassAction.IsDelaying && !interactionChordUsed;

        // 输入源在确认Triangle当前未按住后解除恢复屏蔽；该步骤放在InteractRequest判断之后，避免这次松开发幽灵交互。
        // 输入源在下一轮新按Triangle时才重置两个组合标记，不在这里清除它们。
        if (!modifierHeld) ignoreInteractionUntilRelease = false;

        // 只有“这一帧有、上一帧没有”才是新按下；按住Triangle时屏蔽普通切换。
        // 只有当十字键左方向新按下，并且 Triangle 键没有按住时，才生成一次“切换左手武器/盾牌”的请求。
        SwitchLeftHandRequest = leftPressed && !modifierHeld;
        SwitchRightHandRequest = rightPressed && !modifierHeld;
        SwitchSpellRequest = upPressed && !modifierHeld;
        QuickbarCycleRequest = downPressed && !modifierHeld;
        // 长按三角键进入随身包模式后，方块键不使用主栏物品；玩家松开三角键后需要重新按方块键才会使用。
        QuickbarUseRequest = Input.GetButtonDown(Square) && !PouchMode;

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
    /// <summary>手柄输入源取消本轮Triangle组合，等待Triangle松开；不修改按键状态机的计时规则。</summary>
    public override void SuppressInteractionUntilRelease()
    {
        ignoreInteractionUntilRelease = true;
        InteractRequest = false;
        PouchMode = false;
        pouchUse1 = pouchUse2 = pouchUse3 = pouchUse4 = pouchUse5 = pouchUse6 = false;
        ToggleTwoHandRequest = ToggleTwoHandLeftRequest = false;
    }

    private void OnDisable()
    {
        SuppressInteractionUntilRelease();
        SuppressLocomotionUntilRelease();
        MainMenuRequested = InventoryToggleRequest = InventoryOpenRequested = InventoryCloseRequested = InventoryCancelRequested = false;
        InventoryUnequipRequested = false;
        MenuShortcuts = InventoryInputRequest.None;
    }
}
