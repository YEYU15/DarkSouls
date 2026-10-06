using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class InteractionManager : ActorManagerInterface
{
    /// <summary>交互管理器缓存的同物体胶囊碰撞体；当前交互列表由触发器回调维护。</summary>
    private CapsuleCollider capsuleCollider;
    /// <summary>与敌人重合后应该执行的事件列表</summary>
    public List<EventCasterManager> overlapEvents = new List<EventCasterManager>();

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
