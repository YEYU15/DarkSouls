using System.Collections.Generic;
using UnityEngine;

/// <summary>控制石块离手后的抛物线飞行，处理障碍碰撞和重复命中。</summary>
public sealed class GolemStone : MonoBehaviour
{
    /// <summary>从胸口到放手位置、以及飞行时扫过墙面和地面的近似半径。角色命中使用岩石自身的凸形碰撞网格。</summary>
    public const float Radius = 0.215f;

    /// <summary>石块的水平飞行速度，单位为米每秒。</summary>
    private const float HorizontalSpeed = 14f;

    /// <summary>投石专用的向下加速度，让快速飞行的石块仍有可见的抛掷弧度。</summary>
    private static readonly Vector3 ArcGravity = Vector3.down * 48f;

    /// <summary>本次投石已命中的角色。</summary>
    private readonly HashSet<ActorManager> hits = new();
    /// <summary>投石者，用于排除自身。</summary>
    private GolemEnemyController owner;
    /// <summary>石块的刚体。</summary>
    private Rigidbody body;
    /// <summary>按水平距离和目标点计算离手初速度。石块随后沿固定弹道飞行。</summary>
    public void Launch(Rigidbody rigidbody, Vector3 aimPoint, GolemEnemyController source)
    {
        body = rigidbody;
        owner = source;
        body.useGravity = false;

        Vector3 displacement = aimPoint - body.position;
        float horizontalDistance = Vector3.ProjectOnPlane(displacement, Vector3.up).magnitude;
        float flightTime = Mathf.Max(0.16f, horizontalDistance / HorizontalSpeed);
        // FixedUpdate 会先增加向下速度再移动，计算初速度时补偿这一固定步的取样差。
        body.linearVelocity = displacement / flightTime - ArcGravity * (0.5f * (flightTime + Time.fixedDeltaTime));
        Destroy(gameObject, 2.8f);
    }

    /// <summary>逐个物理步推进抛物线。石块沿本步路径撞到墙或地面时消失。</summary>
    private void FixedUpdate()
    {
        float step = Time.fixedDeltaTime;
        Vector3 velocity = body.linearVelocity + ArcGravity * step;
        if (Physics.SphereCast(body.position, Radius, velocity.normalized, out _, velocity.magnitude * step,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore))
        {
            GetComponent<Collider>().enabled = false;
            Destroy(gameObject);
            return;
        }

        body.linearVelocity = velocity;
    }

    /// <summary>仅接受不同目标的第一次接触。</summary>
    internal bool Register(ActorManager target) => target != owner.Actor && hits.Add(target);
}
