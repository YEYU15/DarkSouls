using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 玩家输入控制脚本
/// 负责读取键盘输入，进行平滑处理，并输出给其他组件（如动画控制器、移动控制）使用
/// </summary>
public class KeyboardInput : PlayerInputInterface
{
    /// <summary>角色向前移动的键名，默认W。</summary>
    [Header("键盘设置")]
    public string KeyUp = "w";
    /// <summary>角色向后移动的键名，默认S。</summary>
    public string KeyDown = "s";
    /// <summary>角色向左移动的键名，默认A。</summary>
    public string KeyLeft = "a";
    /// <summary>角色向右移动的键名，默认D。</summary>
    public string KeyRight = "d";

    /// <summary>闪避和快跑共用按键，默认左Shift；已有场景需要同步Inspector配置。</summary>
    public string KeyA = "left shift";
    /// <summary>独立跳跃按键，按下时请求一次跳跃。</summary>
    public string KeyJump = "space";
    /// <summary>右手攻击的键名，默认鼠标左键；配合左Ctrl输出重攻击。</summary>
    public string KeyB = "mouse 0";
    /// <summary>交互修饰键的键名，默认E，用于短按交互和长按随身包。</summary>
    public string KeyC = "e";
    /// <summary>左手攻击及防御的键名，默认鼠标右键；配合左Ctrl输出重攻击。</summary>
    public string KeyD = "mouse 1";

    /// <summary>鼠标水平移动转换为视角输入时使用的灵敏度倍率。</summary>
    [Header("鼠标设置")]
    public float MouseSensitivityX = 10.0f;
    /// <summary>鼠标纵向移动转换为视角输入时使用的灵敏度倍率。</summary>
    public float MouseSensitivityY = 10.0f;

    /// <summary>锁定操作的键名，默认Q。</summary>
    [Header("黑魂键位")]
    public string KeyLockOn = "q";

    /// <summary>翻滚与奔跑共用按键的状态机，不再用于生成跳跃。</summary>
    public ButtonClass buttonClassRun = new ButtonClass();
    /// <summary>锁定按键的状态机，用于产生按下和长按请求。</summary>
    public ButtonClass buttonClassLockOn = new ButtonClass();

    /// <summary>交互按键的状态机，使用真实时间判断短按交互与长按随身包。</summary>
    [Header("交互与随身包（默认长按0.3秒）")]
    public ButtonClass buttonClassAction = new ButtonClass();

    /// <summary>本次按住 E 期间是否已经使用过方向键组合（长按随身包）。 为 true 时，松开 E 不再补发短按交互，避免“长按+方向”后误触发交互。</summary>
    private bool interactionChordUsed;
    /// <summary>记录本次按住E期间是否用了双手持握组合。</summary>
    private bool twoHandChordUsed;
    /// <summary>组件重新启用后，先等待 E 键松开再允许交互。 防止重新启用瞬间，上一轮残留的 E 状态被误判为一次新的短按交互。</summary>
    private bool ignoreInteractionUntilRelease;
    /// <summary>本轮锁定键按压发生在菜单中，松开前不触发游戏内锁定。</summary>
    private bool lockOnHeldInMenu;
    /// <summary>当前帧由键盘采集的菜单内快捷动作。</summary>
    internal InventoryInputRequest MenuShortcuts { get; private set; }

    /// <summary>验收面板占用的屏幕宽度。鼠标位于面板内时，点击按钮不触发攻击。</summary>
    public float combatPanelWidth;
    /// <summary>游玩期间玩家是否正按住左Alt或右Alt键以临时解锁并显示鼠标光标（用于点击右上角快捷传送等界面按钮）。</summary>
    public bool IsCursorOverrideHeld { get; private set; }

