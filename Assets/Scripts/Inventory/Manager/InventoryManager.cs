using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 背包管理器负责玩家绑定、面板开合、暂停与恢复；库存查询、增删和整理交给InventoryStorage，不是单例。
/// 面板显示真实库存；装备记录和换装流程交给InventoryEquipment；快捷栏保存物品引用，数量仍查询库存。
/// </summary>
public class InventoryManager : ActorManagerInterface
{
    /// <summary>玩家的背包面板，在Inspector手动绑定；打开时接收当前管理器的真实库存。</summary>
    [Header("背包面板（在Unity中手动绑定）")]
    public InventoryPanelUI panelUI;
    /// <summary>主菜单预制体实例；未配置的旧场景继续使用原背包入口。</summary>
    public MainMenuUI mainMenuUI;
    /// <summary>本次界面是否从主菜单进入。调试入口直达背包时返回游戏。</summary>
    private bool _returnToMainMenu;
    /// <summary>主菜单当前是否显示；IsOpen代表整段暂停会话。</summary>
    public bool IsMainMenuVisible => IsOpen && mainMenuUI != null && mainMenuUI.gameObject.activeSelf;
    /// <summary>背包编辑界面是否显示；快捷栏据此显示编辑区域。</summary>
    public bool IsInventoryVisible => IsOpen && !IsMainMenuVisible;

    /// <summary>丢弃时复制的Pickup预制体组件；生成后写入实际物品和数量，沿用原来的E或△拾取流程，不改变共享物品资产。</summary>
    [Header("地面掉落物")]
    public EventCasterManager dropPickupPrefab;

    /// <summary>这个玩家已经拾取的场景物品记录；拾取成功后更新，后续保存与继续游戏入口用它采集和恢复场景拾取状态。</summary>
    public ScenePickupSave PickupSave { get; } = new ScenePickupSave();

    /// <summary>这个玩家已经领取奖励的宝箱记录；奖励入库后更新，后续保存与继续游戏入口用它采集和恢复宝箱打开状态。</summary>
    public SceneChestSave ChestSave { get; } = new SceneChestSave();

    /// <summary>这个玩家尚未拾回的地面丢弃物记录；生成后登记，拾回成功后移除，后续存读档入口负责采集和恢复。</summary>
    public DroppedItemSave DropSave { get; } = new DroppedItemSave();

    /// <summary>主菜单或背包的暂停会话是否打开；游戏动作在整个会话期间保持禁止。</summary>
    public bool IsOpen { get; private set; }
    /// <summary>背包上一次成功打开或关闭的帧号；角色控制器据此停止同帧普通动作。</summary>
    public int LastVisibilityChangeFrame { get; private set; } = -1;
    /// <summary>背包打开完成后通知；当前物品列表由打开流程直接刷新，不订阅这个事件。</summary>
    public event Action OnInventoryOpened;
    /// <summary>背包关闭并恢复时间/输入后通知。</summary>
    public event Action OnInventoryClosed;

    /// <summary>背包管理器保存打开前的时间缩放；关闭时恢复原值，例如原来为0.5，关闭后仍恢复为0.5。</summary>
    private float _timeScaleBeforeOpen;
    /// <summary>背包管理器保存打开前的普通输入开关；关闭时恢复原值，但角色已经死亡时保持输入关闭。</summary>
    private bool _inputEnabledBeforeOpen;
    /// <summary>背包管理器保存打开前的鼠标锁定模式；关闭时恢复原来的锁定、限制范围或自由移动模式。</summary>
    private CursorLockMode _cursorLockBeforeOpen;
    /// <summary>背包管理器保存打开前鼠标是否可见；关闭时恢复原来的显示或隐藏状态。</summary>
    private bool _cursorVisibleBeforeOpen;
    /// <summary>背包打开时使用的输入代理；关闭时通过这个原引用清理和恢复输入。</summary>
    private InputManager _pausedInput;
    /// <summary>背包打开时使用的角色控制器；关闭时通过这个原引用清理角色动作。</summary>
    private ActorController _pausedActor;

    /// <summary>切换背包开合；打开必须通过角色守卫，关闭不受普通动作锁限制。</summary>
    public bool ToggleOpen()
    {
        // 同一帧不重复切换，防止调试按钮和游戏请求把刚打开的背包又关闭。
        if (LastVisibilityChangeFrame == Time.frameCount) return false;
        return IsOpen ? Close() : Open();
    }

