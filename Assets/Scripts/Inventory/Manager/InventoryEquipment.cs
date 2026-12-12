using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>记录玩家每个位置穿戴或手持的装备；换装时从库存取出新装备、放回旧装备，并让WeaponManager更换手里的模型。这个类不挂在Unity物体上，不读取拖拽或双手持按键。</summary>
public sealed class InventoryEquipment
{
    /// <summary>玩家的背包组件；从它取得角色引用，并检查背包是否打开。</summary>
    private readonly InventoryManager _owner;
    /// <summary>玩家已有的库存；换装从这里取出或放回物品，操作没有结束时由它拒绝其他库存或装备修改。</summary>
    private readonly InventoryStorage _storage;
    /// <summary>记录各个位置各装备了哪份EquipmentData；没有装备的位置为null，这里不保存人物模型或库存数量。</summary>
    private readonly Dictionary<EquipSlotType, EquipmentData> _equipped = new Dictionary<EquipSlotType, EquipmentData>();
    /// <summary>左手当前槽位的下标。</summary>
    private int _leftWeaponIndex;
    /// <summary>右手当前槽位的下标。</summary>
    private int _rightWeaponIndex;
    /// <summary>持有槽位或手持装备变化时通知监听方。</summary>
    public event Action OnActiveHandChanged;
    /// <summary>初始化成功后使用的武器工厂，不由辅助类重复创建数据库。</summary>
    private WeaponFactory _factory;
    /// <summary>玩家首次穿戴护甲时创建，后续穿脱和读档都更新同一个模型。</summary>
    private YBotArmorPreview _armor;
    /// <summary>初始左右手模型和装备记录都已准备好时为true；初始化失败时保持false，不允许继续换装。</summary>
    public bool Initialized { get; private set; }
    /// <summary>人物模型、装备记录和库存都改好后，执行登记在这里的监听方法；参数为位置、旧装备和新装备。</summary>
    public event Action<EquipSlotType, EquipmentData, EquipmentData> OnEquipmentChanged;
    /// <summary>把已装备物品的重量相加，不计算背包里的物品；使用double，避免多件装备的float重量相加后超出float范围。</summary>
    public double EquipWeight => GetEquipWeight();

    /// <summary>统计装备重量。传入替换位置时，该位置按候选装备计算，实际装备记录不参与修改。</summary>
    internal double GetEquipWeight(EquipSlotType? replacementSlot = null, EquipmentData replacement = null)
    {
        double weight = 0;
        foreach (var entry in _equipped)
        {
            EquipmentData item = entry.Key == replacementSlot ? replacement : entry.Value;
            if (item != null) weight += item.weight;
        }
        return weight;
    }

    public InventoryEquipment(InventoryManager owner, InventoryStorage storage)
    {
        _owner = owner;
        _storage = storage;
        foreach (EquipSlotType slot in Enum.GetValues(typeof(EquipSlotType))) _equipped.Add(slot, null);
    }

    /// <summary>查询指定位置装备的EquipmentData；没有装备或位置无效时返回null，返回的是物品定义，不是人物模型。</summary>
    public EquipmentData GetEquipped(EquipSlotType slot) => _equipped.TryGetValue(slot, out EquipmentData item) ? item : null;

    /// <summary>返回指定手当前持有的槽位。</summary>
    internal EquipSlotType GetActiveHandSlot(string side) =>
        HandWeaponSlots.At(side, side == "L" ? _leftWeaponIndex : _rightWeaponIndex);

    /// <summary>查询指定手当前持有的装备。</summary>
    internal EquipmentData GetHeldWeapon(string side) => GetEquipped(GetActiveHandSlot(side));

    /// <summary>读取目标槽装备和候选装备的攻击力；空位或不可读取的值返回空。</summary>
    internal (float? Current, float? Candidate) GetHandAttackComparison(EquipSlotType slot, EquipmentData candidate)
    {
        if (slot.Side() == null || _factory == null) return (null, null);

        EquipmentData current = GetEquipped(slot);
        float? currentAttack = current != null && _factory.TryReadWeaponDefinition(current.weaponName, out _, out float before)
            ? before : null;
        float? candidateAttack = candidate != null && _factory.TryReadWeaponDefinition(candidate.weaponName, out _, out float after)
            ? after : null;
        return (currentAttack, candidateAttack);
    }