    void Update()
    {
        IsCursorOverrideHeld = Time.timeScale > 0f && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));

        if (CameraInputEnabled && !IsCursorOverrideHeld)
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

        ReadDodgeButton(buttonClassRun, Input.GetKey(KeyA));
        jump = Input.GetKeyDown(KeyJump);

        bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool combatClick = !IsCursorOverrideHeld && !pointerOverUi && (combatPanelWidth <= 0 || Input.mousePosition.x >= combatPanelWidth);

        // 鼠标左键：右手轻击；Ctrl+鼠标左键：右手重击
        RB = combatClick && Input.GetKeyDown(KeyB) && !Input.GetKey("left ctrl");
        RT = combatClick && Input.GetKeyDown(KeyB) && Input.GetKey("left ctrl");
        HeavyAttackHeld = combatClick && Input.GetKey(KeyB) && Input.GetKey("left ctrl");
        RightDefenseHeld = combatClick && Input.GetKey(KeyB) && !Input.GetKey("left ctrl");

        // 鼠标右键：左手轻击/防御；Ctrl+鼠标右键：左手重击/战技架势
        LB = combatClick && Input.GetKeyDown(KeyD) && !Input.GetKey("left ctrl");
        LT = combatClick && Input.GetKey(KeyD) && Input.GetKey("left ctrl");
        LeftHeavyAttackPressed = combatClick && Input.GetKeyDown(KeyD) && Input.GetKey("left ctrl");
        LeftHeavyAttackHeld = LT;
        defense = combatClick && Input.GetKey(KeyD) && !Input.GetKey("left ctrl");

        // Q 键：短按切换锁定目标，长按取消锁定
        bool lockOnHeld = Input.GetKey(KeyLockOn);
        if (!lockOnHeld) lockOnHeldInMenu = false;
        else if (Time.timeScale <= 0) lockOnHeldInMenu = true;
        buttonClassLockOn.Tick(lockOnHeld);
        lockOn = !lockOnHeldInMenu && buttonClassLockOn.OnPressed;
        lockOnLongPress = !lockOnHeldInMenu && buttonClassLockOn.OnLongPress;

        // 鼠标滚轮：在锁定目标间切换
        lockOnSwitch = Input.GetAxis("Mouse ScrollWheel");

        ReadInventoryRequests();
    }

    /// <summary>采集开合、方向和长按随身包；短按松开交互，不引用背包/UI或执行物品逻辑。</summary>
    private void ReadInventoryRequests()
    {
        InventoryRequestsCapturedWhilePaused = Time.timeScale <= 0;
        // Windows 官方菜单键位。Esc 打开一级菜单，Q 或 Backspace 在菜单中返回。
        InventoryOpenRequested = false;
        MainMenuRequested = Input.GetKeyDown(KeyCode.Escape);
        InventoryCloseRequested = InventoryRequestsCapturedWhilePaused &&
            (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Backspace));
        InventoryToggleRequest = MainMenuRequested || InventoryCloseRequested;
        MenuShortcuts = InventoryInputRequest.None;
        if (InventoryRequestsCapturedWhilePaused)
        {
            if (Input.GetKeyDown(KeyCode.R)) MenuShortcuts |= InventoryInputRequest.KeyboardUnequip;
            if (Input.GetKeyDown(KeyCode.Z)) MenuShortcuts |= InventoryInputRequest.PreviousCategory;
            if (Input.GetKeyDown(KeyCode.X)) MenuShortcuts |= InventoryInputRequest.NextCategory;
            if (Input.GetKeyDown(KeyCode.C)) MenuShortcuts |= InventoryInputRequest.PreviousInventoryPage;
            if (Input.GetKeyDown(KeyCode.V)) MenuShortcuts |= InventoryInputRequest.NextInventoryPage;
            if (Input.GetKeyDown(KeyCode.T)) MenuShortcuts |= InventoryInputRequest.SortInventory;
            if (Input.GetKeyDown(KeyCode.F)) MenuShortcuts |= InventoryInputRequest.ToggleRightSummary;
            if (Input.GetKeyDown(KeyCode.Y)) MenuShortcuts |= InventoryInputRequest.ToggleCompactDisplay;
        }

        // 更新E键状态，读取方向键是否刚按下、是否一直按住
        buttonClassAction.Tick(Input.GetKey(KeyC), Time.unscaledDeltaTime);
        bool modifierHeld = buttonClassAction.IsPressing;
        bool upPressed = Input.GetKeyDown(KeyCode.UpArrow);
        bool downPressed = Input.GetKeyDown(KeyCode.DownArrow);
        bool leftPressed = Input.GetKeyDown(KeyCode.LeftArrow);
        bool rightPressed = Input.GetKeyDown(KeyCode.RightArrow);
        bool anyDirectionHeld = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) ||
            Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);

        // 判断长按模式和短按交互：长按进入选择模式；短按交互；组合结束不会重新交互
        if (buttonClassAction.OnPressed) interactionChordUsed = false;
        bool gripModifierHeld = Input.GetKey(KeyCode.E);
        if (!gripModifierHeld) twoHandChordUsed = false;
        ToggleTwoHandLeftRequest = !ignoreInteractionUntilRelease && gripModifierHeld && Input.GetMouseButtonDown(1);
        ToggleTwoHandRequest = !ignoreInteractionUntilRelease && gripModifierHeld && Input.GetMouseButtonDown(0);
        if (gripModifierHeld && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
        {
            interactionChordUsed = twoHandChordUsed = true;
            RB = RT = LB = LT = defense = false;
            RightDefenseHeld = HeavyAttackHeld = LeftHeavyAttackPressed = LeftHeavyAttackHeld = false;
        }

        // 判断是否进入“随身包模式”（长按 E 成功）。
        // 条件：
        // !ignoreInteractionUntilRelease —— 不在“刚恢复”的屏蔽期：ignoreInteractionUntilRelease 为 false。组件刚重新启用时它是 true，必须等玩家先松开一次 E 才会解除，防止旧按键状态误进模式。
        // modifierHeld                   —— E 键当前被按住。
        // !buttonClassAction.IsDelaying  —— 已经过了短按判断窗口（默认 0.3 秒），确认是长按。
        // 三个条件同时满足，PouchMode 才为 true，方向键才会变成随身包使用键。
        PouchMode = !ignoreInteractionUntilRelease && !twoHandChordUsed && modifierHeld && !buttonClassAction.IsDelaying;

        // 即使还未等满 0.3 秒，只要 E 按住期间碰了方向键，就标记“组合已用”。
        // anyDirectionHeld：任意方向键当前被按住。
        // PouchMode：已经进入长按模式。
        // 两者满足其一，就说明这次按 E 不是为了单纯交互，而是为了组合操作。
        if (modifierHeld && (anyDirectionHeld || PouchMode)) interactionChordUsed = true;

        // 判断是否触发“短按交互”（InteractRequest）。
        // 条件：
        // !ignoreInteractionUntilRelease —— 不在“恢复后等待松手”的屏蔽期。
        // buttonClassAction.OnReleased   —— E 键刚刚松开。
        // buttonClassAction.IsDelaying   —— 松开时仍处于短按判断窗口内（没按够长按时间）。
        // !interactionChordUsed          —— 本次按住期间没有用过方向键组合。
        // 四个条件同时满足，才认为玩家是“短按 E 松开”，触发交互。
        InteractRequest = !ignoreInteractionUntilRelease && buttonClassAction.OnReleased &&
            buttonClassAction.IsDelaying && !interactionChordUsed;

        // 组件重新启用后，先等旧 E 松开；本次松开也不能变成短按交互。
        // 当 E 键完全松开时，清除 ignoreInteractionUntilRelease 标记。
        // 这样下一次再按 E，才会恢复正常交互判断。
        if (!modifierHeld) ignoreInteractionUntilRelease = false;

        // E 没按住时，方向键才走普通切换（左手/右手武器、法术、快捷栏）。
        // !modifierHeld 表示“修饰键 E 当前没有被按住”。
        // 如果 E 按住，方向键交给上面的 PouchMode 处理，这里全部屏蔽，避免同时触发两套功能。
        // 注意：GetKeyDown 仍然每帧都在读，只是这里用 !modifierHeld 过滤掉了 E 按住时的情况。
        SwitchLeftHandRequest = leftPressed && !modifierHeld;
        SwitchRightHandRequest = rightPressed && !modifierHeld;
        SwitchSpellRequest = upPressed && !modifierHeld;
        QuickbarCycleRequest = downPressed && !modifierHeld;

        // 长按E进入随身包模式后，F不使用主栏物品；玩家松开E后需要重新按F才会使用。
        QuickbarUseRequest = Input.GetKeyDown(KeyCode.F) && !PouchMode;

        // 上1、下2、左3、右4：只认模式中的新按下，进入模式不补发已按住的方向。
        pouchUse1 = PouchMode && upPressed;
        pouchUse2 = PouchMode && downPressed;
        pouchUse3 = PouchMode && leftPressed;
        pouchUse4 = PouchMode && rightPressed;
        pouchUse5 = false;
        pouchUse6 = false;
    }

    /// <summary> 
    /// 键盘输入源在背包开关或组件停用时取消旧E组合，等待E完全松开一次，再恢复交互判断。
    /// 打开背包不禁用输入源组件，否则无法继续采集关闭请求。
    /// </summary>
    public override void SuppressInteractionUntilRelease()
    {
        ignoreInteractionUntilRelease = true;
        InteractRequest = false;
        ToggleTwoHandRequest = ToggleTwoHandLeftRequest = false;
        PouchMode = false;
        pouchUse1 = pouchUse2 = pouchUse3 = pouchUse4 = pouchUse5 = pouchUse6 = false;
    }

    private void OnDisable()
    {
        IsCursorOverrideHeld = false;
        MenuShortcuts = InventoryInputRequest.None;
        SuppressInteractionUntilRelease();
        SuppressLocomotionUntilRelease();
    }
}
