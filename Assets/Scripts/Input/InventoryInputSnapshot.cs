using System;

/// <summary>背包输入请求的种类；位标记允许同帧保存多种请求，并把两设备的同种请求去重。</summary>
// 每种请求占一个不同的二进制位：1 << 0是1，1 << 1是2，1 << 2是4，以此类推。
// 输入代理用 | 合并多个请求，用 & 检查/筛选请求；[Flags]让枚举按这种组合方式显示。
[Flags]
public enum InventoryInputRequest
{
    // None表示没有任何请求，不占用请求位。
    None = 0,

    // 背包直达保留给已有调用，Q 和 Backspace 在界面中逐层返回。
    OpenInventory = 1 << 0,
    CloseInventory = 1 << 1,

    // 普通四方向分别请求切左手、切右手、切法术和切主栏道具，不直接使用物品。
    SwitchLeftHand = 1 << 2,
    SwitchRightHand = 1 << 3,
    SwitchSpell = 1 << 4,
    CycleQuickbar = 1 << 5,

    // 输入层只记录“使用当前主栏格”；后续背包逻辑才决定当前是哪一格、绑定了什么物品。
    UseQuickbarCurrent = 1 << 6,

    // 随身包1～6分别记录；当前方向快捷键只用前四格，后两格暂不分配方向键。
    UsePouch1 = 1 << 7,
    UsePouch2 = 1 << 8,
    UsePouch3 = 1 << 9,
    UsePouch4 = 1 << 10,
    UsePouch5 = 1 << 11,
    UsePouch6 = 1 << 12,

    // 双手持和短按交互只记录操作意图，不表示装备已经切换或交互已经执行。
    ToggleTwoHand = 1 << 13,
    Interact = 1 << 14,
    /// <summary>手柄返回请求；先取消物品操作，再返回主菜单或游戏。</summary>
    CancelInventoryAction = 1 << 15,
    /// <summary>Options 切换主菜单，暂停时仍保留。</summary>
    ToggleMainMenu = 1 << 16,
    /// <summary>切换左槽武器的双手持握。</summary>
    ToggleTwoHandLeft = 1 << 17,
    /// <summary>Esc 发起的一级菜单开关。单独记录来源供底栏显示键鼠提示。</summary>
    ToggleMainMenuFromKeyboard = 1 << 18,
    /// <summary>手柄方块键在装备页卸下装备，在背包页切换中央详情。</summary>
    UnequipSelectedEquipment = 1 << 19,
    /// <summary>键盘 R 在装备页卸下装备，在背包页切换中央详情。</summary>
    KeyboardUnequip = 1 << 20,
    /// <summary>键盘 Z 请求切到左边的分类标签。</summary>
    PreviousCategory = 1 << 21,
    /// <summary>键盘 X 请求切到右边的分类标签。</summary>
    NextCategory = 1 << 22,
    /// <summary>键盘 C 请求向上翻一页。</summary>
    PreviousInventoryPage = 1 << 23,
    /// <summary>键盘 V 请求向下翻一页。</summary>
    NextInventoryPage = 1 << 24,
    /// <summary>分类、翻页或排序请求来自手柄，底栏据此显示手柄键位。</summary>
    GamepadListNavigation = 1 << 25,
    /// <summary>在背包页打开显示顺序菜单。</summary>
    SortInventory = 1 << 26,
    /// <summary>切换背包或装备页右栏的信息。</summary>
    ToggleRightSummary = 1 << 27,
    /// <summary>切换背包或装备页的简易显示。</summary>
    ToggleCompactDisplay = 1 << 28
}

/// <summary>
/// 输入代理采集的一帧背包相关请求；该不可变对象不保存库存、不执行使用、不等待动作结束。
/// 输入代理负责一次性领取与帧有效期；玩法消费方判断背包、死亡和过场限制，不保存道具动作缓冲。
/// </summary>
public sealed class InventoryInputSnapshot
{
    /// <summary>输入代理采集请求时的Time.frameCount；输入代理用它判断请求有没有过期，不是物品取得序号。</summary>
    public int Frame { get; }

    /// <summary>输入代理合并两个输入源并按暂停状态过滤后的请求；只有get，创建后不能再改，PouchMode持续状态不放入快照。</summary>
    public InventoryInputRequest Requests { get; }

    internal InventoryInputSnapshot(int frame, InventoryInputRequest requests)
    {
        // 输入代理创建快照时传入帧号和请求；构造函数只保存数据，不执行玩法操作。
        Frame = frame;
        Requests = requests;
    }

    /// <summary>调用方查询快照是否包含指定请求；传入多个标记时表示其中任意一个存在。</summary>
    public bool HasRequest(InventoryInputRequest request)
    {
        // & 是按位与：把 Requests 和 request 逐位比较，只有两边同一位都是 1 时，结果的该位才为 1。
        // 如果结果不是 None（即不为 0），说明两者至少有一个共同的标志位。
        return (Requests & request) != InventoryInputRequest.None;
    }
}