    /// <summary>
    /// Initialize在游戏启动时记录初始左右手装备；已有模型继续使用，挂点没有模型时才创建。
    /// TryExchangeEquipment会在初始化和通知期间拒绝其他库存或装备修改；本次不从库存取出或放回物品，也不发送库存变化通知。
    /// 武器管理器准备好两只手后，Initialize才保存装备记录和工厂、设置Initialized=true，再执行武器及装备变化的监听方法。
    /// </summary>
    internal bool Initialize(EquipmentData left, EquipmentData right, WeaponFactory factory)
    {
        // Initialize先检查下面几个条件：
        // - Initialized：已经初始化过，不允许重复初始化。
        // - factory == null：工厂不能为空。
        // - ValidEquipment：左右装备必须能放入WeaponL / WeaponR，编号不能为空、每格只能有一件、重量必须为有限非负数；武器或盾牌都可以。
        // - HasBoundPlayer：背包、玩家、角色控制器和武器管理器必须启用并正确连接，Animator引用也必须存在。
        if (Initialized || factory == null || !ValidEquipment(left, EquipSlotType.WeaponL) ||
            !ValidEquipment(right, EquipSlotType.WeaponR) || !HasBoundPlayer()) return false;

        // Initialize记住当前玩家的武器管理器，后续由它使用已有模型或创建新模型，并把武器数据交给对应手的控制器。
        WeaponManager weapons = _owner.actorManager.weaponManager;

        // Initialize会在模型和数据准备好后记住左右手WeaponData；发送通知时直接使用，不再从可能已被改变的角色引用中查找。
        WeaponData leftWeapon = null;
        WeaponData rightWeapon = null;

        // TryExchangeEquipment会在初始化和通知期间，拒绝其他增删物品或换装操作。
        // 整个过程结束后，它会解除限制，因此装备辅助类不用再写一套相同的判断。
        // -1表示不从库存取装备，两个null表示不指定来源装备、不放回旧装备，因此本次不会改变库存物品。
        // 第一个匿名方法初始化模型并保存装备记录，返回true后，库存才调用第二个匿名方法发送通知。
        return _storage.TryExchangeEquipment(-1, null, () =>
        {
            // TryInitializeWeapons使用已有模型、创建缺少的模型，并把数据交给对应手的控制器；返回false时，Initialize不写装备记录，也不发送成功通知。
            if (!weapons.TryInitializeWeapons(left, right, factory)) return false;

            // 两只手都准备好了，Initialize把初始左手和右手装备写进字典。
            _equipped[EquipSlotType.WeaponL] = left;
            _equipped[EquipSlotType.WeaponR] = right;

            // 保存工厂引用，便于后续重新创建或替换武器。
            _factory = factory;

            // Initialize设置Initialized=true，表示以后不再重复初始化，并允许玩家打开背包换装。
            Initialized = true;

            // Initialize记住两只手当前的WeaponData；它们可能来自原本就有的模型，不一定来自新创建的模型。
            leftWeapon = weapons.GetWeaponData("L");
            rightWeapon = weapons.GetWeaponData("R");

            return true;
        }, () =>
        {
            // 模型和装备记录都已准备好：Initialize先通知左手，再通知右手；每只手先执行武器监听方法，再执行装备监听方法。
            // 参数依次为：位置、旧EquipmentData、新EquipmentData、武器管理器、旧WeaponData、新WeaponData。
            // 两个旧数据传null，因为这是第一次记录装备；场景里原本仍然可以有盾牌模型。
            weapons.NotifyWeaponChanged("L", null, leftWeapon);
            weapons.NotifyWeaponChanged("R", null, rightWeapon);
            OnActiveHandChanged?.Invoke();
            OnEquipmentChanged?.Invoke(EquipSlotType.WeaponL, null, left);
            OnEquipmentChanged?.Invoke(EquipSlotType.WeaponR, null, right);
        });
    }

    /// <summary>把指定库存格里的物品装备到target位置；该位置已有装备时把旧装备放回库存。传入expectedItem时，格子里的物品必须仍是这份定义，否则拒绝操作。</summary>
    public bool TryEquip(int sourceIndex, EquipSlotType target, ItemData expectedItem = null)
    {
        if (!CanChangeEquipment() || sourceIndex < 0 || sourceIndex >= _storage.SlotCount) return false;
        EquipmentData item = _storage.GetSlotSnapshot(sourceIndex).item as EquipmentData;
        if (!ValidEquipment(item, target) || (expectedItem != null && expectedItem != item)) return false;
        return Change(sourceIndex, target, item);
    }

    /// <summary>卸下指定位置的装备并放回库存；该位置没有装备时返回false，不新增库存格，也不发送通知。</summary>
    public bool TryUnequip(EquipSlotType slot)
    {
        if (!CanChangeEquipment() || GetEquipped(slot) == null) return false;
        return Change(-1, slot, null);
    }

