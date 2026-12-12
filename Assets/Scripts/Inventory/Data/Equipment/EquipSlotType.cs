/// <summary>
/// 装备槽的位置标识。左右手槽都可以放武器或盾牌，不单设盾牌槽。
/// 声明槽位不代表已经实现装备功能，也不决定护符槽的最终数量。
/// </summary>
public enum EquipSlotType
{
    WeaponL = 0,
    WeaponR = 1,
    Head = 2,
    Body = 3,
    Hands = 4,
    Legs = 5,
    Talisman = 6,
    WeaponL2 = 7,
    WeaponL3 = 8,
    WeaponR2 = 9,
    WeaponR3 = 10
}

/// <summary>统一记录左右手装备槽的顺序，保留第一个槽的旧存档编号。</summary>
internal static class HandWeaponSlots
{
    /// <summary>每只手拥有的武器槽数量。</summary>
    public const int Count = 3;

    /// <summary>将手部装备槽转换成武器管理器的手部标识。</summary>
    public static string Side(this EquipSlotType slot) => slot switch
    {
        EquipSlotType.WeaponL or EquipSlotType.WeaponL2 or EquipSlotType.WeaponL3 => "L",
        EquipSlotType.WeaponR or EquipSlotType.WeaponR2 or EquipSlotType.WeaponR3 => "R",
        _ => null
    };

    /// <summary>按手部和零起始下标返回装备槽。</summary>
    public static EquipSlotType At(string side, int index) => (side, index) switch
    {
        ("L", 0) => EquipSlotType.WeaponL,
        ("L", 1) => EquipSlotType.WeaponL2,
        ("L", 2) => EquipSlotType.WeaponL3,
        ("R", 0) => EquipSlotType.WeaponR,
        ("R", 1) => EquipSlotType.WeaponR2,
        ("R", 2) => EquipSlotType.WeaponR3,
        _ => throw new System.ArgumentOutOfRangeException(nameof(index))
    };

    /// <summary>返回手部装备槽的零起始下标。</summary>
    public static int Index(this EquipSlotType slot) => slot switch
    {
        EquipSlotType.WeaponL2 or EquipSlotType.WeaponR2 => 1,
        EquipSlotType.WeaponL3 or EquipSlotType.WeaponR3 => 2,
        _ => 0
    };
}
