/// <summary>
/// 背包请求辅助类：合并两个输入源的请求，按代理传入的状态过滤，保存和交出一次性快照。
/// 这是普通C#类，不挂Unity物体；不读取原始按键或Time，不执行打开背包、换装或道具使用。
/// 每个InputManager创建一份；只保存最新一批请求，不是等待动作结束的S7缓冲队列。
/// </summary>
public sealed class InventoryInputBuffer
{
    /// <summary>请求辅助类独占待领取快照；null表示没有请求，InputManager不再保存第二份。</summary>
    private InventoryInputSnapshot pendingInventorySnapshot;

    /// <summary>键盘和手柄共用的列表和显示操作。</summary>
    internal const InventoryInputRequest ListNavigationRequests =
        InventoryInputRequest.PreviousCategory | InventoryInputRequest.NextCategory |
        InventoryInputRequest.PreviousInventoryPage | InventoryInputRequest.NextInventoryPage | InventoryInputRequest.SortInventory |
        InventoryInputRequest.ToggleRightSummary | InventoryInputRequest.ToggleCompactDisplay;

    /// <summary>暂停时可处理的菜单请求。</summary>
    private const InventoryInputRequest InventoryOpenMask =
        InventoryInputRequest.OpenInventory | InventoryInputRequest.CloseInventory | InventoryInputRequest.CancelInventoryAction |
        InventoryInputRequest.ToggleMainMenu | InventoryInputRequest.ToggleMainMenuFromKeyboard |
        InventoryInputRequest.UnequipSelectedEquipment | InventoryInputRequest.KeyboardUnequip |
        ListNavigationRequests | InventoryInputRequest.GamepadListNavigation;

    /// <summary>请求辅助类用这组标记筛选四方向切换、主栏使用和六个随身包使用请求。 这组标记不包含双手持和交互，也不代表这些请求一定可以执行。</summary>
    private const InventoryInputRequest ShortcutRequestMask =
        InventoryInputRequest.SwitchLeftHand | InventoryInputRequest.SwitchRightHand |
        InventoryInputRequest.SwitchSpell | InventoryInputRequest.CycleQuickbar |
        InventoryInputRequest.UseQuickbarCurrent | InventoryInputRequest.UsePouch1 |
        InventoryInputRequest.UsePouch2 | InventoryInputRequest.UsePouch3 |
        InventoryInputRequest.UsePouch4 | InventoryInputRequest.UsePouch5 | InventoryInputRequest.UsePouch6;

    /// <summary>请求辅助类只合并有效输入源的本帧请求；该方法不读取原始按键、不执行物品逻辑。</summary>
    private InventoryInputRequest ReadInventoryRequests(PlayerInputInterface source, InventoryInputRequest mainMenuRequest)
    {
        // 输入源为空或组件已停用：请求辅助类不读取该输入源的旧字段，返回“没有请求”。
        if (source == null || !source.isActiveAndEnabled) return InventoryInputRequest.None;

        // 请求辅助类从空结果开始；下面的 |= 只添加请求标记，不覆盖已经记录的其他请求。
        InventoryInputRequest requests = InventoryInputRequest.None;

        // 输入源设置InventoryOpenRequested：请求辅助类记录OpenInventory。
        // Esc 和 Options 都切换一级菜单，分别保留设备来源。
        if (source.InventoryOpenRequested)
            requests |= InventoryInputRequest.OpenInventory;
        if (source.MainMenuRequested) requests |= mainMenuRequest;

        // 键盘和手柄分别记录菜单返回及快捷操作，消费方根据当前界面执行。
        if (source.InventoryCloseRequested) requests |= InventoryInputRequest.CloseInventory;
        if (source.InventoryCancelRequested) requests |= InventoryInputRequest.CancelInventoryAction;
        if (source is PSInput gamepad)
        {
            if (gamepad.InventoryUnequipRequested) requests |= InventoryInputRequest.UnequipSelectedEquipment;
            if (gamepad.MenuShortcuts != InventoryInputRequest.None)
                requests |= gamepad.MenuShortcuts | InventoryInputRequest.GamepadListNavigation;
        }
        if (source is KeyboardInput keyboard) requests |= keyboard.MenuShortcuts;

        // 输入源在暂停中采集：请求辅助类只返回上面的开合请求，跳过下面的普通请求。
        // 即使角色已在同帧恢复游戏，请求辅助类也不把暂停期采集的旧动作补发出去。
        if (source.InventoryRequestsCapturedWhilePaused) return requests;

        // 请求辅助类把输入源的四方向切换和主栏使用bool，转成对应的请求标记。
        if (source.SwitchLeftHandRequest) requests |= InventoryInputRequest.SwitchLeftHand;
        if (source.SwitchRightHandRequest) requests |= InventoryInputRequest.SwitchRightHand;
        if (source.SwitchSpellRequest) requests |= InventoryInputRequest.SwitchSpell;
        if (source.QuickbarCycleRequest) requests |= InventoryInputRequest.CycleQuickbar;
        if (source.QuickbarUseRequest) requests |= InventoryInputRequest.UseQuickbarCurrent;

        // 请求辅助类逐格记录随身包使用请求，不在这里查绑定物品或扣数量。
        if (source.pouchUse1) requests |= InventoryInputRequest.UsePouch1;
        if (source.pouchUse2) requests |= InventoryInputRequest.UsePouch2;
        if (source.pouchUse3) requests |= InventoryInputRequest.UsePouch3;
        if (source.pouchUse4) requests |= InventoryInputRequest.UsePouch4;
        if (source.pouchUse5) requests |= InventoryInputRequest.UsePouch5;
        if (source.pouchUse6) requests |= InventoryInputRequest.UsePouch6;

        // 请求辅助类记录双手持和已经由输入源判断好的短按交互，不重新判断原始按键。
        if (source.ToggleTwoHandRequest) requests |= InventoryInputRequest.ToggleTwoHand;
        if (source.ToggleTwoHandLeftRequest) requests |= InventoryInputRequest.ToggleTwoHandLeft;
        if (source.InteractRequest) requests |= InventoryInputRequest.Interact;
        return requests;
    }

