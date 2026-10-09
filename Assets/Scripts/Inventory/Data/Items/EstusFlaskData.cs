using System;
using UnityEngine;

/// <summary>
/// 原素瓶的共享配置。使用时通过角色已有的StateManager回血，不自行管理背包数量。
/// </summary>
[CreateAssetMenu(fileName = "EstusFlask", menuName = "Inventory/Consumables/Estus Flask")]
public class EstusFlaskData : ConsumableData
{
    /// <summary>
    /// 单次治疗量，必须在资产中配置为正的有限值；本字段不预设正式玩法数值。
    /// Min只限制Inspector编辑，Use仍会检查运行时传入的非法配置。
    /// </summary>
    [Min(0)]
    public float healAmount;

    /// <summary>
    /// 调用现有ChangeHP执行回血，由它限制生命值不超过MaxHP。
    /// 满血也会调用一次；执行成功后，InventoryManager.UseItem会扣除一个原素瓶。
    /// 缺少角色、生命组件或有效治疗量时明确报错，不把失败伪装成使用成功。
    /// </summary>
    public override void Use(ActorManager user)
    {
        if (user == null)
        {
            throw new ArgumentNullException(nameof(user));
        }

        if (user.stateManager == null)
        {
            throw new InvalidOperationException("原素瓶使用失败：角色未绑定StateManager。");
        }

        if (healAmount <= 0 || float.IsNaN(healAmount) || float.IsInfinity(healAmount))
        {
            throw new InvalidOperationException("原素瓶使用失败：healAmount必须是正的有限值。");
        }

        user.stateManager.ChangeHP(healAmount);
    }
}
