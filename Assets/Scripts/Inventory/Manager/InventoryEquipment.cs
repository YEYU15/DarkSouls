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
    /// <summary>记录七个位置各装备了哪份EquipmentData；没有装备的位置为null，这里不保存人物模型或库存数量。</summary>
    private readonly Dictionary<EquipSlotType, EquipmentData> _equipped = new Dictionary<EquipSlotType, EquipmentData>();
    /// <summary>初始化成功后使用的武器工厂，不由辅助类重复创建数据库。</summary>
    private WeaponFactory _factory;
    /// <summary>初始左右手模型和装备记录都已准备好时为true；初始化失败时保持false，不允许继续换装。</summary>
    public bool Initialized { get; private set; }
    /// <summary>人物模型、装备记录和库存都改好后，执行登记在这里的监听方法；参数为位置、旧装备和新装备。</summary>
    public event Action<EquipSlotType, EquipmentData, EquipmentData> OnEquipmentChanged;
    /// <summary>把已装备物品的重量相加，不计算背包里的物品；使用double，避免多件装备的float重量相加后超出float范围。</summary>
    public double EquipWeight
    {
        get
        {
            double weight = 0;
            foreach (EquipmentData item in _equipped.Values) if (item != null) weight += item.weight;
            return weight;
        }
    }

    public InventoryEquipment(InventoryManager owner, InventoryStorage storage)
    {
        _owner = owner;
        _storage = storage;
        foreach (EquipSlotType slot in Enum.GetValues(typeof(EquipSlotType))) _equipped.Add(slot, null);
    }

    /// <summary>查询指定位置装备的EquipmentData；没有装备或位置无效时返回null，返回的是物品定义，不是人物模型。</summary>
    public EquipmentData GetEquipped(EquipSlotType slot) => _equipped.TryGetValue(slot, out EquipmentData item) ? item : null;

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
            NotifyEquipment(EquipSlotType.WeaponL, null, left, weapons, null, leftWeapon);
            NotifyEquipment(EquipSlotType.WeaponR, null, right, weapons, null, rightWeapon);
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

    /// <summary>背包关闭且角色能在地面正常操作时，切换右手武器的单手或双手持；右手为空或拿盾时拒绝，不改变库存和装备记录。</summary>
    public bool ToggleTwoHand()
    {
        // 切换持握和打开背包使用相同的地面、死亡、动作锁及Timeline限制。
        if (!Initialized || _owner.IsOpen || _owner.LastVisibilityChangeFrame == Time.frameCount ||
            !_owner.actorManager.actorController.CanOpenInventory()) return false;
        EquipmentData right = GetEquipped(EquipSlotType.WeaponR);
        if (right == null || right.handEquipmentType != HandEquipmentType.Weapon) return false;
        WeaponManager weapons = _owner.actorManager.weaponManager;
        weapons.ChangeDualHands(!weapons.IsTwoHanded);
        return true;
    }

    /// <summary>
    /// TryEquip和TryUnequip都调用Change；调用前已经检查角色状态和装备位置。
    /// TryEquip先检查来源；库存准备放回旧装备的格子，Change更换手部模型、写好装备记录后，库存才取出新装备、放回旧装备，最后执行监听方法。
    /// 来源无效或新模型准备失败时返回false，保留原装备；如果后续操作中途抛异常，已经改过的模型和数据不会自动恢复。
    /// </summary>
    private bool Change(int sourceIndex, EquipSlotType slot, EquipmentData next)
    {
        // Change记住当前位置的旧装备，稍后把它放回库存，并告诉监听方法这次换掉了哪件装备。
        EquipmentData previous = GetEquipped(slot);

        // 左右手位置需要更换人物手里的模型；防具和护符暂时只修改装备记录和库存，不改变人物外观。
        bool handSlot = slot == EquipSlotType.WeaponL || slot == EquipSlotType.WeaponR;

        // 武器管理器使用L/R区分左右手；非手部位置不会使用这个值。
        string side = slot == EquipSlotType.WeaponL ? "L" : "R";

        // Change记住当前武器管理器；监听方法即使改变了玩家与背包的连接，后面的通知仍使用这个管理器。
        WeaponManager weapons = _owner.actorManager.weaponManager;

        // Change记住更换前的WeaponData，稍后传给武器监听方法；空手或非手部位置为null。
        WeaponData oldWeapon = handSlot ? weapons.GetWeaponData(side) : null;

        // Change会在手部模型换好后记住新的WeaponData；只卸下装备或修改非手部位置时保持null。
        WeaponData newWeapon = null;

        // TryExchangeEquipment会在换装和通知期间，拒绝其他增删物品或换装操作，结束后解除限制。
        // TryEquip已经检查来源装备；库存准备放回旧装备previous，sourceIndex=-1表示不从库存取装备。
        // 第一个匿名方法更换手部模型并写好装备记录；返回true后，库存才取出新装备、放回旧装备。
        // 库存改好后先执行库存监听方法，再调用第二个匿名方法，执行武器及装备监听方法。
        return _storage.TryExchangeEquipment(sourceIndex, previous, () =>
        {
            // 手部位置：武器管理器先准备新模型，成功后才替换旧模型；next=null表示只卸下。
            // TryReplaceWeapon返回false时，装备辅助类不写装备记录，库存也不转移物品或发送成功通知。
            if (handSlot && !weapons.TryReplaceWeapon(side, next, _factory)) return false;

            // 手部模型已经更换或卸下；非手部位置不需要改模型。Change现在把next写进装备记录，null表示该位置为空。
            _equipped[slot] = next;

            // 手部位置：Change记住该手现在的WeaponData，稍后传给监听方法；卸下时取到null。
            if (handSlot) newWeapon = weapons.GetWeaponData(side);

            // 返回true只表示模型和装备记录已经改好；库存接下来还要取出新装备、放回旧装备，之后才执行监听方法。
            return true;
        }, () =>
        {
            // 模型、装备记录和库存都已改好：NotifyEquipment执行该位置的变化监听方法，不会再次换装。
            // 参数依次为：位置、旧EquipmentData、新EquipmentData、武器管理器、旧WeaponData、新WeaponData。
            NotifyEquipment(slot, previous, next, weapons, oldWeapon, newWeapon);
        });
    }

    /// <summary>
    /// InventoryManager.TryRestoreContents传入按存档编号找到的七个装备位置和恢复库存、绑定的方法。
    /// 沿用TryExchangeEquipment限制其他修改；先准备两只手的模型，成功后覆盖装备记录，再调用restoreContents恢复绑定与库存，最后执行装备变化监听方法。
    /// 不从库存逐件取装备，也不把场景的初始装备放回库存；模型准备失败时保留原来的数据和装备。
    /// </summary>
    internal bool TryRestore(Dictionary<EquipSlotType, EquipmentData> equipped, Action restoreContents)
    {
        WeaponManager weapons = _owner.actorManager.weaponManager;
        var previous = new Dictionary<EquipSlotType, EquipmentData>(_equipped);
        WeaponData oldLeft = weapons.GetWeaponData("L");
        WeaponData oldRight = weapons.GetWeaponData("R");
        return _storage.TryExchangeEquipment(-1, null, () =>
        {
            if (!weapons.TryRestoreWeapons(equipped[EquipSlotType.WeaponL], equipped[EquipSlotType.WeaponR], _factory))
                return false;
            foreach (var entry in equipped) _equipped[entry.Key] = entry.Value;
            restoreContents();
            return true;
        }, () =>
        {
            foreach (var entry in equipped)
            {
                WeaponData oldWeapon = entry.Key == EquipSlotType.WeaponL ? oldLeft :
                    entry.Key == EquipSlotType.WeaponR ? oldRight : null;
                WeaponData newWeapon = entry.Key == EquipSlotType.WeaponL ? weapons.GetWeaponData("L") :
                    entry.Key == EquipSlotType.WeaponR ? weapons.GetWeaponData("R") : null;
                NotifyEquipment(entry.Key, previous[entry.Key], entry.Value, weapons, oldWeapon, newWeapon);
            }
        });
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

    /// <summary>
    /// 人物模型、装备记录和库存都改好后，NotifyEquipment执行已经登记的监听方法，不再修改装备。
    /// 左右手位置且武器管理器仍存在时，先由武器管理器执行OnWeaponChanged的监听方法，再执行OnEquipmentChanged的监听方法。
    /// 其他装备位置只执行装备变化监听方法。
    /// </summary>
    private void NotifyEquipment(EquipSlotType slot, EquipmentData previous, EquipmentData next, WeaponManager weapons, WeaponData oldWeapon, WeaponData newWeapon)
    {
        // 左右手位置且武器管理器仍存在：调用NotifyWeaponChanged执行武器事件的监听方法，不是再次换装。
        if (weapons != null && (slot == EquipSlotType.WeaponL || slot == EquipSlotType.WeaponR))
            weapons.NotifyWeaponChanged(slot == EquipSlotType.WeaponL ? "L" : "R", oldWeapon, newWeapon);

        OnEquipmentChanged?.Invoke(slot, previous, next);
    }
}
