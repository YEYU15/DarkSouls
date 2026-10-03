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
    Talisman = 6
}
