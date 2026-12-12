using UnityEngine;
using UnityEngine.Serialization;

/// <summary>键盘、手柄和玩家输入代理共用的视角、锁定、交互、背包输入与平滑缓存；敌人不继承此类。</summary>
public abstract class PlayerInputInterface : UserInputInterface
{
    /// <summary>当前设备是否有未经平滑的移动输入，供闪避选择翻滚或后跳。</summary>
    public bool HasMovementInput { get; protected set; }
    /// <summary>短按闪避松手时的世界方向，直接取当前方向键或摇杆输入。</summary>
    internal Vector3 DodgeDirection { get; set; }
    /// <summary>本设备的重击键或组合键当前仍按住。一次按下请求继续由RT提供。</summary>
    public bool HeavyAttackHeld { get; protected set; }
    /// <summary>左手重击本帧刚按下；与持续的LT分开，避免按住后反复起手。</summary>
    public bool LeftHeavyAttackPressed { get; protected set; }
    /// <summary>左手重击键仍按住，供左手剑蓄力判断松手。</summary>
    public bool LeftHeavyAttackHeld { get; protected set; }
    /// <summary>右手轻击键仍按住；右手装备盾牌时用于持续举盾。</summary>
    public bool RightDefenseHeld { get; protected set; }
    /// <summary>输入恢复后是否需要先松开旧闪避按压。</summary>
    private bool ignoreDodgeUntilRelease;

    /// <summary>输入代理取消当前动作请求，并要求旧闪避按压先释放；跳跃直接使用按下信号，无需等待释放标记。</summary>
    public void SuppressLocomotionUntilRelease()
    {
        ignoreDodgeUntilRelease = true;
        jump = roll = run = false;
    }

    /// <summary>两个设备共用短按闪避、长按快跑的判断；跳跃由各输入源直接读取按下信号。</summary>
    protected void ReadDodgeButton(ButtonClass dodgeButton, bool dodgeHeld)
    {
        dodgeButton.Tick(dodgeHeld);
        if (Time.timeScale <= 0 || !inputEnabled) SuppressLocomotionUntilRelease();
        roll = !ignoreDodgeUntilRelease && dodgeButton.OnReleased && dodgeButton.IsDelaying;
        DodgeDirection = roll && HasMovementInput
            ? (targetDirectionForward * transform.forward + targetDirectionRight * transform.right).normalized
            : Vector3.zero;
        run = !ignoreDodgeUntilRelease &&
            ((dodgeButton.IsPressing && !dodgeButton.IsDelaying) || (run && dodgeButton.IsExtending));
        // 本次释放只解除屏蔽，不作为新的闪避；下一轮按压才能重新触发动作。
        if (!dodgeHeld) ignoreDodgeUntilRelease = false;
    }

    /// <summary>控制摄像机上下的输入值。</summary>
    [Header("视角控制信号")]
    public float JForward;
    /// <summary>控制摄像机左右的输入值。</summary>
    public float JRight;
    /// <summary>是否启用视角控制输入（键鼠对应鼠标、手柄对应右摇杆）。</summary>
    public bool CameraInputEnabled = true;

    /// <summary>玩家输入源发送的短按交互请求，不表示角色正在执行所有动作；Unity仍将旧action字段读取到这个字段。</summary>
    [Header("玩家交互请求")]
    [FormerlySerializedAs("action")]
    public bool InteractRequest;

    /// <summary>锁定按键状态。</summary>
    [Header("玩家锁定输入")]
    public bool lockOn;
    /// <summary>锁定键超过长按阈值时产生的一次性请求。</summary>
    public bool lockOnLongPress;
    /// <summary>滚轮向上时lockOnSwitch大于0，滚轮向下时小于0；镜头控制器用正负值选择锁定切换方向。</summary>
    public float lockOnSwitch;
    /// <summary>当前玩家输入类型是否使用右摇杆切换锁定目标；键盘默认不使用，手柄覆盖为使用。</summary>
    public virtual bool UseRightStickLockSwitch => false;

