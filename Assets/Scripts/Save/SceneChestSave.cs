using System.Collections.Generic;
using UnityEngine;

/// <summary>记录玩家已领取奖励的场景宝箱，采集到SaveData或在读档后恢复打开外观；这是普通类，不挂组件、不读写文件。</summary>
public class SceneChestSave
{
    /// <summary>包含场景路径的已打开宝箱编号；集合保留所有已访问场景的记录，同一个宝箱只记录一次。</summary>
    private readonly HashSet<string> _openedIds = new HashSet<string>();

    /// <summary>宝箱奖励回调在物品成功加入库存后调用；记录宝箱的完整固定编号，未配置编号的宝箱不写入记录。</summary>
    public void RecordOpened(EventCasterManager chest)
    {
        string id = chest.ChestSaveKey;
        if (!string.IsNullOrEmpty(id)) _openedIds.Add(id);
    }

    /// <summary>后续保存协调脚本在开箱奖励流程结束后调用，把全部宝箱编号写入data；不修改库存或其他存档字段。</summary>
    public void Capture(SaveData data)
    {
        data.openedChestIds.Clear();
        data.openedChestIds.AddRange(_openedIds);
    }

    /// <summary>后续继续游戏入口在场景加载、玩家初始化和背包恢复完成后调用；关闭已记录宝箱的交互并直接显示打开外观，不播放Timeline、不再次发奖。</summary>
    public void Restore(SaveData data)
    {
        // 清空这个玩家在内存中的旧宝箱记录，接下来以读到的存档为准。
        _openedIds.Clear();
        // 把存档里的全部已打开宝箱编号加入集合。
        _openedIds.UnionWith(data.openedChestIds);

        // 查找当前所有已加载场景中的交互事件组件，包括所在物体已停用的组件。
        // 结果不只有宝箱，还可能包含拾取物、拉杆和处决事件，下面再筛选。
        EventCasterManager[] events = Object.FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        foreach (EventCasterManager chest in events)
        {
            // 不是开箱事件，或者当前宝箱的编号不在已打开集合中，也就是存档没有记录玩家已经打开这个宝箱：跳过，保持场景原来的状态。
            // ChestSaveKey包含场景路径和固定编号，用来确认存档记录对应的是哪一个宝箱。
            if (chest.EventName != "OpenBox" || !_openedIds.Contains(chest.ChestSaveKey)) continue;

            // 关闭这个宝箱的交互资格。原交互管理器会跳过Active为false的事件，玩家不能再次开箱。
            // 这里只修改事件字段，不隐藏宝箱物体。
            chest.Active = false;

            // 从事件所在物体向父级查找宝箱控制器，再让Animator直接显示打开状态。
            // 当前场景的事件挂在Caster子物体，控制器挂在TreasureBoxHandle父物体。
            // RestoreOpenedChest不播放开箱Timeline，因此不会再次执行奖励回调或添加物品。
            chest.GetComponentInParent<InteractiveObjectController>().RestoreOpenedChest();
        }
    }
}
