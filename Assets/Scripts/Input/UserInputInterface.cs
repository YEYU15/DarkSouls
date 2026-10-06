using UnityEngine;
using UnityEngine.Serialization;

public abstract class UserInputInterface : MonoBehaviour
{
    /// <summary>当前平滑后的前后方向输入值</summary>
    [Header("角色运动输出信号")]
    public float DirectionForward;
    /// <summary>当前平滑后的左右方向输入值</summary>
    public float DirectionRight;
    /// <summary>输入向量的总长度 (用于驱动动画 BlendTree 的速度表现)</summary>
    public float DirectionMagnitude;
    /// <summary>基于当前物体朝向的世界空间移动方向向量 (用于驱动物理或模型位移)</summary>
    public Vector3 DirectionVector;

    /// <summary>控制摄像机上下的输入值</summary>
    [Header("视角控制信号")]
    public float JForward;
    /// <summary>控制摄像机左右的输入值</summary>
    public float JRight;

    /// <summary>是否启用视角控制输入（键鼠对应鼠标、手柄对应右摇杆）</summary>
    public bool CameraInputEnabled = true;

    /// <summary>普通角色动作的输入开关；关闭时仍允许特定背包请求，视角另由CameraInputEnabled控制。</summary>
    [Header("玩家操作与状态标记")]
    public bool inputEnabled = true;
    /// <summary>奔跑按键状态</summary>
    public bool run;
    /// <summary>跳跃按键状态</summary>
    public bool jump;
    // public bool attack;
    /// <summary>输入源输出的持续防御信号，不表示防御动画已经生效。</summary>
    public bool defense;
    /// <summary>输入源发送短按交互请求；该字段不表示角色正在执行所有动作。 Unity读取旧场景/预制体的action字段时，仍把保存值对应到这个新字段。</summary>
    [FormerlySerializedAs("action")]
    public bool InteractRequest;
    /// <summary>输入源输出的单帧翻滚请求，角色控制器根据当前状态决定是否执行。</summary>
    public bool roll;
    /// <summary>左手轻攻击的单帧请求；键盘默认鼠标右键，手柄默认L1。</summary>
    public bool LB;
    /// <summary>左手重攻击的持续输入；键盘默认Shift加鼠标右键，手柄默认L2。</summary>
    public bool LT;
    /// <summary>右手轻攻击的单帧请求；键盘默认鼠标左键，手柄默认R1。</summary>
    public bool RB;
    /// <summary>右手重攻击的持续输入；键盘默认Shift加鼠标左键，手柄默认R2。</summary>
    public bool RT;
    /// <summary>锁定按键状态</summary>
    public bool lockOn;
    /// <summary>锁定键超过长按阈值时产生的一次性请求。</summary>
    public bool lockOnLongPress;
    /// <summary>滚轮向上时 lockOnSwitch &gt; 0，切换到上一个锁定目标；滚轮向下时切换到下一个</summary>
    public float lockOnSwitch;

    /// <summary>背包开合请求的单帧聚合信号。本帧是否有背包开合相关请求，包含 Tab、Options 和 Esc。</summary>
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
    /// <summary>随身包第1格的单帧使用请求，下同；不在采集层执行Use。</summary>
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

    /// <summary>Tab/Options来源的背包请求，不包含Esc；虽命名为Open，当前仍表示打开或关闭背包的单帧请求。</summary>
    public bool InventoryOpenRequested { get; protected set; }
    /// <summary>只关闭来源元信息：键盘Esc；未来弹窗取消优先，不能用于打开背包。</summary>
    public bool InventoryCloseRequested { get; protected set; }

    /// <summary>原始输入源记录本次采集时游戏是否暂停；输入代理不能在同帧恢复游戏后转发暂停期旧动作。</summary>
    public bool InventoryRequestsCapturedWhilePaused { get; protected set; }

    /// <summary>输入源在背包开关时取消本轮交互组合，等待交互键松开；默认输入类型没有该组合。</summary>
    public virtual void SuppressInteractionUntilRelease() { }

    /// <summary>当前输入类型是否使用右摇杆切换锁定目标；默认不使用。</summary>
    [Header("锁定切换输入源")]
    public virtual bool UseRightStickLockSwitch => false;

    /// <summary>当前输入源采集的原始前后方向输入，尚未经过平滑处理。</summary>
    [Header("平滑过渡缓存 (内部计算使用)")]
    protected float targetDirectionForward;
    /// <summary>当前输入源采集的原始左右方向输入，尚未经过平滑处理。</summary>
    protected float targetDirectionRight;
    /// <summary>前后方向SmoothDamp平滑计算使用的速度引用，由平滑函数更新。</summary>
    protected float velocityForward;
    /// <summary>左右方向SmoothDamp平滑计算使用的速度引用，由平滑函数更新。</summary>
    protected float velocityRight;

    // 把方形输入区域映射成半径为 1 的圆形
    protected Vector2 SquareToCircle(Vector2 input)
    {
        Vector2 output = Vector2.zero;
        // 将方形内的点映射到单位圆内，且保持方向不变
        output.x = input.x * Mathf.Sqrt(1 - (input.y * input.y) / 2.0f);
        output.y = input.y * Mathf.Sqrt(1 - (input.x * input.x) / 2.0f);

        return output;
    }

    protected void CalculateDirectionMagVec()
    {
        // 将方形输入区域映射成圆形，避免斜向移动时速度过快
        // 采用新的变量，避免把映射的结果反写回插值变量中
        Vector2 tempOutput = SquareToCircle(new Vector2(DirectionRight, DirectionForward));
        float tempDirectionRight = tempOutput.x;
        float tempDirectionForward = tempOutput.y;

        // 计算输入向量的长度
        DirectionMagnitude = Mathf.Sqrt(tempDirectionForward * tempDirectionForward + tempDirectionRight * tempDirectionRight);

        // 计算最终的世界坐标方向
        DirectionVector = tempDirectionForward * transform.forward + tempDirectionRight * transform.right;
    }
}