    /// <summary>打开背包面板并暂停世界；缺少面板或角色状态禁止时不改变任何状态。</summary>
    public bool Open()
    {
        // 以下任一情况都不允许打开，直接返回 false：
        // 已经打开、组件未激活、面板未绑定、本帧已切换过、角色管理器缺失、
        // 自己不是角色当前的背包管理器、角色控制器缺失、角色当前不允许打开背包。
        if (IsOpen || !isActiveAndEnabled || panelUI == null ||
            LastVisibilityChangeFrame == Time.frameCount || actorManager == null ||
            actorManager.inventoryManager != this || actorManager.actorController == null ||
            !actorManager.actorController.CanOpenInventory()) return false;

        // 背包先保存原状态；关闭时恢复原值，不硬编码时间缩放为1。
        _pausedActor = actorManager.actorController;
        _pausedInput = (InputManager)_pausedActor.PI;
        _timeScaleBeforeOpen = Time.timeScale;
        _inputEnabledBeforeOpen = _pausedInput.inputEnabled;
        _cursorLockBeforeOpen = Cursor.lockState;
        _cursorVisibleBeforeOpen = Cursor.visible;

        // 背包先冻结世界，再关闭普通角色输入；输入源组件不禁用，仍能采集关闭请求。
        Time.timeScale = 0;
        _pausedInput.inputEnabled = false;

        // 更新背包状态和切换帧号，供其他系统查询。
        IsOpen = true;
        _returnToMainMenu = false;
        LastVisibilityChangeFrame = Time.frameCount;

        // 清理角色旧动作与位移，避免关闭背包后延续打开背包前的速度或输入。
        _pausedActor.ResetGameplayForInventory();

        // 背包管理器先把自己交给面板，再显示面板、解锁鼠标并显示光标。
        panelUI.SetPage(false);
        panelUI.Bind(this);
        panelUI.SetVisible(true);
        panelUI.quickbarHUD?.RefreshVisibility();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 通知订阅者背包已打开。
        OnInventoryOpened?.Invoke();
        return true;
    }

    /// <summary>Esc 与 Options 共用的开关。打开一级菜单时复用背包会话的暂停和恢复。</summary>
    public bool ToggleMainMenu()
    {
        if (LastVisibilityChangeFrame == Time.frameCount) return false;
        if (IsOpen) return Close();
        if (mainMenuUI == null || !Open()) return false;
        _returnToMainMenu = true;
        ShowMainMenu();
        return true;
    }

    /// <summary>保持暂停，将背包和快捷编辑隐藏后显示主菜单，恢复主菜单原来的选择。</summary>
    private void ShowMainMenu()
    {
        panelUI.SetVisible(false);
        mainMenuUI.Show(this);
        panelUI.quickbarHUD.RefreshVisibility();
        LastVisibilityChangeFrame = Time.frameCount;
    }

    /// <summary>主菜单入口按选择显示装备或背包，沿用当前暂停会话。</summary>
    public void EnterInventory(bool equipment = false)
    {
        if (!IsMainMenuVisible) return;
        mainMenuUI.gameObject.SetActive(false);
        panelUI.SetPage(equipment);
        panelUI.SetVisible(true);
        panelUI.quickbarHUD.RefreshVisibility();
        LastVisibilityChangeFrame = Time.frameCount;
    }

    /// <summary>先取消物品操作，再根据入口返回主菜单或游戏。</summary>
    public bool ReturnFromMenu()
    {
        if (!IsOpen || LastVisibilityChangeFrame == Time.frameCount) return false;
        if (IsMainMenuVisible) return Close();
        if (panelUI.TryCancelItemActions())
        {
            LastVisibilityChangeFrame = Time.frameCount;
            return true;
        }
        if (_returnToMainMenu) ShowMainMenu();
        else Close();
        return true;
    }