    /// <summary>背包关闭且角色能在地面正常操作时，切换指定槽位武器的双手持握；槽位为空或所需动画未配置时拒绝，不改变库存和装备记录。</summary>
    public bool ToggleTwoHand(string side)
    {
        // 切换持握和打开背包使用相同的地面、死亡、动作锁及Timeline限制。
        if (!CanChangeHeldWeapon(side)) return false;
        EquipmentData item = GetHeldWeapon(side);
        if (item == null) return false;

        ActorManager actor = _owner.actorManager;
        bool shield = item.handEquipmentType == HandEquipmentType.Shield;
        if (shield ? actor.TwoHandShield == null : item.handEquipmentType != HandEquipmentType.Weapon) return false;

        WeaponManager weapons = actor.weaponManager;
        weapons.ChangeDualHands(weapons.TwoHandSide != side, side, shield);
        return true;
    }

    /// <summary>轮换该手的已装备武器，跳过空槽并保持库存不变。</summary>
    internal bool TryCycleHand(string side)
    {
        if (!CanChangeHeldWeapon(side)) return false;

        EquipSlotType current = GetActiveHandSlot(side);
        EquipSlotType next = FindOccupied(_equipped, side, current);
        if (next == current) return false;

        WeaponManager weapons = _owner.actorManager.weaponManager;
        WeaponData oldWeapon = weapons.GetWeaponData(side);
        return _storage.TryExchangeEquipment(-1, null, () =>
        {
            if (!weapons.TryReplaceWeapon(side, GetEquipped(next), _factory)) return false;
            SetActiveSlot(side, next);
            return true;
        }, () => NotifyHeldWeapon(weapons, side, oldWeapon));
    }

    /// <summary>菜单打开或角色不能正常操作时保留当前持有的装备。</summary>
    private bool CanChangeHeldWeapon(string side) =>
        (side == "L" || side == "R") && Initialized && !_owner.IsOpen &&
        _owner.LastVisibilityChangeFrame != Time.frameCount &&
        _owner.actorManager.actorController.CanOpenInventory();

    /// <summary>在库存事务内替换目标装备；仅在手持装备变化时替换对应手的模型。</summary>
    private bool Change(int sourceIndex, EquipSlotType slot, EquipmentData next)
    {
        EquipmentData previous = GetEquipped(slot);
        string side = slot.Side();
        EquipSlotType active = side != null ? GetActiveHandSlot(side) : slot;
        EquipSlotType nextActive = active;
        EquipmentData nextHeld = next;
        bool replaceHeld = false;
        WeaponManager weapons = _owner.actorManager.weaponManager;

        if (side != null)
        {
            if (active == slot && next == null)
            {
                nextActive = FindOccupied(_equipped, side, active);
                nextHeld = nextActive != active ? GetEquipped(nextActive) : null;
            }
            else if (GetEquipped(active) == null && next != null)
            {
                nextActive = slot;
            }
            replaceHeld = active == slot || active != nextActive;
            if (!replaceHeld && next != null && !_factory.CanCreateWeapon(next.weaponName)) return false;
        }

        WeaponData oldWeapon = replaceHeld ? weapons.GetWeaponData(side) : null;
        return _storage.TryExchangeEquipment(sourceIndex, previous, () =>
        {
            if (replaceHeld && !weapons.TryReplaceWeapon(side, nextHeld, _factory)) return false;
            UpdateArmor(slot, previous, next);
            _equipped[slot] = next;
            if (replaceHeld) SetActiveSlot(side, nextActive);
            return true;
        }, () =>
        {
            if (replaceHeld) NotifyHeldWeapon(weapons, side, oldWeapon);
            OnEquipmentChanged?.Invoke(slot, previous, next);
        });
    }

    /// <summary>准备读档的两手模型，随后在同一次提交中恢复所有装备槽和库存。</summary>
    internal bool TryRestore(Dictionary<EquipSlotType, EquipmentData> equipped, int leftIndex, int rightIndex, Action restoreContents)
    {
        if (!Initialized) return false;
        foreach (var entry in equipped)
        {
            EquipmentData item = entry.Value;
            if (item != null && (!ValidEquipment(item, entry.Key) ||
                (entry.Key.Side() != null && !_factory.CanCreateWeapon(item.weaponName)))) return false;
        }

        EquipSlotType left = RestoreActiveSlot(equipped, "L", leftIndex);
        EquipSlotType right = RestoreActiveSlot(equipped, "R", rightIndex);
        WeaponManager weapons = _owner.actorManager.weaponManager;
        var previous = new Dictionary<EquipSlotType, EquipmentData>(_equipped);
        WeaponData oldLeft = weapons.GetWeaponData("L");
        WeaponData oldRight = weapons.GetWeaponData("R");
        return _storage.TryExchangeEquipment(-1, null, () =>
        {
            if (!weapons.TryRestoreWeapons(equipped[left], equipped[right], _factory)) return false;
            foreach (var entry in equipped)
            {
                UpdateArmor(entry.Key, previous[entry.Key], entry.Value);
                _equipped[entry.Key] = entry.Value;
            }
            SetActiveSlot("L", left);
            SetActiveSlot("R", right);
            restoreContents();
            return true;
        }, () =>
        {
            weapons.NotifyWeaponChanged("L", oldLeft, weapons.GetWeaponData("L"));
            weapons.NotifyWeaponChanged("R", oldRight, weapons.GetWeaponData("R"));
            OnActiveHandChanged?.Invoke();
            foreach (var entry in equipped)
                OnEquipmentChanged?.Invoke(entry.Key, previous[entry.Key], entry.Value);
        });
    }