    /// <summary>当前玩家输入源采集的原始前后方向输入，尚未经过平滑处理。</summary>
    protected float targetDirectionForward;
    /// <summary>当前玩家输入源采集的原始左右方向输入，尚未经过平滑处理。</summary>
    protected float targetDirectionRight;
    /// <summary>前后方向SmoothDamp平滑计算使用的速度引用，由平滑函数更新。</summary>
    protected float velocityForward;
    /// <summary>左右方向SmoothDamp平滑计算使用的速度引用，由平滑函数更新。</summary>
    protected float velocityRight;

    /// <summary>本帧是否有主菜单开合或界面返回请求。</summary>
    [Header("背包输入请求（输入源采集，输入代理通过快照传递）")]
    public bool InventoryToggleRequest;
    /// <summary>输入源采集切换左手已配置武器/盾牌的单帧请求；输入代理只通过快照传递，实际换装留装备系统处理。</summary>
    public bool SwitchLeftHandRequest;
    /// <summary>切换右手已配置武器/盾牌的单帧请求；不代表轻击。</summary>
    public bool SwitchRightHandRequest;
    /// <summary>切换法术/祷告的单帧意图；本期没有法术系统消费它。</summary>
    public bool SwitchSpellRequest;
    /// <summary>切换主栏选中格的单帧请求；只选择，不使用道具。</summary>
    public bool QuickbarCycleRequest;
    /// <summary>使用主栏当前选中道具的单帧请求；不在输入层决定槽下标。</summary>
    public bool QuickbarUseRequest;
    /// <summary>长按E/△后且仍按住的随身包模式状态；不是单帧使用请求，也不是背包打开状态。</summary>
    public bool PouchMode;
    /// <summary>随身包第1格的单帧使用请求；不在采集层执行Use。</summary>
    public bool pouchUse1;
    /// <summary>随身包第2格的单帧使用请求；输入层不执行道具使用。</summary>
    public bool pouchUse2;
    /// <summary>随身包第3格的单帧使用请求；输入层不执行道具使用。</summary>
    public bool pouchUse3;
    /// <summary>随身包第4格的单帧使用请求；输入层不执行道具使用。</summary>
    public bool pouchUse4;
    /// <summary>随身包第5格的单帧使用请求；输入层不执行道具使用。</summary>
    public bool pouchUse5;
    /// <summary>随身包第6格的单帧使用请求；输入层不执行道具使用。</summary>
    public bool pouchUse6;
    /// <summary>输入源采集右手武器单/双手持握的单帧请求，输入代理只通过快照传递；装备系统仅在背包关闭且角色状态允许时执行。
    /// Unity兼容旧字段名twoHand；该字段只请求切换，不保存当前持械状态。</summary>
    [FormerlySerializedAs("twoHand")]
    public bool ToggleTwoHandRequest;
    /// <summary>本帧请求切换左槽武器的双手持握。</summary>
    public bool ToggleTwoHandLeftRequest;

    /// <summary>Esc 或 Options 发起的主菜单开关请求，由输入快照交给角色控制器。</summary>
    public bool MainMenuRequested { get; protected set; }
    /// <summary>背包直达请求，供已有输入调用读取。当前键盘菜单入口使用 Esc。</summary>
    public bool InventoryOpenRequested { get; protected set; }
    /// <summary>键盘 Q 或 Backspace 请求，在界面中返回上一层。</summary>
    public bool InventoryCloseRequested { get; protected set; }
    /// <summary>手柄Circle返回当前界面的上一层；根主菜单或直达背包返回游戏。</summary>
    public bool InventoryCancelRequested { get; protected set; }
    /// <summary>原始输入源记录本次采集时游戏是否暂停；输入代理不能在同帧恢复游戏后转发暂停期旧动作。</summary>
    public bool InventoryRequestsCapturedWhilePaused { get; protected set; }

    /// <summary>玩家输入源在背包开关时取消本轮交互组合，等待交互键松开；键盘与手柄分别实现，输入代理不采集该组合。</summary>
    public virtual void SuppressInteractionUntilRelease() { }
}