    /// <summary>关闭整个暂停界面并恢复打开前的状态；死亡和停用时也恢复时间。</summary>
    public bool Close()
    {
        // 背包没有打开时不重复关闭。
        if (!IsOpen) return false;

        // 面板可能已被销毁，判空后再隐藏，避免空引用。
        if (panelUI != null) panelUI.SetVisible(false);
        if (mainMenuUI != null) mainMenuUI.gameObject.SetActive(false);
        _returnToMainMenu = false;

        // 更新背包状态和切换帧号，供其他系统查询。
        IsOpen = false;
        LastVisibilityChangeFrame = Time.frameCount;

        // 背包关闭前清旧动作与视角；本帧恢复时间后，也不执行暂停期间的残留输入。
        if (_pausedActor != null) _pausedActor.ResetGameplayForInventory();
        else if (_pausedInput != null) _pausedInput.ResetGameplayInputForInventory();

        // 关闭背包时，只在打开前输入已启用且角色仍然活着的情况下重新启用输入。
        if (_pausedInput != null)
        {
            bool alive = _pausedActor != null && !_pausedActor.IsDead && actorManager != null &&
                actorManager.stateManager != null && actorManager.stateManager.HP > 0 && !actorManager.stateManager.IsDie;
            _pausedInput.inputEnabled = _inputEnabledBeforeOpen && alive;
        }

        // 恢复打开前保存的时间缩放、鼠标锁定和可见性。
        Time.timeScale = _timeScaleBeforeOpen;
        Cursor.lockState = _cursorLockBeforeOpen;
        Cursor.visible = _cursorVisibleBeforeOpen;

        // 清空暂停期间记住的引用，避免下次打开时误用旧对象。
        _pausedInput = null;
        _pausedActor = null;

        // 通知订阅者背包已关闭。
        OnInventoryClosed?.Invoke();
        return true;
    }

    private void OnDisable()
    {
        // 背包组件或玩家模型停用时，背包主动关闭，避免退出测试后游戏时间仍为0。
        Close();
    }

    /// <summary>每个背包管理器只持有一份库存辅助类；真实格子和修改保护都保存在辅助类里。</summary>
    private InventoryStorage _storage;

    /// <summary>第一次查询、修改或订阅数据事件时创建库存；不等待Awake或玩家Bind，隔离数据测试也能使用。 a ?? b 的意思是：如果 a 不为 null，就返回 a；否则返回 b</summary>
    private InventoryStorage Storage => _storage ?? (_storage = new InventoryStorage(this));

    /// <summary>背包界面读取本次游玩的获得记录，重载场景时可接回同一份记录。</summary>
    internal InventoryAcquisitionHistory AcquisitionHistory
    {
        get => Storage.AcquisitionHistory;
        set => Storage.AcquisitionHistory = value;
    }

    /// <summary>
    /// 其他脚本通过这个入口监听库存变化。
    /// 使用 += 时，InventoryManager把监听方法登记到InventoryStorage；使用 -= 时，从InventoryStorage取消该监听。
    /// 库存修改完成后，由InventoryStorage调用这些监听方法；InventoryManager自己不发送通知。
    /// </summary>
    public event Action OnInventoryChanged
    {
        add { Storage.OnInventoryChanged += value; }
        remove { Storage.OnInventoryChanged -= value; }
    }

    /// <summary>查询当前实际格数，不是容量上限。</summary>
    public int SlotCount => Storage.SlotCount;

    /// <summary>查询指定格的副本；修改副本不会改动真实库存，下标越界抛异常。</summary>
    public InventorySlot GetSlotSnapshot(int index) => Storage.GetSlotSnapshot(index);

    /// <summary>按有效itemId查询全背包数量；无效物品或编号返回0。</summary>
    public long GetItemCount(ItemData item) => Storage.GetItemCount(item);

    /// <summary>交给库存辅助类添加物品，返回实际加入量；不执行场景拾取或Use。</summary>
    public int AddItem(ItemData item, int count) => Storage.AddItem(item, count);

    /// <summary>交给库存辅助类扣除物品，返回实际扣量；数量不足时有多少扣多少，不自动清除快捷绑定。</summary>
    public int RemoveItem(ItemData item, int count) => Storage.RemoveItem(item, count);

    /// <summary>在同一锁定分区内插入移动；返回是否实际移动，不交换或合并格子。</summary>
    public bool MoveSlot(int sourceIndex, int targetIndex) => Storage.MoveSlot(sourceIndex, targetIndex);

    /// <summary>切换指定库存格的锁定，所有物品类型均可锁定；锁定置顶但不禁止消耗，返回是否成功切换。</summary>
    public bool ToggleLockSlot(int index) => Storage.ToggleLockSlot(index);

    /// <summary>确认丢弃时调用；背包必须打开且配置了地面拾取物，库存辅助类检查指定格与数量，先生成掉落物再扣除。</summary>
    public bool TryDrop(int slotIndex, int count)
    {
        if (!IsOpen || dropPickupPrefab == null) return false;
        return Storage.TryDrop(slotIndex, count, CreateDroppedPickup);
    }