    /// <summary>穿脱或读档改变护甲时，只替换该部位的可见模型。</summary>
    private void UpdateArmor(EquipSlotType slot, EquipmentData previous, EquipmentData next)
    {
        string kit = next != null ? next.armorKit : null;
        if (string.IsNullOrEmpty(kit) && (previous == null || string.IsNullOrEmpty(previous.armorKit))) return;
        _armor ??= YBotArmorPreview.Create(_owner.actorManager.actorController.animator);
        _armor.SetEquipped((int)slot - (int)EquipSlotType.Head, string.IsNullOrEmpty(kit) ? null : kit);
    }

    /// <summary>从当前槽之后查找下一件已装备武器，找不到则保留原槽。</summary>
    private static EquipSlotType FindOccupied(Dictionary<EquipSlotType, EquipmentData> equipment, string side, EquipSlotType current)
    {
        for (int offset = 1; offset < HandWeaponSlots.Count; offset++)
        {
            EquipSlotType slot = HandWeaponSlots.At(side, (current.Index() + offset) % HandWeaponSlots.Count);
            if (equipment[slot] != null) return slot;
        }
        return current;
    }

    /// <summary>恢复有效的持有槽；所选槽为空时尝试使用这只手的下一件武器。</summary>
    private static EquipSlotType RestoreActiveSlot(Dictionary<EquipSlotType, EquipmentData> equipped, string side, int index)
    {
        EquipSlotType slot = HandWeaponSlots.At(side, index >= 0 && index < HandWeaponSlots.Count ? index : 0);
        return equipped[slot] != null ? slot : FindOccupied(equipped, side, slot);
    }

    /// <summary>在装备事务成功提交模型时写入当前槽位。</summary>
    private void SetActiveSlot(string side, EquipSlotType slot)
    {
        if (side == "L") _leftWeaponIndex = slot.Index();
        else _rightWeaponIndex = slot.Index();
    }

    /// <summary>模型和装备状态提交后刷新依赖手持武器的系统。</summary>
    private void NotifyHeldWeapon(WeaponManager weapons, string side, WeaponData previous)
    {
        weapons.NotifyWeaponChanged(side, previous, weapons.GetWeaponData(side));
        OnActiveHandChanged?.Invoke();
    }

    /// <summary>初始化时检查玩家组件和绑定关系，并确认Animator存在；缺少任何一项就返回false。</summary>
    private bool HasBoundPlayer()
    {
        ActorManager actor = _owner.actorManager;
        return _owner.isActiveAndEnabled && actor != null && actor.isActiveAndEnabled && actor.CompareTag("Player") &&
            actor.inventoryManager == _owner && actor.actorController != null && actor.actorController.isActiveAndEnabled &&
            actor.actorController.animator != null && actor.weaponManager != null &&
            actor.weaponManager.isActiveAndEnabled && actor.weaponManager.actorManager == actor;
    }

    /// <summary>检查玩家现在能否换装：初始化成功且背包打开；玩家死亡、正在攻击、播放Timeline或Animator的Lock为true时返回false。</summary>
    private bool CanChangeEquipment()
    {
        if (!Initialized || !_owner.IsOpen) return false;
        ActorManager actor = _owner.actorManager;
        // 打开背包本来就会设置timeScale=0和inputEnabled=false；如果用这两个条件拒绝换装，玩家打开背包后就永远不能换装。
        // 角色死亡、攻击、Timeline播放或Animator锁定时仍不允许换装。
        return !actor.actorController.IsDead && !actor.actorController.IsInAttackState() &&
            !actor.actorController.animator.GetBool("Lock") &&
            actor.stateManager.HP > 0 && !actor.stateManager.IsDie && !actor.directorManager.IsPlaying();
    }

    /// <summary>初始化和玩家换装时检查装备编号不为空、maxStack为1、重量是有限非负数，并且CanEquipIn允许放到指定位置。</summary>
    private static bool ValidEquipment(EquipmentData item, EquipSlotType slot)
    {
        return item != null && !string.IsNullOrWhiteSpace(item.itemId) && item.maxStack == 1 &&
            !float.IsNaN(item.weight) && !float.IsInfinity(item.weight) && item.weight >= 0 && item.CanEquipIn(slot);
    }
}
