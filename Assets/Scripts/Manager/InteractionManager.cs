using System.Collections.Generic;
using UnityEngine;

public class InteractionManager : ActorManagerInterface
{
    /// <summary>交互管理器缓存的同物体胶囊碰撞体；当前交互列表由触发器回调维护。</summary>
    private CapsuleCollider capsuleCollider;
    /// <summary>Sensor触发范围内的交互事件，按进入顺序保存；选择时比较处决、开箱、拉杆、检查点和拾取的优先级，同类拾取再比较距离。</summary>
    public List<EventCasterManager> overlapEvents = new List<EventCasterManager>();

    /// <summary>
    /// 从当前范围内选择有效事件：处决、开箱、拉杆、检查点、拾取，按这个顺序优先选择。
    /// 同类处决、开箱、拉杆和检查点保留第一个有效事件；同类拾取选择离角色根物体最近的对象，相同距离保留进入顺序。
    /// 事件与目标必须启用，事件的Active必须为true；开箱和拉杆只支持交互物体，不支持角色型目标。
    /// Pickup要求物品、编号、堆叠上限及数量有效；处决候选需通过导演管理器的距离、朝向和弹反/背刺条件，不符合时继续选择其他交互。
    /// </summary>
    public EventCasterManager FindHighestPriorityEvent()
    {
        // 重叠事件列表引用为null：交互管理器直接返回，避免遍历时报错。
        if (overlapEvents == null) return null;

        // 当前选中的最高优先级事件，初始为 null。
        EventCasterManager selectedEvent = null;

        // 当前选中的优先级，初始为最大整数，确保第一个有效事件一定能被选中。
        int selectedPriority = int.MaxValue;

        // 交互管理器从所属角色根物体计算距离；没有绑定角色时，使用Sensor自身位置。
        Vector3 origin = actorManager != null ? actorManager.transform.position : transform.position;
        float selectedDistanceSquared = float.PositiveInfinity;

        // 遍历所有候选事件，逐个检查有效性和优先级。
        foreach (EventCasterManager candidate in overlapEvents)
        {
            // 事件引用无效、事件组件或物体停用、事件不允许执行：交互管理器跳过这个对象。
            // candidate == null：事件引用为空，或者对应的Unity对象已经被销毁。
            // !candidate.isActiveAndEnabled：组件或所在物体未启用。
            // !candidate.Active：事件自身状态不是“活跃/可交互”。
            if (candidate == null || !candidate.isActiveAndEnabled || !candidate.Active) continue;

            // 用于记录当前候选事件的优先级。
            int priority;
            float distanceSquared = 0;

            // 处理处决事件（StabFront）。
            if (candidate.EventName == "StabFront")
            {
                // 处决事件必须指向仍启用的角色；目标引用无效时，交互管理器继续检查其他事件。
                if (candidate.actorManager == null || !candidate.actorManager.isActiveAndEnabled) continue;
                if (!actorManager.directorManager.CanExecute(candidate.actorManager, out _)) continue;
                priority = 0; // 最高优先级
            }
            // 处理开箱和拉杆事件。
            else if (candidate.EventName == "OpenBox" || candidate.EventName == "LeverUp")
            {
                // 开箱和拉杆使用交互物体的Timeline重载；交互管理器不把角色目标当成这两类事件的有效目标。
                // 因此这里要求：actorManager 必须为空，且 interactiveObjectController 有效并启用。
                if (candidate.actorManager != null || candidate.interactiveObjectController == null ||
                    !candidate.interactiveObjectController.isActiveAndEnabled) continue;

                // OpenBox 优先级 1，LeverUp 优先级 2。
                priority = candidate.EventName == "OpenBox" ? 1 : 2;
            }
            else if (candidate.EventName == "Checkpoint")
            {
                // 检查点直接记录配置的复活位置，不需要角色目标、Animator或Timeline。
                priority = 3;
            }
            else if (candidate.EventName == "Pickup")
            {
                // 拾取物配置缺失或数量无效：交互管理器跳过它，让其他有效目标参与选择。
                ItemData item = candidate.pickupItem;
                if (item == null || string.IsNullOrWhiteSpace(item.itemId) || item.maxStack <= 0 || candidate.pickupCount <= 0) continue;

                priority = 4;
                // 比较距离平方即可判断远近，不需要计算平方根。
                distanceSquared = (candidate.transform.position - origin).sqrMagnitude;
            }
            // 其他未识别的事件类型直接跳过。
            else continue;

            // 候选事件优先级更低：交互管理器保持当前选择，不因拾取物更近而覆盖处决、开箱、拉杆或检查点。
            if (priority > selectedPriority) continue;
            // 优先级相同：只有更近的拾取物能替换；其他事件或同距离拾取物仍保留原选择。
            if (priority == selectedPriority && (priority != 4 || distanceSquared >= selectedDistanceSquared)) continue;

            // 更新当前选中事件和优先级。
            selectedEvent = candidate;
            selectedPriority = priority;
            selectedDistanceSquared = distanceSquared;
        }

        // 返回最终选中的最高优先级事件；如果没有有效事件，则为 null。
        return selectedEvent;
    }

    void Start()
    {
        capsuleCollider = GetComponent<CapsuleCollider>();
    }

    void OnTriggerEnter(Collider other)
    {
        EventCasterManager[] eventCasterManagers = other.GetComponents<EventCasterManager>();
        foreach (var eventCaster in eventCasterManagers)
        {
            if (!overlapEvents.Contains(eventCaster))
            {
                overlapEvents.Add(eventCaster);
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        EventCasterManager[] eventCasterManagers = other.GetComponents<EventCasterManager>();
        foreach (var eventCaster in eventCasterManagers)
        {
            if (overlapEvents.Contains(eventCaster))
            {
                overlapEvents.Remove(eventCaster);
            }
        }
    }

    void Update()
    {

    }
}