    /// <summary>
    /// InventoryManager.TryDrop把本方法传给InventoryStorage.TryDrop，库存辅助类检查通过后才调用本方法。
    /// 本方法在人物前方只检测Ground层的地面，生成拾取物并写入要丢弃的物品和数量，再登记掉落编号与位置。
    /// 本方法执行结束后，InventoryStorage.TryDrop才从所选库存格扣除数量。
    /// </summary>
    private void CreateDroppedPickup(ItemData item, int count)
    {
        // 人物模型会独立转向，掉落方向使用模型当前的朝向。
        // 先取人物当前位置前方约1米的位置；如果下面的射线没有命中地面，就继续使用这个位置。
        Vector3 position = actorManager.actorController.transform.position + actorManager.actorController.PlayerModel.transform.forward;
        // 从这个位置上方1米处，向下发射长度为3米的射线。
        // 只检测Ground层的非触发碰撞体；其他层的物体和触发器都不会被这条射线命中。
        if (Physics.Raycast(position + Vector3.up, Vector3.down, out RaycastHit hit, 3f,
            LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore))
            // 命中地面后，用命中点替换原来的前方位置。
            position = hit.point;
        // 在确定的位置上方0.3米处生成拾取物，再设置物品定义、数量和可拾取状态。
        EventCasterManager pickup = Instantiate(dropPickupPrefab, position + Vector3.up * 0.3f, Quaternion.identity);
        // 让掉落物属于玩家所在场景，后续存档记录这个场景路径。
        SceneManager.MoveGameObjectToScene(pickup.gameObject, gameObject.scene);
        pickup.pickupItem = item;
        pickup.pickupCount = count;
        pickup.Active = true;
        // 地面物品配置完成后登记；返回库存辅助类后才扣库存，后续自动保存要等整个TryDrop结束。
        DropSave.RecordDropped(pickup);
    }

    /// <summary>主快捷栏有两排，每排五格。</summary>
    internal const int MainQuickbarColumns = 5;
    /// <summary>主快捷栏的格数，界面、轮换和存档共用。</summary>
    internal const int MainQuickbarSlotCount = MainQuickbarColumns * 2;
    /// <summary>主快捷栏的物品绑定；只保存消耗品定义，不保存库存数量或库存格下标。</summary>
    private readonly ItemData[] _quickbar = new ItemData[MainQuickbarSlotCount];
    /// <summary>随身包的六个物品绑定；和主快捷栏一样只允许消耗品，数量归零时保留绑定。</summary>
    private readonly ItemData[] _pouch = new ItemData[6];
    /// <summary>某个绑定实际改变后通知栏类型和栏内下标；库存数量变化不执行这个事件。</summary>
    public event Action<QuickUseBarType, int> OnQuickbarChanged;

    /// <summary>主快捷栏当前选中的位置；HUD下方显示这个位置绑定的道具，初始从第一个位置开始。</summary>
    public int CurrentQuickbarIndex { get; private set; }
    /// <summary>主栏选中位置改变后通知HUD刷新当前道具，不表示物品绑定或库存数量改变。</summary>
    public event Action OnCurrentQuickbarChanged;
    /// <summary>玩家尝试使用已经没有库存的绑定物品时，通知HUD显示“物品已用完”；不解除绑定。</summary>
    public event Action OnItemDepleted;

    /// <summary>使用主栏指定位置绑定的消耗品；角色控制器传入CurrentQuickbarIndex，数量仍从背包扣除。</summary>
    public bool UseQuickbarSlot(int index) => UseItem(_quickbar[index]);

    /// <summary>使用随身包指定位置绑定的消耗品；方向键对应前四格，效果和扣数量都交给已有UseItem。</summary>
    public bool UsePouchSlot(int index) => UseItem(_pouch[index]);

    /// <summary>角色能够用药且库存有数量时，执行消耗品效果，再扣除一个；空物品、动作受限或效果报错时不扣库存。</summary>
    public bool UseItem(ItemData item)
    {
        if (IsOpen || !actorManager.actorController.CanUseItem()) return false;
        ConsumableData consumable = item as ConsumableData;
        if (consumable == null) return false;
        if (GetItemCount(item) == 0)
        {
            OnItemDepleted?.Invoke();
            return false;
        }

        // 原素瓶先执行已有回血方法；配置错误抛出异常时，管理器记录错误并保留库存。
        try
        {
            consumable.Use(actorManager);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            return false;
        }

        // 库存辅助类扣除一个并发送原有库存事件，HUD会重新查询所有绑定位置的数量。
        return RemoveItem(item, 1) == 1;
    }