    /// <summary>过滤快照:游戏暂停时快照只保留背包开合；角色输入锁定但游戏未暂停时，快照另记录快捷意图。</summary>
    private static InventoryInputRequest FilterRequests(InventoryInputRequest requests,
        bool isPaused, bool inputEnabled, bool gameplayResetThisFrame)
    {
        // 输入代理本帧已清理开关背包的输入：请求辅助类即使收到“时间已恢复”，也不记录普通动作。
        if (gameplayResetThisFrame) return requests & InventoryOpenMask;

        // 游戏暂停：请求辅助类只留下背包开合，其他请求全部过滤掉。
        if (isPaused) return requests & InventoryOpenMask;

        // 游戏未暂停、但角色输入关闭：请求辅助类另保留快捷请求，供后续代码判断是否允许缓冲。
        // 请求辅助类不在这里执行这些请求，也不保留双手持/交互；死亡或过场时后续代码必须丢弃它们。
        if (!inputEnabled) return requests & (InventoryOpenMask | ShortcutRequestMask);

        // 游戏和输入都正常：请求辅助类保留传入的全部请求。
        return requests;
    }

    /// <summary>请求辅助类每帧替换待领取快照；两个输入源发出的同种请求经位或去重，不积累跨帧队列。</summary>
    public void Capture(PlayerInputInterface keyboardInput, PlayerInputInterface psInput, int frame,
        bool isPaused, bool inputEnabled, bool gameplayResetThisFrame)
    {
        // 请求辅助类读取两个输入源已经采集的字段，再用位或合并；相同请求只保留一份。
        InventoryInputRequest requests = ReadInventoryRequests(keyboardInput, InventoryInputRequest.ToggleMainMenuFromKeyboard) |
            ReadInventoryRequests(psInput, InventoryInputRequest.ToggleMainMenu);

        // 请求辅助类先根据当前暂停/输入开关状态，去掉不能记录的请求。
        requests = FilterRequests(requests, isPaused, inputEnabled, gameplayResetThisFrame);

        // 过滤后为空：请求辅助类清旧快照；否则保存当前帧号和请求，替换上一批。
        // 请求辅助类只保存最新一批，不把多帧请求排成队列。
        pendingInventorySnapshot = requests == InventoryInputRequest.None ? null :
            new InventoryInputSnapshot(frame, requests);
    }

    /// <summary>
    /// 玩法消费方一次性领取采集帧或下一帧的请求；过期/已领取/失活时返回false及null。
    /// 玩法消费方应每帧统一领取一次并分发，不再重复消费同一批输入代理中的布尔请求字段；该方法不会调用Use。
    /// </summary>
    public bool TryConsume(int frame, bool isActiveAndEnabled, bool isPaused,
        bool inputEnabled, bool gameplayResetThisFrame, out InventoryInputSnapshot snapshot)
    {
        // 请求辅助类先把待领取快照交给out参数，再清内部引用；同一批不能领取第二次。
        snapshot = pendingInventorySnapshot;
        pendingInventorySnapshot = null;

        // 没有待领取快照：请求辅助类返回false，out参数已经是null。
        if (snapshot == null) return false;

        // 请求辅助类用代理传入的当前帧号计算请求经过了几帧：0是采集帧，1是下一帧。
        // unchecked允许帧号整数回绕时继续计算相邻帧差值，不因整数溢出抛异常。
        int age = unchecked(frame - snapshot.Frame);

        // 输入代理已停用、帧号异常或快照超过一帧：请求辅助类拒绝领取，并把out参数清为null。
        // 快照超过一帧（age > 1，已经过期）
        if (!isActiveAndEnabled || age < 0 || age > 1)
        {
            snapshot = null;
            return false;
        }
        // 玩法消费方可能在当前帧刚打开背包；请求辅助类在领取时再次过滤，禁止旧动作穿过暂停。
        InventoryInputRequest requests = FilterRequests(snapshot.Requests, isPaused, inputEnabled, gameplayResetThisFrame);

        // 再次过滤后没有请求：请求辅助类返回false，不交出空快照。
        if (requests == InventoryInputRequest.None)
        {
            snapshot = null;
            return false;
        }

        // 请求被过滤掉一部分：请求辅助类创建新快照保留剩余请求，仍使用原采集帧号。
        if (requests != snapshot.Requests) snapshot = new InventoryInputSnapshot(snapshot.Frame, requests);

        // 请求辅助类领取成功：调用方得到快照，但具体打开背包、换装或使用道具仍由调用方处理。
        return true;
    }

    /// <summary>玩法消费方在开关背包、死亡或过场开始时主动丢弃当前快照，不在恢复后重放。</summary>
    public void Discard()
    {
        // 请求辅助类清待领取引用；代理在开关背包和停用时调用这里，完整死亡/过场缓冲清理留后续阶段。
        pendingInventorySnapshot = null;
    }

}
