using System;
using UnityEngine;

/// <summary>
/// 装备的共享定义，保存类型、允许使用的槽位、重量和手部模型资源名。
/// 这里只查询槽位兼容，不真正换装、不统计负重，也不保存玩家持有数量。
/// </summary>
[CreateAssetMenu(fileName = "Equipment", menuName = "Inventory/Equipment")]
public class EquipmentData : ItemData
{
    /// <summary>
    /// 装备属于武器、盾牌还是非手持装备；武器和盾牌均可放在左右手。
    /// </summary>
    public HandEquipmentType handEquipmentType = HandEquipmentType.None;

    /// <summary>
    /// 可装备槽配置。武器/盾牌必须包含且仅包含WeaponL和WeaponR。
    /// 非手持装备只填写一个对应部位；空配置表示尚未配置，不能装备。
    /// </summary>
    public EquipSlotType[] compatibleSlots = Array.Empty<EquipSlotType>();

    /// <summary>
    /// 单件装备的重量；测试值不代表正式玩法数值。InventoryEquipment把身上装备的这个字段相加。
    /// Min只约束Inspector编辑，后续装备流程仍需验证运行时配置。
    /// </summary>
    [Min(0)]
    public float weight;

    /// <summary>
    /// 手部模型的Resources资源名，例如Sword，不带Assets/Resources前缀和.prefab扩展名。
    /// 非手持装备可留空；这里不加载模型，也不校验资源是否存在。
    /// </summary>
    public string weaponName = string.Empty;

    /// <summary>玩家护甲使用的套装编号，配合装备槽选择对应部件；其他装备留空。</summary>
    public string armorKit = string.Empty;

    /// <summary>
    /// 为新实例提供装备分类和每格1件的默认配置；加载资产时恢复其已保存的值。
    /// 这里只赋普通字段，不调用Unity API。
    /// </summary>
    public EquipmentData()
    {
        itemType = ItemCategory.Equipment;
        maxStack = 1;
    }

    /// <summary>
    /// 查询是否兼容指定槽位，不修改任何字段。
    /// 类型/槽集合不完整或互相矛盾时返回false，不把盾牌固定到左手。
    /// 返回true只表示槽位兼容，不保证已有模型、数量或战斗动作可用。
    /// </summary>
    public bool CanEquipIn(EquipSlotType slot)
    {
        // 数组没配置，或槽位不是合法枚举值时，直接判定不兼容。
        if (compatibleSlots == null || !Enum.IsDefined(typeof(EquipSlotType), slot))
        {
            return false;
        }

        // 判断传入的槽位是不是左手或右手。
        bool isHandSlot = slot.Side() != null;

        // 武器和盾牌走手持装备的校验分支。
        if (handEquipmentType == HandEquipmentType.Weapon || handEquipmentType == HandEquipmentType.Shield)
        {
            // 必须同时配置左右手，并且数组里正好两个槽位。
            bool hasBothHands = compatibleSlots.Length == 2
                && Array.IndexOf(compatibleSlots, EquipSlotType.WeaponL) >= 0
                && Array.IndexOf(compatibleSlots, EquipSlotType.WeaponR) >= 0;

            // 配置完整，且传入的是手部槽位，才算兼容。
            return hasBothHands && isHandSlot;
        }

        // 非手持装备：类型为 None、不是手部槽位、只配一个槽位且正好匹配。
        return handEquipmentType == HandEquipmentType.None
            && !isHandSlot
            && compatibleSlots.Length == 1
            && compatibleSlots[0] == slot;
    }
}