    /// <summary>按主栏顺序选择下一个已绑定位置，跳过空格；数量为0的绑定仍参与轮换，不使用或扣除物品。</summary>
    public void CycleQuickbar()
    {
        int next = GetNextQuickbarIndex();
        if (next < 0) return;
        CurrentQuickbarIndex = next;
        OnCurrentQuickbarChanged?.Invoke();
    }

    /// <summary>查询轮换实际会到达的下一个绑定位置。只有当前格或全部为空时返回负一。</summary>
    internal int GetNextQuickbarIndex()
    {
        for (int offset = 1; offset < _quickbar.Length; offset++)
        {
            int nextIndex = (CurrentQuickbarIndex + offset) % _quickbar.Length;
            if (_quickbar[nextIndex] != null) return nextIndex;
        }
        return -1;
    }

    /// <summary>查询主快捷栏指定格的物品定义；下标为0到9，空格返回null。</summary>
    public ItemData GetQuickbarSlot(int index) => _quickbar[index];
    /// <summary>查询随身包指定格的物品定义；下标为0到5，空格返回null。</summary>
    public ItemData GetPouchSlot(int index) => _pouch[index];
    /// <summary>背包打开时，把库存中的消耗品绑定到主快捷栏；传null解除绑定，不扣除库存。</summary>
    public bool BindQuickbar(int index, ItemData item) => BindConsumableSlot(_quickbar, QuickUseBarType.Main, index, item);
    /// <summary>背包打开时，把库存中的消耗品绑定到随身包；传null解除绑定，不扣除库存。</summary>
    public bool BindPouch(int index, ItemData item) => BindConsumableSlot(_pouch, QuickUseBarType.Pouch, index, item);

    /// <summary>两栏共用绑定规则：背包必须打开、下标必须有效，非空物品必须是库存中仍有数量的消耗品；绑定改变后才通知。</summary>
    private bool BindConsumableSlot(ItemData[] slots, QuickUseBarType barType, int index, ItemData item)
    {
        if (!IsOpen || index < 0 || index >= slots.Length) return false;
        if (item != null && (!(item is ConsumableData) || GetItemCount(item) == 0)) return false;
        if (slots[index] == item) return true;
        slots[index] = item;
        OnQuickbarChanged?.Invoke(barType, index);
        // 首次绑定或解除当前道具的绑定后，主栏自动选择仍有绑定的位置，避免停在空格上。
        if (barType == QuickUseBarType.Main && _quickbar[CurrentQuickbarIndex] == null) CycleQuickbar();
        return true;
    }

    /// <summary>每个背包持有自己的装备辅助类，不与其他角色共享装备记录。</summary>
    private InventoryEquipment _equipment;
    /// <summary>第一次查询或登记时创建装备辅助类，并交给它同一份真实库存。</summary>
    private InventoryEquipment Equipment => _equipment ?? (_equipment = new InventoryEquipment(this, Storage));
    /// <summary>初始左右手模型和装备记录都准备好后为true；换装和切换持握之前必须完成初始化。</summary>
    public bool EquipmentInitialized => Equipment.Initialized;
    /// <summary>当前实际装备的重量总和，包含双手持时隐藏的左手装备，不含库存。</summary>
    public double EquipWeight => Equipment.EquipWeight;
    /// <summary>读取候选装备替换指定部位后的总重量，供装备界面预览。</summary>
    internal double GetEquipWeightWithReplacement(EquipSlotType slot, EquipmentData replacement) =>
        Equipment.GetEquipWeight(slot, replacement);
    /// <summary>计算装备重量比时使用的上限，默认30；可在Inspector调整，不阻止玩家穿成超重。</summary>
    [Header("装备负重")]
    [Min(0.01f)]
    public float equipLoadMax = 30;
    /// <summary>装备总重量除以上限得到的比例，例如0.5表示50%；每次读取都使用当前装备记录。</summary>
    public double EquipLoadRatio => EquipWeight / equipLoadMax;
    /// <summary>按当前重量比返回轻、中、重或超重；30%属于中档，70%和100%属于重档。</summary>
    public EquipLoadLevel LoadLevel => GetLoadLevel(EquipLoadRatio);

