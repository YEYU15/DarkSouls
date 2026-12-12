using System.Collections.Concurrent;
using Unity.Collections;
using UnityEngine;

/// <summary>处理玩家向大剑兵或石像走近时的实体身体碰撞。</summary>
internal static class EnemyBodyContact
{
    /// <summary>按碰撞体标识保存角色身份。主线程登记角色，物理线程读取。值为真表示玩家。</summary>
    private static readonly ConcurrentDictionary<EntityId, bool> BodyRoles = new();

    /// <summary>登记启用的角色。两个敌人共用接触回调，包括连续碰撞检测的接触。</summary>
    internal static void Register(CapsuleCollider body, bool isPlayer)
    {
        if (BodyRoles.IsEmpty)
        {
            Physics.ContactModifyEvent += KeepEnemyInPlace;
            Physics.ContactModifyEventCCD += KeepEnemyInPlace;
        }

        BodyRoles[body.GetEntityId()] = isPlayer;
        if (!isPlayer) body.hasModifiableContacts = true;
    }

    /// <summary>撤销停用角色的登记。所有角色都已退出时取消物理事件订阅。</summary>
    internal static void Unregister(CapsuleCollider body)
    {
        if (!BodyRoles.TryRemove(body.GetEntityId(), out bool isPlayer)) return;

        if (!isPlayer) body.hasModifiableContacts = false;
        if (BodyRoles.IsEmpty)
        {
            Physics.ContactModifyEvent -= KeepEnemyInPlace;
            Physics.ContactModifyEventCCD -= KeepEnemyInPlace;
        }
    }

    /// <summary>玩家水平速度朝向敌人时，让该次接触只推动玩家一侧。</summary>
    private static void KeepEnemyInPlace(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
    {
        // 物理线程只读取接触数据和已登记的标识。
        for (int i = 0; i < pairs.Length; i++)
        {
            var pair = pairs[i];
            if (!BodyRoles.TryGetValue(pair.colliderEntityId, out bool firstIsPlayer) ||
                !BodyRoles.TryGetValue(pair.otherColliderEntityId, out bool secondIsPlayer) ||
                firstIsPlayer == secondIsPlayer)
                continue;

            Vector3 towardEnemy = firstIsPlayer ? pair.otherPosition - pair.position : pair.position - pair.otherPosition;
            towardEnemy.y = 0f;
            Vector3 playerVelocity = firstIsPlayer ? pair.bodyVelocity : pair.otherBodyVelocity;
            if (Vector3.Dot(playerVelocity, towardEnemy) <= 0f) continue;

            // 只将敌人在这对接触中的响应系数置零，敌人的刚体仍会执行自身速度。
            var mass = pair.massProperties;
            if (firstIsPlayer)
            {
                mass.otherInverseMassScale = 0f;
                mass.otherInverseInertiaScale = 0f;
            }
            else
            {
                mass.inverseMassScale = 0f;
                mass.inverseInertiaScale = 0f;
            }

            pair.massProperties = mass;
        }
    }
}