    /// <summary>按指定的重量比例判定负重档位，供实际装备和换装预览共用。</summary>
    internal static EquipLoadLevel GetLoadLevel(double ratio)
    {
        if (ratio < 0.3) return EquipLoadLevel.Light;
        if (ratio < 0.7) return EquipLoadLevel.Medium;
        if (ratio <= 1) return EquipLoadLevel.Heavy;
        return EquipLoadLevel.Overloaded;
    }
    /// <summary>其他脚本使用+=时，把方法登记到InventoryEquipment.OnEquipmentChanged；人物模型、装备记录和库存都改好后，由InventoryEquipment执行这些方法。</summary>
    public event Action<EquipSlotType, EquipmentData, EquipmentData> OnEquipmentChanged
    {
        add { Equipment.OnEquipmentChanged += value; }
        remove { Equipment.OnEquipmentChanged -= value; }
    }

    /// <summary>查询指定位置的装备定义；空位置返回null，不查询背包格子或人物模型。</summary>
    public EquipmentData GetEquipped(EquipSlotType slot) => Equipment.GetEquipped(slot);
    /// <summary>查询指定手当前持有的槽位。</summary>
    public EquipSlotType GetActiveHandSlot(string side) => Equipment.GetActiveHandSlot(side);
    /// <summary>查询指定手实际持有的装备；空手返回null。</summary>
    public EquipmentData GetHeldWeapon(string side) => Equipment.GetHeldWeapon(side);
    /// <summary>当前手持装备或槽位变化时通知界面与存档。</summary>
    public event Action OnActiveHandChanged
    {
        add { Equipment.OnActiveHandChanged += value; }
        remove { Equipment.OnActiveHandChanged -= value; }
    }
    /// <summary>尝试轮换指定手的非空槽位。</summary>
    public bool TryCycleHand(string side) => Equipment.TryCycleHand(side);
    /// <summary>读取手持装备的攻击力对比，供候选界面显示。</summary>
    internal (float? Current, float? Candidate) GetHandAttackComparison(EquipSlotType slot, EquipmentData candidate) =>
        Equipment.GetHandAttackComparison(slot, candidate);
    /// <summary>调用Equipment.TryEquip，把指定库存格的装备穿戴或拿到目标位置；需要背包已打开，目标原来的装备会放回库存。</summary>
    public bool TryEquip(int sourceSlotIndex, EquipSlotType slot, ItemData expectedItem = null) =>
        Equipment.TryEquip(sourceSlotIndex, slot, expectedItem);
    /// <summary>调用Equipment.TryUnequip，卸下指定位置的装备并放回库存；需要背包已打开，卸下左右手装备时也移除对应模型。</summary>
    public bool TryUnequip(EquipSlotType slot) => Equipment.TryUnequip(slot);
    /// <summary>把右手单手或双手持切换请求交给装备辅助类；只在背包关闭且角色状态允许时执行。</summary>
    public bool ToggleTwoHand(string side = "R") => Equipment.ToggleTwoHand(side);
    /// <summary>GameManager.Start调用本方法，再由Equipment.Initialize准备初始左右手模型并记录装备；启动初始化不要求打开背包，也不扣库存。</summary>
    internal bool InitializeEquipment(EquipmentData left, EquipmentData right, WeaponFactory factory) =>
        Equipment.Initialize(left, right, factory);

    /// <summary>
    /// InventorySave.TryRestore把编号转换成物品定义后调用本方法；装备辅助类先准备模型，成功后才执行这里传入的方法，恢复两栏绑定和库存。
    /// 本方法不要求打开背包，也不调用玩家换装或添加物品入口；主栏选择第一个已绑定位置，没有绑定时使用空的第0格。
    /// 全部记录改好后，库存和装备辅助类执行原有变化监听方法，界面重新读取恢复后的结果。
    /// </summary>
    internal bool TryRestoreContents(List<InventorySlot> slots, Dictionary<EquipSlotType, EquipmentData> equipped,
        ItemData[] quickbar, ItemData[] pouch, int leftWeaponIndex, int rightWeaponIndex)
    {
        return Equipment.TryRestore(equipped, leftWeaponIndex, rightWeaponIndex, () =>
        {
            Array.Clear(_quickbar, 0, _quickbar.Length);
            Array.Copy(quickbar, _quickbar, quickbar.Length);
            Array.Copy(pouch, _pouch, _pouch.Length);
            CurrentQuickbarIndex = Math.Max(0, Array.FindIndex(_quickbar, item => item != null));
            // 绑定和当前下标先改好，再通知库存变化；HUD的RefreshAll会同时刷新绑定、数量和当前道具。
            Storage.RestoreSlots(slots);
            OnCurrentQuickbarChanged?.Invoke();
        });
    }
}
